using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport;

public readonly record struct PersonBounds(float CenterX, float Top, float Bottom, float Width)
{
    private const int Scale = 4;

    public float Height => Bottom - Top;

    public static PersonBounds Default => new(OutputFormat.Width / 2f, OutputFormat.Height * 0.25f, OutputFormat.Height, OutputFormat.Width * 0.3f);

    public static PersonBounds Measure(Mat weights)
    {
        using var small = new Mat();
        using var inside = new Mat();
        Cv2.Resize(weights, small, new Size(weights.Cols / Scale, weights.Rows / Scale), 0, 0, InterpolationFlags.Area);
        Cv2.Threshold(small, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
            return Default;

        var moments = Cv2.Moments(inside, true);
        float centerX = (float)(moments.M10 / moments.M00) * Scale;
        return new PersonBounds(centerX, box.Top * Scale, box.Bottom * Scale, box.Width * Scale);
    }
}
