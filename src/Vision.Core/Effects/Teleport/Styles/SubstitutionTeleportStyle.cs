using OpenCvSharp;

using Vision.Desktop.Effects.Teleport.Substitution;
using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class SubstitutionTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.4;
    private const float SwapAt = 0.1f;
    private const float PuffGrow = 0.08f;
    private const float PuffShrinkFrom = 0.42f;
    private const float PuffShrinkLength = 0.25f;
    private const float WispFrom = 0.35f;
    private const float LogDrop = 0.3f;
    private const float LogAngle = 25f;
    private const int PuffCount = 28;
    private const int WispCount = 10;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SmokeScale = 2;
    private const int MeasureScale = 4;

    private static readonly Scalar SmokeShadow = new(196, 196, 202);
    private static readonly Scalar SmokeLight = new(250, 250, 252);
    private static readonly Scalar SmokeOutline = new(150, 150, 160);

    private readonly LogSprite _log = new();
    private readonly Random _random = new();
    private readonly Mat _mask = new(H / SmokeScale, W / SmokeScale, MatType.CV_8UC1);
    private readonly Mat _inner = new(H / SmokeScale, W / SmokeScale, MatType.CV_8UC1);
    private readonly Mat _edge = new();
    private readonly Mat _edgeKernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
    private readonly Mat _smoke = new(H / SmokeScale, W / SmokeScale, MatType.CV_8UC3);
    private readonly Mat _alphaSmall = new();
    private readonly Mat _smokeFull = new();
    private readonly Mat _alphaFull = new();
    private readonly Mat _inverse = new();
    private readonly Mat _sample = new();

    private Puff[] _puffs = [];
    private Wisp[] _wisps = [];
    private volatile bool _needsMeasure = true;
    private bool _hasMeasure;
    private float _centerX = W / 2f;
    private float _top = H * 0.25f;
    private float _bottom = H;
    private float _width = W * 0.3f;

    public string Id => "substitution";
    public string Name => Loc.T("Style.Substitution");
    public string Glyph => "💨";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        if (!appearing || !_hasMeasure)
            _needsMeasure = true;
        else
            SpawnSmoke();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            SpawnSmoke();
            _needsMeasure = false;
        }

        float t = Elapsed(frame);
        bool personVisible = frame.IsAppearing ? t >= SwapAt : t < SwapAt;
        if (!personVisible)
            weights.SetTo(Scalar.All(0));
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (!_hasMeasure) return;

        float t = frame.IsHidden ? 1f : Elapsed(frame);
        bool logVisible = frame.IsHidden || (frame.IsAppearing ? t < SwapAt : t >= SwapAt);

        if (logVisible)
        {
            float drop = frame.IsAppearing || frame.IsHidden ? 1f : EaseOut((t - SwapAt) / LogDrop);
            DrawLog(output, drop);
        }

        if (!frame.IsHidden)
            DrawSmoke(output, t);
    }

    private void DrawLog(Mat output, float settle)
    {
        float height = _bottom - _top;
        float width = Math.Max(200f, _width * 1.15f);
        float logHeight = width * _log.Alpha.Rows / _log.Alpha.Cols;
        float y = Math.Min(_top + height * 0.62f, H - logHeight * 0.6f) - 60f * (1f - settle);
        float angle = LogAngle - 20f * (1f - settle);

        SpriteBlender.Draw(output, _log.Color, _log.Alpha, new Point2f(_centerX, y), width, angle, 1f);
    }

    private void DrawSmoke(Mat output, float t)
    {
        _mask.SetTo(Scalar.All(0));
        _inner.SetTo(Scalar.All(0));
        bool any = false;

        float shrink = 1f - Smooth((t - PuffShrinkFrom) / PuffShrinkLength);
        foreach (var puff in _puffs)
        {
            float grow = EaseOut((t - puff.Delay) / PuffGrow);
            float radius = puff.Radius * grow * (1f + 0.3f * t) * shrink;
            if (radius < 2f) continue;

            float x = puff.Origin.X + puff.Direction.X * puff.Speed * t;
            float y = puff.Origin.Y + puff.Direction.Y * puff.Speed * t;
            Cv2.Circle(_mask, Small(x, y), (int)(radius / SmokeScale), Scalar.All(255), -1, LineTypes.AntiAlias);
            Cv2.Circle(_inner, Small(x - 0.22f * radius, y - 0.25f * radius), (int)(radius * 0.78f / SmokeScale), Scalar.All(255), -1, LineTypes.AntiAlias);
            any = true;
        }

        float wispFade = Smooth((t - WispFrom) / 0.15f) * (1f - Smooth((t - 0.65f) / 0.35f));
        if (wispFade > 0)
        {
            float q = Smooth((t - WispFrom) / (1f - WispFrom));
            foreach (var wisp in _wisps)
            {
                float radius = wisp.Radius * (1f + 1.2f * q);
                float thickness = wisp.Thickness * (1f - 0.85f * q) * wispFade;
                if (thickness < 1f) continue;

                var axes = new Size((int)(radius / SmokeScale), (int)(radius * wisp.Flatten / SmokeScale));
                double angle = wisp.Angle + wisp.Spin * q;
                Cv2.Ellipse(_mask, Small(wisp.Center.X, wisp.Center.Y), axes, angle, 0, wisp.Span,
                    Scalar.All(255), Math.Max(1, (int)(thickness / SmokeScale)), LineTypes.AntiAlias);
                Cv2.Ellipse(_inner, Small(wisp.Center.X, wisp.Center.Y - SmokeScale), axes, angle, 0, wisp.Span,
                    Scalar.All(255), Math.Max(1, (int)(thickness * 0.55f / SmokeScale)), LineTypes.AntiAlias);
                any = true;
            }
        }

        if (!any) return;

        Cv2.Min(_inner, _mask, _inner);
        Cv2.MorphologyEx(_mask, _edge, MorphTypes.Gradient, _edgeKernel);

        _smoke.SetTo(SmokeShadow);
        using (var light = new Mat())
        {
            Cv2.Threshold(_inner, light, 127, 255, ThresholdTypes.Binary);
            _smoke.SetTo(SmokeLight, light);
        }
        using (var outline = new Mat())
        {
            Cv2.Threshold(_edge, outline, 100, 255, ThresholdTypes.Binary);
            _smoke.SetTo(SmokeOutline, outline);
        }

        _mask.ConvertTo(_alphaSmall, MatType.CV_32F, 1.0 / 255);
        Cv2.Resize(_smoke, _smokeFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_alphaSmall, _alphaFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        _alphaFull.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_smokeFull, output, _alphaFull, _inverse, output);
    }

    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _sample, new Size(W / MeasureScale, H / MeasureScale), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
        {
            (_centerX, _top, _bottom, _width) = (W / 2f, H * 0.25f, H, W * 0.3f);
        }
        else
        {
            var moments = Cv2.Moments(inside, true);
            _centerX = (float)(moments.M10 / moments.M00) * MeasureScale;
            _top = box.Top * MeasureScale;
            _bottom = box.Bottom * MeasureScale;
            _width = box.Width * MeasureScale;
        }

        _hasMeasure = true;
    }

    private void SpawnSmoke()
    {
        float height = Math.Max(120f, _bottom - _top);

        _puffs = new Puff[PuffCount];
        for (int i = 0; i < PuffCount; i++)
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            float distance = MathF.Pow((float)_random.NextDouble(), 0.6f);
            var direction = new Point2f((float)Math.Cos(angle), (float)Math.Sin(angle) - 0.3f);
            _puffs[i] = new Puff(
                new Point2f(_centerX + direction.X * distance * _width * 0.75f, _top + height * 0.55f + (float)Math.Sin(angle) * distance * height * 0.55f),
                direction,
                Next(0.14f, 0.26f) * height,
                Next(30f, 90f),
                Next(0f, 0.04f));
        }

        _wisps = new Wisp[WispCount];
        for (int i = 0; i < WispCount; i++)
        {
            _wisps[i] = new Wisp(
                new Point2f(_centerX + Next(-0.4f, 0.4f) * _width, _top + height * Next(0.25f, 0.85f)),
                Next(0.25f, 0.45f) * height,
                Next(0f, 360f),
                Next(70f, 140f),
                Next(-160f, 160f),
                Next(0.35f, 0.6f),
                Next(0.05f, 0.09f) * height);
        }
    }

    private static float Elapsed(in TeleportFrame frame) => frame.IsAppearing ? 1f - frame.Progress : frame.Progress;

    private static Point Small(float x, float y) => new((int)(x / SmokeScale), (int)(y / SmokeScale));

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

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
        _log.Dispose();
        foreach (var mat in new[] { _mask, _inner, _edge, _edgeKernel, _smoke, _alphaSmall, _smokeFull, _alphaFull, _inverse, _sample })
            mat.Dispose();
    }

    private readonly record struct Puff(Point2f Origin, Point2f Direction, float Radius, float Speed, float Delay);

    private readonly record struct Wisp(Point2f Center, float Radius, float Angle, float Span, float Spin, float Flatten, float Thickness);
}
