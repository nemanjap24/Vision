using CommunityToolkit.Mvvm.ComponentModel;

namespace Vision.Desktop.Localization;

/// <summary>Element listy z nazwą, która odświeża się po zmianie języka (razem z innymi tekstami elementu).</summary>
public class LocalizedText : ObservableObject
{
    private readonly Func<string> _name;

    public LocalizedText(Func<string> name)
    {
        _name = name;
        Loc.LanguageChanged += () => OnPropertyChanged(string.Empty);
    }

    public string Name => _name();

    public override string ToString() => Name;
}
