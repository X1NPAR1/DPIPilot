using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace DPIPilot.Core;

public enum LogLevel { Debug, Info, Warn, Error }

/// <summary>Günlük dönen, 7 günden eski dosyaları silen, iş parçacığı güvenli basit dosya logu.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static readonly ConcurrentQueue<string> Recent = new();
    public static LogLevel MinLevel { get; set; } = LogLevel.Info;
    public static int RetentionDays { get; set; } = 7;
    public static event Action<string>? LineWritten;

    public static void Debug(string msg) => Write(LogLevel.Debug, msg);
    public static void Info(string msg) => Write(LogLevel.Info, msg);
    public static void Warn(string msg, Exception? ex = null) => Write(LogLevel.Warn, ex is null ? msg : $"{msg} | {ex.GetType().Name}: {ex.Message}");
    public static void Error(string msg, Exception? ex = null) => Write(LogLevel.Error, ex is null ? msg : $"{msg}{Environment.NewLine}{ex}");

    public static IReadOnlyList<string> RecentLines => Recent.ToArray();

    public static void Write(LogLevel level, string msg)
    {
        if (level < MinLevel) return;
        var now = DateTime.Now;
        var line = $"{now:HH:mm:ss.fff} [{level.ToString().ToUpperInvariant(),-5}] {msg}";
        Recent.Enqueue(line);
        while (Recent.Count > 500 && Recent.TryDequeue(out _)) { }
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppInfo.LogDir);
                File.AppendAllText(Path.Combine(AppInfo.LogDir, $"dpipilot-{now:yyyyMMdd}.log"), line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (IOException) { /* log yazılamaması uygulamayı durdurmamalı */ }
        catch (UnauthorizedAccessException) { }
        LineWritten?.Invoke(line);
    }

    public static void PurgeOld()
    {
        try
        {
            if (!Directory.Exists(AppInfo.LogDir)) return;
            var limit = DateTime.Now.Date.AddDays(-RetentionDays);
            foreach (var f in Directory.EnumerateFiles(AppInfo.LogDir, "dpipilot-*.log"))
            {
                var stamp = Path.GetFileNameWithoutExtension(f)["dpipilot-".Length..];
                if (DateTime.TryParseExact(stamp, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < limit)
                    File.Delete(f);
            }
        }
        catch (IOException ex) { Warn("Eski loglar silinemedi", ex); }
    }
}
