# 🛡️ CoreCare v2.2.0 — Başlangıç Yöneticisi, Gelişmiş Tarayıcı & Klasör Temizliği / Dedicated Startup Manager, Browser Cleaner & Largest Folders Analyzer

> **CoreCare v2.2.0**, `Başlangıç Yöneticisi`'ni ana kenar çubuğuna bağımsız bir ekran olarak taşır, açık tarayıcı tespiti ve tek tıkla kapatma özellikli **Gelişmiş Tarayıcı Önbellek Temizleyici**'yi ekler, `Büyük Dosya Bulucu`'yu **En Büyük Klasörler Analizi** ile güçlendirir ve koyu tema açılır listeler, opak diyaloglar ve çevrimdışı mod desteğiyle tüm arayüzü cilalar.

---

## 🇹🇷 Türkçe — v2.2.0 Yenilikleri

* **⚡ Bağımsız Başlangıç Yöneticisi (Sol Ana Menüde):**
  * `Windows Arındırma` altından çıkarılarak sol kenar çubuğunda (`SİSTEM ARAÇLARI`) doğrudan erişilebilir hale getirildi.
  * **Yeni Başlangıç Ekle (`HKCU` / `HKLM`)**, durum/arama filtreleri, **Kayıt Defteri'nde (Regedit) Aç**, dosya konumu açma ve Görev Yöneticisi (`StartupApproved`) senkronizasyonu eklendi.
* **🌐 Gelişmiş Tarayıcı Önbellek Temizleyici (`Sistem Temizliği → Tarayıcı Temizliği`):**
  * Chrome, Edge, Brave, Opera, Opera GX (`Cache\Cache_Data`, `Code Cache`, `GPUCache`, `System Cache`), Vivaldi, Arc, Yandex, Firefox, Zen, Floorp, LibreWolf, Waterfox ve WebView2 için tek tek tarayıcı listeleme.
  * Açık tarayıcı tespiti + **Açık Tarayıcıları Kapat & Temizle** seçeneği; kayıtlı şifreler, yer imleri ve eklentiler tamamen korunur.
* **📁 En Büyük Klasörler Analizi (`Büyük Dosya & Klasör Bulucu`):**
  * Tek sürücü taramasında hem büyük dosyalar hem de 50 MB üzeri en büyük 150 klasör oransal doluluk çubuğuyla listelenir; sistem klasörleri koruma altındadır.
* **🎨 Arayüz, Hata Düzeltmeleri & Çevrimdışı Mod:**
  * Tüm `ComboBox` açılır listeleri global koyu temaya alındı; modal pencereler (`AppDialog`, `DebloatConfirmDialog`, `RemnantIgnoreListWindow`) şeffaflık yerine opak `WindowChrome` + DWM yuvarlatılmış köşeye geçirildi.
  * Standart temizlikte açık Gezgin pencerelerini kapatan `Küçük Resim ve Simge Ön Belleği` adımı **İsteğe Bağlı** (varsayılan kapalı) yapıldı.
  * Başlık çubuğuna **☁️ / 🔒 Çevrimdışı Mod** anahtarı ve `Sistem Temizliği` ekranına tek satırlık **Bakım Geçmişi Özeti** eklendi.
  * Görev Yöneticisi `Diğer I/O` sütun etiketi/ipucu ve İngilizce dil tutarlılığı iyileştirildi.

---

## 🇬🇧 English — Release Highlights

* **⚡ Dedicated Startup Manager (Top-Level Sidebar Tab):** Promoted out of Windows Debloat into `SYSTEM TOOLS` with **Add Startup Entry (`HKCU`/`HKLM`)**, search/state filters, **Open in Regedit**, Open Folder, and Task Manager sync.
* **🌐 Granular Browser Cleaner (`System Cleanup → Browser Cleaner`):** Detects Chrome, Edge, Brave, Opera, Opera GX, Vivaldi, Arc, Yandex, Firefox, Zen, Floorp, LibreWolf, Waterfox, and WebView2 with running-process badges, 1-click **Close Open Browsers & Clean**, and optional History/Cookie toggles while always protecting passwords and bookmarks.
* **📁 Largest Folders Analyzer:** Added a **Largest Folders** view inside `Large File & Folder Finder` to rank the top 150 folders (>50 MB) in a single drive scan with system folder protection.
* **🎨 UI Polish, Bug Fixes & Strict Offline Mode:** Global dark `ComboBox` styling, opaque `WindowChrome` + DWM rounded corners on all modal dialogs, optional `Thumbnail & Icon Cache` (no unexpected Explorer restarts during default cleanup), **Offline Mode** title-bar toggle, Maintenance History summary, and full EN localization coverage.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v2.2.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v2.2.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
