# 🛡️ CoreCare - Modern Windows Maintenance, Cleanup & Debloat Suite
### 🛡️ Modern Windows Bakım, Temizlik ve Arındırma Merkezi

<p align="center">
  <img src="docs/images/app_icon.png" width="96" height="96" alt="CoreCare Icon" />
</p>

<p align="center">
  <a href="https://github.com/kadirersoy/LuckyStrike-Windows-CleanUP/releases"><img src="https://img.shields.io/github/v/release/kadirersoy/LuckyStrike-Windows-CleanUP?color=00d2ff&style=flat-square" alt="Release" /></a>
  <a href="https://github.com/kadirersoy/LuckyStrike-Windows-CleanUP"><img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square" alt="Platform" /></a>
  <a href="https://github.com/kadirersoy/LuckyStrike-Windows-CleanUP"><img src="https://img.shields.io/badge/framework-.NET%204.5%20WPF-239120?style=flat-square" alt=".NET WPF" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-00e676?style=flat-square" alt="License: MIT" /></a>
</p>

---

> 🇹🇷 **Türkçe:** Windows 10 ve Windows 11 için sıfır harici bağımlılığa sahip, tek dosya taşınabilir (`~2,2 MB`), yüksek performanslı sistem temizliği, saf Standby RAM boşaltma, çift yönlü Windows arındırma (Debloat) ve akıllı kalıntı temizleme aracı. **CorePulse** donanım izleme merkezinin kardeş sistem bakım uygulamasıdır.  
> 🇬🇧 **English:** A zero-dependency, single-binary (`~2.2 MB`), high-performance Windows 10 & 11 system maintenance, pure Standby RAM cleaner, reversible Windows debloat tool, and intelligent remnant scanner. The companion maintenance utility to the **CorePulse** hardware monitoring suite.

---

> [!NOTE]
> ### 🌐 Dil Desteği Bildirimi / Language Support Notice
> 🇹🇷 **Uygulama Arayüzü:** CoreCare arayüzü şu anda Türkçe olarak sunulmaktadır. **İngilizce dil desteği sonraki güncellemelerde eklenecektir.**  
> 🇬🇧 **Application Interface:** The CoreCare user interface is currently available in Turkish. **Full English language support will be added in an upcoming release.**

---

## 📸 Ekran Görüntüleri / Screenshots

### 🚀 1. Sistem Bakımı & Tek Tık Standby RAM Boşaltma / System Maintenance & One-Click Standby RAM
* 🇹🇷 18 akıllı temizlik modülü (`✓ Önerilir`, `◐ Tercihe Bağlı`, `⚠ Dikkat` rozetleri), son kullanıcı seçim hafızası, tek tıkla saf Standby RAM boşaltma, Winget uygulama güncelleme ve canlı işlem konsolu.
* 🇬🇧 18 modular cleanup steps with clear recommendation badges, persistent user selection memory, one-click pure Standby RAM purge, Winget bulk updater, and live async console output.

<p align="center">
  <img src="docs/images/corecare_main.png" alt="CoreCare Ana Ekran / Main Window" width="95%" />
</p>

---

### ✨ 2. Windows Arındırma (Çift Yönlü Debloat & Uygulama Yönetimi) / Reversible Windows Debloat
* 🇹🇷 Telemetri, yapay zeka (Copilot / Recall / Click to Do), Başlat & Arama gizliliği, Görev Çubuğu / Gezgin, oyun performansı ve önceden kurulu bloatware uygulamalarını canlı durum tespiti, otomatik Registry yedeği ve tek tıkla geri alma (`↺`) ile güvenle yönetin.
* 🇬🇧 Manage Telemetry, AI features (Copilot / Recall / Click to Do), Start & Search privacy, Taskbar & Explorer tweaks, gaming optimizations, and preinstalled apps with live state detection, automatic Registry backups, and one-click undo (`↺`).

<p align="center">
  <img src="docs/images/corecare_debloat.png" alt="CoreCare Windows Arındırma / Windows Debloat" width="95%" />
</p>

---

### 🧹 3. Akıllı Kalıntı Temizleyici & Hariç Tutulanlar / Smart Remnant Cleaner & Ignore List
* 🇹🇷 Kaldırılmış oyun ve programların geride bıraktığı klasör, önbellek, belge (`Save / Ayar` uyarılı) ve Kayıt Defteri kalıntılarını tam sistem envanteriyle (kurulu programlar, Steam/Epic kütüphaneleri, taşınabilir uygulamalar ve kısayollar) çapraz kontrol ederek güvenli önizlemeyle temizler. İstenmeyen öğeleri tek tıkla **Hariç Tutulanlar** listesine ekleyebilir ve yerinde **Yeniden Tara** yapabilirsiniz.
* 🇬🇧 Builds a full active system inventory (installed software, Steam/Epic libraries, portable apps, shortcuts) before scanning AppData, ProgramData, Documents, Program Files, and Registry for leftovers — complete with automatic `.reg` backup, **Ignore List** management, and in-place **Rescan**.

<p align="center">
  <img src="docs/images/corecare_remnants.png" alt="CoreCare Kalıntı Temizleyici / Remnant Cleaner" width="95%" />
</p>

---

## 📥 İndirme & Kurulum / Download & Installation

En güncel sürümü **[GitHub Releases](https://github.com/kadirersoy/LuckyStrike-Windows-CleanUP/releases/latest)** sayfasından indirebilirsiniz:  
Download the latest release from the official **[GitHub Releases](https://github.com/kadirersoy/LuckyStrike-Windows-CleanUP/releases/latest)** page:

| Paket / Package | Dosya / File | Açıklama / Description |
| :--- | :--- | :--- |
| **🚀 Windows Kurulum Paketi** / Setup MSI (x64) | `CoreCare_v1.0.0_Setup.msi` | `C:\Program Files\CoreCare` dizinine kurulum, Başlat menüsü ve Masaüstü kısayolları ile tam kurulum.<br>Native 64-bit MSI installation into `C:\Program Files\CoreCare` with Start Menu & Desktop shortcuts. |
| **⚡ Taşınabilir Sürüm** / Portable EXE (x64) | `CoreCare_v1.0.0_Portable.exe` | Sıfır kurulum, sıfır DLL bağımlılığı — tek `.exe` dosyasıyla her Windows 10/11 PC'de doğrudan çalışır.<br>Zero-dependency standalone binary — runs directly on any Windows 10/11 PC without installation. |

> [!TIP]
> 🇹🇷 **Yönetici Yetkisi:** Standby RAM boşaltma, Windows Update / DISM temizliği, sistem servisleri ve Kayıt Defteri işlemleri için uygulamanın **Yönetici Olarak Çalıştır** yetkisiyle açılması gerekir.  
> 🇬🇧 **Administrator Privileges:** Running CoreCare as **Administrator** is required for Standby RAM flushing, Windows Update / DISM cleanup, system services, and Registry operations.

---

## 🎯 Temel Özellikler / Key Features

### 🇹🇷 Türkçe
* **🧠 Saf Standby RAM Boşaltıcı (ISLC Uyumlu):**
  * Yalnızca `NtSetSystemInformation (MemoryPurgeStandbyList)` ile Windows'un beklemedeki (Standby) RAM önbelleğini temizler.
  * Çalışan oyunların/programların aktif belleğine (`Working Set`) ve `pagefile.sys` dosyasına **kesinlikle dokunmaz**; anlık takılma (stutter) veya gereksiz SSD yazımı oluşturmaz.
  * Hem ana temizlik listesinde varsayılan adım olarak hem üst barda tek tıkla **`🧠 RAM Boşalt`** butonu olarak sunulur.
* **🧹 18 Modüllü Akıllı Sistem Temizliği & Seçim Hafızası:**
  * **15 Varsayılan Önerilen (`✓ Önerilir`):** Standby RAM, Temp klasörleri, Windows Update (aktif servis kontrollü), Teslim İyileştirme, tüm disklerin Geri Dönüşüm Kutuları, Hata Raporları (`MEMORY.DMP`, `Minidump`, `CrashDumps`, `WER`), DirectX & GPU Shader önbellekleri (`NVIDIA DXCache / ota-artifacts`, AMD, Intel), Web Tarayıcı & WebView2 önbellekleri (şifreler korunur), Küçük Resim & Simge önbelleği, Dosya Gezgini & `Win+R` MRU, Windows Arama Geçmişi (`WordWheelQuery` & `SearchHost`), Windows Olay Günlükleri (hızlı yerel `.NET` motoru), Defender tarama geçmişi, DNS ve ARP/NetBIOS önbelleği.
  * **3 İsteğe Bağlı / Derin Bakım (`◐ Tercihe Bağlı` & `⚠ Dikkat`):** Windows Prefetch, DISM WinSxS bileşen deposu temizliği ve Eski Windows Sürüm Kalıntıları (`Windows.old`, `$Windows.~BT`, `$GetCurrent`).
  * Özelleştirdiğiniz modül seçimleri otomatik kaydedilir ve sonraki açılışlarda aynen geri yüklenir.
* **✨ Çift Yönlü Windows Arındırma (Debloat):**
  * 6 kategoride 47 modern Windows 10/11 (24H2/25H2 uyumlu) ayarı, canlı üçlü durum tespiti (🟢 Uygulandı / 🟡 Kısmen / 🔴 Uygulanmadı), tek tıkla geri alma (`↺`), uygulama kaldırma/yeniden yükleme ve otomatik Registry + Sistem Geri Yükleme Noktası yedeği.
* **🔍 Akıllı Kalıntı Temizleyici & Hariç Tutulanlar:**
  * Kurulu programlar, Steam/Epic kütüphaneleri, taşınabilir (portable) uygulamalar ve kısayolları tarayarak yanlış silmeyi önleyen envanter kalkanı.
  * Silinen her Registry anahtarı otomatik `.reg` olarak yedeklenir (`%LOCALAPPDATA%\CoreCare\RegistryBackups`).
  * **Hariç Tutulanlar (Ignore List)** yönetim ekranı ve pencereyi kapatmadan **Yeniden Tara** desteği.
* **📦 Tek Tıkla Winget Uygulama Güncelleyici:** Sistemdeki kurulu yazılımları canlı konsol takibiyle güncel tutar.

### 🇬🇧 English
* **🧠 Pure Standby RAM Cleaner (Zero-Stutter):**
  * Uses only `NtSetSystemInformation (MemoryPurgeStandbyList)` to flush unused Standby RAM cache without trimming active working sets or paging apps to `pagefile.sys`.
  * Available both as default Cleanup Step #1 and as a standalone one-click **`RAM Boşalt`** button in the top bar.
* **🧹 18-Module System Maintenance & Selection Memory:**
  * Covers Temp files, Windows Update & Delivery Optimization, Multi-drive Recycle Bins, CrashDumps & WER logs, DirectX & GPU Shader caches (NVIDIA `DXCache`/`ota-artifacts`, AMD, Intel), Chromium/Firefox/WebView2 caches (preserving passwords & sessions), Icon/Thumb caches, Explorer MRU & Windows Search History, native `.NET` Event Logs, Defender history, DNS/ARP caches, plus optional Prefetch, DISM WinSxS, and `Windows.old` cleanup.
  * Remembers custom user selections across restarts with a one-click reset to recommended defaults.
* **✨ Reversible Windows Debloat & App Manager:**
  * 47 modern Windows 10/11 (24H2/25H2 safe) tweaks across 6 categories with live tri-state detection, automatic `.reg` backups, optional System Restore Point creation, and one-click undo (`↺`).
* **🔍 Smart Remnant Cleaner & Ignore List:**
  * Full active system inventory (installed apps, Steam/Epic manifests, portable folders across all drives, shortcuts) prevents false positives.
  * Includes automatic Registry backup before deletion, a persistent **Ignore List** manager, and in-place **Rescan**.
* **📦 Winget Bulk App Updater:** Upgrades installed applications with live console streaming.

---

## 📁 Proje Mimarisi / Project Architecture

```text
CoreCare/
├── .github/workflows/            # GitHub Actions Otomatik Derleme & Release (CI/CD)
├── docs/images/                  # Uygulama İkonu ve Ekran Görüntüleri / Screenshots
├── wix/                          # WiX v4 (x64) MSI Kurulum Paketi Tanımı / Installer
├── src/                          # C# WPF Kaynak Kodları (.NET Framework 4.5, Sıfır Bağımlılık)
│   ├── CoreCare.csproj           # Proje Dosyası
│   ├── MainWindow.xaml(.cs)      # Ana Sistem Bakımı Arayüzü & Seçim Hafızası
│   ├── CleanUpEngine.cs          # 18 Modüllü Temizlik Motoru & Tercih Yönetimi
│   ├── MemoryOptimizer.cs        # Saf NT Standby RAM Boşaltma Motoru
│   ├── DebloatEngine.cs          # Çift Yönlü Windows Arındırma & Yedekleme Motoru
│   ├── DebloatWindow.xaml(.cs)   # Windows Arındırma & Uygulama Yönetimi Arayüzü
│   ├── RemnantScanner.cs         # Envanter Tabanlı Kalıntı Tarayıcı & Hariç Tutulanlar
│   ├── RemnantReviewWindow.*     # Kalıntı Önizleme, Onay ve Yeniden Tarama Penceresi
│   └── RemnantIgnoreListWindow.* # Hariç Tutulanlar Yönetim Penceresi
├── CoreCare.sln                  # Solution Dosyası
├── RELEASE_NOTES.md              # Sürüm Notları / Bilingual Release Notes
└── README.md                     # Proje Dokümantasyonu / Documentation
```

---

## 📄 Lisans / License

Bu proje [MIT Lisansı](LICENSE) kapsamında açık kaynak olarak sunulmaktadır.  
This project is open source under the [MIT License](LICENSE).

<p align="center">
  <sub>🛡️ CoreCare — Modern Windows bakım, temizlik ve arındırma merkezi. Powered by LuckyStrike.</sub><br>
  <sub>🛡️ CoreCare — Modern Windows maintenance, cleanup & debloat suite. Powered by LuckyStrike.</sub>
</p>
