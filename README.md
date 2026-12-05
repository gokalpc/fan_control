# Fan Kontrol

**MSI tabanlı dizüstüler için fan eğrisi editörü ve fan kapatma aracı** · *Fan curve editor and fan-stop tool for MSI-based laptops*

![Kontrol Paneli](docs/ekran-panel.png)

> ⚠️ **Resmi bir MSI yazılımı değildir.** MSI ile bağlantısı yoktur. Fan ayarlarını değiştirmek, özellikle fanları kapatmak, aşırı ısınmaya yol açabilir. **Kullanım riski size aittir.**
> *Not affiliated with or endorsed by MSI. Changing fan settings, especially stopping fans, can cause overheating. Use at your own risk.*

[Türkçe](#türkçe) · [English](#english)

---

## Türkçe

### Özellikler
- **8 fan modu:** Otomatik, Sessiz, Dengeli, Performans, Cooler Boost, Akıllı Fan Stop (serinken 0 RPM), Fanlar Kapalı, Özel Eğri
- **Sürükle-bırak fan eğrisi editörü:** CPU ve GPU için ayrı 6 noktalı eğri, anlık sıcaklık göstergesiyle
- **Canlı izleme:** CPU/GPU sıcaklığı, fan devri (RPM), sıcaklık geçmişi grafiği
- **Profiller:** Eğrileri isimlendirip kaydet, tek tıkla uygula
- **Güvenlik korumaları:**
  - *Fanlar Kapalı* modunda CPU/GPU sınırı aşılınca fanlar otomatik açılır, soğuyunca tekrar kapanır
  - Her modda aşırı sıcaklıkta Cooler Boost (acil durum)
  - Uygulama kapanır ya da çökerse fan kontrolü BIOS'a (Otomatik) bırakılır
  - Sensör okunamazsa fan kontrolü EC'ye bırakılır
- **Ayarları koru:** Başka bir yazılım (ör. Feature Manager) fan ayarını değiştirirse seçili mod geri uygulanır
- Sistem tepsisi, Windows ile başlatma, Tanılama sayfası
- Ek sürücü kurmaz; MSI'ın kendi `MSI_ACPI` WMI arayüzünü kullanır

| Fan Eğrisi | Ayarlar |
|---|---|
| ![Fan Eğrisi](docs/ekran-egri.png) | ![Ayarlar](docs/ekran-ayarlar.png) |

### Uyumluluk
Uygulama açılışta **otomatik uyumluluk kontrolü** yapar. Aynı değerleri (sıcaklıklar, fan eğrileri, eşikler) hem MSI'ın WMI arayüzünden hem de doğrudan EC belleğinden okuyup karşılaştırır. 24 kontrolün hepsi eşleşirse EC düzeni test edilmiş modellerle aynıdır ve fan ayarları değiştirilebilir. Eşleşmezse uygulama **salt okunur** çalışır: sıcaklık ve devirleri gösterir ama hiçbir şey yazmaz.

**Test edilen modeller**

| Model | İşlemci / GPU | EC | Durum |
|---|---|---|---|
| Game Garaj Slayer 4 (MSI kasası) | i7-14700HX / RTX 4060 | 15P2ED61 | ✅ Tam destek |

Muhtemelen çalışacak modeller: MSI'ın kendi oyun dizüstüleri (Katana, Cyborg, Sword, Pulse, Crosshair, Vector, Raider…) ve MSI kasası kullanan diğer markalar (yaklaşık 2021 ve sonrası). MSI tabanlı olmayan cihazlarda (HP, Lenovo, Asus, Clevo, Tongfang…) uygulama "MSI_ACPI bulunamadı" der ve hiçbir şey yapmaz.

**Modelini eklemek için:** Uygulamayı aç → **Tanılama** → **Kopyala** → çıktıyı bir [issue](../../issues) olarak paylaş.

### Kurulum
1. [Releases](../../releases) sayfasından `FanKontrol.exe` dosyasını indir.
2. Çalıştır. Fan donanımına erişmek için yönetici izni ister.
3. İlk açılışta hiçbir ayarı değiştirmez; bir mod seçince uygular.

> İmzasız bir exe olduğu için Windows SmartScreen uyarı verebilir (**Ek bilgi → Yine de çalıştır**). İstersen kaynaktan kendin derleyebilirsin.

### Kaynaktan derleme
Ek araç gerekmez; Windows ile gelen .NET Framework 4 derleyicisi yeterli:
```
derle.bat
```
Çıktı: `bin\FanKontrol.exe`

### Fan eğrisi nasıl çalışır?
EC (gömülü denetleyici) eşik tabanlı çalışır: sıcaklık bir eşiği geçince fan o noktanın hızına çıkar. Eşik sıcaklıkları EC'de sabittir ve donanımdan okunur (ör. CPU: <50, 50, 57, 64, 70, 76 °C); sen her eşiğin hızını ayarlarsın. `%0` fanı durdurur. `%100` üstü değerler fabrika "Yüksek" eğrisinde de kullanılır.

### Teknik ayrıntılar
| İşlem | Yöntem |
|---|---|
| CPU/GPU sıcaklık | `MSI_ACPI.Get_Temperature(0)` → bayt 1 / 2 |
| Fan devri | `Get_Fan(0)` → büyük-endian 16 bit, RPM = 480000 / değer |
| Fan eğrisi oku/yaz | `Get_Fan` / `Set_Fan` (1 = CPU, 2 = GPU), bayt 2–7 |
| Eşik sıcaklıkları | `Get_Temperature(1/2)` → bayt 4–8 |
| Fan modu | EC `0xD4` bit 7 (1 = özel eğri, 0 = otomatik) |
| Cooler Boost | EC `0x98` bit 7 |

Ayarlar ve profiller: `%APPDATA%\FanKontrol\ayarlar.ini`

---

## English

### Features
- **8 fan modes:** Auto, Silent, Balanced, Performance, Cooler Boost, Smart Fan Stop (0 RPM when cool), Fans Off, Custom Curve
- **Drag-and-drop curve editor:** separate 6-point curves for CPU and GPU, with a live temperature marker
- **Live monitoring:** CPU/GPU temperature, fan RPM, temperature history chart
- **Profiles:** save named curves and apply them with one click
- **Safety:**
  - In *Fans Off* mode, fans come back on above a CPU/GPU limit and stop again once the laptop cools down
  - Emergency Cooler Boost on overheating, in every mode
  - If the app exits or crashes, fan control is handed back to the BIOS (Auto)
  - If sensors cannot be read, fan control is handed back to the EC
- **Keep settings:** re-applies the selected mode if another app (e.g. Feature Manager) changes it
- Tray icon, start with Windows, diagnostics page
- No driver install; uses MSI's own `MSI_ACPI` WMI interface

The user interface is in Turkish.

### Compatibility
On startup the app runs an **automatic compatibility check**. It reads the same values (temperatures, fan curves, thresholds) through MSI's WMI interface and directly from EC memory, and compares them. If all 24 checks match, the EC layout is the same as on tested models and writing is enabled. Otherwise the app runs **read-only**: it shows temperatures and RPM but changes nothing.

Tested: **Game Garaj Slayer 4** (MSI chassis, i7-14700HX / RTX 4060, EC 15P2ED61). Likely to work on MSI gaming laptops from about 2021 onwards and on other brands built on MSI chassis. On non-MSI hardware the app reports that `MSI_ACPI` was not found and does nothing.

**To add your model:** open the app → **Tanılama** (Diagnostics) → **Kopyala** (Copy) → paste the output into an [issue](../../issues).

### Install
Download `FanKontrol.exe` from [Releases](../../releases) and run it (it needs administrator rights). It changes nothing until you pick a mode. The exe is unsigned, so SmartScreen may warn you (**More info → Run anyway**).

### Build from source
No SDK needed; the .NET Framework 4 compiler that ships with Windows is enough. Run `derle.bat`. Output: `bin\FanKontrol.exe`.

## Lisans / License
[MIT](LICENSE)
