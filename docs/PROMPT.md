# GoodbyeDPI İçin Modern Arayüz ve Otomatik Mod Bulucu: Geliştirme Prompt'u

> Uygulama adı önerisi: **DPI Pilot** (istersen değiştir; ad tek bir sabitte tutulmalı)

## 0. Rol ve Görev

Sen **senior bir Windows masaüstü geliştiricisi** (C#, .NET 8, WPF, Win32, ağ programlama) ve sade arayüzler tasarlayan bir **UI/UX tasarımcısısın**.

Görevin: GitHub'daki açık kaynak **GoodbyeDPI** projesini (ValdikSS/GoodbyeDPI) temel alan; **tek bir EXE** olarak masaüstüne atılıp çift tıklanarak çalışan; Türk Telekom, **Superonline (Turkcell)**, Vodafone, TurkNet gibi Türkiye'deki internet sağlayıcılarında **deneme yanılma yapmadan çalışan modu otomatik bulan**; tek tıkla açılıp kapanan; ayrıntılı ama kolay ayarlanabilen modern bir arayüz geliştirmek.

---

## 1. Kesin Kurallar

1. **Önce araştır, sonra plan, sonra kod.** İşe GoodbyeDPI'nin GitHub deposunu inceleyerek başla (Bölüm 2). Mimari planı onayıma sun, sonra kodla.
2. **Resmi kaynak:** GoodbyeDPI ikili dosyalarını **yalnızca resmi GitHub Releases** sayfasından al. Hash'lerini (SHA256) kaydet. Üçüncü taraf "hazır paketleri" kullanma.
3. **Lisans:** GoodbyeDPI **GPL-3.0**, WinDivert **LGPL-3.0 / GPL-2.0** lisanslıdır. Programın Hakkında ekranında ve `THIRD_PARTY_NOTICES.md`'de lisanslar ve kaynak kod bağlantıları gösterilir. Kendi kodunu GPL ile uyumlu lisansla yayınla ya da GoodbyeDPI'yi **ayrı bir süreç olarak** çalıştır (ön tanımlı yaklaşım). Seçimini `docs/DECISIONS.md`'ye yaz.
4. **Kanıtsız "çalışıyor" deme.** Her özellik gerçek bir bilgisayarda test edilir, sonuçlar yazılır.
5. Program kullanıcının izni olmadan sistem ayarı değiştirmez. Yaptığı her değişiklik (zamanlanmış görev, DNS) programdan geri alınabilir.

---

## 2. Araştırma Aşaması (Kod Yazmadan Önce)

GoodbyeDPI deposunu ve README'sini detaylıca incele ve `docs/RESEARCH.md` dosyasına yaz:
- Güncel sürüm, x86/x64 ikilileri, WinDivert sürümü ve dosyaları (`WinDivert.dll`, `WinDivert64.sys`).
- **Tüm komut satırı parametreleri** ve ne işe yaradıkları: `-1` … `-9` hazır modları, `-p -q -r -s -m -f -k -n -e -a -w`, `--frag-by-sni`, `--native-frag`, `--reverse-frag`, `--wrong-chksum`, `--wrong-seq`, `--set-ttl`, `--auto-ttl`, `--min-ttl`, `--max-payload`, `--blacklist`, `--allow-no-sni`, `--dns-addr`, `--dns-port`, `--dnsv6-addr`, `--dnsv6-port`, `--dns-verb` vb. (Depodaki güncel listeye göre güncelle, bu liste örnektir.)
- Depoda gelen hazır `.cmd` betikleri (ör. `1_russia_blacklist_dnsredir.cmd`) ve hangi parametreleri kullandıkları.
- Türkiye'deki internet sağlayıcıları için topluluk tarafından bilinen çalışan kombinasyonlar (GitHub Issues/Discussions). Bunları sadece **aday** olarak kullan, doğruluğunu otomatik testle kanıtla.
- **Türkiye'de engellemelerin iki katmanı vardır:** (a) **DNS** (sağlayıcının DNS'i yanlış adres döndürür), (b) **DPI/SNI** (bağlantı sırasında SNI'ya bakılarak kesilir). Otomatik bulucu ikisini de ayrı ayrı test etmeli (Bölüm 4).

---

## 3. Teknoloji ve Paketleme

| Konu | Seçim |
|---|---|
| Dil / UI | C# 12, **.NET 8**, **WPF** + modern tema (WPF-UI / Fluent), koyu ve açık tema |
| Dağıtım | **Tek dosya EXE:** `dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true` (+ trimming/ReadyToRun, ADR ile). Kullanıcı .NET kurmak zorunda kalmaz. |
| Gömülü dosyalar | `goodbyedpi.exe`, `WinDivert.dll`, `WinDivert64.sys` (x64; gerekiyorsa x86) EXE'ye **gömülü kaynak** olarak eklenir. İlk çalıştırmada `%LocalAppData%\DPIPilot\bin\<sürüm>\` altına çıkarılır, **SHA256 doğrulanır**, bozuksa yeniden çıkarılır. (Sürücü dosyası diskte durmak zorundadır.) |
| Yönetici yetkisi | WinDivert yönetici yetkisi ister. Uygulama manifestinde `requireAdministrator` olur, UAC istemi bir kez çıkar. |
| Ayarlar | `%LocalAppData%\DPIPilot\settings.json` (atomik yazma) |
| Log | `%LocalAppData%\DPIPilot\logs\` (son 7 gün, dönen dosyalar) |

**Antivirüs notu:** WinDivert tabanlı araçlar bazı antivirüslerde yanlış pozitif verebilir. README'de bunu ve resmi kaynak/hash bilgisini açıkça yaz. Kendi EXE'n için imzalama yöntemini öner (sertifika yoksa SmartScreen uyarısını belgeleyip nasıl geçileceğini anlat).

---

## 4. Otomatik Mod Bulucu (Ana Özellik)

Amaç: Kullanıcı "**Otomatik Bul**" butonuna basar, program sağlayıcıya uygun en iyi ayarı **kendisi** bulur ve kaydeder.

### 4.1 Ön Kontroller
1. Bağlantı var mı (ör. `1.1.1.1`'e bağlantı ve engelsiz bir siteye HTTPS isteği).
2. **İnternet sağlayıcısı tespiti** (bilgi amaçlı): genel IP → ASN/kurum adı (açık bir IP bilgi servisi, ör. ipinfo/ip-api; zaman aşımı ve çevrimdışı durumu yönetilir). Ekranda "Superonline tespit edildi" gibi gösterilir. Sağlayıcıya göre aday listesinin sırası değişir, yani bilinen çalışan kombinasyonlar önce denenir.
3. Çalışan başka bir GoodbyeDPI veya WinDivert kullanan araç (ör. zapret) varsa uyar ve kapatılmasını iste (çakışma olmaması için).

### 4.2 Test Hedefleri
- **Engelli olabilecek hedefler** (ayarlanabilir liste, varsayılan örnekler: `discord.com`, `gateway.discord.gg`, `cdn.discordapp.com`, `media.discordapp.net` ve kullanıcının ekleyeceği diğer siteler).
- **Kontrol hedefleri** (engelsiz olduğu bilinen siteler, ör. `www.google.com`, `www.microsoft.com`): bunlar mod açıkken de çalışmalı, yoksa mod "bozucu" sayılır.

### 4.3 DNS Testi
- Hedeflerin adresleri **sağlayıcının DNS'i** ve **güvenilir DNS** (Cloudflare 1.1.1.1, Google 8.8.8.8, Quad9 9.9.9.9; DoH ile karşılaştırma) ile çözülür. Sonuçlar farklıysa veya sağlayıcı yanlış adres veriyorsa **"DNS engeli var"** denir.
- Bu durumda aday modlar **DNS yönlendirmeli** varyantlarla denenir (`--dns-addr 77.88.8.8 --dns-port 1253` gibi GoodbyeDPI'nin DNS yönlendirme parametreleri, ya da Windows DNS'inin güvenilir bir sağlayıcıya ayarlanması önerisi; kullanıcı onayıyla ve geri alınabilir).

### 4.4 Aday Profiller
- Hazır modlar: `-1` … `-9` (depodaki güncel açıklamalara göre).
- Türkiye için bilinen kombinasyonlar (araştırmadan), ör. `-5 --set-ttl 5`, `-9 --dns-addr … --dns-port …`, `--frag-by-sni`, `--wrong-seq`, `--auto-ttl`, `-e`/`-f` parça boyutları vb. Bunlar sadece **aday**dır, test sonucu belirler.
- Aday listesi **veri dosyası** (`profiles.json`) olarak tutulur. Kod değiştirmeden güncellenebilir.

### 4.5 Test Döngüsü
Her aday için:
1. GoodbyeDPI'yi o parametrelerle **gizli pencerede** başlat, 1–2 sn hazır olmasını bekle.
2. Her hedef için: DNS çözümü → TCP bağlantısı → **TLS el sıkışması (SNI ile)** → küçük bir HTTPS GET. Süreyi (ms) ve başarıyı kaydet. Gerekirse WebSocket (`gateway.discord.gg`) el sıkışmasını da test et.
3. Kontrol hedeflerinin hâlâ çalıştığını doğrula.
4. Her test için zaman aşımı (ör. 5 sn) uygula, her hedefi 2 kez dene (geçici hatalar için).
5. GoodbyeDPI'yi temiz şekilde kapat, bir sonraki adaya geç.
- **Puanlama:** tüm hedefler başarılı + kontroller başarılı = geçer. Geçenler arasında ortalama gecikmesi en düşük ve en az agresif (en az parametreli) olan seçilir.
- İlk geçen adayda durmak yerine (hızlı mod) **"Hızlı"** ve **"Kapsamlı"** tarama seçenekleri olur. Hızlı modda ilk 2 geçen aday bulununca durulur.
- Tarama sırasında ekranda canlı ilerleme gösterilir: "Profil 4/18 test ediliyor: `-5 --set-ttl 5` · discord.com ✓ 142 ms · cdn ✓ · google ✓". İptal butonu olur.
- Sonuç ekranı: önerilen profil, çalışan diğer profiller, sonuç tablosu. **"Bu profili kullan"** butonu.
- Sonuç, sağlayıcı adı ve tarihle kaydedilir. Ana ekranda "Son tespit: Superonline · 21.12.2026 · `-5 --set-ttl 5`" gibi görünür.
- Bağlantı ileride çalışmaz hale gelirse (bkz. 5.4) kullanıcıya "Yeniden tara" önerilir.

---

## 5. Diğer Özellikler

### 5.1 Ana Ekran (Tek Bakışta)
- Büyük **AÇ / KAPAT** düğmesi (durum rengiyle: yeşil = açık, gri = kapalı, sarı = başlatılıyor, kırmızı = hata).
- Aktif profil adı ve parametreleri, internet sağlayıcısı, çalışma süresi.
- **"Bağlantıyı test et"** butonu (hedefleri hızlıca kontrol eder, ✓/✗ gösterir).
- **Otomatik Bul** ve **Profil seç** butonları.

### 5.2 Profil Seçimi (Elle)
- Listede: hazır modlar (`1`, `2`, `3` … `9`, açıklamalarıyla, ör. "Mod 5: Önerilen genel mod"), Türkiye için önerilen profiller, otomatik bulucunun bulduğu profiller ve kullanıcının kendi profilleri.
- Her profilin yanında: açıklama, son test sonucu ve tarihi, **Kullan** ve **Test et** butonları.
- **Gelişmiş düzenleyici:** GoodbyeDPI'nin tüm parametreleri onay kutusu ve sayı kutularıyla gösterilir, her birine kısa Türkçe açıklama (ipucu) eklenir. Altta oluşan komut satırı canlı gösterilir ve kopyalanabilir. Profil olarak kaydedilebilir.
- **Blacklist modu:** "Sadece seçtiğim sitelerde çalış" seçeneği (`--blacklist`). Site listesi arayüzden düzenlenir (Discord alan adları hazır gelir).

### 5.3 Açılışta Başlatma
- Ayar: **"Windows açılınca başlat"** (Açık/Kapalı) ve **"Başlayınca DPI'yi otomatik aç"** (Açık/Kapalı) ve **"Tepside küçültülmüş başla"**.
- Yönetici yetkisi gerektiği için başlangıç **Görev Zamanlayıcı** ile yapılır (kullanıcı oturum açınca, en yüksek yetkiyle, UAC istemi çıkmadan). Registry `Run` anahtarı kullanılmaz. Görev, ayar kapatılınca silinir.
- EXE taşınırsa (farklı klasöre) görev yolu otomatik güncellenir ya da kullanıcı uyarılır.
- Opsiyonel: "Windows hizmeti olarak çalıştır" (gelişmiş seçenek, ADR ile; varsayılan Görev Zamanlayıcı).

### 5.4 Hızlı Açma/Kapama ve Tepsi
- Program tepsiye küçülür. **Tepsi simgesi durumu gösterir** (açık/kapalı/hata).
- Tepsi menüsü: **Aç / Kapat**, Profil değiştir (alt menü), Bağlantıyı test et, Pencereyi göster, Çıkış (çıkarken DPI'yi kapatıp kapatmayacağını sorar, varsayılan kapatır).
- **Tepsi simgesine tek tık = Aç/Kapat** (ayarlanabilir), çift tık = pencere.
- **Global kısayol tuşu** (ayarlanabilir, ör. `Ctrl+Alt+D`) ile aç/kapat.
- Durum değişince kısa Windows bildirimi gösterilir (kapatılabilir).
- **Bekçi (watchdog):** GoodbyeDPI süreci beklenmedik şekilde kapanırsa otomatik yeniden başlatılır (art arda hatalarda durur ve kullanıcıyı uyarır).
- Opsiyonel **bağlantı izleme:** belirli aralıklarla hafif test. Hedefler çalışmamaya başlarsa bildirim: "Discord'a erişim kesildi. Yeniden tarama yapılsın mı?"

### 5.5 Güvenli Kapatma
- GoodbyeDPI kapatılırken önce nazik kapatma (Ctrl+C sinyali / console ctrl event), olmazsa süreç sonlandırma uygulanır. WinDivert sürücüsünün temizlendiği doğrulanır.
- Program çökerse ya da zorla kapatılırsa, bir sonraki açılışta artakalan GoodbyeDPI süreci tespit edilip yönetilir.
- Uygulama tek örnek (single instance) çalışır. İkinci kez açılırsa mevcut pencere öne gelir.

### 5.6 Ayarlar
Genel (tema, dil TR/EN, açılış seçenekleri, tepsi davranışı, kısayol tuşu, bildirimler) · Otomatik bulucu (test hedefleri, kontrol hedefleri, zaman aşımı, hızlı/kapsamlı) · DNS (yönlendirme açık/kapalı, DNS sunucusu seçimi) · Gelişmiş (log seviyesi, logları aç, ayarları sıfırla, profilleri içe/dışa aktar) · Hakkında (sürümler, lisanslar, GoodbyeDPI kaynak bağlantısı).

### 5.7 Güncellemeler (Opsiyonel)
GoodbyeDPI'nin GitHub Releases sayfasından yeni sürüm kontrolü. Kullanıcı onaylarsa indirilir, hash/imza doğrulanır ve eski sürüm yedeklenir. Kendi uygulaman için de güncelleme kontrolü olabilir.

---

## 6. Arayüz Tasarımı
- Sade, modern, Windows 11 görünümü (Mica, yuvarlak köşeler), koyu/açık tema.
- Ekranlar: **Ana ekran**, **Otomatik Bul** (ilerleme + sonuç), **Profiller** (liste + gelişmiş düzenleyici), **Ayarlar**, **Hakkında**. Gereksiz ekran ekleme.
- Teknik terimler sade Türkçe açıklamalarla verilir. Kullanıcı hiçbir parametre bilmeden programı kullanabilmeli.
- Her ekranın **ekran görüntüsünü** al ve kontrol et (100/125/150 % DPI, koyu ve açık tema). Taşma ve hizasızlık kalmasın.
- Özgün bir uygulama ikonu tasarla (EXE ikonu ve tepsi ikonları, durum renkleriyle).

---

## 7. Mimari
```
DPIPilot/
├─ src/DPIPilot.App          WPF arayüz, tepsi, kısayol, bildirimler
├─ src/DPIPilot.Core         Profil modeli, parametre kurucu, ayarlar, kaynak çıkarma ve doğrulama
├─ src/DPIPilot.Engine       GoodbyeDPI süreç yöneticisi (başlat/durdur/izle/watchdog)
├─ src/DPIPilot.Probe        Bağlantı testleri (DNS, TCP, TLS-SNI, HTTPS, WebSocket), otomatik bulucu, puanlama
├─ src/DPIPilot.Startup      Görev Zamanlayıcı entegrasyonu
├─ resources/                goodbyedpi ikilileri (resmi sürüm + hash), profiles.json, ikonlar
└─ tests/                    xUnit testleri
```
- Süreç başlatma argüman dizisiyle yapılır (komut dizesi birleştirme yok), kullanıcı girdisi doğrulanır.
- Tüm ağ testleri async ve iptal edilebilir, UI hiç donmaz.

---

## 8. Test Planı
- **Birim:** parametre kurucu (her bayrak, geçersiz değerler), profil kaydet/yükle, puanlama, kaynak çıkarma ve hash doğrulama.
- **Gerçek ortam testleri** (kendi bağlantımda, sağlayıcı: Superonline):
  1. Temiz bir bilgisayarda EXE'yi masaüstüne at, çift tıkla, UAC → açılıyor mu
  2. Otomatik Bul → çalışan profil buluyor mu, Discord açılıyor mu, diğer siteler bozulmuyor mu
  3. Elle Mod 1…9 seçip açma/kapama
  4. Windows açılınca başlatma (açık ve kapalı)
  5. Tepsiden tek tıkla ve kısayol tuşuyla aç/kapat
  6. GoodbyeDPI sürecini Görev Yöneticisi'nden öldür → watchdog
  7. Programı kapat → WinDivert temizleniyor mu, internet normal mi
  8. Programı farklı klasöre taşı → başlangıç görevi
  9. İnternet yokken açılış, tarama sırasında bağlantı kopması
- Sonuçlar `docs/TEST_REPORT.md`'ye yazılır. Gerçek bilgisayarda yapılması gereken testler için bana adım adım ne yapacağımı yaz, sonuçları benden iste.

---

## 9. Teslim
1. **Tek dosya `DPIPilot.exe`** (masaüstüne atılıp doğrudan çalışır)
2. Kaynak kod (GitHub'a yüklenecekse **private** repo, önce bana sor)
3. `README.md` (Türkçe): ne işe yarar, ilk kullanım, Otomatik Bul, profiller, açılışta başlatma, sorun giderme (antivirüs, SmartScreen, VPN/zapret çakışması), kaldırma (görevi silme, klasörü temizleme)
4. `THIRD_PARTY_NOTICES.md` (GoodbyeDPI GPL-3.0, WinDivert lisansı, kaynak bağlantıları)
5. Test raporu ve ekran görüntüleri

**Başla:** GoodbyeDPI deposunu incele ve araştırma raporunu (parametreler, hazır modlar, Türkiye için aday profiller, DNS ve DPI engelinin nasıl test edileceği) hazırla. Ardından mimari planı onayıma sun. Onaydan önce kod yazma.