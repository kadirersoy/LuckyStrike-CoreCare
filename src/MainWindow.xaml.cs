using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class MainWindow : Window
    {
        private const int WM_QUERYENDSESSION = 0x0011;
        private const int WM_ENDSESSION = 0x0016;
        private const uint MSGFLT_ALLOW = 1;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint message, uint action, IntPtr pChangeFilterStruct);

        private readonly CleanUpEngine _engine;
        private CancellationTokenSource _cts;
        private bool _isBusy = false;
        private bool _isForceShuttingDown = false;
        private HwndSource _hwndSource;
        private UpdateCheckResult _availableUpdate;
        public ObservableCollection<CleanStepItem> Steps { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _engine = new CleanUpEngine();

            Steps = new ObservableCollection<CleanStepItem>(CleanUpEngine.CreateDefaultSteps());
            bool loadedSavedPrefs = _engine.LoadStepPreferences(Steps);
            CleanUpEngine.SortSteps(Steps);
            StepsListControl.ItemsSource = Steps;

            AppLang.LanguageChanged += OnLanguageChanged;

            WireEngineCallbacks();
            ApplyLocalization();

            AppendConsoleLine(AppLang.T("CoreCare hazır.", "CoreCare ready."));
            if (loadedSavedPrefs)
            {
                AppendConsoleLine(string.Format(AppLang.T(
                    "{0} temizlik modülü yüklendi (son kayıtlı tercihleriniz geri yüklendi: {1}/{0} seçili).\n",
                    "Loaded {0} cleanup modules (restored saved preferences: {1}/{0} selected).\n"),
                    Steps.Count, Steps.Count(s => s.IsSelected)));
            }
            else
            {
                AppendConsoleLine(string.Format(AppLang.T(
                    "{0} temizlik modülü yüklendi ({1} varsayılan önerilen seçili). İşlem başlatabilir veya araçları açabilirsiniz.\n",
                    "Loaded {0} cleanup modules ({1} recommended defaults selected). Ready to clean or open tools.\n"),
                    Steps.Count, Steps.Count(s => s.IsDefaultSelected)));
            }

            CheckForUpdatesSilentlyAsync();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                var helper = new WindowInteropHelper(this);
                IntPtr hwnd = helper.Handle;
                if (hwnd != IntPtr.Zero)
                {
                    // UIPI bypass so non-elevated MSI / Restart Manager can send shutdown messages cleanly
                    ChangeWindowMessageFilterEx(hwnd, WM_QUERYENDSESSION, MSGFLT_ALLOW, IntPtr.Zero);
                    ChangeWindowMessageFilterEx(hwnd, WM_ENDSESSION, MSGFLT_ALLOW, IntPtr.Zero);
                    _hwndSource = HwndSource.FromHwnd(hwnd);
                    if (_hwndSource != null)
                        _hwndSource.AddHook(WndProc);
                }
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_QUERYENDSESSION)
            {
                handled = true;
                return new IntPtr(1);
            }
            if (msg == WM_ENDSESSION)
            {
                if (wParam != IntPtr.Zero)
                {
                    handled = true;
                    ForceShutdownForInstaller();
                }
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        public void ForceShutdownForInstaller()
        {
            _isForceShuttingDown = true;
            try
            {
                if (_cts != null && !_cts.IsCancellationRequested)
                    _cts.Cancel();
            }
            catch { }

            try
            {
                if (Application.Current != null)
                    Application.Current.Shutdown();
            }
            catch { }
        }

        private void OnLanguageChanged()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                ApplyLocalization();
            }));
        }

        private void ApplyLocalization()
        {
            TxtTitleTagline.Text = AppLang.T(
                "Windows sisteminizi arındırır ve hızlandırır",
                "Keeps your Windows system clean and fast");
            BtnLangToggle.Content = AppLang.IsEnglish ? "🌐 EN" : "🌐 TR";
            BtnLangToggle.ToolTip = AppLang.T("Dili değiştir (TR / EN)", "Switch language (TR / EN)");

            if (_availableUpdate != null && !string.IsNullOrEmpty(_availableUpdate.LatestVersion))
            {
                TxtUpdateBadge.Text = string.Format(
                    AppLang.T("✨ v{0} Mevcut", "✨ v{0} Available"),
                    _availableUpdate.LatestVersion);
                BtnUpdateAvailable.ToolTip = AppLang.T(
                    "GitHub'da yeni sürüm sayfasını aç",
                    "Open new release page on GitHub");
            }

            TxtSectionTitle.Text = AppLang.T("Sistem Bakımı", "System Maintenance");
            TxtScheduleLabel.Text = AppLang.T("Otomatik Bakım", "Auto Maintenance");
            BtnSchedule.ToolTip = AppLang.T(
                "Windows Görev Zamanlayıcı ile periyodik sessiz bakım ayarlayın",
                "Configure periodic silent maintenance with Windows Task Scheduler");

            TxtRestorePointLabel.Text = AppLang.T("Geri Yükleme", "Restore Point");
            BtnRestorePoint.ToolTip = AppLang.T(
                "Windows Sistem Geri Yükleme Noktası oluşturur",
                "Create a Windows System Restore Point");

            BtnRestartPC.Content = AppLang.T("🔄 Yeniden Başlat", "🔄 Restart PC");
            BtnRestartPC.ToolTip = AppLang.T("Bilgisayarı yeniden başlat", "Restart computer");
            BtnShutdownPC.Content = AppLang.T("⚡ Kapat", "⚡ Shut Down");
            BtnShutdownPC.ToolTip = AppLang.T("Bilgisayarı kapat", "Shut down computer");
            BtnRelaunchAdmin.Content = AppLang.T("Yönetici Başlat", "Run as Admin");

            TxtStartCleanup.Text = AppLang.T("Temizliği Başlat", "Start Cleanup");
            BtnStartCleanup.ToolTip = AppLang.T("Seçili temizlik modüllerini çalıştırır", "Run selected cleanup modules");
            TxtStopCleanup.Text = AppLang.T("Durdur", "Stop");
            BtnStopCleanup.ToolTip = AppLang.T("Devam eden işlemi durdurur", "Stop the current operation");
            TxtAnalyze.Text = AppLang.T("Analiz Et", "Analyze");
            BtnAnalyze.ToolTip = AppLang.T(
                "Dosyaları silmeden önce tahmini kazanılacak alanı analiz eder (Salt Okunur)",
                "Scan estimated reclaimable space without deleting files (Read-Only)");
            TxtPurgeRam.Text = AppLang.T("RAM Boşalt", "Purge RAM");
            BtnPurgeRam.ToolTip = AppLang.T(
                "Yalnızca Windows Standby (önbelleğe alınmış) RAM belleğini tek tıkla boşaltır",
                "Flush only Windows Standby cached RAM with one click");
            TxtWindowsDebloat.Text = AppLang.T("Windows Arındır", "Debloat & Startup");
            BtnWindowsDebloat.ToolTip = AppLang.T(
                "Windows Arındırma: Telemetri, Bing, Copilot, Başlangıç uygulamaları ve gereksiz özellikleri yönetin",
                "Windows Debloat: Manage Telemetry, Bing, Copilot, Startup items, and preinstalled apps");
            TxtRemnantCleaner.Text = AppLang.T("Kalıntı Temizleyici", "Remnant Cleaner");
            BtnRemnantCleaner.ToolTip = AppLang.T(
                "Kaldırılmış program ve oyunların klasör, cache ve Registry kalıntılarını tarar",
                "Scan folders, caches, and Registry remnants left behind by uninstalled apps/games");
            TxtWinget.Text = AppLang.T("Programları Güncelle", "Update Apps");
            BtnWinget.ToolTip = AppLang.T(
                "Kurulu programları Microsoft Winget ile günceller",
                "Upgrade installed software using Microsoft Winget");

            TxtModulesHeader.Text = AppLang.T("Temizlik Modülleri", "Cleanup Modules");
            BtnSelectAll.Content = AppLang.T("Tümü", "All");
            BtnDeselectAll.Content = AppLang.T("Kaldır", "None");
            BtnSelectDefault.Content = AppLang.T("Varsayılan", "Defaults");
            BtnSelectDefault.ToolTip = AppLang.T("Önerilen varsayılan seçimleri geri yükler", "Restore recommended default selections");

            TxtProgressHeader.Text = AppLang.T("İlerleme", "Progress");
            TxtConsoleHeader.Text = AppLang.T("İşlem Konsolu", "Console Output");
            BtnOpenLog.Content = AppLang.T("📁 Log", "📁 Logs");
            BtnCopyLogs.ToolTip = AppLang.T("Konsolu kopyala", "Copy console output");
            BtnClearConsole.ToolTip = AppLang.T("Konsolu temizle", "Clear console output");

            if (!_isBusy)
            {
                TxtCurrentStep.Text = AppLang.T("Başlatılmaya hazır.", "Ready to start.");
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }

            CheckAdminPrivileges();

            if (Steps != null)
            {
                foreach (var s in Steps)
                    s.RefreshLocalizedTexts();
                CleanUpEngine.SortSteps(Steps);
            }
            UpdateSelectedStepsCount();
        }

        private async void CheckForUpdatesSilentlyAsync()
        {
            try
            {
                var result = await UpdateChecker.CheckForUpdateAsync();
                if (result != null && result.HasUpdate)
                {
                    _availableUpdate = result;
                    TxtUpdateBadge.Text = string.Format(
                        AppLang.T("✨ v{0} Mevcut", "✨ v{0} Available"),
                        result.LatestVersion);
                    BtnUpdateAvailable.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private void BtnUpdateAvailable_Click(object sender, RoutedEventArgs e)
        {
            if (_availableUpdate != null && !string.IsNullOrEmpty(_availableUpdate.ReleaseUrl))
            {
                try { Process.Start(_availableUpdate.ReleaseUrl); }
                catch { }
            }
        }

        private void BtnLangToggle_Click(object sender, RoutedEventArgs e)
        {
            AppLang.ToggleLanguage();
        }

        private void CheckAdminPrivileges()
        {
            bool isAdmin = CleanUpEngine.IsAdministrator();
            if (isAdmin)
            {
                TxtAdminStatus.Text = AppLang.T("Yönetici", "Administrator");
                TxtAdminStatus.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                TxtAdminIcon.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                AdminBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 0, 230, 118));
                AdminBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                BtnRelaunchAdmin.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtAdminStatus.Text = AppLang.T("Normal Yetki", "Standard User");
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
                AppDialog.ShowInfo(this,
                    AppLang.T("Modül Seçilmedi", "No Modules Selected"),
                    AppLang.T("Temizliği başlatmak için en az bir temizlik modülü seçin.", "Please select at least one cleanup module to start."));
                return;
            }

            _isBusy = true;
            BtnStartCleanup.Visibility = Visibility.Collapsed;
            BtnStopCleanup.Visibility = Visibility.Visible;
            SetToolsEnabled(false);
            SetStepsSelectionEnabled(false);
            FreedDiskBadge.Visibility = Visibility.Collapsed;

            TxtStatusSummary.Text = AppLang.T("Temizlik işlemleri devam ediyor...", "Cleanup in progress...");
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
                        ? AppLang.T("Temizlik kullanıcı tarafından durduruldu.", "Cleanup stopped by user.")
                        : string.Format(AppLang.T("Temizlik durduruldu — şu ana kadar: {0}", "Cleanup stopped — so far: {0}"), freedSpace);
                    AppSound.Play(AppSoundKind.Warning);
                }
                else
                {
                    if (!string.IsNullOrEmpty(freedSpace))
                    {
                        TxtFreedDisk.Text = string.Format(AppLang.T("Kazanılan: {0}", "Freed: {0}"), freedSpace);
                        FreedDiskBadge.Visibility = Visibility.Visible;
                        TxtStatusSummary.Text = string.Format(AppLang.T("Temizlik tamamlandı — {0}", "Cleanup completed — {0}"), freedSpace);
                    }
                    else
                    {
                        TxtStatusSummary.Text = AppLang.T("Temizlik tamamlandı.", "Cleanup completed.");
                    }
                    AppSound.Play(AppSoundKind.Success);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine(string.Format("[ERROR] {0}", ex.Message));
                TxtStatusSummary.Text = AppLang.T("İşlem sırasında hata meydana geldi.", "An error occurred during cleanup.");
                AppDialog.ShowError(this,
                    AppLang.T("Temizlik Hatası", "Cleanup Error"),
                    AppLang.T("Temizlik sırasında beklenmeyen bir hata oluştu.", "An unexpected error occurred during cleanup."),
                    ex.Message);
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

        private async void BtnAnalyze_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            await RunDryRunAnalysisAsync();
        }

        public async Task RunDryRunAnalysisAsync()
        {
            if (_isBusy) return;

            _isBusy = true;
            BtnStartCleanup.Visibility = Visibility.Collapsed;
            BtnStopCleanup.Visibility = Visibility.Visible;
            SetToolsEnabled(false);
            SetStepsSelectionEnabled(false);

            TxtStatusSummary.Text = AppLang.T(
                "Ön analiz (Dry-Run) çalıştırılıyor — hiçbir dosya silinmeyecek...",
                "Running Dry-Run analysis — read-only scan, nothing will be deleted...");
            MainProgressBar.Value = 0;
            TxtProgressPercent.Text = "0%";

            foreach (var step in Steps)
            {
                step.ClearAnalysis();
            }

            _cts = new CancellationTokenSource();

            try
            {
                var stepsList = new List<CleanStepItem>(Steps);
                AnalysisSummary summary = await _engine.AnalyzeStepsAsync(stepsList, _cts.Token);

                if (summary.WasCancelled || _cts.IsCancellationRequested)
                {
                    TxtStatusSummary.Text = AppLang.T("Ön analiz kullanıcı tarafından durduruldu.", "Dry-run analysis cancelled by user.");
                    AppSound.Play(AppSoundKind.Warning);
                }
                else
                {
                    string diskStr = CleanUpEngine.FormatBytes(summary.TotalDiskBytes);
                    string ramStr = CleanUpEngine.FormatBytes(summary.StandbyRamBytes);

                    TxtFreedDisk.Text = summary.StandbyRamBytes > 0
                        ? string.Format(AppLang.T("Tahmini: ~{0} | RAM: ~{1}", "Est: ~{0} | RAM: ~{1}"), diskStr, ramStr)
                        : string.Format(AppLang.T("Tahmini: ~{0} ({1:N0} dosya)", "Est: ~{0} ({1:N0} files)"), diskStr, summary.TotalFileCount);
                    FreedDiskBadge.Visibility = Visibility.Visible;

                    TxtStatusSummary.Text = string.Format(AppLang.T(
                        "Analiz tamamlandı (salt okunur) — Seçili modüllerde ~{0} ({1:N0} dosya) + ~{2} Standby RAM",
                        "Analysis completed (read-only) — Selected modules: ~{0} ({1:N0} files) + ~{2} Standby RAM"),
                        diskStr, summary.TotalFileCount, ramStr);
                    AppSound.Play(AppSoundKind.Info);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[ERROR] Dry-run error: " + ex.Message);
                TxtStatusSummary.Text = AppLang.T("Ön analiz sırasında hata oluştu.", "Error during dry-run analysis.");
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

        private void BtnSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            try
            {
                var dlg = new ScheduleWindow(_engine);
                dlg.Owner = this;
                dlg.ShowDialog();
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this,
                    AppLang.T("Pencere Hatası", "Window Error"),
                    AppLang.T("Otomatik Bakım penceresi açılırken hata oluştu.", "Could not open Scheduled Maintenance window."),
                    ex.Message);
            }
        }

        private void SetToolsEnabled(bool enabled)
        {
            BtnAnalyze.IsEnabled = enabled;
            BtnPurgeRam.IsEnabled = enabled;
            BtnWindowsDebloat.IsEnabled = enabled;
            BtnRemnantCleaner.IsEnabled = enabled;
            BtnWinget.IsEnabled = enabled;
            BtnRestorePoint.IsEnabled = enabled;
            BtnSchedule.IsEnabled = enabled;
        }

        private async void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = AppLang.T("RAM Standby önbelleği boşaltılıyor...", "Purging Standby RAM cache...");

            try
            {
                var res = await _engine.PurgeStandbyMemoryAsync();
                if (res.Success)
                {
                    TxtStatusSummary.Text = res.Message;
                    TxtFreedDisk.Text = res.FreedBytes > 0
                        ? string.Format(AppLang.T("RAM: {0} boşaltıldı", "RAM: {0} purged"), CleanUpEngine.FormatBytes(res.FreedBytes))
                        : AppLang.T("RAM: Standby temizlendi", "RAM: Standby cleared");
                    FreedDiskBadge.Visibility = Visibility.Visible;
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    TxtStatusSummary.Text = res.Message;
                    AppDialog.ShowWarning(this, AppLang.T("RAM Boşaltılamadı", "RAM Purge Failed"), res.Message);
                }
            }
            catch (Exception ex)
            {
                AppendConsoleLine("[ERROR] RAM purge error: " + ex.Message);
                AppDialog.ShowError(this, AppLang.T("RAM Boşaltma Hatası", "RAM Purge Error"), AppLang.T("Standby RAM boşaltılırken hata oluştu.", "Error while purging Standby RAM."), ex.Message);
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
            TxtSelectedStepsCount.Text = string.Format(AppLang.T("{0}/{1} seçili", "{0}/{1} selected"), selected, Steps.Count);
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
            CleanUpEngine.SortSteps(Steps);
            UpdateSelectedStepsCount();
            _engine.SaveStepPreferences(Steps);
        }
        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in Steps) s.IsSelected = false;
            CleanUpEngine.SortSteps(Steps);
            UpdateSelectedStepsCount();
            _engine.SaveStepPreferences(Steps);
        }
        private void BtnSelectDefault_Click(object sender, RoutedEventArgs e)
        {
            foreach (var s in Steps)
                s.IsSelected = s.IsDefaultSelected;
            CleanUpEngine.SortSteps(Steps);
            UpdateSelectedStepsCount();
            _engine.ResetStepPreferences();
            TxtStatusSummary.Text = AppLang.T("Varsayılan önerilen modül seçimleri geri yüklendi.", "Recommended default selections restored.");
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
            if (_isBusy && !_isForceShuttingDown)
            {
                e.Cancel = true;
                AppDialog.ShowWarning(this,
                    AppLang.T("İşlem Devam Ediyor", "Operation In Progress"),
                    AppLang.T("Arka planda sistem işlemi devam ederken uygulama kapatılamaz.", "Application cannot close while a background task is running."),
                    AppLang.T("Lütfen işlemin bitmesini bekleyin veya önce 'Durdur' butonuna basın.", "Please wait for completion or press 'Stop' first."));
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            AppLang.LanguageChanged -= OnLanguageChanged;
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProc); } catch { }
                _hwndSource = null;
            }
            base.OnClosed(e);
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        private void BtnClose_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
