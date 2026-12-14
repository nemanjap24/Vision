using System.Runtime.InteropServices;

using Vision.Desktop.Localization;
using Vision.Desktop.Sources;

namespace Vision.Mac.Platform;

/// <summary>A camera connected to the Mac (built-in, USB or Continuity), read through AVFoundation.</summary>
public sealed class MacCamera : ILocalCamera
{
    private GCHandle _self;
    private nint _handle;
    private byte[] _buffer = [];

    public event Action<byte[], int, int>? FrameArrived;
    public event Action<string>? Failed;

    public static unsafe IReadOnlyList<CameraInfo> FindAll()
    {
        var cameras = new List<CameraInfo>();
        var context = GCHandle.Alloc(cameras);
        try
        {
            NativeMethods.vm_list_cameras(&OnCameraFound, GCHandle.ToIntPtr(context));
        }
        finally
        {
            context.Free();
        }
        return cameras;
    }

    // Both the permission prompt and starting the session block, so they run off the UI thread.
    public Task StartAsync(string cameraId) => Task.Run(() => Start(cameraId));

    private unsafe void Start(string cameraId)
    {
        if (NativeMethods.vm_request_camera_access() != NativeMethods.Ok)
            throw new InvalidOperationException(Loc.T("Camera.AccessDenied"));

        _self = GCHandle.Alloc(this);
        _handle = NativeMethods.vm_camera_start(cameraId, &OnFrame, &OnStopped, GCHandle.ToIntPtr(_self), out int result);
        if (_handle == 0)
        {
            _self.Free();
            throw new InvalidOperationException(Loc.T(result == NativeMethods.NotFound ? "Camera.Unavailable" : "Camera.OpenFailed"));
        }
    }

    public async ValueTask DisposeAsync()
    {
        var handle = Interlocked.Exchange(ref _handle, 0);
        if (handle == 0) return;

        await Task.Run(() => NativeMethods.vm_camera_stop(handle)).ConfigureAwait(false);
        _self.Free();
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnCameraFound(nint context, byte* uid, byte* name) =>
        ((List<CameraInfo>)GCHandle.FromIntPtr(context).Target!).Add(
            new CameraInfo(Marshal.PtrToStringUTF8((nint)uid)!, Marshal.PtrToStringUTF8((nint)name)!));

    [UnmanagedCallersOnly]
    private static unsafe void OnFrame(nint context, byte* bgra, int width, int height, int stride)
    {
        var camera = (MacCamera)GCHandle.FromIntPtr(context).Target!;
        int row = width * 4;
        if (camera._buffer.Length != row * height)
            camera._buffer = new byte[row * height];

        for (int y = 0; y < height; y++)
            new ReadOnlySpan<byte>(bgra + (long)y * stride, row).CopyTo(camera._buffer.AsSpan(y * row));

        try
        {
            camera.FrameArrived?.Invoke(camera._buffer, width, height);
        }
        catch (Exception ex)
        {
            // An exception must not cross into native code.
            camera.Failed?.Invoke(ex.Message);
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnStopped(nint context, int code, byte* message)
    {
        var camera = (MacCamera)GCHandle.FromIntPtr(context).Target!;
        camera.Failed?.Invoke(code == NativeMethods.Disconnected
            ? Loc.T("Camera.Disconnected")
            : Marshal.PtrToStringUTF8((nint)message) ?? string.Empty);
    }
}
