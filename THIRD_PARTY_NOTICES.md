# Üçüncü Taraf Bildirimleri

DPI Pilot aşağıdaki bileşenleri içerir veya kullanır. GoodbyeDPI ve WinDivert ikilileri **değiştirilmeden** EXE'ye gömülür, çalışma anında diske çıkarılır ve DPI Pilot'tan **ayrı bir süreç** olarak çalıştırılır. Bu bileşenlerle DPI Pilot arasında bağlama (linking) yoktur.

## GoodbyeDPI 0.2.3rc3

- Lisans: **GNU General Public License v3.0**. Tam metin EXE içinde gömülüdür ve uygulamanın **Hakkında** ekranından okunabilir. Kaynak: `resources/licenses/LICENSE-goodbyedpi.txt`.
- Telif: © ValdikSS ve katkıcılar
- Kaynak kod: https://github.com/ValdikSS/GoodbyeDPI
- Kullanılan sürüm: https://github.com/ValdikSS/GoodbyeDPI/releases/tag/0.2.3rc3 (`goodbyedpi-0.2.3rc3-2.zip`, SHA256 `37f96b32d050dadcc930a639eba68e1ccd57ed5c04a5f77dfca908f01905a4c5`)
- Gömülü dosya: `x86_64/goodbyedpi.exe` (SHA256 `8d412b094bb9c137ff25ba9a794d1122ecc84bb776debff6c249723a13cc31cd`)

GPL-3.0 kapsamındaki kaynak kod yükümlülüğü için GoodbyeDPI'nin tam kaynağına yukarıdaki resmi bağlantıdan ulaşabilirsiniz. Gömülü ikili, bu kaynaktan derlenmiş resmi sürümle bayt düzeyinde aynıdır. Bu durum hash ile doğrulanır ve bir birim testiyle de güvenceye alınmıştır.

## WinDivert 2.2.2

- Lisans: **GNU Lesser General Public License v3.0** veya **GNU General Public License v2.0** (seçime bağlı). Kaynak: `resources/licenses/LICENSE-windivert.txt`.
- Telif: © basil00 (Basil) ve katkıcılar
- Kaynak kod: https://github.com/basil00/WinDivert
- Gömülü dosyalar: `WinDivert.dll` (SHA256 `6110bfa44667405179c3e15e12af1b62037e447ed59b054b19042032995e6c7e`), `WinDivert64.sys` (SHA256 `e69b5ba3f0cd6cfb2983e442636e7f0b342b61b15264b0328317d4559c82cf50`)

## GoodbyeDPI'nin içerdiği diğer bileşenler

- **uthash:** BSD lisansı (`resources/licenses/LICENSE-uthash.txt`), https://github.com/troydhanson/uthash
- **getline** uygulaması: `resources/licenses/LICENSE-getline.txt`

## .NET kütüphaneleri

| Paket | Sürüm | Lisans | Kaynak |
|---|---|---|---|
| WPF-UI (lepoco) | 4.3.0 | MIT | https://github.com/lepoco/wpfui |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | https://github.com/CommunityToolkit/dotnet |
| System.ServiceProcess.ServiceController | 10.0.0 | MIT | https://github.com/dotnet/runtime |
| .NET Runtime / WPF / Windows Forms | 10.0 | MIT | https://github.com/dotnet |

## Topluluk profilleri

`resources/profiles.json` içindeki Türkiye profilleri şu herkese açık kaynaklardan derlenmiştir: [cagritaskn/GoodbyeDPI-Turkey](https://github.com/cagritaskn/GoodbyeDPI-Turkey) ve [GoodbyeDPI #521](https://github.com/ValdikSS/GoodbyeDPI/issues/521), [#779](https://github.com/ValdikSS/GoodbyeDPI/issues/779). Bu kaynaklardan yalnızca parametre kombinasyonları (olgusal veri) alınmıştır, kod alınmamıştır.
