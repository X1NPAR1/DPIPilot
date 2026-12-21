namespace DPIPilot.Core.Settings;

public enum ThemeMode { System, Light, Dark }
public enum ScanMode { Fast, Thorough }

public sealed class DetectionRecord
{
    public string? Isp { get; set; }
    public DateTime At { get; set; }
    public string? ProfileId { get; set; }
    public string? CommandLine { get; set; }
}

/// <summary>Programın yaptığı ve geri alınabilmesi gereken bir sistem değişikliği.</summary>
public sealed class ServiceChange
{
    public string ServiceName { get; set; } = "";
    public string PreviousStartMode { get; set; } = "";
    public bool WasRunning { get; set; }
}

public sealed class DnsChange
{
    public int InterfaceIndex { get; set; }
    public string InterfaceAlias { get; set; } = "";
    /// <summary>Boş liste = önceden DHCP'den alınıyordu.</summary>
    public List<string> PreviousServers { get; set; } = [];
}

public sealed class AppSettings
{
    public static readonly string[] DefaultTargets = ["discord.com", "gateway.discord.gg", "cdn.discordapp.com", "media.discordapp.net"];
    public static readonly string[] DefaultControls = ["www.google.com", "www.microsoft.com"];
    public static readonly string[] DefaultBlacklist =
    [
        "discord.com", "discord.gg", "discordapp.com", "discordapp.net", "discord.media",
        "discordcdn.com", "discord.dev", "discord.new", "discord.gift", "discordstatus.com", "dis.gd",
    ];

    // Genel
    public string Language { get; set; } = "tr";
    public ThemeMode Theme { get; set; } = ThemeMode.System;
    public bool StartWithWindows { get; set; }
    public bool AutoEnableOnStart { get; set; } = true;
    public bool StartMinimized { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool TrayClickToggles { get; set; } = true;
    public bool HotkeyEnabled { get; set; } = true;
    public string Hotkey { get; set; } = "Ctrl+Alt+D";
    public bool Notifications { get; set; } = true;
    public bool AskOnExit { get; set; } = true;

    // Profil
    public string ActiveProfileId { get; set; } = "tr-mode5";
    public bool UseBlacklist { get; set; }
    public List<string> BlacklistDomains { get; set; } = [.. DefaultBlacklist];

    // Otomatik bulucu
    public List<string> TestTargets { get; set; } = [.. DefaultTargets];
    public List<string> ControlTargets { get; set; } = [.. DefaultControls];
    public int ProbeTimeoutSeconds { get; set; } = 5;
    public ScanMode ScanMode { get; set; } = ScanMode.Fast;
    public DetectionRecord? LastDetection { get; set; }

    // DNS
    /// <summary>DNS engeli tespit edilirse adaylar DNS yönlendirmeli varyantlarla da denenir.</summary>
    public bool DnsRedirectAuto { get; set; } = true;
    public string DnsRedirectAddr { get; set; } = "77.88.8.8";
    public int DnsRedirectPort { get; set; } = 1253;

    // İzleme
    public bool MonitorEnabled { get; set; }
    public int MonitorIntervalMinutes { get; set; } = 10;

    // Güncelleme
    /// <summary>Her açılışta GitHub'daki en son DPI Pilot ve GoodbyeDPI sürümü kontrol edilip kurulur.</summary>
    public bool AutoUpdate { get; set; } = true;

    // Gelişmiş
    public LogLevel LogLevel { get; set; } = LogLevel.Info;

    // Geri alınabilir sistem değişiklikleri
    public List<ServiceChange> ServiceChanges { get; set; } = [];
    public List<DnsChange> DnsChanges { get; set; } = [];

    public static AppSettings Load() => Sanitize(JsonFileStore.Load<AppSettings>(AppInfo.SettingsPath));
    public void Save() => JsonFileStore.Save(AppInfo.SettingsPath, this);

    private static AppSettings Sanitize(AppSettings s)
    {
        s.ProbeTimeoutSeconds = Math.Clamp(s.ProbeTimeoutSeconds, 2, 30);
        s.MonitorIntervalMinutes = Math.Clamp(s.MonitorIntervalMinutes, 1, 240);
        if (s.TestTargets.Count == 0) s.TestTargets = [.. DefaultTargets];
        if (s.ControlTargets.Count == 0) s.ControlTargets = [.. DefaultControls];
        if (s.Language is not ("tr" or "en")) s.Language = "tr";
        return s;
    }
}
