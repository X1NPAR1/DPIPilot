using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.Engine;
using DPIPilot.Probe;

namespace DPIPilot.App.ViewModels;

public sealed record StepCell(string Name, bool? Ok);

/// <summary>Hızlı test satırı: her sitede DNS → TCP → TLS → HTTPS adımları ayrı ayrı gösterilir.</summary>
public sealed record QuickResultRow(TargetResult R, bool IsControl)
{
    public string Host => R.Host;
    public bool Ok => R.Success;
    public string Latency => R.LatencyMs is { } ms ? $"{ms} ms" : "—";
    public string Detail => R.Success ? Loc.T("StepOk") : R.Explain;
    public string Role => Loc.T(IsControl ? "RoleControl" : "RoleTarget");
    public IReadOnlyList<StepCell> Steps =>
    [
        Cell("DNS", ProbeStage.Dns), Cell("TCP", ProbeStage.Tcp), Cell("TLS", ProbeStage.Tls), Cell("HTTPS", ProbeStage.Http),
    ];
    // Başarısız adımdan öncekiler geçti, başarısız olan ✗, sonrakiler denenmedi (null).
    private StepCell Cell(string name, ProbeStage stage) =>
        new(name, R.Success || stage < R.FailedAt ? true : stage == R.FailedAt ? false : null);
}

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    [ObservableProperty] private DpiState _state = DpiState.Off;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _uptime = "—";
    [ObservableProperty] private bool _isTesting;
    [ObservableProperty] private bool _rescanSuggested;
    [ObservableProperty] private bool _hasConflicts;
    [ObservableProperty] private string _conflictText = "";

    public ObservableCollection<QuickResultRow> QuickResults { get; } = [];

    public string QuickSummary
    {
        get
        {
            var ok = QuickResults.Where(r => r.Ok && r.R.LatencyMs is not null).ToList();
            return Loc.F("QuickSummary", QuickResults.Count(r => r.Ok), QuickResults.Count, ok.Count == 0 ? "—" : $"{(int)ok.Average(r => r.R.LatencyMs!.Value)} ms");
        }
    }
    public bool QuickAllOk => QuickResults.Count > 0 && QuickResults.All(r => r.Ok);
    private IReadOnlyList<Conflict> _conflicts = [];

    public bool IsAdmin => Elevation.IsAdministrator;
    public bool IsBusy => State is DpiState.Starting or DpiState.Stopping;
    public bool IsOn => State == DpiState.On;
    public string StateText => Loc.T("State" + State);
    public string StateHint => State switch
    {
        DpiState.On => Loc.T("StateOnHint"),
        DpiState.Starting or DpiState.Stopping => Loc.T("StateStartingHint"),
        DpiState.Error => Loc.T("StateErrorHint"),
        _ => Loc.T("StateOffHint"),
    };
    public string ActiveProfileName => _shell.Services.ActiveProfile.Name;
    public string ActiveProfileCmd => _shell.Services.ActiveProfile.CommandLine;
    public string IspText => _shell.Services.Isp.IsKnown
        ? $"{_shell.Services.Isp.Name}{(_shell.Services.Isp.Asn is { } a ? $" · AS{a}" : "")}"
        : Loc.T("Testing");
    public string LastDetectionText => _shell.Services.Settings.LastDetection is { } d
        ? $"{d.Isp} · {d.At:dd.MM.yyyy} · {d.CommandLine}"
        : Loc.T("NoDetection");
    public string? StartupProblem => _shell.Services.StartupProblem;

    public HomeViewModel(ShellViewModel shell)
    {
        _shell = shell;
        QuickResults.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(QuickSummary)); OnPropertyChanged(nameof(QuickAllOk)); };
        var s = shell.Services;
        s.Controller.StateChanged += (_, e) => ShellViewModel.Ui(() =>
        {
            State = e.State;
            ErrorMessage = e.State == DpiState.Error ? e.Message ?? s.Controller.LastError : null;
        });
        s.IspChanged += (_, _) => ShellViewModel.Ui(() => OnPropertyChanged(nameof(IspText)));
        s.Catalog.Changed += (_, _) => ShellViewModel.Ui(RefreshProfile);
        Loc.Instance.LanguageChanged += (_, _) => { OnPropertyChanged(nameof(StateText)); OnPropertyChanged(nameof(StateHint)); OnPropertyChanged(nameof(LastDetectionText)); };
        _clock.Tick += (_, _) => UpdateUptime();
        _clock.Start();
    }

    partial void OnStateChanged(DpiState value)
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(StateHint));
        ToggleCommand.NotifyCanExecuteChanged();
        UpdateUptime();
    }

    public void RefreshProfile()
    {
        OnPropertyChanged(nameof(ActiveProfileName));
        OnPropertyChanged(nameof(ActiveProfileCmd));
        OnPropertyChanged(nameof(LastDetectionText));
    }

    private void UpdateUptime()
    {
        var since = _shell.Services.Controller.StartedAt;
        Uptime = since is null ? "—" : (DateTime.Now - since.Value).ToString(@"hh\:mm\:ss");
    }

    private bool CanToggle() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanToggle))]
    public async Task Toggle()
    {
        if (State is DpiState.On) { await _shell.Guard(() => _shell.Services.DisableAsync(), Loc.T("StateError")); return; }
        await TurnOnAsync(null);
    }

    public async Task TurnOnAsync(Core.Profiles.Profile? profile)
    {
        if (!IsAdmin) { await _shell.Dialogs.InfoAsync(Loc.T("NotAdminTitle"), Loc.T("NotAdminMsg")); return; }
        if (!await EnsureNoConflictsAsync()) return;
        // GoodbyeDPI aynı anda tek profille çalışır: iki kopya aynı paketleri iki kez işler ve bağlantıyı bozar.
        var current = _shell.Services.ActiveProfile;
        if (profile is not null && profile.Id != current.Id && _shell.Services.Controller.State == DpiState.On
            && !await _shell.Dialogs.ConfirmAsync(Loc.T("SwitchTitle"), Loc.F("SwitchMsg", current.Name, profile.Name), Loc.T("SwitchConfirm"), Loc.T("Cancel")))
            return;
        try
        {
            await _shell.Services.EnableAsync(profile);
            RescanSuggested = false;
        }
        catch (Exception ex) when (ex is DpiStartException or ArgumentException or InvalidOperationException or IOException)
        {
            // Durum makinesi zaten Hata durumunda; mesaj ana ekranda gösteriliyor.
            ErrorMessage = _shell.Services.Controller.LastError ?? ex.Message;
            State = DpiState.Error;
        }
        RefreshProfile();
    }

    /// <summary>Çakışan araç varsa kullanıcıya sorar ve onaylarsa durdurur. Devam edilebilirse true.</summary>
    public async Task<bool> EnsureNoConflictsAsync()
    {
        RefreshConflicts();
        if (!HasConflicts) return true;
        foreach (var c in _conflicts)
        {
            var ok = await _shell.Dialogs.ConfirmAsync(Loc.T("ConflictTitle"), c.Display + "\n\n" + Loc.F("ConfirmStopService", c.Name), Loc.T("StopConflicts"), Loc.T("Cancel"));
            if (!ok) return false;
            try { _shell.Services.ResolveConflict(c); }
            catch (Exception ex)
            {
                Core.Log.Error("Çakışma giderilemedi", ex);
                await _shell.Dialogs.InfoAsync(Loc.T("ConflictTitle"), ex.Message);
                return false;
            }
        }
        RefreshConflicts();
        return !HasConflicts;
    }

    [RelayCommand]
    public void RefreshConflicts()
    {
        try
        {
            _conflicts = _shell.Services.ScanConflicts();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            _conflicts = [];
        }
        HasConflicts = _conflicts.Count > 0;
        ConflictText = string.Join(Environment.NewLine, _conflicts.Select(c => c.Display));
    }

    [RelayCommand]
    private async Task StopConflicts()
    {
        if (!IsAdmin) { await _shell.Dialogs.InfoAsync(Loc.T("NotAdminTitle"), Loc.T("NotAdminMsg")); return; }
        await EnsureNoConflictsAsync();
    }

    [RelayCommand]
    private async Task TestConnection()
    {
        IsTesting = true;
        QuickResults.Clear();
        try
        {
            var res = await _shell.Services.QuickTestAsync(CancellationToken.None);
            var controls = _shell.Services.Settings.ControlTargets;
            foreach (var r in res) QuickResults.Add(new QuickResultRow(r, controls.Contains(r.Host)));
        }
        finally { IsTesting = false; }
    }

    [RelayCommand] private void GoFinder() => _shell.Page = Page.Finder;
    [RelayCommand] private void GoProfiles() => _shell.Page = Page.Profiles;
    [RelayCommand] private void RestartAsAdmin() { if (Elevation.RestartElevated()) System.Windows.Application.Current.Shutdown(); }
    [RelayCommand] private void DismissRescan() => RescanSuggested = false;

    /// <summary>Bağlantı izleme sonucu: hedefler art arda başarısızsa yeniden tarama önerilir.</summary>
    public void OnMonitorResult(IReadOnlyList<TargetResult> results)
    {
        QuickResults.Clear();
        var controls = _shell.Services.Settings.ControlTargets;
        foreach (var r in results) QuickResults.Add(new QuickResultRow(r, controls.Contains(r.Host)));
    }
}
