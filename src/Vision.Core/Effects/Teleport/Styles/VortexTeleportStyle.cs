using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class VortexTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.3;
    private const float PersonStart = 0.1f;
    private const float PersonLength = 0.75f;
    private const float PersonTwist = 6.0f;
    private const float BackgroundTwist = 2.6f;
    private const float BackgroundPinch = 0.35f;
    private const float Darken = 0.5f;
    private const float Reach = 1100f;
    private const float PersonReach = 1.1f;
    private const float DarkReach = 0.7f;
    private const float MaxHole = 60f;
    private const int SpiralCount = 8;
    private const int SpiralPoints = 60;
    private const float SpiralCurl = 1.6f;
    private const float SpiralReach = 0.55f;
    private const int SpiralThickness = 3;
    private const float LineOpacity = 0.6f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MapScale = 2;
    private const int MeasureScale = 4;

    private static readonly Scalar Shadow = new(34, 40, 36);
    private static readonly Scalar Line = new(20, 26, 24);
    private static readonly Scalar Hole = new(8, 8, 8);

    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _dx = new();
    private readonly Mat _dy = new();
    private readonly Mat _radius = new();
    private readonly Mat _theta = new();
    private readonly Mat _falloff = new();
    private readonly Mat _personFalloff = new();
    private readonly Mat _angle = new();
    private readonly Mat _magnitude = new();
    private readonly Mat _stretch = new();
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _mapXFull = new();
    private readonly Mat _mapYFull = new();
    private readonly Mat _warped = new();
    private readonly Mat _warpedWeights = new();
    private readonly Mat _darkness = new();
    private readonly Mat _darknessNow = new();
    private readonly Mat _inverse = new();
    private readonly Mat _shadow = new(H, W, MatType.CV_8UC3, Shadow);
    private readonly Mat _lines = new();
    private readonly Mat _sample = new();

    private volatile bool _needsMeasure = true;
    private bool _hasMeasure;
    private Point2f _center = new(W / 2f, H / 3f);

    public VortexTeleportStyle()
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

    public string Id => "vortex";
    public string Name => Loc.T("Style.Vortex");
    public string Glyph => "🌀";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            _needsMeasure = false;
        }

        float s = Smooth((frame.Progress - PersonStart) / PersonLength);
        if (s <= 0) return;

        float zoom = 1f / (MathF.Pow(1f - s, 1.5f) + 0.02f);
        BuildMaps(_personFalloff, PersonTwist * s, zoom, 0f);

        Cv2.Remap(person, _warped, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.Remap(weights, _warpedWeights, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        _warped.CopyTo(person);
        _warpedWeights.CopyTo(weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_hasMeasure) return;

        float p = frame.Progress;
        float strength = MathF.Sin(MathF.PI * Math.Clamp((p - 0.02f) / 0.96f, 0f, 1f));
        if (strength < 0.001f) return;

        BuildMaps(_falloff, BackgroundTwist * strength, 1f, BackgroundPinch * strength);
        Cv2.Remap(output, _warped, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Reflect);
        _warped.CopyTo(output);

        _darkness.ConvertTo(_darknessNow, MatType.CV_32F, Darken * strength);
        _darknessNow.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_shadow, output, _darknessNow, _inverse, output);

        float hole = Math.Max(3f, MaxHole * MathF.Pow(strength, 1.5f));
        DrawSpirals(output, hole, p, LineOpacity * strength);
        Cv2.Circle(output, new Point((int)_center.X, (int)_center.Y), (int)hole, Hole, -1, LineTypes.AntiAlias);
    }

    private void DrawSpirals(Mat output, float hole, float progress, float opacity)
    {
        output.CopyTo(_lines);
        float reach = Reach * SpiralReach;

        for (int i = 0; i < SpiralCount; i++)
        {
            float start = i * 2f * MathF.PI / SpiralCount + progress * 4f;
            var points = new Point[SpiralPoints];
            for (int j = 0; j < SpiralPoints; j++)
            {
                float radius = hole + (reach - hole) * MathF.Pow(j / (float)(SpiralPoints - 1), 1.4f);
                float angle = start + SpiralCurl * MathF.Log(radius / hole);
                points[j] = new Point((int)(_center.X + radius * MathF.Cos(angle)), (int)(_center.Y + radius * MathF.Sin(angle)));
            }
            Cv2.Polylines(_lines, new[] { points }, false, Line, SpiralThickness, LineTypes.AntiAlias);
        }

        Cv2.AddWeighted(output, 1 - opacity, _lines, opacity, 0, output);
    }

    private void BuildMaps(Mat falloff, float twist, float zoom, float pinch)
    {
        Cv2.ScaleAdd(falloff, twist, _theta, _angle);

        if (pinch > 0)
        {
            falloff.ConvertTo(_stretch, MatType.CV_32F, pinch, 1.0);
            Cv2.Multiply(_radius, _stretch, _magnitude);
        }
        else
        {
            _radius.ConvertTo(_magnitude, MatType.CV_32F, zoom);
        }

        Cv2.PolarToCart(_magnitude, _angle, _mapX, _mapY);
        Cv2.Add(_mapX, Scalar.All(_center.X), _mapX);
        Cv2.Add(_mapY, Scalar.All(_center.Y), _mapY);
        Cv2.Resize(_mapX, _mapXFull, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_mapY, _mapYFull, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _sample, new Size(W / MeasureScale, H / MeasureScale), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        float bodyHeight = H * 0.6f;
        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
        {
            _center = new Point2f(W / 2f, H / 3f);
        }
        else
        {
            var head = new Rect(box.X, box.Y, box.Width, Math.Max(1, box.Height * 3 / 10));
            using var headPart = new Mat(inside, head);
            var moments = Cv2.Moments(headPart, true);
            float x = moments.M00 > 0 ? (float)(moments.M10 / moments.M00) + head.X : box.X + box.Width / 2f;
            float y = moments.M00 > 0 ? (float)(moments.M01 / moments.M00) + head.Y : box.Y + head.Height / 2f;
            _center = new Point2f(x * MeasureScale, y * MeasureScale);
            bodyHeight = box.Height * MeasureScale;
        }

        Cv2.Subtract(_gridX, Scalar.All(_center.X), _dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), _dy);
        Cv2.CartToPolar(_dx, _dy, _radius, _theta);

        Falloff(Reach, _falloff, squared: true);
        Falloff(Math.Max(150f, bodyHeight * PersonReach), _personFalloff, squared: true);

        using (var dark = new Mat())
        {
            Falloff(Reach * DarkReach, dark, squared: false);
            Cv2.Resize(dark, _darkness, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        }

        _hasMeasure = true;
    }

    private void Falloff(float reach, Mat result, bool squared)
    {
        _radius.ConvertTo(result, MatType.CV_32F, -1.0 / reach, 1.0);
        Cv2.Threshold(result, result, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(result, result, 1, 1, ThresholdTypes.Trunc);
        if (squared)
            Cv2.Multiply(result, result, result);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridX, _gridY, _dx, _dy, _radius, _theta, _falloff, _personFalloff, _angle, _magnitude, _stretch,
                                    _mapX, _mapY, _mapXFull, _mapYFull, _warped, _warpedWeights, _darkness, _darknessNow, _inverse,
                                    _shadow, _lines, _sample })
            mat.Dispose();
    }
}
