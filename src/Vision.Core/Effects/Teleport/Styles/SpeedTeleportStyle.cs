using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class SpeedTeleportStyle : ITeleportStyle
{
    private const double Duration = 0.5;
    private const float RunFrom = 0.12f;
    private const float RunLength = 0.4f;
    private const float RunCurve = 1.8f;
    private const float Travel = 0.9f;
    private const float BlurFrom = 0.1f;
    private const float BlurLength = 0.2f;
    private const int MaxBlur = 160;
    private const int MaxStreaks = 14;
    private const float StreakFadeFrom = 0.55f;
    private const int MaxSparks = 6;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar Yellow = new(40, 200, 255);
    private static readonly Scalar Red = new(40, 60, 255);

    private readonly Random _random = new();
    private readonly Mat _moved = new();
    private readonly Mat _movedWeights = new();
    private readonly Mat _layer = new(H, W, MatType.CV_8UC3);
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;
    private float _direction = 1f;

    public string Id => "speed";
    public string Name => Loc.T("Style.Speed");
    public string Glyph => "🏃";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _direction = _bounds.CenterX < W / 2f ? -1f : 1f;
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        float shift = Offset(p);
        int blur = 1 + (int)(MaxBlur * Easing.Smooth((p - BlurFrom) / BlurLength));

        if (MathF.Abs(shift) > 0.5f)
        {
            using var matrix = new Mat(2, 3, MatType.CV_64FC1);
            matrix.Set(0, 0, 1.0); matrix.Set(0, 1, 0.0); matrix.Set(0, 2, (double)shift);
            matrix.Set(1, 0, 0.0); matrix.Set(1, 1, 1.0); matrix.Set(1, 2, 0.0);
            Cv2.WarpAffine(person, _moved, matrix, person.Size());
            Cv2.WarpAffine(weights, _movedWeights, matrix, weights.Size());
            _moved.CopyTo(person);
            _movedWeights.CopyTo(weights);
        }

        if (blur > 1)
        {
            Cv2.Blur(person, person, new Size(blur, 1));
            Cv2.Blur(weights, weights, new Size(blur, 1));
        }
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float trail = Easing.Smooth((p - BlurFrom) / BlurLength) * (1f - Easing.Smooth((p - StreakFadeFrom) / (1f - StreakFadeFrom)));
        float charge = p < RunFrom + 0.03f ? Easing.Smooth(p / RunFrom) : 0f;
        float front = _bounds.CenterX + Offset(p);

        _layer.SetTo(Scalar.All(0));

        int streaks = (int)(MaxStreaks * trail);
        for (int i = 0; i < streaks; i++)
        {
            float y = _bounds.Top + _bounds.Height * (0.05f + (float)_random.NextDouble() * 0.9f);
            float back = front - _direction * (200f + (float)_random.NextDouble() * 700f) * trail;
            var color = _random.NextDouble() < 0.6 ? Yellow : Red;
            LightningBolt.Draw(_layer, new Point2f(back, y), new Point2f(front, y + (float)(_random.NextDouble() * 40 - 20)), _random, 18f, 5, color, 2);
        }

        int sparks = (int)(MaxSparks * charge);
        for (int i = 0; i < sparks; i++)
        {
            var start = new Point2f(
                _bounds.CenterX + (float)(_random.NextDouble() * 2 - 1) * _bounds.Width * 0.5f,
                _bounds.Top + _bounds.Height * (float)_random.NextDouble());
            var end = new Point2f(start.X + (float)(_random.NextDouble() * 120 - 60), start.Y + (float)(_random.NextDouble() * 120 - 60));
            LightningBolt.Draw(_layer, start, end, _random, 20f, 4, Yellow, 2);
        }

        Cv2.Add(output, _layer, output);
        _glow.AddTo(output, _layer, 6);
    }

    private float Offset(float p) =>
        _direction * MathF.Pow(Easing.Smooth((p - RunFrom) / RunLength), RunCurve) * W * Travel;

    public void Dispose()
    {
        _moved.Dispose();
        _movedWeights.Dispose();
        _layer.Dispose();
        _glow.Dispose();
    }
}
