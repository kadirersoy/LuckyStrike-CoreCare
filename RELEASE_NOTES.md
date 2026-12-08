# 🛡️ CoreCare v2.1.0 — Tek Pencere Deneyimi & Canlı Görev, Bellek ve GPU Yöneticisi / Unified Single-Window UI & Live Task/Memory/GPU Manager

> **CoreCare v2.1.0**, tüm araçların yalnızca ana pencere içinde gömülü açıldığı eksiksiz **tek pencere mimarisi** ve Standby RAM + GPU Shader Önbellek temizliğini **canlı, sıralanabilir Görev Yöneticisi** ile birleştiren **Bellek Yönetimi & Görev Yöneticisi** sunar.

---

## 🇹🇷 Türkçe — v2.1.0 Yenilikleri

### 🧠 Yeni Özellik: Canlı Görev Yöneticisi + RAM & GPU/VRAM Önbellek Merkezi
* **Dual Donanım Şeridi:** Üst bölümdeki kompakt iki kartta anlık **Sistem RAM & Standby Önbellek** durumu (`🧠 RAM Boşalt`) ve **GPU Adı, VRAM Kullanımı & GPU Yükü** (`🧹 GPU Önbellek`) tek tık temizleme butonlarıyla birlikte gösterilir.
* **Canlı Sıralanabilir İşlem Tablosu:** Açık uygulamalar Windows Görev Yöneticisi tarzında gruplanır (`Ad`, `CPU %`, `Bellek`, `Disk`, `Ağ / I/O`, `GPU %`, `VRAM`). Tüm sütun başlıkları artan/azalan sıralama destekler ve üstünde anlık toplam sistem kullanımını gösterir.
* **Tekli / Çoklu Görev Sonlandırma & Koruma:** Arama kutusu, `⏸ Canlı İzlemesini Duraklat` düğmesi, onay kutuları veya satır sonu `✕` ile güvenli şekilde işlem kapatma; kritik Windows sistem süreçleri ve CoreCare otomatik koruma altındadır.
* **Sıfır Arka Plan Yükü:** Canlı işlem zamanlayıcısı yalnızca `Bellek Yönetimi` sekmesi açıkken çalışır.

### 🪟 Tamamıyla Tek Pencere Mimarisi (Sıfır Açılır Pencere)
* **Tüm Sekmeler Gömülü:** Önceden ayrı açılır pencere olarak açılan `Program Kaldırıcı`, `Windows Arındırma`, `Büyük Dosya Bulucu`, `Sistem Onarım`, `Otomatik Bakım` ve `Kalıntı Önizleme` görünümleri ana CoreCare çerçevesinin içine doğrudan entegre edildi.
* **Tutarlı Görünüm & Canlı Dil Senkronizasyonu:** Çift pencere kenarlığı ve üst üste binen modal akışlar kaldırıldı; `TR / EN` dil değişimi gömülü görünümlerin tamamını anlık günceller.

---

## 🇬🇧 English — Release Highlights

### 🧠 Live Task Manager + RAM & GPU/VRAM Cache Hub
* **Dual Hardware Telemetry Cards:** Side-by-side compact cards display live **Physical RAM / Standby Cache** (`Purge RAM`) and **GPU Name / VRAM Usage / GPU Load** (`GPU Cache` cleaner for DirectX, NVIDIA, AMD, and Intel shader caches).
* **Sortable Live Process Table:** Groups running processes cleanly (`Name`, `CPU`, `Memory`, `Disk`, `Net / I/O`, `GPU`, `VRAM`) with clickable column headers, live system totals, search filtering, pause/resume toggle, and protected single/multi-select `End Task`.

### 🪟 Unified Single-Window Architecture
* **Zero Tool Pop-ups:** `Program Uninstaller`, `Windows Debloat & Startup`, `Large File Finder`, `System Repair`, `Scheduled Maintenance`, and `Remnant Review` now render natively inside the single main window viewport with synchronized live `TR / EN` switching.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v2.1.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v2.1.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
