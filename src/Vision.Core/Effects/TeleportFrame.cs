namespace Vision.Desktop.Effects;

public readonly record struct TeleportFrame(bool IsActive, bool IsHidden, float Progress, bool IsAppearing)
{
    public static TeleportFrame None => new(false, false, 0f, false);
    public static TeleportFrame Hidden => new(true, true, 1f, false);

    public static TeleportFrame Vanishing(float progress) => new(true, false, Math.Clamp(progress, 0f, 1f), false);

    public static TeleportFrame Appearing(float progress) => new(true, false, Math.Clamp(progress, 0f, 1f), true);
}
