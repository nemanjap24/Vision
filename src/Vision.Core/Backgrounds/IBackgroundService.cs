namespace Vision.Desktop.Backgrounds;

public interface IBackgroundSource : IDisposable
{
    byte[]? CurrentFrame { get; }
}