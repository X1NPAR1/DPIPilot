namespace DPIPilot.Core;

/// <summary>Uygulama genelinde sabitler ve dosya yolları. Ad yalnızca burada tanımlıdır.</summary>
public static class AppInfo
{
    public const string Name = "DPI Pilot";
    public const string Id = "DPIPilot";
    public const string GoodbyeDpiVersion = "0.2.3rc3";
    public const string GoodbyeDpiSourceUrl = "https://github.com/ValdikSS/GoodbyeDPI";
    public const string GoodbyeDpiReleaseUrl = "https://github.com/ValdikSS/GoodbyeDPI/releases/tag/0.2.3rc3";
    /// <summary>DPI Pilot sürümlerinin yayımlandığı GitHub deposu (otomatik güncelleme buradan yapılır).</summary>
    public const string AppRepo = "X1NPAR1/DPIPilot";
    public const string WinDivertSourceUrl = "https://github.com/basil00/WinDivert";

    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private static string? _dataDir;

    /// <summary>%LocalAppData%\DPIPilot. Testler için değiştirilebilir.</summary>
    public static string DataDir
    {
        get => _dataDir ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Id);
        set => _dataDir = value;
    }

    public static string SettingsPath => Path.Combine(DataDir, "settings.json");
    public static string UserProfilesPath => Path.Combine(DataDir, "profiles.user.json");
    public static string LogDir => Path.Combine(DataDir, "logs");
    public static string BinDir => Path.Combine(DataDir, "bin", GoodbyeDpiVersion);
    public static string BlacklistPath => Path.Combine(DataDir, "blacklist.txt");
    public static string PidFile => Path.Combine(DataDir, "goodbyedpi.pid");
}
