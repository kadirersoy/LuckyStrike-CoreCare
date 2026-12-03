# 🛡️ CoreCare v1.0.0 — İlk Kararlı Sürüm / Initial Stable Release

> **CoreCare**, **CorePulse** donanım izleme merkezinin kardeş sistem bakım, temizlik ve Windows arındırma (Debloat) uygulaması olarak sıfırdan **v1.0.0** sürümüyle yayınlandı. (*Powered by LuckyStrike*)

---

## 🇹🇷 Türkçe — Öne Çıkan Yenilikler

### 🚀 Sistem Bakımı & Saf Standby RAM Boşaltma
* **🧠 Saf Standby RAM Boşaltıcı:** Yalnızca Windows Standby (`MemoryPurgeStandbyList`) önbelleğini temizler; çalışan oyun ve uygulamaların aktif RAM'ine (`Working Set`) ve `pagefile.sys`'e kesinlikle dokunmaz. Hem 1. temizlik modülü hem de üst barda tek tık **`🧠 RAM Boşalt`** butonu olarak erişilebilir.
* **🧹 18 Akıllı Temizlik Modülü:**
  * **15 Önerilen Rutin Modül (`✓ Önerilir`):** Standby RAM, Temp klasörleri, Windows Update (aktif servis kontrollü), Teslim İyileştirme, tüm disklerin Geri Dönüşüm Kutuları, Hata Raporları (`MEMORY.DMP`, `Minidump`, `CrashDumps`, `WER`), DirectX & GPU Shader önbellekleri (`NVIDIA DXCache / ota-artifacts`, AMD, Intel), Tarayıcı & WebView2 önbellekleri (şifreler korunur), Küçük Resim & Simge önbelleği, Dosya Gezgini & `Win+R` geçmişi, **Windows Arama Geçmişi (`WordWheelQuery` & `SearchHost`)**, Hızlı yerel `.NET` Olay Günlükleri, Defender geçmişi, DNS ve ARP/NetBIOS önbellekleri.
  * **3 İsteğe Bağlı / Derin Bakım (`◐ Tercihe Bağlı` & `⚠ Dikkat`):** Windows Prefetch, DISM WinSxS temizliği ve Eski Windows Sürüm Kalıntıları (`Windows.old`, `$Windows.~BT`, `$GetCurrent`).
* **💾 Kalıcı Seçim Hafızası:** Özelleştirdiğiniz modül seçimleri kapatıp açınca otomatik hatırlanır; tek tıkla `Varsayılan` önerilenlere dönülebilir.
* **📦 Winget Uygulama Güncelleyici:** Kurulu yazılımları canlı konsol üzerinden toplu günceller.

### ✨ Windows Arındırma (Çift Yönlü Debloat)
* **47 Modern Windows 10/11 (24H2/25H2 uyumlu) Sistem Ayarı:** Telemetri, AI özellikleri (Copilot, Recall, Click to Do), Başlat & Arama gizliliği (Web/Store/Microsoft & İş-Okul bulut aramaları, Cihaz Arama Geçmişi, Başlat uygulama takibi), Görev Çubuğu & Gezgin (Son açılan dosya takibi dahil), Oyun & Performans ve Güncelleme ayarları.
* **Canlı Durum Tespiti & Tek Tıkla Geri Alma (`↺`):** Her ayar için canlı 🟢 / 🟡 / 🔴 durum göstergesi, otomatik `.reg` yedeği ve isteğe bağlı Sistem Geri Yükleme Noktası oluşturma.
* **Uygulama Yönetimi:** Gereksiz ön yüklü uygulamaları güvenli kaldırma ve istenirse tek tıkla yeniden yükleme.

### 🧹 Akıllı Kalıntı Temizleyici & Hariç Tutulanlar
* **Tam Sistem Envanteri Kalkanı:** Kurulu programlar, Steam & Epic kütüphaneleri, tüm disklerdeki taşınabilir (portable) uygulamalar ve kısayolları tarayarak aktif yazılımların yanlışlıkla silinmesini önler.
* **Güvenli Önizleme & Otomatik Registry Yedeği:** Klasör, Cache, Belge (`⚠ Save / Ayar İçerebilir` uyarılı) ve Registry kalıntılarını onaylı temizler; silinen tüm Registry kayıtlarını otomatik `.reg` dosyasına yedekler.
* **🚫 Hariç Tutulanlar (Ignore List) & 🔄 Yeniden Tara:** İstediğiniz öğeleri kalıcı olarak tarama dışı bırakabilir, ayrı yönetim penceresinden seçerek listeden çıkarabilir ve pencereyi kapatmadan yerinde yeniden tarama yapabilirsiniz.

---

## 🇬🇧 English — Release Highlights

* **Pure Standby RAM Cleaner:** Flushes only Windows Standby cache (`MemoryPurgeStandbyList`) without touching active working sets or paging apps to `pagefile.sys`. Available both as Cleanup Step #1 and a standalone top-bar button.
* **18-Module Cleanup Suite & Persistent Preferences:** Includes CrashDumps, NVIDIA `ota-artifacts` & `PerDriverVersion\DXCache`, Windows Search History (`WordWheelQuery` & `SearchHost`), browser & WebView2 caches, multi-drive Recycle Bin, native `.NET` Event Logs, and optional Prefetch / DISM / `Windows.old` maintenance.
* **Reversible Windows Debloat (47 Modern Tweaks):** Live tri-state detection, automatic `.reg` backups, optional System Restore Point, one-click undo (`↺`), and preinstalled app manager.
* **Smart Remnant Cleaner:** Full active inventory protection (installed programs, Steam/Epic libraries, portable apps, shortcuts), automatic `.reg` backups, persistent **Ignore List** manager, and in-place **Rescan**.
* **Native 64-bit MSI Installer & Zero-Dependency Portable EXE:** Installs cleanly into `C:\Program Files\CoreCare` with standard non-advertised shortcuts, or runs anywhere as a single `~2.2 MB` standalone binary.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.0.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.0.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
