# DPI Pilot — Araştırma Raporu

Tarih: 21.12.2026 · Kaynaklar: GitHub API (ValdikSS/GoodbyeDPI), resmi release zip'i, issue #521 / #779, cagritaskn/GoodbyeDPI-Turkey, bu bilgisayarda yapılan ölçümler.

## 1. Güncel sürüm ve dosyalar

| | |
|---|---|
| Son sürüm | **0.2.3rc3** (14.09.2024). Yeni sürüm yok; proje fiilen durgun. |
| Resmi dosya | `goodbyedpi-0.2.3rc3-2.zip`: https://github.com/ValdikSS/GoodbyeDPI/releases/download/0.2.3rc3/goodbyedpi-0.2.3rc3-2.zip |
| Zip SHA256 | `37f96b32d050dadcc930a639eba68e1ccd57ed5c04a5f77dfca908f01905a4c5` |

Gömülecek dosyalar (SHA256, zip'ten çıkarılıp hesaplandı):

| Dosya | SHA256 |
|---|---|
| x86_64/goodbyedpi.exe | `8d412b094bb9c137ff25ba9a794d1122ecc84bb776debff6c249723a13cc31cd` |
| x86_64/WinDivert.dll | `6110bfa44667405179c3e15e12af1b62037e447ed59b054b19042032995e6c7e` |
| x86_64/WinDivert64.sys | `e69b5ba3f0cd6cfb2983e442636e7f0b342b61b15264b0328317d4559c82cf50` |
| x86/goodbyedpi.exe | `66e202c9fce9e769e2bc791b7fd6f56f21eab59f607f4ed0724e0c68c430dd1f` |
| x86/WinDivert.dll | `625ffdd95bfabff32d0e8a95beabcd303c01c8bba73b90402d4e84d6e15dd8e5` |
| x86/WinDivert32.sys | `29ca5ceb59c9c6993a349e82b1fd46078e6f8a302764153ab84fa22e382fcdca` |

Lisanslar zip içinde: `LICENSE-goodbyedpi.txt` (GPL-3.0), `LICENSE-windivert.txt` (LGPL-3.0 / GPL-2.0), `LICENSE-uthash.txt`, `LICENSE-getline.txt`. Hepsi `THIRD_PARTY_NOTICES.md`'ye girecek.

**Karar:** DPI Pilot x64 EXE olarak yayınlanır ve yalnızca x86_64 ikilileri gömülür. 32-bit Windows 10/11 artık pratikte yok. x86 desteği ADR ile ertelendi.

## 2. Parametreler (`goodbyedpi -h`, 0.2.3rc3)

| Bayrak | Değer | Açıklama (UI ipucu) |
|---|---|---|
| `-p` | — | Pasif DPI'nin sahte yönlendirme/RST paketlerini engelle |
| `-q` | — | QUIC/HTTP3'ü engelle (tarayıcı TCP'ye düşer) |
| `-r` | — | HTTP `Host` başlığını `hoSt` yap |
| `-s` | — | Host başlığındaki boşluğu kaldır |
| `-m` | — | Host değerinin harflerini karıştır |
| `-f` | int | HTTP ilk paket parça boyutu |
| `-k` | int | HTTP keep-alive parçalama boyutu |
| `-n` | — | `-k` ile ilk segment ACK'ini bekleme |
| `-e` | int | HTTPS (TLS ClientHello) parça boyutu |
| `-a` | — | Method ile URI arasına ek boşluk (bazı siteleri bozabilir) |
| `-w` | — | Tüm portlarda HTTP ara |
| `--port` | int (çoklu) | Ek TCP portu |
| `--ip-id` | int (çoklu) | Bu IP ID'li RST/yönlendirmeleri düşür |
| `--dns-addr` / `--dns-port` | IPv4 / port | UDP DNS'i başka sunucuya yönlendir |
| `--dnsv6-addr` / `--dnsv6-port` | IPv6 / port | Aynısı, IPv6 |
| `--dns-verb` | — | Ayrıntılı DNS logu |
| `--blacklist` | dosya (çoklu) | Yalnızca listedeki alan adlarına uygula |
| `--allow-no-sni` | — | Blacklist açıkken SNI yoksa da uygula |
| `--frag-by-sni` | — | ClientHello'yu tam SNI'dan önce böl |
| `--set-ttl` | int | Sahte istek modu, sabit TTL (riskli) |
| `--auto-ttl` | `a1-a2-m` (ops.) | Sahte istek, TTL otomatik (varsayılan 1-4-10, `--min-ttl 3` getirir) |
| `--min-ttl` | int | Sahte paket için en küçük TTL mesafesi |
| `--wrong-chksum` | — | Sahte paket, bozuk checksum |
| `--wrong-seq` | — | Sahte paket, geçmiş SEQ/ACK |
| `--native-frag` | — | Pencere küçültmeden parçala (hızlı) |
| `--reverse-frag` | — | Parçaları ters sırada gönder |
| `--fake-from-hex` | hex (çoklu) | Sahte paketi hex'ten yükle |
| `--fake-with-sni` | alan adı (çoklu) | Verilen SNI ile Firefox-benzeri sahte ClientHello üret |
| `--fake-gen` | 1–30 | Rastgele sahte paket sayısı |
| `--fake-resend` | int | Her sahte paketi N kez gönder |
| `--max-payload` | int (ops., 1200) | Büyük payload'ları işleme (CPU tasarrufu) |

Hazır modlar:

| Mod | Eşdeğer | Not |
|---|---|---|
| -1 | `-p -r -s -f 2 -k 2 -n -e 2` | Eski, en uyumlu |
| -2 | `-p -r -s -f 2 -k 2 -n -e 40` | Eski |
| -3 | `-p -r -s -e 40` | Eski |
| -4 | `-p -r -s` | Eski, en hızlı |
| -5 | `-f 2 -e 2 --auto-ttl --reverse-frag --max-payload` | Modern |
| -6 | `-f 2 -e 2 --wrong-seq --reverse-frag --max-payload` | Modern |
| -7 | `-f 2 -e 2 --wrong-chksum --reverse-frag --max-payload` | Modern |
| -8 | `-f 2 -e 2 --wrong-seq --wrong-chksum --reverse-frag --max-payload` | Modern |
| -9 | -8 + `-q` | **Varsayılan** |

**Parametre kurucu için önemli:** bayraklar soldan sağa işlenir. Bir mod bayrağından sonra gelen bayrak onu ezer (ör. `-5 -e1`). Kurucu bu yüzden argümanları her zaman "mod → ek bayraklar" sırasıyla üretir.

## 3. Resmi `.cmd` betikleri

| Betik | Komut |
|---|---|
| 2_any_country.cmd | `-9` |
| 2_any_country_dnsredir.cmd | `-9 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253` |
| 1_russia_blacklist*.cmd | yukarıdakiler + `--blacklist russia-*.txt` |
| *_YOUTUBE(_ALT).cmd | `-9` veya `-5 -e1 -q` + `--fake-gen 5 --fake-from-hex …` |
| service_install_*.cmd | `sc create "GoodbyeDPI" … start= auto` |

## 4. Türkiye için aday profiller (varsayılan liste)

Kaynak: Türk topluluk fork'u **cagritaskn/GoodbyeDPI-Turkey** (`windows/*.cmd`) + issue #521 / #779 + bu makinede ölçülen sonuç.

| ID | Komut | Kaynak / not |
|---|---|---|
| tr-local-5 | `-5` | **Bu makinede kanıtlı:** Superonline, Windows DNS 8.8.8.8, Discord HTTPS 200 |
| tr-default | `-5 --set-ttl 5 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253` | fork, genel TR profili |
| tr-so-1 | `--set-ttl 3` | fork, Superonline alt. 1 |
| tr-so-3 | `--set-ttl 3` + DNS yönlendirme | fork, Superonline alt. 3 |
| tr-so-4 | `-5` + DNS yönlendirme | fork, Superonline alt. 4 |
| tr-so-5 | `-9` + DNS yönlendirme | fork, Superonline alt. 5 |
| tr-so-6 | `-9` | fork, Superonline alt. 6 |
| tr-ttl7 | `--set-ttl 7` | #521, Superonline kullanıcısı |
| tr-discord-app | `-5 --wrong-seq` | #779: Discord masaüstü güncelleyicisi takılıyorsa |
| tr-sni | `-9 --frag-by-sni` | genel, test edilecek |

Bunlardan sonra `-1…-9` saf modlar gelir. ISS'e göre sıra (`profiles.json` → `ispPriority`): Superonline/Turkcell için önce `tr-local-5`, `tr-so-*`, `tr-ttl7`; Türk Telekom, Vodafone ve TurkNet için önce `tr-default`, `-9`, `-5`. Bu sıralama yalnızca hızlandırma içindir. Hangi profilin seçileceğine test sonucu karar verir.

**Bilinen sınırlar (README'ye girecek):**
- Discord **ses** (UDP/RTC) trafiğini GoodbyeDPI kapsamaz. Ses sorunları için zapret gibi araçlar gerekir (#779).
- Discord güncelleyicisi TLS 1.2 kullandığı için, DPI sertifikayı açık metin olarak görüp RST gönderebiliyor (#779, 12/2026). Tarayıcıda çalışıp uygulamada çalışmaması bu yüzden olabilir.
- KYK gibi kurumsal ağlarda sertifika enjeksiyonu var, bu ağlar kapsam dışıdır.

## 5. DNS ve DPI engelinin ayrı ayrı tespiti

Algoritma (`DPIPilot.Probe`):
1. **DNS katmanı:** Her hedef, sistem DNS'i (ISS) ile ve UDP 1.1.1.1 / 8.8.8.8 / 9.9.9.9 + DoH (`https://cloudflare-dns.com/dns-query`) ile çözülür. Sonuç ISS DNS'i şuysa **DNS engeli** sayılır: NXDOMAIN, özel/ayrılmış IP, bilinen uyarı sayfası IP'si veya güvenilir kümeyle hiç kesişmeyen IP. Engel varsa yalnızca DNS yönlendirmeli adaylar denenir ya da kullanıcıya Windows DNS'ini değiştirme önerisi sunulur (onayla, geri alınabilir).
2. **DPI katmanı:** DPI testi her zaman güvenilir çözülmüş IP ile yapılır, DNS ayrı tutulur. TCP 443 bağlantısı başarılı olduktan sonra TLS el sıkışması SNI ile denenir. Sonuçlar şöyle yorumlanır: RST, zaman aşımı veya EOF **SNI/DPI engeli**; TCP hatası ise **IP engeli** sayılır (GoodbyeDPI bunu çözemez, kullanıcıya söylenir).
3. **Taban çizgisi:** GoodbyeDPI kapalıyken önce bir ölçüm alınır. Engel yoksa tarama yapılmaz ("Engel tespit edilmedi").

## 6. Ortam ölçümü (bu bilgisayar, 21.12.2026)

- ISS: **AS34984 Superonline** (ip-api.com).
- Windows DNS: **8.8.8.8 / 8.8.4.4** (Ethernet). ISS DNS'i zaten devre dışı, bu yüzden DNS katmanı burada ölçülemedi.
- **Mevcut kurulum:** `GoodbyeDPI` Windows servisi, `Auto`, `C:\Users\krmkr\Desktop\1\dpi\x86_64\goodbyedpi.exe -5`, çalışıyor. WinDivert sürücüsü RUNNING.
- discord.com ve www.google.com HTTPS 200 döndü (servis açıkken).
- Ek ağ bağdaştırıcısı: Radmin VPN. Çakışma kontrolünde VPN adaptörleri bilgi olarak gösterilecek.

**Sonuç ve tasarıma etkisi:**
1. Çakışma tespiti yalnızca süreç adına bakmamalı. **Servisler** (`PathName` içinde goodbyedpi/winws) ve **WinDivert sürücüsü** de taranmalı. Kullanıcıya "Mevcut GoodbyeDPI servisini durdur / devre dışı bırak (geri alınabilir)" seçeneği sunulur. DPI Pilot kendi başına servisi silmez.
2. Gerçek ortam testleri için mevcut servisi geçici olarak durdurmanız gerekecek (`sc stop GoodbyeDPI`). Bunu ben yapmayacağım, test adımlarında size soracağım.
