using OpenCvSharp;

namespace Vision.Desktop.Video;

public static class ImageFit
{
    public static void Cover(Mat source, Mat destination, int width, int height)
    {
        double scale = Math.Max((double)width / source.Width, (double)height / source.Height);
        int scaledWidth = Math.Max(width, (int)Math.Ceiling(source.Width * scale));
        int scaledHeight = Math.Max(height, (int)Math.Ceiling(source.Height * scale));

        using var scaled = new Mat();
        Cv2.Resize(source, scaled, new Size(scaledWidth, scaledHeight), 0, 0,
            scale < 1 ? InterpolationFlags.Area : InterpolationFlags.Linear);

        var crop = new Rect((scaledWidth - width) / 2, (scaledHeight - height) / 2, width, height);
        using var cropped = new Mat(scaled, crop);
        cropped.CopyTo(destination);
    }
}