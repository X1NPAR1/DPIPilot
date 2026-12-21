# DPI Pilot

GoodbyeDPI için modern Windows arayüzü ve **otomatik mod bulucu**. Tek bir EXE'dir: masaüstüne atın, çift tıklayın. Program sağlayıcınızda çalışan ayarı deneme yanılmayı sizin yerinize yaparak bulur, siz yalnızca tek tuşla açıp kapatırsınız.

**[⬇ En son sürümü indir (DPIPilot.exe)](https://github.com/X1NPAR1/DPIPilot/releases/latest)** · Kurulum gerekmez, .NET gerekmez, Windows 10/11 x64.

![Ana ekran](docs/screenshots/1-ana-ekran-koyu-tam.png)

## Ekran görüntüleri

| Ana ekran | Otomatik Bul |
|---|---|
| ![Ana ekran, açık tema](docs/screenshots/1-ana-ekran-acik-tam.png) | ![Otomatik Bul sonuçları](docs/screenshots/2-otomatik-bul-ornek-koyu-tam.png) |
| Büyük düğme ile aç/kapat. Hızlı testte her site için DNS → TCP → TLS → HTTPS adımları ayrı ayrı gösterilir. | Önerilen profil; gecikme, açılan siteler ve müdahale seviyesiyle sıralı liste. |

| Profiller | Gelişmiş düzenleyici |
|---|---|
| ![Profiller](docs/screenshots/3-profiller-koyu-tam.png) | ![Düzenleyici](docs/screenshots/3-profiller-duzenleyici-koyu-tam.png) |

| Ayarlar | Hakkında |
|---|---|
| ![Ayarlar](docs/screenshots/4-ayarlar-koyu-tam.png) | ![Hakkında](docs/screenshots/5-hakkinda-koyu-tam.png) |

> Otomatik Bul ekran görüntüsündeki tarama sonuçları örnek veridir.

## Nasıl çalışır?

```
 DPIPilot.exe (arayüz, tepsi, kısayol)
   │
   ├─ İlk açılış: gömülü resmi GoodbyeDPI + WinDivert → %LocalAppData%\DPIPilot\bin\ (SHA256 doğrulanır)
   ├─ Her açılış: GitHub'da yeni DPI Pilot / GoodbyeDPI sürümü var mı? (doğrulanmadan kurulmaz)
   │
   ├─ "Aç" → goodbyedpi.exe <profil parametreleri>   (ayrı, gizli süreç; bekçi çökerse yeniden başlatır)
   │            └─ WinDivert sürücüsü giden paketleri yakalar, SNI'yi bölerek DPI'nin görmesini engeller
   │
   └─ "Otomatik Bul" → her aday profil için:
                goodbyedpi başlat → discord.com, gateway.discord.gg, … dene → google/microsoft bozuldu mu?
                → geçenleri hız + müdahale seviyesine göre sırala → en iyisini öner
```

1. **Engeli ölçer.** DPI kapalıyken hedef siteler denenir. Her site için sırayla DNS çözümü, TCP bağlantısı, TLS el sıkışması (SNI) ve HTTPS isteği yapılır; hangi adımda kesildiği engelin türünü gösterir (DNS engeli mi, SNI/DPI engeli mi, IP engeli mi).
2. **Profilleri dener.** Sağlayıcınıza (ASN'den tespit edilir) uygun profiller öne alınır. Her profil GoodbyeDPI ile gerçekten açılır ve aynı testler tekrarlanır. Bir profilin geçmesi için **tüm engelli sitelerin açılması ve normal sitelerin bozulmaması** gerekir.
3. **Sıralar ve önerir.** Geçen profiller `ortalama gecikme + müdahale cezası` ile puanlanır. En hızlı ve en az müdahaleci olan #1 olarak önerilir; tek tuşla etkinleşir.
4. **Arka planda korur.** GoodbyeDPI beklenmedik şekilde kapanırsa yeniden başlatılır. İsterseniz belirli aralıklarla bağlantı kontrol edilir ve bozulursa yeniden tarama önerilir.
5. **Kendini günceller.** Her açılışta GitHub'daki en son DPI Pilot ve GoodbyeDPI sürümleri kontrol edilir. Dosyalar GitHub'ın yayımladığı SHA256 ile doğrulanmadan kurulmaz.

Aynı anda yalnızca **bir profil** çalışabilir (iki GoodbyeDPI kopyası aynı paketleri iki kez işler). DPI açıkken başka profile geçerseniz program önce uyarır.

## Ne işe yarar?

Türkiye'de bazı siteler iki yolla engellenir:

1. **DNS engeli:** sağlayıcının DNS sunucusu siteye yanlış adres verir.
2. **DPI/SNI engeli:** bağlantı kurulurken sağlayıcının cihazı hangi siteye gittiğinizi (SNI) görür ve bağlantıyı keser.

[GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) bu engelleri paketleri bölerek ve sahte paketler göndererek aşar. Doğru parametreleri bulmak ise genelde deneme yanılma ister. DPI Pilot bu işi otomatikleştirir. İki engeli ayrı ayrı ölçer, aday profilleri tek tek dener ve diğer siteleri bozmayan en hızlı profili seçer.

## İlk kullanım

1. `DPIPilot.exe` dosyasını istediğiniz yere (ör. masaüstü) koyun ve çift tıklayın.
2. Windows **yönetici izni** ister (UAC). Bu izin gereklidir, çünkü GoodbyeDPI'nin sürücüsü (WinDivert) yönetici yetkisiyle çalışır.
3. **Otomatik Bul**'a basın ve **Taramayı başlat**'ı seçin. 1–3 dakika içinde önerilen profil gelir.
4. **Bu profili kullan** dediğinizde koruma açılır. Bundan sonra ana ekrandaki büyük düğmeyle ya da tepsi simgesine tek tıklayarak açıp kapatabilirsiniz.

İlk çalıştırmada resmi GoodbyeDPI dosyaları `%LocalAppData%\DPIPilot\bin\0.2.3rc3\` klasörüne çıkarılır ve **SHA256 ile doğrulanır**. Dosya bozuksa otomatik olarak yeniden çıkarılır.

## Otomatik Bul nasıl çalışır?

| Adım | Ne yapılır |
|---|---|
| Ön kontrol | İnternet var mı (1.1.1.1 / 8.8.8.8), çakışan bir DPI aracı (başka bir GoodbyeDPI, zapret/winws) çalışıyor mu |
| Sağlayıcı | Genel IP'den ASN tespit edilir (ör. "Superonline · AS34984"). Sağlayıcınız için bilinen profiller öne alınır |
| Taban ölçüm | DPI kapalıyken hedefler ölçülür. Engel yoksa tarama yapılmaz |
| DNS testi | Sağlayıcı DNS'i, güvenilir DNS (DoH 1.1.1.1 + 1.1.1.1/8.8.8.8/9.9.9.9) ile karşılaştırılır. Adresler farklıysa sağlayıcının verdiği adreste sertifika kontrol edilir |
| Aday döngüsü | Her profil için GoodbyeDPI gizli olarak başlatılır, sonra her hedefte DNS → TCP → TLS (SNI) → HTTPS GET adımları ölçülür (`gateway.discord.gg` için WebSocket el sıkışması). Her deneme için 5 sn zaman aşımı ve 2 tekrar uygulanır |
| Kontrol | Engelsiz siteler (Google, Microsoft) de açılmalıdır. Açılmıyorsa profil "bozucu" sayılır |
| Puanlama | Geçen profiller arasından *ortalama gecikme + saldırganlık cezası* en düşük olan seçilir |

**Hızlı** tarama, çalışan 2 profil bulununca durur. **Kapsamlı** tarama tüm adayları dener. Aday listesi [resources/profiles.json](resources/profiles.json) dosyasındadır ve kod değiştirmeden güncellenebilir.

## Profiller

- **Türkiye için önerilen:** topluluk profilleri ([cagritaskn/GoodbyeDPI-Turkey](https://github.com/cagritaskn/GoodbyeDPI-Turkey), GoodbyeDPI #521/#779). Kaynaklar [docs/RESEARCH.md](docs/RESEARCH.md) dosyasında.
- **Otomatik bulunanlar:** taramanın kaydettiği profiller.
- **GoodbyeDPI hazır modları:** `-1` … `-9`.
- **Kendi profilleriniz:** **Gelişmiş düzenleyici**'de tüm parametreler Türkçe açıklamalı onay kutuları olarak gelir. Oluşan komut satırı canlı gösterilir ve kopyalanabilir.
- **Sadece seçtiğim sitelerde çalış:** açıldığında GoodbyeDPI yalnızca listedeki alan adlarına dokunur (`--blacklist`). Discord alan adları hazır gelir.

## Açılışta başlatma

**Ayarlar → Windows açılınca başlat** seçeneği, Görev Zamanlayıcı'da `DPI Pilot` adlı bir görev oluşturur. Görev oturum açılışında en yüksek yetkiyle çalışır, böylece **her açılışta UAC sorulmaz**. Registry `Run` anahtarı kullanılmaz. Seçeneği kapatınca görev silinir. EXE'yi başka bir klasöre taşırsanız, programı bir kez açtığınızda görev yeni yola güncellenir.

## Tepsi ve kısayollar

- Tepsi simgesinin rengi durumu gösterir: yeşil açık, gri kapalı, sarı başlatılıyor, kırmızı hata.
- **Tek tık:** aç/kapat (ayarlardan değiştirilebilir). **Çift tık:** pencereyi gösterir. **Sağ tık:** menü (profil değiştir, test, çıkış).
- **Global kısayol:** varsayılan `Ctrl+Alt+D`.
- **Bekçi:** GoodbyeDPI beklenmedik şekilde kapanırsa 1 sn, 2 sn ve 4 sn arayla yeniden başlatılır. 2 dakika içinde 3 kez kapanırsa bekçi durur ve sizi uyarır.
- **Bağlantı izleme** (isteğe bağlı): belirli aralıklarla hafif bir test yapılır. Hedefler art arda açılmazsa "Yeniden tarama yapılsın mı?" bildirimi gelir.

## Sorun giderme

**Antivirüs uyarısı.** WinDivert, paketleri yakalayan bir sürücüdür ve bazı antivirüsler bu tür araçları yanlış pozitif olarak işaretleyebilir. DPI Pilot yalnızca resmi GoodbyeDPI 0.2.3rc3 sürümünü içerir. Dosya hash'leri **Hakkında** ekranında ve aşağıda yer alır.

| Dosya | SHA256 |
|---|---|
| goodbyedpi.exe | `8d412b094bb9c137ff25ba9a794d1122ecc84bb776debff6c249723a13cc31cd` |
| WinDivert.dll | `6110bfa44667405179c3e15e12af1b62037e447ed59b054b19042032995e6c7e` |
| WinDivert64.sys | `e69b5ba3f0cd6cfb2983e442636e7f0b342b61b15264b0328317d4559c82cf50` |

**SmartScreen "Windows bilgisayarınızı korudu" uyarısı.** EXE kod imzalı değilse bu uyarı çıkar. **Ek bilgi → Yine de çalıştır** ile devam edebilirsiniz. Uyarının kalıcı çözümü EXE'yi imzalamaktır (bkz. [docs/DECISIONS.md](docs/DECISIONS.md), ADR-007).

**"Başka bir DPI aracı çalışıyor".** İki WinDivert aracı aynı anda çalışırsa bağlantı bozulur. DPI Pilot, önceden kurulmuş bir GoodbyeDPI hizmetini veya zapret'i tespit eder ve onayınızla durdurur. Durdurulan hizmetler **Ayarlar → Gelişmiş → Durdurulan hizmetleri geri yükle** ile eski haline döner.

**VPN.** VPN açıkken trafik tünelden geçtiği için GoodbyeDPI'ye gerek kalmaz. Ölçümler de VPN'in davranışını yansıtır. Tarama yaparken VPN'i kapatın.

**Discord tarayıcıda açılıyor ama uygulamada açılmıyor.** Discord'un güncelleyicisi farklı bir TLS yığını kullanır. Önce "Discord uygulaması · Mod 5 + wrong-seq" profilini deneyin. Discord **sesli sohbet** (UDP) trafiğini GoodbyeDPI kapsamaz.

**Hiçbir profil çalışmadı.** Engel IP düzeyinde olabilir (TCP bağlantısı hiç kurulamıyorsa). GoodbyeDPI bu tür engeli aşamaz. Önce **Kapsamlı** taramayı deneyin.

**Loglar.** Loglar `%LocalAppData%\DPIPilot\logs\` klasöründe tutulur (son 7 gün). Ayarlar → Gelişmiş → **Logları aç** ile ulaşabilirsiniz.

## Kaldırma

1. Ayarlar → **Windows açılınca başlat** seçeneğini kapatın (görev silinir).
2. DNS'i değiştirdiyseniz Ayarlar → DNS → **Windows DNS'ini geri yükle**'yi seçin. Durdurulan hizmetler varsa onları da geri yükleyin.
3. Programdan çıkın (tepsi → Çıkış → *Kapat ve çık*).
4. `DPIPilot.exe` dosyasını ve `%LocalAppData%\DPIPilot` klasörünü silin.

Görevi elle silmek için yönetici komut isteminde `schtasks /Delete /TN "DPI Pilot" /F` komutunu çalıştırın.

## Geliştirme

```powershell
dotnet test tests/DPIPilot.Tests                          # birim testleri
dotnet run --project src/DPIPilot.App                     # Debug (asInvoker; yetkiyi uygulama denetler)
.\src\DPIPilot.App\bin\Debug\net10.0-windows\win-x64\DPIPilot.exe --screenshot docs\screenshots
powershell -ExecutionPolicy Bypass -File publish.ps1      # artifacts\DPIPilot.exe
```

Gereksinim: .NET 10 SDK. Mimari ve kararlar: [docs/DECISIONS.md](docs/DECISIONS.md). Test sonuçları: [docs/TEST_REPORT.md](docs/TEST_REPORT.md).

## Lisans

DPI Pilot MIT lisanslıdır ([LICENSE](LICENSE)). GoodbyeDPI (GPL-3.0) ve WinDivert (LGPL-3.0 / GPL-2.0) değiştirilmeden, ayrı bir süreç olarak çalıştırılır. Ayrıntılar için [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) dosyasına bakın.
