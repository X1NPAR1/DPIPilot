using System.Diagnostics;
using System.Text;
using DPIPilot.Core;

namespace DPIPilot.Engine;

public sealed class DpiStartException(string message, string output) : Exception(message)
{
    public string Output { get; } = output;
}

/// <summary>Tek bir goodbyedpi.exe sürecinin yaşam döngüsü (otomatik bulucu da bu arayüzü kullanır).</summary>
public interface IDpiProcess : IAsyncDisposable
{
    bool IsRunning { get; }
    int? ProcessId { get; }
    event EventHandler<int>? Exited;
    Task StartAsync(IReadOnlyList<string> args, CancellationToken ct);
    Task StopAsync();
}

public sealed class GoodbyeDpiProcess(string exePath) : IDpiProcess
{
    private const string ReadyMarker = "Filter activated";
    /// <summary>Çıktı tamponlanırsa hazır satırı gelmeyebilir; bu süre boyunca canlı kalan süreç hazır kabul edilir.</summary>
    private static readonly TimeSpan AliveIsReady = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);
    private static readonly SemaphoreSlim ConsoleGate = new(1, 1);

    private Process? _proc;
    private readonly StringBuilder _output = new();
    private volatile bool _stopping;

    public bool IsRunning => _proc is { HasExited: false };
    public int? ProcessId => IsRunning ? _proc!.Id : null;
    public string Output { get { lock (_output) return _output.ToString(); } }
    public event EventHandler<int>? Exited;

    public async Task StartAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        if (IsRunning) throw new InvalidOperationException("Süreç zaten çalışıyor.");
        _stopping = false;
        lock (_output) _output.Clear();

        var psi = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,          // gizli konsol: Ctrl+C ile nazik kapatma için konsol gerekir
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,   // hata durumunda "tuşa bas" beklemesi kilitlenmesin
            WorkingDirectory = Path.GetDirectoryName(exePath)!,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => OnLine(e.Data, ready);
        p.ErrorDataReceived += (_, e) => OnLine(e.Data, ready);
        p.Exited += (_, _) =>
        {
            int code;
            try { code = p.ExitCode; } catch (InvalidOperationException) { code = -1; }
            ready.TrySetException(new DpiStartException($"GoodbyeDPI beklenmedik şekilde kapandı (çıkış kodu {code}).", Output));
            TryDeletePid();
            if (!_stopping) Exited?.Invoke(this, code);
        };

        Log.Info($"GoodbyeDPI başlatılıyor: {ArgumentBuilder(args)}");
        try
        {
            if (!p.Start()) throw new DpiStartException("GoodbyeDPI başlatılamadı.", "");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            p.Dispose();
            throw new DpiStartException(ex.NativeErrorCode == 740
                ? "GoodbyeDPI yönetici yetkisi gerektiriyor. DPI Pilot'u yönetici olarak çalıştırın."
                : $"GoodbyeDPI başlatılamadı: {ex.Message}", "");
        }
        _proc = p;
        p.StandardInput.Close();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        WritePid(p.Id);

        var started = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(StartTimeout);
        try
        {
            var alive = Task.Delay(AliveIsReady, timeout.Token);
            var done = await Task.WhenAny(ready.Task, alive).ConfigureAwait(false);
            if (done == ready.Task) await ready.Task.ConfigureAwait(false);   // hata ise fırlatır
            else
            {
                await alive.ConfigureAwait(false);
                if (p.HasExited) await ready.Task.ConfigureAwait(false);
            }
            Log.Info($"GoodbyeDPI hazır (PID {p.Id}, {started.ElapsedMilliseconds} ms).");
        }
        catch (Exception)
        {
            await StopAsync().ConfigureAwait(false);
            throw;
        }
    }

    private void OnLine(string? line, TaskCompletionSource ready)
    {
        if (string.IsNullOrEmpty(line)) return;
        lock (_output)
        {
            if (_output.Length < 64_000) _output.AppendLine(line);
        }
        Log.Debug("[goodbyedpi] " + line);
        if (line.Contains(ReadyMarker, StringComparison.OrdinalIgnoreCase)) ready.TrySetResult();
    }

    /// <summary>Önce Ctrl+C (GoodbyeDPI WinDivert tutamacını kapatıp çıkar), 3 sn içinde kapanmazsa süreç sonlandırılır.</summary>
    public async Task StopAsync()
    {
        var p = _proc;
        if (p is null) return;
        _stopping = true;
        try
        {
            if (!p.HasExited)
            {
                var graceful = await SendCtrlCAsync(p).ConfigureAwait(false);
                if (graceful) Log.Info("GoodbyeDPI Ctrl+C ile kapandı.");
                else
                {
                    Log.Warn("GoodbyeDPI Ctrl+C'ye yanıt vermedi, sonlandırılıyor.");
                    p.Kill(entireProcessTree: true);
                    await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                }
            }
        }
        catch (InvalidOperationException) { /* zaten kapanmış */ }
        catch (TimeoutException ex) { Log.Error("GoodbyeDPI sonlandırılamadı.", ex); throw; }
        finally
        {
            if (p.HasExited) { p.Dispose(); _proc = null; TryDeletePid(); }
        }
    }

    private static async Task<bool> SendCtrlCAsync(Process p)
    {
        await ConsoleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Kendi sürecimizin Ctrl+C ile kapanmaması için işleyiciyi devre dışı bırakıp hedefin konsoluna bağlanıyoruz.
            Native.FreeConsole();
            if (!Native.AttachConsole((uint)p.Id)) return false;
            Native.SetConsoleCtrlHandler(IntPtr.Zero, true);
            try
            {
                Native.GenerateConsoleCtrlEvent(Native.CTRL_C_EVENT, 0);
            }
            finally
            {
                Native.FreeConsole();
            }
            try
            {
                await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                return true;
            }
            catch (TimeoutException) { return false; }
            finally
            {
                // Olay asenkron teslim edilir; işleyiciyi yalnızca hedef kapandıktan/süre dolduktan sonra geri açıyoruz.
                Native.SetConsoleCtrlHandler(IntPtr.Zero, false);
            }
        }
        finally { ConsoleGate.Release(); }
    }

    private static string ArgumentBuilder(IReadOnlyList<string> args) => Core.Options.ArgumentBuilder.ToDisplayString(args);

    private static void WritePid(int pid)
    {
        try { File.WriteAllText(AppInfo.PidFile, pid.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDeletePid()
    {
        try { File.Delete(AppInfo.PidFile); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
