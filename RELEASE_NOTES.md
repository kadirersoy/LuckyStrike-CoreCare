# 🛡️ CoreCare v1.5.0 — Program Kaldırıcı, Doğrudan Kalıcı Silme & Onarım İyileştirmeleri / Program Uninstaller, Direct Cleanup & Repair Enhancements

> **CoreCare v1.5.0**, uygulama kaldırma sonrası geride kalan klasör, kısayol, zamanlı görev, servis ve Registry izlerini derinlemesine tarayıp temizleyen **📦 Program Kaldırıcı** modülünü getirir; temizlik araçlarındaki tüm Geri Dönüşüm Kutusu adımlarını kaldırarak doğrudan kalıcı silmeye geçer ve **Büyük Dosya Bulucu** ile **Sistem Onarım Araçları** için kritik hata düzeltmeleri ve kullanıcı deneyimi iyileştirmeleri içerir.

---

## 🇹🇷 Türkçe — v1.5.0 Yenilikleri

### ✨ Yeni Özellik
* **📦 Program Kaldırıcı (`UninstallerWindow` & `ProgramUninstallerEngine`):**
  * Kurulu programları (`HKLM64`, `HKLM32`, `HKCU`) boyut, sürüm, mimari/MSI bilgisi ve kurulum tarihiyle listeler; ad, boyut veya tarihe göre sıralar ve isteğe bağlı kaldırma öncesi Sistem Geri Yükleme Noktası oluşturur.
  * Programın kendi kaldırıcısını çalıştırdıktan sonra (veya doğrudan `🔍` ile) kurulum klasörü, `AppData` / `ProgramData` / `Temp`, `Belgeler / Saved Games` (uyarılı), Masaüstü & Başlat Menüsü kısayolları, `Uninstall` / `Software` / `Run` / `MuiCache` Registry kayıtları ve programa bağlı servis / zamanlı görevleri tarar.
  * Silinen Registry öğeleri otomatik `.reg` olarak yedeklenir; dosya ve klasörler doğrudan kalıcı silinir.

### ⚡ İyileştirmeler & Doğrudan Kalıcı Silme
* **🗑️ Her Yerde Doğrudan Kalıcı Silme:** Hem **Kalıntı Temizleyici** hem **Büyük Dosya Bulucu** üzerinden Geri Dönüşüm Kutusuna taşıma kaldırıldı; onay sonrası doğrudan disk alanı açılır.
* **📂 Büyük Dosya Bulucu Çoklu Seçim & Sıralama:** Checkbox ile çoklu seçim + toplu kalıcı silme, `En Büyük` / `En Eski` sıralaması ve silme sonrası anlık sürücü boş alan yenilemesi eklendi.
* **📋 Sistem Onarım Araçları Geliştirmeleri:** Günlük başlığına **Panoya Kopyala (`📋`)** butonu, SFC onaramazsa **DISM `/RestoreHealth` + SFC tekrarı** ipucu ve Ağ Sıfırlama sonrası **Şimdi Yeniden Başlat** önerisi eklendi.

### 🐛 Hata Düzeltmeleri
* **OEM Konsol Karakter Düzeltmesi:** `SystemRepairWindow` içinde `DISM`, `netsh` ve `ipconfig` çıktıları sistem OEM kod sayfasıyla (`CP857` vb.) okunarak Türkçe karakter bozulması giderildi.
* **Alt Klasör Hatasında Dosya Atlama Düzeltmesi:** `LargeFileFinderWindow` taramasında erişim engeli olan alt klasörler artık ana dizindeki okunabilir dosyaların taranmasını engellemiyor.
* **Canlı Güncelleme Merkezi Dili:** Güncelleme Merkezi açıkken `TR / EN` dili değiştirildiğinde açık pencere anlık yeni dille yenileniyor.

---

## 🇬🇧 English — Release Highlights

### ✨ New Feature
* **📦 Program Uninstaller:** Lists installed apps (`HKLM64`/`HKLM32`/`HKCU`) with search, sorting, folder inspect, optional pre-uninstall System Restore Point, built-in uninstaller runner (including MSI `/I` → `/X` normalization and child-wrapper tracking), and targeted deep scanning for leftover folders, shortcuts, tasks, services, and Registry keys with automatic `.reg` backups.

### ⚡ Improvements & Fixes
* **🗑️ Direct Permanent Deletion:** Removed Recycle Bin intermediate moves across both Remnant Cleaner and Large File Finder so cleanup immediately reclaims disk space.
* **📂 Large File Finder Batch Delete & Sorting:** Added checkboxes for multi-file deletion, `Largest First` / `Oldest First` sorting, live drive free-space refresh after deletion, and isolated directory/file enumeration error handling.
* **🔧 System Repair Enhancements:** Fixed non-Unicode console OEM codepage decoding for `DISM` / `netsh` / `ipconfig`, added a **Copy Log (`📋`)** button, smart `DISM /RestoreHealth` tip on SFC failures, and one-click restart prompt after Network Reset.
* **🌐 Live Update Center Localization:** Toggling `TR / EN` immediately refreshes an open Update Center window.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.5.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.5.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
