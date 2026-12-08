# 🛡️ CoreCare v2.0.0 — Yeni Monokrom Kenar Çubuğu Arayüzü & Geri Yükleme Noktası Yöneticisi / Unified Sidebar UI & Restore Point Manager

> **CoreCare v2.0.0**, gökkuşağı renk karmaşasını ortadan kaldıran koyu arduvaz + camgöbeği (`#00D2FF`) kenar çubuğu mimarisi, sabit 2 satırlı standart modül kartları, başlık çubuğunda net **`⏻ Güç`** menüsü ve bilgisayardaki mevcut Windows Geri Yükleme Noktalarını listeleyip tek tıkla **geri döndürebilen / silebilen** tam **Sistem Geri Yükleme Noktası Yöneticisi** ile uygulamayı tamamen baştan tasarlar.

---

## 🇹🇷 Türkçe — v2.0.0 Yenilikleri

### 🎨 Arayüz Yeniden Tasarımı
* **📐 Tek Tip Sol Navigasyon Menüsü:**
  * **Ana Bakım:** `Sistem Temizliği` → `Bellek Yönetimi` → `Kalıntı Tarayıcı` → `Uygulama Güncelleme` → `Program Kaldırıcı`
  * **Sistem Araçları:** `Windows Arındırma`, `Büyük Dosya Bulucu`, `Sistem Onarım`, `Otomatik Bakım`, `Geri Yükleme Noktaları`
* **🎯 Sadeleştirilmiş Aksiyonda Yalnızca 2 Net Buton:** `Sistem Temizliği` altında **`🔍 Ön Analiz`** ve **`▶ Bakımı Başlat`** butonları; anlaşılır **`Tümünü Seç` / `Seçimi Temizle` / `Varsayılan Seçim`** kontrolleri.
* **🃏 Sabit 2 Satır Standart Kartlar:** Tüm modül kartları tek tip yüksekliğe sabitlendi; ek notlar başlık yanındaki **`ⓘ`** ipucuna taşındı ve sağdaki **`Önerilen` / `İsteğe Bağlı`** etiketleri sabit `92px` genişlikte hizalandı.
* **⏻ Başlık Çubuğunda Güç Menüsü & Uygulama İçi Görünümler:** *Yeniden Başlat* ve *Kapat* araçlardan ayrılıp üst başlıkta **`⏻ Güç`** menüsüne alındı; Standby RAM, Kalıntı Tarayıcı, Winget ve Geri Yükleme Noktaları doğrudan ana pencere içine gömüldü.

### 🛡️ Yeni Özellik: Sistem Geri Yükleme Noktası Yöneticisi
* **Tam Yaşam Döngüsü:** Bilgisayardaki tüm mevcut Windows Geri Yükleme Noktalarını (WMI `root\default:SystemRestore` üzerinden sıra numarası, açıklama, tür ve tarihle) listeler.
* **Oluştur / Geri Yükle / Sil:** Özel açıklamayla yeni geri yükleme noktası oluşturma, seçilen noktaya doğrudan geri yükleme (`SystemRestore.Restore`) başlatma veya eski noktaları native `srclient.dll` (`SRRemoveRestorePoint`) ile kalıcı silme desteği sunar.

---

## 🇬🇧 English — Release Highlights

### 🎨 Unified Desktop UI Redesign
* **📐 Monochrome Sidebar Navigation:** Eliminates multi-colored top buttons in favor of an obsidian-slate sidebar with a single `#00D2FF` active indicator bar (`System Cleanup`, `Memory Manager`, `Remnant Scanner`, `App Updates`, `Uninstaller` + `System Tools`).
* **🎯 Focused Cleanup Workspace:** Clean 2-button header (`Dry-Run` & `Start Maintenance`), clear selection controls (`Select All`, `Clear Selection`, `Default Selection`), uniform 2-line module cards with `ⓘ` detail tooltips, and aligned `92px` category badges.
* **⏻ Title-Bar Power Menu & Inline Views:** Restart and Shut Down live cleanly in the header `Power` menu, while Memory Manager (live physical/standby metrics), Remnant Scanner, Winget Updates, and Restore Points run natively inside the main shell.

### 🛡️ System Restore Point Manager
* **Inspect, Create, Roll Back & Delete:** Queries existing Windows Restore Points via WMI, creates named checkpoints, initiates rollbacks cleanly, and deletes unneeded restore points via native `srclient.dll` (`SRRemoveRestorePoint`).

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v2.0.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v2.0.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
