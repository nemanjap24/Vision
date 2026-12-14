using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Vision.Desktop.Localization;
using Vision.Desktop.Settings;
using Vision.Mac.Views;

namespace Vision.Mac;

public sealed class App : Application
{
    public override void Initialize()
    {
        Loc.Initialize(AppSettings.Load().Language);
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}
