using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed record BeamColor(string Id, string NameKey, Scalar Bgr)
{
    public string Name => Loc.T(NameKey);
}

public sealed class LightBeamTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.0;
    private const float TintEnd = 0.3f;
    private const float SqueezeStart = 0.22f;
    private const float SqueezeEnd = 0.52f;
    private const float LaunchStart = 0.48f;
    private const float LaunchFade = 0.1f;
    private const double TintStrength = 0.65;
    private const double WhiteStrength = 0.75;
    private const double MinWidth = 0.08;
    private const double Stretch = 0.35;
    private const double AuraGain = 1.6;
    private const double GlowSigma = 6;
    private const int SparkleCount = 45;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int GlowScale = 4;

    public static IReadOnlyList<BeamColor> Colors { get; } =
    [
        new("red", "Color.Red", new Scalar(40, 40, 235)),
        new("blue", "Color.Blue", new Scalar(235, 120, 30)),
        new("green", "Color.Green", new Scalar(60, 200, 40)),
        new("yellow", "Color.Yellow", new Scalar(30, 215, 245)),
        new("pink", "Color.Pink", new Scalar(200, 110, 255)),
        new("white", "Color.White", new Scalar(255, 245, 235)),
    ];

    private readonly Random _random = new();
    private readonly Mat _solid = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _warped = new();
    private readonly Mat _warpedWeights = new();
    private readonly Mat _maskSmall = new();
    private readonly Mat _aura = new();
    private readonly Mat _aura8 = new();
    private readonly Mat _aura3 = new();
    private readonly Mat _glowSmall = new(H / GlowScale, W / GlowScale, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _glow = new();
    private readonly Mat _core = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private volatile BeamColor _color = Colors[0];
    private volatile bool _needsMeasure = true;
    private float _centerX = W / 2f;
    private float _top = H * 0.2f;
    private float _bottom = H;
    private float _width = W * 0.3f;

    public string Id => "beam";
    public string Name => Loc.T("Style.Beam");
    public string Glyph => "✨";
    public double DurationSeconds => Duration;

    public BeamColor Color
    {
        get => _color;
        set => _color = value;
    }

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            _needsMeasure = false;
        }

        float p = frame.Progress;
        float tint = Smooth(p / TintEnd);
        float squeeze = Smooth((p - SqueezeStart) / (SqueezeEnd - SqueezeStart));
        float fade = 1f - Smooth((p - LaunchStart) / LaunchFade);

        if (tint > 0)
        {
            _solid.SetTo(_color.Bgr);
            Cv2.AddWeighted(person, 1 - TintStrength * tint, _solid, TintStrength * tint, 0, person);
        }

        if (squeeze > 0)
        {
            _solid.SetTo(Scalar.All(255));
            Cv2.AddWeighted(person, 1 - WhiteStrength * squeeze, _solid, WhiteStrength * squeeze, 0, person);

            double k = 1 - (1 - MinWidth) * squeeze;
            double stretch = 1 + Stretch * squeeze;
            using var matrix = new Mat(2, 3, MatType.CV_64FC1);
            matrix.Set(0, 0, k); matrix.Set(0, 1, 0.0); matrix.Set(0, 2, _centerX * (1 - k));
            matrix.Set(1, 0, 0.0); matrix.Set(1, 1, stretch); matrix.Set(1, 2, _bottom * (1 - stretch));

            Cv2.WarpAffine(person, _warped, matrix, person.Size());
            Cv2.WarpAffine(weights, _warpedWeights, matrix, weights.Size());
            _warped.CopyTo(person);
            _warpedWeights.CopyTo(weights);
        }

        if (fade < 1)
            Cv2.Multiply(weights, Scalar.All(fade), weights);

        Cv2.Resize(weights, _maskSmall, _glowSmall.Size(), 0, 0, InterpolationFlags.Area);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden) return;

        float p = frame.Progress;
        var color = _color.Bgr;
        float aura = Smooth(p / TintEnd) * (1f - Smooth((p - LaunchStart) / LaunchFade));
        float launch = Math.Clamp((p - LaunchStart + 0.04f) / (1f - LaunchStart), 0f, 1f);

        _glowSmall.SetTo(Scalar.All(0));

        if (aura > 0 && !_maskSmall.Empty())
        {
            Cv2.GaussianBlur(_maskSmall, _aura, new Size(0, 0), GlowSigma);
            _aura.ConvertTo(_aura8, MatType.CV_8UC1, 255 * AuraGain * aura);
            Cv2.CvtColor(_aura8, _aura3, ColorConversionCodes.GRAY2BGR);
            Cv2.Multiply(_aura3, new Scalar(color.Val0 / 255, color.Val1 / 255, color.Val2 / 255), _aura3);
            Cv2.Add(_glowSmall, _aura3, _glowSmall);
        }

        bool beam = launch > 0;
        if (beam)
        {
            float height = _bottom - _top;
            float accel = launch * launch;
            float head = _top - accel * (_top + height * 1.4f);
            float tail = Math.Min(_bottom, head + height * (1f - 0.55f * launch));
            float intensity = 1f - Smooth((launch - 0.8f) / 0.2f);
            int thickness = Math.Max(8, (int)(_width * 0.12f));
            var glowColor = Scale(color, intensity);

            Cv2.Line(_glowSmall,
                new Point((int)(_centerX / GlowScale), (int)(head / GlowScale)),
                new Point((int)(_centerX / GlowScale), (int)(tail / GlowScale)),
                glowColor, Math.Max(2, thickness * 3 / GlowScale), LineTypes.AntiAlias);

            _core.SetTo(Scalar.All(0));
            var top = new Point((int)_centerX, (int)head);
            var bottom = new Point((int)_centerX, (int)tail);
            Cv2.Line(_core, top, bottom, glowColor, thickness, LineTypes.AntiAlias);
            Cv2.Line(_core, top, bottom, Scale(Scalar.All(255), intensity), Math.Max(2, thickness / 3), LineTypes.AntiAlias);

            for (int i = 0; i < SparkleCount; i++)
            {
                float y = head + (float)_random.NextDouble() * (tail - head + height * 0.3f);
                float x = _centerX + (float)(_random.NextDouble() * 2 - 1) * thickness * 2.5f;
                var sparkle = _random.NextDouble() < 0.5 ? Scale(Scalar.All(255), intensity) : glowColor;
                Cv2.Circle(_core, new Point((int)x, (int)y), _random.Next(1, 4), sparkle, -1, LineTypes.AntiAlias);
            }

            Cv2.GaussianBlur(_core, _core, new Size(0, 0), 1.5);
        }

        Cv2.GaussianBlur(_glowSmall, _glowSmall, new Size(0, 0), GlowSigma);
        Cv2.Resize(_glowSmall, _glow, output.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Add(output, _glow, output);
        if (beam)
            Cv2.Add(output, _core, output);
    }

    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _maskSmall, _glowSmall.Size(), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_maskSmall, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
        {
            (_centerX, _top, _bottom, _width) = (W / 2f, H * 0.2f, H, W * 0.3f);
            return;
        }

        var moments = Cv2.Moments(inside, true);
        _centerX = (float)(moments.M10 / moments.M00) * GlowScale;
        _top = box.Top * GlowScale;
        _bottom = box.Bottom * GlowScale;
        _width = box.Width * GlowScale;
    }

    private static Scalar Scale(Scalar color, float factor) =>
        new(color.Val0 * factor, color.Val1 * factor, color.Val2 * factor);

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _solid, _warped, _warpedWeights, _maskSmall, _aura, _aura8, _aura3, _glowSmall, _glow, _core })
            mat.Dispose();
    }
}
