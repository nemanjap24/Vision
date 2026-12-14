using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class SmokeBurstTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.0;
    private const float SwapAt = 0.06f;
    private const float PuffGrow = 0.07f;
    private const float FadeFrom = 0.3f;
    private const int PuffCount = 22;
    private const float Blur = 12f;
    private const float HighlightBlur = 16f;
    private const float Density = 1.2f;
    private const float MaxOpacity = 0.92f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SmokeScale = 2;

    private static readonly Scalar SmokeBase = new(40, 14, 26);
    private static readonly Scalar SmokeHighlight = new(85, 45, 75);

    private readonly Random _random = new();
    private readonly Size _small = new(W / SmokeScale, H / SmokeScale);
    private readonly Mat _mask = new(H / SmokeScale, W / SmokeScale, MatType.CV_32FC1);
    private readonly Mat _highlight = new(H / SmokeScale, W / SmokeScale, MatType.CV_32FC1);
    private readonly Mat _texture = new();
    private readonly Mat _shade = new();
    private readonly Mat _shade3 = new();
    private readonly Mat _color = new();
    private readonly Mat _color8 = new();
    private readonly Mat _alpha = new();
    private readonly Mat _colorFull = new();
    private readonly Mat _alphaFull = new();
    private readonly Mat _inverse = new();

    private Puff[] _puffs = [];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "bamf";
    public string Name => Loc.T("Style.SmokeBurst");
    public string Glyph => "🌫";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            Spawn();
            _needsMeasure = false;
            _ready = true;
        }

        float t = Elapsed(frame);
        bool personVisible = frame.IsAppearing ? t >= SwapAt : t < SwapAt;
        if (!personVisible)
            weights.SetTo(Scalar.All(0));
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float t = Elapsed(frame);
        float fade = 1f - Smooth((t - FadeFrom) / (1f - FadeFrom));
        if (fade <= 0.01f) return;

        _mask.SetTo(Scalar.All(0));
        _highlight.SetTo(Scalar.All(0));
        bool any = false;

        foreach (var puff in _puffs)
        {
            float grow = EaseOut((t - puff.Delay) / PuffGrow);
            if (grow <= 0) continue;

            float radius = puff.Radius * grow * (1f + 0.8f * t);
            float x = puff.Origin.X + puff.Direction.X * puff.Speed * t;
            float y = puff.Origin.Y + puff.Direction.Y * puff.Speed * t;
            Cv2.Circle(_mask, Small(x, y), (int)(radius / SmokeScale), Scalar.All(1), -1, LineTypes.AntiAlias);
            Cv2.Circle(_highlight, Small(x - 0.25f * radius, y - 0.3f * radius), (int)(radius * 0.6f / SmokeScale), Scalar.All(1), -1, LineTypes.AntiAlias);
            any = true;
        }

        if (!any) return;

        Cv2.GaussianBlur(_mask, _mask, new Size(0, 0), Blur);
        Cv2.GaussianBlur(_highlight, _highlight, new Size(0, 0), HighlightBlur);
        Cv2.Multiply(_highlight, _mask, _highlight);
        Cv2.Multiply(_highlight, _texture, _shade);

        Cv2.CvtColor(_shade, _shade3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_shade3, SmokeHighlight, _color);
        Cv2.Add(_color, SmokeBase, _color);
        _color.ConvertTo(_color8, MatType.CV_8UC3);

        Cv2.Multiply(_mask, _texture, _alpha, Density);
        Cv2.Threshold(_alpha, _alpha, 1, 1, ThresholdTypes.Trunc);
        _alpha.ConvertTo(_alpha, MatType.CV_32F, MaxOpacity * fade);

        Cv2.Resize(_color8, _colorFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_alpha, _alphaFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        _alphaFull.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_colorFull, output, _alphaFull, _inverse, output);
    }

    private void Spawn()
    {
        float height = Math.Max(120f, _bounds.Height);
        _puffs = new Puff[PuffCount];
        for (int i = 0; i < PuffCount; i++)
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            float distance = MathF.Pow((float)_random.NextDouble(), 0.7f);
            _puffs[i] = new Puff(
                new Point2f(
                    _bounds.CenterX + (float)Math.Cos(angle) * distance * _bounds.Width * 0.55f,
                    _bounds.Top + height * 0.5f + (float)Math.Sin(angle) * distance * height * 0.45f),
                new Point2f((float)Math.Cos(angle), (float)Math.Sin(angle) - 0.5f),
                Next(0.12f, 0.24f) * height,
                Next(40f, 120f),
                Next(0f, 0.05f));
        }

        using var coarse = new Mat(H / SmokeScale / 12, W / SmokeScale / 12, MatType.CV_32FC1);
        using var fine = new Mat(H / SmokeScale / 4, W / SmokeScale / 4, MatType.CV_32FC1);
        using var coarseFull = new Mat();
        using var fineFull = new Mat();
        Cv2.Randu(coarse, Scalar.All(0), Scalar.All(1));
        Cv2.Randu(fine, Scalar.All(0), Scalar.All(1));
        Cv2.Resize(coarse, coarseFull, _small, 0, 0, InterpolationFlags.Cubic);
        Cv2.Resize(fine, fineFull, _small, 0, 0, InterpolationFlags.Cubic);
        Cv2.AddWeighted(coarseFull, 0.35, fineFull, 0.3, 0.45, _texture);
        Cv2.Threshold(_texture, _texture, 1, 1, ThresholdTypes.Trunc);
        Cv2.Threshold(_texture, _texture, 0, 0, ThresholdTypes.Tozero);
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
        foreach (var mat in new[] { _mask, _highlight, _texture, _shade, _shade3, _color, _color8, _alpha, _colorFull, _alphaFull, _inverse })
            mat.Dispose();
    }

    private readonly record struct Puff(Point2f Origin, Point2f Direction, float Radius, float Speed, float Delay);
}
