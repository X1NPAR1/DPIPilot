using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Xml.Linq;
using DPIPilot.Core;

namespace DPIPilot.Startup;

public enum StartupTaskStatus { Missing, Ok, PathMismatch }

/// <summary>
/// "Windows açılınca başlat": oturum açılışında, en yüksek yetkiyle (UAC istemi olmadan) çalışan zamanlanmış görev.
/// Registry Run anahtarı kullanılmaz; o yol yönetici yetkisi gerektiren uygulamalarda her açılışta UAC sorar.
/// </summary>
public static class StartupTask
{
    public const string TaskName = AppInfo.Name;
    public const string StartupArgument = "--startup";
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public static StartupTaskStatus GetStatus(string exePath, out string? registeredPath)
    {
        registeredPath = null;
        var (code, xml) = Run("/Query", "/TN", TaskName, "/XML");
        if (code != 0) return StartupTaskStatus.Missing;
        try
        {
            registeredPath = XDocument.Parse(xml).Descendants(Ns + "Command").FirstOrDefault()?.Value.Trim('"');
        }
        catch (System.Xml.XmlException) { return StartupTaskStatus.Missing; }
        return string.Equals(registeredPath, exePath, StringComparison.OrdinalIgnoreCase)
            ? StartupTaskStatus.Ok : StartupTaskStatus.PathMismatch;
    }

    public static void Enable(string exePath)
    {
        var user = WindowsIdentity.GetCurrent().Name;
        var xml = BuildXml(exePath, user);
        var tmp = Path.Combine(Path.GetTempPath(), $"dpipilot-task-{Guid.NewGuid():N}.xml");
        File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);   // schtasks UTF-16 bekler
        try
        {
            var (code, output) = Run("/Create", "/TN", TaskName, "/XML", tmp, "/F");
            if (code != 0) throw new InvalidOperationException($"Başlangıç görevi oluşturulamadı: {output.Trim()}");
            Log.Info($"Başlangıç görevi oluşturuldu: {exePath}");
        }
        finally { File.Delete(tmp); }
    }

    public static void Disable()
    {
        var (code, output) = Run("/Delete", "/TN", TaskName, "/F");
        if (code != 0 && !output.Contains("cannot find", StringComparison.OrdinalIgnoreCase) && !output.Contains("bulunamıyor", StringComparison.OrdinalIgnoreCase))
            Log.Warn($"Başlangıç görevi silinemedi: {output.Trim()}");
        else Log.Info("Başlangıç görevi silindi.");
    }

    /// <summary>EXE taşındıysa görevi yeni yola günceller. Görev yoksa dokunmaz. Güncellendiyse true.</summary>
    public static bool RepairIfMoved(string exePath)
    {
        if (GetStatus(exePath, out var old) != StartupTaskStatus.PathMismatch) return false;
        Log.Info($"EXE taşınmış ({old} → {exePath}); başlangıç görevi güncelleniyor.");
        Enable(exePath);
        return true;
    }

    internal static string BuildXml(string exePath, string user)
    {
        var u = SecurityElement.Escape(user);
        var e = SecurityElement.Escape(exePath);
        var wd = SecurityElement.Escape(Path.GetDirectoryName(exePath) ?? "");
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>{AppInfo.Name}: oturum açılışında başlar (yönetici yetkisiyle, UAC istemi olmadan).</Description>
                <URI>\{AppInfo.Name}</URI>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{u}</UserId>
                  <Delay>PT5S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{u}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{e}"</Command>
                  <Arguments>{StartupArgument}</Arguments>
                  <WorkingDirectory>{wd}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    private static (int Code, string Output) Run(params string[] args)
    {
        var psi = new ProcessStartInfo("schtasks.exe")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        p.WaitForExit(15_000);
        return (p.ExitCode, stdout.Result + stderr.Result);
    }
}
