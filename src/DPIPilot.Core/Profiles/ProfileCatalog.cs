using System.Text.Json;
using DPIPilot.Core.Options;

namespace DPIPilot.Core.Profiles;

/// <summary>Gömülü profiles.json (salt okunur) + kullanıcı profilleri. Tüm profillerin tek erişim noktası.</summary>
public sealed class ProfileCatalog
{
    private readonly string _userPath;
    private readonly object _gate = new();
    private UserProfileStore _user;

    public ProfileFile Builtin { get; }
    public event EventHandler? Changed;

    public ProfileCatalog(string? userPath = null, ProfileFile? builtin = null)
    {
        _userPath = userPath ?? AppInfo.UserProfilesPath;
        Builtin = builtin ?? LoadEmbedded();
        _user = JsonFileStore.Load<UserProfileStore>(_userPath);
        foreach (var p in Builtin.Profiles)
            if (_user.BuiltinResults.TryGetValue(p.Id, out var r)) p.LastTest = r;
    }

    public static ProfileFile LoadEmbedded()
    {
        using var s = typeof(ProfileCatalog).Assembly.GetManifestResourceStream("DPIPilot.profiles.json")
                      ?? throw new InvalidOperationException("Gömülü profiles.json bulunamadı.");
        var file = JsonSerializer.Deserialize<ProfileFile>(s, JsonFileStore.Options) ?? new ProfileFile();
        foreach (var p in file.Profiles)
        {
            // Veri dosyası hatalıysa uygulama açılışta değil, burada ve testlerde yakalanır.
            var errors = OptionsValidator.Validate(ArgumentParser.Parse(p.Args));
            if (errors.Count > 0) throw new InvalidDataException($"profiles.json '{p.Id}': {string.Join("; ", errors)}");
        }
        return file;
    }

    public IReadOnlyList<Profile> All
    {
        get { lock (_gate) return [.. Builtin.Profiles, .. _user.Profiles]; }
    }

    public Profile? Find(string? id) => id is null ? null : All.FirstOrDefault(p => p.Id == id);

    /// <summary>Tarama sırası: ISS ile eşleşen Türkiye profilleri → diğer Türkiye profilleri → bulunanlar → hazır modlar. Aynı argümanlar bir kez denenir.</summary>
    public IReadOnlyList<Profile> CandidatesFor(string? isp)
    {
        var all = All.Where(p => p.Category != ProfileCategory.User).ToList();
        var ordered = all.Where(p => p.MatchesIsp(isp))
            .Concat(all.Where(p => p.Category == ProfileCategory.Turkey && !p.MatchesIsp(isp)))
            .Concat(all.Where(p => p.Category == ProfileCategory.Found))
            .Concat(all.Where(p => p.Category == ProfileCategory.Builtin && !p.MatchesIsp(isp)));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return ordered.Where(p => seen.Add(string.Join('\u0001', p.Args))).ToList();
    }

    public void Upsert(Profile p)
    {
        if (!p.IsEditable) throw new InvalidOperationException("Hazır profiller düzenlenemez; kopyalayıp kaydedin.");
        var errors = OptionsValidator.Validate(ArgumentParser.Parse(p.Args));
        if (errors.Count > 0) throw new ArgumentException(string.Join(Environment.NewLine, errors));
        lock (_gate)
        {
            var i = _user.Profiles.FindIndex(x => x.Id == p.Id);
            if (i >= 0) _user.Profiles[i] = p; else _user.Profiles.Add(p);
            Save();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Delete(string id)
    {
        lock (_gate)
        {
            if (_user.Profiles.RemoveAll(x => x.Id == id) == 0) return;
            Save();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RecordResult(string id, ProfileTestResult result)
    {
        lock (_gate)
        {
            var p = Find(id);
            if (p is null) return;
            p.LastTest = result;
            // Düzenlenebilir profiller _user içindeki nesnenin kendisi; hazır profillerin sonucu ayrı tutulur.
            if (!p.IsEditable) _user.BuiltinResults[id] = result;
            Save();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Otomatik bulucunun seçtiği argümanları "Bulunan" profili olarak saklar (aynısı varsa günceller).</summary>
    public Profile SaveFound(IReadOnlyList<string> args, string sourceName, ProfileTestResult result)
    {
        Profile p;
        lock (_gate)
        {
            var key = string.Join('\u0001', args);
            p = _user.Profiles.FirstOrDefault(x => x.Category == ProfileCategory.Found && string.Join('\u0001', x.Args) == key)
                ?? new Profile { Category = ProfileCategory.Found, Args = [.. args] };
            p.Name = $"Bulunan · {sourceName}";
            p.Description = $"Otomatik Bul ile {result.Isp ?? "bu bağlantıda"} test edildi.";
            p.LastTest = result;
            if (!_user.Profiles.Contains(p)) _user.Profiles.Add(p);
            Save();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return p;
    }

    public void ImportUserProfiles(string path)
    {
        var incoming = JsonFileStore.Load<UserProfileStore>(path);
        foreach (var p in incoming.Profiles)
        {
            if (p.Category is not (ProfileCategory.User or ProfileCategory.Found)) p.Category = ProfileCategory.User;
            Upsert(p);
        }
    }

    public void ExportUserProfiles(string path)
    {
        lock (_gate) JsonFileStore.Save(path, new UserProfileStore { Profiles = _user.Profiles });
    }

    private void Save() => JsonFileStore.Save(_userPath, _user);
}
