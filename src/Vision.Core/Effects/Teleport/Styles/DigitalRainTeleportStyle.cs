using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class DigitalRainTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.0;
    private const float TintLength = 0.12f;
    private const float TintStrength = 0.5f;
    private const float DissolveFrom = 0.12f;
    private const float DissolveLength = 0.48f;
    private const float DissolveEdge = 20f;
    private const float DrainFrom = 0.6f;
    private const float DrainLength = 0.4f;
    private const int CellWidth = 16;
    private const int CellHeight = 22;
    private const string Characters = "0123456789ABCDEFGHKLMNPRSTUXZ=+*<>:";
    private const int RegionGrow = 15;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Columns = W / CellWidth;
    private const int Rows = H / CellHeight;

    private static readonly Scalar Green = new(40, 180, 40);

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly List<Mat> _glyphs = [];
    private readonly (float Speed, float Offset, float Length)[] _columns = new (float, float, float)[Columns];
    private readonly Mat _solid = new(H, W, MatType.CV_8UC3, Green);
    private readonly Mat _ramp = new(H, 1, MatType.CV_32FC1);
    private readonly Mat _rampWide = new();
    private readonly Mat _region = new();
    private readonly Mat _outside = new();
    private readonly Mat _rain = new(H, W, MatType.CV_8UC3);
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public DigitalRainTeleportStyle()
    {
        foreach (char c in Characters)
        {
            using var glyph = new Mat(CellHeight, CellWidth, MatType.CV_8UC1, Scalar.All(0));
            Cv2.PutText(glyph, c.ToString(), new Point(2, CellHeight - 4), HersheyFonts.HersheyPlain, 1.2, Scalar.All(255), 1, LineTypes.AntiAlias);
            var mirrored = new Mat();
            Cv2.Flip(glyph, mirrored, FlipMode.Y);
            Cv2.Threshold(mirrored, mirrored, 80, 255, ThresholdTypes.Binary);
            _glyphs.Add(mirrored);
        }

        for (int i = 0; i < Columns; i++)
            _columns[i] = (Next(300f, 700f), Next(0f, 2000f), Next(10f, 22f));
    }

    public string Id => "rain";
    public string Name => Loc.T("Style.Rain");
    public string Glyph => "🔢";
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
            Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        float tint = Easing.Smooth(p / TintLength);
        if (tint > 0)
            Cv2.AddWeighted(person, 1 - TintStrength * tint, _solid, TintStrength * tint, 0, person);

        float front = _bounds.Top + _bounds.Height * Easing.Smooth((p - DissolveFrom) / DissolveLength);
        if (front > _bounds.Top)
        {
            for (int y = 0; y < H; y++)
                _ramp.Set(y, 0, Math.Clamp((y - front) / DissolveEdge, 0f, 1f));
            Cv2.Repeat(_ramp, 1, W, _rampWide);
            Cv2.Multiply(weights, _rampWide, weights);
        }
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float visible = Easing.Smooth(p / TintLength);
        float drain = _bounds.Top + _bounds.Height * Easing.Smooth((p - DrainFrom) / DrainLength);
        float time = (float)_clock.Elapsed.TotalSeconds;

        _rain.SetTo(Scalar.All(0));

        int first = Math.Max(0, (int)((_bounds.CenterX - _bounds.Width) / CellWidth));
        int last = Math.Min(Columns, (int)((_bounds.CenterX + _bounds.Width) / CellWidth) + 1);

        for (int column = first; column < last; column++)
        {
            var (speed, offset, length) = _columns[column];
            float head = (offset + time * speed) % (H + 400) - 200;

            for (int row = 0; row < Rows; row++)
            {
                int y = row * CellHeight;
                if (y < drain) continue;

                float distance = (head - y) / CellHeight;
                if (distance < 0 || distance > length) continue;

                float brightness = 1f - distance / length;
                var color = distance < 1
                    ? new Scalar(220, 255, 220)
                    : new Scalar(40 * brightness, 230 * brightness, 60 * brightness);

                var glyph = _glyphs[(column * 7 + row * 13 + (int)(time * 10)) % _glyphs.Count];
                using var cell = new Mat(_rain, new Rect(column * CellWidth, y, CellWidth, CellHeight));
                cell.SetTo(color, glyph);
            }
        }

        _rain.SetTo(Scalar.All(0), _outside);
        if (visible < 1)
            _rain.ConvertTo(_rain, -1, visible);

        Cv2.Add(output, _rain, output);
        _glow.AddTo(output, _rain, 4);
    }

    private void Measure(Mat weights)
    {
        _bounds = PersonBounds.Measure(weights);

        Cv2.Threshold(weights, _region, 0.3, 255, ThresholdTypes.Binary);
        _region.ConvertTo(_region, MatType.CV_8UC1);
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(RegionGrow, RegionGrow));
        Cv2.Dilate(_region, _region, kernel);
        Cv2.BitwiseNot(_region, _outside);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        foreach (var glyph in _glyphs)
            glyph.Dispose();
        foreach (var mat in new[] { _solid, _ramp, _rampWide, _region, _outside, _rain })
            mat.Dispose();
        _glow.Dispose();
    }
}
