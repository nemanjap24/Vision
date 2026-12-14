using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class LightningTeleportStyle : ITeleportStyle
{
    private const double Duration = 0.9;
    private const float StrikeAt = 0.25f;
    private const float StrikeWidth = 0.08f;
    private const float ChargeLength = 0.2f;
    private const float SettleLength = 0.6f;
    private const int MaxArcs = 10;
    private const float BoltSway = 200f;
    private const float BoltDisplacement = 120f;
    private const int BoltDepth = 7;
    private const float ArcReach = 90f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar BoltColor = new(255, 230, 200);
    private static readonly Scalar CoreColor = new(255, 255, 255);
    private static readonly Scalar ArcColor = new(255, 220, 170);
    private static readonly Scalar FlashColor = new(120, 110, 100);

    private readonly Random _random = new();
    private readonly Mat _layer = new(H, W, MatType.CV_8UC3);
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "lightning";
    public string Name => Loc.T("Style.Lightning");
    public string Glyph => "🌩";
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

        if (frame.Progress >= StrikeAt)
            weights.SetTo(Scalar.All(0));
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float strike = Easing.Pulse(p, StrikeAt, StrikeWidth);
        float arcs = p < StrikeAt ? Easing.Smooth(p / ChargeLength) : 1f - Easing.Smooth((p - StrikeAt) / SettleLength);
        var target = new Point2f(_bounds.CenterX, _bounds.Top + _bounds.Height * 0.5f);

        _layer.SetTo(Scalar.All(0));

        if (strike > 0.05f)
        {
            var sky = new Point2f(_bounds.CenterX + (float)(_random.NextDouble() * 2 - 1) * BoltSway, 0);
            LightningBolt.Draw(_layer, sky, target, _random, BoltDisplacement, BoltDepth, BoltColor, 3, CoreColor);
        }

        int count = (int)(MaxArcs * arcs);
        for (int i = 0; i < count; i++)
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            float distance = (0.1f + (float)_random.NextDouble() * 0.5f) * _bounds.Width;
            var start = new Point2f(
                _bounds.CenterX + distance * (float)Math.Cos(angle),
                _bounds.Top + _bounds.Height * (0.1f + (float)_random.NextDouble() * 0.8f));
            var end = new Point2f(start.X + (float)(_random.NextDouble() * 2 - 1) * ArcReach, start.Y + (float)(_random.NextDouble() * 2 - 1) * ArcReach);
            LightningBolt.Draw(_layer, start, end, _random, 25f, 4, ArcColor, 2);
        }

        Cv2.Add(output, _layer, output);
        _glow.AddTo(output, _layer, 10, 2);

        if (strike > 0.01f)
            Cv2.Add(output, new Scalar(FlashColor.Val0 * strike, FlashColor.Val1 * strike, FlashColor.Val2 * strike), output);
    }

    public void Dispose()
    {
        _layer.Dispose();
        _glow.Dispose();
    }
}
