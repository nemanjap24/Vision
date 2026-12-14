using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class FlashTeleportStyle : ITeleportStyle
{
    private const double Duration = 0.6;
    private const float SwapAt = 0.3f;
    private const float FlashWidth = 0.1f;
    private const float AfterimageLength = 0.35f;
    private const float AfterimageStretch = 1.5f;
    private const int RayCount = 26;
    private const double AuraGain = 1.1;
    private const double AfterimageGain = 0.9;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int GlowScale = 4;

    private static readonly Scalar Yellow = new(40, 220, 255);
    private static readonly Scalar RayColor = new(120, 240, 255);
    private static readonly Scalar ScreenTint = new(8, 40, 50);

    private readonly Random _random = new();
    private readonly Size _small = new(W / GlowScale, H / GlowScale);
    private readonly Mat _lastMask = new();
    private readonly Mat _maskSmall = new();
    private readonly Mat _stretched = new();
    private readonly Mat _glow8 = new();
    private readonly Mat _glow3 = new();
    private readonly Mat _glowSmall = new(H / GlowScale, W / GlowScale, MatType.CV_8UC3);
    private readonly Mat _glowFull = new();
    private readonly Mat _rays = new(H, W, MatType.CV_8UC3);
    private readonly Mat _raysGlow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "flash";
    public string Name => Loc.T("Style.Flash");
    public string Glyph => "🔆";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        Cv2.Resize(weights, _maskSmall, _small, 0, 0, InterpolationFlags.Area);
        _maskSmall.CopyTo(_lastMask);

        if (frame.Progress >= SwapAt)
            weights.SetTo(Scalar.All(0));
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || _lastMask.Empty()) return;

        float p = frame.Progress;
        float flash = MathF.Exp(-MathF.Pow((p - SwapAt) / FlashWidth, 2));
        float afterimage = p >= SwapAt ? 1f - Smooth((p - SwapAt) / AfterimageLength) : 0f;

        _glowSmall.SetTo(Scalar.All(0));

        if (afterimage > 0.01f)
        {
            float stretch = 1f + AfterimageStretch * (1f - afterimage);
            float centerX = _bounds.CenterX / GlowScale;
            using var matrix = new Mat(2, 3, MatType.CV_64FC1);
            matrix.Set(0, 0, (double)stretch); matrix.Set(0, 1, 0.0); matrix.Set(0, 2, (double)(centerX * (1 - stretch)));
            matrix.Set(1, 0, 0.0); matrix.Set(1, 1, 1.0); matrix.Set(1, 2, 0.0);
            Cv2.WarpAffine(_lastMask, _stretched, matrix, _small);
            Cv2.GaussianBlur(_stretched, _stretched, new Size(0, 0), 1 + 5 * (1 - afterimage));
            AddTinted(_stretched, Yellow, AfterimageGain * afterimage);
        }

        if (flash > 0.01f)
        {
            Cv2.GaussianBlur(_lastMask, _stretched, new Size(0, 0), 6);
            AddTinted(_stretched, Yellow, AuraGain * flash);
        }

        Cv2.Resize(_glowSmall, _glowFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Add(output, _glowFull, output);

        if (flash > 0.01f)
        {
            DrawRays(flash);
            Cv2.Add(output, _rays, output);
            Cv2.Add(output, _raysGlow, output);
            Cv2.Add(output, new Scalar(ScreenTint.Val0 * flash, ScreenTint.Val1 * flash, ScreenTint.Val2 * flash), output);
        }
    }

    private void AddTinted(Mat mask, Scalar color, double gain)
    {
        mask.ConvertTo(_glow8, MatType.CV_8UC1, 255 * gain);
        Cv2.CvtColor(_glow8, _glow3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_glow3, new Scalar(color.Val0 / 255, color.Val1 / 255, color.Val2 / 255), _glow3);
        Cv2.Add(_glowSmall, _glow3, _glowSmall);
    }

    private void DrawRays(float flash)
    {
        _rays.SetTo(Scalar.All(0));
        float centerY = _bounds.Top + _bounds.Height * 0.45f;
        var color = new Scalar(RayColor.Val0 * flash, RayColor.Val1 * flash, RayColor.Val2 * flash);

        for (int i = 0; i < RayCount; i++)
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            float inner = _random.Next(20, 80);
            float outer = inner + _random.Next(250, 700);
            var from = new Point((int)(_bounds.CenterX + inner * Math.Cos(angle)), (int)(centerY + inner * Math.Sin(angle)));
            var to = new Point((int)(_bounds.CenterX + outer * Math.Cos(angle)), (int)(centerY + outer * Math.Sin(angle)));
            Cv2.Line(_rays, from, to, color, _random.Next(2, 6), LineTypes.AntiAlias);
        }

        using var small = new Mat();
        Cv2.Resize(_rays, small, _small, 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(small, small, new Size(0, 0), 3);
        Cv2.Resize(small, _raysGlow, _rays.Size(), 0, 0, InterpolationFlags.Linear);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _lastMask, _maskSmall, _stretched, _glow8, _glow3, _glowSmall, _glowFull, _rays, _raysGlow })
            mat.Dispose();
    }
}
