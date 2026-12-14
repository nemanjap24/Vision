using OpenCvSharp;

using Vision.Desktop.Effects.Teleport.Crows;
using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class CrowTeleportStyle(ICrowSprites sprites) : ITeleportStyle
{
    private const double Duration = 1.8;
    private const int CrowCount = 110;
    private const int FeatherCount = 60;
    private const float BurstShare = 0.75f;
    private const float BurstEnd = 0.18f;
    private const float LateEnd = 0.6f;
    private const float BodySpeed = 3.2f;
    private const float DissolveEdge = 0.06f;
    private const float DarkBand = 0.35f;
    private const float FadeOutFrom = 0.85f;
    private const float MaxTilt = 35f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SampleScale = 4;
    private static readonly Scalar FeatherColor = new(26, 20, 22);
    private static readonly Scalar ShaftColor = new(70, 64, 66);

    private readonly Random _random = new();
    private readonly Mat _noise = new();
    private readonly Mat _distance = new();
    private readonly Mat _alpha = new();
    private readonly Mat _keep = new();
    private readonly Mat _darken = new();
    private readonly Mat _black = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _sample = new();
    private Crow[] _crows = [];
    private Feather[] _feathers = [];
    private readonly List<(Crow Crow, float Size)> _drawOrder = [];
    private volatile bool _needsSpawn = true;

    public string Id => "crows";
    public string Name => Loc.T("Style.Crows");
    public string Glyph => "🐦";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsSpawn = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsSpawn)
        {
            Spawn(weights);
            _needsSpawn = false;
        }

        float body = frame.Progress * BodySpeed;

        Cv2.Subtract(_noise, Scalar.All(body), _distance);

        _distance.ConvertTo(_keep, MatType.CV_32F, -1.0 / DarkBand, 1.0);
        Clamp01(_keep);
        _keep.ConvertTo(_darken, MatType.CV_32F, 0.9);
        _darken.ConvertTo(_keep, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, _black, _keep, _darken, person);

        _distance.ConvertTo(_alpha, MatType.CV_32F, 1.0 / DissolveEdge);
        Clamp01(_alpha);
        Cv2.Multiply(weights, _alpha, weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden) return;

        float h = frame.Progress;
        float fadeOut = h > FadeOutFrom ? (1f - h) / (1f - FadeOutFrom) : 1f;

        foreach (var feather in _feathers)
        {
            if (h < feather.Start) continue;
            float t = (h - feather.Start) * (float)Duration;
            float sway = MathF.Sin(t * feather.SwayRate + feather.Phase);
            var center = new Point2f(
                feather.Origin.X + feather.Drift * t + sway * 22f,
                feather.Origin.Y + feather.Fall * t - MathF.Max(0, 0.25f - t) * 120f);
            float angle = feather.Phase * 57f + t * feather.Spin + sway * 30f;
            float opacity = Math.Min(1f, (h - feather.Start) / 0.04f) * fadeOut;
            if (opacity < 0.25f) continue;

            Cv2.Ellipse(output, new RotatedRect(center, new Size2f(feather.Length, feather.Length * 0.28f), angle),
                FeatherColor, -1, LineTypes.AntiAlias);
            double radians = angle * Math.PI / 180;
            var half = new Point2f((float)Math.Cos(radians), (float)Math.Sin(radians)) * (feather.Length * 0.6f);
            Cv2.Line(output, P(center - half), P(center + half), ShaftColor, 1, LineTypes.AntiAlias);
        }

        _drawOrder.Clear();
        foreach (var crow in _crows)
        {
            if (h < crow.Start) continue;
            float t = (h - crow.Start) * (float)Duration;
            _drawOrder.Add((crow, crow.Size * MathF.Max(0.35f, 1f + crow.Approach * t)));
        }
        _drawOrder.Sort((a, b) => a.Size.CompareTo(b.Size));

        foreach (var (crow, size) in _drawOrder)
        {
            float t = (h - crow.Start) * (float)Duration;
            var (position, velocity) = Flight(crow, t);
            float opacity = Math.Min(1f, (h - crow.Start) / 0.04f) * fadeOut;

            if (frame.IsAppearing)
                velocity = new Point2f(-velocity.X, -velocity.Y);

            bool facingLeft = velocity.X < 0;
            float tilt = Math.Clamp(MathF.Atan2(velocity.Y, MathF.Abs(velocity.X)) * 180f / MathF.PI, -MaxTilt, MaxTilt);
            int index = (int)((t * crow.FlapRate + crow.Phase) * sprites.Frames.Count) % sprites.Frames.Count;

            DrawSprite(output, sprites.Frames[index], position, size, facingLeft, facingLeft ? tilt : -tilt, opacity);
        }
    }

    private static (Point2f Position, Point2f Velocity) Flight(Crow crow, float t)
    {
        var v = crow.Velocity;
        float w = crow.Turn;
        float s = MathF.Sin(w * t), c = MathF.Cos(w * t);

        Point2f offset;
        if (MathF.Abs(w) < 1e-3f)
        {
            offset = v * t;
        }
        else
        {
            float a = s / w, b = (1 - c) / w;
            offset = new Point2f(a * v.X - b * v.Y, b * v.X + a * v.Y);
        }

        var lift = new Point2f(0, -70f * t * t);
        var velocity = new Point2f(c * v.X - s * v.Y, s * v.X + c * v.Y - 140f * t);
        return (crow.Origin + offset + lift, velocity);
    }

    private void Spawn(Mat weights)
    {
        using (var noiseSmall = new Mat(H / 24, W / 24, MatType.CV_32FC1))
        {
            Cv2.Randu(noiseSmall, Scalar.All(0), Scalar.All(1));
            Cv2.Resize(noiseSmall, _noise, new Size(W, H), 0, 0, InterpolationFlags.Cubic);
            Cv2.Normalize(_noise, _noise, 0, 1, NormTypes.MinMax);
        }

        Cv2.Resize(weights, _sample, new Size(W / SampleScale, H / SampleScale), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.5, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);
        using var points = new Mat();
        Cv2.FindNonZero(inside, points);

        Point2f Pick()
        {
            if (points.Empty()) return new Point2f(W / 2f + _random.Next(-120, 120), H / 2f + _random.Next(-160, 160));
            var p = points.Get<Point>(_random.Next(points.Rows));
            return new Point2f(p.X * SampleScale + _random.Next(SampleScale), p.Y * SampleScale + _random.Next(SampleScale));
        }

        float centerX = points.Empty() ? W / 2f : (float)Cv2.Mean(points).Val0 * SampleScale;

        _crows = new Crow[CrowCount];
        for (int i = 0; i < CrowCount; i++)
        {
            var origin = Pick();
            float side = origin.X < centerX ? -1f : 1f;
            double angle = (-90 + side * _random.Next(5, 85)) * Math.PI / 180;
            bool towardCamera = _random.NextDouble() < 0.2;
            float speed = towardCamera ? _random.Next(250, 500) : _random.Next(350, 900);
            float start = i < CrowCount * BurstShare
                ? 0.02f + Next(0, BurstEnd - 0.02f)
                : BurstEnd + Next(0, LateEnd - BurstEnd);

            _crows[i] = new Crow(
                origin,
                new Point2f(speed * (float)Math.Cos(angle), speed * (float)Math.Sin(angle)),
                start,
                _random.Next(48, 90),
                towardCamera ? Next(1.8f, 3.2f) : Next(-0.3f, 0.8f),
                Next(-2.5f, 2.5f),
                Next(5.5f, 8.5f),
                Next(0f, 1f));
        }

        _feathers = new Feather[FeatherCount];
        for (int i = 0; i < FeatherCount; i++)
        {
            _feathers[i] = new Feather(
                Pick(),
                0.04f + Next(0f, 0.5f),
                Next(-60f, 60f),
                Next(40f, 120f),
                Next(10f, 22f),
                Next(0f, 6.28f),
                Next(2f, 4.5f),
                Next(-220f, 220f));
        }
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private static void Clamp01(Mat mat)
    {
        Cv2.Threshold(mat, mat, 1, 1, ThresholdTypes.Trunc);
        Cv2.Threshold(mat, mat, 0, 0, ThresholdTypes.Tozero);
    }

    private static Point P(Point2f p) => new((int)MathF.Round(p.X), (int)MathF.Round(p.Y));

    private static void DrawSprite(Mat output, CrowSprite sprite, Point2f center, float width, bool flip, float tilt, float opacity)
    {
        if (opacity <= 0.01f) return;

        int w = Math.Max(6, (int)width);
        int h = Math.Max(4, (int)(width * sprite.Alpha.Rows / sprite.Alpha.Cols));
        int side = (int)MathF.Ceiling(MathF.Sqrt(w * w + h * h));

        using var color = new Mat(side, side, MatType.CV_8UC3, Scalar.All(0));
        using var alpha = new Mat(side, side, MatType.CV_32FC1, Scalar.All(0));
        var slot = new Rect((side - w) / 2, (side - h) / 2, w, h);
        using (var colorSlot = new Mat(color, slot))
        using (var alphaSlot = new Mat(alpha, slot))
        {
            Cv2.Resize(sprite.Color, colorSlot, new Size(w, h), 0, 0, InterpolationFlags.Area);
            Cv2.Resize(sprite.Alpha, alphaSlot, new Size(w, h), 0, 0, InterpolationFlags.Area);
        }

        if (flip)
        {
            Cv2.Flip(color, color, FlipMode.Y);
            Cv2.Flip(alpha, alpha, FlipMode.Y);
        }

        if (MathF.Abs(tilt) > 0.5f)
        {
            using var rotation = Cv2.GetRotationMatrix2D(new Point2f(side / 2f, side / 2f), tilt, 1.0);
            using var rotatedColor = new Mat();
            using var rotatedAlpha = new Mat();
            Cv2.WarpAffine(color, rotatedColor, rotation, color.Size(), InterpolationFlags.Linear);
            Cv2.WarpAffine(alpha, rotatedAlpha, rotation, alpha.Size(), InterpolationFlags.Linear);
            rotatedColor.CopyTo(color);
            rotatedAlpha.CopyTo(alpha);
        }

        var target = new Rect((int)(center.X - side / 2f), (int)(center.Y - side / 2f), side, side);
        var visible = target & new Rect(0, 0, output.Cols, output.Rows);
        if (visible.Width <= 0 || visible.Height <= 0) return;

        var source = new Rect(visible.X - target.X, visible.Y - target.Y, visible.Width, visible.Height);
        using var colorPart = new Mat(color, source);
        using var alphaPart = new Mat(alpha, source);
        using var weight = new Mat();
        using var inverse = new Mat();
        alphaPart.ConvertTo(weight, MatType.CV_32F, opacity);
        weight.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);

        using var region = new Mat(output, visible);
        Cv2.BlendLinear(colorPart, region, weight, inverse, region);
    }

    public void Dispose()
    {
        sprites.Dispose();
        foreach (var mat in new[] { _noise, _distance, _alpha, _keep, _darken, _black, _sample })
            mat.Dispose();
    }

    private readonly record struct Crow(
        Point2f Origin, Point2f Velocity, float Start, float Size, float Approach, float Turn, float FlapRate, float Phase);

    private readonly record struct Feather(
        Point2f Origin, float Start, float Drift, float Fall, float Length, float Phase, float SwayRate, float Spin);
}
