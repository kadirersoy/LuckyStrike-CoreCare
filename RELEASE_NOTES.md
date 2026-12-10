# 🛡️ CoreCare v2.1.1 — Çoklu Monitör Yenileme / Titreme Düzeltmesi & Liste Görünümü İyileştirmesi / Multi-Monitor Refresh Fix & Dark ListBox Hotfix

> **CoreCare v2.1.1**, çoklu monitör / VRR (G-SYNC/FreeSync) kurulumlarında sürekli ekran tazelenmesine yol açan şeffaf katman (`AllowsTransparency`) yapısını donanım hızlandırmalı yerel `WindowChrome` mimarisine geçirir ve bakım sırasında modül listesinin arkasında beliren beyaz alan hatasını kalıcı olarak giderir.

---

## 🇹🇷 Türkçe — v2.1.1 Düzeltmeleri

* **🖥️ Çoklu Monitör / Ekran Yenileme & Titreme Düzeltmesi:**
  * Ana penceredeki `AllowsTransparency="True"` (`WS_EX_LAYERED`) katmanı kaldırılarak standart donanım hızlandırmalı `WindowChrome` + yerel Windows 11 DWM yuvarlatılmış köşe (`DwmSetWindowAttribute`) desteğine geçildi.
  * Uygulama açıkken veya arka plan ilerleme/görev monitörü güncellenirken oluşan çoklu ekran yenileme ve titreme sorunları giderildi.
* **🎨 Modül Listesi Beyaz Arka Plan Hatası Giderildi:**
  * Temizlik veya ön analiz çalışırken devre dışı bırakılan `ListBox` kontrollerinin varsayılan Aero2 teması yüzünden beyaz arka plana dönmesini engelleyen global karanlık `ListBox` şablonu (`App.xaml`) eklendi ve bakım sırasında modül listesi kaydırılabilir bırakıldı.

---

## 🇬🇧 English — Hotfix Highlights

* **🖥️ Fixed Multi-Monitor Refresh / VRR Flicker:** Replaced `AllowsTransparency="True"` (`WS_EX_LAYERED`) on `MainWindow` with hardware-accelerated `WindowChrome` and native Windows 11 DWM rounded corners (`DwmSetWindowAttribute`), eliminating display mode/MPO refresh blinks.
* **🎨 Fixed Disabled ListBox White Background Glitch:** Added a global dark-safe `ListBox` `ControlTemplate` in `App.xaml` and kept `StepsListControl` scrollable during execution so module lists never flash white.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v2.1.1_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v2.1.1_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
