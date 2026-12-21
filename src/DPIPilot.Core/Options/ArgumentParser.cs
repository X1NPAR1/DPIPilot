using System.Globalization;
using System.Text;

namespace DPIPilot.Core.Options;

public sealed class ArgumentParseException(string message) : FormatException(message);

/// <summary>
/// GoodbyeDPI argümanlarını (getopt uyumlu: "-e 2", "-e2", "--x=v", "--x v") modele çevirir.
/// Topluluk .cmd satırlarını ve profiles.json içeriğini içe aktarmak için kullanılır.
/// </summary>
public static class ArgumentParser
{
    private static readonly HashSet<char> ShortWithValue = ['f', 'k', 'e'];

    public static GoodbyeDpiOptions Parse(IEnumerable<string> args)
    {
        var o = new GoodbyeDpiOptions();
        var list = args.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var tok = list[i];
            if (tok.StartsWith("--", StringComparison.Ordinal))
            {
                var eq = tok.IndexOf('=');
                var name = eq > 0 ? tok[2..eq] : tok[2..];
                var inline = eq > 0 ? tok[(eq + 1)..] : null;
                string Req()
                {
                    if (inline is not null) return inline;
                    if (i + 1 >= list.Count) throw new ArgumentParseException($"--{name} bir değer bekliyor.");
                    return list[++i];
                }
                string? Opt()
                {
                    if (inline is not null) return inline;
                    // İsteğe bağlı değer ayrı argüman olarak da verilebilir: '-' ile başlamayan sonraki öğe değerdir.
                    if (i + 1 < list.Count && !list[i + 1].StartsWith('-')) return list[++i];
                    return null;
                }
                switch (name)
                {
                    case "port": o.Ports.Add(Int(Req(), name)); break;
                    case "ip-id": o.IpIds.Add(Int(Req(), name)); break;
                    case "dns-addr": o.DnsAddr = Req(); break;
                    case "dns-port": o.DnsPort = Int(Req(), name); break;
                    case "dnsv6-addr": o.DnsV6Addr = Req(); break;
                    case "dnsv6-port": o.DnsV6Port = Int(Req(), name); break;
                    case "dns-verb": o.DnsVerbose = true; break;
                    case "blacklist": o.Blacklists.Add(Req()); break;
                    case "allow-no-sni": o.AllowNoSni = true; break;
                    case "frag-by-sni": o.FragBySni = true; break;
                    case "set-ttl": o.SetTtl = Int(Req(), name); break;
                    case "auto-ttl": o.AutoTtl = true; o.AutoTtlValue = Opt(); break;
                    case "min-ttl": o.MinTtl = Int(Req(), name); break;
                    case "wrong-chksum": o.WrongChecksum = true; break;
                    case "wrong-seq": o.WrongSeq = true; break;
                    case "native-frag": o.NativeFrag = true; break;
                    case "reverse-frag": o.ReverseFrag = true; break;
                    case "fake-from-hex": o.FakeFromHex.Add(Req()); break;
                    case "fake-with-sni": o.FakeWithSni.Add(Req()); break;
                    case "fake-gen": o.FakeGen = Int(Req(), name); break;
                    case "fake-resend": o.FakeResend = Int(Req(), name); break;
                    case "max-payload":
                        o.MaxPayload = true;
                        var v = Opt();
                        o.MaxPayloadValue = v is null ? null : Int(v, name);
                        break;
                    default: throw new ArgumentParseException($"Bilinmeyen parametre: --{name}");
                }
            }
            else if (tok.Length >= 2 && tok[0] == '-')
            {
                // Kısa bayraklar birleşik olabilir: "-pq"; değerliler "-e2" veya "-e 2".
                for (var j = 1; j < tok.Length; j++)
                {
                    var c = tok[j];
                    if (char.IsDigit(c))
                    {
                        if (j != 1 || tok.Length != 2) throw new ArgumentParseException($"Geçersiz mod: {tok}");
                        var mode = c - '0';
                        if (mode is < 1 or > 9) throw new ArgumentParseException($"Geçersiz mod: {tok}");
                        o.Mode = mode;
                        continue;
                    }
                    if (ShortWithValue.Contains(c))
                    {
                        var rest = tok[(j + 1)..];
                        string val;
                        if (rest.Length > 0) val = rest;
                        else if (i + 1 < list.Count) val = list[++i];
                        else throw new ArgumentParseException($"-{c} bir değer bekliyor.");
                        var n = Int(val, "-" + c);
                        switch (c)
                        {
                            case 'f': o.HttpFragment = n; break;
                            case 'k': o.HttpKeepAliveFragment = n; break;
                            default: o.HttpsFragment = n; break;
                        }
                        break;
                    }
                    switch (c)
                    {
                        case 'p': o.BlockPassiveDpi = true; break;
                        case 'q': o.BlockQuic = true; break;
                        case 'r': o.ReplaceHost = true; break;
                        case 's': o.RemoveHostSpace = true; break;
                        case 'm': o.MixHostCase = true; break;
                        case 'n': o.NoWaitFirstAck = true; break;
                        case 'a': o.ExtraMethodSpace = true; break;
                        case 'w': o.HttpAllPorts = true; break;
                        default: throw new ArgumentParseException($"Bilinmeyen parametre: -{c}");
                    }
                }
            }
            else
            {
                throw new ArgumentParseException($"Beklenmeyen argüman: {tok}");
            }
        }
        return o;
    }

    /// <summary>"goodbyedpi.exe -5 --set-ttl 5" gibi bir satırı ayrıştırır (tırnaklar desteklenir, exe adı atlanır).</summary>
    public static GoodbyeDpiOptions ParseCommandLine(string commandLine) => Parse(Tokenize(commandLine));

    public static List<string> Tokenize(string commandLine)
    {
        var res = new List<string>();
        var cur = new StringBuilder();
        var quoted = false;
        foreach (var ch in commandLine)
        {
            if (ch == '"') { quoted = !quoted; continue; }
            if (char.IsWhiteSpace(ch) && !quoted)
            {
                if (cur.Length > 0) { res.Add(cur.ToString()); cur.Clear(); }
                continue;
            }
            cur.Append(ch);
        }
        if (cur.Length > 0) res.Add(cur.ToString());
        if (res.Count > 0 && (res[0].EndsWith("goodbyedpi.exe", StringComparison.OrdinalIgnoreCase)
                              || res[0].Equals("goodbyedpi", StringComparison.OrdinalIgnoreCase)))
            res.RemoveAt(0);
        return res;
    }

    private static int Int(string s, string name) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
            ? v
            : throw new ArgumentParseException($"{name} için sayı bekleniyordu: '{s}'");
}
