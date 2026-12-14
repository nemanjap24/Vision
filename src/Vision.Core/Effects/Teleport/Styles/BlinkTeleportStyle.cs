using OpenCvSharp;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class BlinkTeleportStyle : ITeleportStyle
{
    private const double Duration = 0.4;
    private const float MaxShift = 90f;
    private const int MinStrip = 3;
    private const int MaxStrip = 18;
    private const int MaxStreak = 60;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Random _random = new();
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _columnOffset = new(1, W, MatType.CV_32FC1);
    private readonly Mat _columnAlpha = new(1, W, MatType.CV_32FC1);
    private readonly Mat _offsetTall = new();
    private readonly Mat _alphaTall = new();
    private readonly Mat _mapY = new();
    private readonly Mat _shredded = new();
    private readonly Mat _shreddedWeights = new();

    public BlinkTeleportStyle()
    {
        var xs = new float[W * H];
        var ys = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                xs[y * W + x] = x;
                ys[y * W + x] = y;
            }

        using (var gx = Mat.FromPixelData(H, W, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(H, W, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
    }

    public string Id => "blink";
    public string Name => Loc.T("Style.Blink");
    public string Glyph => "⚡";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) { }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        float s = frame.Progress;
        if (s <= 0f) return;

        float shift = MaxShift * s * MathF.Sqrt(s);
        float dropChance = 0.85f * s * s;
        float fade = 1f - s * s * s;

        int x = 0;
        while (x < W)
        {
            int width = _random.Next(MinStrip, MaxStrip + 1);
            float offset = (float)(_random.NextDouble() * 2 - 1) * shift;
            float alpha = _random.NextDouble() < dropChance ? 0f : fade;

            for (int column = x; column < Math.Min(x + width, W); column++)
            {
                _columnOffset.Set(0, column, offset);
                _columnAlpha.Set(0, column, alpha);
            }
            x += width;
        }

        Cv2.Repeat(_columnOffset, H, 1, _offsetTall);
        Cv2.Subtract(_gridY, _offsetTall, _mapY);
        Cv2.Remap(person, _shredded, _gridX, _mapY, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.Remap(weights, _shreddedWeights, _gridX, _mapY, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));

        int streak = 1 + (int)(MaxStreak * s);
        if (streak > 1)
        {
            var kernel = new Size(1, streak);
            Cv2.Blur(_shredded, _shredded, kernel);
            Cv2.Blur(_shreddedWeights, _shreddedWeights, kernel);
        }

        Cv2.Repeat(_columnAlpha, H, 1, _alphaTall);
        Cv2.Multiply(_shreddedWeights, _alphaTall, weights);
        _shredded.CopyTo(person);
    }

    public void Overlay(Mat output, in TeleportFrame frame) { }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridX, _gridY, _columnOffset, _columnAlpha, _offsetTall, _alphaTall, _mapY, _shredded, _shreddedWeights })
            mat.Dispose();
    }
}
