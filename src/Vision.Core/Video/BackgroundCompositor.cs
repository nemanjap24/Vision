using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Backgrounds;
using Vision.Desktop.Effects;
using Vision.Desktop.Effects.Teleport;
using Vision.Desktop.Segmentation;

namespace Vision.Desktop.Video;

public sealed class BackgroundCompositor(BackgroundMatter matter, IConcealment concealment) : IDisposable
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly CloakShimmer _shimmer = new();
    private readonly Mat _small = new();
    private readonly Mat _weightsSmall = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();
    private readonly Mat _blended = new();
    private readonly Mat _concealed = new();
    private readonly byte[] _smallBytes = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
    private IBackgroundSource? _background;
    private bool _concealing;

    public string Provider => matter.Provider;

    public double MattingMs => matter.LastMs;

    public bool ShowShimmer { get; set; }

    public IBackgroundSource? ReplaceBackground(IBackgroundSource? background) =>
        Interlocked.Exchange(ref _background, background);

    public void Apply(byte[] frame, TeleportEffect teleport)
    {
        var source = _background;
        var backgroundFrame = source?.CurrentFrame;
        if (source is not null && backgroundFrame is null) return;

        bool withoutBackground = source is null;
        var effect = teleport.Advance();

        if (!withoutBackground)
            EndConcealment();

        using var person = Mat.FromPixelData(H, W, MatType.CV_8UC3, frame);

        if (withoutBackground && !effect.IsActive)
        {
            if (!concealment.LearnsWhileVisible)
            {
                EndConcealment();
                return;
            }

            _concealing = true;
            ComputePersonMask(person);
            concealment.Observe(person, _weights);
            return;
        }

        if (!withoutBackground && effect.IsHidden)
        {
            using var background = Mat.FromPixelData(H, W, MatType.CV_8UC3, backgroundFrame!);
            background.CopyTo(person);
            teleport.Overlay(person, effect);
            return;
        }

        ComputePersonMask(person);

        using var background2 = withoutBackground ? null : Mat.FromPixelData(H, W, MatType.CV_8UC3, backgroundFrame!);
        Mat scene;
        if (withoutBackground)
        {
            _concealing = true;
            concealment.Render(person, _weights, _concealed, effect.IsHidden);
            if (effect.IsHidden && ShowShimmer)
                _shimmer.Apply(_concealed, _weights);
            scene = _concealed;
        }
        else
        {
            scene = background2!;
        }

        if (effect.IsHidden)
        {
            scene.CopyTo(person);
            teleport.Overlay(person, effect);
            return;
        }

        if (effect.IsActive)
            teleport.Transform(person, _weights, effect);

        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, scene, _weights, _inverse, _blended);
        _blended.CopyTo(person);

        if (effect.IsActive)
            teleport.Overlay(person, effect);
    }

    private void ComputePersonMask(Mat person)
    {
        Cv2.Resize(person, _small, new Size(BackgroundMatter.Width, BackgroundMatter.Height), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_small.Data, _smallBytes, 0, _smallBytes.Length);
        var alpha = matter.Process(_smallBytes);

        using (var alphaSmall = Mat.FromPixelData(BackgroundMatter.Height, BackgroundMatter.Width, MatType.CV_8UC1, alpha))
            alphaSmall.ConvertTo(_weightsSmall, MatType.CV_32F, 1.0 / 255);
        Cv2.Resize(_weightsSmall, _weights, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    private void EndConcealment()
    {
        if (!_concealing) return;
        _concealing = false;
        concealment.Reset();
        matter.ResetState();
    }

    public void Dispose()
    {
        ReplaceBackground(null)?.Dispose();
        matter.Dispose();
        concealment.Dispose();
        _shimmer.Dispose();
        _small.Dispose();
        _weightsSmall.Dispose();
        _weights.Dispose();
        _inverse.Dispose();
        _blended.Dispose();
        _concealed.Dispose();
    }
}