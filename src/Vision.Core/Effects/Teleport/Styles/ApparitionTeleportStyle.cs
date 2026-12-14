using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class ApparitionTeleportStyle : ITeleportStyle
{
    private const double Duration = 0.55;
    private const float TwistLength = 0.7f;
    private const float Twist = 9f;
    private const float Reach = 0.9f;
    private const float CrackAt = 0.68f;
    private const float CrackWidth = 0.04f;
    private const double CrackBrightness = 90;
    private const float RingFrom = 0.6f;
    private const float RingLength = 0.4f;
    private const int PuffCount = 10;
    private const float SmokeOpacity = 0.8f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MapScale = 2;

    private static readonly Scalar RingColor = new(240, 240, 240);
    private static readonly Scalar SmokeColor = new(60, 60, 65);

    private readonly Random _random = new();
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _dx = new();
    private readonly Mat _dy = new();
    private readonly Mat _radius = new();
    private readonly Mat _theta = new();
    private readonly Mat _falloff = new();
    private readonly Mat _angle = new();
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _mapXFull = new();
    private readonly Mat _mapYFull = new();
    private readonly Mat _warped = new();
    private readonly Mat _warpedWeights = new();
    private readonly Mat _smoke = new(H / MapScale, W / MapScale, MatType.CV_32FC1);
    private readonly Mat _smokeFull = new();
    private readonly Mat _smokeInverse = new();
    private readonly Mat _smokeSolid = new(H, W, MatType.CV_8UC3, SmokeColor);

    private (float Angle, float Distance, float Radius)[] _puffs = [];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private Point2f _center = new(W / 2f, H / 2f);

    public ApparitionTeleportStyle()
    {
        int w = W / MapScale, h = H / MapScale;
        var xs = new float[w * h];
        var ys = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                xs[y * w + x] = x * MapScale;
                ys[y * w + x] = y * MapScale;
            }

        using (var gx = Mat.FromPixelData(h, w, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(h, w, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
    }

    public string Id => "apparition";
    public string Name => Loc.T("Style.Apparition");
    public string Glyph => "💥";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float s = Easing.Smooth(frame.Progress / TwistLength);
        if (s <= 0) return;
        if (s >= 0.999f)
        {
            weights.SetTo(Scalar.All(0));
            return;
        }

        float squeeze = 1f / Math.Max(0.02f, (1f - s) * (1f - s));
        Cv2.ScaleAdd(_falloff, Twist * s, _theta, _angle);
        Cv2.PolarToCart(_radius, _angle, _mapX, _mapY);
        _mapX.ConvertTo(_mapX, MatType.CV_32F, squeeze, _center.X);
        Cv2.Add(_mapY, Scalar.All(_center.Y), _mapY);
        Cv2.Resize(_mapX, _mapXFull, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_mapY, _mapYFull, new Size(W, H), 0, 0, InterpolationFlags.Linear);

        Cv2.Remap(person, _warped, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.Remap(weights, _warpedWeights, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        _warped.CopyTo(person);
        _warpedWeights.CopyTo(weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float ring = Easing.Smooth((p - RingFrom) / RingLength);

        if (ring > 0 && ring < 1)
        {
            _smoke.SetTo(Scalar.All(0));
            foreach (var (angle, distance, radius) in _puffs)
            {
                float d = distance * (1f + ring);
                var center = new Point((int)((_center.X + d * MathF.Cos(angle)) / MapScale), (int)((_center.Y + d * MathF.Sin(angle)) / MapScale));
                Cv2.Circle(_smoke, center, (int)(radius / MapScale), Scalar.All(1), -1, LineTypes.AntiAlias);
            }
            Cv2.GaussianBlur(_smoke, _smoke, new Size(0, 0), 8);
            Cv2.Resize(_smoke, _smokeFull, output.Size(), 0, 0, InterpolationFlags.Linear);
            _smokeFull.ConvertTo(_smokeFull, MatType.CV_32F, SmokeOpacity * (1f - ring));
            _smokeFull.ConvertTo(_smokeInverse, MatType.CV_32F, -1.0, 1.0);
            Cv2.BlendLinear(_smokeSolid, output, _smokeFull, _smokeInverse, output);

            int thickness = Math.Max(1, (int)(8 * (1f - ring)));
            Cv2.Circle(output, new Point((int)_center.X, (int)_center.Y), (int)(30 + 500 * ring), RingColor, thickness, LineTypes.AntiAlias);
        }

        float crack = Easing.Pulse(p, CrackAt, CrackWidth);
        if (crack > 0.01f)
            Cv2.Add(output, Scalar.All(CrackBrightness * crack), output);
    }

    private void Measure(Mat weights)
    {
        var bounds = PersonBounds.Measure(weights);
        _center = new Point2f(bounds.CenterX, bounds.Top + bounds.Height * 0.5f);

        Cv2.Subtract(_gridX, Scalar.All(_center.X), _dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), _dy);
        Cv2.CartToPolar(_dx, _dy, _radius, _theta);

        float reach = Math.Max(150f, bounds.Height * Reach);
        _radius.ConvertTo(_falloff, MatType.CV_32F, -1.0 / reach, 1.0);
        Cv2.Threshold(_falloff, _falloff, 0, 0, ThresholdTypes.Tozero);
        Cv2.Multiply(_falloff, _falloff, _falloff);

        _puffs = new (float, float, float)[PuffCount];
        for (int i = 0; i < PuffCount; i++)
            _puffs[i] = ((float)(_random.NextDouble() * MathF.Tau), 20f + (float)_random.NextDouble() * 120f, 25f + (float)_random.NextDouble() * 25f);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridX, _gridY, _dx, _dy, _radius, _theta, _falloff, _angle, _mapX, _mapY, _mapXFull, _mapYFull,
                                    _warped, _warpedWeights, _smoke, _smokeFull, _smokeInverse, _smokeSolid })
            mat.Dispose();
    }
}
