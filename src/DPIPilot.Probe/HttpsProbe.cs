using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using DPIPilot.Probe.Dns;

namespace DPIPilot.Probe;

public enum ProbeStage { Dns, Tcp, Tls, Http, Done }

public sealed record TargetResult(string Host, bool Success, ProbeStage FailedAt, int? LatencyMs, string? Error, string? Ip, int Attempts)
{
    /// <summary>Kullanıcıya gösterilecek sade Türkçe açıklama.</summary>
    public string Explain => Success
        ? $"{LatencyMs} ms"
        : FailedAt switch
        {
            ProbeStage.Dns => "Adres çözülemedi (DNS)",
            ProbeStage.Tcp => "Sunucuya bağlanılamadı (IP engeli olabilir)",
            ProbeStage.Tls => "Güvenli bağlantı kesildi (DPI/SNI engeli)",
            _ => "Sayfa yanıtı alınamadı",
        } + (Error is null ? "" : $" · {Error}");
}

public interface ITargetProbe
{
    Task<TargetResult> ProbeAsync(string host, CancellationToken ct);
}

/// <summary>
/// DNS → TCP 443 → TLS (SNI) → küçük HTTPS GET (gateway.* için WebSocket el sıkışması).
/// Tarayıcıya en yakın davranış için çözümleme sistem DNS sunucusuna ham UDP ile yapılır (önbellek yok).
/// </summary>
public sealed class HttpsProbe(TimeSpan timeout, int attempts = 2) : ITargetProbe
{
    public async Task<TargetResult> ProbeAsync(string host, CancellationToken ct)
    {
        TargetResult last = new(host, false, ProbeStage.Dns, null, "denenmedi", null, 0);
        for (var i = 1; i <= attempts; i++)
        {
            last = await ProbeOnceAsync(host, ct).ConfigureAwait(false) with { Attempts = i };
            if (last.Success) return last;
        }
        return last;
    }

    private async Task<TargetResult> ProbeOnceAsync(string host, CancellationToken ct)
    {
        var ips = await ResolveAsync(host, ct).ConfigureAwait(false);
        if (ips.Count == 0) return new TargetResult(host, false, ProbeStage.Dns, null, null, null, 0);

        TargetResult? fail = null;
        foreach (var ip in ips.Take(2))
        {
            var r = await ProbeIpAsync(host, ip, ct).ConfigureAwait(false);
            if (r.Success || r.FailedAt != ProbeStage.Tcp) return r;
            fail = r;   // TCP hatasında bir sonraki IP'yi dene
        }
        return fail!;
    }

    private async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken ct)
    {
        foreach (var s in DnsClient.GetSystemDnsServers())
        {
            var a = await DnsClient.QueryUdpAsync(host, s, 53, timeout, ct).ConfigureAwait(false);
            if (a.HasAddresses) return a.Addresses;
            if (a.Status is DnsStatus.NxDomain or DnsStatus.Empty) return [];
        }
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            return (await System.Net.Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, cts.Token).ConfigureAwait(false)).ToList();
        }
        catch (Exception ex) when (ex is SocketException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return [];
        }
    }

    internal async Task<TargetResult> ProbeIpAsync(string host, IPAddress ip, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var stage = ProbeStage.Tcp;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            using var tcp = new TcpClient(ip.AddressFamily) { NoDelay = true };
            await tcp.ConnectAsync(ip, 443, cts.Token).ConfigureAwait(false);

            stage = ProbeStage.Tls;
            await using var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host,
                ApplicationProtocols = [SslApplicationProtocol.Http11],
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            }, cts.Token).ConfigureAwait(false);

            stage = ProbeStage.Http;
            var isWs = host.StartsWith("gateway.", StringComparison.OrdinalIgnoreCase);
            var req = isWs
                ? $"GET /?v=10&encoding=json HTTP/1.1\r\nHost: {host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                  $"Sec-WebSocket-Key: {Convert.ToBase64String(Guid.NewGuid().ToByteArray())}\r\nSec-WebSocket-Version: 13\r\nUser-Agent: DPIPilot\r\n\r\n"
                : $"GET / HTTP/1.1\r\nHost: {host}\r\nUser-Agent: Mozilla/5.0 DPIPilot\r\nAccept: */*\r\nConnection: close\r\n\r\n";
            await ssl.WriteAsync(Encoding.ASCII.GetBytes(req), cts.Token).ConfigureAwait(false);
            var buf = new byte[512];
            var n = await ssl.ReadAsync(buf, cts.Token).ConfigureAwait(false);
            var head = Encoding.ASCII.GetString(buf, 0, n);
            if (!head.StartsWith("HTTP/1.", StringComparison.Ordinal))
                return new TargetResult(host, false, ProbeStage.Http, null, "geçersiz yanıt", ip.ToString(), 0);
            var code = head.Length >= 12 ? head[9..12] : "?";
            if (isWs && code != "101")
                return new TargetResult(host, false, ProbeStage.Http, null, $"WebSocket yanıtı {code}", ip.ToString(), 0);
            return new TargetResult(host, true, ProbeStage.Done, (int)sw.ElapsedMilliseconds, null, ip.ToString(), 0);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new TargetResult(host, false, stage, null, "zaman aşımı", ip.ToString(), 0);
        }
        catch (Exception ex) when (ex is SocketException or IOException or AuthenticationException)
        {
            var msg = ex is SocketException se ? se.SocketErrorCode.ToString()
                : ex.InnerException is SocketException ie ? ie.SocketErrorCode.ToString()
                : ex is AuthenticationException ? "sertifika/TLS hatası" : "bağlantı sıfırlandı";
            return new TargetResult(host, false, stage, null, msg, ip.ToString(), 0);
        }
    }

    /// <summary>Verilen IP bu alan adı için geçerli bir sertifika sunuyor mu (DNS zehirlenmesi tespiti)?</summary>
    public static async Task<bool> CertificateMatchesAsync(string host, IPAddress ip, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            using var tcp = new TcpClient(ip.AddressFamily);
            await tcp.ConnectAsync(ip, 443, cts.Token).ConfigureAwait(false);
            await using var ssl = new SslStream(tcp.GetStream());
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or IOException or AuthenticationException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return false;
        }
    }
}
