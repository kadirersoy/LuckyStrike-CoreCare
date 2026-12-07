# 🛡️ CoreCare v1.4.0 — Büyük Dosya Bulucu, Sistem Onarım & Kapsamlı Hata Düzeltmeleri / Large File Finder, System Repair & Major Stability Release

> **CoreCare v1.4.0**, **📂 Büyük Dosya Bulucu** ve **🔧 Sistem Onarım Araçları** (DISM, SFC, Ağ Sıfırlama) ile bakım paketini genişletirken; zamanlama saati, yönetici yetkisiyle yeniden başlatma, pencere sürükleme güvenliği, eski güncelleme temizliği, kalıntı/Winget iptali, **`🎯 Dolu`** modül filtresi ve **🔊/🔇 Ses Aç/Kapa** düğmesi gibi kritik iyileştirmeleri içerir.

---

## 🇹🇷 Türkçe — v1.4.0 Yenilikleri

### ✨ Yeni Özellikler
* **📂 Büyük Dosya Bulucu (`LargeFileFinderWindow`):** Seçili sürücüdeki büyük dosyaları (`100 MB` – `5 GB+`) hızlıca tarar, arama filtresi sunar, `pagefile.sys` / `hiberfil.sys` / `WinSxS` / `System32` gibi kritik sistem dosyalarını korur ve tek tıkla Gezgin'de gösterme veya Geri Dönüşüm Kutusuna taşıma imkanı verir.
* **🔧 Sistem Onarım Araçları (`SystemRepairWindow`):** **`DISM /CheckHealth`**, **`SFC /scannow`**, **`DISM /RestoreHealth`** ve **Ağ / Winsock / IP / DNS Sıfırlama** işlemlerini canlı işlem günlüğü ve **Durdur** desteğiyle çalıştırır.

### ⚡ İyileştirmeler & Hata Düzeltmeleri
* **🎯 Ön Analiz Sonrası Modül Filtresi:** Analiz Et (Dry-Run) sonrasında yalnızca silinebilir verisi bulunan modülleri tek tıkla süzmek için **`🎯 Dolu`** filtresi eklendi.
* **🔊 Kalıcı Ses Aç/Kapa Düğmesi:** Başlık çubuğundan UI bildirim sesleri tek tıkla sessize alınabilir (`settings.ini` içinde saklanır).
* **⏹️ Kalıntı & Winget İptal Desteği + Gürültü Filtresi:** Uzun süren Kalıntı taramaları ve Winget güncellemeleri ana **`Durdur`** düğmesiyle iptal edilebilir; Winget dönen çubuk/animasyon satırları günlükten filtrelenir.
* **⏰ Zamanlanmış Görev Saat Hatası Düzeltildi:** Mevcut görev okunurken 24 saatlik dilimde hatalı `"00"` gösterimi yerine gerçek saat (`"HH"`) okunur.
* **🛡️ Güvenli Yönetici Yükseltme & Sürükleme:** Yönetici olarak yeniden başlatmada `--relaunch` Mutex yarış durumu ve tüm pencerelerde `DragMove()` istisna koruması eklendi; `%LOCALAPPDATA%\CoreCare\Updates` altındaki eski kurulumlar otomatik temizlenir; sürüm notları Markdown işaretlerinden arındırılır.

---

## 🇬🇧 English — Release Highlights

### ✨ New Features
* **📂 Large File Finder:** Scans selected drives for large files (`100 MB` – `5 GB+`) with live search filtering, protection for critical Windows system files (`pagefile.sys`, `hiberfil.sys`, `WinSxS`, `System32`), Explorer reveal, and safe Recycle Bin deletion.
* **🔧 System Repair Tools:** Run **`DISM /CheckHealth`**, **`SFC /scannow`**, **`DISM /RestoreHealth`**, and **Network / Winsock / IP / DNS Reset** with live activity logs and cancellation support.

### ⚡ Improvements & Bug Fixes
* **🎯 Post-Analysis Non-Empty Filter:** Added **`🎯 Non-Empty`** toggle after Dry-Run analysis to inspect only modules with reclaimable data.
* **🔊 Persisted Mute Toggle:** One-click mute/unmute button in the title bar (`settings.ini`).
* **⏹️ Cancellable Remnant Scan & Winget + Noise Filtering:** Both operations now wire into the main **`Stop`** button, with Winget spinner/progress-bar noise suppressed.
* **⏰ Bug Fixes:** Fixed 24-hour formatting (`"HH"`) when inspecting existing scheduled tasks, eliminated admin relaunch single-instance mutex race (`--relaunch`), guarded `DragMove()` across all 7 windows, added automatic cleanup of superseded MSI installers under `%LOCALAPPDATA%\CoreCare\Updates`, stripped raw Markdown in Update Center notes, and completed remaining English tooltips/logs.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.4.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.4.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
