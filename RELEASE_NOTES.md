# 🛡️ CoreCare v2.1.2 — VRR / G-Sync & Çift Monitör Titreme Çözümü / Software Rendering & Multi-Monitor Maximize Fix

> **CoreCare v2.1.2**, yüksek Hz / G-Sync (VRR) / QD-OLED ve çoklu monitör kurulumlarında DirectX 9Ex donanım swapchain'inin yol açtığı ekran titremesini tüm pencerelerde yazılım çizimine (`RenderMode.SoftwareOnly`) geçerek kökten çözer ve `WM_GETMINMAXINFO` desteğiyle çerçevesiz tam ekran boyutlandırmasını her monitörün çalışma alanına tam oturtur.

---

## 🇹🇷 Türkçe — v2.1.2 Yenilikleri

* **🖥️ VRR / G-Sync / OLED Ekran Titremesi Kökten Çözüldü (`SoftwareOnly`):**
  * [App.xaml.cs](file:///D:/_Antigravity/CoreCare/src/App.xaml.cs) başlangıcında `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly` etkinleştirildi.
  * WPF'nin DirectX 9 GPU swapchain oluşturması engellendiği için G-Sync pencereli mod, DWM MPO ve DirectFlip tüm ana/modal pencerelerde (`AppDialog`, `DebloatConfirmDialog`, `RemnantIgnoreListWindow` dahil) devre dışı kalır ve yenileme dalgalanması ortadan kalkar.
* **🪟 Çift Monitör Tam Ekran (`WM_GETMINMAXINFO`) Düzeltmesi:**
  * Çerçevesiz `WindowChrome` penceresine Win32 `WM_GETMINMAXINFO` (`MonitorFromWindow` / `GetMonitorInfo`) ve DPI uyumlu `ptMinTrackSize` eklendi.
  * `Maximized` durumda pencere artık aktif monitörün `rcWork` sınırlarına tam oturur; görev çubuğunu örtme, komşu ekrana taşma veya kenar kırpılma oluşmaz.

---

## 🇬🇧 English — Release Highlights

* **🖥️ Root-Cause Fix for High-Hz / G-Sync / VRR / QD-OLED Flicker:** Enabled `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly` in `App.OnStartup`, preventing WPF DirectX 9 GPU swapchain / MPO / DirectFlip triggers across `MainWindow` and all modal dialogs.
* **🪟 Accurate Multi-Monitor Maximized Bounds (`WM_GETMINMAXINFO`):** Added `MonitorFromWindow` / `GetMonitorInfo` handling with DPI-aware `ptMinTrackSize` in `MainWindow.WndProc` so maximized borderless windows stay strictly within the active monitor work area.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v2.1.2_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v2.1.2_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
