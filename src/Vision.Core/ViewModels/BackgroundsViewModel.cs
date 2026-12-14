using System.Collections.ObjectModel;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Backgrounds;
using Vision.Desktop.Effects.Concealment;
using Vision.Desktop.Segmentation;
using Vision.Desktop.Platform;
using Vision.Desktop.Settings;
using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.ViewModels;

public sealed partial class BackgroundsViewModel(
    FramePipeline pipeline, AppSettings settings, IPlatform platform) : ObservableObject, IDisposable
{
    // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
    // private const int CaptureCountdownSeconds = 3;

    private readonly SemaphoreSlim _applyLock = new(1, 1);
    // private CleanPlateConcealment? _cleanPlate;
    private BackgroundCompositor? _compositor;
    private bool _suppressApply;

    public event Action<string>? StatusChanged;

    public ObservableCollection<BackgroundItem> Items { get; } = [];

    public BackgroundItem? SelectedItem
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && !_suppressApply)
                _ = ApplyAsync(value ?? BackgroundItem.None);
        }
    }

    public bool IsActive => _compositor is not null && SelectedItem is { IsNone: false };

    public void Load()
    {
        foreach (var item in BackgroundLibrary.Load(platform.CreateImage))
            Items.Add(item);

        var last = Items.FirstOrDefault(i =>
            string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase));

        if (last is { IsNone: false })
            SelectedItem = last;
        else
            SelectWithoutApplying(BackgroundItem.None);
    }

    public void Reset()
    {
        SelectWithoutApplying(BackgroundItem.None);
        OnPropertyChanged(nameof(IsActive));
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var path = await platform.FilePicker.PickFileAsync(
            Loc.T("Backgrounds.PickTitle"), Loc.T("Backgrounds.Filter"), BackgroundLibrary.FilePatterns);
        if (path is null) return;

        try
        {
            var item = BackgroundLibrary.Import(path, platform.CreateImage);
            Items.Add(item);
            SelectedItem = item;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusChanged?.Invoke(Loc.T("Backgrounds.AddFailed", ex.Message));
        }
    }

    private async Task ApplyAsync(BackgroundItem item)
    {
        await _applyLock.WaitAsync();
        try
        {
            if (item.IsNone)
            {
                // TODO [DO ROZWOJU] Teleportacja bez własnego tła (niewidzialność) – wyłączona; teleport działa tylko z własnym tłem.
                // Wcześniej kompozytor zostawał w potoku bez tła, żeby teleport działał jako niewidzialność.
                pipeline.SetBackgroundCompositor(null);
                _compositor?.ReplaceBackground(null)?.Dispose();
                Save(null);
                StatusChanged?.Invoke(Loc.T("Backgrounds.Off"));
                return;
            }

            await EnsureCompositorAsync();

            IBackgroundSource source = await Task.Run<IBackgroundSource>(() => item.IsVideo
                ? new VideoBackground(item.FilePath!)
                : new StaticBackground(item.FilePath!));

            _compositor!.ReplaceBackground(source)?.Dispose();
            pipeline.SetBackgroundCompositor(_compositor);

            Save(item.FilePath);
            StatusChanged?.Invoke(Loc.T("Backgrounds.Active", item.Name, _compositor!.Provider));
        }
        catch (Exception ex)
        {
            pipeline.SetBackgroundCompositor(null);
            SelectWithoutApplying(BackgroundItem.None);
            StatusChanged?.Invoke(Loc.T("Backgrounds.SetFailed", ex.Message));
        }
        finally
        {
            OnPropertyChanged(nameof(IsActive));
            _applyLock.Release();
        }
    }

    public async Task ReloadModelAsync()
    {
        await _applyLock.WaitAsync();
        try
        {
            pipeline.SetBackgroundCompositor(null);
            _compositor?.Dispose();
            _compositor = null;
        }
        finally
        {
            _applyLock.Release();
        }

        OnPropertyChanged(nameof(IsActive));
        if (SelectedItem is { IsNone: false } item)
            await ApplyAsync(item);
    }

    private void SelectWithoutApplying(BackgroundItem item)
    {
        _suppressApply = true;
        SelectedItem = item;
        _suppressApply = false;
    }

    private void Save(string? path)
    {
        settings.LastBackground = path;
        settings.Save();
    }

    public void Dispose()
    {
        pipeline.SetBackgroundCompositor(null);
        _compositor?.Dispose();
        _applyLock.Dispose();
    }
    private async Task EnsureCompositorAsync()
    {
        if (_compositor is not null) return;

        StatusChanged?.Invoke(Loc.T("Backgrounds.LoadingModel"));
        var matter = await Task.Run(() => new BackgroundMatter(AppPaths.MattingModel, settings.UseGpu));
        // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
        // _cleanPlate = new CleanPlateConcealment();
        // _cleanPlate.Captured += () => StatusChanged?.Invoke("Tło zapamiętane – wróć do kadru i naciśnij T");
        // _compositor = new BackgroundCompositor(matter, _cleanPlate);
        _compositor = new BackgroundCompositor(matter, new InpaintConcealment());
        StatusChanged?.Invoke(Loc.T("Backgrounds.ModelReady", _compositor.Provider));
    }
    // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
    // [RelayCommand]
    // private async Task CaptureBackgroundAsync()
    // {
    //     if (!await EnsureTeleportReadyAsync()) return;

    //     for (int i = CaptureCountdownSeconds; i > 0; i--)
    //     {
    //         StatusChanged?.Invoke($"Wyjdź z kadru – zapamiętuję tło za {i} s...");
    //         await Task.Delay(TimeSpan.FromSeconds(1));
    //     }

    //     _cleanPlate!.RequestCapture();
    // }

    // public bool HasCleanPlate => _cleanPlate?.HasPhoto == true;

    // TODO [DO ROZWOJU] Teleportacja bez własnego tła (niewidzialność) – wyłączona; teleport działa tylko z własnym tłem.
    // public async Task<bool> EnsureTeleportReadyAsync()
    // {
    //     await _applyLock.WaitAsync();
    //     try
    //     {
    //         await EnsureCompositorAsync();
    //         pipeline.SetBackgroundCompositor(_compositor);
    //         return true;
    //     }
    //     catch (Exception ex)
    //     {
    //         StatusChanged?.Invoke("Nie udało się przygotować teleportacji: " + ex.Message);
    //         return false;
    //     }
    //     finally
    //     {
    //         _applyLock.Release();
    //     }
    // }
}