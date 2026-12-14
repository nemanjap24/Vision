using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class PortalTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.2;
    private const float OpenLength = 0.3f;
    private const float CloseFrom = 0.68f;
    private const float CloseLength = 0.3f;
    private const float FadeFrom = 0.38f;
    private const float FadeLength = 0.25f;
    private const float Spin = 5.0f;
    private const int SparkCount = 900;
    private const float WidthFactor = 0.75f;
    private const float HeightFactor = 0.62f;
    private const float MinWidth = 220f;
    private const int RingThickness = 4;
    private const float SparkTail = 12f;
    private const float SparkFall = 40f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int GlowScale = 4;

    private static readonly Scalar SparkColor = new(40, 150, 255);
    private static readonly Scalar RingColor = new(60, 170, 255);

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Mat _sparks = new(H, W, MatType.CV_8UC3);
    private readonly Mat _glowSmall = new();
    private readonly Mat _glow = new();
    private readonly Spark[] _particles = new Spark[SparkCount];

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public PortalTeleportStyle()
    {
        for (int i = 0; i < SparkCount; i++)
        {
            _particles[i] = new Spark(
                Next(0f, MathF.Tau),
                Next(0f, 1f),
                Next(1.2f, 2.5f),
                Next(30f, 110f),
                Next(-0.2f, 0.6f),
                Gaussian());
        }
    }

    public string Id => "portal";
    public string Name => Loc.T("Style.Portal");
    public string Glyph => "⭕";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _clock.Restart();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float fade = Smooth((frame.Progress - FadeFrom) / FadeLength);
        if (fade > 0)
            Cv2.Multiply(weights, Scalar.All(1 - fade), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float open = EaseOut(p / OpenLength) * (1f - Smooth((p - CloseFrom) / CloseLength));
        if (open <= 0.01f) return;

        float time = (float)_clock.Elapsed.TotalSeconds;
        float radiusX = Math.Max(_bounds.Width * WidthFactor, MinWidth) * open;
        float radiusY = _bounds.Height * HeightFactor * open;
        var center = new Point2f(_bounds.CenterX, _bounds.Top + _bounds.Height * 0.5f);

        _sparks.SetTo(Scalar.All(0));
        float rotation = time * Spin;

        foreach (var spark in _particles)
        {
            float phase = (spark.Phase + time * spark.Rate) % 1f;
            float angle = spark.Angle + rotation;
            float rx = radiusX * (1f + 0.03f * spark.Jitter);
            float ry = radiusY * (1f + 0.03f * spark.Jitter);
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);

            var tangent = Normalize(new Point2f(-rx * sin, ry * cos));
            float travel = phase * spark.Length;
            float x = center.X + rx * cos + tangent.X * travel + cos * travel * spark.Outward;
            float y = center.Y + ry * sin + tangent.Y * travel + sin * travel * spark.Outward + phase * phase * SparkFall;

            float brightness = 1f - phase;
            var color = new Scalar(SparkColor.Val0 * brightness, SparkColor.Val1 * brightness, SparkColor.Val2 * brightness);
            Cv2.Line(_sparks, new Point((int)x, (int)y),
                new Point((int)(x + tangent.X * SparkTail), (int)(y + tangent.Y * SparkTail)), color, 2, LineTypes.AntiAlias);
        }

        Cv2.Ellipse(_sparks, new Point((int)center.X, (int)center.Y), new Size((int)radiusX, (int)radiusY),
            0, 0, 360, RingColor, RingThickness, LineTypes.AntiAlias);

        Cv2.Resize(_sparks, _glowSmall, new Size(W / GlowScale, H / GlowScale), 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(_glowSmall, _glowSmall, new Size(0, 0), 2);
        Cv2.Resize(_glowSmall, _glow, output.Size(), 0, 0, InterpolationFlags.Linear);

        Cv2.Add(output, _sparks, output);
        Cv2.Add(output, _glow, output);
        Cv2.Add(output, _glow, output);
    }

    private static Point2f Normalize(Point2f v)
    {
        float length = MathF.Sqrt(v.X * v.X + v.Y * v.Y) + 1e-6f;
        return new Point2f(v.X / length, v.Y / length);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private float Gaussian()
    {
        double u1 = 1.0 - _random.NextDouble(), u2 = _random.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float u = 1f - t;
        return 1f - u * u * u;
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _sparks, _glowSmall, _glow })
            mat.Dispose();
    }

    private readonly record struct Spark(float Angle, float Phase, float Rate, float Length, float Outward, float Jitter);
}
