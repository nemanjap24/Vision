using System.Diagnostics;
using System.Reflection;
using System.Net.Sockets;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Localization;
using Vision.Desktop.Networking;
using Vision.Desktop.Platform;
using Vision.Desktop.Settings;
using Vision.Desktop.Sources;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;

namespace Vision.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const int VirtualCameraRetrySeconds = 3;

    private readonly IPlatform _platform;
    private readonly FrameReceiver _receiver;
    private DiscoveryResponder? _discovery;
    private readonly FramePipeline _pipeline = new();
    private readonly Timer _statsTimer;
    private volatile bool _disposed;

    private readonly IPreviewSurface _preview;
    private readonly byte[] _previewBuffer = new byte[OutputFormat.BufferSize];
    private readonly byte[] _blankFrame = new byte[OutputFormat.BufferSize];

    private IVirtualCamera? _virtualCamera;
    private int _virtualCameraRetryTicks;
    private int _previewPending;
    private int _frameCount;
    private long _byteCount;
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly SemaphoreSlim _switchLock = new(1, 1);
    private ILocalCamera? _camera;
    private volatile VideoSourceItem _source = VideoSourceItem.Phone;
    private string _phoneStatus = string.Empty;
    private volatile bool _outputEnabled;
    private volatile bool _phoneConnected;
    private volatile bool _cameraRunning;
    private Func<string> _virtualCameraText = () => string.Empty;

    public SourcesViewModel Sources { get; }

    public BackgroundsViewModel Backgrounds { get; }

    public TeleportStylesViewModel TeleportStyles { get; }

    public MainViewModel(IPlatform platform)
    {
        _platform = platform;
        _receiver = new FrameReceiver(platform.FramePorts);
        _preview = platform.CreatePreview();
        Preview = _preview.Image;
        Status = Loc.T("App.Starting");
        Stats = string.Empty;
        VirtualCameraStatus = string.Empty;

        Sources = new SourcesViewModel(_settings, platform);
        Sources.StatusChanged += s => _platform.Post(() => Status = s);
        Sources.SourceChanged += item => _ = SwitchSourceAsync(item);

        Backgrounds = new BackgroundsViewModel(_pipeline, _settings, platform);
        Backgrounds.StatusChanged += s => _platform.Post(() => Status = s);

        TeleportStyles = new TeleportStylesViewModel(_pipeline.Teleport, _settings);
        Backgrounds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackgroundsViewModel.IsActive))
            {
                TeleportCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(TeleportHint));
            }
        };

        _pipeline.StageFailed += message => _platform.Post(() =>
        {
            Backgrounds.Reset();
            Status = message;
        });
        _receiver.FrameReceived += OnFrameReceived;
        _receiver.Connected += () =>
        {
            _phoneConnected = true;
            NotifySourceState();
        };
        _receiver.Disconnected += () =>
        {
            _phoneConnected = false;
            NotifySourceState();
            if (_source.IsPhone)
                ClearOutput();
        };
        _receiver.StatusChanged += s => _platform.Post(() =>
        {
            _phoneStatus = s;
            if (_source.IsPhone)
                Status = s;
        });
        _pipeline.FrameReady += OnFrameComposed;
        _statsTimer = new Timer(_ => _platform.Post(() =>
        {
            if (_disposed) return;
            UpdateStats();
            UpdateVirtualCameraUsage();
        }));
        Loc.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty]
    public partial object Preview { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    public partial string VirtualCameraStatus { get; set; }

    [ObservableProperty]
    public partial bool IsVirtualCameraActive { get; set; }

    /// <summary>Czy kamerę wirtualną używa teraz jakaś aplikacja (Teams, Zoom, Discord...).</summary>
    [ObservableProperty]
    public partial bool IsVirtualCameraInUse { get; set; }

    public string? ActivePanel
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            OnPropertyChanged(nameof(IsPanelOpen));
            OnPropertyChanged(nameof(IsBackgroundsPanel));
            OnPropertyChanged(nameof(IsTeleportPanel));
            OnPropertyChanged(nameof(IsHelpPanel));
            OnPropertyChanged(nameof(IsSettingsPanel));
        }
    }

    public bool IsPanelOpen => ActivePanel is not null;
    public bool IsBackgroundsPanel => ActivePanel == "Backgrounds";
    public bool IsTeleportPanel => ActivePanel == "Teleport";
    public bool IsHelpPanel => ActivePanel == "Help";
    public bool IsSettingsPanel => ActivePanel == "Settings";

    public string TeleportHint => CanTeleport()
        ? Loc.T("Teleport.HintReady")
        : Loc.T("Teleport.HintNeedsBackground");

    public bool MirrorCameras
    {
        get => _settings.MirrorCameras;
        set
        {
            if (_settings.MirrorCameras == value) return;
            _settings.MirrorCameras = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool MirrorPhone
    {
        get => _settings.MirrorPhone;
        set
        {
            if (_settings.MirrorPhone == value) return;
            _settings.MirrorPhone = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => _platform.Startup.IsEnabled;
        set
        {
            try
            {
                _platform.Startup.SetEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                Status = Loc.T("Startup.Failed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized == value) return;
            _settings.StartMinimized = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool RememberSession
    {
        get => _settings.RememberSession;
        set
        {
            if (_settings.RememberSession == value) return;
            _settings.RememberSession = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<LocalizedText> MattingDevices { get; } =
    [
        new(() => Loc.T("Matting.Gpu")),
        new(() => Loc.T("Matting.Cpu")),
    ];

    private static readonly string?[] LanguageCodes = [null, .. Loc.Languages.Select(l => l.Code)];

    public IReadOnlyList<LocalizedText> Languages { get; } =
    [
        new(() => Loc.T("Language.Auto")),
        .. Loc.Languages.Select(l => new LocalizedText(() => l.NativeName)),
    ];

    public int LanguageIndex
    {
        get => Math.Max(0, Array.IndexOf(LanguageCodes, _settings.Language));
        set
        {
            if (value < 0 || value >= LanguageCodes.Length || LanguageCodes[value] == _settings.Language) return;
            _settings.Language = LanguageCodes[value];
            _settings.Save();
            OnPropertyChanged();
            Loc.SetLanguage(_settings.Language);
        }
    }

    public int MattingDeviceIndex
    {
        get => _settings.UseGpu ? 0 : 1;
        set
        {
            if (value < 0) return;
            bool useGpu = value == 0;
            if (_settings.UseGpu == useGpu) return;
            _settings.UseGpu = useGpu;
            _settings.Save();
            OnPropertyChanged();
            _ = Backgrounds.ReloadModelAsync();
        }
    }

    public string AppVersion { get; } = "Vision " + (Assembly.GetEntryAssembly()?
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? string.Empty);

    public void Start()
    {
        if (!_settings.RememberSession)
        {
            _settings.LastBackground = null;
            _settings.LastSource = null;
        }

        StartVirtualCamera();
        StartPhoneServer();
        _statsTimer.Change(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        Backgrounds.Load();
        TeleportStyles.Load();
        _ = Sources.LoadAsync();
    }

    private void StartPhoneServer()
    {
        try
        {
            _receiver.Start();
            _discovery = new DiscoveryResponder(_receiver.Port);
            _discovery.Start();
        }
        catch (SocketException ex)
        {
            _phoneStatus = Loc.T("Phone.Error", ex.Message);
            Status = _phoneStatus;
        }
    }

    [RelayCommand]
    private void RotateRight() => _pipeline.RotateClockwise();

    [RelayCommand]
    private void RotateLeft() => _pipeline.RotateCounterClockwise();

    [RelayCommand]
    private void Mirror() => _pipeline.ToggleMirror();

    [RelayCommand]
    private void ResetImage()
    {
        _pipeline.ResetRotation();
        _pipeline.SetMirror(DefaultMirror(_source));
    }

    [RelayCommand]
    private void TogglePanel(string panel) => ActivePanel = ActivePanel == panel ? null : panel;

    [RelayCommand]
    private void OpenRepository() =>
        Process.Start(new ProcessStartInfo("https://github.com/adamosmanski/Vision") { UseShellExecute = true });

    [RelayCommand]
    private void OpenSupport() =>
        Process.Start(new ProcessStartInfo("https://buycoffee.to/laos144") { UseShellExecute = true });

    private bool DefaultMirror(VideoSourceItem source) => source.IsPhone ? _settings.MirrorPhone : _settings.MirrorCameras;

    private void StartVirtualCamera()
    {
        try
        {
            _virtualCamera = _platform.CreateVirtualCamera();
            _virtualCameraText = () => Loc.T(IsVirtualCameraInUse ? "VirtualCam.InUse" : "VirtualCam.Active");
            IsVirtualCameraActive = true;
        }
        catch (VirtualCameraMissingException)
        {
            _virtualCameraText = () => Loc.T("VirtualCam.Missing");
        }
        catch (InvalidOperationException ex)
        {
            _virtualCameraText = () => Loc.T("VirtualCam.Error", ex.Message);
        }
        VirtualCameraStatus = _virtualCameraText();
    }

    private void OnLanguageChanged()
    {
        VirtualCameraStatus = _virtualCameraText();
        OnPropertyChanged(nameof(TeleportHint));

        if (_source.IsPhone)
            Status = string.IsNullOrEmpty(_phoneStatus) ? Loc.T("Phone.Waiting") : _phoneStatus;
        else if (_camera is not null)
            Status = Loc.T("Camera.Active", _source.Name);
    }

    [RelayCommand(CanExecute = nameof(CanTeleport))]
    private void Teleport() => _pipeline.Teleport.Toggle();

    private bool CanTeleport() => Backgrounds.IsActive;

    // TODO [DO ROZWOJU] Teleportacja bez własnego tła (niewidzialność) – wyłączona; teleport działa tylko z własnym tłem.
    // [RelayCommand]
    // private async Task TeleportAsync()
    // {
    //     if (!await Backgrounds.EnsureTeleportReadyAsync()) return;
    //
    //     // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
    //     // if (Backgrounds.SelectedItem is not { IsNone: false } && !Backgrounds.HasCleanPlate)
    //     //     Status = "Wskazówka: najpierw „Zapamiętaj tło” (Z) – wtedy znikniesz bez śladu";
    //
    //     _pipeline.Teleport.Toggle();
    // }
    private async Task SwitchSourceAsync(VideoSourceItem item)
    {
        await _switchLock.WaitAsync();
        try
        {
            _source = item;
            await StopCameraAsync();
            NotifySourceState();
            ClearOutput();
            _pipeline.ResetRotation();
            _pipeline.SetMirror(DefaultMirror(item));

            if (item.IsPhone)
            {
                Status = string.IsNullOrEmpty(_phoneStatus) ? Loc.T("Phone.Waiting") : _phoneStatus;
                return;
            }

            Status = Loc.T("Camera.Starting", item.Name);
            var camera = _platform.CreateCamera();
            camera.FrameArrived += OnCameraFrame;
            camera.Failed += message =>
            {
                _cameraRunning = false;
                NotifySourceState();
                ClearOutput();
                _platform.Post(() => Status = Loc.T("Camera.Stopped", message));
            };

            try
            {
                await camera.StartAsync(item.Id);
                _camera = camera;
                _cameraRunning = true;
                NotifySourceState();
                Status = Loc.T("Camera.Active", item.Name);
            }
            catch (Exception ex)
            {
                camera.FrameArrived -= OnCameraFrame;
                await camera.DisposeAsync();
                Status = Loc.T("Camera.StartFailed", ex.Message);
            }
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task StopCameraAsync()
    {
        if (_camera is null) return;

        _cameraRunning = false;
        _camera.FrameArrived -= OnCameraFrame;
        await _camera.DisposeAsync();
        _camera = null;
    }

    private void OnCameraFrame(byte[] bgra, int width, int height)
    {
        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);
        _pipeline.SubmitRaw(bgra, width, height);
    }

    private void OnFrameReceived(byte[] jpeg, int deviceRotation)
    {
        if (!_source.IsPhone) return;

        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, jpeg.Length);
        _pipeline.Submit(jpeg, deviceRotation);
    }

    private void OnFrameComposed(byte[] frame)
    {
        // Klatka, która dokończyła się już po rozłączeniu, nie może przywrócić starego obrazu.
        if (!_outputEnabled) return;

        _virtualCamera?.Send(frame);

        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;

        Buffer.BlockCopy(frame, 0, _previewBuffer, 0, OutputFormat.BufferSize);
        _platform.Post(() =>
        {
            if (_outputEnabled)
            {
                Preview = _preview.Write(_previewBuffer);
            }
            Interlocked.Exchange(ref _previewPending, 0);
        });
    }

    /// <summary>Czy wybrane źródło (telefon lub kamera komputera) jest teraz połączone – kropka na pasku stanu.</summary>
    public bool IsSourceConnected => _source.IsPhone ? _phoneConnected : _cameraRunning;

    private void NotifySourceState() =>
        _platform.Post(() => OnPropertyChanged(nameof(IsSourceConnected)));

    // Po rozłączeniu źródła: czarny podgląd (jak przed połączeniem) i czarny obraz w kamerze wirtualnej
    // zamiast ostatniej zamrożonej klatki.
    private void ClearOutput()
    {
        _outputEnabled = false;
        _virtualCamera?.Send(_blankFrame);
        _platform.Post(() => Preview = _preview.Write(_blankFrame));
    }

    private void UpdateVirtualCameraUsage()
    {
        if (_virtualCamera is null)
        {
            if (_platform.RetryVirtualCamera && ++_virtualCameraRetryTicks % VirtualCameraRetrySeconds == 0)
                StartVirtualCamera();
            return;
        }

        bool inUse;
        try
        {
            inUse = _virtualCamera.IsConnected;
        }
        catch (EntryPointNotFoundException)
        {
            // Starsza wersja softcam.dll bez scIsConnected – zostaje sam stan „gotowa”.
            return;
        }

        if (inUse == IsVirtualCameraInUse) return;
        IsVirtualCameraInUse = inUse;
        VirtualCameraStatus = _virtualCameraText();
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        var bytes = Interlocked.Exchange(ref _byteCount, 0); 
        var bandwidth = _source.IsPhone ? $" · {bytes * 8 / 1_000_000.0:F1} Mb/s" : string.Empty;
        Stats = Loc.T("Stats.Format", frames, bandwidth, _pipeline.ProcessingMs, _pipeline.MattingMs);
    }

    public void Dispose()
    {
        _disposed = true;
        _statsTimer.Dispose();
        Loc.LanguageChanged -= OnLanguageChanged;
        if (_camera is { } camera)
        {
            camera.FrameArrived -= OnCameraFrame;
            Task.Run(() => camera.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        _receiver.Dispose();
        _discovery?.Dispose();
        _virtualCamera?.Dispose();
        Backgrounds.Dispose();
        _pipeline.Dispose();
    }
}