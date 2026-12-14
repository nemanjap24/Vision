namespace Vision.Desktop.VirtualCam;

public interface IVirtualCamera : IDisposable
{
    /// <summary>Sends a BGR24 frame in <see cref="Video.OutputFormat"/> size.</summary>
    void Send(byte[] frame);

    /// <summary>Whether an app is reading the camera now; always false if the platform cannot tell.</summary>
    bool IsConnected { get; }
}

public sealed class VirtualCameraMissingException(string message, Exception? inner = null) : Exception(message, inner);
