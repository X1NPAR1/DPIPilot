using DPIPilot.Core;

namespace DPIPilot.Engine;

public enum DpiState { Off, Starting, On, Stopping, Error }

public sealed class DpiStateChangedEventArgs(DpiState state, string? message) : EventArgs
{
    public DpiState State { get; } = state;
    public string? Message { get; } = message;
}

/// <summary>
/// Uygulamanın tek DPI anahtarı: durum makinesi + bekçi (watchdog).
/// Süreç beklenmedik kapanırsa artan beklemeyle yeniden başlatır; 2 dakikada 3 çöküşte durur ve hata bildirir.
/// </summary>
public sealed class DpiController(Func<IDpiProcess> processFactory) : IAsyncDisposable
{
    private const int MaxCrashes = 3;
    private static readonly TimeSpan CrashWindow = TimeSpan.FromMinutes(2);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<DateTime> _crashes = [];
    private IDpiProcess? _proc;
    private IReadOnlyList<string> _args = [];

    public DpiState State { get; private set; } = DpiState.Off;
    public DateTime? StartedAt { get; private set; }
    public string? LastError { get; private set; }
    public IReadOnlyList<string> CurrentArgs => _args;
    public bool WatchdogEnabled { get; set; } = true;
    public int? ProcessId => _proc?.ProcessId;

    public event EventHandler<DpiStateChangedEventArgs>? StateChanged;
    /// <summary>Bekçi bir yeniden başlatma yaptı (bildirim için).</summary>
    public event EventHandler<int>? Restarted;

    public async Task StartAsync(IReadOnlyList<string> args, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
            _args = args;
            _crashes.Clear();
            await StartCoreAsync(ct).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (State == DpiState.Off) return;
            SetState(DpiState.Stopping);
            await StopCoreAsync().ConfigureAwait(false);
            SetState(DpiState.Off);
        }
        finally { _gate.Release(); }
    }

    private async Task StartCoreAsync(CancellationToken ct)
    {
        SetState(DpiState.Starting);
        var p = processFactory();
        p.Exited += OnUnexpectedExit;
        try
        {
            await p.StartAsync(_args, ct).ConfigureAwait(false);
            _proc = p;
            StartedAt = DateTime.Now;
            LastError = null;
            SetState(DpiState.On);
        }
        catch (OperationCanceledException)
        {
            p.Exited -= OnUnexpectedExit;
            await p.DisposeAsync().ConfigureAwait(false);
            SetState(DpiState.Off);
            throw;
        }
        catch (Exception ex)
        {
            p.Exited -= OnUnexpectedExit;
            await p.DisposeAsync().ConfigureAwait(false);
            LastError = ex is DpiStartException d && !string.IsNullOrWhiteSpace(d.Output)
                ? $"{ex.Message}\n{d.Output.Trim()}" : ex.Message;
            Log.Error("DPI başlatılamadı: " + LastError);
            SetState(DpiState.Error, LastError);
            throw;
        }
    }

    private async Task StopCoreAsync()
    {
        var p = _proc;
        _proc = null;
        StartedAt = null;
        if (p is null) return;
        p.Exited -= OnUnexpectedExit;
        await p.DisposeAsync().ConfigureAwait(false);
    }

    private async void OnUnexpectedExit(object? sender, int exitCode)
    {
        try
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!ReferenceEquals(sender, _proc)) return;   // eski süreç; yok say
                _proc = null;
                StartedAt = null;
                Log.Warn($"GoodbyeDPI beklenmedik şekilde kapandı (kod {exitCode}).");
                if (!WatchdogEnabled)
                {
                    SetState(DpiState.Error, $"GoodbyeDPI kapandı (kod {exitCode}).");
                    return;
                }

                var now = DateTime.Now;
                _crashes.RemoveAll(t => now - t > CrashWindow);
                _crashes.Add(now);
                if (_crashes.Count >= MaxCrashes)
                {
                    LastError = $"GoodbyeDPI {MaxCrashes} kez art arda kapandı; bekçi durdu.";
                    SetState(DpiState.Error, LastError);
                    return;
                }

                var delay = TimeSpan.FromSeconds(Math.Pow(2, _crashes.Count - 1));
                SetState(DpiState.Starting, $"Yeniden başlatılıyor ({_crashes.Count}/{MaxCrashes - 1})…");
                await Task.Delay(delay).ConfigureAwait(false);
                try
                {
                    await StartCoreAsync(CancellationToken.None).ConfigureAwait(false);
                    Restarted?.Invoke(this, _crashes.Count);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // StartCoreAsync zaten Error durumuna geçirdi.
                }
            }
            finally { _gate.Release(); }
        }
        catch (Exception ex)
        {
            Log.Error("Bekçi hatası", ex);
        }
    }

    private void SetState(DpiState s, string? message = null)
    {
        State = s;
        StateChanged?.Invoke(this, new DpiStateChangedEventArgs(s, message));
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _gate.Dispose();
    }
}
