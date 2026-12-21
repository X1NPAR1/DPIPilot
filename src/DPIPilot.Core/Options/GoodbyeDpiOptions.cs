namespace DPIPilot.Core.Options;

/// <summary>GoodbyeDPI 0.2.3rc3 komut satırının tipli modeli. Her alan bir bayrağa karşılık gelir.</summary>
public sealed class GoodbyeDpiOptions
{
    /// <summary>Hazır mod (-1 … -9). Kurucu bunu her zaman ilk sıraya yazar, sonraki bayraklar onu ezer.</summary>
    public int? Mode { get; set; }

    public bool BlockPassiveDpi { get; set; }       // -p
    public bool BlockQuic { get; set; }             // -q
    public bool ReplaceHost { get; set; }           // -r
    public bool RemoveHostSpace { get; set; }       // -s
    public bool MixHostCase { get; set; }           // -m
    public int? HttpFragment { get; set; }          // -f
    public int? HttpKeepAliveFragment { get; set; } // -k
    public bool NoWaitFirstAck { get; set; }        // -n
    public int? HttpsFragment { get; set; }         // -e
    public bool ExtraMethodSpace { get; set; }      // -a
    public bool HttpAllPorts { get; set; }          // -w

    public List<int> Ports { get; set; } = [];      // --port
    public List<int> IpIds { get; set; } = [];      // --ip-id

    public string? DnsAddr { get; set; }
    public int? DnsPort { get; set; }
    public string? DnsV6Addr { get; set; }
    public int? DnsV6Port { get; set; }
    public bool DnsVerbose { get; set; }

    public List<string> Blacklists { get; set; } = [];
    public bool AllowNoSni { get; set; }
    public bool FragBySni { get; set; }

    public int? SetTtl { get; set; }
    public bool AutoTtl { get; set; }
    /// <summary>"a1-a2-m" biçiminde. Boşsa GoodbyeDPI varsayılanı (1-4-10).</summary>
    public string? AutoTtlValue { get; set; }
    public int? MinTtl { get; set; }
    public bool WrongChecksum { get; set; }
    public bool WrongSeq { get; set; }
    public bool NativeFrag { get; set; }
    public bool ReverseFrag { get; set; }

    public List<string> FakeFromHex { get; set; } = [];
    public List<string> FakeWithSni { get; set; } = [];
    public int? FakeGen { get; set; }
    public int? FakeResend { get; set; }

    public bool MaxPayload { get; set; }
    /// <summary>Boşsa GoodbyeDPI varsayılanı (1200).</summary>
    public int? MaxPayloadValue { get; set; }

    public bool HasDnsRedirect => !string.IsNullOrWhiteSpace(DnsAddr) || !string.IsNullOrWhiteSpace(DnsV6Addr);

    public GoodbyeDpiOptions Clone()
    {
        var c = (GoodbyeDpiOptions)MemberwiseClone();
        c.Ports = [.. Ports];
        c.IpIds = [.. IpIds];
        c.Blacklists = [.. Blacklists];
        c.FakeFromHex = [.. FakeFromHex];
        c.FakeWithSni = [.. FakeWithSni];
        return c;
    }
}
