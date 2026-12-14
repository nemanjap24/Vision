using Avalonia.Data;
using Avalonia.Markup.Xaml;

using Vision.Desktop.Localization;

namespace Vision.Mac.Localization;

/// <summary>{loc:T Key} – a text that follows the selected language.</summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding(nameof(LocalizedText.Name)) { Source = new LocalizedText(() => Loc.T(key)), Mode = BindingMode.OneWay };
}
