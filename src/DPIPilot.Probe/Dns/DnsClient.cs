using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json.Serialization;

namespace DPIPilot.Probe.Dns;

public enum DnsStatus { Ok, NxDomain, Empty, Timeout, Error }

public sealed record DnsAnswer(DnsStatus Status, IReadOnlyList<IPAddress> Addresses, string Resolver, string? Error = null)
{
    public bool HasAddresses => Addresses.Count > 0;
}

/// <summary>
/// Belirli bir sunucuya doğrudan UDP DNS (A kaydı) sorgusu. Windows DNS önbelleğini atlar; böylece
/// GoodbyeDPI'nin --dns-addr yönlendirmesi açıldığında eski (zehirli) önbellek sonuçları testi yanıltmaz.
/// </summary>
public static class DnsClient
{
    public static async Task<DnsAnswer> QueryUdpAsync(string host, IPAddress server, int port, TimeSpan timeout, CancellationToken ct)
    {
        var label = $"{server}:{port}";
        try
        {
            var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
            var query = BuildQuery(host, id);
            using var udp = new UdpClient(server.AddressFamily);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            await udp.SendAsync(query, new IPEndPoint(server, port), cts.Token).ConfigureAwait(false);
            while (true)
            {
                var r = await udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
                if (r.Buffer.Length < 12 || BinaryPrimitives.ReadUInt16BigEndian(r.Buffer) != id) continue;
                return Parse(r.Buffer, label);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new DnsAnswer(DnsStatus.Timeout, [], label, "zaman aşımı");
        }
        catch (SocketException ex)
        {
            return new DnsAnswer(DnsStatus.Error, [], label, ex.SocketErrorCode.ToString());
        }
    }

    /// <summary>DNS-over-HTTPS (JSON). IP adresiyle bağlanılır; DoH sunucusunun kendisi için DNS gerekmez.</summary>
    public static async Task<DnsAnswer> QueryDohAsync(HttpClient http, string host, string endpoint, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{endpoint}?name={Uri.EscapeDataString(host)}&type=A");
            req.Headers.Accept.ParseAdd("application/dns-json");
            using var resp = await http.SendAsync(req, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var doc = await resp.Content.ReadFromJsonAsync<DohResponse>(ct).ConfigureAwait(false);
            if (doc is null) return new DnsAnswer(DnsStatus.Error, [], endpoint, "boş yanıt");
            if (doc.Status == 3) return new DnsAnswer(DnsStatus.NxDomain, [], endpoint);
            var ips = (doc.Answer ?? []).Where(a => a.Type == 1 && IPAddress.TryParse(a.Data, out _))
                .Select(a => IPAddress.Parse(a.Data!)).ToList();
            return new DnsAnswer(ips.Count > 0 ? DnsStatus.Ok : DnsStatus.Empty, ips, endpoint);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new DnsAnswer(DnsStatus.Timeout, [], endpoint, "zaman aşımı");
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or OperationCanceledException)
        {
            if (ex is OperationCanceledException && ct.IsCancellationRequested) throw;
            return new DnsAnswer(DnsStatus.Error, [], endpoint, ex.Message);
        }
    }

    /// <summary>Etkin ağ bağdaştırıcılarının IPv4 DNS sunucuları (genellikle ISS'nin DNS'i).</summary>
    public static IReadOnlyList<IPAddress> GetSystemDnsServers() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Select(n => n.GetIPProperties())
            .Where(p => p.GatewayAddresses.Any(g => !g.Address.Equals(IPAddress.Any) && g.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(p => p.DnsAddresses)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
            .Distinct()
            .ToList();

    internal static byte[] BuildQuery(string host, ushort id)
    {
        var labels = host.TrimEnd('.').Split('.');
        var buf = new byte[12 + labels.Sum(l => l.Length + 1) + 1 + 4];
        BinaryPrimitives.WriteUInt16BigEndian(buf, id);
        buf[2] = 0x01;                       // RD
        buf[5] = 1;                          // QDCOUNT = 1
        var i = 12;
        foreach (var l in labels)
        {
            if (l.Length is 0 or > 63) throw new ArgumentException($"Geçersiz alan adı: {host}");
            buf[i++] = (byte)l.Length;
            foreach (var ch in l) buf[i++] = (byte)ch;
        }
        buf[i++] = 0;
        buf[i + 1] = 1;                      // QTYPE A
        buf[i + 3] = 1;                      // QCLASS IN
        return buf;
    }

    internal static DnsAnswer Parse(byte[] b, string resolver)
    {
        var rcode = b[3] & 0x0F;
        if (rcode == 3) return new DnsAnswer(DnsStatus.NxDomain, [], resolver);
        if (rcode != 0) return new DnsAnswer(DnsStatus.Error, [], resolver, $"RCODE {rcode}");
        var qd = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(4));
        var an = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(6));
        var i = 12;
        for (var q = 0; q < qd; q++) { i = SkipName(b, i) + 4; }
        var ips = new List<IPAddress>();
        for (var a = 0; a < an && i + 10 <= b.Length; a++)
        {
            i = SkipName(b, i);
            var type = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(i));
            var len = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(i + 8));
            i += 10;
            if (type == 1 && len == 4 && i + 4 <= b.Length) ips.Add(new IPAddress(b.AsSpan(i, 4)));
            i += len;
        }
        return new DnsAnswer(ips.Count > 0 ? DnsStatus.Ok : DnsStatus.Empty, ips, resolver);
    }

    private static int SkipName(byte[] b, int i)
    {
        while (i < b.Length)
        {
            var len = b[i];
            if (len == 0) return i + 1;
            if ((len & 0xC0) == 0xC0) return i + 2;   // sıkıştırma işaretçisi
            i += len + 1;
        }
        return i;
    }

    private sealed class DohResponse
    {
        public int Status { get; set; }
        public List<DohRecord>? Answer { get; set; }
    }

    private sealed class DohRecord
    {
        [JsonPropertyName("type")] public int Type { get; set; }
        [JsonPropertyName("data")] public string? Data { get; set; }
    }
}
