using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport.Crows;

public sealed class CrowSprite(Mat color, Mat alpha) : IDisposable
{
    public Mat Color { get; } = color;
    public Mat Alpha { get; } = alpha;

    public void Dispose()
    {
        Color.Dispose();
        Alpha.Dispose();
    }
}

public interface ICrowSprites : IDisposable
{
    IReadOnlyList<CrowSprite> Frames { get; }
}
