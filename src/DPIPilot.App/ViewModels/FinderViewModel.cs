using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.Core;
using DPIPilot.Core.Profiles;
using DPIPilot.Core.Settings;
using DPIPilot.Engine;
using DPIPilot.Probe;

namespace DPIPilot.App.ViewModels;

public sealed record LogRow(string Text, bool? Ok);

public sealed record ResultRow(CandidateResult Result, int Rank = 0, double Bar = 0)
{
    public string RankText => $"#{Rank}";
    public bool IsTop => Rank == 1;
    public string Impact => Result.Aggressiveness switch { <= 2 => Loc.T("ImpactLow"), <= 5 => Loc.T("ImpactMid"), _ => Loc.T("ImpactHigh") };
    public string Name => Result.Candidate.Name;
    public string Cmd => Result.Candidate.CommandLine;
    public string Targets => Result.StartFailed ? "—" : $"{Result.TargetsOk}/{Result.Targets.Count}";
    public string Controls => Result.Controls.Count == 0 ? "—" : $"{Result.ControlsOk}/{Result.Controls.Count}";
    public string Latency => Result.AvgLatencyMs is { } ms ? $"{ms} ms" : "—";
    public bool Passed => Result.Passed;
    public string Status => Result.Passed ? Loc.T("Passed") : Result.Note ?? Loc.T("Failed");
    public string Summary => Loc.F("ResultSummary", Latency, Targets, Controls);
}

public sealed partial class FinderViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private CancellationTokenSource? _cts;

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _thorough;
    [ObservableProperty] private string _phaseText = "";
    [ObservableProperty] private double _percent;
    [ObservableProperty] private string? _currentCmd;
    [ObservableProperty] private FinderResult? _result;
    [ObservableProperty] private ResultRow? _best;

    public ObservableCollection<LogRow> Log { get; } = [];
    public ObservableCollection<ResultRow> Rows { get; } = [];
    public ObservableCollection<ResultRow> OtherPassing { get; } = [];
    /// <summary>Geçen profiller puana göre sıralı (#1 = önerilen).</summary>
    public ObservableCollection<ResultRow> Ranked { get; } = [];
    public ObservableCollection<ResultRow> Failed { get; } = [];
    public string FailedHeader => Loc.F("NotWorking", Failed.Count);

    public bool HasResult => Result is not null;
    public bool HasBest => Best is not null;
    public bool DnsBlocked => Result?.Dns?.AnyBlocked == true;
    public string ResultMessage => Result?.Message ?? "";
    public string IspLine => Result is null ? "" : $"{Result.Isp.Name}{(Result.Isp.Asn is { } a ? $" · AS{a}" : "")}";
    public bool ResultIsGood => Result?.Outcome is FinderOutcome.Found or FinderOutcome.NoBlock;

    public FinderViewModel(ShellViewModel shell)
    {
        _shell = shell;
        _thorough = shell.Services.Settings.ScanMode == ScanMode.Thorough;
    }

    partial void OnResultChanged(FinderResult? value)
    {
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(DnsBlocked));
        OnPropertyChanged(nameof(ResultMessage));
        OnPropertyChanged(nameof(IspLine));
        OnPropertyChanged(nameof(ResultIsGood));
    }

    partial void OnBestChanged(ResultRow? value) => OnPropertyChanged(nameof(HasBest));

    [RelayCommand]
    private async Task Start()
    {
        if (!Elevation.IsAdministrator) { await _shell.Dialogs.InfoAsync(Loc.T("NotAdminTitle"), Loc.T("NotAdminMsg")); return; }
        if (!await _shell.Home.EnsureNoConflictsAsync()) return;

        var s = _shell.Services;
        var wasOn = s.Controller.State == DpiState.On;
        if (wasOn || s.Controller.State == DpiState.Error) await s.DisableAsync();   // taban ölçüm DPI kapalıyken yapılmalı

        IsRunning = true;
        Result = null; Best = null;
        Log.Clear(); Rows.Clear(); OtherPassing.Clear(); Ranked.Clear(); Failed.Clear();
        _cts = new CancellationTokenSource();
        var progress = new Progress<FinderProgress>(OnProgress);
        try
        {
            _ = s.GoodbyeDpiExe;
            var candidates = s.Catalog.CandidatesFor(s.Isp.IsKnown ? $"{s.Isp.Name} {s.Isp.RawName}" : null);
            var r = await Task.Run(() => s.CreateFinder().RunAsync(candidates, s.FinderOptions(Thorough ? ScanMode.Thorough : ScanMode.Fast), progress, _cts.Token));
            Show(r);
            if (r.Outcome is FinderOutcome.NoBlock && wasOn) await s.EnableAsync();
        }
        catch (Exception ex)
        {
            Core.Log.Error("Otomatik bulucu hatası", ex);
            await _shell.Dialogs.InfoAsync(Loc.T("AutoFind"), ex.Message);
        }
        finally
        {
            IsRunning = false;
            Percent = 100;
            _cts.Dispose();
            _cts = null;
        }
    }

    /// <summary>Sonucu ekrana yerleştirir (ekran görüntüsü modunda örnek veriyle de çağrılır).</summary>
    public void Show(FinderResult r)
    {
        Result = r;
        Rows.Clear(); OtherPassing.Clear(); Ranked.Clear(); Failed.Clear();
        foreach (var x in r.Results) Rows.Add(new ResultRow(x));
        var passing = r.Passing.OrderBy(x => x == r.Best ? 0 : 1).ThenBy(Scorer.Score).ToList();
        var worst = passing.Select(x => x.AvgLatencyMs ?? 0).DefaultIfEmpty(1).Max();
        for (var i = 0; i < passing.Count; i++)
            Ranked.Add(new ResultRow(passing[i], i + 1, Math.Max(0.06, (passing[i].AvgLatencyMs ?? 0) / (double)Math.Max(1, worst))));
        foreach (var x in r.Results.Where(x => !x.Passed)) Failed.Add(new ResultRow(x));
        OnPropertyChanged(nameof(FailedHeader));
        Best = Ranked.FirstOrDefault();
        foreach (var x in Ranked.Skip(1)) OtherPassing.Add(x);
        PhaseText = Loc.T("ScanDone");

        if (r.Best is not null && r.Outcome == FinderOutcome.Found)
        {
            var s = _shell.Services;
            var res = new ProfileTestResult { At = DateTime.Now, Passed = true, AvgLatencyMs = r.Best.AvgLatencyMs, Isp = r.Isp.Name, Summary = "Otomatik Bul" };
            var source = s.Catalog.Find(r.Best.Candidate.Id);
            if (source is not null && !r.Best.Candidate.DnsVariant) s.Catalog.RecordResult(source.Id, res);
            foreach (var other in r.Results.Where(x => !x.Passed && !x.StartFailed && !x.Candidate.DnsVariant))
                if (s.Catalog.Find(other.Candidate.Id) is { } p)
                    s.Catalog.RecordResult(p.Id, new ProfileTestResult { At = DateTime.Now, Passed = false, Isp = r.Isp.Name, Summary = other.Note });
        }
    }

    private void OnProgress(FinderProgress p)
    {
        if (p.Target is { } t)
        {
            var ok = t.Success ? "✓" : "✗";
            var where = p.Phase == FinderPhase.Baseline ? "DPI kapalı" : $"{p.Index}/{p.Total}";
            Log.Add(new LogRow($"{where} · {t.Host} {ok} {t.Explain}", t.Success));
        }
        else
        {
            PhaseText = p.Message;
            Log.Add(new LogRow(p.Message, null));
        }
        if (Log.Count > 400) Log.RemoveAt(0);
        CurrentCmd = p.Current?.CommandLine;
        Percent = p.Phase switch
        {
            FinderPhase.Preflight => 2,
            FinderPhase.Isp => 5,
            FinderPhase.Baseline => 10,
            FinderPhase.Dns => 14,
            FinderPhase.Testing when p.Total > 0 => 15 + 85.0 * (p.Index - 1) / p.Total,
            _ => Percent,
        };
    }

    [RelayCommand] private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private async Task UseBest() => await UseRow(Best);

    [RelayCommand]
    private async Task UseRow(ResultRow? row)
    {
        if (row is null || Result is null) return;
        var s = _shell.Services;
        var res = new ProfileTestResult { At = DateTime.Now, Passed = true, AvgLatencyMs = row.Result.AvgLatencyMs, Isp = Result.Isp.Name, Summary = "Otomatik Bul" };
        // Hazır profil aynen geçtiyse onu kullan; DNS varyantı vb. ise "Bulunan" profil olarak kaydet.
        var profile = !row.Result.Candidate.DnsVariant && s.Catalog.Find(row.Result.Candidate.Id) is { } existing
            ? existing
            : s.Catalog.SaveFound(row.Result.Candidate.Args, row.Result.Candidate.Name, res);
        s.Settings.LastDetection = new DetectionRecord { Isp = Result.Isp.Name, At = DateTime.Now, ProfileId = profile.Id, CommandLine = profile.CommandLine };
        s.Settings.ActiveProfileId = profile.Id;
        s.SaveSettings();
        Core.Log.Info($"Profil seçildi: {profile.Name} ({profile.CommandLine})");
        await _shell.Home.TurnOnAsync(profile);
        _shell.Page = Page.Home;
    }

    [RelayCommand]
    private async Task SetWindowsDns()
    {
        if (!await _shell.Dialogs.ConfirmAsync(Loc.T("SetWindowsDns"), Loc.T("ConfirmDns"), Loc.T("Yes"), Loc.T("No"))) return;
        await _shell.Guard(() => { _shell.Services.ApplyWindowsDns(); return Task.CompletedTask; }, Loc.T("SetWindowsDns"));
        _shell.Settings.Refresh();
    }
}
