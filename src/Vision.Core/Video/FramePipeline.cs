using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

using Microsoft.ML.OnnxRuntime;

using OpenCvSharp;

using Vision.Desktop.Effects.Teleport;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Video;

public sealed class FramePipeline : IDisposable
{
    private readonly Lock _stageLock = new();
    private readonly FrameComposer _composer = new(); 
    public TeleportEffect Teleport { get; } = new(TeleportStyleCatalog.CreateAll());
    private BackgroundCompositor? _compositor;
    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _raw = new();
    private int _busy;
    private int _userRotation;
    private volatile bool _mirror;
    public double ProcessingMs { get; private set; }
    public double MattingMs => _compositor?.MattingMs ?? 0;
    public event Action<byte[]>? FrameReady;

    public event Action<string>? StageFailed;

    public void RotateClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 90) % 360);

    public void RotateCounterClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 270) % 360);

    public void ToggleMirror() => _mirror = !_mirror;

    public void SetMirror(bool mirror) => _mirror = mirror;

    public void ResetRotation() => Interlocked.Exchange(ref _userRotation, 0);

    public void Submit(byte[] jpeg, int deviceRotation)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        Process(deviceRotation, (rotation, mirror) => _composer.Compose(jpeg, rotation, mirror, _output));
    }

    public void SubmitRaw(byte[] bgra, int width, int height)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        try
        {
            using var source = Mat.FromPixelData(height, width, MatType.CV_8UC4, bgra);
            Cv2.CvtColor(source, _raw, ColorConversionCodes.BGRA2BGR);
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        Process(0, (rotation, mirror) => _composer.Compose(_raw, rotation, mirror, _output));
    }

    private void Process(int deviceRotation, Func<int, bool, bool> compose)
    {
        _ = Task.Run(() =>
        {
            try
            {
                var started = Stopwatch.GetTimestamp();
                var rotation = (deviceRotation + Volatile.Read(ref _userRotation)) % 360;

                if (compose(rotation, _mirror))
                {
                    ApplyBackground();
                    ProcessingMs = ProcessingMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
                    FrameReady?.Invoke(_output);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }
    private void ApplyBackground()
    {
        lock (_stageLock)
        {
            if (_compositor is null) return;
            try
            {
                _compositor.Apply(_output, Teleport);
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or OpenCVException)
            {
                _compositor = null;
                StageFailed?.Invoke(Loc.T("Pipeline.BackgroundFailed", ex.Message));
            }
        }
    }
    public void SetBackgroundCompositor(BackgroundCompositor? compositor)
    {
        lock (_stageLock)
        {
            _compositor = compositor;
            if (compositor is null)
                Teleport.Reset();
        }
    }
    public void Dispose()
    {
        _composer.Dispose();
        _raw.Dispose();
        Teleport.Dispose();
    }
}