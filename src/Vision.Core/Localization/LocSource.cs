using System.ComponentModel;

namespace Vision.Desktop.Localization;

/// <summary>Źródło wiązań dla {loc:T}; po zmianie języka odświeża wszystkie teksty w widoku.</summary>
public sealed class LocSource : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllItems = new("Item[]");

    public static LocSource Instance { get; } = new();

    public string this[string key] => Loc.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Refresh() => PropertyChanged?.Invoke(this, AllItems);
}
