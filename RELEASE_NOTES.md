# 🛡️ CoreCare v1.3.1 — Tam Katılımsız Yerinde Güncelleme İyileştirmesi / Zero-Prompt Passive In-Place Update

> **CoreCare v1.3.1**, `v1.3.0` ile gelen tüm yeniliklere (kart tabanlı **İşlem Günlüğü**, yumuşak **UI bildirim sesleri**, sadeleştirilmiş **Tercihe Bağlı** modüller, **Başlangıç kalıcı kaldırma**, yeni motto **"Sıfırdan daha temiz, daha hızlı."**) ek olarak yerinde MSI güncellemelerde hiçbir "uygulama açık" iletişim kutusu çıkmaması için **`/passive MSIRMSHUTDOWN=1`** yükseltme akışını sertleştirir.

---

## 🇹🇷 Türkçe — v1.3.1 Yenilikleri
* **🚀 Tam Katılımsız Yerinde Yükseltme (`/passive`):** Güncelleme Merkezinden **"İndir ve Güncelle"** başlatıldığında CoreCare kendini temiz şekilde kapatır ve MSI yükseltmesini `/passive /norestart MSIRMSHUTDOWN=1` ile hiçbir kullanıcı onayı istemeden otomatik tamamlayıp güncel sürümü yeniden başlatır.

## 🇬🇧 English — Release Highlights
* **🚀 Zero-Prompt Passive In-Place Upgrade:** Clicking **"Download & Update"** now cleanly exits CoreCare and runs `msiexec` with `/passive /norestart MSIRMSHUTDOWN=1` so upgrades finish smoothly without interactive "Files in Use" dialogs before relaunching the updated version.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.3.1_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.3.1_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
