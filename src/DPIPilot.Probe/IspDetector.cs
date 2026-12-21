using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DPIPilot.Core;

namespace DPIPilot.Probe;

public sealed record IspInfo(string Name, int? Asn, string? PublicIp, string RawName)
{
    public static readonly IspInfo Unknown = new("Bilinmiyor", null, null, "");
    public bool IsKnown => Asn is not null || RawName.Length > 0;
}

/// <summary>Genel IP → ASN/kurum (bilgi amaçlı). Önce ip-api.com, olmazsa ipinfo.io; çevrimdışıysa "Bilinmiyor".</summary>
public static partial class IspDetector
{
    /// <summary>Türkiye'deki başlıca ISS ASN'leri → kısa görünen ad. Profil eşlemesi bu ad üzerinden yapılır.</summary>
    private static readonly Dictionary<int, string> KnownAsns = new()
    {
        [34984] = "Superonline", [16135] = "Turkcell", [9121] = "Türk Telekom", [47331] = "Türk Telekom",
        [20978] = "Türk Telekom Mobil", [15897] = "Vodafone", [8386] = "Vodafone", [12735] = "TurkNet",
        [34296] = "Millenicom", [43260] = "D-Smart", [42926] = "Radore", [9021] = "TurkNet",
    };

    [GeneratedRegex(@"AS(\d+)")] private static partial Regex AsRx();

    public static async Task<IspInfo> DetectAsync(HttpClient http, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));
            var r = await http.GetFromJsonAsync<IpApi>("http://ip-api.com/json/?fields=status,isp,org,as,query", cts.Token).ConfigureAwait(false);
            if (r is { Status: "success" }) return Build(r.As, r.Isp ?? r.Org, r.Query);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            Log.Debug("ip-api başarısız: " + ex.Message);
        }
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));
            var r = await http.GetFromJsonAsync<IpInfoIo>("https://ipinfo.io/json", cts.Token).ConfigureAwait(false);
            if (r?.Org is not null) return Build(r.Org, Regex.Replace(r.Org, @"^AS\d+\s*", ""), r.Ip);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            Log.Debug("ipinfo başarısız: " + ex.Message);
        }
        return IspInfo.Unknown;
    }

    internal static IspInfo Build(string? asField, string? name, string? ip)
    {
        int? asn = null;
        var m = AsRx().Match(asField ?? "");
        if (m.Success && int.TryParse(m.Groups[1].Value, out var n)) asn = n;
        var raw = name?.Trim() ?? "";
        var display = asn is { } a && KnownAsns.TryGetValue(a, out var known) ? known : (raw.Length > 0 ? raw : "Bilinmiyor");
        return new IspInfo(display, asn, ip, raw);
    }

    private sealed class IpApi
    {
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("isp")] public string? Isp { get; set; }
        [JsonPropertyName("org")] public string? Org { get; set; }
        [JsonPropertyName("as")] public string? As { get; set; }
        [JsonPropertyName("query")] public string? Query { get; set; }
    }

    private sealed class IpInfoIo
    {
        [JsonPropertyName("ip")] public string? Ip { get; set; }
        [JsonPropertyName("org")] public string? Org { get; set; }
    }
}
