using CommunityToolkit.Mvvm.ComponentModel;

using Vision.Desktop.Localization;

namespace Vision.Desktop.Sources;

public sealed class VideoSourceItem : ObservableObject
{
    public const string PhoneId = "phone";

    public VideoSourceItem(string id, string name, bool isPhone)
    {
        Id = id;
        CameraName = name;
        IsPhone = isPhone;

        if (isPhone)
            Loc.LanguageChanged += () => OnPropertyChanged(nameof(Name));
    }

    public static VideoSourceItem Phone { get; } = new(PhoneId, string.Empty, true);

    public string Id { get; }

    public bool IsPhone { get; }

    private string CameraName { get; }

    public string Name => IsPhone ? Loc.T("Source.Phone") : CameraName;

    public override bool Equals(object? obj) => obj is VideoSourceItem other && other.Id == Id;

    public override int GetHashCode() => Id.GetHashCode();
}
