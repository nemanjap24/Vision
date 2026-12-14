using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport;

public sealed class Glow : IDisposable
{
    private const int Scale = 4;

    private readonly Mat _small = new();
    private readonly Mat _full = new();

    public void AddTo(Mat output, Mat layer, double sigma, int times = 1)
    {
        Cv2.Resize(layer, _small, new Size(layer.Cols / Scale, layer.Rows / Scale), 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(_small, _small, new Size(0, 0), sigma / Scale);
        Cv2.Resize(_small, _full, output.Size(), 0, 0, InterpolationFlags.Linear);
        for (int i = 0; i < times; i++)
            Cv2.Add(output, _full, output);
    }

    public void Dispose()
    {
        _small.Dispose();
        _full.Dispose();
    }
}
