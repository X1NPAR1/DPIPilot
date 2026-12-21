using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DPIPilot.App.Services;
using DPIPilot.App.ViewModels;
using DPIPilot.Core;
using DPIPilot.Engine;
using DPIPilot.Probe;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DPIPilot.App.Infrastructure;

/// <summary>
/// Tasarım doğrulaması için: her ekranı açık/koyu temada, %100/%125/%150 ölçekte PNG'ye çizer.
/// Gerçek ayarlara dokunmaz (geçici veri klasörü). Bulucu sonuç ekranı örnek veriyle doldurulur; dosya adında "ornek" yazar.
/// </summary>
public static class Screenshotter
{
    public static async Task RunAsync(string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        AppInfo.DataDir = Path.Combine(Path.GetTempPath(), "DPIPilot-shots-" + Guid.NewGuid().ToString("N")[..8]);
        Elevation.IsAdministrator = true;   // yönetici uyarısı ekran görüntülerinde gizlensin

        await using var services = new AppServices();
        services.Isp = new IspInfo("Superonline", 34984, "151.250.0.0", "Superonline Iletisim Hizmetleri");
        services.Settings.LastDetection = new Core.Settings.DetectionRecord { Isp = "Superonline", At = DateTime.Now, ProfileId = "tr-mode5", CommandLine = "-5" };
        var shell = new ShellViewModel(services, new Dialogs(() => null));
        var w = new MainWindow(shell) { Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false, WindowBackdropType = WindowBackdropType.None };
        w.Show();

        var demo = DemoResult();
        shell.Finder.Show(demo);
        foreach (var line in DemoLog()) shell.Finder.Log.Add(line);
        shell.Finder.Percent = 100;
        shell.Profiles.Reload();
        shell.Home.State = DpiState.On;
        shell.Home.Uptime = "01:24:37";
        foreach (var r in demo.Best!.Targets) shell.Home.QuickResults.Add(new QuickResultRow(r, false));
        foreach (var r in demo.Best.Controls) shell.Home.QuickResults.Add(new QuickResultRow(r, true));

        var written = new List<string>();
        foreach (var theme in new[] { ApplicationTheme.Light, ApplicationTheme.Dark })
        {
            ApplicationThemeManager.Apply(theme, WindowBackdropType.None, updateAccent: true);
            w.Background = (Brush)Application.Current.Resources["ApplicationBackgroundBrush"];
            var t = theme == ApplicationTheme.Light ? "acik" : "koyu";
            foreach (var page in Enum.GetValues<ViewModels.Page>())
            {
                shell.Page = page;
                await Settle();
                foreach (var scale in new[] { 1.0, 1.25, 1.5 })
                    written.Add(Save(w.Root, Path.Combine(outDir, $"{(int)page + 1}-{Name(page)}-{t}-{scale * 100:0}.png"), scale));
                written.Add(SaveFull(w, Path.Combine(outDir, $"{(int)page + 1}-{Name(page)}-{t}-tam.png")));
            }
            // Düzenleyici açık profil ekranı ve kapalı durumdaki ana ekran
            shell.Page = ViewModels.Page.Profiles;
            shell.Profiles.Editor = new EditorViewModel(shell, services.Catalog.Find("tr-default"), asCopy: true);
            await Settle();
            written.Add(SaveFull(w, Path.Combine(outDir, $"3-profiller-duzenleyici-{t}-tam.png")));
            shell.Profiles.Editor = null;
            shell.Home.State = DpiState.Off;
            shell.Page = ViewModels.Page.Home;
            await Settle();
            written.Add(Save(w.Root, Path.Combine(outDir, $"1-ana-ekran-kapali-{t}-100.png"), 1.0));
            shell.Home.State = DpiState.On;
        }
        // Dar pencere: taşma kontrolü
        w.Width = w.MinWidth; w.Height = w.MinHeight;
        foreach (var page in Enum.GetValues<ViewModels.Page>())
        {
            shell.Page = page;
            await Settle();
            written.Add(Save(w.Root, Path.Combine(outDir, $"{(int)page + 1}-{Name(page)}-dar-koyu-100.png"), 1.0));
        }
        File.WriteAllLines(Path.Combine(outDir, "index.txt"), written.Select(Path.GetFileName)!);
        w.Close();
        try { Directory.Delete(AppInfo.DataDir, true); } catch (IOException) { }
    }

    private static string Name(ViewModels.Page p) => p switch
    {
        ViewModels.Page.Home => "ana-ekran",
        ViewModels.Page.Finder => "otomatik-bul-ornek",
        ViewModels.Page.Profiles => "profiller",
        ViewModels.Page.Settings => "ayarlar",
        _ => "hakkinda",
    };

    private static async Task Settle()
    {
        for (var i = 0; i < 3; i++)
            await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(150);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static string Save(FrameworkElement e, string path, double scale)
    {
        e.UpdateLayout();
        var wpx = (int)Math.Ceiling(e.ActualWidth * scale);
        var hpx = (int)Math.Ceiling(e.ActualHeight * scale);
        var bmp = new RenderTargetBitmap(wpx, hpx, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.Resources["ApplicationBackgroundBrush"], null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
            dc.DrawRectangle(new VisualBrush(e), null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        }
        bmp.Render(dv);
        Write(bmp, path);
        return path;
    }

    /// <summary>Kaydırılan sayfanın tamamını çizer: ScrollViewer içeriği zaten tam yüksekliğinde yerleşir.</summary>
    private static string SaveFull(MainWindow w, string path)
    {
        var sv = (ScrollViewer)w.FindName("Scroller");
        var content = (FrameworkElement)sv.Content;
        content.UpdateLayout();
        const double pad = 24;
        var width = content.ActualWidth + 2 * pad;
        var height = content.ActualHeight + 2 * pad;
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.Resources["ApplicationBackgroundBrush"], null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(pad, pad, content.ActualWidth, content.ActualHeight));
        }
        bmp.Render(dv);
        Write(bmp, path);
        return path;
    }

    private static void Write(BitmapSource bmp, string path)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static TargetResult Ok(string h, int ms) => new(h, true, ProbeStage.Done, ms, null, "162.159.128.233", 1);
    private static TargetResult Fail(string h, ProbeStage s, string e) => new(h, false, s, null, e, "162.159.128.233", 2);

    private static FinderResult DemoResult()
    {
        string[] t = ["discord.com", "gateway.discord.gg", "cdn.discordapp.com", "media.discordapp.net"];
        string[] c = ["www.google.com", "www.microsoft.com"];
        CandidateResult Pass(string id, string name, int[] ms, params string[] args) =>
            new(new Candidate(id, name, args), true, false, t.Select((h, i) => Ok(h, ms[i])).ToList(), c.Select((h, i) => Ok(h, 60 + i * 15)).ToList(), null);
        CandidateResult Blocked(string id, string name, params string[] args) =>
            new(new Candidate(id, name, args), false, false, [Fail(t[0], ProbeStage.Tls, "bağlantı sıfırlandı")], [], "Hedefler açılmadı");
        var results = new List<CandidateResult>
        {
            Pass("tr-mode5", "Türkiye · Mod 5", [138, 151, 122, 127], "-5"),
            Blocked("tr-so-ttl3", "Superonline · TTL 3", "--set-ttl", "3"),
            new(new Candidate("mode-4", "Mod 4 (eski)", ["-4"]), false, false, t.Select(h => Ok(h, 140)).ToList(),
                [Ok(c[0], 70), Fail(c[1], ProbeStage.Http, "zaman aşımı")], "Diğer siteleri bozuyor"),
            Pass("tr-ttl7", "Superonline · TTL 7", [142, 160, 131, 129], "--set-ttl", "7"),
            Pass("mode-9", "Mod 9", [149, 158, 133, 136], "-9"),
        };
        var baseline = t.Select(h => Fail(h, ProbeStage.Tls, "bağlantı sıfırlandı")).Concat(c.Select(h => Ok(h, 64))).ToList();
        return new FinderResult(FinderOutcome.Found, new IspInfo("Superonline", 34984, null, "Superonline Iletisim Hizmetleri"),
            null, baseline, results, results[0], "Önerilen profil: Türkiye · Mod 5");
    }

    private static IEnumerable<LogRow> DemoLog() =>
    [
        new("Superonline tespit edildi.", null),
        new("DPI kapalı · discord.com ✗ Güvenli bağlantı kesildi (DPI/SNI engeli)", false),
        new("DPI kapalı · www.google.com ✓ 64 ms", true),
        new("DNS engeli yok; engel DPI (SNI) katmanında.", null),
        new("Profil 1/17 test ediliyor: -5", null),
        new("1/17 · discord.com ✓ 138 ms", true),
        new("1/17 · gateway.discord.gg ✓ 151 ms", true),
        new("1/17 · cdn.discordapp.com ✓ 122 ms", true),
        new("1/17 · www.google.com ✓ 60 ms", true),
        new("Profil 2/17 test ediliyor: --set-ttl 3", null),
        new("2/17 · discord.com ✗ Güvenli bağlantı kesildi (DPI/SNI engeli)", false),
    ];
}
