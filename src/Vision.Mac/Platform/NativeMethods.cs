using System.Runtime.InteropServices;

namespace Vision.Mac.Platform;

/// <summary>Functions exported by Native/visionmac.m.</summary>
internal static unsafe partial class NativeMethods
{
    private const string Library = "visionmac";

    public const int Ok = 0;
    public const int NotFound = 1;
    public const int AccessDenied = 2;
    public const int Disconnected = 4;

    [LibraryImport(Library)]
    public static partial void vm_list_cameras(delegate* unmanaged<nint, byte*, byte*, void> found, nint context);

    [LibraryImport(Library)]
    public static partial int vm_request_camera_access();

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint vm_camera_start(string uid, delegate* unmanaged<nint, byte*, int, int, int, void> onFrame,
        delegate* unmanaged<nint, int, byte*, void> onStopped, nint context, out int result);

    [LibraryImport(Library)]
    public static partial void vm_camera_stop(nint camera);

    [LibraryImport(Library)]
    public static partial nint vm_vcam_open(int width, int height, float fps, out int result);

    [LibraryImport(Library)]
    public static partial int vm_vcam_send(nint camera, byte[] bgr);

    [LibraryImport(Library)]
    public static partial void vm_vcam_close(nint camera);

    [LibraryImport(Library)]
    public static partial int vm_login_item_enabled();

    [LibraryImport(Library)]
    public static partial byte* vm_login_item_set(int enabled);
}
