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
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public class ActivityLogEntry
    {
        private static readonly Brush AccentSuccess = CreateBrush(52, 211, 153);
        private static readonly Brush BadgeSuccess = CreateBrush(18, 51, 40);
        private static readonly Brush RowSuccess = CreateBrush(17, 34, 29);
        private static readonly Brush BorderSuccess = CreateBrush(29, 68, 55);
        private static readonly Brush TextSuccess = CreateBrush(226, 247, 238);

        private static readonly Brush AccentWarn = CreateBrush(251, 191, 36);
        private static readonly Brush BadgeWarn = CreateBrush(54, 41, 18);
        private static readonly Brush RowWarn = CreateBrush(34, 27, 17);
        private static readonly Brush BorderWarn = CreateBrush(77, 58, 23);
        private static readonly Brush TextWarn = CreateBrush(254, 243, 199);

        private static readonly Brush AccentError = CreateBrush(248, 113, 113);
        private static readonly Brush BadgeError = CreateBrush(58, 25, 29);
        private static readonly Brush RowError = CreateBrush(36, 19, 22);
        private static readonly Brush BorderError = CreateBrush(85, 34, 39);
        private static readonly Brush TextError = CreateBrush(254, 226, 226);

        private static readonly Brush AccentInfo = CreateBrush(56, 189, 248);
        private static readonly Brush BadgeInfo = CreateBrush(20, 39, 60);
        private static readonly Brush RowInfo = CreateBrush(20, 25, 40);
        private static readonly Brush BorderInfo = CreateBrush(36, 45, 71);
        private static readonly Brush TextInfo = CreateBrush(220, 228, 245);

        public string TimeText { get; set; }
        public string Level { get; set; }
        public string Icon { get; set; }
        public string Message { get; set; }
        public Brush AccentBrush { get; set; }
        public Brush BadgeBgBrush { get; set; }
        public Brush RowBgBrush { get; set; }
        public Brush RowBorderBrush { get; set; }
        public Brush TextBrush { get; set; }

        private static Brush CreateBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static ActivityLogEntry Create(string level, string message)
        {
            string normLevel = (level ?? "INFO").Trim().ToUpperInvariant();
            var entry = new ActivityLogEntry
            {
                TimeText = DateTime.Now.ToString("HH:mm:ss"),
                Level = normLevel,
                Message = message ?? ""
            };

            if (normLevel == "SUCCESS" || normLevel == "OK")
            {
                entry.Icon = "✓";
                entry.AccentBrush = AccentSuccess;
                entry.BadgeBgBrush = BadgeSuccess;
                entry.RowBgBrush = RowSuccess;
                entry.RowBorderBrush = BorderSuccess;
                entry.TextBrush = TextSuccess;
            }
            else if (normLevel == "WARN" || normLevel == "WARNING")
            {
                entry.Icon = "⚠";
                entry.AccentBrush = AccentWarn;
                entry.BadgeBgBrush = BadgeWarn;
                entry.RowBgBrush = RowWarn;
                entry.RowBorderBrush = BorderWarn;
                entry.TextBrush = TextWarn;
            }
            else if (normLevel == "ERROR" || normLevel == "ERR" || normLevel == "FAIL")
            {
                entry.Icon = "✕";
                entry.AccentBrush = AccentError;
                entry.BadgeBgBrush = BadgeError;
                entry.RowBgBrush = RowError;
                entry.RowBorderBrush = BorderError;
                entry.TextBrush = TextError;
            }
            else
            {
                entry.Level = "INFO";
                entry.Icon = "ℹ";
                entry.AccentBrush = AccentInfo;
                entry.BadgeBgBrush = BadgeInfo;
                entry.RowBgBrush = RowInfo;
                entry.RowBorderBrush = BorderInfo;
                entry.TextBrush = TextInfo;
            }

            return entry;
        }
    }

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
        private bool _filterNonEmptyOnly = false;
        private string _activeNav = "cleanup";
        private HwndSource _hwndSource;
        private UpdateCheckResult _availableUpdate;
        private Window _updateDialog;
        public ObservableCollection<CleanStepItem> Steps { get; set; }
        public ObservableCollection<ActivityLogEntry> ActivityLogs { get; private set; }
        public ObservableCollection<ActivityLogEntry> WingetLogs { get; private set; }
        public ObservableCollection<SystemRestorePointItem> RestorePoints { get; private set; }

        public MainWindow()
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _engine = new CleanUpEngine();

            Steps = new ObservableCollection<CleanStepItem>(CleanUpEngine.CreateDefaultSteps());
            bool loadedSavedPrefs = _engine.LoadStepPreferences(Steps);
            CleanUpEngine.SortSteps(Steps);
            StepsListControl.ItemsSource = Steps;

            ActivityLogs = new ObservableCollection<ActivityLogEntry>();
            ActivityLogList.ItemsSource = ActivityLogs;

            WingetLogs = new ObservableCollection<ActivityLogEntry>();
            WingetLogList.ItemsSource = WingetLogs;

            RestorePoints = new ObservableCollection<SystemRestorePointItem>();
            RestorePointsListBox.ItemsSource = RestorePoints;

            AppLang.LanguageChanged += OnLanguageChanged;

            WireEngineCallbacks();
            ApplyLocalization();
            SetActiveNav("cleanup");
            RefreshRamSnapshot();

            if (loadedSavedPrefs)
            {
                AddActivityLog("INFO", string.Format(AppLang.T(
                    "CoreCare hazır — {0} temizlik modülü yüklendi (kayıtlı seçimler: {1}/{0}).",
                    "CoreCare ready — {0} cleanup modules loaded (saved selections: {1}/{0})."),
                    Steps.Count, Steps.Count(s => s.IsSelected)));
            }
            else
            {
                AddActivityLog("INFO", string.Format(AppLang.T(
                    "CoreCare hazır — {0} temizlik modülü yüklendi ({1} önerilen seçili). Temizlik veya analiz başlatabilirsiniz.",
                    "CoreCare ready — {0} cleanup modules loaded ({1} recommended selected). Ready to clean or analyze."),
                    Steps.Count, Steps.Count(s => s.IsDefaultSelected)));
            }

            WingetLogs.Add(ActivityLogEntry.Create("INFO", AppLang.T(
                "Kurulu uygulamaları güncellemek için 'Güncellemeleri Başlat' butonuna tıklayın.",
                "Click 'Start Updates' to check and upgrade installed apps via Winget.")));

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
                    // UIPI bypass so non-elevated MSI / Restart Manager / second instance can signal cleanly
                    ChangeWindowMessageFilterEx(hwnd, WM_QUERYENDSESSION, MSGFLT_ALLOW, IntPtr.Zero);
                    ChangeWindowMessageFilterEx(hwnd, WM_ENDSESSION, MSGFLT_ALLOW, IntPtr.Zero);
                    if (App.ActivateExistingMessage != 0)
                        ChangeWindowMessageFilterEx(hwnd, App.ActivateExistingMessage, MSGFLT_ALLOW, IntPtr.Zero);
                    _hwndSource = HwndSource.FromHwnd(hwnd);
                    if (_hwndSource != null)
                        _hwndSource.AddHook(WndProc);
                }
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (App.ActivateExistingMessage != 0 && (uint)msg == App.ActivateExistingMessage)
            {
                handled = true;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (WindowState == WindowState.Minimized)
                            WindowState = WindowState.Normal;
                        Show();
                        Activate();
                        Topmost = true;
                        Topmost = false;
                        Focus();
                    }
                    catch { }
                }));
                return IntPtr.Zero;
            }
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
                if (_updateDialog != null)
                    _updateDialog.Close();
            }
            catch { }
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
                if (_updateDialog != null && _updateDialog.IsVisible)
                {
                    try { _updateDialog.Close(); } catch { }
                    _updateDialog = null;
                    ShowUpdateDialog();
                }
            }));
        }

        private void ApplyLocalization()
        {
            TxtTitleTagline.Text = AppLang.T(
                "Sıfırdan daha temiz, daha hızlı.",
                "Cleaner than new, faster than ever.");
            BtnLangToggle.Content = AppLang.IsEnglish ? "🌐 EN" : "🌐 TR";
            BtnLangToggle.ToolTip = AppLang.T("Dili değiştir (TR / EN)", "Switch language (TR / EN)");
            ApplySoundButtonVisual();

            // Title bar power menu
            TxtPowerLabel.Text = AppLang.T("Güç", "Power");
            BtnPowerMenu.ToolTip = AppLang.T("Yeniden başlat / Kapat", "Restart / Shut Down");
            TxtPowerMenuHeader.Text = AppLang.T("BİLGİSAYAR GÜCÜ", "POWER OPTIONS");
            BtnRestartPC.Content = AppLang.T("🔄 Bilgisayarı Yeniden Başlat", "🔄 Restart Computer");
            BtnShutdownPC.Content = AppLang.T("⚡ Bilgisayarı Kapat", "⚡ Shut Down Computer");
            BtnRelaunchAdmin.Content = AppLang.T("Yönetici Başlat", "Run as Admin");
            BtnRestoreRelaunchAdmin.Content = AppLang.T("Yönetici Başlat", "Run as Admin");

            // Sidebar groups & items
            TxtNavGroupPrimary.Text = AppLang.T("ANA BAKIM", "MAINTENANCE");
            TxtNavCleanup.Text = AppLang.T("Sistem Temizliği", "System Cleanup");
            TxtNavRam.Text = AppLang.T("Bellek Yönetimi", "Memory Manager");
            TxtNavRemnants.Text = AppLang.T("Kalıntı Tarayıcı", "Remnant Scanner");
            TxtNavWinget.Text = AppLang.T("Uygulama Güncelleme", "App Updates");
            TxtNavUninstaller.Text = AppLang.T("Program Kaldırıcı", "Uninstaller");

            TxtNavGroupTools.Text = AppLang.T("SİSTEM ARAÇLARI", "SYSTEM TOOLS");
            TxtNavDebloat.Text = AppLang.T("Windows Arındırma", "Windows Debloat");
            TxtNavLargeFiles.Text = AppLang.T("Büyük Dosya Bulucu", "Large File Finder");
            TxtNavSystemRepair.Text = AppLang.T("Sistem Onarım", "System Repair");
            TxtNavSchedule.Text = AppLang.T("Otomatik Bakım", "Auto Maintenance");
            TxtNavRestorePoints.Text = AppLang.T("Geri Yükleme Noktaları", "Restore Points");

            // View 1: Cleanup
            TxtSectionTitle.Text = AppLang.T("Sistem Temizliği", "System Cleanup");
            TxtCleanupSubtitle.Text = AppLang.T(
                "Temizlik öncesi Ön Analiz çalıştırabilir veya doğrudan bakımı başlatabilirsiniz.",
                "Run a read-only Dry-Run preview before deleting or start maintenance directly.");
            TxtAnalyze.Text = AppLang.T("Ön Analiz", "Dry-Run");
            BtnAnalyze.ToolTip = AppLang.T(
                "Dosyaları silmeden önce tahmini kazanılacak alanı analiz eder (Salt Okunur)",
                "Scan estimated reclaimable space without deleting files (Read-Only)");
            TxtStartCleanup.Text = AppLang.T("Bakımı Başlat", "Start Maintenance");
            BtnStartCleanup.ToolTip = AppLang.T("Seçili temizlik modüllerini çalıştırır", "Run selected cleanup modules");
            TxtStopCleanup.Text = AppLang.T("Durdur", "Stop");
            BtnStopCleanup.ToolTip = AppLang.T("Devam eden işlemi durdurur", "Stop the current operation");

            TxtModulesHeader.Text = AppLang.T("Temizlik Modülleri", "Cleanup Modules");
            BtnSelectAll.Content = AppLang.T("Tümünü Seç", "Select All");
            BtnDeselectAll.Content = AppLang.T("Seçimi Temizle", "Clear Selection");
            BtnSelectDefault.Content = AppLang.T("Varsayılan Seçim", "Default Selection");
            BtnSelectDefault.ToolTip = AppLang.T("Önerilen varsayılan seçimleri geri yükler", "Restore recommended default selections");
            ApplyFilterButtonVisual();

            TxtProgressHeader.Text = AppLang.T("Durum & İlerleme", "Status & Progress");
            TxtConsoleHeader.Text = AppLang.T("İşlem Günlüğü", "Activity Log");
            BtnOpenLog.Content = AppLang.T("📁 Loglar", "📁 Logs");
            BtnCopyLogs.ToolTip = AppLang.T("Günlüğü kopyala", "Copy activity log");
            BtnClearConsole.ToolTip = AppLang.T("Günlüğü temizle", "Clear activity log");

            // View 2: Memory Manager
            TxtRamViewTitle.Text = AppLang.T("Bellek Yönetimi (Standby RAM)", "Memory Manager (Standby RAM)");
            TxtRamViewDesc.Text = AppLang.T(
                "Çalışan uygulamalara ve pagefile.sys dosyasına dokunmadan yalnızca beklemedeki Standby RAM listesini boşaltır.",
                "Flushes only cached Standby RAM without touching active working sets or pagefile.sys.");
            BtnRefreshRam.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");
            TxtPurgeRam.Text = AppLang.T("Standby RAM'i Boşalt", "Purge Standby RAM");
            TxtRamCard1Label.Text = AppLang.T("Aktif Kullanılan Bellek", "Active Used Memory");
            TxtRamCard1Sub.Text = AppLang.T("Çalışan uygulamalar kesilmez", "Running apps are untouched");
            TxtRamCard2Label.Text = AppLang.T("Beklemedeki (Standby) Önbellek", "Cached Standby Memory");
            TxtRamCard2Sub.Text = AppLang.T("Tek tıkla serbest bırakılabilir", "Reclaimable with one click");
            TxtRamCard3Label.Text = AppLang.T("Kullanılabilir Fiziksel RAM", "Free Physical RAM");
            TxtRamCard3Sub.Text = AppLang.T("Windows bellek havuzu", "Windows physical pool");
            TxtRamBarLabel.Text = AppLang.T("Fiziksel Bellek Kullanımı", "Physical Memory Usage");
            TxtRamSafetyNote.Text = AppLang.T(
                "🛡️ ISLC Uyumlu NT Çekirdek Çağrısı: Yalnızca MemoryPurgeStandbyList komutu çalıştırılır; Working Set küçültülmez.",
                "🛡️ ISLC-Compatible NT Kernel Call: Runs only MemoryPurgeStandbyList; active working sets are never trimmed.");

            // View 3: Remnant Scanner
            TxtRemnantsViewTitle.Text = AppLang.T("Kalıntı Tarayıcı", "Remnant Scanner");
            TxtRemnantsViewDesc.Text = AppLang.T(
                "Kaldırılmış oyun ve programların geride bıraktığı klasör, önbellek ve Registry artıkları tam sistem envanteriyle doğrulanır.",
                "Scans folders, caches, and Registry leftovers from uninstalled software against a full active system inventory.");
            BtnOpenIgnoreList.Content = AppLang.T("🚫 Hariç Tutulanlar", "🚫 Ignore List");
            TxtRemnantCleaner.Text = AppLang.T("Kalıntı Taraması Başlat", "Start Remnant Scan");
            TxtStopRemnantScan.Text = AppLang.T("Durdur", "Stop");
            TxtRemnantInfoTitle.Text = AppLang.T("Envanter Korumalı Derin Tarama & Doğrudan Kalıcı Silme", "Inventory-Protected Deep Scan & Direct Cleanup");
            TxtRemnantInfoBody.Text = AppLang.T(
                "Tarama salt okunur çalışır. Steam/Epic kütüphaneleri, kurulu uygulamalar, taşınabilir klasörler ve kısayollar koruma altına alınır; onayladığınız Registry anahtarları otomatik .reg olarak yedeklenip klasörler doğrudan kalıcı silinir.",
                "Scanning is strictly read-only. Active apps, Steam/Epic libraries, portable folders, and shortcuts stay protected; approved Registry keys are backed up to .reg and folders are permanently deleted.");

            // View 4: Winget
            TxtWingetViewTitle.Text = AppLang.T("Uygulama Güncelleme (Winget)", "App Updates (Winget)");
            TxtWingetViewDesc.Text = AppLang.T(
                "Kurulu yazılımları Microsoft Winget üzerinden sessizce denetler ve animasyon gürültüsü olmadan günceller.",
                "Checks and upgrades installed applications silently via Microsoft Winget without spinner clutter.");
            TxtWinget.Text = AppLang.T("Güncellemeleri Başlat", "Start Updates");
            TxtStopWinget.Text = AppLang.T("Durdur", "Stop");
            BtnCopyWingetLog.ToolTip = AppLang.T("Günlüğü kopyala", "Copy log");
            BtnClearWingetLog.ToolTip = AppLang.T("Günlüğü temizle", "Clear log");

            // View 5: Restore Points
            TxtRestoreViewTitle.Text = AppLang.T("Sistem Geri Yükleme Noktaları", "System Restore Points");
            TxtRestoreViewDesc.Text = AppLang.T(
                "Bilgisayarınızdaki mevcut Windows geri yükleme noktalarını görüntüleyin, yenisini oluşturun, geri dönün veya silin.",
                "Inspect existing Windows restore points, create new ones, roll back, or delete old restore points.");
            BtnRefreshRestorePoints.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");
            BtnCreateRestorePoint.Content = AppLang.T("➕ Yeni Nokta Oluştur", "➕ Create Restore Point");
            TxtRestoreDescPlaceholder.Text = AppLang.T(
                "Yeni geri yükleme noktası açıklaması (ör. Sürücü güncellemesi öncesi) — boşsa otomatik ad verilir...",
                "Description for new restore point (e.g. Before driver update) — optional...");
            TxtRestoreAdminNotice.Text = AppLang.T(
                "⚠ Geri yükleme noktalarını listelemek, oluşturmak, geri yüklemek veya silmek için Yönetici yetkisi gerekir.",
                "⚠ Administrator privileges are required to list, create, apply, or delete restore points.");
            TxtRestoreEmptyState.Text = AppLang.T(
                "Kayıtlı Sistem Geri Yükleme Noktası bulunamadı.",
                "No System Restore Points were found.");

            TxtFooterBrand.Text = string.Format("CoreCare v{0}  •  Powered by LuckyStrike", UpdateChecker.GetCurrentVersionString());

            if (!_isBusy)
            {
                TxtCurrentStep.Text = AppLang.T("Sistem bakımı için hazır.", "Ready for system maintenance.");
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }

            CheckAdminPrivileges();
            RefreshRamSnapshot();
            if (RestorePoints != null && RestorePoints.Count > 0)
                RestorePointsListBox.Items.Refresh();

            if (Steps != null)
            {
                foreach (var s in Steps)
                    s.RefreshLocalizedTexts();
                CleanUpEngine.SortSteps(Steps);
            }
            UpdateSelectedStepsCount();
            UpdateVersionPillVisual();
        }

        private void UpdateVersionPillVisual()
        {
            try
            {
                string currentVer = UpdateChecker.GetCurrentVersionString();
                if (_availableUpdate != null && _availableUpdate.Success && _availableUpdate.HasUpdate)
                {
                    TxtVersionPill.Text = string.Format("v{0} • {1}", currentVer, AppLang.T("Güncelleme", "Update"));
                    if (VersionDot != null) VersionDot.Fill = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                    TxtVersionPill.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                    TxtVersionPill.FontWeight = FontWeights.Bold;
                    BtnVersionUpdate.ToolTip = string.Format(
                        AppLang.T("Yeni sürüm mevcut (v{0}) — Güncellemek için tıklayın",
                                  "New version available (v{0}) — Click to update"),
                        _availableUpdate.LatestVersion);
                }
                else if (_availableUpdate != null && _availableUpdate.Success)
                {
                    TxtVersionPill.Text = string.Format("v{0} • {1}", currentVer, AppLang.T("Güncel", "Up to date"));
                    if (VersionDot != null) VersionDot.Fill = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                    TxtVersionPill.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                    TxtVersionPill.FontWeight = FontWeights.SemiBold;
                    BtnVersionUpdate.ToolTip = AppLang.T(
                        "Uygulama güncel — Yeniden kontrol için tıklayın",
                        "Up to date — Click to check again");
                }
                else
                {
                    TxtVersionPill.Text = "v" + currentVer;
                    if (VersionDot != null) VersionDot.Fill = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                    TxtVersionPill.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                    TxtVersionPill.FontWeight = FontWeights.Normal;
                    BtnVersionUpdate.ToolTip = AppLang.T(
                        "Sürüm kontrolü yap",
                        "Check for updates");
                }
            }
            catch { }
        }

        private async void CheckForUpdatesSilentlyAsync()
        {
            try
            {
                await Task.Delay(1500);
                var result = await UpdateChecker.CheckForUpdateAsync();
                if (result != null)
                {
                    _availableUpdate = result;
                    UpdateVersionPillVisual();
                }
            }
            catch { }
        }

        private void BtnVersionUpdate_Click(object sender, RoutedEventArgs e)
        {
            ShowUpdateDialog();
        }

        public Window CreateUpdateDialog(bool autoCheckIfMissing)
        {
            string currentVer = UpdateChecker.GetCurrentVersionString();
            bool isMsi = UpdateChecker.IsMsiInstalled();

            var bgDark = new SolidColorBrush(Color.FromRgb(15, 17, 26));
            var headerBg = new SolidColorBrush(Color.FromRgb(20, 23, 36));
            var surfaceBg = new SolidColorBrush(Color.FromRgb(21, 24, 37));
            var borderSlate = new SolidColorBrush(Color.FromRgb(37, 42, 64));
            var textLight = new SolidColorBrush(Color.FromRgb(226, 232, 240));
            var textMuted = new SolidColorBrush(Color.FromRgb(138, 146, 166));
            var cyanAccent = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var greenBrush = new SolidColorBrush(Color.FromRgb(0, 230, 118));
            var redBrush = new SolidColorBrush(Color.FromRgb(248, 113, 113));
            var primaryBtnBg = new SolidColorBrush(Color.FromRgb(0, 180, 216));
            var toolBtnStyle = TryFindResource("ToolBtnStyle") as Style;
            var actionBtnStyle = TryFindResource("ActionBtnStyle") as Style;

            var dlg = new Window
            {
                Title = AppLang.T("CoreCare - Sürüm & Güncelleme", "CoreCare - Version & Updates"),
                Width = 490,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = false,
                Background = bgDark,
                ShowInTaskbar = false,
                WindowStartupLocation = IsLoaded ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
            };
            if (IsLoaded) dlg.Owner = this;
            if (Icon != null) dlg.Icon = Icon;

            var cts = new CancellationTokenSource();
            _updateDialog = dlg;
            dlg.Closed += delegate
            {
                try { cts.Cancel(); cts.Dispose(); } catch { }
                if (_updateDialog == dlg)
                    _updateDialog = null;
            };

            var titleText = new TextBlock
            {
                Text = AppLang.T("🚀 CoreCare Güncelleme Merkezi", "🚀 CoreCare Update Center"),
                Foreground = textLight,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };

            var closeBtn = new Button
            {
                Content = "✕",
                Width = 28,
                Height = 24,
                Background = Brushes.Transparent,
                Foreground = redBrush,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            closeBtn.Click += delegate { dlg.Close(); };

            var headerGrid = new Grid { Margin = new Thickness(16, 11, 10, 10) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(titleText, 0);
            Grid.SetColumn(closeBtn, 1);
            headerGrid.Children.Add(titleText);
            headerGrid.Children.Add(closeBtn);

            var headerBorder = new Border
            {
                Background = headerBg,
                BorderBrush = borderSlate,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = headerGrid
            };
            headerBorder.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs args)
            {
                if (args.LeftButton == MouseButtonState.Pressed)
                {
                    try { dlg.DragMove(); } catch { }
                }
            };

            var infoText = new TextBlock
            {
                Text = string.Format("{0}: v{1}   •   {2}: {3}",
                    AppLang.T("Mevcut Sürüm", "Current Version"),
                    currentVer,
                    AppLang.T("Paket Türü", "Package Type"),
                    isMsi ? AppLang.T("MSI Kurulum", "MSI Setup") : "Portable"),
                Foreground = textMuted,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var statusText = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = textLight,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };

            var notesBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = 165,
                Background = surfaceBg,
                Foreground = textLight,
                BorderBrush = borderSlate,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 10)
            };

            var progressBar = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Visibility = Visibility.Collapsed,
                Background = surfaceBg,
                Foreground = cyanAccent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var progressLabel = new TextBlock
            {
                FontSize = 11,
                Foreground = cyanAccent,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var btnCheck = new Button
            {
                Content = AppLang.T("🔄 Yeniden Kontrol Et", "🔄 Check Again"),
                Height = 32,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            if (toolBtnStyle != null) btnCheck.Style = toolBtnStyle;

            var btnAction = new Button
            {
                Content = isMsi
                    ? AppLang.T("⬇️ İndir ve Güncelle", "⬇️ Download & Update")
                    : AppLang.T("⬇️ Portable EXE İndir", "⬇️ Download Portable EXE"),
                Height = 32,
                Padding = new Thickness(14, 6, 14, 6),
                Background = primaryBtnBg,
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 8, 0)
            };
            if (actionBtnStyle != null) btnAction.Style = actionBtnStyle;

            string downloadedFilePath = null;
            var btnOpenFolder = new Button
            {
                Content = AppLang.T("📂 Klasörü Aç", "📂 Open Folder"),
                Height = 32,
                Padding = new Thickness(12, 6, 12, 6),
                Foreground = greenBrush,
                Visibility = Visibility.Collapsed
            };
            if (toolBtnStyle != null) btnOpenFolder.Style = toolBtnStyle;
            btnOpenFolder.Click += delegate
            {
                if (!string.IsNullOrWhiteSpace(downloadedFilePath) && File.Exists(downloadedFilePath))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", string.Format("/select,\"{0}\"", downloadedFilePath)) { UseShellExecute = true });
                    }
                    catch { }
                }
            };

            Action<UpdateCheckResult> renderResult = delegate(UpdateCheckResult r)
            {
                if (r == null)
                {
                    statusText.Foreground = textMuted;
                    statusText.Text = AppLang.T("GitHub sürümü kontrol ediliyor...", "Checking GitHub latest release...");
                    notesBox.Text = "";
                    btnAction.Visibility = Visibility.Collapsed;
                    return;
                }

                if (!r.Success)
                {
                    statusText.Foreground = textMuted;
                    statusText.Text = string.Format(AppLang.T("Sürüm kontrol edilemedi: {0}", "Update check failed: {0}"), r.ErrorMessage ?? "");
                    notesBox.Text = UpdateChecker.FormatReleaseNotesForDisplay(r.ReleaseNotes ?? "");
                    btnAction.Visibility = Visibility.Collapsed;
                }
                else if (r.HasUpdate)
                {
                    statusText.Foreground = redBrush;
                    statusText.Text = string.Format(
                        AppLang.T("✨ Yeni sürüm mevcut: v{0} (Mevcut: v{1})", "✨ New version available: v{0} (Current: v{1})"),
                        r.LatestVersion, r.CurrentVersion);
                    notesBox.Text = string.IsNullOrWhiteSpace(r.ReleaseNotes)
                        ? (r.ReleaseUrl ?? "")
                        : UpdateChecker.FormatReleaseNotesForDisplay(r.ReleaseNotes);

                    string dlUrl = isMsi ? r.MsiDownloadUrl : r.PortableDownloadUrl;
                    btnAction.Visibility = !string.IsNullOrWhiteSpace(dlUrl) ? Visibility.Visible : Visibility.Collapsed;
                }
                else
                {
                    statusText.Foreground = greenBrush;
                    statusText.Text = string.Format(
                        AppLang.T("✓ Uygulamanız güncel: v{0}", "✓ Your app is up to date: v{0}"),
                        r.CurrentVersion);
                    notesBox.Text = string.IsNullOrWhiteSpace(r.ReleaseNotes)
                        ? (r.ReleaseUrl ?? "")
                        : UpdateChecker.FormatReleaseNotesForDisplay(r.ReleaseNotes);
                    btnAction.Visibility = Visibility.Collapsed;
                }
            };

            Func<Task> runCheckAsync = async delegate
            {
                btnCheck.IsEnabled = false;
                btnAction.IsEnabled = false;
                statusText.Foreground = textMuted;
                statusText.Text = AppLang.T("GitHub üzerinden son sürüm kontrol ediliyor...", "Checking latest release on GitHub...");
                try
                {
                    _availableUpdate = await UpdateChecker.CheckForUpdateAsync(cts.Token);
                    renderResult(_availableUpdate);
                    UpdateVersionPillVisual();
                }
                catch (OperationCanceledException) { }
                finally
                {
                    btnCheck.IsEnabled = true;
                    btnAction.IsEnabled = true;
                }
            };

            btnCheck.Click += async delegate { await runCheckAsync(); };

            btnAction.Click += async delegate
            {
                var r = _availableUpdate;
                if (r == null || !r.HasUpdate) return;

                string url = isMsi ? r.MsiDownloadUrl : r.PortableDownloadUrl;
                string fileName = isMsi
                    ? (!string.IsNullOrWhiteSpace(r.MsiFileName) ? r.MsiFileName : string.Format("CoreCare_v{0}_Setup.msi", r.LatestVersion))
                    : (!string.IsNullOrWhiteSpace(r.PortableFileName) ? r.PortableFileName : string.Format("CoreCare_v{0}_Portable.exe", r.LatestVersion));

                if (string.IsNullOrWhiteSpace(url)) return;

                string destPath;
                if (isMsi)
                {
                    string updatesDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "CoreCare", "Updates");
                    destPath = Path.Combine(updatesDir, fileName);
                }
                else
                {
                    bool isZip = fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
                    var sfd = new Microsoft.Win32.SaveFileDialog
                    {
                        Title = isZip ? AppLang.T("Portable ZIP Kayıt Konumu", "Save Portable ZIP") : AppLang.T("Portable EXE Kayıt Konumu", "Save Portable EXE"),
                        FileName = fileName,
                        Filter = isZip ? "ZIP Archive (*.zip)|*.zip" : "Executable (*.exe)|*.exe",
                        DefaultExt = isZip ? ".zip" : ".exe"
                    };
                    if (sfd.ShowDialog(dlg) != true || string.IsNullOrWhiteSpace(sfd.FileName))
                        return;
                    destPath = sfd.FileName;
                }

                btnCheck.IsEnabled = false;
                btnAction.IsEnabled = false;
                btnOpenFolder.Visibility = Visibility.Collapsed;
                progressBar.Visibility = Visibility.Visible;
                progressLabel.Visibility = Visibility.Visible;
                progressLabel.Foreground = cyanAccent;
                progressBar.Value = 0;
                progressLabel.Text = AppLang.T("İndiriliyor: %0", "Downloading: 0%");

                try
                {
                    Action<double> progress = delegate(double pct)
                    {
                        dlg.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            progressBar.Value = pct;
                            progressLabel.Text = string.Format(AppLang.T("İndiriliyor: %{0:F0}", "Downloading: {0:F0}%"), pct);
                        }));
                    };

                    await UpdateChecker.DownloadFileAsync(url, destPath, progress, cts.Token);
                    downloadedFilePath = destPath;

                    if (isMsi)
                    {
                        progressLabel.Text = AppLang.T("Kurulum başlatılıyor...", "Launching installer...");
                        Process.Start(new ProcessStartInfo("msiexec.exe", string.Format("/i \"{0}\" /passive /norestart MSIRMSHUTDOWN=1", destPath)) { UseShellExecute = true });
                        dlg.Close();
                        ForceShutdownForInstaller();
                        return;
                    }
                    else
                    {
                        progressLabel.Foreground = greenBrush;
                        progressLabel.Text = string.Format(AppLang.T("İndirme tamamlandı: {0}", "Download complete: {0}"), destPath);
                        btnOpenFolder.Visibility = Visibility.Visible;
                        TxtStatusSummary.Text = AppLang.T("Portable güncelleme indirildi.", "Portable update downloaded.");
                        AppSound.Play(AppSoundKind.Success);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    progressLabel.Foreground = redBrush;
                    progressLabel.Text = string.Format(AppLang.T("İndirme hatası: {0}", "Download error: {0}"), ex.Message);
                }
                finally
                {
                    btnCheck.IsEnabled = true;
                    btnAction.IsEnabled = true;
                }
            };

            var buttonsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            buttonsPanel.Children.Add(btnCheck);
            buttonsPanel.Children.Add(btnAction);
            buttonsPanel.Children.Add(btnOpenFolder);

            var bodyStack = new StackPanel { Margin = new Thickness(16, 14, 16, 16) };
            bodyStack.Children.Add(infoText);
            bodyStack.Children.Add(statusText);
            bodyStack.Children.Add(notesBox);
            bodyStack.Children.Add(progressBar);
            bodyStack.Children.Add(progressLabel);
            bodyStack.Children.Add(buttonsPanel);

            var rootStack = new StackPanel();
            rootStack.Children.Add(headerBorder);
            rootStack.Children.Add(bodyStack);

            dlg.Content = new Border
            {
                Background = bgDark,
                BorderBrush = cyanAccent,
                BorderThickness = new Thickness(1),
                Child = rootStack
            };

            renderResult(_availableUpdate);
            dlg.KeyDown += delegate(object s, KeyEventArgs args)
            {
                if (args.Key == Key.Escape)
                    dlg.Close();
            };

            if (autoCheckIfMissing && (_availableUpdate == null || !_availableUpdate.Success))
            {
                dlg.Loaded += async delegate { await runCheckAsync(); };
            }

            return dlg;
        }

        private void ShowUpdateDialog()
        {
            if (_updateDialog != null)
            {
                _updateDialog.Activate();
                return;
            }

            var dlg = CreateUpdateDialog(true);
            dlg.Show();
            dlg.Activate();
        }

        private void BtnLangToggle_Click(object sender, RoutedEventArgs e)
        {
            AppLang.ToggleLanguage();
        }

        private void ApplySoundButtonVisual()
        {
            if (BtnSoundToggle == null) return;
            bool muted = AppSound.IsMuted;
            BtnSoundToggle.Content = muted ? "🔇" : "🔊";
            BtnSoundToggle.Foreground = muted
                ? new SolidColorBrush(Color.FromRgb(148, 163, 184))
                : new SolidColorBrush(Color.FromRgb(226, 232, 240));
            BtnSoundToggle.ToolTip = muted
                ? AppLang.T("Bildirim sesleri kapalı — açmak için tıklayın", "Notification sounds muted — click to enable")
                : AppLang.T("Bildirim sesleri açık — sessize almak için tıklayın", "Notification sounds enabled — click to mute");
        }

        private void BtnSoundToggle_Click(object sender, RoutedEventArgs e)
        {
            AppLang.ToggleSound();
            ApplySoundButtonVisual();
            if (!AppSound.IsMuted)
                AppSound.Play(AppSoundKind.Info);
        }

        private void ApplyFilterButtonVisual()
        {
            if (BtnFilterNonEmpty == null) return;
            BtnFilterNonEmpty.Content = AppLang.T("🎯 Yalnızca Dolu Olanlar", "🎯 Non-Empty Only");
            BtnFilterNonEmpty.ToolTip = AppLang.T(
                "Ön analiz sonucuna göre yalnızca silinebilir verisi olan modülleri göster / tümünü göster",
                "Toggle showing only modules with reclaimable data from Dry-Run analysis");
            if (_filterNonEmptyOnly)
            {
                BtnFilterNonEmpty.Background = new SolidColorBrush(Color.FromArgb(45, 0, 210, 255));
                BtnFilterNonEmpty.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
                BtnFilterNonEmpty.Foreground = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            }
            else
            {
                BtnFilterNonEmpty.ClearValue(Button.BackgroundProperty);
                BtnFilterNonEmpty.ClearValue(Button.BorderBrushProperty);
                BtnFilterNonEmpty.ClearValue(Button.ForegroundProperty);
            }
        }

        public void SwitchNav(string navKey)
        {
            SetActiveNav(navKey);
        }

        private void SetActiveNav(string navKey)
        {
            if (string.IsNullOrEmpty(navKey)) navKey = "cleanup";
            _activeNav = navKey;

            ViewCleanup.Visibility = navKey == "cleanup" ? Visibility.Visible : Visibility.Collapsed;
            ViewRam.Visibility = navKey == "ram" ? Visibility.Visible : Visibility.Collapsed;
            ViewRemnants.Visibility = navKey == "remnants" ? Visibility.Visible : Visibility.Collapsed;
            ViewWinget.Visibility = navKey == "winget" ? Visibility.Visible : Visibility.Collapsed;
            ViewRestorePoints.Visibility = navKey == "restorepoints" ? Visibility.Visible : Visibility.Collapsed;

            NavBarCleanup.Visibility = navKey == "cleanup" ? Visibility.Visible : Visibility.Collapsed;
            NavBarRam.Visibility = navKey == "ram" ? Visibility.Visible : Visibility.Collapsed;
            NavBarRemnants.Visibility = navKey == "remnants" ? Visibility.Visible : Visibility.Collapsed;
            NavBarWinget.Visibility = navKey == "winget" ? Visibility.Visible : Visibility.Collapsed;
            NavBarRestorePoints.Visibility = navKey == "restorepoints" ? Visibility.Visible : Visibility.Collapsed;

            var activeBg = new SolidColorBrush(Color.FromRgb(23, 33, 53));
            Button[] inlineNavs = new Button[] { NavCleanup, NavRam, NavRemnants, NavWinget, NavRestorePoints };
            foreach (var b in inlineNavs)
            {
                if (b == null) continue;
                bool isSel = string.Equals(b.Tag as string, navKey, StringComparison.OrdinalIgnoreCase);
                b.Background = isSel ? activeBg : Brushes.Transparent;
                b.Foreground = isSel ? Brushes.White : new SolidColorBrush(Color.FromRgb(148, 163, 184));
                b.FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Medium;
            }

            if (navKey == "ram")
                RefreshRamSnapshot();
            else if (navKey == "restorepoints")
            {
                var _ignored = RefreshRestorePointsAsync();
            }
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            string key = btn.Tag as string;
            if (string.IsNullOrEmpty(key)) return;

            if (key == "cleanup" || key == "ram" || key == "remnants" || key == "winget" || key == "restorepoints")
            {
                if (_isBusy) return;
                SetActiveNav(key);
            }
            else if (key == "uninstaller")
                BtnUninstaller_Click(sender, e);
            else if (key == "debloat")
                BtnWindowsDebloat_Click(sender, e);
            else if (key == "largefiles")
                BtnLargeFiles_Click(sender, e);
            else if (key == "repair")
                BtnSystemRepair_Click(sender, e);
            else if (key == "schedule")
                BtnSchedule_Click(sender, e);
        }

        private void BtnPowerMenu_Click(object sender, RoutedEventArgs e)
        {
            PowerMenuPopup.IsOpen = !PowerMenuPopup.IsOpen;
        }

        private void BtnFilterNonEmpty_Click(object sender, RoutedEventArgs e)
        {
            _filterNonEmptyOnly = !_filterNonEmptyOnly;
            foreach (var s in Steps)
            {
                s.IsVisibleInList = !_filterNonEmptyOnly || s.HasReclaimableData;
            }
            ApplyFilterButtonVisual();
            int shown = Steps.Count(s => s.IsVisibleInList);
            TxtStatusSummary.Text = _filterNonEmptyOnly
                ? string.Format(AppLang.T("Filtre aktif: Yalnızca verisi olan {0} modül gösteriliyor.", "Filter active: Showing {0} non-empty modules."), shown)
                : AppLang.T("Tüm temizlik modülleri gösteriliyor.", "Showing all cleanup modules.");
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
                    AddActivityLog(level, msg);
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

        private void AddActivityLog(string level, string message)
        {
            if (ActivityLogs == null || string.IsNullOrWhiteSpace(message)) return;
            string cleaned = message.Trim();

            if (IsDividerLine(cleaned)) return;

            string effectiveLevel = level ?? "INFO";
            cleaned = StripLeadingRawTag(cleaned, ref effectiveLevel);
            if (string.IsNullOrWhiteSpace(cleaned)) return;

            if (ActivityLogs.Count >= 500)
                ActivityLogs.RemoveAt(0);

            var entry = ActivityLogEntry.Create(effectiveLevel, cleaned);
            ActivityLogs.Add(entry);
            try { ActivityLogList.ScrollIntoView(entry); } catch { }
        }

        private static bool IsDividerLine(string s)
        {
            if (s.Length < 3) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '-' && c != '=' && c != '*' && c != '_')
                    return false;
            }
            return true;
        }

        private static string StripLeadingRawTag(string text, ref string level)
        {
            string[] prefixes = new string[]
            {
                "[SUCCESS]", "[INFO]", "[WARN]", "[WARNING]", "[UYARI]",
                "[ERROR]", "[HATA]", "[ARINDIRMA]", "[DEBLOAT]",
                "[SİSTEM]", "[SYSTEM]", "[WINGET HATA]", "[WINGET ERROR]", "[WINGET]"
            };
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (text.StartsWith(prefixes[i], StringComparison.OrdinalIgnoreCase))
                    {
                        string tag = prefixes[i];
                        if (tag.IndexOf("SUCCESS", StringComparison.OrdinalIgnoreCase) >= 0) level = "SUCCESS";
                        else if (tag.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 tag.IndexOf("UYARI", StringComparison.OrdinalIgnoreCase) >= 0) level = "WARN";
                        else if (tag.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 tag.IndexOf("HATA", StringComparison.OrdinalIgnoreCase) >= 0) level = "ERROR";

                        text = text.Substring(tag.Length).Trim();
                        changed = true;
                        break;
                    }
                }
            }
            return text;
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
            _filterNonEmptyOnly = false;
            BtnFilterNonEmpty.Visibility = Visibility.Collapsed;
            ApplyFilterButtonVisual();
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
                step.IsVisibleInList = true;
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
                    TxtStatusSummary.Text = AppLang.T("Temizlik kullanıcı tarafından durduruldu.", "Cleanup stopped by user.");
                    AppSound.Play(AppSoundKind.Warning);
                }
                else
                {
                    if (!string.IsNullOrEmpty(freedSpace))
                    {
                        TxtFreedDisk.Text = string.Format(AppLang.T("Kazanılan: {0}", "Freed: {0}"), freedSpace);
                        FreedDiskBadge.Visibility = Visibility.Visible;
                    }
                    TxtStatusSummary.Text = AppLang.T("Temizlik tamamlandı.", "Cleanup completed.");
                    AppSound.Play(AppSoundKind.Success);
                }
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", ex.Message);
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
            _filterNonEmptyOnly = false;
            BtnFilterNonEmpty.Visibility = Visibility.Collapsed;
            ApplyFilterButtonVisual();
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
                step.IsVisibleInList = true;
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

                    bool anyNonEmpty = Steps.Any(s => s.HasReclaimableData);
                    BtnFilterNonEmpty.Visibility = anyNonEmpty ? Visibility.Visible : Visibility.Collapsed;
                    ApplyFilterButtonVisual();

                    TxtStatusSummary.Text = AppLang.T(
                        "Ön analiz tamamlandı (salt okunur).",
                        "Dry-run analysis completed (read-only).");
                    AppSound.Play(AppSoundKind.Info);
                }
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Ön analiz hatası: ", "Dry-run error: ") + ex.Message);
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
            NavCleanup.IsEnabled = enabled;
            NavRam.IsEnabled = enabled;
            NavRemnants.IsEnabled = enabled;
            NavWinget.IsEnabled = enabled;
            NavUninstaller.IsEnabled = enabled;
            NavDebloat.IsEnabled = enabled;
            NavLargeFiles.IsEnabled = enabled;
            NavSystemRepair.IsEnabled = enabled;
            NavSchedule.IsEnabled = enabled;
            NavRestorePoints.IsEnabled = enabled;

            BtnAnalyze.IsEnabled = enabled;
            BtnStartCleanup.IsEnabled = enabled;
            BtnRefreshRam.IsEnabled = enabled;
            BtnPurgeRam.IsEnabled = enabled;
            BtnOpenIgnoreList.IsEnabled = enabled;
            BtnRemnantCleaner.IsEnabled = enabled;
            BtnWinget.IsEnabled = enabled;
            BtnRefreshRestorePoints.IsEnabled = enabled;
            BtnCreateRestorePoint.IsEnabled = enabled;
        }

        private void BtnUninstaller_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);

            AddActivityLog("INFO", AppLang.T("Program Kaldırıcı penceresi açıldı.", "Program Uninstaller window opened."));
            TxtStatusSummary.Text = AppLang.T("Program Kaldırıcı penceresi açık...", "Program Uninstaller window is open...");

            try
            {
                var win = new UninstallerWindow(_engine);
                win.Owner = this;
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Program Kaldırıcı açılamadı: ", "Failed to open Program Uninstaller: ") + ex.Message);
                AppDialog.ShowError(this,
                    AppLang.T("Pencere Hatası", "Window Error"),
                    AppLang.T("Program Kaldırıcı penceresi açılırken hata oluştu.", "An error occurred while opening Program Uninstaller."),
                    ex.Message);
            }
            finally
            {
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }
        }

        private void BtnLargeFiles_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);

            AddActivityLog("INFO", AppLang.T("Büyük Dosya Bulucu penceresi açıldı.", "Large File Finder window opened."));
            TxtStatusSummary.Text = AppLang.T("Büyük Dosya Bulucu penceresi açık...", "Large File Finder window is open...");

            try
            {
                var win = new LargeFileFinderWindow(_engine);
                win.Owner = this;
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Büyük Dosya Bulucu açılamadı: ", "Failed to open Large File Finder: ") + ex.Message);
                AppDialog.ShowError(this,
                    AppLang.T("Pencere Hatası", "Window Error"),
                    AppLang.T("Büyük Dosya Bulucu açılırken hata oluştu.", "An error occurred while opening Large File Finder."),
                    ex.Message);
            }
            finally
            {
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }
        }

        private void BtnSystemRepair_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            BtnStartCleanup.IsEnabled = false;
            SetToolsEnabled(false);

            AddActivityLog("INFO", AppLang.T("Sistem Onarım Araçları penceresi açıldı.", "System Repair Tools window opened."));
            TxtStatusSummary.Text = AppLang.T("Sistem Onarım Araçları penceresi açık...", "System Repair Tools window is open...");

            try
            {
                var win = new SystemRepairWindow(_engine);
                win.Owner = this;
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Sistem Onarım Araçları açılamadı: ", "Failed to open System Repair Tools: ") + ex.Message);
                AppDialog.ShowError(this,
                    AppLang.T("Pencere Hatası", "Window Error"),
                    AppLang.T("Sistem Onarım Araçları açılırken hata oluştu.", "An error occurred while opening System Repair Tools."),
                    ex.Message);
            }
            finally
            {
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }
        }

        private void RefreshRamSnapshot()
        {
            var snap = MemoryOptimizer.GetMemorySnapshot();
            if (TxtRamActiveValue == null) return;
            TxtRamActiveValue.Text = CleanUpEngine.FormatBytes(snap.UsedBytes);
            TxtRamStandbyValue.Text = CleanUpEngine.FormatBytes(snap.StandbyCacheBytes);
            TxtRamFreeValue.Text = CleanUpEngine.FormatBytes(snap.FreeBytes);
            RamUsageBar.Value = snap.UsedPercent;
            TxtRamTotalSummary.Text = string.Format("{0} / {1} (%{2})",
                CleanUpEngine.FormatBytes(snap.UsedBytes),
                CleanUpEngine.FormatBytes(snap.TotalBytes),
                snap.UsedPercent);
        }

        private void BtnRefreshRam_Click(object sender, RoutedEventArgs e)
        {
            RefreshRamSnapshot();
            TxtRamLastResult.Text = AppLang.T("Bellek değerleri güncellendi.", "Memory metrics refreshed.");
        }

        private async void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = AppLang.T("RAM Standby önbelleği boşaltılıyor...", "Purging Standby RAM cache...");
            TxtRamLastResult.Text = AppLang.T("Standby önbellek listesi temizleniyor...", "Flushing Standby RAM list...");

            try
            {
                var res = await _engine.PurgeStandbyMemoryAsync();
                RefreshRamSnapshot();
                if (res.Success)
                {
                    TxtStatusSummary.Text = AppLang.T("Standby RAM temizlendi.", "Standby RAM cleared.");
                    TxtRamLastResult.Text = res.Message;
                    TxtFreedDisk.Text = res.FreedBytes > 0
                        ? string.Format(AppLang.T("RAM: {0} boşaltıldı", "RAM: {0} purged"), CleanUpEngine.FormatBytes(res.FreedBytes))
                        : AppLang.T("RAM: Standby temizlendi", "RAM: Standby cleared");
                    FreedDiskBadge.Visibility = Visibility.Visible;
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    TxtStatusSummary.Text = res.Message;
                    TxtRamLastResult.Text = res.Message;
                    AppDialog.ShowWarning(this, AppLang.T("RAM Boşaltılamadı", "RAM Purge Failed"), res.Message);
                }
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Standby RAM hatası: ", "RAM purge error: ") + ex.Message);
                AppDialog.ShowError(this, AppLang.T("RAM Boşaltma Hatası", "RAM Purge Error"), AppLang.T("Standby RAM boşaltılırken hata oluştu.", "Error while purging Standby RAM."), ex.Message);
            }
            finally
            {
                _isBusy = false;
                SetToolsEnabled(true);
            }
        }

        private void SetStepsSelectionEnabled(bool enabled)
        {
            StepsListControl.IsEnabled = enabled;
            BtnFilterNonEmpty.IsEnabled = enabled;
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

            AddActivityLog("INFO", AppLang.T("Windows Arındırma penceresi açıldı.", "Windows Debloat window opened."));
            TxtStatusSummary.Text = AppLang.T("Windows Arındırma penceresi açık...", "Windows Debloat window is open...");

            try
            {
                var debloatWindow = new DebloatWindow(_engine);
                debloatWindow.Owner = this;
                debloatWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Windows Arındırma açılamadı: ", "Failed to open Windows Debloat: ") + ex.Message);
                AppDialog.ShowError(this,
                    AppLang.T("Pencere Hatası", "Window Error"),
                    AppLang.T("Windows Arındırma penceresi açılırken hata oluştu.", "An error occurred while opening Windows Debloat."),
                    ex.Message);
            }
            finally
            {
                BtnStartCleanup.IsEnabled = true;
                SetToolsEnabled(true);
                TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
            }
        }

        private void BtnOpenIgnoreList_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var win = new RemnantIgnoreListWindow();
                win.Owner = this;
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Pencere Hatası", "Window Error"), ex.Message);
            }
        }

        private async void BtnRemnantCleaner_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            BtnRemnantCleaner.Visibility = Visibility.Collapsed;
            BtnStopRemnantScan.Visibility = Visibility.Visible;
            RemnantProgressBar.Visibility = Visibility.Visible;
            BtnStartCleanup.Visibility = Visibility.Collapsed;
            BtnStopCleanup.Visibility = Visibility.Visible;
            SetToolsEnabled(false);
            SetStepsSelectionEnabled(false);

            MainProgressBar.IsIndeterminate = true;
            TxtProgressPercent.Text = "...";
            string startMsg = AppLang.T("Kalıntı taraması başlatılıyor (salt okunur)...", "Starting remnant scan (read-only)...");
            TxtCurrentStep.Text = startMsg;
            TxtRemnantScanStatus.Text = startMsg;
            TxtStatusSummary.Text = AppLang.T("Sistem envanteri ve kalıntılar taranıyor...", "Scanning system inventory and remnants...");

            _cts = new CancellationTokenSource();

            try
            {
                var scanner = _engine.CreateRemnantScanner();
                var scanResult = await scanner.ScanAsync(delegate(string status)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        TxtCurrentStep.Text = status;
                        TxtRemnantScanStatus.Text = status;
                        TxtStatusSummary.Text = status;
                    }));
                }, _cts.Token);

                MainProgressBar.IsIndeterminate = false;
                MainProgressBar.Value = 100;
                TxtProgressPercent.Text = "100%";
                string foundSummary = string.Format(
                    AppLang.T("Tarama tamamlandı: {0} olası kalıntı ({1}).", "Scan complete: {0} potential remnants ({1})."),
                    scanResult.Items.Count, CleanUpEngine.FormatBytes(scanResult.TotalSizeBytes));
                TxtCurrentStep.Text = foundSummary;
                TxtRemnantScanStatus.Text = foundSummary;
                TxtStatusSummary.Text = AppLang.T("Kalıntı önizleme penceresi açık...", "Remnant review window is open...");

                _isBusy = false;
                BtnRemnantCleaner.Visibility = Visibility.Visible;
                BtnStopRemnantScan.Visibility = Visibility.Collapsed;
                RemnantProgressBar.Visibility = Visibility.Collapsed;
                BtnStartCleanup.Visibility = Visibility.Visible;
                BtnStopCleanup.Visibility = Visibility.Collapsed;

                var reviewWindow = new RemnantReviewWindow(scanner, scanResult);
                reviewWindow.Owner = this;
                bool? cleaned = reviewWindow.ShowDialog();

                if (cleaned == true && reviewWindow.CleanResult != null)
                {
                    var cr = reviewWindow.CleanResult;
                    if (cr.FreedBytes > 0)
                    {
                        TxtFreedDisk.Text = string.Format(AppLang.T("Kazanılan: {0}", "Freed: {0}"), CleanUpEngine.FormatBytes(cr.FreedBytes));
                        FreedDiskBadge.Visibility = Visibility.Visible;
                    }
                    string doneText = string.Format(
                        AppLang.T("Kalıntı temizliği tamamlandı: {0} klasör, {1} Registry silindi.",
                                  "Remnant cleanup complete: {0} folders, {1} Registry keys removed."),
                        cr.DeletedFolderCount, cr.DeletedRegistryCount);
                    TxtRemnantLastResult.Text = doneText;
                    TxtStatusSummary.Text = doneText;
                }
                else
                {
                    TxtRemnantLastResult.Text = foundSummary;
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("Kalıntı taraması tamamlandı ({0} öğe).", "Remnant scan complete ({0} items)."),
                        scanResult.Items.Count);
                }
            }
            catch (OperationCanceledException)
            {
                AddActivityLog("WARN", AppLang.T("Kalıntı taraması kullanıcı tarafından durduruldu.", "Remnant scan cancelled by user."));
                TxtCurrentStep.Text = AppLang.T("Kalıntı taraması durduruldu.", "Remnant scan stopped.");
                TxtRemnantScanStatus.Text = AppLang.T("Kalıntı taraması durduruldu.", "Remnant scan stopped.");
                TxtStatusSummary.Text = AppLang.T("Kalıntı taraması durduruldu.", "Remnant scan stopped.");
                AppSound.Play(AppSoundKind.Warning);
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Kalıntı tarama hatası: ", "Remnant scan error: ") + ex.Message);
                TxtStatusSummary.Text = AppLang.T("Kalıntı taraması sırasında hata oluştu.", "Error occurred during remnant scan.");
                AppDialog.ShowError(this,
                    AppLang.T("Tarama Hatası", "Scan Error"),
                    AppLang.T("Kalıntı taraması sırasında bir hata oluştu.", "An error occurred during the remnant scan."),
                    ex.Message);
            }
            finally
            {
                _isBusy = false;
                MainProgressBar.IsIndeterminate = false;
                RemnantProgressBar.Visibility = Visibility.Collapsed;
                BtnRemnantCleaner.Visibility = Visibility.Visible;
                BtnStopRemnantScan.Visibility = Visibility.Collapsed;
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

        private void BtnStopCleanup_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
                AddActivityLog("WARN", AppLang.T("Durdurma isteği gönderildi...", "Stop requested..."));
                TxtStatusSummary.Text = AppLang.T("İşlemler durduruluyor...", "Stopping operations...");
            }
        }

        private bool EnsureRestoreAdmin()
        {
            bool isAdmin = CleanUpEngine.IsAdministrator();
            RestoreAdminNotice.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
            return isAdmin;
        }

        public async Task RefreshRestorePointsAsync()
        {
            RestoreProgressBar.Visibility = Visibility.Visible;
            TxtRestoreEmptyState.Visibility = Visibility.Collapsed;
            EnsureRestoreAdmin();

            try
            {
                var res = await SystemRestoreManager.LoadRestorePointsAsync();
                RestorePoints.Clear();
                if (res.RequiresAdmin)
                {
                    RestoreAdminNotice.Visibility = Visibility.Visible;
                    TxtRestoreEmptyState.Text = res.ErrorMessage;
                    TxtRestoreEmptyState.Visibility = Visibility.Visible;
                    return;
                }

                RestoreAdminNotice.Visibility = Visibility.Collapsed;
                if (res.Points != null)
                {
                    foreach (var p in res.Points)
                        RestorePoints.Add(p);
                }

                TxtRestoreEmptyState.Visibility = RestorePoints.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (!res.Success && !string.IsNullOrWhiteSpace(res.ErrorMessage))
                    TxtStatusSummary.Text = res.ErrorMessage;
                else
                    TxtStatusSummary.Text = string.Format(AppLang.T("{0} sistem geri yükleme noktası listelendi.", "{0} system restore points loaded."), RestorePoints.Count);
            }
            finally
            {
                RestoreProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private void TxtRestorePointDesc_TextChanged(object sender, TextChangedEventArgs e)
        {
            TxtRestoreDescPlaceholder.Visibility = string.IsNullOrEmpty(TxtRestorePointDesc.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private async void BtnRefreshRestorePoints_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            await RefreshRestorePointsAsync();
        }

        private async void BtnCreateRestorePoint_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (!EnsureRestoreAdmin())
            {
                AppDialog.ShowWarning(this,
                    AppLang.T("Yönetici Yetkisi Gerekli", "Administrator Required"),
                    AppLang.T("Geri Yükleme Noktası oluşturmak için Yönetici yetkisi gerekir.", "Administrator privileges are required to create a Restore Point."));
                return;
            }

            _isBusy = true;
            SetToolsEnabled(false);
            RestoreProgressBar.Visibility = Visibility.Visible;
            TxtStatusSummary.Text = AppLang.T("Sistem Geri Yükleme Noktası oluşturuluyor...", "Creating System Restore Point...");
            AddActivityLog("INFO", AppLang.T("Sistem Geri Yükleme Noktası oluşturuluyor...", "Creating System Restore Point..."));

            try
            {
                var op = await SystemRestoreManager.CreateRestorePointAsync(TxtRestorePointDesc.Text);
                if (op.Success)
                {
                    TxtRestorePointDesc.Clear();
                    AddActivityLog("SUCCESS", op.Message);
                    TxtStatusSummary.Text = op.Message;
                    AppSound.Play(AppSoundKind.Success);
                    await RefreshRestorePointsAsync();
                    AppDialog.ShowSuccess(this,
                        AppLang.T("Geri Yükleme Noktası Oluşturuldu", "Restore Point Created"),
                        op.Message);
                }
                else
                {
                    AddActivityLog("WARN", op.Message);
                    TxtStatusSummary.Text = AppLang.T("Geri yükleme noktası oluşturulamadı.", "Could not create Restore Point.");
                    AppSound.Play(AppSoundKind.Warning);
                    AppDialog.ShowWarning(this,
                        AppLang.T("Oluşturulamadı", "Creation Failed"),
                        op.Message);
                }
            }
            finally
            {
                _isBusy = false;
                RestoreProgressBar.Visibility = Visibility.Collapsed;
                SetToolsEnabled(true);
            }
        }

        private async void BtnApplyRestorePoint_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as SystemRestorePointItem : null;
            if (item == null) return;

            if (!EnsureRestoreAdmin()) return;

            string msg = string.Format(AppLang.T(
                "Windows sistemi şu geri yükleme noktasına döndürülecektir:\n\n#{0} • {1} ({2})\n\nBilgisayar hemen yeniden başlatılacak ve geri yükleme başlayacaktır. Açık dosyalarınızı kaydettiğinizden emin olun.",
                "Windows will restore to this point:\n\n#{0} • {1} ({2})\n\nYour PC will restart immediately to apply the restore. Save all open work before continuing."),
                item.SequenceNumber, item.Description, item.CreationTimeFormatted);

            if (!AppDialog.Confirm(this,
                AppLang.T("Sistemi Geri Yükle", "Restore System"),
                msg,
                AppLang.T("⏪ Geri Yükle ve Yeniden Başlat", "⏪ Restore & Restart"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            _isBusy = true;
            SetToolsEnabled(false);
            RestoreProgressBar.Visibility = Visibility.Visible;
            TxtStatusSummary.Text = AppLang.T("Sistem geri yükleme başlatılıyor...", "Queueing system restore...");

            try
            {
                var op = await SystemRestoreManager.StartRestoreAsync(item.SequenceNumber);
                if (op.Success)
                {
                    AddActivityLog("SUCCESS", op.Message);
                    TxtStatusSummary.Text = op.Message;
                    try { Process.Start("shutdown", "/r /t 3"); } catch { }
                    ForceShutdownForInstaller();
                }
                else
                {
                    AddActivityLog("ERROR", op.Message);
                    TxtStatusSummary.Text = op.Message;
                    AppDialog.ShowError(this, AppLang.T("Geri Yükleme Hatası", "Restore Failed"), op.Message);
                }
            }
            finally
            {
                _isBusy = false;
                RestoreProgressBar.Visibility = Visibility.Collapsed;
                SetToolsEnabled(true);
            }
        }

        private async void BtnDeleteRestorePoint_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as SystemRestorePointItem : null;
            if (item == null) return;

            if (!EnsureRestoreAdmin()) return;

            string msg = string.Format(AppLang.T(
                "#{0} • '{1}' ({2}) geri yükleme noktası kalıcı olarak silinecektir.",
                "Restore point #{0} • '{1}' ({2}) will be deleted permanently."),
                item.SequenceNumber, item.Description, item.CreationTimeFormatted);

            if (!AppDialog.Confirm(this,
                AppLang.T("Geri Yükleme Noktasını Sil", "Delete Restore Point"),
                msg,
                AppLang.T("🗑️ Sil", "🗑️ Delete"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            _isBusy = true;
            SetToolsEnabled(false);
            RestoreProgressBar.Visibility = Visibility.Visible;

            try
            {
                var op = await SystemRestoreManager.DeleteRestorePointAsync(item.SequenceNumber);
                if (op.Success)
                {
                    RestorePoints.Remove(item);
                    TxtRestoreEmptyState.Visibility = RestorePoints.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    AddActivityLog("SUCCESS", op.Message);
                    TxtStatusSummary.Text = op.Message;
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    AddActivityLog("WARN", op.Message);
                    AppSound.Play(AppSoundKind.Warning);
                    AppDialog.ShowWarning(this, AppLang.T("Silinemedi", "Delete Failed"), op.Message);
                }
            }
            finally
            {
                _isBusy = false;
                RestoreProgressBar.Visibility = Visibility.Collapsed;
                SetToolsEnabled(true);
            }
        }

        private async void BtnWinget_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            BtnWinget.Visibility = Visibility.Collapsed;
            BtnStopWinget.Visibility = Visibility.Visible;
            WingetProgressBar.Visibility = Visibility.Visible;
            BtnStartCleanup.Visibility = Visibility.Collapsed;
            BtnStopCleanup.Visibility = Visibility.Visible;
            SetToolsEnabled(false);
            SetStepsSelectionEnabled(false);

            string startMsg = AppLang.T("Winget uygulama güncellemeleri kontrol ediliyor...", "Checking Winget application updates...");
            TxtWingetStatus.Text = startMsg;
            TxtStatusSummary.Text = AppLang.T("Winget uygulamaları güncelleniyor...", "Updating apps via Winget...");

            AddActivityLog("INFO", startMsg);
            WingetLogs.Add(ActivityLogEntry.Create("INFO", startMsg));

            _cts = new CancellationTokenSource();

            try
            {
                await _engine.RunWingetUpgradeAsync(delegate(string line)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        AddActivityLog("INFO", line);
                        if (WingetLogs.Count >= 400) WingetLogs.RemoveAt(0);
                        var entry = ActivityLogEntry.Create("INFO", line);
                        WingetLogs.Add(entry);
                        try { WingetLogList.ScrollIntoView(entry); } catch { }
                    }));
                }, _cts.Token);
                string doneMsg = AppLang.T("Winget güncelleme tamamlandı.", "Winget updates completed.");
                TxtWingetStatus.Text = doneMsg;
                TxtStatusSummary.Text = doneMsg;
                WingetLogs.Add(ActivityLogEntry.Create("SUCCESS", doneMsg));
                AppSound.Play(AppSoundKind.Success);
            }
            catch (OperationCanceledException)
            {
                string stopMsg = AppLang.T("Winget güncellemesi kullanıcı tarafından durduruldu.", "Winget update cancelled by user.");
                AddActivityLog("WARN", stopMsg);
                WingetLogs.Add(ActivityLogEntry.Create("WARN", stopMsg));
                TxtWingetStatus.Text = stopMsg;
                TxtStatusSummary.Text = AppLang.T("Winget güncellemesi durduruldu.", "Winget update stopped.");
                AppSound.Play(AppSoundKind.Warning);
            }
            catch (Exception ex)
            {
                string errMsg = AppLang.T("Winget hatası: ", "Winget error: ") + ex.Message;
                AddActivityLog("ERROR", errMsg);
                WingetLogs.Add(ActivityLogEntry.Create("ERROR", errMsg));
                TxtWingetStatus.Text = errMsg;
            }
            finally
            {
                _isBusy = false;
                WingetProgressBar.Visibility = Visibility.Collapsed;
                BtnWinget.Visibility = Visibility.Visible;
                BtnStopWinget.Visibility = Visibility.Collapsed;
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

        private void BtnClearWingetLog_Click(object sender, RoutedEventArgs e)
        {
            WingetLogs.Clear();
            WingetLogs.Add(ActivityLogEntry.Create("INFO", AppLang.T("Winget günlüğü temizlendi.", "Winget log cleared.")));
        }

        private void BtnRestartPC_Click(object sender, RoutedEventArgs e)
        {
            PowerMenuPopup.IsOpen = false;
            if (AppDialog.Confirm(this,
                AppLang.T("Bilgisayarı Yeniden Başlat", "Restart Computer"),
                AppLang.T("Bilgisayarınız hemen yeniden başlatılacak. Tüm açık çalışmalarınızı kaydettiğinizden emin olun.",
                          "Your computer will restart immediately. Make sure all open work is saved."),
                AppLang.T("🔄 Yeniden Başlat", "🔄 Restart"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
            {
                Process.Start("shutdown", "/r /t 0");
            }
        }

        private void BtnShutdownPC_Click(object sender, RoutedEventArgs e)
        {
            PowerMenuPopup.IsOpen = false;
            if (AppDialog.Confirm(this,
                AppLang.T("Bilgisayarı Kapat", "Shut Down Computer"),
                AppLang.T("Bilgisayarınız hemen kapatılacak. Tüm açık çalışmalarınızı kaydettiğinizden emin olun.",
                          "Your computer will shut down immediately. Make sure all open work is saved."),
                AppLang.T("⚡ Kapat", "⚡ Shut Down"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Error))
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
                    AppDialog.ShowInfo(this,
                        AppLang.T("Log Dosyası Yok", "No Log File"),
                        AppLang.T("Henüz herhangi bir log dosyası oluşturulmamış.", "No log file has been created yet."));
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this,
                    AppLang.T("Açılamadı", "Open Failed"),
                    AppLang.T("Log klasörü açılamadı.", "Could not open log folder."),
                    ex.Message);
            }
        }

        private void BtnCopyLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var source = (_activeNav == "winget" && WingetLogs != null && WingetLogs.Count > 0) ? WingetLogs : ActivityLogs;
                var sb = new System.Text.StringBuilder();
                foreach (var item in source)
                {
                    sb.AppendLine(string.Format("[{0}] [{1}] {2}", item.TimeText, item.Level, item.Message));
                }
                Clipboard.SetText(sb.ToString());
                TxtStatusSummary.Text = AppLang.T("Günlük içeriği panoya kopyalandı.", "Activity log copied to clipboard.");
                AppSound.Play(AppSoundKind.Info);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this,
                    AppLang.T("Kopyalama Hatası", "Copy Error"),
                    AppLang.T("Panoya kopyalanırken hata oluştu.", "Error copying to clipboard."),
                    ex.Message);
            }
        }

        private void BtnClearConsole_Click(object sender, RoutedEventArgs e)
        {
            ActivityLogs.Clear();
            AddActivityLog("INFO", AppLang.T("İşlem günlüğü temizlendi.", "Activity log cleared."));
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) ToggleMaximize();
            else if (e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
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
            if (_updateDialog != null)
            {
                try { _updateDialog.Close(); } catch { }
                _updateDialog = null;
            }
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
