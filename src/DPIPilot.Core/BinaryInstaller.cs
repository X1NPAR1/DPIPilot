using System.Reflection;
using System.Security.Cryptography;

namespace DPIPilot.Core;

/// <summary>
/// EXE içine gömülü resmi GoodbyeDPI/WinDivert dosyalarını %LocalAppData%\DPIPilot\bin\&lt;sürüm&gt;\ altına çıkarır
/// ve SHA256 ile doğrular. Bozuk/eksik dosya yeniden yazılır. Sürücü (.sys) diskte durmak zorundadır.
/// </summary>
public sealed class BinaryInstaller(string? targetDir = null, Assembly? source = null)
{
    /// <summary>Resmi goodbyedpi-0.2.3rc3-2.zip içindeki x86_64 dosyalarının SHA256 değerleri (docs/RESEARCH.md).</summary>
    public static readonly IReadOnlyDictionary<string, string> ExpectedHashes = new Dictionary<string, string>
    {
        ["goodbyedpi.exe"] = "8d412b094bb9c137ff25ba9a794d1122ecc84bb776debff6c249723a13cc31cd",
        ["WinDivert.dll"] = "6110bfa44667405179c3e15e12af1b62037e447ed59b054b19042032995e6c7e",
        ["WinDivert64.sys"] = "e69b5ba3f0cd6cfb2983e442636e7f0b342b61b15264b0328317d4559c82cf50",
    };

    private readonly string _dir = targetDir ?? AppInfo.BinDir;
    private readonly Assembly _asm = source ?? typeof(BinaryInstaller).Assembly;

    public string Directory => _dir;
    public string GoodbyeDpiPath => Path.Combine(_dir, "goodbyedpi.exe");

    /// <summary>Gerekirse çıkarır; her durumda doğrular. Doğrulanamazsa istisna fırlatır.</summary>
    public string EnsureInstalled()
    {
        System.IO.Directory.CreateDirectory(_dir);
        foreach (var (name, hash) in ExpectedHashes)
        {
            var path = Path.Combine(_dir, name);
            if (File.Exists(path) && HashFile(path) == hash) continue;

            Log.Info($"Çıkarılıyor: {name}");
            var tmp = path + ".tmp";
            using (var res = _asm.GetManifestResourceStream("DPIPilot.bin." + name)
                             ?? throw new InvalidOperationException($"Gömülü kaynak yok: {name}"))
            using (var fs = File.Create(tmp))
            {
                res.CopyTo(fs);
            }
            var got = HashFile(tmp);
            if (got != hash)
            {
                File.Delete(tmp);
                throw new InvalidDataException($"{name} gömülü kopyası beklenen hash ile eşleşmiyor ({got}). EXE bozulmuş olabilir.");
            }
            try
            {
                File.Move(tmp, path, overwrite: true);
            }
            catch (IOException ex)
            {
                File.Delete(tmp);
                throw new IOException($"{name} yazılamadı; dosya başka bir süreç tarafından kullanılıyor olabilir.", ex);
            }
        }
        return GoodbyeDpiPath;
    }

    public bool Verify() =>
        ExpectedHashes.All(kv => File.Exists(Path.Combine(_dir, kv.Key)) && HashFile(Path.Combine(_dir, kv.Key)) == kv.Value);

    public static string HashFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(fs));
    }

    public static string ReadEmbeddedText(string logicalName)
    {
        using var s = typeof(BinaryInstaller).Assembly.GetManifestResourceStream(logicalName);
        if (s is null) return "";
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
