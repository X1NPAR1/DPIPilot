# Test Raporu

Tarih: 21.12.2026 · Makine: Windows 10 Pro 22H2 (19045), Superonline (AS34984), Ethernet, Windows DNS 8.8.8.8 · Derleme: `DPIPilot.exe` 1.0.0, SHA256 `e834fd4b4e54e4c930bd18765c42201a98ae484018edc0405438f1346760957b`

> Kural: kanıtı olmayan hiçbir şey "çalışıyor" olarak işaretlenmez. ✅ doğrulandı · ⏳ sizin bilgisayarınızda, yönetici olarak yapılması gerekiyor · ⚠️ bilinen sınır.

## 1. Otomatik testler: 72/72 ✅

`dotnet test tests/DPIPilot.Tests` (`publish.ps1` her yayından önce bunu çalıştırır ve başarısızlıkta durur).

| Alan | Kapsam |
|---|---|
| Parametre kurucu/ayrıştırıcı | Tüm bayraklar için round-trip testi; `-e1`/`-pq` birleşik biçimleri; `--x=v` ve `--x v`; mod her zaman ilk sırada; geçersiz girdiler (15 doğrulama kuralı) |
| Profiller | `profiles.json` geçerli ve benzersiz; `-1…-9` tam; ISS sıralaması (Superonline → `-5`, Türk Telekom → genel profil); aynı argümanlı aday tekrarı yok; kullanıcı profili ve sonuçların kalıcılığı |
| Ayarlar | Atomik yazma (geçici dosya kalmıyor); bozuk JSON yedeklenip varsayılana dönülüyor |
| Gömülü ikililer | Çıkarma + SHA256 doğrulama + bozuk dosya onarımı; gömülü kaynakların resmi sürümle **bayt düzeyinde aynı** olduğu kanıtlanıyor |
| Otomatik bulucu | İnternet yok · engel yok · bozucu profil elenir · Hızlı (2'de durur) / Kapsamlı · gecikme + saldırganlık puanlaması · DNS engelinde yönlendirmeli varyantlar · art arda başlatma hatasında durur · iptalde süreç temizlenir |
| Bekçi | 2 çöküşte yeniden başlatma, 3. çöküşte durup hata bildirme; başlatma hatasında Hata durumu |
| DNS | Sorgu paketi biçimi, sıkıştırılmış yanıt ayrıştırma, NXDOMAIN, özel/ayrılmış IP tespiti |
| Diğer | ASN → ISS adı normalizasyonu; Görev Zamanlayıcı XML'i (geçerli, kaçışlı, `HighestAvailable`) |

Testler çalışırken **gerçek bir hata buldu ve düzeltildi**: "Türk Telekom" adı `turk telekom` anahtarıyla eşleşmiyordu (ü ≠ u). ISS eşleştirmesine Türkçe karakter normalizasyonu eklendi.

## 2. Bu makinede gerçek ortam doğrulamaları

| # | Test | Sonuç |
|---|---|---|
| R1 | Resmi GoodbyeDPI zip'i indirilip hash'lendi; gömülü dosyalar zip içindekilerle aynı | ✅ |
| R2 | ISS tespiti: `Superonline · AS34984` (ip-api.com) | ✅ |
| R3 | Gerçek ağda ölçüm: 6 hedefin tamamında DNS → TCP → TLS(SNI) → HTTPS zinciri; `gateway.discord.gg` için WebSocket `101` el sıkışması (`tools/probe-cli`) | ✅ |
| R4 | DNS teşhisi: ISS DNS'i (bu makinede 8.8.8.8) ile DoH aynı adresleri verdi, "engel yok" doğru tespit edildi | ✅ |
| R5 | Çakışma tespiti: makinede zaten kurulu olan `GoodbyeDPI` Windows hizmeti (`…\Desktop\1\dpi\x86_64\goodbyedpi.exe -5`, Auto, çalışıyor) doğru bulundu | ✅ |
| R6 | Yetkisiz başlatma: `goodbyedpi.exe` yönetici ister (Win32 740). Önceden bu hata işlenmeden fırlıyordu; **düzeltildi**, şimdi anlaşılır Türkçe mesaj veriliyor ve geride süreç kalmıyor (`tools/engine-smoke`) | ✅ |
| R7 | Yayın EXE'si (tek dosya, ReadyToRun, sıkıştırılmış) açılıyor; 5 ekranın tamamı iki temada ve 3 ölçekte hatasız çiziliyor (`RunAsInvoker` ile, UAC'siz) | ✅ |
| R8 | Yayın EXE'sinin manifestinde `requireAdministrator` var, `asInvoker` yok | ✅ |
| R10 | Gerçek GitHub API'sinde güncelleme denetimi (`tools/update-check`): GoodbyeDPI için 0.2.3rc3 seçildi, "latest" etiketinin gösterdiği 0.2.2'ye geri dönülmedi ve güncelleme gerekmedi. DPI Pilot deposunda henüz yayın yok | ✅ |
| R9 | Kullanılan 44 ikon adı WPF-UI enum'unda mevcut (`tools/check-icons`); bulunan 1 hatalı ad düzeltildi | ✅ |

**Neden bazı testler burada yapılamadı:** geliştirme oturumu yönetici yetkisiyle çalışmıyordu. Ayrıca makinede zaten bir GoodbyeDPI hizmeti çalıştığı için, WinDivert'i yükleyen testleri sizin onayınız olmadan yapmadım.

## 3. Ekran görüntüleri ✅

`docs/screenshots/` klasöründe 50 dosya var: 5 ekran × açık/koyu tema × %100/%125/%150 ölçek, tam sayfa görüntüleri, düzenleyici açık hali, DPI kapalı hali ve en küçük pencere boyutu (820×560). Hepsi tek tek incelendi. Bulunan 4 sorun düzeltildi: boş gecikme değerleri, birleşen özet metni, dar pencerede kesilen log satırları ve bozuk "Dışa aktar" ikonu.

> "Otomatik Bul" sonuç ekranındaki veriler **örnektir** (dosya adlarında `ornek` yazar). Ekran görüntüsü modu, gerçek bir tarama yapmadan tasarımı doğrulamak içindir.

## 4. Sizin yapmanız gereken gerçek ortam testleri (⏳)

Hazırlık: mevcut GoodbyeDPI hizmetiniz DPI Pilot ile çakışır. DPI Pilot ilk açılışta bunu tespit edip **Durdur** önerecek; onaylamanız yeterli (Ayarlar → Gelişmiş'ten geri alınabilir). Elle durdurmak isterseniz yönetici komut isteminde `sc stop GoodbyeDPI` komutunu çalıştırın.

| # | Adımlar | Beklenen | Sonuç |
|---|---|---|---|
| T1 | `artifacts\DPIPilot.exe` dosyasını masaüstüne kopyalayın → çift tıklayın → UAC'de **Evet** deyin | Pencere açılır; ISS "Superonline · AS34984" görünür; sarı "Başka bir DPI aracı çalışıyor" şeridi çıkar → **Durdur** | |
| T2 | **Otomatik Bul → Taramayı başlat** | 1–3 dk içinde "Önerilen profil" gelir → **Bu profili kullan** → Discord tarayıcıda ve uygulamada açılır, google.com/youtube.com normal çalışır | |
| T3 | Profiller → Mod 1…9 için sırayla **Kullan**, ardından ana ekrandan aç/kapat | Her birinde durum yeşil/gri arasında değişir, hata yok | |
| T4 | Ayarlar → **Windows açılınca başlat** açık → oturumu kapatıp açın; sonra kapalı → tekrar deneyin | Açıkken UAC sorulmadan tepside başlar ve DPI açılır; kapalıyken başlamaz (`schtasks /Query /TN "DPI Pilot"` → bulunamadı) | |
| T5 | Tepsi simgesine tek tık; `Ctrl+Alt+D` | Her ikisi de aç/kapat yapar, simge rengi ve bildirim değişir | |
| T6 | DPI açıkken Görev Yöneticisi'nden `goodbyedpi.exe` sürecini sonlandırın (3 kez art arda) | 1. ve 2. seferde birkaç saniye içinde yeniden açılır ve "yeniden başlatıldı" bildirimi gelir; 3. seferde kırmızı hata durumu ve uyarı | |
| T7 | Tepsi → Çıkış → **Kapat ve çık**; ardından `sc query WinDivert` | `goodbyedpi.exe` kalmaz; WinDivert `STOPPED` ya da hizmet bulunamadı; internet normal | |
| T8 | EXE'yi başka bir klasöre taşıyın → bir kez açın → `schtasks /Query /TN "DPI Pilot" /XML` | `<Command>` yeni yolu gösterir | |
| T9 | Ethernet kablosunu çıkarıp programı açın; tarama sırasında kabloyu çıkarın | Açılış hatasız olur, ISS "Bilinmiyor"; tarama "İnternet bağlantısı yok" ya da aday başarısızlıklarıyla biter, donma olmaz | |

Sonuçları bu tabloya ya da bana yazın. Sorun çıkarsa `%LocalAppData%\DPIPilot\logs\` klasöründeki o günün log dosyasını gönderin.
