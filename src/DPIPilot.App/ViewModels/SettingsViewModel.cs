using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.Core;
using DPIPilot.Core.Settings;
using DPIPilot.Startup;

namespace DPIPilot.App.ViewModels;

public sealed record Choice<T>(T Value, string Label);

/// <summary>Ayarlar: her değişiklik anında kaydedilir ve uygulanır (Kaydet düğmesi yok).</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private AppSettings S => _shell.Services.Settings;
    private bool _loading;

    public event EventHandler? AppearanceChanged;
    public event EventHandler? HotkeyChanged;
    public event EventHandler? MonitorChanged;
    /// <summary>"Şimdi kontrol et": App güncelleme denetimini etkileşimli olarak çalıştırır.</summary>
    public event EventHandler? CheckUpdatesRequested;

    public IReadOnlyList<Choice<ThemeMode>> Themes => [new(ThemeMode.System, Loc.T("ThemeSystem")), new(ThemeMode.Light, Loc.T("ThemeLight")), new(ThemeMode.Dark, Loc.T("ThemeDark"))];
    public IReadOnlyList<Choice<string>> Languages { get; } = [new("tr", "Türkçe"), new("en", "English")];
    public IReadOnlyList<Choice<ScanMode>> ScanModes => [new(Core.Settings.ScanMode.Fast, Loc.T("ScanFast")), new(Core.Settings.ScanMode.Thorough, Loc.T("ScanThorough"))];
    public IReadOnlyList<LogLevel> LogLevels { get; } = Enum.GetValues<LogLevel>();

    [ObservableProperty] private Choice<ThemeMode> _theme = null!;
    [ObservableProperty] private Choice<string> _language = null!;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _autoEnableOnStart;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private bool _trayClickToggles;
    [ObservableProperty] private bool _hotkeyEnabled;
    [ObservableProperty] private string _hotkey = "";
    [ObservableProperty] private string? _hotkeyError;
    [ObservableProperty] private bool _notifications;
    [ObservableProperty] private string _targets = "";
    [ObservableProperty] private string _controls = "";
    [ObservableProperty] private double _timeout;
    [ObservableProperty] private Choice<ScanMode> _scanMode = null!;
    [ObservableProperty] private bool _monitorEnabled;
    [ObservableProperty] private bool _autoUpdate;
    [ObservableProperty] private string? _updateStatus;
    [ObservableProperty] private double _monitorInterval;
    [ObservableProperty] private bool _dnsRedirectAuto;
    [ObservableProperty] private string _dnsServer = "";
    [ObservableProperty] private LogLevel _logLevel;
    [ObservableProperty] private string? _startupNote;

    public bool HasDnsChanges => S.DnsChanges.Count > 0;
    public bool HasServiceChanges => S.ServiceChanges.Count > 0;
    public string ServiceChangesText => string.Join(", ", S.ServiceChanges.Select(c => c.ServiceName));

    public SettingsViewModel(ShellViewModel shell)
    {
        _shell = shell;
        Refresh();
    }

    public void Refresh()
    {
        _loading = true;
        Theme = Themes.First(t => t.Value == S.Theme);
        Language = Languages.First(l => l.Value == S.Language);
        StartWithWindows = S.StartWithWindows;
        AutoEnableOnStart = S.AutoEnableOnStart;
        StartMinimized = S.StartMinimized;
        MinimizeToTray = S.MinimizeToTray;
        TrayClickToggles = S.TrayClickToggles;
        HotkeyEnabled = S.HotkeyEnabled;
        Hotkey = S.Hotkey;
        Notifications = S.Notifications;
        Targets = string.Join(Environment.NewLine, S.TestTargets);
        Controls = string.Join(Environment.NewLine, S.ControlTargets);
        Timeout = S.ProbeTimeoutSeconds;
        ScanMode = ScanModes.First(m => m.Value == S.ScanMode);
        MonitorEnabled = S.MonitorEnabled;
        AutoUpdate = S.AutoUpdate;
        MonitorInterval = S.MonitorIntervalMinutes;
        DnsRedirectAuto = S.DnsRedirectAuto;
        DnsServer = $"{S.DnsRedirectAddr}:{S.DnsRedirectPort}";
        LogLevel = S.LogLevel;
        _loading = false;
        OnPropertyChanged(nameof(HasDnsChanges));
        OnPropertyChanged(nameof(HasServiceChanges));
        OnPropertyChanged(nameof(ServiceChangesText));
    }

    private void Save()
    {
        if (_loading) return;
        _shell.Services.SaveSettings();
    }

    partial void OnThemeChanged(Choice<ThemeMode> value) { if (_loading) return; S.Theme = value.Value; Save(); AppearanceChanged?.Invoke(this, EventArgs.Empty); }

    partial void OnLanguageChanged(Choice<string> value)
    {
        if (_loading) return;
        S.Language = value.Value;
        Save();
        Loc.Instance.SetLanguage(value.Value);
        // Seçim listeleri dile bağlı; yeniden yükle.
        OnPropertyChanged(nameof(Themes));
        OnPropertyChanged(nameof(ScanModes));
        Refresh();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading) return;
        try
        {
            if (!Elevation.IsAdministrator) throw new UnauthorizedAccessException(Loc.T("NotAdminMsg"));
            if (value) StartupTask.Enable(Elevation.ExePath); else StartupTask.Disable();
            S.StartWithWindows = value;
            StartupNote = null;
            Save();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or IOException)
        {
            StartupNote = ex.Message;
            _loading = true; StartWithWindows = S.StartWithWindows; _loading = false;
        }
    }

    partial void OnAutoEnableOnStartChanged(bool value) { S.AutoEnableOnStart = value; Save(); }
    partial void OnStartMinimizedChanged(bool value) { S.StartMinimized = value; Save(); }
    partial void OnMinimizeToTrayChanged(bool value) { S.MinimizeToTray = value; Save(); }
    partial void OnTrayClickTogglesChanged(bool value) { S.TrayClickToggles = value; Save(); }
    partial void OnNotificationsChanged(bool value) { S.Notifications = value; Save(); }
    partial void OnHotkeyEnabledChanged(bool value) { if (_loading) return; S.HotkeyEnabled = value; Save(); HotkeyChanged?.Invoke(this, EventArgs.Empty); }

    partial void OnHotkeyChanged(string value)
    {
        if (_loading) return;
        if (!GlobalHotkey.TryParse(value, out _, out _)) { HotkeyError = "Ctrl/Alt/Shift/Win + tuş (örn. Ctrl+Alt+D)"; return; }
        HotkeyError = null;
        S.Hotkey = value.Trim();
        Save();
        HotkeyChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnTargetsChanged(string value) { if (_loading) return; S.TestTargets = SplitDomains(value, S.TestTargets); Save(); }
    partial void OnControlsChanged(string value) { if (_loading) return; S.ControlTargets = SplitDomains(value, S.ControlTargets); Save(); }
    partial void OnTimeoutChanged(double value) { if (_loading) return; S.ProbeTimeoutSeconds = Math.Clamp((int)value, 2, 30); Save(); }
    partial void OnScanModeChanged(Choice<ScanMode> value) { if (_loading) return; S.ScanMode = value.Value; Save(); }
    partial void OnAutoUpdateChanged(bool value) { if (_loading) return; S.AutoUpdate = value; Save(); }
    [RelayCommand] private void CheckUpdates() => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);
    public string GoodbyeDpiCurrent => Core.Updates.GoodbyeDpiUpdater.CurrentVersion;

    partial void OnMonitorEnabledChanged(bool value) { if (_loading) return; S.MonitorEnabled = value; Save(); MonitorChanged?.Invoke(this, EventArgs.Empty); }
    partial void OnMonitorIntervalChanged(double value) { if (_loading) return; S.MonitorIntervalMinutes = Math.Clamp((int)value, 1, 240); Save(); MonitorChanged?.Invoke(this, EventArgs.Empty); }
    partial void OnDnsRedirectAutoChanged(bool value) { S.DnsRedirectAuto = value; Save(); }
    partial void OnLogLevelChanged(LogLevel value) { if (_loading) return; S.LogLevel = value; Log.MinLevel = value; Save(); }

    partial void OnDnsServerChanged(string value)
    {
        if (_loading) return;
        var parts = value.Split(':');
        if (parts.Length == 2 && System.Net.IPAddress.TryParse(parts[0], out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            && int.TryParse(parts[1], out var port) && port is > 0 and < 65536)
        {
            S.DnsRedirectAddr = parts[0];
            S.DnsRedirectPort = port;
            Save();
        }
    }

    private static List<string> SplitDomains(string text, List<string> fallback)
    {
        var list = text.Split(['\r', '\n', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Core.Options.OptionsValidator.IsValidDomain).Distinct().ToList();
        return list.Count > 0 ? list : fallback;
    }

    [RelayCommand] private static void OpenLogs() { Directory.CreateDirectory(AppInfo.LogDir); Process.Start(new ProcessStartInfo(AppInfo.LogDir) { UseShellExecute = true }); }

    [RelayCommand]
    private async Task Reset()
    {
        if (!await _shell.Dialogs.ConfirmAsync(Loc.T("ResetSettings"), Loc.T("ResetSettings") + "?", Loc.T("Yes"), Loc.T("No"))) return;
        if (S.StartWithWindows && Elevation.IsAdministrator) StartupTask.Disable();
        _shell.Services.ResetSettings();
        Loc.Instance.SetLanguage(S.Language);
        Refresh();
        AppearanceChanged?.Invoke(this, EventArgs.Empty);
        HotkeyChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task RestoreDns()
    {
        await _shell.Guard(() => { _shell.Services.RestoreWindowsDns(); return Task.CompletedTask; }, Loc.T("RestoreDns"));
        Refresh();
    }

    [RelayCommand]
    private async Task RestoreServices()
    {
        await _shell.Guard(() => { _shell.Services.RestoreServices(); return Task.CompletedTask; }, Loc.T("RestoreServices"));
        Refresh();
    }
}

public sealed class AboutViewModel
{
    public string AppVersion => $"{AppInfo.Name} {AppInfo.Version}";
    public string GoodbyeDpiVersion => $"GoodbyeDPI {Core.Updates.GoodbyeDpiUpdater.CurrentVersion} · WinDivert";
    public string Runtime => $".NET {Environment.Version}";
    public string Hashes => string.Join(Environment.NewLine, Core.BinaryInstaller.ExpectedHashes.Select(kv => $"{kv.Key}  {kv.Value}"));
    public string GoodbyeDpiLicense => Core.BinaryInstaller.ReadEmbeddedText("DPIPilot.licenses.LICENSE-goodbyedpi.txt");
    public string WinDivertLicense => Core.BinaryInstaller.ReadEmbeddedText("DPIPilot.licenses.LICENSE-windivert.txt");

    public IRelayCommand<string> OpenUrlCommand { get; } = new RelayCommand<string>(u =>
    {
        if (u is not null) Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
    });

    public static string? InformationalVersion => typeof(AboutViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
}
