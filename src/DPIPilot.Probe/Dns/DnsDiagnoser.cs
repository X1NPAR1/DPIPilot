using System.Net;
using System.Net.Sockets;

namespace DPIPilot.Probe.Dns;

public sealed record DnsVerdict(string Host, bool Blocked, string Reason, DnsAnswer System, DnsAnswer Trusted);

public sealed record DnsReport(IReadOnlyList<DnsVerdict> Verdicts, IReadOnlyList<IPAddress> SystemServers)
{
    public bool AnyBlocked => Verdicts.Any(v => v.Blocked);
}

/// <summary>
/// ISS DNS'i ile güvenilir çözücüleri (DoH + UDP 1.1.1.1/8.8.8.8/9.9.9.9) karşılaştırır.
/// CDN'ler bölgeye göre farklı IP döndürebildiği için "farklı IP" tek başına engel sayılmaz:
/// sistem IP'sine SNI ile bağlanıp sertifika doğrulanır. Geçersiz sertifika = sahte yanıt.
/// </summary>
public sealed class DnsDiagnoser(HttpClient doh, TimeSpan timeout)
{
    public static readonly IPAddress[] TrustedUdp = [IPAddress.Parse("1.1.1.1"), IPAddress.Parse("8.8.8.8"), IPAddress.Parse("9.9.9.9")];
    public const string DohEndpoint = "https://1.1.1.1/dns-query";

    public async Task<DnsReport> DiagnoseAsync(IEnumerable<string> hosts, CancellationToken ct)
    {
        var servers = DnsClient.GetSystemDnsServers();
        var verdicts = new List<DnsVerdict>();
        foreach (var h in hosts)
            verdicts.Add(await DiagnoseHostAsync(h, servers, ct).ConfigureAwait(false));
        return new DnsReport(verdicts, servers);
    }

    public async Task<DnsAnswer> ResolveTrustedAsync(string host, CancellationToken ct)
    {
        var doh1 = await DnsClient.QueryDohAsync(doh, host, DohEndpoint, ct).ConfigureAwait(false);
        if (doh1.HasAddresses) return doh1;
        foreach (var s in TrustedUdp)
        {
            var a = await DnsClient.QueryUdpAsync(host, s, 53, timeout, ct).ConfigureAwait(false);
            if (a.HasAddresses || a.Status == DnsStatus.NxDomain) return a;
        }
        return doh1;
    }

    private async Task<DnsVerdict> DiagnoseHostAsync(string host, IReadOnlyList<IPAddress> servers, CancellationToken ct)
    {
        var trusted = await ResolveTrustedAsync(host, ct).ConfigureAwait(false);
        DnsAnswer sys = new(DnsStatus.Error, [], "sistem", "DNS sunucusu bulunamadı");
        foreach (var s in servers)
        {
            sys = await DnsClient.QueryUdpAsync(host, s, 53, timeout, ct).ConfigureAwait(false);
            if (sys.Status is DnsStatus.Ok or DnsStatus.NxDomain or DnsStatus.Empty) break;
        }

        if (!trusted.HasAddresses)
            return new DnsVerdict(host, false, "Güvenilir DNS'ten yanıt alınamadı; DNS katmanı değerlendirilemedi.", sys, trusted);
        if (sys.Status is DnsStatus.NxDomain or DnsStatus.Empty)
            return new DnsVerdict(host, true, "ISS DNS'i bu alan adını yok sayıyor (NXDOMAIN/boş).", sys, trusted);
        if (!sys.HasAddresses)
            return new DnsVerdict(host, false, $"ISS DNS'ine ulaşılamadı ({sys.Error}).", sys, trusted);
        if (sys.Addresses.Any(IsBogon))
            return new DnsVerdict(host, true, $"ISS DNS'i özel/geçersiz adres döndürdü ({sys.Addresses[0]}).", sys, trusted);
        if (sys.Addresses.Intersect(trusted.Addresses).Any())
            return new DnsVerdict(host, false, "ISS DNS'i ile güvenilir DNS aynı adresi veriyor.", sys, trusted);

        // Farklı IP: CDN farkı mı sahte yanıt mı? Sistem IP'sinde bu alan adı için geçerli sertifika var mı bak.
        var certOk = await HttpsProbe.CertificateMatchesAsync(host, sys.Addresses[0], timeout, ct).ConfigureAwait(false);
        return certOk
            ? new DnsVerdict(host, false, "Adresler farklı ama ISS'nin verdiği adres geçerli sertifika sunuyor (CDN farkı).", sys, trusted)
            : new DnsVerdict(host, true, $"ISS DNS'i yanlış adres veriyor ({sys.Addresses[0]}): sertifika uyuşmuyor.", sys, trusted);
    }

    public static bool IsBogon(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] is 0 or 10 or 127 or >= 224
               || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
               || (b[0] == 169 && b[1] == 254)
               || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
               || (b[0] == 192 && b[1] == 168);
    }
}
