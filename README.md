# 🛡️ CoreCare - Modern Windows Maintenance, Cleanup & Debloat Suite
### 🛡️ Modern Windows Bakım, Temizlik ve Arındırma Merkezi

<p align="center">
  <img src="docs/images/app_icon.png" width="96" height="96" alt="CoreCare Icon" />
</p>

<p align="center">
  <a href="https://github.com/kadirersoy/LuckyStrike-CoreCare/releases"><img src="https://img.shields.io/github/v/release/kadirersoy/LuckyStrike-CoreCare?color=00d2ff&style=flat-square" alt="Release" /></a>
  <a href="https://github.com/kadirersoy/LuckyStrike-CoreCare"><img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square" alt="Platform" /></a>
  <a href="https://github.com/kadirersoy/LuckyStrike-CoreCare"><img src="https://img.shields.io/badge/framework-.NET%204.5%20WPF-239120?style=flat-square" alt=".NET WPF" /></a>
  <a href="https://github.com/kadirersoy/LuckyStrike-CoreCare"><img src="https://img.shields.io/badge/language-TR%20%7C%20EN-00d2ff?style=flat-square" alt="Language: TR / EN" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-00e676?style=flat-square" alt="License: MIT" /></a>
</p>

---

> 🇹🇷 **Türkçe:** Windows 10 ve Windows 11 için sıfır harici bağımlılığa sahip, tek dosya taşınabilir (`~2,4 MB`), çift dilli (**TR / EN**), **Ön Analiz (Dry-Run)** destekli sistem temizliği, saf Standby RAM boşaltma, çift yönlü Windows arındırma (Debloat), **Başlangıç Yöneticisi**, **Zamanlanmış Sessiz Bakım (`--silent`)** ve akıllı kalıntı temizleme aracı. **CorePulse** donanım izleme merkezinin kardeş sistem bakım uygulamasıdır.  
> 🇬🇧 **English:** A zero-dependency, single-binary (`~2.4 MB`), bilingual (**TR / EN**) Windows 10 & 11 system maintenance suite featuring **Dry-Run analysis**, pure Standby RAM purging, reversible Windows debloat, **Startup Manager**, **Scheduled Silent Maintenance (`--silent`)**, and intelligent remnant cleaning. Companion maintenance utility to **CorePulse**.

---

## 📸 Ekran Görüntüleri / Screenshots

### 🚀 1. Sistem Temizliği, Monokrom Kenar Çubuğu & Ön Analiz / Unified Sidebar & Dry-Run Analysis
* 🇹🇷 Tüm araçlar **tek ana pencere** içinde açılır (ayrı açılır pencere karmaşası yoktur). Tek tip monokrom sol menü (`Sistem Temizliği` → `Bellek & Görev Yöneticisi` → `Kalıntı Tarayıcı` → `Uygulama Güncelleme` → `Program Kaldırıcı` + `Sistem Araçları`), sabit 2 satırlı standart modül kartları (`ⓘ` ipucu ve hizalı `Önerilen` / `İsteğe Bağlı` etiketleri) ve üst başlıkta **`⏻ Güç`** menüsü.
* 🇬🇧 Every tool embeds natively inside **one unified window** with zero modal pop-up clutter: cohesive obsidian-slate sidebar (`System Cleanup` → `Memory & Task Manager` → `Remnant Scanner` → `App Updates` → `Uninstaller` + `System Tools`), strictly uniform 2-line module cards with `ⓘ` tooltips and aligned `Recommended` / `Optional` badges, and a clean title-bar **`⏻ Power`** menu.

<p align="center">
  <img src="docs/images/corecare_main.png" alt="CoreCare Ana Ekran / Main Window" width="95%" />
</p>

---

### 🧠 2. Bellek Yönetimi & Canlı Görev Yöneticisi (RAM + GPU/VRAM) / Live Task Manager & Cache Hub
* 🇹🇷 Üst kartlarda canlı **RAM / Standby** (`🧠 RAM Boşalt`) ve **GPU Adı / VRAM / GPU Yükü** (`🧹 GPU Önbellek`) bilgileri; altta ise `Ad`, `CPU`, `Bellek`, `Disk`, `Ağ / I/O`, `GPU` ve `VRAM` sütunlarına göre sıralanabilir, arama kutulu, duraklatılabilir ve kritik sistem süreçlerini koruyarak tekli/çoklu **Görevi Sonlandır** destekli canlı işlem tablosu.
* 🇬🇧 Dual compact hardware cards for live **RAM / Standby** (`Purge RAM`) and **GPU Name / VRAM / Load** (`GPU Cache` cleaner) paired with a live sortable process table (`Name`, `CPU`, `Memory`, `Disk`, `Net / I/O`, `GPU`, `VRAM`), search filtering, pause toggle, and protected single/multi-select `End Task`.

<p align="center">
  <img src="docs/images/corecare_taskmgr.png" alt="CoreCare Bellek Yönetimi ve Canlı Görev Yöneticisi / Memory & Task Manager" width="95%" />
</p>

---

### ✨ 3. Windows Arındırma (Çift Yönlü Debloat) / Reversible Windows Debloat
* 🇹🇷 Telemetri, yapay zeka (Copilot / Recall / Click to Do), Başlat & Arama gizliliği, Görev Çubuğu / Gezgin, oyun performansı ve önceden kurulu bloatware uygulamalarını canlı durum tespiti, otomatik `.reg` yedeği ve tek tıkla geri alma (`↺`) ile güvenle yönetin.
* 🇬🇧 Manage Telemetry, AI features (Copilot / Recall / Click to Do), Start & Search privacy, Taskbar & Explorer tweaks, gaming optimizations, and preinstalled apps with live state detection, automatic `.reg` backups, and one-click undo (`↺`).

<p align="center">
  <img src="docs/images/corecare_debloat.png" alt="CoreCare Windows Arındırma / Windows Debloat" width="95%" />
</p>

---

### ⚡ 4. Başlangıç Uygulamaları Yöneticisi / Startup Apps Manager
* 🇹🇷 `HKCU/HKLM Run`, `WOW6432Node\Run`, Başlangıç klasörleri ve Microsoft dışı oturum açma Zamanlanmış Görevlerini tek ekranda görüntüleyin; Windows Görev Yöneticisi (`StartupApproved`) ile %100 senkronize tek tıkla etkinleştirin veya devre dışı bırakın.
* 🇬🇧 Manage `HKCU/HKLM Run`, `WOW6432Node\Run`, Startup folders, and non-Microsoft logon Scheduled Tasks — 100% synced with Windows Task Manager via `StartupApproved`.

<p align="center">
  <img src="docs/images/corecare_startup.png" alt="CoreCare Başlangıç Yöneticisi / Startup Manager" width="95%" />
</p>

---

### 🧹 5. Akıllı Kalıntı Temizleyici & 📦 Program Kaldırıcı / Smart Remnant Cleaner & Program Uninstaller
* 🇹🇷 Kurulu programları kendi kaldırıcısıyla kaldırıp geride kalan klasör, kısayol, zamanlanmış görev, Windows servisi ve Registry artıklarını tarar; doğrudan kalıcı siler ve Registry anahtarlarını otomatik `.reg` olarak yedekler. Bağımsız Kalıntı Temizleyici ise tam sistem envanteriyle doğrulanmış **Hariç Tutulanlar** ve **Yeniden Tara** sunar.
* 🇬🇧 Runs built-in uninstallers followed by deep scans for leftover folders, shortcuts, tasks, Windows services, and Registry keys with automatic `.reg` backups and direct deletion; the standalone Remnant Cleaner adds full inventory protection, persistent **Ignore List**, and in-place **Rescan**.

<p align="center">
  <img src="docs/images/corecare_remnants.png" alt="CoreCare Kalıntı Temizleyici / Remnant Cleaner" width="95%" />
</p>

<p align="center">
  <img src="docs/images/corecare_uninstaller.png" alt="CoreCare Program Kaldırıcı / Program Uninstaller" width="95%" />
</p>

---

## 📥 İndirme & Kurulum / Download & Installation

En güncel sürümü **[GitHub Releases](https://github.com/kadirersoy/LuckyStrike-CoreCare/releases/latest)** sayfasından indirebilirsiniz:  
Download the latest release from the official **[GitHub Releases](https://github.com/kadirersoy/LuckyStrike-CoreCare/releases/latest)** page:

| Paket / Package | Dosya / File | Açıklama / Description |
| :--- | :--- | :--- |
| **🚀 Windows Kurulum Paketi** / Setup MSI (x64) | `CoreCare_v2.1.2_Setup.msi` | `C:\Program Files\CoreCare` dizinine kurulum, yükseltmede açık uygulamayı sıfır uyarıyla otomatik kapatma, akıllı kısayol & simge senkronizasyonu.<br>Native 64-bit MSI installation with silent automatic app shutdown on upgrade and smart shortcut & icon synchronization. |
| **⚡ Taşınabilir Sürüm** / Portable EXE (x64) | `CoreCare_v2.1.2_Portable.exe` | Sıfır kurulum, sıfır DLL bağımlılığı — tek `.exe` dosyasıyla her Windows 10/11 PC'de doğrudan çalışır (`--silent` CLI destekli).<br>Zero-dependency standalone binary — runs directly on any Windows 10/11 PC (`--silent` CLI supported). |

> [!TIP]
> 🇹🇷 **Yönetici Yetkisi:** Standby RAM boşaltma, Windows Update / DISM temizliği, sistem servisleri, Başlangıç Görevleri ve Kayıt Defteri işlemleri için uygulamanın **Yönetici Olarak Çalıştır** yetkisiyle açılması gerekir.  
> 🇬🇧 **Administrator Privileges:** Running CoreCare as **Administrator** is required for Standby RAM flushing, Windows Update / DISM cleanup, system services, Scheduled Tasks, and Registry operations.

---

## 🎯 Temel Özellikler / Key Features

### 🇹🇷 Türkçe
* **🌐 Canlı Çift Dil (`TR / EN`):** Üst başlıktaki tek tık düğmesiyle tüm pencereler ve modüller anında Türkçe veya İngilizce'ye geçiş yapar (`%LOCALAPPDATA%\CoreCare\settings.ini` içinde saklanır).
* **🔍 Ön Analiz (Dry-Run) & 20 Temizlik Modülü:**
  * Dosyaları silmeden önce tahmini kazanılacak disk alanını ve dosya sayısını modül bazında hesaplar.
  * **14 Varsayılan Önerilen (`✓ Önerilir`):** Standby RAM, Temp klasörleri, Windows Update, Teslim İyileştirme, Geri Dönüşüm Kutuları, Hata Raporları (`MEMORY.DMP`, `Minidump`, `CrashDumps`, `WER`), Web Tarayıcı & WebView2 önbellekleri, Küçük Resim & Simge, Explorer MRU, Windows Arama Geçmişi, Olay Günlükleri (`.NET`), Defender geçmişi, DNS ve ARP/NetBIOS önbelleği.
  * **6 Tercihe Bağlı (`◐ Tercihe Bağlı`):** DirectX & GPU Shader önbellekleri (`NVIDIA DXCache / ota-artifacts`, AMD, Intel), **Uygulama Önbellekleri** (Discord, Spotify, Telegram, Steam, Teams, Slack, VS Code), **Geliştirici Araç Önbellekleri** (`npm-cache`, `NuGet v3-cache`, `pip`, `Yarn`, `Gradle`, `go-build` — `.nuget\packages` korunur), Windows Prefetch, DISM WinSxS ve `Windows.old`.
  * Seçili modüller üstte, seçili olmayanlar altta ve her grup kendi içinde **alfabetik** sıralanır.
* **🧠 Saf Standby RAM Boşaltıcı (ISLC Uyumlu):** Yalnızca `NtSetSystemInformation (MemoryPurgeStandbyList)` ile beklemedeki önbelleği boşaltır; çalışan oyun/uygulamaların aktif belleğine (`Working Set`) ve `pagefile.sys`'e **kesinlikle dokunmaz**.
* **⏰ Zamanlanmış Sessiz Bakım (`--silent` & Görev Zamanlayıcı):** Arka planda RAM tüketen bir servis çalıştırmadan yerel Windows Görev Zamanlayıcı (`CoreCare_AutoMaintenance`) üzerinden günlük/haftalık/aylık sessiz temizlik.
* **⚡ Çift Yönlü Windows Arındırma, Uygulamalar & ⚡ Başlangıç Yöneticisi:** 47 modern Windows 10/11 ayarı, canlı durum noktaları, otomatik `.reg` yedeği, tek tıkla geri alma (`↺`), `Kaldır`/`Yükle` filtreli uygulama yönetimi ve Görev Yöneticisi ile senkronize Başlangıç Yöneticisi (tek tıkla etkinleştir/devre dışı bırak veya kalıcı `🗑️ Kaldır`).
* **🧹 Akıllı Kalıntı Temizleyici:** Tam envanter koruması, doğrudan kalıcı silme, silinen Registry anahtarları için otomatik `.reg` yedeği, **Hariç Tutulanlar** ve yerinde **Yeniden Tara**.
* **📦 Program Kaldırıcı:** Kurulu uygulamaları kaldırma, ardından kalan klasör/dosya, kısayol, servis, zamanlı görev ve Registry artıklarını derin tarayıp otomatik `.reg` yedeğiyle temizleme.
* **📂 Büyük Dosya Bulucu & 🔧 Sistem Onarım Araçları:** Diskteki büyük dosyaları (`100 MB`–`5 GB+`) çoklu seçim ve `En Büyük` / `En Eski` sıralamasıyla bulup doğrudan kalıcı silme (`pagefile.sys`/`WinSxS` korumalı); OEM kodlama uyumlu **`DISM`**, **`SFC /scannow`** ve **Ağ Sıfırlama** onarım merkezi (günlük kopyalama ve akıllı yönlendirme destekli).
* **🛡️ Sistem Geri Yükleme Noktası Yöneticisi:** Bilgisayardaki mevcut Windows geri yükleme noktalarını listeleme, özel açıklamayla yeni nokta oluşturma, seçilen noktaya tek tıkla geri dönme veya eski noktaları silme.
* **🔔 Akıllı Güncelleme Merkezi, Kart Tabanlı Günlük & Tercihler:** Sol menü altındaki sürüm göstergesi (`v2.0.0`) üzerinden temizlenmiş sürüm notlarını görme, canlı dil geçişi, sıfır uyarılı yerinde MSI yükseltme, eski kurulum önbelleğini otomatik temizleme, Ön Analiz sonrası **`🎯 Yalnızca Dolu Olanlar`** modül filtresi ve başlıkta kalıcı **🔊/🔇 Ses Aç/Kapa** düğmesi.

### 🇬🇧 English
* **📐 Monochrome Sidebar & Standardized Layout:** Clean obsidian-slate navigation ordering (`System Cleanup` → `Memory Manager` → `Remnant Scanner` → `App Updates` → `Uninstaller` + `System Tools`), uniform 2-line cards, aligned `Recommended` / `Optional` badges, and a header **`⏻ Power`** menu.
* **🛡️ System Restore Point Manager:** List existing Windows restore points, create checkpoints with custom descriptions, initiate rollbacks cleanly, or delete unwanted restore points.
* **🌐 Live Bilingual UI (`TR / EN`):** Instant one-click switch across every window and module (persisted in `%LOCALAPPDATA%\CoreCare\settings.ini`).
* **🔍 Dry-Run Analysis, **`🎯 Non-Empty`** Filter & 20 Cleanup Modules:** Read-only byte & file count preview before deleting anything; post-scan **`🎯 Non-Empty`** filter, sorted cleanly with active selections on top in alphabetical order.
* **🧠 Pure Standby RAM Cleaner:** Flushes only Windows Standby cache (`MemoryPurgeStandbyList`) without trimming active working sets or writing to `pagefile.sys`.
* **⏰ Scheduled Silent Maintenance (`--silent`):** Registers native Windows Task Scheduler (`CoreCare_AutoMaintenance`) for zero-RAM background maintenance.
* **✨ Reversible Debloat & ⚡ Startup Manager:** 47 Windows 10/11 tweaks with tri-state detection, automatic `.reg` snapshots, app manager, and a full Task-Manager-synced Startup Manager.
* **🧹 Smart Remnant Cleaner:** Active system inventory protection, direct permanent cleanup, automatic `.reg` backup, **Ignore List**, and in-place **Rescan**.
* **📦 Program Uninstaller:** Runs built-in uninstallers followed by deep scans for leftover folders, files, shortcuts, services, scheduled tasks, and Registry keys with automatic `.reg` backups.
* **📂 Large File Finder & 🔧 System Repair Tools:** Scan, sort (`Largest` / `Oldest`), and batch-delete large files directly (`pagefile.sys`/`WinSxS` protected) and run **DISM**, **`SFC /scannow`**, or **Network/Winsock Reset** with proper OEM console decoding and copyable repair logs.

---

## 📁 Proje Mimarisi / Project Architecture

```text
CoreCare/
├── .github/workflows/            # GitHub Actions Otomatik Derleme & Release (CI/CD)
├── docs/images/                  # Uygulama İkonu ve Ekran Görüntüleri / Screenshots
├── wix/                          # WiX v5 (x64) MSI Kurulum Paketi Tanımı / Installer
├── src/                          # C# WPF Kaynak Kodları (.NET Framework 4.5, Sıfır Bağımlılık)
│   ├── CoreCare.csproj           # Proje Dosyası
│   ├── Localization.cs           # Canlı TR / EN Dil Motoru
│   ├── UpdateChecker.cs          # Pasif GitHub Sürüm Denetleyici
│   ├── ShortcutSyncService.cs    # Saf Win32 COM Kısayol & Simge Senkronizasyonu
│   ├── MainWindow.xaml(.cs)      # Monokrom Kenar Çubuğu & Uygulama İçi Bakım Görünümleri
│   ├── CleanUpEngine.cs          # 20 Modüllü Temizlik & Dry-Run Analiz Motoru
│   ├── MemoryOptimizer.cs        # Saf NT Standby RAM Boşaltma Motoru
│   ├── SystemRestoreManager.cs   # Sistem Geri Yükleme Noktası Listeleme, Geri Dönme & Silme Motoru
│   ├── StartupManager.cs         # Başlangıç Uygulamaları Yöneticisi (StartupApproved & Tasks)
│   ├── DebloatEngine.cs          # Çift Yönlü Windows Arındırma & Yedekleme Motoru
│   ├── DebloatWindow.xaml(.cs)   # Arındırma, Uygulama ve Başlangıç Yönetimi
│   ├── ScheduleWindow.xaml(.cs)  # Zamanlanmış Sessiz Bakım Penceresi (--silent)
│   ├── RemnantScanner.cs         # Envanter Tabanlı Kalıntı Tarayıcı (Doğrudan Kalıcı Silme)
│   ├── RemnantReviewWindow.*     # Kalıntı Önizleme, Onay ve Yeniden Tarama Penceresi
│   ├── RemnantIgnoreListWindow.* # Hariç Tutulanlar Yönetim Penceresi
│   ├── ProgramUninstallerEngine.cs # Program Kaldırıcı & Derin Artık/Registry Tarayıcı Motoru
│   ├── UninstallerWindow.*       # Revo Tarzı Program Kaldırma & Artık Temizleme Penceresi
│   ├── LargeFileFinderWindow.*   # Büyük Dosya Bulucu (Çoklu Seçim, Sıralama & Kalıcı Silme)
│   └── SystemRepairWindow.*      # DISM, SFC ve Ağ Sıfırlama Onarım Penceresi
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
