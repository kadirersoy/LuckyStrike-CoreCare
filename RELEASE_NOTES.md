# 🛡️ CoreCare v1.1.0 — Büyük Özellik & Kurulum Güncellemesi / Major Feature & Installer Update

> **CoreCare v1.1.0** ile tüm arayüze canlı **TR / EN dil desteği**, salt okunur **Ön Analiz (Dry-Run)**, **Başlangıç Uygulamaları Yöneticisi**, **Zamanlanmış Sessiz Bakım (`--silent`)**, **Uygulama & Geliştirici Önbellek Modülleri**, **Geri Dönüşüm Kutusu korumalı Kalıntı Temizleyici** ve yükseltmelerde **otomatik kapatma + akıllı kısayol/simge senkronizasyonu** eklendi.

---

## 🇹🇷 Türkçe — v1.1.0 Yenilikleri

### ✨ Yeni Özellikler
* **🌐 Canlı Çift Dilli Arayüz (`TR / EN`):** Üst başlıktaki `🌐 TR / EN` düğmesiyle tüm pencereler, modüller, 47 arındırma ayarı ve diyaloglar anında Türkçe veya İngilizce'ye geçer ve tercihiniz kalıcı olarak kaydedilir.
* **🔍 Ön Analiz (Dry-Run) Modu:** `Analiz Et` düğmesiyle tek bir dosya bile silmeden her modülden tahmini kazanılacak disk alanı (`MB/GB` + dosya sayısı) ve Standby RAM miktarını önceden görebilirsiniz.
* **⚡ Başlangıç Uygulamaları Yöneticisi (`Windows Arındırma -> ⚡ Başlangıç`):** `HKCU/HKLM Run`, `WOW6432Node\Run`, Başlangıç klasörleri ve Microsoft dışı oturum açma Zamanlanmış Görevlerini tek listede görüntüler; Windows Görev Yöneticisi (`StartupApproved`) ile tam senkronize tek tıkla açıp kapatır.
* **⏰ Zamanlanmış Sessiz Bakım (`⏰ Otomatik Bakım` & `--silent`):** Arka planda RAM tüketen servis olmadan Windows Görev Zamanlayıcı (`CoreCare_AutoMaintenance`) üzerinden günlük/haftalık/aylık otomatik bakım tanımlar.
* **💻 2 Yeni İsteğe Bağlı Temizlik Modülü (Toplam 20 Modül):**
  * **`Uygulama Önbellekleri` (`◐ Tercihe Bağlı`):** Discord, Spotify, Telegram, Steam (`depotcache`/`htmlcache`), Teams, Slack ve VS Code geçici önbellekleri (oturumlar ve oyun dosyaları korunur).
  * **`Geliştirici Araç Önbellekleri` (`◐ Tercihe Bağlı`):** `npm-cache`, `NuGet v3-cache/plugins-cache`, `pip/cache`, `Yarn/Cache`, `Gradle build-cache-1`, `go-build` (`.nuget\packages` kesinlikle korunur).
* **♻️ Kalıntı Temizleyicide Geri Dönüşüm Kutusu Seçeneği:** Alt barda varsayılan seçili gelen **`♻️ Klasörleri Geri Dönüşüm Kutusuna taşı`** seçeneğiyle silinen klasörler doğrudan Geri Dönüşüm Kutusuna taşınır; Registry kayıtları her zaman `.reg` olarak yedeklenir.
* **🔔 Pasif GitHub Güncelleme Kontrolü:** Açılışta arka planda yeni sürüm kontrolü yapar ve güncelleme varsa üst barda tıklanabilir bildirim rozeti gösterir.

### 🔧 İyileştirmeler & Kurulum (MSI) Geliştirmeleri
* **📋 Akıllı Liste Sıralaması & GPU Shader Ayarı:** `DirectX ve GPU Shader Ön Belleği` oyunlarda ilk açılış shader derleme takılmasını önlemek için **`◐ Tercihe Bağlı`** olarak güncellendi. Tüm temizlik modülleri artık **"seçililer üstte, seçili olmayanlar altta — her grup kendi içinde alfabetik"** olarak sıralanır.
* **🏷️ Başlık Özeti:** Üst başlıkta `CoreCare | Windows sisteminizi arındırır ve hızlandırır` bilgi metni eklendi.
* **🔄 MSI Yükseltmede Otomatik Kapatma & Kısayol/Simge Senkronizasyonu:**
  * Yeni sürüm MSI kurulumu çalıştırıldığında açık olan `CoreCare.exe` (yönetici yetkisinde olsa bile UIPI uyumlu `WM_QUERYENDSESSION`/`WM_ENDSESSION` ile) otomatik olarak güvenle kapatılır ve kurulum bitince otomatik başlatılır.
  * Saf Win32 Shell COM (`ShortcutSyncService`) sayesinde yükseltmelerde masaüstü veya alt klasörlere taşınmış/yeniden adlandırılmış `CoreCare` kısayolları köke kopya atılmadan yerinde güncellenir ve simgeler doğrudan `CoreCare.exe`'den bağlanarak eski MSI önbelleği kaynaklı beyaz simge bozulmaları tamamen önlenir.

---

## 🇬🇧 English — Release Highlights

* **🌐 Live Bilingual UI (`TR / EN`):** Instant switching between Turkish and English across all windows, tweaks, and dialogs.
* **🔍 Dry-Run Analysis Mode:** Preview exact reclaimable disk space, file counts, and Standby RAM before deleting a single file.
* **⚡ Startup Manager:** Manage `HKCU/HKLM Run`, `WOW6432Node\Run`, Startup folders, and non-Microsoft logon Scheduled Tasks synced 1:1 with Windows Task Manager (`StartupApproved`).
* **⏰ Scheduled Silent Maintenance (`--silent`):** Zero-RAM native Windows Task Scheduler integration (`Daily` / `Weekly` / `Monthly`).
* **💻 App & Developer Caches (20 Total Modules):** Optional safe caches for Discord, Spotify, Telegram, Steam, Teams, Slack, VS Code, `npm`, `NuGet v3-cache`, `pip`, `Yarn`, `Gradle`, and `Go` (protecting `.nuget\packages`).
* **♻️ Recycle Bin Option in Remnant Cleaner:** Move cleaned folders to the Windows Recycle Bin by default, while auto-backing up deleted Registry keys to `.reg`.
* **📋 Smart List Sorting & Optional GPU Shader Cache:** Cleanup modules are grouped by selected vs. unselected and sorted alphabetically; GPU Shader Cache is now Optional to prevent first-launch shader compilation stutters.
* **🔄 Seamless MSI Upgrade & Smart Shortcut Sync:** Automatically shuts down running elevated `CoreCare.exe` via UIPI-allowed `WM_ENDSESSION`, relaunches after install, updates moved/renamed desktop shortcuts in-place using pure Win32 Shell COM (`IShellLinkW`), and binds icons directly to `CoreCare.exe`.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.1.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.1.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
