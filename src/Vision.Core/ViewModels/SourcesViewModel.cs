using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Platform;
using Vision.Desktop.Settings;
using Vision.Desktop.Sources;
using Vision.Desktop.Localization;

namespace Vision.Desktop.ViewModels;

public sealed partial class SourcesViewModel(AppSettings settings, IPlatform platform) : ObservableObject
{
    private VideoSourceItem? _selected;
    private bool _refreshing;

    public ObservableCollection<VideoSourceItem> Items { get; } = [VideoSourceItem.Phone];

    public event Action<VideoSourceItem>? SourceChanged;
    public event Action<string>? StatusChanged;

    public VideoSourceItem? SelectedItem
    {
        get => _selected;
        set
        {
            if (_refreshing || value is null || ReferenceEquals(value, _selected)) return;

            _selected = value;
            OnPropertyChanged();
            settings.LastSource = value.Id;
            settings.Save();
            SourceChanged?.Invoke(value);
        }
    }

    public async Task LoadAsync()
    {
        await RefreshAsync();
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.LastSource) ?? VideoSourceItem.Phone;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IReadOnlyList<CameraInfo> cameras;
        try
        {
            cameras = await platform.FindCamerasAsync();
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(Loc.T("Sources.SearchFailed", ex.Message));
            return;
        }

        var selectedId = _selected?.Id;
        _refreshing = true;
        try
        {
            Items.Clear();
            Items.Add(VideoSourceItem.Phone);
            foreach (var camera in cameras)
                Items.Add(new VideoSourceItem(camera.Id, camera.Name, false));
        }
        finally
        {
            _refreshing = false;
        }

        if (selectedId is not null)
        {
            var match = Items.FirstOrDefault(i => i.Id == selectedId);
            if (match is not null)
            {
                _selected = match;
                OnPropertyChanged(nameof(SelectedItem));
            }
            else
            {
                SelectedItem = VideoSourceItem.Phone;
            }
        }

        StatusChanged?.Invoke(cameras.Count switch
        {
            0 => Loc.T("Sources.None"),
            1 => Loc.T("Sources.One"),
            _ => Loc.T("Sources.Many", cameras.Count),
        });
    }
}
