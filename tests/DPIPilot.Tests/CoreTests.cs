using DPIPilot.Core;
using DPIPilot.Core.Profiles;
using DPIPilot.Core.Settings;

namespace DPIPilot.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dpipilot-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
}

public class CoreTests
{
    [Fact]
    public void Embedded_profiles_are_valid_and_unique()
    {
        var f = ProfileCatalog.LoadEmbedded();   // geçersiz argümanda fırlatır
        Assert.True(f.Profiles.Count >= 15);
        Assert.Equal(f.Profiles.Count, f.Profiles.Select(p => p.Id).Distinct().Count());
        Assert.Contains(f.Profiles, p => p.Id == "tr-mode5");
        for (var m = 1; m <= 9; m++) Assert.Contains(f.Profiles, p => p.Args.SequenceEqual([$"-{m}"]));
    }

    [Fact]
    public void Candidates_put_isp_matches_first_and_dedupe_identical_args()
    {
        using var d = new TempDir();
        var cat = new ProfileCatalog(System.IO.Path.Combine(d.Path, "u.json"));
        var so = cat.CandidatesFor("Superonline Iletisim Hizmetleri");
        Assert.Equal("tr-mode5", so[0].Id);
        Assert.DoesNotContain(so, p => p.Id == "mode-5");     // tr-mode5 ile aynı argümanlar
        var tt = cat.CandidatesFor("Türk Telekom");
        Assert.Equal("tr-default", tt[0].Id);
    }

    [Fact]
    public void User_profiles_and_results_persist()
    {
        using var d = new TempDir();
        var path = System.IO.Path.Combine(d.Path, "u.json");
        var cat = new ProfileCatalog(path);
        cat.Upsert(new Profile { Id = "mine", Name = "Benim", Args = ["-9", "--set-ttl", "4"] });
        cat.RecordResult("mode-9", new ProfileTestResult { Passed = true, AvgLatencyMs = 120, At = DateTime.Now });
        var found = cat.SaveFound(["-5"], "Mod 5", new ProfileTestResult { Passed = true, Isp = "Superonline" });

        var again = new ProfileCatalog(path);
        Assert.Equal(["-9", "--set-ttl", "4"], again.Find("mine")!.Args);
        Assert.Equal(120, again.Find("mode-9")!.LastTest!.AvgLatencyMs);
        Assert.Equal(ProfileCategory.Found, again.Find(found.Id)!.Category);
    }

    [Fact]
    public void Upsert_rejects_invalid_and_builtin_profiles()
    {
        using var d = new TempDir();
        var cat = new ProfileCatalog(System.IO.Path.Combine(d.Path, "u.json"));
        Assert.Throws<ArgumentException>(() => cat.Upsert(new Profile { Args = ["--set-ttl", "0"] }));
        Assert.Throws<InvalidOperationException>(() => cat.Upsert(cat.Find("mode-9")!));
    }

    [Fact]
    public void Json_store_is_atomic_and_recovers_from_corruption()
    {
        using var d = new TempDir();
        var path = System.IO.Path.Combine(d.Path, "s.json");
        JsonFileStore.Save(path, new AppSettings { Hotkey = "Ctrl+Alt+K" });
        JsonFileStore.Save(path, new AppSettings { Hotkey = "Ctrl+Alt+J" });
        Assert.Equal("Ctrl+Alt+J", JsonFileStore.Load<AppSettings>(path).Hotkey);
        Assert.False(File.Exists(path + ".tmp"));

        File.WriteAllText(path, "{ bozuk");
        Assert.Equal("Ctrl+Alt+D", JsonFileStore.Load<AppSettings>(path).Hotkey);
        Assert.Single(Directory.GetFiles(d.Path, "s.json.corrupt-*"));
    }

    [Fact]
    public void Installer_extracts_verifies_and_repairs()
    {
        using var d = new TempDir();
        var inst = new BinaryInstaller(d.Path);
        var exe = inst.EnsureInstalled();
        Assert.True(File.Exists(exe));
        Assert.True(inst.Verify());

        File.WriteAllText(System.IO.Path.Combine(d.Path, "WinDivert.dll"), "bozuk");
        Assert.False(inst.Verify());
        inst.EnsureInstalled();
        Assert.True(inst.Verify());
    }

    [Fact]
    public void Embedded_binaries_match_official_release_hashes()
    {
        // resources/bin içeriğinin resmi zip ile aynı olduğunu derleme zamanında da güvenceye alır.
        foreach (var (name, hash) in BinaryInstaller.ExpectedHashes)
        {
            using var s = typeof(BinaryInstaller).Assembly.GetManifestResourceStream("DPIPilot.bin." + name)!;
            Assert.Equal(hash, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(s)));
        }
    }
}
