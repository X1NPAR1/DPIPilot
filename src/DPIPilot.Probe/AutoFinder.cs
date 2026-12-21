using DPIPilot.Core;
using DPIPilot.Core.Options;
using DPIPilot.Core.Profiles;
using DPIPilot.Core.Settings;
using DPIPilot.Engine;
using DPIPilot.Probe.Dns;

namespace DPIPilot.Probe;

public sealed record Candidate(string Id, string Name, IReadOnlyList<string> Args, bool DnsVariant = false)
{
    public string CommandLine => ArgumentBuilder.ToDisplayString(Args);
}

public sealed record CandidateResult(Candidate Candidate, bool Passed, bool StartFailed, IReadOnlyList<TargetResult> Targets, IReadOnlyList<TargetResult> Controls, string? Note)
{
    public int? AvgLatencyMs => Passed ? (int)Targets.Concat(Controls).Where(t => t.LatencyMs is not null).Average(t => t.LatencyMs!.Value) : null;
    public int TargetsOk => Targets.Count(t => t.Success);
    public int ControlsOk => Controls.Count(t => t.Success);
    /// <summary>Hedefler açıldı ama kontrol siteleri bozuldu.</summary>
    public bool BreaksOthers => !StartFailed && Targets.All(t => t.Success) && Controls.Any(c => !c.Success);
    public int Aggressiveness => ArgumentBuilder.Aggressiveness(ArgumentParser.Parse(Candidate.Args));
}

public enum FinderOutcome { Found, NoBlock, NothingWorks, NoInternet, Cancelled, EngineFailed }

public sealed record FinderResult(
    FinderOutcome Outcome, IspInfo Isp, DnsReport? Dns, IReadOnlyList<TargetResult> Baseline,
    IReadOnlyList<CandidateResult> Results, CandidateResult? Best, string Message)
{
    public IReadOnlyList<CandidateResult> Passing => Results.Where(r => r.Passed).ToList();
}

public enum FinderPhase { Preflight, Isp, Baseline, Dns, Testing, Done }

public sealed record FinderProgress(FinderPhase Phase, string Message, int Index = 0, int Total = 0, Candidate? Current = null, TargetResult? Target = null);

public sealed class FinderOptions
{
    public IReadOnlyList<string> Targets { get; init; } = AppSettings.DefaultTargets;
    public IReadOnlyList<string> Controls { get; init; } = AppSettings.DefaultControls;
    public ScanMode Mode { get; init; } = ScanMode.Fast;
    public bool DnsRedirectAuto { get; init; } = true;
    public string DnsRedirectAddr { get; init; } = "77.88.8.8";
    public int DnsRedirectPort { get; init; } = 1253;
    /// <summary>Hızlı modda bu kadar geçen aday bulununca durulur.</summary>
    public int FastStopAfter { get; init; } = 2;
    public TimeSpan SettleDelay { get; init; } = TimeSpan.FromMilliseconds(800);
}

/// <summary>
/// Otomatik mod bulucu. Ağ ve süreç erişimi arayüzlerle soyutlandığı için birim testlenebilir.
/// Akış: ön kontrol → ISS → taban ölçüm (DPI kapalı) → DNS teşhisi → aday döngüsü → puanlama.
/// </summary>
public sealed class AutoFinder(
    Func<IDpiProcess> processFactory,
    ITargetProbe probe,
    Func<CancellationToken, Task<bool>> internetCheck,
    Func<CancellationToken, Task<IspInfo>> ispDetect,
    Func<IEnumerable<string>, CancellationToken, Task<DnsReport>>? dnsDiagnose)
{
    public async Task<FinderResult> RunAsync(IReadOnlyList<Profile> profiles, FinderOptions o, IProgress<FinderProgress>? progress, CancellationToken ct)
    {
        void Report(FinderProgress p) => progress?.Report(p);
        var isp = IspInfo.Unknown;
        DnsReport? dns = null;
        IReadOnlyList<TargetResult> baseline = [];
        var results = new List<CandidateResult>();
        try
        {
            Report(new(FinderPhase.Preflight, "İnternet bağlantısı kontrol ediliyor…"));
            if (!await internetCheck(ct).ConfigureAwait(false))
                return new(FinderOutcome.NoInternet, isp, null, [], [], null, "İnternet bağlantısı yok. Kabloyu/Wi-Fi'ı kontrol edip tekrar deneyin.");

            Report(new(FinderPhase.Isp, "İnternet sağlayıcısı tespit ediliyor…"));
            isp = await ispDetect(ct).ConfigureAwait(false);
            Report(new(FinderPhase.Isp, $"{isp.Name} tespit edildi."));

            Report(new(FinderPhase.Baseline, "DPI kapalıyken siteler ölçülüyor…"));
            baseline = await ProbeAllAsync(o.Targets.Concat(o.Controls), null, 0, 0, Report, ct).ConfigureAwait(false);
            var baseTargets = baseline.Take(o.Targets.Count).ToList();
            var baseControls = baseline.Skip(o.Targets.Count).ToList();
            if (baseControls.All(c => !c.Success))
                return new(FinderOutcome.NoInternet, isp, null, baseline, [], null, "Engelsiz siteler bile açılmıyor; önce internet bağlantınızı kontrol edin.");
            if (baseTargets.All(t => t.Success))
                return new(FinderOutcome.NoBlock, isp, null, baseline, [], null, "Engel tespit edilmedi: hedef siteler DPI Pilot olmadan da açılıyor.");

            if (dnsDiagnose is not null)
            {
                Report(new(FinderPhase.Dns, "DNS engeli kontrol ediliyor…"));
                dns = await dnsDiagnose(o.Targets, ct).ConfigureAwait(false);
                Report(new(FinderPhase.Dns, dns.AnyBlocked ? "DNS engeli var: yönlendirmeli profiller öne alındı." : "DNS engeli yok; engel DPI (SNI) katmanında."));
            }

            var candidates = BuildCandidates(profiles, isp, dns?.AnyBlocked == true, o);
            var startFailures = 0;
            for (var i = 0; i < candidates.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var c = candidates[i];
                Report(new(FinderPhase.Testing, $"Profil {i + 1}/{candidates.Count} test ediliyor: {c.CommandLine}", i + 1, candidates.Count, c));
                var r = await TestCandidateAsync(c, o, i + 1, candidates.Count, Report, ct).ConfigureAwait(false);
                results.Add(r);
                if (r.StartFailed)
                {
                    // İlk iki aday da başlatılamıyorsa sorun profillerde değil, ortamda (yetki, çakışan araç, sürücü).
                    if (++startFailures >= 2 && results.All(x => x.StartFailed))
                        return new(FinderOutcome.EngineFailed, isp, dns, baseline, results, null, $"GoodbyeDPI başlatılamadı: {r.Note}");
                    continue;
                }
                if (o.Mode == ScanMode.Fast && results.Count(x => x.Passed) >= o.FastStopAfter) break;
            }

            var best = Scorer.PickBest(results);
            return best is null
                ? new(FinderOutcome.NothingWorks, isp, dns, baseline, results, null,
                    "Hiçbir profil tüm hedefleri açamadı. Engel IP düzeyinde olabilir (GoodbyeDPI bunu aşamaz) veya Kapsamlı tarama deneyin.")
                : new(FinderOutcome.Found, isp, dns, baseline, results, best, $"Önerilen profil: {best.Candidate.Name}");
        }
        catch (OperationCanceledException)
        {
            return new(FinderOutcome.Cancelled, isp, dns, baseline, results, Scorer.PickBest(results), "Tarama iptal edildi.");
        }
    }

    internal static List<Candidate> BuildCandidates(IReadOnlyList<Profile> profiles, IspInfo isp, bool dnsBlocked, FinderOptions o)
    {
        var list = profiles.Select(p => new Candidate(p.Id, p.Name, p.Args)).ToList();
        if (!dnsBlocked || !o.DnsRedirectAuto) return list;

        // DNS engeli: zaten yönlendirmeli olanlar önce, sonra yönlendirmesizlerin yönlendirmeli varyantları.
        // Yönlendirmesiz orijinaller denenmez; DNS zehirliyken geçmeleri mümkün değil.
        var withDns = new List<Candidate>();
        var seen = new HashSet<string>();
        foreach (var c in list)
        {
            var opt = ArgumentParser.Parse(c.Args);
            Candidate v;
            if (opt.HasDnsRedirect) v = c;
            else
            {
                opt.DnsAddr = o.DnsRedirectAddr;
                opt.DnsPort = o.DnsRedirectPort;
                v = new Candidate(c.Id + "+dns", c.Name + " + DNS", ArgumentBuilder.Build(opt), DnsVariant: true);
            }
            if (seen.Add(string.Join(' ', v.Args))) withDns.Add(v);
        }
        return [.. withDns.Where(c => !c.DnsVariant), .. withDns.Where(c => c.DnsVariant)];
    }

    private async Task<CandidateResult> TestCandidateAsync(Candidate c, FinderOptions o, int idx, int total, Action<FinderProgress> report, CancellationToken ct)
    {
        var proc = processFactory();
        await using (proc.ConfigureAwait(false))
        {
            try
            {
                await proc.StartAsync(c.Args, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Log.Warn($"Aday başlatılamadı: {c.CommandLine}", ex);
                return new(c, false, true, [], [], ex.Message);
            }
            await Task.Delay(o.SettleDelay, ct).ConfigureAwait(false);

            var targets = new List<TargetResult>();
            foreach (var t in o.Targets)
            {
                var r = await probe.ProbeAsync(t, ct).ConfigureAwait(false);
                targets.Add(r);
                report(new(FinderPhase.Testing, $"Profil {idx}/{total}: {c.CommandLine}", idx, total, c, r));
                if (!r.Success && o.Mode == ScanMode.Fast) break;   // hızlı modda ilk başarısız hedefte aday elenir
            }
            var controls = new List<TargetResult>();
            if (targets.Count == o.Targets.Count && targets.All(t => t.Success))
            {
                foreach (var t in o.Controls)
                {
                    var r = await probe.ProbeAsync(t, ct).ConfigureAwait(false);
                    controls.Add(r);
                    report(new(FinderPhase.Testing, $"Profil {idx}/{total}: {c.CommandLine}", idx, total, c, r));
                }
            }
            if (!proc.IsRunning)
                return new(c, false, true, targets, controls, "GoodbyeDPI test sırasında kapandı.");
            var passed = targets.Count == o.Targets.Count && targets.All(t => t.Success) && controls.Count == o.Controls.Count && controls.All(t => t.Success);
            var note = passed ? null : controls.Any(x => !x.Success) ? "Diğer siteleri bozuyor" : "Hedefler açılmadı";
            Log.Info($"Aday {c.CommandLine}: {(passed ? "GEÇTİ" : "kaldı")} ({string.Join(", ", targets.Concat(controls).Select(t => $"{t.Host}={(t.Success ? t.LatencyMs + "ms" : t.FailedAt.ToString())}"))})");
            return new(c, passed, false, targets, controls, note);
        }
    }

    private async Task<IReadOnlyList<TargetResult>> ProbeAllAsync(IEnumerable<string> hosts, Candidate? c, int idx, int total, Action<FinderProgress> report, CancellationToken ct)
    {
        // Taban ölçümde siteler birbirinden bağımsız; paralel ölçmek süreyi kısaltır.
        var tasks = hosts.Select(h => probe.ProbeAsync(h, ct)).ToList();
        var res = await Task.WhenAll(tasks).ConfigureAwait(false);
        foreach (var r in res) report(new(FinderPhase.Baseline, "DPI kapalıyken ölçüm", idx, total, c, r));
        return res;
    }
}

public static class Scorer
{
    /// <summary>Gecikmeye eklenen agresiflik cezası (ms/puan): eşit hızda daha az müdahaleci profil kazanır.</summary>
    public const int AggressivenessPenaltyMs = 15;

    public static int Score(CandidateResult r) => (r.AvgLatencyMs ?? int.MaxValue / 2) + r.Aggressiveness * AggressivenessPenaltyMs;

    public static CandidateResult? PickBest(IEnumerable<CandidateResult> results) =>
        results.Where(r => r.Passed).OrderBy(Score).ThenBy(r => r.Candidate.Args.Count).FirstOrDefault();
}
