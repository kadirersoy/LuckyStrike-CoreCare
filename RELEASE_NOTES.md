# 🛡️ CoreCare v1.3.0 — Yerinde Güncelleme, Modern Günlük & Kullanıcı Deneyimi Güncellemesi

> **CoreCare v1.3.0** ile sıfır uyarılı **Yerinde (In-Place) MSI Güncelleme Merkezi**, kart tabanlı modern **İşlem Günlüğü**, yumuşak **UI bildirim sesleri**, sadeleştirilmiş **Tercihe Bağlı** modüller, **Başlangıç Öğesi Kalıcı Kaldırma (`🗑️ Kaldır`)**, yeni motto **"Sıfırdan daha temiz, daha hızlı."** ve kararlılık/güvenlik iyileştirmeleri yayınlandı.

---

## 🇹🇷 Türkçe — v1.3.0 Yenilikleri

### ✨ Yeni Özellikler & Kullanıcı Deneyimi
* **🚀 Sürüm & Sıfır Uyarılı Yerinde Güncelleme Merkezi:** Sağ alt köşedeki (`v1.3.0 • Powered by LuckyStrike`) etkileşimli sürüm göstergesi GitHub Releases üzerinden akıllı sürüm kontrolü yapar. Tıklandığında sürüm notlarını gösterir, yeni sürümde MSI kurulumunu `MSIRMSHUTDOWN=1 /qb!` ile açık uygulama uyarısı çıkarmadan otomatik indirip kurar ve uygulamayı güncel sürümle yeniden başlatır.
* **📋 Modern İşlem Günlüğü Kart Akışı:** Sağdaki siyah CMD görünümlü terminal yerine durum ikonlu (`ℹ`, `✓`, `⚠`, `✕`), sadeleştirilmiş ve saat damgalı modern kart günlüğüne geçildi.
* **🎵 Yumuşak Modern UI Ses Efektleri:** İşlem tamamlanma ve uyarı tonları sert "dıt" sesi yerine yumuşak, kulak dostu harmonik akor ve cam damlası sesleriyle yenilendi.
* **🎛️ Sadeleştirilmiş Modül Rozetleri:** `DISM Bileşen Deposu` ve `Eski Windows Sürüm Kalıntıları` **`◐ Tercihe Bağlı`** sınıfına alındı; sarı alt uyarılar kaldırılarak tek satır sade açıklamaya indirgendi.
* **🗑️ Başlangıç Öğesini Kalıcı Kaldırma:** **Windows Arındırma -> ⚡ Başlangıç** sekmesinde devre dışı bırakmaya ek olarak ilgili Kayıt Defteri (`Run` / `StartupApproved`), Başlangıç klasörü veya Zamanlanmış Görev kaydını kalıcı olarak silen **`🗑️ Kaldır`** butonu eklendi.
* **📦 Sadeleştirilmiş Uygulamalar Araç Çubuğu:** Filtreler `Kaldır` · `Yükle` · `Tümü`, ardından `Seçimi Kaldır` ve `🔄 Yenile` olarak düzenlendi.
* **✨ Yeni İkonik Başlık Sloganı:** Üst başlık **"Sıfırdan daha temiz, daha hızlı."** (*"Cleaner than new, faster than ever."*) mottosuyla güncellendi.
* **🔒 Tek Örnek (Single-Instance) & Otomatik Bakım Ön Doldurma:** İkinci açılışta mevcut pencere öne getirilir (`--silent` zamanlanmış görevleri etkilemez); **Otomatik Bakım** penceresi mevcut görev ayarlarını XML'den okuyup otomatik doldurur.

### 🐛 Hata Düzeltmeleri & Antivirüs Uyumluluğu
* **🌐 Evrensel SID `icacls` Uyumluluğu:** Defender geçmişi sıfırlamasında Türkçe Windows dahil tüm dillerde çalışan `*S-1-5-32-544:F` SID kullanımına geçildi.
* **🛡️ Antivirüs Dostu Çalıştırma:** `-ExecutionPolicy Bypass` ve `WScript.Shell` bağımlılıkları tamamen kaldırıldı (`ShortcutSyncService.ReadShortcutTarget` kullanıldı).
* **💾 Dinamik Sistem Sürücüsü & 5 MB Log Rotasyonu:** Sabit `C:\` yolları dinamik sistem sürücüsüyle değiştirildi; `CoreCare_Log.txt` 5 MB sınırında `CoreCare_Log.old.txt` olarak döndürülür.
* **🌍 Tam TR / EN Yerelleştirme & Çift `"v"` Düzeltmesi:** Eksik tüm İngilizce çeviriler ve sürüm rozetindeki `vv` hatası giderildi.

---

## 🇬🇧 English — Release Highlights

* **🚀 Zero-Prompt In-Place MSI Updater & Footer Pill:** Interactive bottom-right version indicator (`v1.3.0 • Powered by LuckyStrike`) checks GitHub Releases, displays release notes, and upgrades MSI installs silently (`MSIRMSHUTDOWN=1 /qb!` + `LIMITUI=1` + automatic clean exit/relaunch) without "Files in Use" prompts.
* **📋 Modern Activity Log Card Feed:** Replaced raw terminal text with clean status cards (`ℹ`, `✓`, `⚠`, `✕`) and timestamps.
* **🎵 Soft Percussive UI Chimes:** Replaced harsh beeps with gentle 44.1 kHz harmonic chime and glass droplet sounds.
* **🎛️ Streamlined Optional Modules & Startup Removal:** Unified `DISM` and `Previous Windows` into `Optional` with concise single descriptions; added permanent `🗑️ Remove` for Startup items (`Run` / Startup folder / Scheduled Tasks); streamlined Apps toolbar (`Remove`, `Install`, `All`, `Clear Selection`, `🔄 Refresh`).
* **🔒 Single-Instance, Task Prefill & Bug Fixes:** Added UIPI-safe single-instance activation, Task Scheduler XML prefill, `*S-1-5-32-544:F` ACL fix, removal of `-ExecutionPolicy Bypass` & `WScript.Shell`, 5 MB log rotation, full EN/TR parity, and dynamic system drive paths.

---

## 📦 İndirme Dosyaları / Release Assets
* **`CoreCare_v1.3.0_Setup.msi`** — 64-bit Windows Kurulum Paketi (`C:\Program Files\CoreCare`)
* **`CoreCare_v1.3.0_Portable.exe`** — Tek Dosya Taşınabilir Sürüm (Kurulum Gerektirmez)
