using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DPIPilot.Core.Updates;

public sealed record ReleaseAsset(string Name, string Url, long Size, string? Sha256);

public sealed record ReleaseInfo(string Tag, string HtmlUrl, IReadOnlyList<ReleaseAsset> Assets);

/// <summary>GitHub "releases/latest" API'si: en son kararlı sürüm ve dosyalarının SHA256 özetleri.</summary>
public static class GitHubReleases
{
    /// <summary>
    /// En yüksek sürüm numaralı yayın. <paramref name="includePrerelease"/> açıksa ön sürümler de sayılır
    /// (GoodbyeDPI'nin en yeni sürümleri "rc" ön sürümü olarak yayımlanıyor; "latest" etiketi eski kararlı sürümü gösterir).
    /// </summary>
    public static async Task<ReleaseInfo?> LatestAsync(HttpClient http, string repo, CancellationToken ct, bool includePrerelease = false)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases?per_page=20");
        req.Headers.UserAgent.Add(new ProductInfoHeaderValue(AppInfo.Id, AppInfo.Version));
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var res = await http.SendAsync(req, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode) { Log.Warn($"Güncelleme kontrolü: {repo} → HTTP {(int)res.StatusCode}"); return null; }
        var list = await JsonSerializer.DeserializeAsync<List<ReleaseDto>>(await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        var dto = list?.Where(r => r.Tag is not null && !r.Draft && (includePrerelease || !r.Prerelease))
                      .OrderByDescending(r => r.Tag!, Comparer<string>.Create(VersionTag.Compare)).FirstOrDefault();
        if (dto is null) return null;
        return new ReleaseInfo(dto.Tag!, dto.HtmlUrl ?? "", dto.Assets.Select(a => new ReleaseAsset(
            a.Name ?? "", a.Url ?? "", a.Size,
            a.Digest is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? d[7..].ToLowerInvariant() : null)).ToList());
    }

    /// <summary>Dosyayı indirir; boyut ve SHA256 tutmazsa siler ve hata fırlatır.</summary>
    public static async Task DownloadVerifiedAsync(HttpClient http, ReleaseAsset a, string path, CancellationToken ct)
    {
        if (a.Sha256 is null) throw new InvalidDataException($"{a.Name} için GitHub SHA256 özeti yok; doğrulanamayan dosya indirilmez.");
        var tmp = path + ".download";
        using (var req = new HttpRequestMessage(HttpMethod.Get, a.Url))
        {
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue(AppInfo.Id, AppInfo.Version));
            using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var fs = File.Create(tmp);
            await src.CopyToAsync(fs, ct).ConfigureAwait(false);
        }
        var got = BinaryInstaller.HashFile(tmp);
        if (new FileInfo(tmp).Length != a.Size || got != a.Sha256)
        {
            File.Delete(tmp);
            throw new InvalidDataException($"{a.Name} doğrulanamadı (beklenen {a.Sha256}, gelen {got}).");
        }
        File.Move(tmp, path, overwrite: true);
    }

    private sealed class ReleaseDto
    {
        [JsonPropertyName("tag_name")] public string? Tag { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("draft")] public bool Draft { get; set; }
        [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
        [JsonPropertyName("assets")] public List<AssetDto> Assets { get; set; } = [];
    }

    private sealed class AssetDto
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("browser_download_url")] public string? Url { get; set; }
        [JsonPropertyName("size")] public long Size { get; set; }
        [JsonPropertyName("digest")] public string? Digest { get; set; }
    }
}

/// <summary>"0.2.3rc3", "v1.2.0", "0.2.4" gibi etiketleri karşılaştırır. rc/beta sürümü aynı numaralı kararlı sürümden eskidir.</summary>
public static class VersionTag
{
    public static int Compare(string a, string b)
    {
        var (na, pa) = Parse(a);
        var (nb, pb) = Parse(b);
        for (var i = 0; i < Math.Max(na.Length, nb.Length); i++)
        {
            var c = (i < na.Length ? na[i] : 0).CompareTo(i < nb.Length ? nb[i] : 0);
            if (c != 0) return c;
        }
        return pa.CompareTo(pb);
    }

    public static bool IsNewer(string candidate, string current) => Compare(candidate, current) > 0;

    /// <summary>Sayısal kısım + ön sürüm numarası (kararlı sürüm = int.MaxValue).</summary>
    private static (int[] Nums, int Pre) Parse(string tag)
    {
        var s = tag.Trim().TrimStart('v', 'V');
        var i = 0;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
        var nums = s[..i].Split('.', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();
        var rest = s[i..].TrimStart('-', '.');
        if (rest.Length == 0) return (nums, int.MaxValue);
        var digits = new string(rest.Where(char.IsDigit).ToArray());
        return (nums, int.TryParse(digits, out var p) ? p : 0);
    }
}

/// <summary>Güncellenmiş GoodbyeDPI kopyasının kaydı (bin\installed.json).</summary>
public sealed class InstalledBinaries
{
    public string Version { get; set; } = "";
    public Dictionary<string, string> Hashes { get; set; } = [];
}

/// <summary>
/// GoodbyeDPI'yi resmi depodaki (ValdikSS/GoodbyeDPI) en son sürüme günceller. Zip, GitHub'ın yayımladığı SHA256 ile
/// doğrulanır; içinden yalnızca x86_64 dosyaları %LocalAppData%\DPIPilot\bin\&lt;sürüm&gt;\ klasörüne çıkarılır.
/// Yeni kopya doğrulanamazsa gömülü sürüm kullanılmaya devam eder.
/// </summary>
public sealed class GoodbyeDpiUpdater(HttpClient http)
{
    public const string Repo = "ValdikSS/GoodbyeDPI";
    private static readonly string[] Files = ["goodbyedpi.exe", "WinDivert.dll", "WinDivert64.sys"];
    private static string ManifestPath => Path.Combine(AppInfo.DataDir, "bin", "installed.json");

    /// <summary>Doğrulanmış güncel kopya varsa onun sürümü, yoksa gömülü sürüm.</summary>
    public static string CurrentVersion => LoadVerified()?.Version ?? AppInfo.GoodbyeDpiVersion;

    /// <summary>Güncellenmiş kopyanın goodbyedpi.exe yolu; yoksa ya da hash'leri tutmuyorsa null.</summary>
    public static string? UpdatedExePath => LoadVerified() is { } m ? Path.Combine(DirFor(m.Version), "goodbyedpi.exe") : null;

    private static string DirFor(string version) => Path.Combine(AppInfo.DataDir, "bin", version);

    private static InstalledBinaries? LoadVerified()
    {
        try
        {
            if (!File.Exists(ManifestPath)) return null;
            var m = JsonSerializer.Deserialize<InstalledBinaries>(File.ReadAllText(ManifestPath));
            if (m is null || !VersionTag.IsNewer(m.Version, AppInfo.GoodbyeDpiVersion)) return null;
            var dir = DirFor(m.Version);
            return Files.All(f => m.Hashes.TryGetValue(f, out var h) && File.Exists(Path.Combine(dir, f)) && BinaryInstaller.HashFile(Path.Combine(dir, f)) == h) ? m : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Warn("Güncel GoodbyeDPI kaydı okunamadı", ex);
            return null;
        }
    }

    /// <summary>Daha yeni bir sürüm varsa indirip kurar ve sürüm adını döndürür; güncelse null.</summary>
    public async Task<string?> CheckAndInstallAsync(CancellationToken ct)
    {
        var rel = await GitHubReleases.LatestAsync(http, Repo, ct, includePrerelease: true).ConfigureAwait(false);
        if (rel is null || !VersionTag.IsNewer(rel.Tag, CurrentVersion))
        {
            Log.Info($"GoodbyeDPI güncel ({CurrentVersion}; GitHub: {rel?.Tag ?? "?"}).");
            return null;
        }
        var zip = rel.Assets.FirstOrDefault(a => a.Name.StartsWith("goodbyedpi", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                  ?? throw new InvalidDataException($"GoodbyeDPI {rel.Tag} sürümünde zip dosyası bulunamadı.");
        Log.Info($"GoodbyeDPI {rel.Tag} indiriliyor: {zip.Url}");

        var dir = DirFor(rel.Tag);
        Directory.CreateDirectory(dir);
        var zipPath = Path.Combine(dir, zip.Name);
        await GitHubReleases.DownloadVerifiedAsync(http, zip, zipPath, ct).ConfigureAwait(false);

        var m = new InstalledBinaries { Version = rel.Tag };
        using (var archive = ZipFile.OpenRead(zipPath))
        {
            foreach (var f in Files)
            {
                var entry = archive.Entries.FirstOrDefault(e => e.FullName.Replace('\\', '/').EndsWith("x86_64/" + f, StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException($"Zip içinde x86_64/{f} yok.");
                var path = Path.Combine(dir, f);
                entry.ExtractToFile(path, overwrite: true);
                m.Hashes[f] = BinaryInstaller.HashFile(path);
            }
        }
        File.Delete(zipPath);
        JsonFileStore.Save(ManifestPath, m);
        Log.Info($"GoodbyeDPI {rel.Tag} kuruldu: {string.Join(", ", m.Hashes.Select(kv => $"{kv.Key} {kv.Value}"))}");
        return rel.Tag;
    }
}

/// <summary>
/// DPI Pilot'un kendisini GitHub'daki en son sürüme günceller. Çalışan EXE yeniden adlandırılır (Windows buna izin verir),
/// doğrulanmış yeni EXE yerine konur; eski kopya bir sonraki açılışta silinir.
/// </summary>
public sealed class AppUpdater(HttpClient http, string repo)
{
    public const string AssetName = "DPIPilot.exe";

    public static void CleanupOld(string exePath)
    {
        try { File.Delete(exePath + ".old"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Yeni sürüm varsa ReleaseInfo, yoksa null.</summary>
    public async Task<ReleaseInfo?> CheckAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(repo)) return null;
        var rel = await GitHubReleases.LatestAsync(http, repo, ct).ConfigureAwait(false);
        if (rel is null || !VersionTag.IsNewer(rel.Tag, AppInfo.Version)) { Log.Info($"DPI Pilot güncel ({AppInfo.Version}; GitHub: {rel?.Tag ?? "?"})."); return null; }
        return rel.Assets.Any(a => a.Name.Equals(AssetName, StringComparison.OrdinalIgnoreCase)) ? rel : null;
    }

    /// <summary>İndirir, doğrular ve çalışan EXE ile yer değiştirir. Sonrasında uygulama yeniden başlatılmalıdır.</summary>
    public async Task InstallAsync(ReleaseInfo rel, string exePath, CancellationToken ct)
    {
        var asset = rel.Assets.First(a => a.Name.Equals(AssetName, StringComparison.OrdinalIgnoreCase));
        var dir = Path.GetDirectoryName(exePath)!;
        var newPath = Path.Combine(dir, "DPIPilot.new.exe");
        await GitHubReleases.DownloadVerifiedAsync(http, asset, newPath, ct).ConfigureAwait(false);
        var old = exePath + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(exePath, old);
        try { File.Move(newPath, exePath); }
        catch { File.Move(old, exePath); throw; }
        Log.Info($"DPI Pilot {rel.Tag} kuruldu (SHA256 {asset.Sha256}).");
    }
}
