using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.Core.Options;
using DPIPilot.Core.Profiles;

namespace DPIPilot.App.ViewModels;

public sealed record ModeChoice(int? Value, string Label);

/// <summary>Tek bir bayrak satırı: onay kutusu + (gerekirse) değer kutusu + Türkçe ipucu.</summary>
public sealed partial class FlagRow : ObservableObject
{
    private readonly Action _changed;
    public string Flag { get; }
    public string Help { get; }
    public bool HasValue { get; }
    public string Placeholder { get; }
    public string Group { get; }
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private string _value = "";

    public FlagRow(string group, string flag, string help, bool hasValue, string placeholder, Action changed)
    {
        Group = group; Flag = flag; Help = help; HasValue = hasValue; Placeholder = placeholder; _changed = changed;
    }

    partial void OnEnabledChanged(bool value) => _changed();
    partial void OnValueChanged(string value) { if (!Enabled && value.Length > 0) Enabled = true; else _changed(); }
}

public sealed partial class EditorViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;
    private readonly Profile? _original;
    private bool _loading;
    /// <summary>Arayüzde satırı olmayan değerler (çoklu --port, --fake-from-hex…) kaydederken korunur.</summary>
    private readonly List<string> _extras = [];

    public IReadOnlyList<ModeChoice> Modes { get; }
    public IReadOnlyList<FlagRow> Flags { get; }
    public IEnumerable<IGrouping<string, FlagRow>> Groups => Flags.GroupBy(f => f.Group);

    [ObservableProperty] private string _name;
    [ObservableProperty] private ModeChoice _mode;
    [ObservableProperty] private string _commandLine = "";
    [ObservableProperty] private string _errors = "";
    public bool HasErrors => Errors.Length > 0;

    public EditorViewModel(ShellViewModel shell, Profile? source, bool asCopy = false)
    {
        _shell = shell;
        _original = source is { IsEditable: true } && !asCopy ? source : null;
        Modes =
        [
            new(null, Loc.T("NoMode")),
            new(1, "-1 · eski, en uyumlu"), new(2, "-2 · eski"), new(3, "-3 · eski"), new(4, "-4 · eski, en hızlı"),
            new(5, "-5 · otomatik TTL"), new(6, "-6 · wrong-seq"), new(7, "-7 · wrong-chksum"), new(8, "-8 · seq + chksum"), new(9, "-9 · varsayılan (+QUIC engeli)"),
        ];
        string gH = Loc.T("GroupHttp"), gS = Loc.T("GroupHttps"), gF = Loc.T("GroupFake"), gD = Loc.T("GroupDns"), gO = Loc.T("GroupOther");
        Flags =
        [
            new(gH, "-p", "Pasif DPI'nin gönderdiği sahte yönlendirme ve bağlantı kesme paketlerini engeller.", false, "", Rebuild),
            new(gH, "-r", "HTTP 'Host' başlığını 'hoSt' olarak yazar.", false, "", Rebuild),
            new(gH, "-s", "Host başlığındaki boşluğu kaldırır.", false, "", Rebuild),
            new(gH, "-m", "Alan adı harflerini karıştırır (tEsT.cOm).", false, "", Rebuild),
            new(gH, "-a", "Method ile adres arasına ek boşluk (bazı siteleri bozabilir).", false, "", Rebuild),
            new(gH, "-w", "HTTP'yi yalnızca 80'de değil tüm portlarda arar.", false, "", Rebuild),
            new(gH, "-f", "HTTP ilk paketini bu boyutta parçalara böler.", true, "2", Rebuild),
            new(gH, "-k", "Kalıcı (keep-alive) HTTP bağlantılarında parçalama boyutu.", true, "2", Rebuild),
            new(gH, "-n", "-k ile ilk parçanın onayını beklemez.", false, "", Rebuild),
            new(gS, "-e", "HTTPS el sıkışmasını (ClientHello) bu boyutta parçalar.", true, "2", Rebuild),
            new(gS, "--frag-by-sni", "Paketi tam alan adının (SNI) önünden böler.", false, "", Rebuild),
            new(gS, "--native-frag", "Pencere boyutunu küçültmeden parçalar; daha hızlı.", false, "", Rebuild),
            new(gS, "--reverse-frag", "Parçaları ters sırada gönderir.", false, "", Rebuild),
            new(gS, "--max-payload", "Büyük veri paketlerini işlemez (CPU tasarrufu). Boş = 1200.", true, "1200", Rebuild),
            new(gF, "--wrong-chksum", "Sahte isteği bozuk sağlama toplamıyla gönderir (güvenli).", false, "", Rebuild),
            new(gF, "--wrong-seq", "Sahte isteği geçmiş sıra numarasıyla gönderir.", false, "", Rebuild),
            new(gF, "--set-ttl", "Sahte isteği bu TTL ile gönderir. Riskli: bazı siteleri bozabilir.", true, "5", Rebuild),
            new(gF, "--auto-ttl", "TTL'i mesafeye göre otomatik ayarlar. Biçim a1-a2-m, boş = 1-4-10.", true, "1-4-10", Rebuild),
            new(gF, "--min-ttl", "Sahte istek için en küçük TTL mesafesi.", true, "3", Rebuild),
            new(gF, "--fake-gen", "Rastgele içerikli sahte paket sayısı (1–30).", true, "5", Rebuild),
            new(gF, "--fake-resend", "Her sahte paketi kaç kez göndereceği.", true, "1", Rebuild),
            new(gF, "--fake-with-sni", "Bu alan adıyla Firefox benzeri sahte ClientHello üretir.", true, "www.w3.org", Rebuild),
            new(gD, "--dns-addr", "DNS isteklerini bu IPv4 adresine yönlendirir.", true, "77.88.8.8", Rebuild),
            new(gD, "--dns-port", "Yönlendirilen DNS portu.", true, "1253", Rebuild),
            new(gD, "--dnsv6-addr", "IPv6 DNS isteklerini bu adrese yönlendirir.", true, "2a02:6b8::feed:0ff", Rebuild),
            new(gD, "--dnsv6-port", "IPv6 DNS portu.", true, "1253", Rebuild),
            new(gO, "-q", "QUIC/HTTP3'ü engeller; tarayıcı TCP'ye geçer.", false, "", Rebuild),
            new(gO, "--port", "Parçalama yapılacak ek TCP portu.", true, "8443", Rebuild),
            new(gO, "--ip-id", "Bu IP ID'li sahte kesme paketlerini düşürür.", true, "0", Rebuild),
        ];
        _name = source is null ? Loc.T("NewProfile") : asCopy || !source.IsEditable ? source.Name + " (kopya)" : source.Name;
        _mode = Modes[0];
        Load(source?.ToOptions() ?? new GoodbyeDpiOptions { Mode = 9 });
    }

    private FlagRow F(string flag) => Flags.First(f => f.Flag == flag);

    private void Load(GoodbyeDpiOptions o)
    {
        _loading = true;
        Mode = Modes.First(m => m.Value == o.Mode);
        void B(string f, bool v) => F(f).Enabled = v;
        void V(string f, object? v) { if (v is null) return; F(f).Enabled = true; F(f).Value = Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""; }
        B("-p", o.BlockPassiveDpi); B("-q", o.BlockQuic); B("-r", o.ReplaceHost); B("-s", o.RemoveHostSpace); B("-m", o.MixHostCase);
        B("-n", o.NoWaitFirstAck); B("-a", o.ExtraMethodSpace); B("-w", o.HttpAllPorts);
        V("-f", o.HttpFragment); V("-k", o.HttpKeepAliveFragment); V("-e", o.HttpsFragment);
        B("--frag-by-sni", o.FragBySni); B("--native-frag", o.NativeFrag); B("--reverse-frag", o.ReverseFrag);
        B("--wrong-chksum", o.WrongChecksum); B("--wrong-seq", o.WrongSeq);
        V("--set-ttl", o.SetTtl); V("--min-ttl", o.MinTtl); V("--fake-gen", o.FakeGen); V("--fake-resend", o.FakeResend);
        if (o.AutoTtl) { F("--auto-ttl").Enabled = true; F("--auto-ttl").Value = o.AutoTtlValue ?? ""; }
        if (o.MaxPayload) { F("--max-payload").Enabled = true; F("--max-payload").Value = o.MaxPayloadValue?.ToString(CultureInfo.InvariantCulture) ?? ""; }
        V("--fake-with-sni", o.FakeWithSni.FirstOrDefault());
        V("--dns-addr", o.DnsAddr); V("--dns-port", o.DnsPort); V("--dnsv6-addr", o.DnsV6Addr); V("--dnsv6-port", o.DnsV6Port);
        V("--port", o.Ports.FirstOrDefault() is var p and > 0 ? p : null);
        V("--ip-id", o.IpIds.Count > 0 ? o.IpIds[0] : null);
        _extras.Clear();
        foreach (var p2 in o.Ports.Skip(1)) _extras.AddRange(["--port", p2.ToString(CultureInfo.InvariantCulture)]);
        foreach (var id in o.IpIds.Skip(1)) _extras.AddRange(["--ip-id", id.ToString(CultureInfo.InvariantCulture)]);
        foreach (var sni in o.FakeWithSni.Skip(1)) _extras.AddRange(["--fake-with-sni", sni]);
        foreach (var hex in o.FakeFromHex) _extras.AddRange(["--fake-from-hex", hex]);
        if (o.DnsVerbose) _extras.Add("--dns-verb");
        if (o.AllowNoSni) _extras.Add("--allow-no-sni");
        _loading = false;
        Rebuild();
    }

    partial void OnModeChanged(ModeChoice value) => Rebuild();
    partial void OnErrorsChanged(string value) => OnPropertyChanged(nameof(HasErrors));

    /// <summary>Arayüzdeki seçimleri argümanlara çevirir; ayrıştırıcıdan geçirerek doğrular.</summary>
    private List<string> CurrentArgs()
    {
        var a = new List<string>();
        if (Mode.Value is { } m) a.Add("-" + m);
        foreach (var f in Flags.Where(f => f.Enabled))
        {
            var v = f.Value.Trim();
            if (!f.HasValue) a.Add(f.Flag);
            else if (f.Flag is "--auto-ttl" or "--max-payload") a.Add(v.Length == 0 ? f.Flag : $"{f.Flag}={v}");
            else { a.Add(f.Flag); a.Add(v); }
        }
        a.AddRange(_extras);
        return a;
    }

    private void Rebuild()
    {
        if (_loading) return;
        try
        {
            var opt = ArgumentParser.Parse(CurrentArgs());
            var built = ArgumentBuilder.Build(opt);
            CommandLine = "goodbyedpi.exe " + ArgumentBuilder.ToDisplayString(built);
            Errors = string.Join(Environment.NewLine, OptionsValidator.Validate(opt));
        }
        catch (ArgumentParseException ex)
        {
            Errors = ex.Message;
        }
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand] private void Copy() => Clipboard.SetText(CommandLine);

    private bool CanSave() => !HasErrors && !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task Save()
    {
        await _shell.Guard(() =>
        {
            var built = ArgumentBuilder.Build(ArgumentParser.Parse(CurrentArgs()));
            var p = _original ?? new Profile { Category = ProfileCategory.User };
            p.Name = Name.Trim();
            p.Args = [.. built];
            if (string.IsNullOrWhiteSpace(p.Description)) p.Description = "Gelişmiş düzenleyici ile oluşturuldu.";
            _shell.Services.Catalog.Upsert(p);
            _shell.Profiles.CloseEditor();
            return Task.CompletedTask;
        }, Loc.T("Save"));
    }

    partial void OnNameChanged(string value) => SaveCommand.NotifyCanExecuteChanged();

    [RelayCommand] private void Close() => _shell.Profiles.CloseEditor();
}
