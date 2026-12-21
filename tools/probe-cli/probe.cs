#:project ../../src/DPIPilot.Probe/DPIPilot.Probe.csproj
#:property TargetFramework=net10.0-windows
#:property TreatWarningsAsErrors=false
#:property PublishAot=false
// Geliştirici aracı: yönetici gerektirmeden mevcut bağlantıda Probe katmanını çalıştırır.
using DPIPilot.Probe;
using DPIPilot.Probe.Dns;

var http = new HttpClient();
var t = TimeSpan.FromSeconds(5);
Console.WriteLine("ISS: " + await IspDetector.DetectAsync(http, default));
Console.WriteLine("Sistem DNS: " + string.Join(", ", DnsClient.GetSystemDnsServers()));
var probe = new HttpsProbe(t);
foreach (var h in new[] { "discord.com", "gateway.discord.gg", "cdn.discordapp.com", "media.discordapp.net", "www.google.com", "www.microsoft.com" })
{
    var r = await probe.ProbeAsync(h, default);
    Console.WriteLine($"{h,-24} {(r.Success ? "OK " : "ERR")} {r.Explain} ip={r.Ip}");
}
var rep = await new DnsDiagnoser(http, t).DiagnoseAsync(["discord.com", "gateway.discord.gg"], default);
foreach (var v in rep.Verdicts) Console.WriteLine($"DNS {v.Host}: engel={v.Blocked} · {v.Reason}");
