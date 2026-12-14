using System;
using System.Collections.Generic;
using System.Text;

using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.VirtualCam;

public sealed class SoftcamCamera : IVirtualCamera
{
    private readonly nint _handle;
    private readonly Lock _lock = new();
    private bool _disposed;

    public SoftcamCamera()
    {
        _handle = SoftcamNative.scCreateCamera(OutputFormat.Width, OutputFormat.Height, OutputFormat.FrameRate);
        if (_handle == 0)
            throw new InvalidOperationException(Loc.T("VirtualCam.CreateFailed"));
    }

    public void Send(byte[] frame)
    {
        lock (_lock)
        {
            if (!_disposed)
                SoftcamNative.scSendFrame(_handle, frame);
        }
    }

    /// <summary>Czy jakaś aplikacja (Teams, Zoom, Discord...) pobiera teraz obraz z kamery wirtualnej.</summary>
    public bool IsConnected
    {
        get
        {
            lock (_lock)
            {
                return !_disposed && SoftcamNative.scIsConnected(_handle);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            SoftcamNative.scDeleteCamera(_handle);
        }
    }
}