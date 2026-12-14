using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Vision.Desktop.Segmentation;

public sealed class BackgroundMatter : IDisposable
{
    public const int Width = 640;
    public const int Height = 360;
    private const float DownsampleRatio = 0.5f;

    private readonly InferenceSession _session;
    private readonly float[] _input = new float[3 * Width * Height];
    private readonly byte[] _alpha = new byte[Width * Height];
    private readonly DenseTensor<float> _ratio = new(new[] { DownsampleRatio }, new[] { 1 });
    private readonly bool _takesRatio;
    private DenseTensor<float> _r1, _r2, _r3, _r4;

    [MemberNotNull(nameof(_r1), nameof(_r2), nameof(_r3), nameof(_r4))]
    public void ResetState() => (_r1, _r2, _r3, _r4) = (EmptyState("r1i"), EmptyState("r2i"), EmptyState("r3i"), EmptyState("r4i"));

    public BackgroundMatter(string modelPath, bool useGpu = true)
    {
        (_session, Provider) = useGpu ? CreateSession(modelPath) : (new InferenceSession(modelPath), "CPU");
        _takesRatio = _session.InputMetadata.ContainsKey("downsample_ratio");
        ResetState();
    }

    public string Provider { get; }

    public double LastMs { get; private set; }

    public byte[] Process(byte[] bgr)
    {
        var started = Stopwatch.GetTimestamp();

        const int plane = Width * Height;
        for (int i = 0, p = 0; i < plane; i++, p += 3)
        {
            _input[i] = bgr[p + 2] / 255f;
            _input[plane + i] = bgr[p + 1] / 255f;
            _input[2 * plane + i] = bgr[p] / 255f;
        }

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("src", new DenseTensor<float>(_input, new[] { 1, 3, Height, Width })),
            NamedOnnxValue.CreateFromTensor("r1i", _r1),
            NamedOnnxValue.CreateFromTensor("r2i", _r2),
            NamedOnnxValue.CreateFromTensor("r3i", _r3),
            NamedOnnxValue.CreateFromTensor("r4i", _r4),
        };
        if (_takesRatio)
            inputs.Add(NamedOnnxValue.CreateFromTensor("downsample_ratio", _ratio));

        using var results = _session.Run(inputs);
        foreach (var result in results)
        {
            var tensor = result.AsTensor<float>();
            switch (result.Name)
            {
                case "pha": WriteAlpha(tensor); break;
                case "r1o": _r1 = Clone(tensor); break;
                case "r2o": _r2 = Clone(tensor); break;
                case "r3o": _r3 = Clone(tensor); break;
                case "r4o": _r4 = Clone(tensor); break;
            }
        }

        LastMs = LastMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
        return _alpha;
    }

    private void WriteAlpha(Tensor<float> pha)
    {
        var values = pha.ToArray();
        for (int i = 0; i < _alpha.Length; i++)
            _alpha[i] = (byte)(Math.Clamp(values[i], 0f, 1f) * 255f + 0.5f);
    }

    private static DenseTensor<float> Clone(Tensor<float> t) => new(t.ToArray(), t.Dimensions.ToArray());

    // The original model expands a 1×1×1×1 state by itself; the fixed-size one needs zeros in full size.
    private DenseTensor<float> EmptyState(string input) =>
        new(_session.InputMetadata[input].Dimensions.Select(d => Math.Max(d, 1)).ToArray());

    private static (InferenceSession Session, string Provider) CreateSession(string modelPath)
    {
        var path = modelPath;
        try
        {
            var options = new SessionOptions
            {
                EnableMemoryPattern = false,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            };
            if (OperatingSystem.IsMacOS())
            {
                path = AppPaths.CoreMlMattingModel;
                options.AppendExecutionProvider("CoreML", new Dictionary<string, string>
                {
                    ["ModelFormat"] = "MLProgram",
                    ["MLComputeUnits"] = "CPUAndGPU",
                });
            }
            else
            {
                options.AppendExecutionProvider_DML(0);
            }
            return (new InferenceSession(path, options), "GPU");
        }
        catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or DllNotFoundException)
        {
            return (new InferenceSession(modelPath), "CPU");
        }
    }

    public void Dispose() => _session.Dispose();
}