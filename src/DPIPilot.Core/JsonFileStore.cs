using System.Text.Json;
using System.Text.Json.Serialization;

namespace DPIPilot.Core;

/// <summary>JSON dosyasını atomik olarak yazar (geçici dosya + File.Move/Replace) ve bozuk dosyayı yedekleyip varsayılana döner.</summary>
public static class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static T Load<T>(string path) where T : new()
    {
        try
        {
            if (!File.Exists(path)) return new T();
            using var fs = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(fs, Options) ?? new T();
        }
        catch (JsonException ex)
        {
            Log.Warn($"Bozuk JSON, yedeklenip varsayılana dönülüyor: {path}", ex);
            TryBackup(path);
            return new T();
        }
    }

    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(fs, value, Options);
            fs.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
        else File.Move(tmp, path);
    }

    private static void TryBackup(string path)
    {
        try { File.Copy(path, $"{path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true); }
        catch (IOException) { }
    }
}
