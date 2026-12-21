using System.Text.Json.Serialization;
using DPIPilot.Core.Options;

namespace DPIPilot.Core.Profiles;

public enum ProfileCategory { Turkey, Builtin, Found, User }

public sealed class ProfileTestResult
{
    public DateTime At { get; set; }
    public bool Passed { get; set; }
    public int? AvgLatencyMs { get; set; }
    public string? Isp { get; set; }
    public string? Summary { get; set; }
}

public sealed class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public ProfileCategory Category { get; set; } = ProfileCategory.User;
    public List<string> Args { get; set; } = [];
    /// <summary>ISS adında geçen küçük harfli anahtar kelimeler; otomatik bulucu bu profilleri önce dener.</summary>
    public List<string> Isps { get; set; } = [];
    public ProfileTestResult? LastTest { get; set; }

    [JsonIgnore] public bool IsEditable => Category is ProfileCategory.User or ProfileCategory.Found;
    [JsonIgnore] public string CommandLine => ArgumentBuilder.ToDisplayString(Args);

    public GoodbyeDpiOptions ToOptions() => ArgumentParser.Parse(Args);

    public bool MatchesIsp(string? isp)
    {
        if (string.IsNullOrWhiteSpace(isp)) return false;
        var folded = Fold(isp);
        return Isps.Any(k => folded.Contains(Fold(k), StringComparison.Ordinal));
    }

    /// <summary>"Türk Telekom" ile "TURK TELEKOMUNIKASYON" eşleşsin diye Türkçe harfleri sadeleştirip küçültür.</summary>
    internal static string Fold(string s)
    {
        var chars = s.ToLowerInvariant().Select(c => c switch
        {
            'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'ş' => 's', 'ğ' => 'g', 'ı' => 'i', 'İ' => 'i',
            _ => c,
        });
        return new string(chars.ToArray()).Replace("i̇", "i", StringComparison.Ordinal);
    }
}

public sealed class DnsRedirectDefaults
{
    public string Addr { get; set; } = "77.88.8.8";
    public int Port { get; set; } = 1253;
    public string? V6Addr { get; set; } = "2a02:6b8::feed:0ff";
    public int? V6Port { get; set; } = 1253;
}

public sealed class ProfileFile
{
    public int SchemaVersion { get; set; } = 1;
    public string? Updated { get; set; }
    public DnsRedirectDefaults DnsRedirect { get; set; } = new();
    public List<Profile> Profiles { get; set; } = [];
}

/// <summary>Kullanıcının kendi/bulunan profilleri ve hazır profillerin son test sonuçları.</summary>
public sealed class UserProfileStore
{
    public List<Profile> Profiles { get; set; } = [];
    public Dictionary<string, ProfileTestResult> BuiltinResults { get; set; } = [];
}
