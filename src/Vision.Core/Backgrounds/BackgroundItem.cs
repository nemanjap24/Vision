using Vision.Desktop.Localization;

namespace Vision.Desktop.Backgrounds;

public sealed class BackgroundItem
{
    public static BackgroundItem None { get; } = new() { Name = Loc.T("Backgrounds.None") };

    public required string Name { get; init; }
    public string? FilePath { get; init; }
    public bool IsVideo { get; init; }
    public bool IsUserAdded { get; init; }
    public object? Thumbnail { get; init; }
    public bool IsNone => FilePath is null;
}