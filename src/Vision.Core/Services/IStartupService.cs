namespace Vision.Desktop.Services;

public interface IStartupService
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}
