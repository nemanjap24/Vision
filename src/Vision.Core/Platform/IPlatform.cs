using Vision.Desktop.Services;
using Vision.Desktop.Sources;
using Vision.Desktop.VirtualCam;

namespace Vision.Desktop.Platform;

/// <summary>Everything the shared view models need from the operating system and the UI toolkit.</summary>
public interface IPlatform
{
    /// <summary>TCP ports to try for phone video, in order. The phone learns the chosen one from discovery.</summary>
    IReadOnlyList<int> FramePorts { get; }

    /// <summary>Whether the virtual camera can become available while the app is running.</summary>
    bool RetryVirtualCamera { get; }

    IFilePickerService FilePicker { get; }

    IStartupService Startup { get; }

    /// <summary>Queues an action on the UI thread.</summary>
    void Post(Action action);

    IPreviewSurface CreatePreview();

    /// <summary>Decodes a PNG into an image object the UI toolkit can display.</summary>
    object CreateImage(byte[] png);

    Task<IReadOnlyList<CameraInfo>> FindCamerasAsync();

    ILocalCamera CreateCamera();

    /// <exception cref="VirtualCameraMissingException">The virtual camera is not installed.</exception>
    IVirtualCamera CreateVirtualCamera();
}

public interface IPreviewSurface
{
    object Image { get; }

    /// <summary>Draws a BGR24 frame and returns the image to display. Call on the UI thread.</summary>
    object Write(byte[] bgr);
}
