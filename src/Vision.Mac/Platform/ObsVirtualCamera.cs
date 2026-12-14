using Vision.Desktop.Localization;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;

namespace Vision.Mac.Platform;

/// <summary>Feeds the camera extension that ships with OBS Studio ("OBS Virtual Camera").</summary>
public sealed class ObsVirtualCamera : IVirtualCamera
{
    private readonly Lock _lock = new();
    private nint _handle;

    public ObsVirtualCamera()
    {
        _handle = NativeMethods.vm_vcam_open(OutputFormat.Width, OutputFormat.Height, OutputFormat.FrameRate, out int result);
        if (_handle == 0)
        {
            throw result == NativeMethods.NotFound
                ? new VirtualCameraMissingException(Loc.T("VirtualCam.Missing"))
                : new InvalidOperationException(Loc.T("VirtualCam.CreateFailed"));
        }
    }

    // The OBS extension does not tell its feeder whether an app is watching.
    public bool IsConnected => false;

    public void Send(byte[] frame)
    {
        lock (_lock)
        {
            if (_handle != 0)
                NativeMethods.vm_vcam_send(_handle, frame);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_handle == 0) return;
            NativeMethods.vm_vcam_close(_handle);
            _handle = 0;
        }
    }
}
