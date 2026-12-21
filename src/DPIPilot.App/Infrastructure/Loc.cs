using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;

namespace DPIPilot.App.Infrastructure;

/// <summary>
/// TR/EN metinler. XAML: {l:T Key}. Dil değişince "Item[]" bildirimi ile tüm bağlamalar canlı güncellenir.
/// Motor/teşhis mesajları (Core/Engine/Probe) Türkçedir; bkz. docs/DECISIONS.md.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Language { get; private set; } = "tr";

    public string this[string key] =>
        Strings.TryGetValue(key, out var v) ? (Language == "en" ? v.En : v.Tr) : key;

    public static string T(string key) => Instance[key];
    public static string F(string key, params object?[] args) => string.Format(System.Globalization.CultureInfo.CurrentCulture, Instance[key], args);

    public void SetLanguage(string lang)
    {
        Language = lang == "en" ? "en" : "tr";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? LanguageChanged;

    private static readonly Dictionary<string, (string Tr, string En)> Strings = new()
    {
        // Gezinme
        ["NavHome"] = ("Ana ekran", "Home"),
        ["NavFinder"] = ("Otomatik Bul", "Auto Find"),
        ["NavProfiles"] = ("Profiller", "Profiles"),
        ["NavSettings"] = ("Ayarlar", "Settings"),
        ["NavAbout"] = ("Hakkında", "About"),

        // Durum
        ["StateOff"] = ("Kapalı", "Off"),
        ["StateStarting"] = ("Başlatılıyor…", "Starting…"),
        ["StateOn"] = ("Açık", "On"),
        ["StateStopping"] = ("Kapatılıyor…", "Stopping…"),
        ["StateError"] = ("Hata", "Error"),
        ["StateOffHint"] = ("Engelli siteler için açmak üzere dokunun", "Tap to turn on bypass"),
        ["StateOnHint"] = ("Engelli siteler açılıyor", "Blocked sites are reachable"),
        ["StateStartingHint"] = ("GoodbyeDPI hazırlanıyor", "Preparing GoodbyeDPI"),
        ["StateErrorHint"] = ("Ayrıntı için aşağıya bakın", "See details below"),

        // Ana ekran
        ["HomeTitle"] = ("Bağlantı koruması", "Connection protection"),
        ["ActiveProfile"] = ("Aktif profil", "Active profile"),
        ["Isp"] = ("İnternet sağlayıcısı", "Internet provider"),
        ["Uptime"] = ("Çalışma süresi", "Uptime"),
        ["LastDetection"] = ("Son tespit", "Last detection"),
        ["NoDetection"] = ("Henüz otomatik tarama yapılmadı", "No automatic scan yet"),
        ["TestConnection"] = ("Bağlantıyı test et", "Test connection"),
        ["Testing"] = ("Test ediliyor…", "Testing…"),
        ["AutoFind"] = ("Otomatik Bul", "Auto Find"),
        ["ChooseProfile"] = ("Profil seç", "Choose profile"),
        ["NotAdminTitle"] = ("Yönetici yetkisi gerekiyor", "Administrator rights required"),
        ["NotAdminMsg"] = ("GoodbyeDPI'nin sürücüsü (WinDivert) yönetici yetkisi ister.", "GoodbyeDPI's driver (WinDivert) needs administrator rights."),
        ["RestartAsAdmin"] = ("Yönetici olarak yeniden başlat", "Restart as administrator"),
        ["ConflictTitle"] = ("Başka bir DPI aracı çalışıyor", "Another DPI tool is running"),
        ["ConflictMsg"] = ("İki WinDivert aracı aynı anda çalışırsa bağlantı bozulur. Devam etmek için durdurun.", "Two WinDivert tools at once break connectivity. Stop it to continue."),
        ["StopConflicts"] = ("Durdur", "Stop"),
        ["RescanSuggest"] = ("Hedef sitelere erişim kesildi. Yeniden tarama yapılsın mı?", "Targets became unreachable. Run a new scan?"),
        ["Rescan"] = ("Yeniden tara", "Rescan"),
        ["Dismiss"] = ("Kapat", "Dismiss"),
        ["QuickResults"] = ("Hızlı test sonuçları", "Quick test results"),

        // Bulucu
        ["FinderTitle"] = ("Çalışan ayarı otomatik bul", "Find a working setup automatically"),
        ["FinderIntro"] = ("DPI Pilot sağlayıcınıza uygun profilleri tek tek dener; DNS ve DPI engelini ayrı ölçer, siteleri bozmayan en hızlı profili seçer.", "DPI Pilot tries candidate profiles one by one, measures DNS and DPI blocking separately and picks the fastest profile that doesn't break other sites."),
        ["ScanFast"] = ("Hızlı", "Fast"),
        ["ScanFastDesc"] = ("2 çalışan profil bulununca durur", "Stops after 2 working profiles"),
        ["ScanThorough"] = ("Kapsamlı", "Thorough"),
        ["ScanThoroughDesc"] = ("Tüm adayları dener, en iyisini seçer", "Tests every candidate, picks the best"),
        ["StartScan"] = ("Taramayı başlat", "Start scan"),
        ["Cancel"] = ("İptal", "Cancel"),
        ["SwitchTitle"] = ("Profil değiştirilsin mi?", "Switch profile?"),
        ["SwitchMsg"] = ("Şu an \"{0}\" profili çalışıyor.\n\n\"{1}\" profiline geçerseniz \"{0}\" kapanacak. GoodbyeDPI aynı anda yalnızca bir profil çalıştırabilir; iki kopya aynı paketleri iki kez işleyip bağlantıyı bozar.", "\"{0}\" is currently running.\n\nSwitching to \"{1}\" will turn \"{0}\" off. GoodbyeDPI can run only one profile at a time; two copies would process the same packets twice and break the connection."),
        ["SwitchConfirm"] = ("Geç", "Switch"),
        ["UpdateGdpiDone"] = ("GoodbyeDPI {0} sürümüne güncellendi (SHA256 doğrulandı).", "GoodbyeDPI updated to {0} (SHA256 verified)."),
        ["UpdateAppTitle"] = ("Güncelleme hazır", "Update available"),
        ["UpdateAppMsg"] = ("DPI Pilot {0} yayımlandı (kullandığınız: {1}). Şimdi indirilip kurulsun mu? Program kendini yeniden başlatır.", "DPI Pilot {0} is available (you have {1}). Download and install now? The app will restart."),
        ["UpdateNow"] = ("Güncelle", "Update"),
        ["Later"] = ("Sonra", "Later"),
        ["UpdateFailed"] = ("Güncelleme başarısız: {0}", "Update failed: {0}"),
        ["AutoUpdate"] = ("Otomatik güncelle", "Automatic updates"),
        ["AutoUpdateDesc"] = ("Her açılışta GitHub'daki en son DPI Pilot ve GoodbyeDPI sürümü kontrol edilir; dosyalar SHA256 ile doğrulanmadan kurulmaz.", "Checks GitHub for the latest DPI Pilot and GoodbyeDPI on every start; nothing is installed without SHA256 verification."),
        ["CheckUpdates"] = ("Şimdi kontrol et", "Check now"),
        ["UpToDate"] = ("Her şey güncel.", "Everything is up to date."),
        ["Rank"] = ("Sıralama", "Ranking"),
        ["NotWorking"] = ("Çalışmayan profiller ({0})", "Profiles that failed ({0})"),
        ["MetricLatency"] = ("Ort. gecikme", "Avg. latency"),
        ["MetricTargets"] = ("Engelli siteler", "Blocked sites"),
        ["MetricControls"] = ("Diğer siteler", "Other sites"),
        ["MetricImpact"] = ("Müdahale", "Intrusiveness"),
        ["ImpactLow"] = ("Hafif", "Light"),
        ["ImpactMid"] = ("Orta", "Medium"),
        ["ImpactHigh"] = ("Yüksek", "High"),
        ["WhyBest"] = ("Çalışan profiller arasında en hızlı ve en az müdahaleci olan bu.", "The fastest and least intrusive of the profiles that worked."),
        ["RoleTarget"] = ("Engelli", "Blocked"),
        ["RoleControl"] = ("Kontrol", "Control"),
        ["StepOk"] = ("Tamam", "OK"),
        ["QuickSummary"] = ("{0}/{1} site açıldı · ortalama {2}", "{0}/{1} sites reachable · average {2}"),
        ["Recommended"] = ("Önerilen profil", "Recommended profile"),
        ["UseThisProfile"] = ("Bu profili kullan", "Use this profile"),
        ["OtherWorking"] = ("Çalışan diğer profiller", "Other working profiles"),
        ["ResultTable"] = ("Tüm sonuçlar", "All results"),
        ["ColProfile"] = ("Profil", "Profile"),
        ["ColTargets"] = ("Hedefler", "Targets"),
        ["ColControls"] = ("Kontrol", "Controls"),
        ["ColLatency"] = ("Ort. gecikme", "Avg. latency"),
        ["ColStatus"] = ("Durum", "Status"),
        ["Passed"] = ("Geçti", "Passed"),
        ["Failed"] = ("Kaldı", "Failed"),
        ["DnsBlocked"] = ("DNS engeli tespit edildi", "DNS blocking detected"),
        ["DnsBlockedMsg"] = ("Sağlayıcınızın DNS'i yanlış adres veriyor. Profiller DNS yönlendirmesiyle denendi. İsterseniz Windows DNS'ini de güvenilir bir sunucuya alabilirsiniz (geri alınabilir).", "Your provider's DNS returns wrong addresses. Profiles were tested with DNS redirection. You can also switch Windows DNS to a trusted resolver (reversible)."),
        ["SetWindowsDns"] = ("Windows DNS'ini 1.1.1.1 yap", "Set Windows DNS to 1.1.1.1"),
        ["ScanDone"] = ("Tarama tamamlandı", "Scan finished"),
        ["ResultSummary"] = ("Ortalama {0}  ·  Hedefler {1}  ·  Kontrol siteleri {2}", "Average {0}  ·  Targets {1}  ·  Control sites {2}"),
        ["ScanLog"] = ("Canlı ilerleme", "Live progress"),

        // Profiller
        ["ProfilesTitle"] = ("Profiller", "Profiles"),
        ["Use"] = ("Kullan", "Use"),
        ["Test"] = ("Test et", "Test"),
        ["Edit"] = ("Düzenle", "Edit"),
        ["Duplicate"] = ("Kopyala", "Duplicate"),
        ["Delete"] = ("Sil", "Delete"),
        ["Active"] = ("Aktif", "Active"),
        ["NeverTested"] = ("Henüz test edilmedi", "Not tested yet"),
        ["CatTurkey"] = ("Türkiye için önerilen", "Recommended for Turkey"),
        ["CatFound"] = ("Otomatik bulunanlar", "Found automatically"),
        ["CatBuiltin"] = ("GoodbyeDPI hazır modları", "GoodbyeDPI presets"),
        ["CatUser"] = ("Kendi profillerim", "My profiles"),
        ["NewProfile"] = ("Yeni profil", "New profile"),
        ["Import"] = ("İçe aktar", "Import"),
        ["Export"] = ("Dışa aktar", "Export"),
        ["BlacklistTitle"] = ("Sadece seçtiğim sitelerde çalış", "Only apply to selected sites"),
        ["BlacklistDesc"] = ("Açıkken GoodbyeDPI yalnızca listedeki alan adlarına (ve alt alan adlarına) dokunur. Diğer siteler hiç etkilenmez.", "When on, GoodbyeDPI only touches the listed domains (and subdomains). Other sites are untouched."),
        ["BlacklistHint"] = ("Her satıra bir alan adı", "One domain per line"),

        // Düzenleyici
        ["EditorTitle"] = ("Gelişmiş düzenleyici", "Advanced editor"),
        ["ProfileName"] = ("Profil adı", "Profile name"),
        ["BaseMode"] = ("Temel mod", "Base mode"),
        ["NoMode"] = ("Yok (yalnızca seçilen bayraklar)", "None (only selected flags)"),
        ["GeneratedCmd"] = ("Oluşan komut satırı", "Generated command line"),
        ["Copy"] = ("Kopyala", "Copy"),
        ["Save"] = ("Kaydet", "Save"),
        ["Close"] = ("Kapat", "Close"),
        ["GroupHttp"] = ("HTTP hileleri", "HTTP tricks"),
        ["GroupHttps"] = ("Parçalama (HTTPS)", "Fragmentation (HTTPS)"),
        ["GroupFake"] = ("Sahte istek modu", "Fake request mode"),
        ["GroupDns"] = ("DNS yönlendirme", "DNS redirection"),
        ["GroupOther"] = ("Diğer", "Other"),

        // Ayarlar
        ["SetGeneral"] = ("Genel", "General"),
        ["SetTheme"] = ("Tema", "Theme"),
        ["SetThemeDesc"] = ("Açık, koyu veya Windows ile aynı", "Light, dark or follow Windows"),
        ["ThemeSystem"] = ("Sistem", "System"),
        ["ThemeLight"] = ("Açık", "Light"),
        ["ThemeDark"] = ("Koyu", "Dark"),
        ["SetLanguage"] = ("Dil", "Language"),
        ["SetStartup"] = ("Windows açılınca başlat", "Start with Windows"),
        ["SetStartupDesc"] = ("Görev Zamanlayıcı ile, UAC istemi olmadan", "Via Task Scheduler, without a UAC prompt"),
        ["SetAutoEnable"] = ("Başlayınca DPI'yi otomatik aç", "Turn on DPI bypass at launch"),
        ["SetStartMin"] = ("Tepside küçültülmüş başla", "Start minimized to tray"),
        ["SetTray"] = ("Tepsi ve kısayol", "Tray & hotkey"),
        ["SetMinToTray"] = ("Kapatınca tepsiye küçült", "Minimize to tray on close"),
        ["SetTrayClick"] = ("Tepsi simgesine tek tık = Aç/Kapat", "Single-click tray icon toggles"),
        ["SetHotkey"] = ("Global kısayol", "Global hotkey"),
        ["SetHotkeyDesc"] = ("Örn. Ctrl+Alt+D", "e.g. Ctrl+Alt+D"),
        ["SetNotifications"] = ("Bildirimler", "Notifications"),
        ["SetNotificationsDesc"] = ("Durum değişince kısa Windows bildirimi", "Short Windows notification on state change"),
        ["SetFinder"] = ("Otomatik bulucu", "Auto finder"),
        ["SetTargets"] = ("Test hedefleri", "Test targets"),
        ["SetTargetsDesc"] = ("Engelli olabilecek siteler (her satıra bir tane)", "Possibly blocked sites (one per line)"),
        ["SetControls"] = ("Kontrol hedefleri", "Control targets"),
        ["SetControlsDesc"] = ("Her zaman açılması gereken siteler", "Sites that must always work"),
        ["SetTimeout"] = ("Zaman aşımı (sn)", "Timeout (s)"),
        ["SetScanMode"] = ("Varsayılan tarama", "Default scan"),
        ["SetMonitor"] = ("Bağlantı izleme", "Connection monitoring"),
        ["SetMonitorDesc"] = ("Belirli aralıklarla hafif test; erişim kesilirse bildirir", "Periodic light test; notifies if access breaks"),
        ["SetInterval"] = ("Aralık (dk)", "Interval (min)"),
        ["SetDns"] = ("DNS", "DNS"),
        ["SetDnsAuto"] = ("DNS engelinde yönlendirmeli profilleri dene", "Try DNS-redirect variants when DNS is blocked"),
        ["SetDnsServer"] = ("Yönlendirme sunucusu", "Redirect server"),
        ["RestoreDns"] = ("Windows DNS'ini geri yükle", "Restore Windows DNS"),
        ["SetAdvanced"] = ("Gelişmiş", "Advanced"),
        ["SetLogLevel"] = ("Log seviyesi", "Log level"),
        ["OpenLogs"] = ("Logları aç", "Open logs"),
        ["ResetSettings"] = ("Ayarları sıfırla", "Reset settings"),
        ["RestoreServices"] = ("Durdurulan hizmetleri geri yükle", "Restore stopped services"),
        ["Saved"] = ("Kaydedildi", "Saved"),

        // Hakkında
        ["AboutTagline"] = ("GoodbyeDPI için modern arayüz ve otomatik mod bulucu", "Modern UI and automatic mode finder for GoodbyeDPI"),
        ["AboutVersions"] = ("Sürümler", "Versions"),
        ["AboutLicenses"] = ("Lisanslar", "Licenses"),
        ["AboutSeparate"] = ("GoodbyeDPI ayrı bir süreç olarak, değiştirilmeden çalıştırılır. Resmi sürüm SHA256 ile doğrulanır.", "GoodbyeDPI runs unmodified as a separate process. The official release is verified with SHA256."),
        ["SourceCode"] = ("Kaynak kod", "Source code"),

        // Tepsi ve diyaloglar
        ["TrayToggleOn"] = ("Aç", "Turn on"),
        ["TrayToggleOff"] = ("Kapat", "Turn off"),
        ["TrayProfiles"] = ("Profil değiştir", "Switch profile"),
        ["TrayShow"] = ("Pencereyi göster", "Show window"),
        ["TrayExit"] = ("Çıkış", "Exit"),
        ["ExitTitle"] = ("DPI Pilot kapatılıyor", "Closing DPI Pilot"),
        ["ExitAsk"] = ("Çıkmadan önce DPI atlatma kapatılsın mı?\n\nKapatılmazsa GoodbyeDPI arka planda çalışmaya devam eder.", "Turn off DPI bypass before exiting?\n\nIf not, GoodbyeDPI keeps running in the background."),
        ["ExitStop"] = ("Kapat ve çık", "Turn off and exit"),
        ["ExitKeep"] = ("Açık bırak", "Keep running"),
        ["NotifyOn"] = ("DPI atlatma açık · {0}", "DPI bypass on · {0}"),
        ["NotifyOff"] = ("DPI atlatma kapalı", "DPI bypass off"),
        ["NotifyRestarted"] = ("GoodbyeDPI beklenmedik şekilde kapandı ve yeniden başlatıldı.", "GoodbyeDPI exited unexpectedly and was restarted."),
        ["Yes"] = ("Evet", "Yes"),
        ["No"] = ("Hayır", "No"),
        ["ConfirmStopService"] = ("'{0}' hizmeti durdurulacak ve Windows açılışında başlaması engellenecek. Bu işlem Ayarlar > Gelişmiş'ten geri alınabilir. Devam edilsin mi?", "Service '{0}' will be stopped and disabled at startup. You can undo this in Settings > Advanced. Continue?"),
        ["ConfirmDns"] = ("Etkin ağ bağdaştırıcılarının DNS'i 1.1.1.1 / 1.0.0.1 yapılacak. Önceki ayar kaydedilir ve Ayarlar > DNS'ten geri yüklenebilir. Devam edilsin mi?", "Active adapters' DNS will be set to 1.1.1.1 / 1.0.0.1. The previous setting is saved and can be restored in Settings > DNS. Continue?"),
    };
}

/// <summary>XAML biçim uzantısı: Text="{l:T NavHome}".</summary>
[MarkupExtensionReturnType(typeof(BindingExpression))]
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
