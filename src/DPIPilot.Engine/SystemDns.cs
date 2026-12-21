using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using DPIPilot.Core;
using DPIPilot.Core.Settings;

namespace DPIPilot.Engine;

/// <summary>Windows DNS'ini (kullanıcı onayıyla) güvenilir sunuculara alır ve tam olarak geri yükler.</summary>
public static class SystemDns
{
    public static IReadOnlyList<DnsChange> Apply(string primary, string secondary)
    {
        var changes = new List<DnsChange>();
        foreach (var nic in ActiveInterfaces())
        {
            var props = nic.GetIPProperties();
            var idx = props.GetIPv4Properties().Index;
            // Statik mi DHCP mi? Registry'deki NameServer boşsa DNS DHCP'den gelir.
            var staticServers = ReadStaticServers(nic.Id);
            changes.Add(new DnsChange { InterfaceIndex = idx, InterfaceAlias = nic.Name, PreviousServers = staticServers });
            Netsh("interface", "ipv4", "set", "dnsservers", $"name={idx}", "source=static", $"address={primary}", "register=primary", "validate=no");
            Netsh("interface", "ipv4", "add", "dnsservers", $"name={idx}", $"address={secondary}", "index=2", "validate=no");
            Log.Info($"DNS değiştirildi: {nic.Name} → {primary}, {secondary} (önceki: {(staticServers.Count == 0 ? "DHCP" : string.Join(", ", staticServers))})");
        }
        Run("ipconfig", "/flushdns");
        return changes;
    }

    public static void Restore(IEnumerable<DnsChange> changes)
    {
        foreach (var c in changes)
        {
            if (c.PreviousServers.Count == 0)
                Netsh("interface", "ipv4", "set", "dnsservers", $"name={c.InterfaceIndex}", "source=dhcp");
            else
            {
                Netsh("interface", "ipv4", "set", "dnsservers", $"name={c.InterfaceIndex}", "source=static", $"address={c.PreviousServers[0]}", "register=primary", "validate=no");
                for (var i = 1; i < c.PreviousServers.Count; i++)
                    Netsh("interface", "ipv4", "add", "dnsservers", $"name={c.InterfaceIndex}", $"address={c.PreviousServers[i]}", $"index={i + 1}", "validate=no");
            }
            Log.Info($"DNS geri yüklendi: {c.InterfaceAlias}");
        }
        Run("ipconfig", "/flushdns");
    }

    private static IEnumerable<NetworkInterface> ActiveInterfaces() =>
        NetworkInterface.GetAllNetworkInterfaces().Where(n =>
            n.OperationalStatus == OperationalStatus.Up
            && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork));

    private static List<string> ReadStaticServers(string interfaceId)
    {
        using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{interfaceId}");
        var v = k?.GetValue("NameServer") as string;
        return string.IsNullOrWhiteSpace(v) ? [] : [.. v.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)];
    }

    private static void Netsh(params string[] args)
    {
        var (code, output) = Run("netsh", args);
        if (code != 0) throw new InvalidOperationException($"netsh başarısız: {output.Trim()}");
    }

    private static (int, string) Run(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit(15_000);
        return (p.ExitCode, o);
    }
}
