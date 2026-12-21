using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace DPIPilot.Core.Options;

public static partial class OptionsValidator
{
    [GeneratedRegex("^[0-9a-fA-F]+$")] private static partial Regex HexRx();
    [GeneratedRegex(@"^(?=.{1,253}$)([a-zA-Z0-9]([a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}$")] private static partial Regex DomainRx();
    [GeneratedRegex(@"^\d{1,3}-\d{1,3}-\d{1,3}$")] private static partial Regex AutoTtlRx();

    public static bool IsValidDomain(string s) => DomainRx().IsMatch(s.Trim().TrimEnd('.'));

    /// <summary>Geçersiz değerler için Türkçe hata listesi döner; boş liste = geçerli.</summary>
    public static IReadOnlyList<string> Validate(GoodbyeDpiOptions o)
    {
        var e = new List<string>();
        void Range(int? v, int min, int max, string name)
        {
            if (v is { } x && (x < min || x > max)) e.Add($"{name}: {min}–{max} aralığında olmalı (girilen {x}).");
        }
        Range(o.Mode, 1, 9, "Mod");
        Range(o.HttpFragment, 1, 65535, "-f");
        Range(o.HttpKeepAliveFragment, 1, 65535, "-k");
        Range(o.HttpsFragment, 1, 65535, "-e");
        foreach (var p in o.Ports) Range(p, 1, 65535, "--port");
        foreach (var id in o.IpIds) Range(id, 0, 65535, "--ip-id");
        Range(o.DnsPort, 1, 65535, "--dns-port");
        Range(o.DnsV6Port, 1, 65535, "--dnsv6-port");
        Range(o.SetTtl, 1, 255, "--set-ttl");
        Range(o.MinTtl, 1, 255, "--min-ttl");
        Range(o.FakeGen, 1, 30, "--fake-gen");
        Range(o.FakeResend, 1, 100, "--fake-resend");
        Range(o.MaxPayloadValue, 1, 65535, "--max-payload");

        if (!string.IsNullOrWhiteSpace(o.DnsAddr) &&
            !(IPAddress.TryParse(o.DnsAddr.Trim(), out var v4) && v4.AddressFamily == AddressFamily.InterNetwork))
            e.Add($"--dns-addr geçerli bir IPv4 adresi değil: {o.DnsAddr}");
        if (!string.IsNullOrWhiteSpace(o.DnsV6Addr) &&
            !(IPAddress.TryParse(o.DnsV6Addr.Trim(), out var v6) && v6.AddressFamily == AddressFamily.InterNetworkV6))
            e.Add($"--dnsv6-addr geçerli bir IPv6 adresi değil: {o.DnsV6Addr}");
        if (o.DnsPort is not null && string.IsNullOrWhiteSpace(o.DnsAddr))
            e.Add("--dns-port, --dns-addr olmadan kullanılamaz.");
        if (o.DnsV6Port is not null && string.IsNullOrWhiteSpace(o.DnsV6Addr))
            e.Add("--dnsv6-port, --dnsv6-addr olmadan kullanılamaz.");
        if (o.AutoTtl && !string.IsNullOrWhiteSpace(o.AutoTtlValue) && !AutoTtlRx().IsMatch(o.AutoTtlValue.Trim()))
            e.Add("--auto-ttl değeri 'a1-a2-m' biçiminde olmalı (ör. 1-4-10).");
        if (o.SetTtl is not null && o.AutoTtl)
            e.Add("--set-ttl ve --auto-ttl birlikte kullanılamaz.");
        foreach (var h in o.FakeFromHex)
            if (h.Length % 2 != 0 || !HexRx().IsMatch(h)) e.Add("--fake-from-hex çift uzunlukta onaltılık (hex) olmalı.");
        foreach (var s in o.FakeWithSni)
            if (!IsValidDomain(s)) e.Add($"--fake-with-sni geçerli bir alan adı değil: {s}");
        foreach (var b in o.Blacklists)
            if (b.IndexOfAny(Path.GetInvalidPathChars()) >= 0) e.Add($"--blacklist dosya yolu geçersiz: {b}");
        if (o.AllowNoSni && o.Blacklists.Count == 0)
            e.Add("--allow-no-sni yalnızca blacklist ile anlamlıdır.");
        return e;
    }
}
