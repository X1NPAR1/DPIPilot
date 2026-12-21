# Mimari Kararlar (ADR)

Her karar için bağlam, verilen karar ve sonucu kısaca yazılmıştır. Tarih: 21.12.2026.

## ADR-001 · Hedef çatı .NET 10, .NET 8 değil
**Bağlam.** Prompt .NET 8 istiyordu. Ancak .NET 8'in desteği Kasım 2026'da bitti ve geliştirme makinesinde yalnızca .NET 10 SDK var.
**Karar.** `net10.0-windows` (LTS, Kasım 2028'e kadar destekli). C# dil sürümü `latest`.
**Sonuç.** Güvenlik güncellemesi alan bir runtime kullanılıyor. Self-contained yayın olduğu için kullanıcının bir şey kurması gerekmiyor.

## ADR-002 · GoodbyeDPI ayrı süreç olarak çalıştırılır; DPI Pilot MIT lisanslıdır
**Bağlam.** GoodbyeDPI GPL-3.0, WinDivert LGPL-3.0/GPL-2.0 lisanslı.
**Karar.** Resmi ikililer değiştirilmeden gömülür ve ayrı bir süreç olarak başlatılır (`Process` + `ArgumentList`). Kod düzeyinde bağlama yoktur. Lisans metinleri EXE'ye gömülür ve Hakkında ekranında gösterilir. Kaynak bağlantıları `THIRD_PARTY_NOTICES.md` dosyasındadır.
**Sonuç.** GPL "aggregate" (bir arada dağıtım) kapsamında, DPI Pilot'un kendi kodu MIT olarak kalabiliyor.

## ADR-003 · Yalnızca x64
**Karar.** EXE `win-x64` olarak yayınlanır, yalnızca `x86_64` ikilileri gömülür. Windows 11'in 32-bit sürümü yoktur, 32-bit Windows 10 kullanımı ise ihmal edilebilir düzeydedir.
**Sonuç.** Daha küçük EXE ve tek bir hash kümesi. İleride x86 desteği eklemek için `BinaryInstaller.ExpectedHashes` ve `resources/bin` dosyalarını mimariye göre ayırmak yeterli.

## ADR-004 · Paketleme: self-contained single-file, ReadyToRun açık, trimming kapalı
**Karar.** `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, `EnableCompressionInSingleFile`, `PublishReadyToRun`. Trimming **kapalı**, çünkü WPF trimming'i resmi olarak desteklemiyor ve XAML/reflection kırılır.
**Sonuç.** EXE yaklaşık 75 MB. Açılış süresini ReadyToRun kısaltıyor. Release manifesti `requireAdministrator`, Debug manifesti ise `asInvoker` (geliştirme ve ekran görüntüsü için; uygulama yetkiyi çalışma anında kendisi denetler).

## ADR-005 · Açılışta başlatma için Görev Zamanlayıcı, Windows hizmeti değil
**Bağlam.** Uygulama yönetici yetkisi istiyor. Registry `Run` anahtarı her açılışta UAC sorar.
**Karar.** `schtasks /Create /XML` ile oturum açılışında tetiklenen bir görev oluşturulur: `RunLevel=HighestAvailable`, `InteractiveToken`, 5 sn gecikme, `--startup` argümanı. EXE taşınırsa açılışta yol karşılaştırılır ve görev yeniden kaydedilir. Harici bir NuGet bağımlılığı kullanılmaz.
**Neden hizmet değil.** Bir hizmet Session 0'da çalışır, tepsi simgesi ve kısayol tuşu için ayrıca bir IPC katmanı gerekir. v1 için bu karmaşıklığa değmez.

## ADR-006 · Arayüz: WPF-UI 4.3 (Fluent), özel kenar çubuğu, MVVM Toolkit
**Karar.** Tema, kontroller ve Mica için WPF-UI kullanılır. Gezinme, WPF-UI'nin `NavigationView` bileşeni yerine `RadioButton` tabanlı özel bir kenar çubuğuyla yapılır, çünkü sayfa yaşam döngüsü ve DI gereksinimi olmadan tam tasarım kontrolü sağlıyor. Tepsi simgesi için WinForms `NotifyIcon` kullanılır: kararlı, ek bağımlılık getirmiyor ve durum rengini çalışma anında çizebiliyor.
**Ek önlem.** XAML ikon adları çalışma anında çözümlenir. `tools/check-icons` aracı kullanılan tüm adları `SymbolRegular` enum'una karşı doğrular.

## ADR-007 · Kod imzalama
**Karar.** Depoda sertifika yok, bu yüzden EXE imzasız. SmartScreen uyarısı README'de belgelendi (*Ek bilgi → Yine de çalıştır*).
**Öneri.** En ucuz kalıcı çözüm Azure Trusted Signing (aylık ücretli, bireylere de açık). Alternatif olarak bir OV/EV kod imzalama sertifikası alınıp `signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 artifacts\DPIPilot.exe` çalıştırılabilir. EV sertifika SmartScreen itibarını hemen kazanır; OV sertifika zamanla kazanır.

## ADR-008 · Ağ testleri ham UDP DNS ile, OS çözücüsüyle değil
**Bağlam.** GoodbyeDPI'nin `--dns-addr` seçeneği giden UDP/53 paketlerini yönlendirir. Windows DNS önbelleğinde ise eski (zehirli) yanıtlar kalır.
**Karar.** Testlerde alan adları, sistemin DNS sunucusuna DPI Pilot'un kendi UDP istemcisiyle çözülür. Böylece önbellek atlanır ve yönlendirme gerçekten devreye girer. DNS teşhisi DoH (1.1.1.1) ile karşılaştırma yapar. IP'ler farklıysa, sağlayıcının verdiği IP'de **sertifika doğrulaması** yapılır. CDN farkı ile sahte yanıt ancak böyle ayırt edilebilir.

## ADR-009 · Puanlama
**Karar.** Bir profilin geçmesi için tüm hedeflerin **ve** tüm kontrol sitelerinin başarılı olması gerekir. Geçenler `ortalama gecikme + 15 ms × saldırganlık` değerine göre sıralanır. Saldırganlık puanı moda, bayrak sayısına ve riskli bayraklara (`--set-ttl` +3, `--auto-ttl` +2, `-a` +2) göre hesaplanır. Böylece README'nin "DANGEROUS" dediği seçenekler yalnızca belirgin bir hız avantajı varsa seçilir.

## ADR-010 · Güvenli kapatma ve artakalan süreçler
**Karar.** Kapatma için önce `AttachConsole` + `GenerateConsoleCtrlEvent(CTRL_C)` denenir. GoodbyeDPI kendi işleyicisinde WinDivert tutamacını kapatıp çıkar. 3 sn içinde kapanmazsa süreç sonlandırılır. PID bir dosyaya yazılır. Açılışta, DPI Pilot'un veri klasöründen çalışan artakalan `goodbyedpi.exe` süreçleri kapatılır. Job Object (KILL_ON_JOB_CLOSE) kullanılmadı, çünkü kullanıcı çıkışta "açık bırak" seçeneğini seçebilmeli.

## ADR-011 · Sistem değişiklikleri geri alınabilir
**Karar.** DPI Pilot yalnızca kullanıcı onayıyla şu değişiklikleri yapar: (a) çakışan bir GoodbyeDPI/zapret hizmetini durdurup devre dışı bırakma, (b) Windows DNS'ini 1.1.1.1/1.0.0.1 yapma. Önceki durum `settings.json` dosyasına kaydedilir (hizmetin önceki başlangıç türü ve çalışma durumu; DNS için statik sunucular ya da DHCP). Ayarlar ekranından tek tıkla geri alınır. Program hizmetleri hiçbir zaman silmez.

## ADR-012 · Dil desteği
**Karar.** Arayüz metinleri TR/EN olarak `Loc` sınıfında tutulur ve canlı değişir. Motor/teşhis mesajları (Core/Engine/Probe) yalnızca Türkçedir. Bu bilinen bir sınırlamadır; hedef kitle Türkiye. İleride çözmek için bu katmanlar ileti anahtarı döndürecek şekilde değiştirilebilir.

## ADR-013 · Otomatik güncelleme
**Karar.** Her açılışta (Ayarlar → Otomatik güncelle, varsayılan açık) GitHub API'si sorgulanır.
- **GoodbyeDPI:** `ValdikSS/GoodbyeDPI` yayınları arasından **ön sürümler dahil** en yüksek sürüm seçilir, çünkü "latest" etiketi 0.2.2'yi gösterirken en yeni sürüm 0.2.3rc3 bir ön sürümdür. Daha yeni bir sürüm varsa zip indirilir. Zip, GitHub'ın yayımladığı SHA256 özetiyle doğrulanır ve yalnızca `x86_64` dosyaları `bin\<sürüm>` klasörüne çıkarılır. Hash'ler `bin\installed.json` dosyasına yazılır ve her kullanımda yeniden doğrulanır. Doğrulama tutmazsa EXE'ye gömülü resmi sürüm kullanılır. Güncelleme sırasında DPI açıksa yeni sürümle yeniden başlatılır.
- **DPI Pilot:** `X1NPAR1/DPIPilot` deposundaki en son kararlı sürümde `DPIPilot.exe` varsa kullanıcıya sorulur. Onay verilirse dosya indirilir ve SHA256 ile doğrulanır, çalışan EXE `.old` olarak yeniden adlandırılır, yeni EXE yerine konur ve program yeniden başlar.
**Güvenlik.** GitHub'ın SHA256 özeti olmayan bir dosya **hiçbir koşulda kurulmaz**. Eski yayınlarda bu özet bulunmuyor; 2025'ten sonra yüklenen dosyalarda var.

## ADR-014 · Aynı anda tek profil
**Karar.** İki goodbyedpi kopyası aynı paketleri iki kez işler ve bağlantıyı bozar. Bu yüzden DPI açıkken başka bir profil seçilirse kullanıcı "X kapanacak, Y açılacak" diye uyarılır ve onay istenir.
**GoodbyeDPI'nin kendi kurulumu.** Resmi paketteki `service_install_*.cmd` betikleri `sc create GoodbyeDPI … start= auto` komutuyla bir Windows hizmeti oluşturur. DPI Pilot'ta bunun karşılığı, onayla açılan "Windows açılınca başlat" görevidir (ADR-005). Önceden kurulmuş hizmet tespit edilir ve onayla durdurulur (ADR-011). İki yöntem aynı anda kullanılırsa çakışacağı için hizmet kurulumu ayrıca eklenmedi.

## Bilinen sınırlar
- Discord sesli sohbet (UDP/RTC) GoodbyeDPI'nin kapsamı dışındadır.
- Gelişmiş düzenleyici, arayüzde satırı olmayan parametreleri (birden fazla `--port`, `--fake-from-hex` vb.) korur ama düzenlenebilir göstermez.
