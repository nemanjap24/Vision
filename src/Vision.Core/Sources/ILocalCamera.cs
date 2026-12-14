namespace Vision.Desktop.Sources;

public sealed record CameraInfo(string Id, string Name);

public interface ILocalCamera : IAsyncDisposable
{
    /// <summary>Tightly packed BGRA pixels, width, height. The buffer is reused after the handler returns.</summary>
    event Action<byte[], int, int>? FrameArrived;

    event Action<string>? Failed;

    Task StartAsync(string cameraId);
}
