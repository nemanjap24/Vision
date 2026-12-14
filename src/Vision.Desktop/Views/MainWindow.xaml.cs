using System.Windows;
using System.Windows.Markup;

using Vision.Desktop.Localization;
using Vision.Desktop.Platform;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

public partial class MainWindow : Window
{
    private const double MaximizedInset = 4;

    private readonly MainViewModel _viewModel = new(new WindowsPlatform());

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;

        if (_viewModel.StartMinimized)
            WindowState = WindowState.Minimized;

        ApplyLanguage();
        Loc.LanguageChanged += ApplyLanguage;

        StateChanged += (_, _) => UpdateMaximizedState();
        Loaded += (_, _) => _viewModel.Start();
        Closed += (_, _) =>
        {
            Loc.LanguageChanged -= ApplyLanguage;
            _viewModel.Dispose();
        };
    }

    // Język okna wpływa na dobór czcionek (np. chińskie vs japońskie znaki) i formatowanie liczb.
    private void ApplyLanguage()
    {
        Language = XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);
        UpdateMaximizedState();
    }

    private void UpdateMaximizedState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        var frame = SystemParameters.WindowResizeBorderThickness;

        RootBorder.Margin = maximized
            ? new Thickness(frame.Left + MaximizedInset, frame.Top + MaximizedInset, frame.Right + MaximizedInset, frame.Bottom + MaximizedInset)
            : new Thickness(0);
        RootBorder.BorderThickness = new Thickness(maximized ? 0 : 1);

        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = Loc.T(maximized ? "Window.Restore" : "Window.Maximize");
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void OnClose(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);
}
