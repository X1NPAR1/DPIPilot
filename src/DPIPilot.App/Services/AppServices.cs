using DPIPilot.App.Infrastructure;
using DPIPilot.Core;
using DPIPilot.Core.Options;
using DPIPilot.Core.Profiles;
using DPIPilot.Core.Settings;
using DPIPilot.Core.Updates;
using DPIPilot.Engine;
using DPIPilot.Probe;
using DPIPilot.Probe.Dns;
using DPIPilot.Startup;

namespace DPIPilot.App.Services;

/// <summary>Uygulamanın kompozisyon kökü: ayarlar, profiller, motor ve ağ testleri burada birleşir.</summary>
public sealed class AppServices : IAsyncDisposable
{
    public AppSettings Settings { get; private set; }
    public ProfileCatalog Catalog { get; }
    public BinaryInstaller Installer { get; } = new();
    public DpiController Controller { get; }
    public HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(10) };
    public IspInfo Isp { get; internal set; } = IspInfo.Unknown;
    public string? StartupProblem { get; private set; }

    public event EventHandler? IspChanged;

    public AppServices()
    {
        Settings = AppSettings.Load();
        Log.MinLevel = Settings.LogLevel;
        Catalog = new ProfileCatalog();
        Controller = new DpiController(() => new GoodbyeDpiProcess(GoodbyeDpiExe));
    }

    /// <summary>Doğrulanmış güncel GoodbyeDPI varsa o, yoksa EXE'ye gömülü resmi sürüm.</summary>
    public string GoodbyeDpiExe => GoodbyeDpiUpdater.UpdatedExePath ?? Installer.EnsureInstalled();

    /// <summary>GoodbyeDPI'yi günceller; DPI açıksa yeni sürümle yeniden başlatır. Kurulan sürümü döndürür.</summary>
    public async Task<string?> UpdateGoodbyeDpiAsync(CancellationToken ct)
    {
        var v = await new GoodbyeDpiUpdater(Http).CheckAndInstallAsync(ct).ConfigureAwait(false);
        if (v is not null && Controller.State == DpiState.On)
        {
            var args = Controller.CurrentArgs;
            await Controller.StopAsync().ConfigureAwait(false);
            await Controller.StartAsync(args, ct).ConfigureAwait(false);
        }
        return v;
    }

    public Profile ActiveProfile => Catalog.Find(Settings.ActiveProfileId) ?? Catalog.Find("tr-mode5") ?? Catalog.All[0];

    /// <summary>Açılış işleri: log temizliği, artakalan süreçler, ikililerin doğrulanması, taşınan EXE için görev onarımı.</summary>
    public void InitializeSync()
    {
        Log.PurgeOld();
        Log.Info($"{AppInfo.Name} {AppInfo.Version} başlıyor (yönetici: {Elevation.IsAdministrator}, exe: {Elevation.ExePath})");
        try
        {
            if (Elevation.IsAdministrator)
            {
                var n = ConflictDetector.CleanupOwnLeftovers(Environment.ProcessId);
                if (n > 0) Log.Info($"Önceki oturumdan kalan {n} GoodbyeDPI süreci kapatıldı.");
            }
            Installer.EnsureInstalled();
        }
        catch (Exception ex)
        {
            StartupProblem = ex.Message;
            Log.Error("Açılış hazırlığı başarısız", ex);
        }
        if (Elevation.IsAdministrator && Settings.StartWithWindows)
        {
            try
            {
                if (StartupTask.GetStatus(Elevation.ExePath, out _) == StartupTaskStatus.Missing) StartupTask.Enable(Elevation.ExePath);
                else StartupTask.RepairIfMoved(Elevation.ExePath);
            }
            catch (Exception ex) { Log.Warn("Başlangıç görevi doğrulanamadı", ex); }
        }
    }

    public async Task DetectIspAsync(CancellationToken ct = default)
    {
        Isp = await IspDetector.DetectAsync(Http, ct).ConfigureAwait(false);
        Log.Info($"ISS: {Isp.Name} (AS{Isp.Asn}, {Isp.RawName})");
        IspChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveSettings() => Settings.Save();

    public void ResetSettings()
    {
        var keepChanges = (Settings.ServiceChanges, Settings.DnsChanges);
        Settings = new AppSettings { ServiceChanges = keepChanges.ServiceChanges, DnsChanges = keepChanges.DnsChanges };
        Settings.Save();
    }

    /// <summary>Profil argümanları + (açıksa) blacklist dosyası. Dosya her başlatmada ayarlardan yeniden yazılır.</summary>
    public IReadOnlyList<string> BuildArgs(Profile p)
    {
        var opt = ArgumentParser.Parse(p.Args);
        if (Settings.UseBlacklist && Settings.BlacklistDomains.Count > 0)
        {
            Directory.CreateDirectory(AppInfo.DataDir);
            File.WriteAllLines(AppInfo.BlacklistPath, Settings.BlacklistDomains
                .Select(d => d.Trim().ToLowerInvariant()).Where(OptionsValidator.IsValidDomain).Distinct());
            opt.Blacklists.Add(AppInfo.BlacklistPath);
        }
        var errors = OptionsValidator.Validate(opt);
        if (errors.Count > 0) throw new ArgumentException(string.Join(Environment.NewLine, errors));
        return ArgumentBuilder.Build(opt);
    }

    public IReadOnlyList<Conflict> ScanConflicts() =>
        ConflictDetector.Scan(Controller.ProcessId).Where(c => c.Kind != ConflictKind.OwnLeftover && (c.IsRunning || c.Kind == ConflictKind.Process)).ToList();

    public void ResolveConflict(Conflict c)
    {
        switch (c.Kind)
        {
            case ConflictKind.Service:
                var change = ConflictDetector.StopService(c.Name, disable: true);
                if (!Settings.ServiceChanges.Any(x => x.ServiceName == change.ServiceName)) Settings.ServiceChanges.Add(change);
                SaveSettings();
                break;
            case ConflictKind.Process when c.ProcessId is { } pid:
                ConflictDetector.KillProcess(pid);
                break;
        }
    }

    public void RestoreServices()
    {
        foreach (var c in Settings.ServiceChanges.ToList())
        {
            ConflictDetector.RestoreService(c);
            Settings.ServiceChanges.Remove(c);
        }
        SaveSettings();
    }

    public void ApplyWindowsDns()
    {
        if (Settings.DnsChanges.Count > 0) return;   // zaten değiştirilmiş; ilk orijinali koru
        Settings.DnsChanges = [.. SystemDns.Apply("1.1.1.1", "1.0.0.1")];
        SaveSettings();
    }

    public void RestoreWindowsDns()
    {
        SystemDns.Restore(Settings.DnsChanges);
        Settings.DnsChanges.Clear();
        SaveSettings();
    }

    public async Task EnableAsync(Profile? profile = null, CancellationToken ct = default)
    {
        var p = profile ?? ActiveProfile;
        if (profile is not null && Settings.ActiveProfileId != p.Id)
        {
            Settings.ActiveProfileId = p.Id;
            SaveSettings();
        }
        _ = GoodbyeDpiExe;
        await Controller.StartAsync(BuildArgs(p), ct).ConfigureAwait(false);
    }

    public Task DisableAsync() => Controller.StopAsync();

    public HttpsProbe CreateProbe() => new(TimeSpan.FromSeconds(Settings.ProbeTimeoutSeconds));

    public async Task<IReadOnlyList<TargetResult>> QuickTestAsync(CancellationToken ct)
    {
        var probe = CreateProbe();
        var tasks = Settings.TestTargets.Concat(Settings.ControlTargets).Select(h => probe.ProbeAsync(h, ct));
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>Tek profili test eder: DPI açıksa geçici olarak kapatır, profili dener, önceki durumu geri yükler.</summary>
    public async Task<ProfileTestResult> TestProfileAsync(Profile p, CancellationToken ct)
    {
        var wasOn = Controller.State == DpiState.On;
        var prevArgs = Controller.CurrentArgs;
        if (wasOn) await Controller.StopAsync().ConfigureAwait(false);
        try
        {
            await using var proc = new GoodbyeDpiProcess(GoodbyeDpiExe);
            await proc.StartAsync(BuildArgs(p), ct).ConfigureAwait(false);
            await Task.Delay(800, ct).ConfigureAwait(false);
            var results = await QuickTestAsync(ct).ConfigureAwait(false);
            var ok = results.All(r => r.Success);
            var lat = results.Where(r => r.LatencyMs is not null).Select(r => r.LatencyMs!.Value).DefaultIfEmpty().Average();
            var res = new ProfileTestResult
            {
                At = DateTime.Now, Passed = ok, AvgLatencyMs = ok ? (int)lat : null, Isp = Isp.Name,
                Summary = string.Join(" · ", results.Select(r => $"{r.Host} {(r.Success ? "✓" : "✗")}")),
            };
            Catalog.RecordResult(p.Id, res);
            return res;
        }
        finally
        {
            if (wasOn) await Controller.StartAsync(prevArgs, CancellationToken.None).ConfigureAwait(false);
        }
    }

    public AutoFinder CreateFinder()
    {
        var timeout = TimeSpan.FromSeconds(Settings.ProbeTimeoutSeconds);
        var diag = new DnsDiagnoser(Http, timeout);
        return new AutoFinder(
            () => new GoodbyeDpiProcess(GoodbyeDpiExe),
            CreateProbe(),
            InternetCheckAsync,
            async ct => { await DetectIspAsync(ct).ConfigureAwait(false); return Isp; },
            diag.DiagnoseAsync);
    }

    public FinderOptions FinderOptions(ScanMode mode) => new()
    {
        Targets = Settings.TestTargets, Controls = Settings.ControlTargets, Mode = mode,
        DnsRedirectAuto = Settings.DnsRedirectAuto, DnsRedirectAddr = Settings.DnsRedirectAddr, DnsRedirectPort = Settings.DnsRedirectPort,
    };

    private static async Task<bool> InternetCheckAsync(CancellationToken ct)
    {
        foreach (var ip in new[] { "1.1.1.1", "8.8.8.8" })
        {
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(4));
                await tcp.ConnectAsync(System.Net.IPAddress.Parse(ip), 443, cts.Token).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException || (ex is OperationCanceledException && !ct.IsCancellationRequested)) { }
        }
        return false;
    }

    public async ValueTask DisposeAsync()
    {
        await Controller.DisposeAsync().ConfigureAwait(false);
        Http.Dispose();
    }
}
