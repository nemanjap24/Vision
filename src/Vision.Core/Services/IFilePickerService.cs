namespace Vision.Desktop.Services;

public interface IFilePickerService
{
    /// <param name="patterns">Wildcards such as "*.png".</param>
    Task<string?> PickFileAsync(string title, string filterName, IReadOnlyList<string> patterns);
}
