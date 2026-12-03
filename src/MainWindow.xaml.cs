using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class MainWindow : Window
    {
        private readonly CleanUpEngine _engine;
        private CancellationTokenSource _cts;
        private bool _isBusy = false;
        public ObservableCollection<CleanStepItem> Steps { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _engine = new CleanUpEngine();

            InitializeSteps();
            bool loadedSavedPrefs = _engine.LoadStepPreferences(Steps);
            StepsListControl.ItemsSource = Steps;

            CheckAdminPrivileges();
            WireEngineCallbacks();
            UpdateSelectedStepsCount();

            AppendConsoleLine("CoreCare hazır.");
            if (loadedSavedPrefs)
            {
                AppendConsoleLine(string.Format("{0} temizlik modülü yüklendi (son kayıtlı tercihleriniz geri yüklendi: {1}/{0} seçili).\n",
                    Steps.Count, Steps.Count(s => s.IsSelected)));
            }
            else
            {
                AppendConsoleLine(string.Format("{0} temizlik modülü yüklendi ({1} varsayılan önerilen seçili). İşlem başlatabilir veya araçları açabilirsiniz.\n",
                    Steps.Count, Steps.Count(s => s.IsDefaultSelected)));
            }
        }

        private void InitializeSteps()
        {
            Steps = new ObservableCollection<CleanStepItem>
            {
                // --- ÖNERİLEN RUTİN BAKIM (Varsayılan Seçili: 1 - 14) ---
                new CleanStepItem
                {
                    Id = 1, Key = "StandbyRam",
                    Title = "RAM Standby Önbelleğini Boşalt",
                    Description = @"Yalnızca beklemedeki (Standby) RAM önbelleğini temizler; aktif uygulamalara dokunmaz",
                    DetailedTooltip = "Yalnızca Windows Standby (önbelleğe alınmış, işi bitmiş) RAM listesini serbest bırakır.\nÇalışan oyun/uygulamaların aktif çalışma kümelerine (Working Set) ve pagefile'a kesinlikle dokunmaz; anlık takılma veya gereksiz disk yazımı oluşturmaz.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 2, Key = "TempFolders",
                    Title = "Windows ve Kullanıcı Temp Klasörleri",
                    Description = @"C:\Windows\Temp ve %temp% geçici kurulum/çalışma dosyaları",
                    DetailedTooltip = "Programların ve Windows'un geride bıraktığı geçici kurulum ve çalışma dosyalarını temizler.\nAktif kullanılan kilitli dosyalar güvenle atlanır.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 3, Key = "WindowsUpdate",
                    Title = "Windows Update Ön Bellek Dosyaları",
                    Description = @"SoftwareDistribution\Download (aktif servisler kontrollü yenilenir)",
                    DetailedTooltip = "Kurulmuş eski Windows güncellemelerinin indirme önbelleğini temizler.\nYalnızca aktif olan güncelleme servisleri geçici durdurulup işlem sonunda tekrar açılır.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 4, Key = "DeliveryOpt",
                    Title = "Teslim İyileştirme (Delivery Opt.)",
                    Description = @"Windows Update P2P indirme önbelleği",
                    DetailedTooltip = "Windows Update ve Microsoft Store'un P2P teslim önbelleğinde biriken büyük paketleri temizler.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 5, Key = "RecycleBin",
                    Title = "Tüm Disklerdeki Geri Dönüşüm Kutuları",
                    Description = @"Tüm bağlı sürücülerdeki silinmiş çöp kutusu verileri",
                    DetailedTooltip = "Sistemdeki tüm sabit ve çıkarılabilir sürücülerin Geri Dönüşüm Kutularını kalıcı olarak boşaltır.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 6, Key = "ErrorReports",
                    Title = "Hata Raporları & Bellek Dökümleri",
                    Description = @"MEMORY.DMP, Minidump, CrashDumps ve WER hata günlükleri",
                    DetailedTooltip = "Eski uygulama çökmeleri ve mavi ekranlardan kalan büyük bellek dökümlerini (CrashDumps, Minidump, WER) temizler.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 7, Key = "GpuShaderCache",
                    Title = "DirectX ve GPU Shader Ön Belleği",
                    Description = @"NVIDIA (DXCache/ota-artifacts), AMD, Intel ve DirectX önbellekleri",
                    DetailedTooltip = "Eski GPU sürücü indirme paketleri (NVIDIA ota-artifacts) ve DirectX/Shader önbelleklerini temizler.\nNVIDIA UpdateFramework çekirdek yapılandırmasına dokunulmaz.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 8, Key = "BrowserCaches",
                    Title = "Web Tarayıcı Önbellekleri",
                    Description = @"Chrome, Edge, Brave, Firefox, Opera, WebView2 (Şifreler korunur)",
                    DetailedTooltip = "Tarayıcıların yalnızca geçici web ve medya önbelleklerini siler.\nKayıtlı şifreler, yer imleri, eklentiler ve oturumlar kesinlikle korunur.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 9, Key = "ThumbIconCache",
                    Title = "Küçük Resim ve Simge Ön Belleği",
                    Description = @"IconCache ve thumbcache dosyalarını yeniler (Explorer kısa süre tazelenir)",
                    DetailedTooltip = "Bozuk veya şişmiş küçük resim ve uygulama simgesi önbelleklerini sıfırlar.\nDosya kilitlerini açmak için Windows Gezgini birkaç saniyeliğine yenilenir.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 10, Key = "ExplorerMru",
                    Title = "Dosya Gezgini Geçmişi & Çalıştır MRU",
                    Description = @"Hızlı Erişim son kullanılan kısayolları ve Win+R geçmişini temizler",
                    DetailedTooltip = "Son açılan dosya kısayollarını (Recent) ve Çalıştır (Win+R) komut geçmişini temizler.\nGerçek dosyalarınıza kesinlikle dokunulmaz.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 11, Key = "SearchHistory",
                    Title = "Windows Arama Geçmişi (Başlat & Gezgin)",
                    Description = @"Cihaz arama geçmişini, Başlat arama önbelleğini ve Gezgin arama kayıtlarını siler",
                    DetailedTooltip = "Dosya Gezgini arama/adres geçmişi (WordWheelQuery, TypedPaths) ile Başlat/Görev Çubuğu cihaz arama geçmişi kayıtlarını temizler.\nUygulama ve Ayarlar arama dizinlerine (AppsIndex/settings.db) dokunmaz.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 12, Key = "EventLogs",
                    Title = "Windows Olay Günlükleri (Hızlı Motor)",
                    Description = @"Sistem, uygulama ve güvenlik olay günlükleri (.NET API)",
                    DetailedTooltip = "Windows Olay Görüntüleyicisi (Event Viewer) altında biriken eski kayıtları hızlı yerel .NET motoruyla temizler.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 13, Key = "DefenderHistory",
                    Title = "Windows Defender Tarama Geçmişi",
                    Description = @"Eski algılama ve tarama geçmişi kayıtlarını temizler",
                    DetailedTooltip = "Windows Güvenliği altında biriken eski tarama sonuçlarını ve tehdit geçmişi kayıtlarını temizler.\nGerçek zamanlı korumayı etkilemez.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 14, Key = "DnsCache",
                    Title = "DNS Ön Belleği (DNS Cache)",
                    Description = @"Eski alan adı çözümleme kayıtları temizlenir",
                    DetailedTooltip = "Windows DNS çözümleyici önbelleğini sıfırlayarak güncel alan adı çözümlemesi sağlar.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 15, Key = "ArpNetCache",
                    Title = "ARP Tablosu ve Ağ Ön Belleği",
                    Description = @"Adres çözümleme tablosu ve NetBIOS ön belleğini tazeler",
                    DetailedTooltip = "Yerel ağ ARP ve NetBIOS ad önbelleğini tazeleyerek eski ağ eşleşmelerini temizler.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },

                // --- TERCİHE BAĞLI & DİKKAT (Varsayılan Kapalı: 16 - 18) ---
                new CleanStepItem
                {
                    Id = 16, Key = "Prefetch",
                    Title = "Windows Prefetch Ön Belleği",
                    Description = @"C:\Windows\Prefetch uygulama başlatma önbelleğini temizler",
                    WarningNote = "Silinince sık kullanılan uygulamaların ilk açılışı geçici olarak yavaşlayabilir.",
                    DetailedTooltip = "TERCİHE BAĞLI: Windows, uygulamaları daha hızlı başlatmak için Prefetch önbelleği tutar.\nTemizlendiğinde Windows önbelleği yeniden oluştururken birkaç açılışta geçici yavaşlama olabilir.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 17, Key = "DismWinSxS",
                    Title = "DISM Bileşen Deposu Temizliği (WinSxS)",
                    Description = @"Eski Windows güncelleme ve bileşen kopyalarını sıkıştırıp temizler",
                    WarningNote = "⚠ 2–5 dk sürebilir; eski Windows güncellemelerini kaldırma dosyalarını kalıcı siler (ayda bir önerilir).",
                    DetailedTooltip = "DİKKAT (DERİN BAKIM): DISM /StartComponentCleanup çalıştırır.\nSistem hızına göre 2–5 dakika sürebilir ve eski Windows güncellemelerini geri alma paketlerini kalıcı olarak kaldırır. Ayda bir kez önerilir.",
                    Recommendation = StepRecommendation.Caution,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 18, Key = "WindowsOld",
                    Title = "Eski Windows Sürüm Kalıntıları",
                    Description = @"C:\Windows.old, $Windows.~BT, $Windows.~WS ve $GetCurrent klasörleri",
                    WarningNote = "⚠ Silinirse önceki Windows sürümüne geri dönme (Rollback) seçeneği kalıcı olarak kaldırılır.",
                    DetailedTooltip = "DİKKAT: Büyük Windows yükseltmesi sonrası kalan Windows.old klasörünü temizleyerek 15–25 GB alan kazandırır.\nAncak silindikten sonra önceki Windows sürümüne geri dönemezsiniz; güncel sisteminiz sorunsuzsa seçin.",
                    Recommendation = StepRecommendation.Caution,
                    IsSelected = false, IsDefaultSelected = false
                }
            };
        }

        private void CheckAdminPrivileges()
        {
            bool isAdmin = CleanUpEngine.IsAdministrator();
            if (isAdmin)
            {
                TxtAdminStatus.Text = "Yönetici";
                TxtAdminStatus.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                TxtAdminIcon.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                AdminBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 0, 230, 118));
                AdminBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                BtnRelaunchAdmin.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtAdminStatus.Text = "Normal Yetki";
                TxtAdminStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                TxtAdminIcon.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                AdminBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 255, 171, 0));
                AdminBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                BtnRelaunchAdmin.Visibility = Visibility.Visible;
            }
        }

        private void WireEngineCallbacks()
        {
            _engine.LogCallback = delegate(string level, string msg)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    AppendConsoleLine(string.Format("[{0:HH:mm:ss}] [{1}] {2}", DateTime.Now, level, msg));
                }));
            };

            _engine.ProgressCallback = delegate(int percent, string currentStep)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    MainProgressBar.Value = percent;
                    TxtProgressPercent.Text = string.Format("{0}%", percent);
                    TxtCurrentStep.Text = currentStep;
                }));
            };
        }

        private void AppendConsoleLine(string text)
        {
            if (TxtConsole.Text.Length > 120000)
                TxtConsole.Text = TxtConsole.Text.Substring(30000);
            TxtConsole.AppendText(text + Environment.NewLine);
            TxtConsole.ScrollToEnd();
        }

        private async void BtnStartCleanup_Click(object sender, RoutedEventArgs e)
        {
            if (!Steps.Any(s => s.IsSelected))
            {
                AppDialog.ShowInfo(this, "Modül Seçilmedi", "Temizliği başlatmak için en az bir temizlik modülü seçin.");
                return;
            }

            _isBusy = true;
            BtnStartCleanup.Visibility = Visibility.Collapsed;
            BtnStopCleanup.Visibility = Visibility.Visible;
            SetToolsEnabled(false);
            SetStepsSelectionEnabled(false);
            FreedDiskBadge.Visibility = Visibility.Collapsed;

            TxtStatusSummary.Text = "Temizlik işlemleri devam ediyor...";
            MainProgressBar.Value = 0;
            TxtProgressPercent.Text = "0%";

            foreach (var step in Steps)
            {
                step.Status = step.IsSelected ? StepStatus.Pending : StepStatus.Skipped;
                step.Duration = "";
            }

            _cts = new CancellationTokenSource();

            try
            {
                var stepsList = new List<CleanStepItem>(Steps);
                string freedSpace = await _engine.ExecuteStepsAsync(stepsList, _cts.Token);

                if (_cts.IsCancellationRequested)
                {
                    TxtStatusSummary.Text = string.IsNullOrEmpty(freedSpace)
                        ? "Temizlik kullanıcı tarafından durduruldu."
                        : string.Format("Temizlik durduruldu — şu ana kadar: {0}", freedSpace);
                    AppSound.Play(AppSoundKind.Warning);
                }
                else
                {
                    if (!string.IsNullOrEmpty(freedSpace))
                    {
                        TxtFreedDisk.Text = string.Format("Kazanılan: {0}", freedSpace);
                        FreedDiskBadge.Visibility = Visibility.Visible;
                        TxtStatusSummary.Text = string.Format("Temizlik tamamlandı — {0}", freedSpace);
                    }
                    else
                    {
                        TxtStatusSummary.Text = "Temizlik tamamlandı.";
                    }
                    AppSound.Play(AppSoundKind.Success);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine(string.Format("[HATA] Beklenmeyen hata: {0}", ex.Message));
                TxtStatusSummary.Text = "İşlem sırasında hata meydana geldi.";
                AppDialog.ShowError(this, "Temizlik Hatası", "Temizlik sırasında beklenmeyen bir hata oluştu.", ex.Message);
            }
            finally
            {
                _isBusy = false;
                BtnStartCleanup.Visibility = Visibility.Visible;
                BtnStopCleanup.Visibility = Visibility.Collapsed;
                SetToolsEnabled(true);
                SetStepsSelectionEnabled(true);
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private void SetToolsEnabled(bool enabled)
        {
            BtnPurgeRam.IsEnabled = enabled;
            BtnWindowsDebloat.IsEnabled = enabled;
            BtnRemnantCleaner.IsEnabled = enabled;
            BtnWinget.IsEnabled = enabled;
            BtnRestorePoint.IsEnabled = enabled;
        }

        private async void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = "RAM Standby önbelleği boşaltılıyor...";

            try
            {
                var res = await _engine.PurgeStandbyMemoryAsync();
                if (res.Success)
                {
                    TxtStatusSummary.Text = res.Message;
                    TxtFreedDisk.Text = res.FreedBytes > 0
                        ? string.Format("RAM: {0} boşaltıldı", CleanUpEngine.FormatBytes(res.FreedBytes))
                        : "RAM: Standby temizlendi";
                    FreedDiskBadge.Visibility = Visibility.Visible;
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    TxtStatusSummary.Text = res.Message;
                    AppDialog.ShowWarning(this, "RAM Boşaltılamadı", res.Message);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[HATA] RAM boşaltma hatası: " + ex.Message);
                AppDialog.ShowError(this, "RAM Boşaltma Hatası", "Standby RAM boşaltılırken hata oluştu.", ex.Message);
            }
            finally
            {
                _isBusy = false;
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
            }
        }

        private void SetStepsSelectionEnabled(bool enabled)
        {
            StepsListControl.IsEnabled = enabled;
            BtnSelectAll.IsEnabled = enabled;
            BtnDeselectAll.IsEnabled = enabled;
            BtnSelectDefault.IsEnabled = enabled;
        }

        private void UpdateSelectedStepsCount()
        {
            if (Steps == null || TxtSelectedStepsCount == null) return;
            int selected = Steps.Count(s => s.IsSelected);
            TxtSelectedStepsCount.Text = string.Format("{0}/{1} seçili", selected, Steps.Count);
        }

        private void StepCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedStepsCount();
            _engine.SaveStepPreferences(Steps);
        }

        private void StepCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isBusy) return;
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is System.Windows.Controls.CheckBox) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as CleanStepItem : null;
            if (item != null)
            {
                item.IsSelected = !item.IsSelected;
                UpdateSelectedStepsCount();
                _engine.SaveStepPreferences(Steps);
            }
        }

        private void BtnWindowsDebloat_Click(object sender, RoutedEventArgs e)
        {
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);

            AppendConsoleLine("\n--------------------------------------------------");
            AppendConsoleLine("[ARINDIRMA] Windows Arındırma penceresi açılıyor...");
            AppendConsoleLine("--------------------------------------------------");
            TxtStatusSummary.Text = "Windows Arındırma penceresi açık...";

            try
            {
                var debloatWindow = new DebloatWindow(_engine);
                debloatWindow.Owner = this;
                debloatWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[HATA] Windows Arındırma açılamadı: " + ex.Message);
                AppDialog.ShowError(this, "Pencere Hatası", "Windows Arındırma penceresi açılırken hata oluştu.", ex.Message);
            }
            finally
            {
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
                TxtStatusSummary.Text = "Hazır.";
            }
        }

        private async void BtnRemnantCleaner_Click(object sender, RoutedEventArgs e)
        {
            _isBusy = true;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);

            MainProgressBar.IsIndeterminate = true;
            TxtProgressPercent.Text = "...";
            TxtCurrentStep.Text = "Kalıntı taraması başlatılıyor (salt okunur)...";
            TxtStatusSummary.Text = "Sistem envanteri ve kalıntılar taranıyor...";

            try
            {
                var scanner = _engine.CreateRemnantScanner();
                var scanResult = await scanner.ScanAsync(delegate(string status)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        TxtCurrentStep.Text = status;
                        TxtStatusSummary.Text = status;
                    }));
                }, CancellationToken.None);

                MainProgressBar.IsIndeterminate = false;
                MainProgressBar.Value = 100;
                TxtProgressPercent.Text = "100%";
                TxtCurrentStep.Text = string.Format("Tarama tamamlandı: {0} olası kalıntı ({1}).",
                    scanResult.Items.Count, CleanUpEngine.FormatBytes(scanResult.TotalSizeBytes));
                TxtStatusSummary.Text = "Kalıntı önizleme penceresi açık...";

                _isBusy = false;
                var reviewWindow = new RemnantReviewWindow(scanner, scanResult);
                reviewWindow.Owner = this;
                bool? cleaned = reviewWindow.ShowDialog();

                if (cleaned == true && reviewWindow.CleanResult != null)
                {
                    var cr = reviewWindow.CleanResult;
                    if (cr.FreedBytes > 0)
                    {
                        TxtFreedDisk.Text = string.Format("Kazanılan: {0}", CleanUpEngine.FormatBytes(cr.FreedBytes));
                        FreedDiskBadge.Visibility = Visibility.Visible;
                    }
                    TxtStatusSummary.Text = string.Format("Kalıntı temizliği tamamlandı: {0} klasör, {1} Registry silindi.",
                        cr.DeletedFolderCount, cr.DeletedRegistryCount);
                }
                else
                {
                    TxtStatusSummary.Text = string.Format("Kalıntı taraması tamamlandı ({0} öğe).", scanResult.Items.Count);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[HATA] Kalıntı tarama hatası: " + ex.Message);
                TxtStatusSummary.Text = "Kalıntı taraması sırasında hata oluştu.";
                AppDialog.ShowError(this, "Tarama Hatası", "Kalıntı taraması sırasında bir hata oluştu.", ex.Message);
            }
            finally
            {
                _isBusy = false;
                MainProgressBar.IsIndeterminate = false;
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
            }
        }

        private void BtnStopCleanup_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
                AppendConsoleLine("[UYARI] Durdurma isteği gönderildi...");
                TxtStatusSummary.Text = "İşlemler durduruluyor...";
            }
        }

        private async void BtnRestorePoint_Click(object sender, RoutedEventArgs e)
        {
            _isBusy = true;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = "Sistem Geri Yükleme Noktası oluşturuluyor...";
            AppendConsoleLine("\n[SİSTEM] Geri Yükleme Noktası oluşturuluyor...");

            try
            {
                bool success = await _engine.CreateRestorePointAsync();
                if (success)
                {
                    TxtStatusSummary.Text = "Geri Yükleme Noktası oluşturuldu.";
                    AppDialog.ShowSuccess(this, "Geri Yükleme Noktası Oluşturuldu", "Windows Sistem Geri Yükleme Noktası başarıyla kaydedildi.");
                }
                else
                {
                    TxtStatusSummary.Text = "Geri yükleme noktası oluşturulamadı.";
                    AppDialog.ShowWarning(this, "Oluşturulamadı",
                        "Sistem Geri Yükleme Noktası oluşturulamadı.",
                        "Windows Sistem Korumasının açık olduğundan ve uygulamayı yönetici olarak çalıştırdığınızdan emin olun.");
                }
            }
            finally
            {
                _isBusy = false;
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
            }
        }

        private async void BtnWinget_Click(object sender, RoutedEventArgs e)
        {
            _isBusy = true;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = "Winget uygulamaları güncelleniyor...";

            AppendConsoleLine("\n--------------------------------------------------");
            AppendConsoleLine("[WINGET] Uygulama güncellemeleri kontrol ediliyor...");
            AppendConsoleLine("--------------------------------------------------");

            try
            {
                await _engine.RunWingetUpgradeAsync(delegate(string line)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { AppendConsoleLine(line); }));
                });
                TxtStatusSummary.Text = "Winget güncelleme tamamlandı.";
                AppSound.Play(AppSoundKind.Success);
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[WINGET HATA] " + ex.Message);
            }
            finally
            {
                _isBusy = false;
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
            }
        }

        private void BtnRestartPC_Click(object sender, RoutedEventArgs e)
        {
            if (AppDialog.Confirm(this, "Bilgisayarı Yeniden Başlat",
                "Bilgisayarınız hemen yeniden başlatılacak. Tüm açık çalışmalarınızı kaydettiğinizden emin olun.",
                "🔄 Yeniden Başlat", "İptal", AppDialogTone.Warning))
            {
                Process.Start("shutdown", "/r /t 0");
            }
        }

        private void BtnShutdownPC_Click(object sender, RoutedEventArgs e)
        {
            if (AppDialog.Confirm(this, "Bilgisayarı Kapat",
                "Bilgisayarınız hemen kapatılacak. Tüm açık çalışmalarınızı kaydettiğinizden emin olun.",
                "⚡ Kapat", "İptal", AppDialogTone.Error))
            {
                Process.Start("shutdown", "/s /t 0");
            }
        }

        private void BtnRelaunchAdmin_Click(object sender, RoutedEventArgs e) { _engine.RestartAsAdmin(); }
        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in Steps) s.IsSelected = true;
            UpdateSelectedStepsCount();
            _engine.SaveStepPreferences(Steps);
        }
        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in Steps) s.IsSelected = false;
            UpdateSelectedStepsCount();
            _engine.SaveStepPreferences(Steps);
        }
        private void BtnSelectDefault_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in Steps)
                s.IsSelected = s.IsDefaultSelected;
            UpdateSelectedStepsCount();
            _engine.ResetStepPreferences();
            TxtStatusSummary.Text = "Varsayılan önerilen modül seçimleri geri yüklendi.";
        }

        private void BtnOpenLogFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (File.Exists(_engine.MasterLogFile))
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", _engine.MasterLogFile));
                else if (Directory.Exists(_engine.LogDirectory))
                    Process.Start("explorer.exe", string.Format("\"{0}\"", _engine.LogDirectory));
                else
                    AppDialog.ShowInfo(this, "Log Dosyası Yok", "Henüz herhangi bir log dosyası oluşturulmamış.");
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, "Açılamadı", "Log klasörü açılamadı.", ex.Message);
            }
        }

        private void BtnCopyLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(TxtConsole.Text);
                TxtStatusSummary.Text = "Konsol içeriği panoya kopyalandı.";
                AppSound.Play(AppSoundKind.Info);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, "Kopyalama Hatası", "Panoya kopyalanırken hata oluştu.", ex.Message);
            }
        }

        private void BtnClearConsole_Click(object sender, RoutedEventArgs e)
        {
            TxtConsole.Clear();
            AppendConsoleLine(string.Format("[{0:HH:mm:ss}] Konsol temizlendi.", DateTime.Now));
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) ToggleMaximize();
            else if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e) { ToggleMaximize(); }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            bool isMax = WindowState == WindowState.Maximized;
            RootWindowBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12);
            TitleBarBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12, 12, 0, 0);
            FooterBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(0, 0, 12, 12);
            BtnMaximize.Content = isMax ? "🗗" : "🗖";
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isBusy)
            {
                e.Cancel = true;
                AppDialog.ShowWarning(this, "İşlem Devam Ediyor",
                    "Arka planda sistem işlemi devam ederken uygulama kapatılamaz.",
                    "Lütfen işlemin bitmesini bekleyin veya önce 'Durdur' butonuna basın.");
                return;
            }
            base.OnClosing(e);
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        private void BtnClose_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
