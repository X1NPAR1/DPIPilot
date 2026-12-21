using System.Globalization;

namespace DPIPilot.Core.Options;

/// <summary>Modeli argüman dizisine çevirir. Asla tek bir komut dizesi birleştirilmez; süreç ArgumentList ile başlatılır.</summary>
public static class ArgumentBuilder
{
    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    public static IReadOnlyList<string> Build(GoodbyeDpiOptions o)
    {
        var a = new List<string>();
        if (o.Mode is { } m) a.Add("-" + I(m));
        if (o.BlockPassiveDpi) a.Add("-p");
        if (o.BlockQuic) a.Add("-q");
        if (o.ReplaceHost) a.Add("-r");
        if (o.RemoveHostSpace) a.Add("-s");
        if (o.MixHostCase) a.Add("-m");
        if (o.HttpFragment is { } f) a.AddRange(["-f", I(f)]);
        if (o.HttpKeepAliveFragment is { } k) a.AddRange(["-k", I(k)]);
        if (o.NoWaitFirstAck) a.Add("-n");
        if (o.HttpsFragment is { } e) a.AddRange(["-e", I(e)]);
        if (o.ExtraMethodSpace) a.Add("-a");
        if (o.HttpAllPorts) a.Add("-w");
        foreach (var p in o.Ports) a.AddRange(["--port", I(p)]);
        foreach (var id in o.IpIds) a.AddRange(["--ip-id", I(id)]);
        if (!string.IsNullOrWhiteSpace(o.DnsAddr)) a.AddRange(["--dns-addr", o.DnsAddr.Trim()]);
        if (o.DnsPort is { } dp) a.AddRange(["--dns-port", I(dp)]);
        if (!string.IsNullOrWhiteSpace(o.DnsV6Addr)) a.AddRange(["--dnsv6-addr", o.DnsV6Addr.Trim()]);
        if (o.DnsV6Port is { } d6) a.AddRange(["--dnsv6-port", I(d6)]);
        if (o.DnsVerbose) a.Add("--dns-verb");
        foreach (var b in o.Blacklists) a.AddRange(["--blacklist", b]);
        if (o.AllowNoSni) a.Add("--allow-no-sni");
        if (o.FragBySni) a.Add("--frag-by-sni");
        if (o.SetTtl is { } ttl) a.AddRange(["--set-ttl", I(ttl)]);
        if (o.AutoTtl) a.Add(string.IsNullOrWhiteSpace(o.AutoTtlValue) ? "--auto-ttl" : "--auto-ttl=" + o.AutoTtlValue.Trim());
        if (o.MinTtl is { } mt) a.AddRange(["--min-ttl", I(mt)]);
        if (o.WrongChecksum) a.Add("--wrong-chksum");
        if (o.WrongSeq) a.Add("--wrong-seq");
        if (o.NativeFrag) a.Add("--native-frag");
        if (o.ReverseFrag) a.Add("--reverse-frag");
        foreach (var h in o.FakeFromHex) a.AddRange(["--fake-from-hex", h.Trim()]);
        foreach (var s in o.FakeWithSni) a.AddRange(["--fake-with-sni", s.Trim()]);
        if (o.FakeGen is { } fg) a.AddRange(["--fake-gen", I(fg)]);
        if (o.FakeResend is { } fr) a.AddRange(["--fake-resend", I(fr)]);
        if (o.MaxPayload) a.Add(o.MaxPayloadValue is { } mp ? "--max-payload=" + I(mp) : "--max-payload");
        return a;
    }

    /// <summary>Görüntüleme/kopyalama için; boşluk içeren argümanlar tırnaklanır.</summary>
    public static string ToDisplayString(IEnumerable<string> args) =>
        string.Join(' ', args.Select(x => x.Contains(' ') || x.Length == 0 ? $"\"{x}\"" : x));

    /// <summary>Profil "saldırganlığı": puanlamada eşit sonuçlarda daha az müdahaleci profil seçilir.</summary>
    public static int Aggressiveness(GoodbyeDpiOptions o)
    {
        var score = o.Mode switch
        {
            null => 0,
            >= 1 and <= 4 => 3,
            5 or 6 or 7 => 5,
            8 => 6,
            _ => 7,
        };
        score += Build(o).Count(x => x.StartsWith('-')) - (o.Mode is null ? 0 : 1);
        if (o.SetTtl is not null) score += 3;  // README: "DANGEROUS"
        if (o.AutoTtl) score += 2;
        if (o.ExtraMethodSpace) score += 2;
        return score;
    }
}
