#:project ../../src/DPIPilot.Engine/DPIPilot.Engine.csproj
#:property TargetFramework=net10.0-windows
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
// Geliştirici aracı: gerçek goodbyedpi.exe ile motor duman testi. Yöneticiyle çalıştırılırsa başlat/durdur döngüsünü,
// yöneticisiz çalıştırılırsa hata yolunu doğrular.
using System.Diagnostics;
using DPIPilot.Core;
using DPIPilot.Engine;

AppInfo.DataDir = Path.Combine(Path.GetTempPath(), "DPIPilot-smoke");
var exe = new BinaryInstaller().EnsureInstalled();
Console.WriteLine($"İkili doğrulandı: {exe}");
var p = new GoodbyeDpiProcess(exe);
var sw = Stopwatch.StartNew();
try
{
    await p.StartAsync(["-5"], default);
    Console.WriteLine($"BAŞLADI PID={p.ProcessId} ({sw.ElapsedMilliseconds} ms)");
    await Task.Delay(1500);
    sw.Restart();
    await p.StopAsync();
    Console.WriteLine($"DURDU ({sw.ElapsedMilliseconds} ms), çalışıyor={p.IsRunning}, WinDivert={ConflictDetector.WinDivertDriverState()}");
}
catch (DpiStartException ex)
{
    Console.WriteLine($"BEKLENEN HATA ({sw.ElapsedMilliseconds} ms): {ex.Message}");
    Console.WriteLine("goodbyedpi çıktısı:\n" + ex.Output.Trim());
    Console.WriteLine($"Süreç kaldı mı: {Process.GetProcessesByName("goodbyedpi").Any(x => Native(x))}");
}
Console.WriteLine("Çakışmalar:");
foreach (var c in ConflictDetector.Scan()) Console.WriteLine("  " + c.Display);

static bool Native(Process x) { try { return x.MainModule?.FileName.Contains("DPIPilot-smoke") == true; } catch { return false; } }
