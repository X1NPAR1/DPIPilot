using DPIPilot.Core.Profiles;
using DPIPilot.Core.Settings;
using DPIPilot.Engine;
using DPIPilot.Probe;
using DPIPilot.Probe.Dns;

namespace DPIPilot.Tests;

/// <summary>Sahte "ağ": hangi argümanlar etkinken hangi sitelerin açıldığını simüle eder.</summary>
internal sealed class FakeNet
{
    public IReadOnlyList<string>? Active;
    public Func<IReadOnlyList<string>?, string, bool> Works = (_, _) => true;
    public HashSet<string> FailToStart = [];
    public int Started;
}

internal sealed class FakeProcess(FakeNet net) : IDpiProcess
{
    public bool IsRunning { get; private set; }
    public int? ProcessId => IsRunning ? 1 : null;
    public event EventHandler<int>? Exited;

    public Task StartAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        net.Started++;
        if (net.FailToStart.Contains(string.Join(' ', args))) throw new DpiStartException("WinDivert açılamadı", "");
        net.Active = args;
        IsRunning = true;
        return Task.CompletedTask;
    }

    public void Crash() { IsRunning = false; net.Active = null; Exited?.Invoke(this, 1); }

    public Task StopAsync() { IsRunning = false; net.Active = null; return Task.CompletedTask; }
    public ValueTask DisposeAsync() => new(StopAsync());
}

internal sealed class FakeProbe(FakeNet net, Func<string, int>? latency = null) : ITargetProbe
{
    public Task<TargetResult> ProbeAsync(string host, CancellationToken ct) =>
        Task.FromResult(net.Works(net.Active, host)
            ? new TargetResult(host, true, ProbeStage.Done, latency?.Invoke(string.Join(' ', net.Active ?? [])) ?? 100, null, "1.2.3.4", 1)
            : new TargetResult(host, false, ProbeStage.Tls, null, "reset", "1.2.3.4", 2));
}

public class FinderTests
{
    private static readonly FinderOptions Opts = new()
    {
        Targets = ["discord.com", "gateway.discord.gg"], Controls = ["www.google.com"], SettleDelay = TimeSpan.Zero,
    };

    private static Profile P(string id, params string[] args) => new() { Id = id, Name = id, Args = [.. args], Category = ProfileCategory.Builtin };

    private static AutoFinder Finder(FakeNet net, Func<string, int>? latency = null, bool dnsBlocked = false, bool internet = true) => new(
        () => new FakeProcess(net), new FakeProbe(net, latency),
        _ => Task.FromResult(internet),
        _ => Task.FromResult(new IspInfo("Superonline", 34984, "1.1.1.1", "Superonline")),
        (h, _) => Task.FromResult(new DnsReport(
            h.Select(x => new DnsVerdict(x, dnsBlocked, "", new DnsAnswer(DnsStatus.Ok, [], "s"), new DnsAnswer(DnsStatus.Ok, [], "t"))).ToList(), [])));

    private static bool IsTarget(string h) => h.Contains("discord");

    [Fact]
    public async Task No_internet_short_circuits()
    {
        var r = await Finder(new FakeNet(), internet: false).RunAsync([P("a", "-9")], Opts, null, default);
        Assert.Equal(FinderOutcome.NoInternet, r.Outcome);
    }

    [Fact]
    public async Task No_block_is_reported_without_testing_profiles()
    {
        var net = new FakeNet();
        var r = await Finder(net).RunAsync([P("a", "-9")], Opts, null, default);
        Assert.Equal(FinderOutcome.NoBlock, r.Outcome);
        Assert.Equal(0, net.Started);
    }

    [Fact]
    public async Task Picks_profile_that_opens_targets_without_breaking_controls()
    {
        var net = new FakeNet
        {
            Works = (a, h) => !IsTarget(h) ? a is null || a[0] != "-4" : a is not null && (a[0] == "-4" || a[0] == "-5"),
        };
        var r = await Finder(net).RunAsync([P("m4", "-4"), P("m9", "-9"), P("m5", "-5")], Opts, null, default);
        Assert.Equal(FinderOutcome.Found, r.Outcome);
        Assert.Equal("m5", r.Best!.Candidate.Id);
        Assert.True(r.Results.Single(x => x.Candidate.Id == "m4").BreaksOthers);
    }

    [Fact]
    public async Task Fast_mode_stops_after_two_passes_thorough_tests_all()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h) || a is not null };
        var profiles = new[] { P("a", "-5"), P("b", "-6"), P("c", "-7"), P("d", "-8") };
        var fast = await Finder(net).RunAsync(profiles, Opts, null, default);
        Assert.Equal(2, fast.Results.Count);

        var thorough = await Finder(net).RunAsync(profiles, new FinderOptions
        {
            Targets = Opts.Targets, Controls = Opts.Controls, SettleDelay = TimeSpan.Zero, Mode = ScanMode.Thorough,
        }, null, default);
        Assert.Equal(4, thorough.Results.Count);
    }

    [Fact]
    public async Task Lower_latency_and_less_aggressive_wins()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h) || a is not null };
        var lat = (string args) => args.Contains("set-ttl") ? 90 : 100;   // set-ttl 10 ms hızlı ama +3 agresiflik = +45 ms ceza
        var r = await Finder(net, lat).RunAsync([P("ttl", "-5", "--set-ttl", "5"), P("plain", "-5")],
            new FinderOptions { Targets = Opts.Targets, Controls = Opts.Controls, SettleDelay = TimeSpan.Zero, Mode = ScanMode.Thorough }, null, default);
        Assert.Equal("plain", r.Best!.Candidate.Id);
    }

    [Fact]
    public async Task Dns_block_tries_redirect_variants()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h) || (a is not null && a.Contains("--dns-addr")) };
        var r = await Finder(net, dnsBlocked: true).RunAsync([P("m5", "-5"), P("m9", "-9")], Opts, null, default);
        Assert.Equal(FinderOutcome.Found, r.Outcome);
        Assert.All(r.Results, x => Assert.Contains("--dns-addr", x.Candidate.Args));
        Assert.Equal(["-5", "--dns-addr", "77.88.8.8", "--dns-port", "1253"], r.Best!.Candidate.Args);
    }

    [Fact]
    public async Task Repeated_start_failures_abort_with_engine_failed()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h), FailToStart = ["-5", "-9"] };
        var r = await Finder(net).RunAsync([P("a", "-5"), P("b", "-9"), P("c", "-6")], Opts, null, default);
        Assert.Equal(FinderOutcome.EngineFailed, r.Outcome);
    }

    [Fact]
    public async Task Nothing_works_when_no_profile_passes()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h) };
        var r = await Finder(net).RunAsync([P("a", "-5"), P("b", "-9")], Opts, null, default);
        Assert.Equal(FinderOutcome.NothingWorks, r.Outcome);
        Assert.Null(r.Best);
    }

    [Fact]
    public async Task Cancellation_returns_partial_result()
    {
        var net = new FakeNet { Works = (a, h) => !IsTarget(h) };
        using var cts = new CancellationTokenSource();
        var progress = new Progress<FinderProgress>(p => { if (p.Index == 2) cts.Cancel(); });
        var r = await Finder(net).RunAsync([P("a", "-5"), P("b", "-9"), P("c", "-6")], Opts,
            new SyncProgress(p => { if (p.Index == 2) cts.Cancel(); }), cts.Token);
        Assert.Equal(FinderOutcome.Cancelled, r.Outcome);
        Assert.Null(net.Active);   // aday süreç kapatıldı
    }

    private sealed class SyncProgress(Action<FinderProgress> a) : IProgress<FinderProgress>
    {
        public void Report(FinderProgress value) => a(value);
    }
}

public class ControllerTests
{
    [Fact]
    public async Task Watchdog_restarts_then_gives_up_after_three_crashes()
    {
        var net = new FakeNet();
        FakeProcess? last = null;
        await using var c = new DpiController(() => last = new FakeProcess(net));
        var states = new List<DpiState>();
        c.StateChanged += (_, e) => states.Add(e.State);

        await c.StartAsync(["-5"]);
        Assert.Equal(DpiState.On, c.State);

        last!.Crash();
        await WaitFor(() => c.State == DpiState.On && net.Started == 2, 5000);
        last!.Crash();
        await WaitFor(() => c.State == DpiState.On && net.Started == 3, 6000);
        last!.Crash();
        await WaitFor(() => c.State == DpiState.Error, 3000);
        Assert.Equal(3, net.Started);
        Assert.Contains("bekçi", c.LastError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Start_failure_sets_error_state()
    {
        var net = new FakeNet { FailToStart = ["-5"] };
        await using var c = new DpiController(() => new FakeProcess(net));
        await Assert.ThrowsAsync<DpiStartException>(() => c.StartAsync(["-5"]));
        Assert.Equal(DpiState.Error, c.State);
    }

    private static async Task WaitFor(Func<bool> cond, int ms)
    {
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (!cond())
        {
            if (DateTime.UtcNow > until) throw new TimeoutException("Koşul gerçekleşmedi");
            await Task.Delay(20);
        }
    }
}
