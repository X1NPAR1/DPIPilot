using System.Diagnostics;
using System.ServiceProcess;
using DPIPilot.Core;
using DPIPilot.Core.Settings;
using Microsoft.Win32;

namespace DPIPilot.Engine;

public enum ConflictKind { Process, Service, OwnLeftover }

public sealed record Conflict(ConflictKind Kind, string Name, string? Path, int? ProcessId, string? CommandLine, bool IsRunning, string? StartMode)
{
    public string Display => Kind switch
    {
        ConflictKind.Service => $"Windows hizmeti: {Name}{(IsRunning ? " (çalışıyor)" : "")} · {CommandLine}",
        ConflictKind.OwnLeftover => $"Önceki oturumdan kalan GoodbyeDPI (PID {ProcessId})",
        _ => $"Çalışan süreç: {Name} (PID {ProcessId}) · {Path}",
    };
}

/// <summary>
/// WinDivert kullanan diğer araçları (GoodbyeDPI, zapret/winws, SplitWire…) süreç ve hizmet düzeyinde bulur.
/// İki WinDivert tabanlı araç aynı anda çalışırsa paketler iki kez işlenir ve bağlantı bozulur.
/// </summary>
public static class ConflictDetector
{
    private static readonly string[] ProcessNames = ["goodbyedpi", "winws", "zapret", "byedpi", "ciadpi", "spoofdpi", "GoodbyeDPI-Turkey"];
    private static readonly string[] ImageMarkers = ["goodbyedpi", "winws.exe", "zapret", "ciadpi", "byedpi"];
    public static readonly string[] WinDivertServiceNames = ["WinDivert", "WinDivert14", "WinDivert1.4", "WinDivert1.3"];

    public static IReadOnlyList<Conflict> Scan(int? ownPid = null)
    {
        var res = new List<Conflict>();
        var ownBin = Path.GetFullPath(AppInfo.DataDir);
        foreach (var name in ProcessNames)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                using (p)
                {
                    if (p.Id == ownPid) continue;
                    var path = Native.GetProcessPath(p.Id);
                    var own = path is not null && path.StartsWith(ownBin, StringComparison.OrdinalIgnoreCase);
                    res.Add(new Conflict(own ? ConflictKind.OwnLeftover : ConflictKind.Process, p.ProcessName, path, p.Id, null, true, null));
                }
            }
        }
        foreach (var svc in FindServices())
        {
            // Hizmetin süreci yukarıda zaten listelendiyse sürecin kopyasını kaldır, hizmet kaydı daha açıklayıcı.
            if (svc.IsRunning) res.RemoveAll(c => c.Kind == ConflictKind.Process && svc.CommandLine?.Contains(c.Name, StringComparison.OrdinalIgnoreCase) == true);
            res.Add(svc);
        }
        return res;
    }

    private static IEnumerable<Conflict> FindServices()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
        if (root is null) yield break;
        foreach (var name in root.GetSubKeyNames())
        {
            string? image;
            using (var k = root.OpenSubKey(name))
            {
                image = k?.GetValue("ImagePath") as string;
            }
            if (image is null || !ImageMarkers.Any(m => image.Contains(m, StringComparison.OrdinalIgnoreCase))) continue;
            if (image.Contains(AppInfo.Id, StringComparison.OrdinalIgnoreCase)) continue;
            bool running = false;
            string? mode = null;
            try
            {
                using var sc = new ServiceController(name);
                running = sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending;
                mode = sc.StartType.ToString();
            }
            catch (InvalidOperationException) { }
            yield return new Conflict(ConflictKind.Service, name, null, null, image, running, mode);
        }
    }

    /// <summary>Yabancı hizmeti durdurur ve isteğe bağlı devre dışı bırakır; geri alma için önceki durumu döner.</summary>
    public static ServiceChange StopService(string name, bool disable)
    {
        using var sc = new ServiceController(name);
        var change = new ServiceChange
        {
            ServiceName = name,
            PreviousStartMode = sc.StartType.ToString(),
            WasRunning = sc.Status == ServiceControllerStatus.Running,
        };
        if (sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending)
        {
            sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
        }
        if (disable) SetStartMode(name, "disabled");
        Log.Info($"Hizmet durduruldu: {name} (önceki başlangıç: {change.PreviousStartMode}, devre dışı: {disable})");
        return change;
    }

    public static void RestoreService(ServiceChange change)
    {
        var mode = change.PreviousStartMode switch
        {
            nameof(ServiceStartMode.Automatic) => "auto",
            nameof(ServiceStartMode.Manual) => "demand",
            nameof(ServiceStartMode.Disabled) => "disabled",
            _ => "demand",
        };
        SetStartMode(change.ServiceName, mode);
        if (change.WasRunning)
        {
            using var sc = new ServiceController(change.ServiceName);
            if (sc.Status == ServiceControllerStatus.Stopped)
            {
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
            }
        }
        Log.Info($"Hizmet geri yüklendi: {change.ServiceName} ({mode})");
    }

    private static void SetStartMode(string name, string mode)
    {
        var psi = new ProcessStartInfo("sc.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        psi.ArgumentList.Add("config");
        psi.ArgumentList.Add(name);
        psi.ArgumentList.Add("start=");
        psi.ArgumentList.Add(mode);
        using var p = Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit(10_000);
        if (p.ExitCode != 0) throw new InvalidOperationException($"sc config {name} başarısız: {output.Trim()}");
    }

    public static void KillProcess(int pid)
    {
        using var p = Process.GetProcessById(pid);
        p.Kill(entireProcessTree: true);
        p.WaitForExit(5000);
        Log.Info($"Süreç sonlandırıldı: {p.ProcessName} ({pid})");
    }

    /// <summary>Önceki oturumdan kalan kendi GoodbyeDPI süreçlerimizi kapatır (çökme/zorla kapatma sonrası).</summary>
    public static int CleanupOwnLeftovers(int? ownPid = null)
    {
        var count = 0;
        foreach (var c in Scan(ownPid).Where(c => c.Kind == ConflictKind.OwnLeftover && c.ProcessId is not null))
        {
            try { KillProcess(c.ProcessId!.Value); count++; }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
            {
                Log.Warn($"Artakalan süreç kapatılamadı (PID {c.ProcessId})", ex);
            }
        }
        try { File.Delete(AppInfo.PidFile); } catch (IOException) { }
        return count;
    }

    /// <summary>WinDivert sürücüsünün durumunu döner (null = kurulu değil/yüklenmemiş).</summary>
    public static string? WinDivertDriverState()
    {
        foreach (var n in WinDivertServiceNames)
        {
            try
            {
                using var sc = new ServiceController(n);
                return $"{n}: {sc.Status}";
            }
            catch (InvalidOperationException) { }
        }
        return null;
    }
}
