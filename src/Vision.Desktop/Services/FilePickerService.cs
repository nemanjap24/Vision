using Microsoft.Win32;

namespace Vision.Desktop.Services;

public sealed class FilePickerService : IFilePickerService
{
    public Task<string?> PickFileAsync(string title, string filterName, IReadOnlyList<string> patterns)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filterName + "|" + string.Join(";", patterns) };
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }
}
