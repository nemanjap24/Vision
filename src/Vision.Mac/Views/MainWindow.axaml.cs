using Avalonia.Controls;
using Avalonia.Input;

using Vision.Desktop.ViewModels;
using Vision.Mac.Platform;

namespace Vision.Mac.Views;

public sealed partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel = new MainViewModel(new MacPlatform(this));

        if (_viewModel.StartMinimized)
            WindowState = WindowState.Minimized;

        Opened += (_, _) => _viewModel.Start();
        Closed += (_, _) => _viewModel.Dispose();
    }

    private void OnTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        if (e.ClickCount == 2)
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        else
            BeginMoveDrag(e);
    }
}
