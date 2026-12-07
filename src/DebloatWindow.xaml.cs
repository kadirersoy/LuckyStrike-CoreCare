using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class DebloatWindow : Window
    {
        private readonly DebloatEngine _debloat;
        private readonly StartupManager _startupManager;
        private readonly List<DebloatCategoryGroup> _allGroups;
        private readonly List<DebloatTweakItem> _allTweaks;
        private readonly List<DebloatAppItem> _allApps;
        private readonly ObservableCollection<DebloatAppItem> _filteredApps;
        private readonly ObservableCollection<DebloatAppItem> _removedApps;
        private readonly ObservableCollection<DebloatBackupRecord> _backups;
        private List<StartupEntry> _allStartupEntries;
        private readonly ObservableCollection<StartupEntry> _filteredStartupEntries;

        private string _activeTab = "Tweaks";
        private string _activeAppFilter = "ALL";
        private string _activeStartupFilter = "ALL";
        private bool _isBusy = false;

        public Task InitialScanTask { get; private set; }

        public DebloatWindow(CleanUpEngine coreEngine)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _debloat = new DebloatEngine(coreEngine);
            _startupManager = new StartupManager(coreEngine);

            _allGroups = _debloat.BuildCategorizedTweaks();
            _allTweaks = new List<DebloatTweakItem>();
            foreach (var g in _allGroups)
            {
                g.Title = AppLang.GetDebloatCategoryTitle(g.Category);
                foreach (var t in g.Items)
                {
                    AppLang.LocalizeDebloatTweak(t);
                    _allTweaks.Add(t);
                }
            }

            _allApps = _debloat.BuildDefaultApps();
            foreach (var app in _allApps)
                AppLang.LocalizeDebloatApp(app);
            _filteredApps = new ObservableCollection<DebloatAppItem>();
            _removedApps = new ObservableCollection<DebloatAppItem>();
            _backups = new ObservableCollection<DebloatBackupRecord>();
            _allStartupEntries = new List<StartupEntry>();
            _filteredStartupEntries = new ObservableCollection<StartupEntry>();

            var leftGroups = new List<DebloatCategoryGroup>();
            var rightGroups = new List<DebloatCategoryGroup>();
            foreach (var g in _allGroups)
            {
                if (g.Category == DebloatCategory.PrivacyTelemetry ||
                    g.Category == DebloatCategory.AiFeatures ||
                    g.Category == DebloatCategory.UpdateSystem)
                {
                    leftGroups.Add(g);
                }
                else
                {
                    rightGroups.Add(g);
                }
            }

            LeftColumnGroups.ItemsSource = leftGroups;
            RightColumnGroups.ItemsSource = rightGroups;
            AppsListBox.ItemsSource = _filteredApps;
            StartupListBox.ItemsSource = _filteredStartupEntries;
            RemovedAppsListBox.ItemsSource = _removedApps;
            BackupsListBox.ItemsSource = _backups;

            AdminWarningBadge.Visibility = CleanUpEngine.IsAdministrator() ? Visibility.Collapsed : Visibility.Visible;

            ApplyLocalization();
            UpdateTabStyles();
            UpdateAppFilterStyles();
            UpdateStartupFilterStyles();
            Loaded += DebloatWindow_Loaded;
        }

        public void SelectTab(string tabName)
        {
            if (string.IsNullOrEmpty(tabName)) return;
            _activeTab = tabName;
            UpdateTabStyles();
            UpdateFooterState();
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Windows Arındırma - CoreCare", "Windows Debloat & Startup - CoreCare");
            TxtTitleDebloat.Text = AppLang.T("Windows Arındırma & Başlangıç", "Windows Debloat & Startup");
            TxtAdminWarning.Text = AppLang.T("⚠ Yönetici Değil", "⚠ Not Administrator");

            TxtTabTweaksLabel.Text = AppLang.T("⚙️ Sistem Ayarları", "⚙️ System Tweaks");
            TxtTabAppsLabel.Text = AppLang.T("📦 Uygulamalar", "📦 Apps");
            TxtTabStartupLabel.Text = AppLang.T("⚡ Başlangıç", "⚡ Startup");
            TxtTabRestoreLabel.Text = AppLang.T("↺ Geri Yükleme", "↺ Restore");

            TxtQuickSelectLabel.Text = AppLang.T("Hızlı Seç:", "Quick Select:");
            BtnRiskRecommended.Content = AppLang.T("✓ Önerilir", "✓ Recommended");
            BtnRiskRecommended.ToolTip = AppLang.T("Tıklayın: Eksik 'Önerilir' ayarları seç / tekrar tıklayınca seçimi kaldır", "Click: Select unapplied Recommended tweaks / click again to deselect");
            BtnRiskOptional.Content = AppLang.T("◐ Tercihe Bağlı", "◐ Optional");
            BtnRiskOptional.ToolTip = AppLang.T("Tıklayın: Eksik 'Tercihe Bağlı' ayarları seç / tekrar tıklayınca seçimi kaldır", "Click: Select unapplied Optional tweaks / click again to deselect");
            BtnRiskCaution.Content = AppLang.T("⚠ Dikkatli", "⚠ Caution");
            BtnRiskCaution.ToolTip = AppLang.T("Tıklayın: Eksik 'Dikkatli' ayarları seç / tekrar tıklayınca seçimi kaldır", "Click: Select unapplied Caution tweaks / click again to deselect");
            BtnRiskNotRecommended.Content = AppLang.T("✕ Önerilmez", "✕ Not Recommended");
            BtnRiskNotRecommended.ToolTip = AppLang.T("Tıklayın: Eksik 'Önerilmez' ayarları seç / tekrar tıklayınca seçimi kaldır", "Click: Select unapplied Not Recommended tweaks / click again to deselect");

            LegendTweaksPanel.ToolTip = AppLang.T(
                "🟢 Yeşil: Bu arındırma ayarı zaten uygulanmış (kapatılmış) • 🟡 Sarı: Kısmen uygulanmış • 🔴 Kırmızı: Henüz uygulanmamış (Windows varsayılanı)",
                "🟢 Green: Already applied • 🟡 Yellow: Partially applied • 🔴 Red: Not applied (Windows default)");
            BtnClearTweakSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            BtnClearAppSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");

            TxtLegendApplied.Text = AppLang.T("Uygulandı", "Applied");
            TxtLegendPartial.Text = AppLang.T("Kısmen", "Partial");
            TxtLegendNotApplied.Text = AppLang.T("Uygulanmadı", "Not Applied");
            BtnClearTweaksSel.Content = AppLang.T("Seçimi Temizle", "Clear Selection");
            BtnRefreshTweaksState.Content = AppLang.T("🔄 Durumu Yenile", "🔄 Refresh State");
            TxtTweakSearchPlaceholder.Text = AppLang.T("🔍 Ayar ara (bing, copilot, telemetri...)", "🔍 Search tweaks (bing, copilot, telemetry...)");

            TxtAppLegendInstalled.Text = AppLang.T("Kurulu", "Installed");
            TxtAppLegendPartial.Text = AppLang.T("Kısmen", "Partial");
            TxtAppLegendRemoved.Text = AppLang.T("Kaldırıldı", "Removed");
            BtnAppFilterAll.Content = AppLang.T("Tümü", "All");
            BtnClearAppsSel.Content = AppLang.T("Seçimi Kaldır", "Clear Selection");
            BtnAppFilterInstalled.Content = AppLang.T("Kaldır", "Remove");
            BtnAppFilterRemoved.Content = AppLang.T("Yükle", "Install");
            BtnRefreshAppsList.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");
            TxtAppSearchPlaceholder.Text = AppLang.T("🔍 Uygulama ara...", "🔍 Search apps...");
            TxtAppsEmptyState.Text = AppLang.T("Bu filtreye uygun uygulama bulunamadı.", "No apps match the current filter.");

            TxtStartupLegendEnabled.Text = AppLang.T("Etkin", "Enabled");
            TxtStartupLegendDisabled.Text = AppLang.T("Devre Dışı", "Disabled");
            BtnStartupFilterAll.Content = AppLang.T("Tümü", "All");
            BtnStartupFilterEnabled.Content = AppLang.T("Etkin", "Enabled");
            BtnStartupFilterDisabled.Content = AppLang.T("Devre Dışı", "Disabled");
            BtnRefreshStartup.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");
            TxtStartupSearchPlaceholder.Text = AppLang.T("🔍 Başlangıç uygulaması ara...", "🔍 Search startup apps...");
            TxtStartupEmptyState.Text = AppLang.T("Bu filtreye uygun başlangıç öğesi bulunamadı.", "No startup items match the current filter.");

            TxtRestoreCardATitle.Text = AppLang.T("🛡️ Windows Sistem Geri Yükleme Noktası", "🛡️ Windows System Restore Point");
            TxtRestoreCardADesc.Text = AppLang.T(
                "Değişikliklerden önce geri yükleme noktası oluşturabilir veya sorun halinde Windows Geri Yükleme sihirbazını doğrudan açabilirsiniz.",
                "Create a restore point before changes or launch the Windows System Restore wizard directly.");
            BtnCreateRestoreNow.Content = AppLang.T("🛡️ Geri Yükleme Noktası Oluştur", "🛡️ Create Restore Point");
            BtnOpenRstrui.Content = AppLang.T("⏪ Sistem Geri Yüklemeyi Aç", "⏪ Open System Restore");
            BtnManualRestartExplorer.Content = AppLang.T("🔄 Explorer'ı Yenile", "🔄 Restart Explorer");
            BtnManualRestartExplorer.ToolTip = AppLang.T(
                "Yalnızca klasik sağ tık menüsü veya görev çubuğu değişikliği hemen görünmezse manuel kullanın. Arındırma sırasında otomatik kapatılmaz.",
                "Use manually only if classic context menu or taskbar changes do not show immediately. Explorer is not killed automatically during debloat.");

            TxtRestoreCardBTitle.Text = AppLang.T("🔄 Tüm Ayarları Varsayılana Döndür", "🔄 Reset All Tweaks to Defaults");
            BtnRevertAllTweaks.Content = AppLang.T("↺ Tümünü Geri Al", "↺ Revert All");

            TxtRestoreCardCTitle.Text = AppLang.T("📂 Otomatik Kayıt Defteri Yedekleri", "📂 Automatic Registry Backups");
            TxtRestoreCardCDesc.Text = AppLang.T(
                "Her değişiklik öncesinde alınan otomatik .reg ve servis yedekleri",
                "Automatic .reg and service snapshots created before every change");
            BtnOpenBackupFolder.Content = AppLang.T("📁 Klasör", "📁 Folder");
            TxtNoBackups.Text = AppLang.T(
                "Henüz otomatik yedek oluşturulmamış. İlk ayar uygulamanızda otomatik kaydedilir.",
                "No automatic backups yet. A snapshot is saved automatically on your first apply.");

            TxtRestoreRightTitle.Text = AppLang.T("📦 Kaldırılan Uygulamaları Yeniden Yükle", "📦 Reinstall Removed Apps");
            TxtRestoreRightDesc.Text = AppLang.T(
                "Sistemde bulunmayan veya kaldırdığınız Windows uygulamalarını tek tıkla geri kurun.",
                "Reinstall missing or previously removed Windows apps with one click.");
            TxtNoRemovedApps.Text = AppLang.T("Tüm temel Windows uygulamaları kurulu görünüyor.", "All core Windows apps appear to be installed.");

            BtnClose.Content = AppLang.T("Kapat", "Close");
        }

        private async void DebloatWindow_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateResponsiveColumns();
            InitialScanTask = RefreshAllStatesAsync();
            await InitialScanTask;
        }

        private async Task RefreshAllStatesAsync()
        {
            SetBusyState(true, AppLang.T("Mevcut sistem ayarları, uygulamalar ve başlangıç öğeleri taranıyor...", "Scanning system tweaks, apps, and startup items..."), true);
            try
            {
                await _debloat.ScanTweaksStateAsync(_allTweaks);
                await _debloat.ScanInstalledAppsAsync(_allApps);
                _allStartupEntries = await _startupManager.ScanAllAsync();
                RefreshBackupsList();
                RefreshGroupCounters();
                ApplyAppFilters();
                ApplyStartupFilters();
                RefreshRemovedAppsList();
                UpdateFooterState();
            }
            catch (Exception ex)
            {
                AppDialog.ShowWarning(this, AppLang.T("Tarama Uyarısı", "Scan Warning"), AppLang.T("Sistem taraması sırasında bir uyarı oluştu.", "A warning occurred during system scan."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private void RefreshGroupCounters()
        {
            int activeTotal = 0;
            int partialTotal = 0;
            foreach (var g in _allGroups)
            {
                g.RefreshSummary();
                foreach (var t in g.Items)
                {
                    if (t.ApplyState == DebloatApplyState.Applied) activeTotal++;
                    else if (t.ApplyState == DebloatApplyState.Partial) partialTotal++;
                }
            }

            TxtTabTweaksCount.Text = string.Format("{0}/{1}", activeTotal, _allTweaks.Count);
            int revertable = activeTotal + partialTotal;
            TxtActiveTweaksRestoreInfo.Text = revertable > 0
                ? string.Format(AppLang.T(
                    "Sistemde {0} uygulanmış, {1} kısmi arındırma ayarı tespit edildi. Tek tıkla tümünü Windows varsayılanına döndürebilirsiniz.",
                    "Detected {0} applied and {1} partial debloat tweaks. You can revert all of them to Windows defaults in one click."), activeTotal, partialTotal)
                : AppLang.T(
                    "Sistemde uygulanmış arındırma ayarı bulunmuyor; tüm ayarlar Windows varsayılanında.",
                    "No active debloat tweaks detected; all settings are at Windows defaults.");
            BtnRevertAllTweaks.IsEnabled = !_isBusy && revertable > 0;
        }

        private void RefreshBackupsList()
        {
            _backups.Clear();
            foreach (var rec in _debloat.ListBackups())
                _backups.Add(rec);

            TxtTabBackupsCount.Text = _backups.Count.ToString();
            TxtNoBackups.Visibility = _backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RefreshRemovedAppsList()
        {
            _removedApps.Clear();
            var candidates = _allApps
                .Where(a => a.InstallState != AppInstallState.Installed && (!a.OnlyShowIfInstalledOrRemoved || a.WasRemovedByTool))
                .OrderByDescending(a => a.WasRemovedByTool)
                .ThenBy(a => a.FriendlyName)
                .ToList();

            foreach (var app in candidates)
                _removedApps.Add(app);

            TxtNoRemovedApps.Visibility = _removedApps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // =========================================================================
        // INTERACTIVE RISK TOGGLE PILLS (Click = Select all, Click again = Deselect)
        // =========================================================================

        private void BtnRiskToggle_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || _activeTab == "Restore") return;

            DebloatRiskLevel targetLevel;
            if (!Enum.TryParse<DebloatRiskLevel>(btn.Tag as string, out targetLevel))
                return;

            if (_activeTab == "Tweaks")
            {
                var allOfLevel = _allTweaks.Where(t => t.IsVisible && t.RiskLevel == targetLevel).ToList();
                if (allOfLevel.Count == 0) return;

                // Only quick-select NOT-yet-applied / partial tweaks so already-applied (green) tweaks are never redundantly re-run
                var unapplied = allOfLevel.Where(t => t.ApplyState != DebloatApplyState.Applied).ToList();
                if (unapplied.Count == 0)
                {
                    AppDialog.ShowInfo(this,
                        "Zaten Uygulanmış",
                        string.Format("Tüm '{0}' ayarlar sisteminizde zaten uygulanmış durumda ({1}/{1}).",
                            DebloatTweakItem.FormatRiskBadge(targetLevel), allOfLevel.Count),
                        "Bir ayarı Windows varsayılanına döndürmek isterseniz kutucuğunu işaretleyip '↺ Varsayılana Döndür' butonunu veya satır sonundaki '↺' düğmesini kullanabilirsiniz.");
                    return;
                }

                bool allSelected = unapplied.All(t => t.IsSelected);
                foreach (var t in unapplied)
                    t.IsSelected = !allSelected;
            }
            else if (_activeTab == "Apps")
            {
                List<DebloatAppItem> matching;
                if (_activeAppFilter == "REMOVED")
                    matching = _filteredApps.Where(a => a.CanReinstall && a.RiskLevel == targetLevel).ToList();
                else
                    matching = _filteredApps.Where(a => a.CanSelectForRemoval && a.RiskLevel == targetLevel).ToList();

                if (matching.Count == 0) return;

                bool allSelected = matching.All(a => a.IsSelected);
                foreach (var a in matching)
                    a.IsSelected = !allSelected;
            }

            UpdateFooterState();
        }

        private void UpdateRiskPillVisuals()
        {
            bool showPills = _activeTab == "Tweaks" || _activeTab == "Apps";
            RiskTogglePanel.Visibility = showPills ? Visibility.Visible : Visibility.Collapsed;
            if (!showPills) return;

            UpdateSingleRiskPill(BtnRiskRecommended, DebloatRiskLevel.Recommended, Color.FromRgb(0, 230, 118), Color.FromRgb(19, 49, 36));
            UpdateSingleRiskPill(BtnRiskOptional, DebloatRiskLevel.Optional, Color.FromRgb(0, 210, 255), Color.FromRgb(17, 43, 56));
            UpdateSingleRiskPill(BtnRiskCaution, DebloatRiskLevel.Caution, Color.FromRgb(255, 171, 0), Color.FromRgb(54, 40, 18));
            UpdateSingleRiskPill(BtnRiskNotRecommended, DebloatRiskLevel.NotRecommended, Color.FromRgb(255, 82, 82), Color.FromRgb(56, 25, 30));
        }

        private void UpdateSingleRiskPill(Button btn, DebloatRiskLevel level, Color accent, Color subtleBg)
        {
            if (btn == null) return;
            int totalVisible = 0;
            int actionable = 0;
            int selectedActionable = 0;

            if (_activeTab == "Tweaks")
            {
                foreach (var t in _allTweaks)
                {
                    if (t.IsVisible && t.RiskLevel == level)
                    {
                        totalVisible++;
                        if (t.ApplyState != DebloatApplyState.Applied)
                        {
                            actionable++;
                            if (t.IsSelected) selectedActionable++;
                        }
                    }
                }
            }
            else if (_activeTab == "Apps")
            {
                foreach (var a in _filteredApps)
                {
                    if (a.RiskLevel != level) continue;
                    bool eligible = _activeAppFilter == "REMOVED" ? a.CanReinstall : a.CanSelectForRemoval;
                    if (eligible)
                    {
                        totalVisible++;
                        actionable++;
                        if (a.IsSelected) selectedActionable++;
                    }
                }
            }

            btn.IsEnabled = totalVisible > 0;
            bool allPicked = actionable > 0 && selectedActionable == actionable;
            if (allPicked)
            {
                btn.Background = new SolidColorBrush(accent);
                btn.Foreground = new SolidColorBrush(Color.FromRgb(12, 16, 26));
                btn.BorderBrush = new SolidColorBrush(accent);
            }
            else
            {
                btn.Background = new SolidColorBrush(subtleBg);
                btn.Foreground = new SolidColorBrush(accent);
                btn.BorderBrush = new SolidColorBrush(accent);
            }
        }

        // =========================================================================
        // TAB SWITCHING, SEARCH & RESPONSIVE LAYOUT
        // =========================================================================

        private void BtnTab_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeTab = btn.Tag as string ?? "Tweaks";
            UpdateTabStyles();
            UpdateFooterState();
        }

        private void UpdateTabStyles()
        {
            PanelTweaks.Visibility = _activeTab == "Tweaks" ? Visibility.Visible : Visibility.Collapsed;
            PanelApps.Visibility = _activeTab == "Apps" ? Visibility.Visible : Visibility.Collapsed;
            PanelStartup.Visibility = _activeTab == "Startup" ? Visibility.Visible : Visibility.Collapsed;
            PanelRestore.Visibility = _activeTab == "Restore" ? Visibility.Visible : Visibility.Collapsed;

            BtnApplySelectedTweaks.Visibility = _activeTab == "Tweaks" ? Visibility.Visible : Visibility.Collapsed;
            BtnRevertSelectedTweaks.Visibility = _activeTab == "Tweaks" ? Visibility.Visible : Visibility.Collapsed;
            BtnRemoveSelectedApps.Visibility = _activeTab == "Apps" ? Visibility.Visible : Visibility.Collapsed;
            BtnReinstallSelectedApps.Visibility = _activeTab == "Apps" ? Visibility.Visible : Visibility.Collapsed;

            var activeBorder = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var activeBg = new SolidColorBrush(Color.FromRgb(22, 35, 54));
            var defaultBorder = new SolidColorBrush(Color.FromRgb(40, 46, 71));
            var defaultBg = new SolidColorBrush(Color.FromRgb(25, 29, 46));

            Button[] tabs = new Button[] { BtnTabTweaks, BtnTabApps, BtnTabStartup, BtnTabRestore };
            foreach (var b in tabs)
            {
                bool active = (b.Tag as string) == _activeTab;
                b.BorderBrush = active ? activeBorder : defaultBorder;
                b.Background = active ? activeBg : defaultBg;
                b.Foreground = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(154, 160, 180));
            }
            UpdateRiskPillVisuals();
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateResponsiveColumns();
        }

        private void UpdateResponsiveColumns()
        {
            bool singleColTweaks = ActualWidth < 960;
            if (singleColTweaks)
            {
                TweaksColGap.Width = new GridLength(0);
                TweaksColRight.Width = new GridLength(0);
                Grid.SetColumn(RightColumnGroups, 0);
                Grid.SetRow(RightColumnGroups, 1);
            }
            else
            {
                TweaksColGap.Width = new GridLength(12);
                TweaksColRight.Width = new GridLength(1, GridUnitType.Star);
                Grid.SetColumn(RightColumnGroups, 2);
                Grid.SetRow(RightColumnGroups, 0);
            }

            bool singleColRestore = ActualWidth < 940;
            if (singleColRestore)
            {
                RestoreColGap.Width = new GridLength(0);
                RestoreColRight.Width = new GridLength(0);
                Grid.SetColumn(RestoreRightCard, 0);
                Grid.SetRow(RestoreRightCard, 1);
            }
            else
            {
                RestoreColGap.Width = new GridLength(12);
                RestoreColRight.Width = new GridLength(1, GridUnitType.Star);
                Grid.SetColumn(RestoreRightCard, 2);
                Grid.SetRow(RestoreRightCard, 0);
            }
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            bool isMax = WindowState == WindowState.Maximized;
            RootWindowBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12);
            TitleBarBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12, 12, 0, 0);
            FooterBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(0, 0, 12, 12);
            BtnMaximize.Content = isMax ? "🗗" : "🗖";
        }

        private void TxtTweakSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            string query = (TxtTweakSearch.Text ?? "").Trim();
            TxtTweakSearchPlaceholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;
            BtnClearTweakSearch.Visibility = string.IsNullOrEmpty(TxtTweakSearch.Text) ? Visibility.Collapsed : Visibility.Visible;

            foreach (var g in _allGroups)
            {
                int visibleInGroup = 0;
                foreach (var t in g.Items)
                {
                    bool match = string.IsNullOrEmpty(query) ||
                                 ContainsIgnoreCase(t.Title, query) ||
                                 ContainsIgnoreCase(t.ShortDescription, query) ||
                                 ContainsIgnoreCase(t.DetailedTooltip, query) ||
                                 ContainsIgnoreCase(t.RiskBadgeText, query) ||
                                 ContainsIgnoreCase(g.Title, query);
                    t.IsVisible = match;
                    if (match) visibleInGroup++;
                }
                g.IsVisible = visibleInGroup > 0;
            }
            UpdateRiskPillVisuals();
        }

        private void BtnAppFilter_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeAppFilter = btn.Tag as string ?? "ALL";
            UpdateAppFilterStyles();
            ApplyAppFilters();
        }

        private void UpdateAppFilterStyles()
        {
            Button[] buttons = new Button[] { BtnAppFilterAll, BtnAppFilterInstalled, BtnAppFilterRemoved };
            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var defaultBrush = new SolidColorBrush(Color.FromRgb(49, 55, 84));
            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                btn.BorderBrush = (btn.Tag as string) == _activeAppFilter ? activeBrush : defaultBrush;
            }
        }

        private void BtnClearTweakSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtTweakSearch.Clear();
            TxtTweakSearch.Focus();
        }

        private void BtnClearAppSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtAppSearch.Clear();
            TxtAppSearch.Focus();
        }

        private void TxtAppSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtAppSearch.Text);
            TxtAppSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearAppSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyAppFilters();
        }

        private void ApplyAppFilters()
        {
            string query = TxtAppSearch != null ? (TxtAppSearch.Text ?? "").Trim() : "";
            _filteredApps.Clear();

            int installedCount = 0;
            foreach (var app in _allApps)
            {
                if (app.IsInstalled) installedCount++;

                if (app.OnlyShowIfInstalledOrRemoved && !app.IsInstalled && !app.WasRemovedByTool)
                    continue;

                if (_activeAppFilter == "INSTALLED" && !app.IsInstalled) continue;
                if (_activeAppFilter == "REMOVED" && app.InstallState == AppInstallState.Installed) continue;

                if (!string.IsNullOrEmpty(query))
                {
                    bool match = ContainsIgnoreCase(app.FriendlyName, query) ||
                                 ContainsIgnoreCase(app.Description, query) ||
                                 ContainsIgnoreCase(app.CategoryName, query) ||
                                 ContainsIgnoreCase(app.Id, query);
                    if (!match) continue;
                }

                _filteredApps.Add(app);
            }

            TxtTabAppsCount.Text = string.Format(AppLang.T("{0} kurulu", "{0} installed"), installedCount);
            TxtAppsEmptyState.Visibility = _filteredApps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateFooterState();
        }

        private void BtnClearTweaksSelection_Click(object sender, RoutedEventArgs e)
        {
            foreach (var t in _allTweaks) t.IsSelected = false;
            UpdateFooterState();
        }

        private void BtnClearAppsSelection_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _allApps) a.IsSelected = false;
            UpdateFooterState();
        }

        private async void BtnRefreshState_Click(object sender, RoutedEventArgs e)
        {
            if (!_isBusy) await RefreshAllStatesAsync();
        }

        private async void BtnRefreshApps_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SetBusyState(true, AppLang.T("Uygulamalar taranıyor...", "Scanning apps..."), true);
            try
            {
                await _debloat.ScanInstalledAppsAsync(_allApps);
                ApplyAppFilters();
                RefreshRemovedAppsList();
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private void TweakCheckBox_Click(object sender, RoutedEventArgs e) { UpdateFooterState(); }
        private void AppCheckBox_Click(object sender, RoutedEventArgs e) { UpdateFooterState(); }

        // =========================================================================
        // EXECUTE TWEAKS (APPLY / UNDO)
        // =========================================================================

        private async void BtnApplySelectedTweaks_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _allTweaks.Where(t => t.IsSelected).ToList();
            if (selected.Count == 0) return;

            var toApply = selected.Where(t => t.ApplyState != DebloatApplyState.Applied).ToList();
            int skippedPreview = selected.Count - toApply.Count;

            if (toApply.Count == 0)
            {
                AppDialog.ShowInfo(this,
                    AppLang.T("Uygulanacak Eksik Ayar Yok", "Nothing Pending to Apply"),
                    string.Format(AppLang.T("Seçtiğiniz {0} ayar sisteminizde zaten uygulanmış (yeşil) durumda.", "{0} selected tweaks are already applied (green) on your system."), selected.Count),
                    AppLang.T("Bu ayarları Windows varsayılanına geri döndürmek isterseniz '↺ Varsayılana Döndür' butonunu kullanın.", "Use '↺ Revert to Default' to restore them to Windows defaults."));
                return;
            }

            var names = toApply.Select(t => string.Format("[{0}] {1}", t.RiskBadgeText, t.Title)).ToList();
            var cautions = toApply.Where(t => t.RiskLevel == DebloatRiskLevel.Caution).Select(t => t.Title).ToList();
            var notRecs = toApply.Where(t => t.RiskLevel == DebloatRiskLevel.NotRecommended).Select(t => t.Title).ToList();

            string confirmMsg = skippedPreview > 0
                ? string.Format(AppLang.T("{0} yeni/eksik sistem ayarı uygulanacaktır ({1} zaten uygulanmış ayar otomatik atlanacaktır). İstediğiniz zaman geri alabilirsiniz.",
                                          "{0} pending system tweaks will be applied ({1} already applied will be skipped automatically). All changes are reversible."), toApply.Count, skippedPreview)
                : string.Format(AppLang.T("Seçilen {0} sistem ayarı uygulanacaktır. Her ayarı dilediğiniz zaman tek tıkla Windows varsayılanına döndürebilirsiniz.",
                                          "{0} selected system tweaks will be applied. Every change can be reverted in one click."), toApply.Count);

            var dlg = new DebloatConfirmDialog(
                AppLang.T("Windows Arındırma Onayı", "Confirm Windows Debloat"),
                confirmMsg,
                names, cautions, notRecs, AppLang.T("🛡️ Onayla ve Uygula", "🛡️ Confirm & Apply"), false, true);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;

            SetBusyState(true, AppLang.T("Eksik ayarlar uygulanıyor...", "Applying missing tweaks..."), false);
            try
            {
                var res = await _debloat.ApplyTweaksAsync(selected, dlg.CreateRestorePoint, delegate(int pct, string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        OperationProgressBar.IsIndeterminate = false;
                        OperationProgressBar.Value = pct;
                        TxtProgressStatus.Text = msg;
                    }));
                }, CancellationToken.None);

                foreach (var t in selected) t.IsSelected = false;
                RefreshBackupsList();
                RefreshGroupCounters();

                string body = string.Format(AppLang.T("Yeni uygulanan: {0}  •  Atlanan (zaten yapılı): {1}  •  Başarısız: {2}",
                                                      "Newly applied: {0}  •  Skipped: {1}  •  Failed: {2}"),
                    res.SucceededCount, res.SkippedCount, res.FailedCount);
                string detail = FormatResultDetails(res, true, true);

                if (res.FailedCount > 0 || res.Warnings.Count > 0)
                    AppDialog.ShowWarning(this, AppLang.T("Windows Arındırma Uyarılarla Tamamlandı", "Debloat Completed with Warnings"), body, detail);
                else
                    AppDialog.ShowSuccess(this, AppLang.T("Windows Arındırma Tamamlandı", "Debloat Completed"), body, detail);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Uygulama Hatası", "Execution Error"), AppLang.T("Ayarlar uygulanırken beklenmeyen bir hata oluştu.", "An unexpected error occurred while applying tweaks."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private async void BtnRevertSelectedTweaks_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var targets = _allTweaks.Where(t => t.IsSelected && t.CanQuickUndo).ToList();
            if (targets.Count == 0)
            {
                AppDialog.ShowInfo(this,
                    AppLang.T("Varsayılana Döndürülecek Ayar Yok", "Nothing to Revert"),
                    AppLang.T("Varsayılana döndürmek için yeşil (Uygulandı) veya sarı (Kısmen) durumdaki en az bir ayarı işaretleyin.", "Select at least one Applied (green) or Partial (yellow) tweak to revert."));
                return;
            }

            if (!AppDialog.Confirm(this,
                AppLang.T("Ayarları Varsayılana Döndür", "Revert Tweaks to Defaults"),
                string.Format(AppLang.T("Seçilen {0} arındırma ayarı Windows varsayılan değerlerine geri döndürülecek. Devam edilsin mi?", "Revert {0} selected tweaks to Windows defaults?"), targets.Count),
                AppLang.T("↺ Varsayılana Döndür", "↺ Revert"), AppLang.T("İptal", "Cancel"), AppDialogTone.Question))
                return;

            await ExecuteUndoListAsync(targets);
        }

        private async void BtnQuickUndoTweak_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var tweak = btn != null ? btn.Tag as DebloatTweakItem : null;
            if (tweak == null) return;

            if (!AppDialog.Confirm(this,
                AppLang.T("Tekil Ayarı Varsayılana Döndür", "Revert Single Tweak"),
                string.Format(AppLang.T("'{0}' ayarı Windows varsayılanına döndürülecek.", "Revert '{0}' to Windows default?"), tweak.Title),
                AppLang.T("↺ Varsayılana Döndür", "↺ Revert"), AppLang.T("İptal", "Cancel"), AppDialogTone.Question))
                return;

            await ExecuteUndoListAsync(new List<DebloatTweakItem> { tweak });
        }

        private async void BtnRevertAllTweaks_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var active = _allTweaks.Where(t => t.CanQuickUndo).ToList();
            if (active.Count == 0) return;

            if (!AppDialog.Confirm(this,
                AppLang.T("Tüm Ayarları Varsayılana Döndür", "Reset All Tweaks to Defaults"),
                string.Format(AppLang.T("Sistemde tespit edilen {0} arındırma ayarının tamamı Windows varsayılanına geri alınacak.", "All {0} active debloat tweaks will be reverted to Windows defaults."), active.Count),
                AppLang.T("↺ Tümünü Geri Al", "↺ Revert All"), AppLang.T("İptal", "Cancel"), AppDialogTone.Warning))
                return;

            await ExecuteUndoListAsync(active);
        }

        private async Task ExecuteUndoListAsync(List<DebloatTweakItem> targets)
        {
            SetBusyState(true, AppLang.T("Ayarlar Windows varsayılanına döndürülüyor...", "Reverting tweaks to Windows defaults..."), false);
            try
            {
                var res = await _debloat.UndoTweaksAsync(targets, delegate(int pct, string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        OperationProgressBar.IsIndeterminate = false;
                        OperationProgressBar.Value = pct;
                        TxtProgressStatus.Text = msg;
                    }));
                }, CancellationToken.None);

                foreach (var t in targets) t.IsSelected = false;
                RefreshGroupCounters();

                string body = string.Format(AppLang.T("Varsayılana döndürülen: {0}  •  Atlanan: {1}  •  Başarısız: {2}", "Reverted: {0}  •  Skipped: {1}  •  Failed: {2}"),
                    res.SucceededCount, res.SkippedCount, res.FailedCount);
                string detail = FormatResultDetails(res, false, true);

                if (res.FailedCount > 0 || res.Warnings.Count > 0)
                    AppDialog.ShowWarning(this, AppLang.T("Geri Alma Uyarılarla Tamamlandı", "Revert Completed with Warnings"), body, detail);
                else
                    AppDialog.ShowSuccess(this, AppLang.T("Geri Alma Tamamlandı", "Revert Completed"), body, detail);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Geri Alma Hatası", "Revert Error"), AppLang.T("Ayarlar geri alınırken hata oluştu.", "Error while reverting tweaks."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        // =========================================================================
        // REMOVE & REINSTALL APPS (SEPARATED ACTIONS)
        // =========================================================================

        private async void BtnRemoveSelectedApps_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _allApps.Where(a => a.IsSelected && a.IsInstalled).ToList();
            if (selected.Count == 0) return;

            var names = selected.Select(a => string.Format("[{0}] {1}", a.RiskBadgeText, a.FriendlyName)).ToList();
            var cautions = selected.Where(a => a.RiskLevel == DebloatRiskLevel.Caution).Select(a => a.FriendlyName).ToList();
            var notRecs = selected.Where(a => a.RiskLevel == DebloatRiskLevel.NotRecommended).Select(a => a.FriendlyName).ToList();

            var dlg = new DebloatConfirmDialog(
                AppLang.T("Uygulama Kaldırma Onayı", "Confirm App Removal"),
                string.Format(AppLang.T("Seçilen {0} kurulu Windows uygulaması kaldırılacaktır. Gerekirse '⬇️ Seçilenleri Yeniden Yükle' ile geri kurabilirsiniz.",
                                        "{0} selected installed Windows apps will be removed. You can reinstall them anytime."), selected.Count),
                names, cautions, notRecs, AppLang.T("🗑️ Onayla ve Kaldır", "🗑️ Confirm & Remove"), true, true);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;

            SetBusyState(true, AppLang.T("Uygulamalar kaldırılıyor...", "Removing selected apps..."), false);
            try
            {
                var res = await _debloat.RemoveAppsAsync(selected, dlg.CreateRestorePoint, delegate(int pct, string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        OperationProgressBar.IsIndeterminate = false;
                        OperationProgressBar.Value = pct;
                        TxtProgressStatus.Text = msg;
                    }));
                }, CancellationToken.None);

                foreach (var a in selected) a.IsSelected = false;
                await _debloat.ScanInstalledAppsAsync(_allApps);
                ApplyAppFilters();
                RefreshRemovedAppsList();

                string body = string.Format(AppLang.T("Kaldırılan: {0}  •  Atlanan: {1}  •  Başarısız: {2}", "Removed: {0}  •  Skipped: {1}  •  Failed: {2}"),
                    res.SucceededCount, res.SkippedCount, res.FailedCount);
                string detail = FormatResultDetails(res, false, false);
                if (string.IsNullOrEmpty(detail))
                    detail = AppLang.T("Kaldırdığınız uygulamaları 'Uygulamalar' veya 'Geri Yükleme' sekmesinden tek tıkla yeniden yükleyebilirsiniz.", "Removed apps can be reinstalled anytime from the Apps or Restore tab.");

                if (res.FailedCount > 0 || res.Warnings.Count > 0)
                    AppDialog.ShowWarning(this, AppLang.T("Uygulama Kaldırma Uyarılarla Tamamlandı", "App Removal Completed with Warnings"), body, detail);
                else
                    AppDialog.ShowSuccess(this, AppLang.T("Uygulama Kaldırma Tamamlandı", "App Removal Completed"), body, detail);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Kaldırma Hatası", "Removal Error"), AppLang.T("Uygulama kaldırma sırasında hata oluştu.", "Error while removing apps."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private async void BtnReinstallSelectedApps_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _allApps.Where(a => a.IsSelected && a.CanReinstall).ToList();
            if (selected.Count == 0) return;

            string listPreview = string.Join("\n", selected.Select(a => "• " + a.FriendlyName).ToArray());
            if (!AppDialog.Confirm(this,
                AppLang.T("Uygulamaları Yeniden Yükle", "Reinstall Apps"),
                string.Format(AppLang.T("Seçilen {0} kaldırılmış/eksik uygulama yerel paket veya WinGet / Store üzerinden yeniden yüklenecek.",
                                        "{0} selected missing/removed apps will be reinstalled from local packages or WinGet / Store."), selected.Count),
                AppLang.T("⬇️ Yeniden Yükle", "⬇️ Reinstall"), AppLang.T("İptal", "Cancel"), AppDialogTone.Question, listPreview))
                return;

            SetBusyState(true, AppLang.T("Uygulamalar yeniden yükleniyor...", "Reinstalling apps..."), false);
            try
            {
                var res = await _debloat.ReinstallAppsBatchAsync(selected, delegate(int pct, string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        OperationProgressBar.IsIndeterminate = false;
                        OperationProgressBar.Value = pct;
                        TxtProgressStatus.Text = msg;
                    }));
                }, CancellationToken.None);

                foreach (var a in selected) a.IsSelected = false;
                await _debloat.ScanInstalledAppsAsync(_allApps);
                ApplyAppFilters();
                RefreshRemovedAppsList();

                string body = string.Format(AppLang.T("Yeniden yüklenen: {0}  •  Atlanan: {1}  •  Başarısız: {2}", "Reinstalled: {0}  •  Skipped: {1}  •  Failed: {2}"),
                    res.SucceededCount, res.SkippedCount, res.FailedCount);
                string detail = FormatResultDetails(res, false, false);

                if (res.FailedCount > 0 || res.Warnings.Count > 0)
                    AppDialog.ShowWarning(this, AppLang.T("Yeniden Yükleme Uyarılarla Tamamlandı", "Reinstall Completed with Warnings"), body, detail);
                else
                    AppDialog.ShowSuccess(this, AppLang.T("Yeniden Yükleme Tamamlandı", "Reinstall Completed"), body, detail);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Yeniden Yükleme Hatası", "Reinstall Error"), AppLang.T("Toplu yeniden yükleme sırasında hata oluştu.", "Error during batch reinstall."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private async void BtnReinstallApp_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var app = btn != null ? btn.Tag as DebloatAppItem : null;
            if (app == null) return;

            SetBusyState(true, app.FriendlyName + AppLang.T(" yeniden yükleniyor...", " reinstalling..."), true);
            try
            {
                var outcome = await _debloat.ReinstallAppAsync(app, CancellationToken.None);
                await _debloat.ScanInstalledAppsAsync(_allApps);
                ApplyAppFilters();
                RefreshRemovedAppsList();

                if (outcome.Item1)
                {
                    AppDialog.ShowSuccess(this, AppLang.T("Yeniden Yükleme Başarılı", "Reinstall Succeeded"), outcome.Item2);
                }
                else if (app.HasStoreLink)
                {
                    if (AppDialog.Confirm(this, AppLang.T("Microsoft Store ile Yükle", "Install via Microsoft Store"),
                        outcome.Item2 + AppLang.T("\n\nMicrosoft Store sayfasını şimdi açmak ister misiniz?", "\n\nOpen Microsoft Store page now?"),
                        AppLang.T("🛒 Store'da Aç", "🛒 Open Store"), AppLang.T("Kapat", "Close"), AppDialogTone.Info))
                        _debloat.OpenInMicrosoftStore(app.StoreProductId);
                }
                else
                {
                    AppDialog.ShowWarning(this, AppLang.T("Yeniden Yüklenemedi", "Reinstall Failed"), outcome.Item2);
                }
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Hata", "Error"), AppLang.T("Yeniden yükleme sırasında hata oluştu.", "Error during reinstall."), ex.Message);
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private void BtnOpenStore_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var app = btn != null ? btn.Tag as DebloatAppItem : null;
            if (app != null && app.HasStoreLink)
                _debloat.OpenInMicrosoftStore(app.StoreProductId);
        }

        // =========================================================================
        // RESTORE POINT & BACKUPS
        // =========================================================================

        private async void BtnCreateRestoreNow_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SetBusyState(true, AppLang.T("Sistem Geri Yükleme Noktası oluşturuluyor...", "Creating System Restore Point..."), true);
            try
            {
                bool ok = await _debloat.CreateDebloatRestorePointAsync();
                if (ok)
                    AppDialog.ShowSuccess(this, AppLang.T("Geri Yükleme Noktası Oluşturuldu", "Restore Point Created"), AppLang.T("Windows Sistem Geri Yükleme Noktası başarıyla kaydedildi.", "Windows System Restore Point saved successfully."));
                else
                    AppDialog.ShowWarning(this, AppLang.T("Oluşturulamadı", "Creation Failed"),
                        AppLang.T("Sistem Geri Yükleme Noktası oluşturulamadı.", "Could not create System Restore Point."),
                        AppLang.T("Windows Sistem Korumasının açık olduğundan ve yönetici olarak çalıştığınızdan emin olun.", "Ensure System Protection is enabled and run as Administrator."));
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private void BtnOpenRstrui_Click(object sender, RoutedEventArgs e)
        {
            _debloat.OpenWindowsSystemRestoreWizard();
        }

        private async void BtnManualRestartExplorer_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (!AppDialog.Confirm(this, AppLang.T("Windows Gezgini'ni Yenile", "Restart Windows Explorer"),
                AppLang.T("Görev çubuğu ve açık Dosya Gezgini pencereleri birkaç saniyeliğine kapanıp yeniden açılacaktır. Devam edilsin mi?",
                          "Taskbar and open Explorer windows will briefly close and reopen. Continue?"),
                AppLang.T("🔄 Yenile", "🔄 Restart"), AppLang.T("İptal", "Cancel"), AppDialogTone.Warning))
                return;

            SetBusyState(true, AppLang.T("Windows Gezgini yenileniyor...", "Restarting Windows Explorer..."), true);
            try
            {
                await Task.Run(() => _debloat.RestartExplorerSafely());
                AppDialog.ShowSuccess(this, AppLang.T("Gezgin Yenilendi", "Explorer Restarted"), AppLang.T("Windows Gezgini yeniden başlatıldı.", "Windows Explorer has been restarted."));
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private static string FormatResultDetails(DebloatExecutionResult res, bool includeBackupInfo, bool showShellHint)
        {
            var lines = new List<string>();
            if (res.RestorePointAttempted)
            {
                lines.Add(res.RestorePointSucceeded
                    ? AppLang.T("✓ Sistem Geri Yükleme Noktası oluşturuldu.", "✓ System Restore Point created.")
                    : AppLang.T("⚠ Geri Yükleme Noktası oluşturulamadı (otomatik Kayıt Defteri yedeği kaydedildi).", "⚠ Restore Point failed (automatic Registry backup saved)."));
            }
            if (includeBackupInfo && !string.IsNullOrEmpty(res.BackupFolderPath))
            {
                lines.Add(AppLang.T("✓ Kayıt Defteri yedeği kaydedildi.", "✓ Registry backup saved."));
            }
            if (res.Warnings != null && res.Warnings.Count > 0)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(AppLang.T("⚠ Başarısız / Uyarı Detayları:", "⚠ Warnings / Failures:"));
                foreach (var w in res.Warnings)
                    lines.Add(w);
            }
            if (showShellHint && res.RequiresExplorerRestart)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(AppLang.T("ℹ Not: Gezgin / sağ tık değişikliği hemen görünmezse 'Geri Yükleme' sekmesinden Explorer'ı manuel yenileyebilirsiniz.",
                                    "ℹ Note: Restart Explorer from the Restore tab if taskbar/context menu changes don't appear immediately."));
            }
            if (res.RequiresReboot)
            {
                lines.Add(AppLang.T("↻ Bazı ayarların tam etkili olması için bilgisayarı yeniden başlatmanız önerilir.",
                                    "↻ Rebooting your PC is recommended for some changes to take full effect."));
            }
            return lines.Count > 0 ? string.Join("\n", lines.ToArray()) : null;
        }

        private async void BtnRestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var backup = btn != null ? btn.Tag as DebloatBackupRecord : null;
            if (backup == null) return;

            if (!AppDialog.Confirm(this, AppLang.T("Yedekten Geri Yükle", "Restore from Backup"),
                string.Format(AppLang.T("{0} tarihli otomatik yedek geri yüklenecek.", "Automatic backup from {0} will be restored."), backup.FormattedDate),
                AppLang.T("↺ Geri Yükle", "↺ Restore"), AppLang.T("İptal", "Cancel"), AppDialogTone.Question, backup.SummaryText))
                return;

            SetBusyState(true, AppLang.T("Kayıt Defteri yedeği geri yükleniyor...", "Restoring Registry backup..."), true);
            try
            {
                bool ok = await _debloat.RestoreBackupAsync(backup, CancellationToken.None);
                await _debloat.ScanTweaksStateAsync(_allTweaks);
                RefreshGroupCounters();
                if (ok)
                    AppDialog.ShowSuccess(this, AppLang.T("Yedek Geri Yüklendi", "Backup Restored"), AppLang.T("Seçilen otomatik Kayıt Defteri yedeği başarıyla geri yüklendi.", "Selected Registry backup restored successfully."));
                else
                    AppDialog.ShowWarning(this, AppLang.T("Kısmi Uyarı", "Partial Warning"), AppLang.T("Bazı anahtarlar geri yüklenirken yetki uyarısı oluştu; yönetici olarak çalıştırdığınızdan emin olun.", "Some keys failed due to permissions; ensure CoreCare runs as Administrator."));
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private void BtnOpenBackupFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!Directory.Exists(_debloat.BackupRootDirectory))
                    Directory.CreateDirectory(_debloat.BackupRootDirectory);
                Process.Start("explorer.exe", string.Format("\"{0}\"", _debloat.BackupRootDirectory));
            }
            catch { }
        }

        // =========================================================================
        // STATE HELPERS & CHROME
        // =========================================================================

        private void SetBusyState(bool busy, string statusText, bool indeterminate)
        {
            _isBusy = busy;
            ProgressPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            OperationProgressBar.IsIndeterminate = indeterminate;
            if (!indeterminate && !busy) OperationProgressBar.Value = 0;
            TxtProgressStatus.Text = statusText ?? "";

            BtnClose.IsEnabled = !busy;
            BtnTitleClose.IsEnabled = !busy;
            BtnCreateRestoreNow.IsEnabled = !busy;
            BtnManualRestartExplorer.IsEnabled = !busy;
            BtnRevertAllTweaks.IsEnabled = !busy && _allTweaks.Any(t => t.CanQuickUndo);
            UpdateFooterState();
        }

        // =========================================================================
        // STARTUP MANAGER TAB
        // =========================================================================

        private void BtnStartupFilter_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeStartupFilter = btn.Tag as string ?? "ALL";
            UpdateStartupFilterStyles();
            ApplyStartupFilters();
        }

        private void UpdateStartupFilterStyles()
        {
            Button[] buttons = new Button[] { BtnStartupFilterAll, BtnStartupFilterEnabled, BtnStartupFilterDisabled };
            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var defaultBrush = new SolidColorBrush(Color.FromRgb(49, 55, 84));
            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                btn.BorderBrush = (btn.Tag as string) == _activeStartupFilter ? activeBrush : defaultBrush;
            }
        }

        private void TxtStartupSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtStartupSearch.Text);
            TxtStartupSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearStartupSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyStartupFilters();
        }

        private void BtnClearStartupSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtStartupSearch.Clear();
            TxtStartupSearch.Focus();
        }

        private void ApplyStartupFilters()
        {
            string query = TxtStartupSearch != null ? (TxtStartupSearch.Text ?? "").Trim() : "";
            _filteredStartupEntries.Clear();

            int enabledCount = 0;
            foreach (var entry in _allStartupEntries)
            {
                if (entry.IsEnabled) enabledCount++;
                if (_activeStartupFilter == "ENABLED" && !entry.IsEnabled) continue;
                if (_activeStartupFilter == "DISABLED" && entry.IsEnabled) continue;

                if (!string.IsNullOrEmpty(query))
                {
                    bool match = ContainsIgnoreCase(entry.Name, query) ||
                                 ContainsIgnoreCase(entry.Publisher, query) ||
                                 ContainsIgnoreCase(entry.Command, query) ||
                                 ContainsIgnoreCase(entry.LocationBadgeText, query);
                    if (!match) continue;
                }

                _filteredStartupEntries.Add(entry);
            }

            if (TxtTabStartupCount != null)
                TxtTabStartupCount.Text = string.Format("{0}/{1}", enabledCount, _allStartupEntries.Count);
            if (TxtStartupEmptyState != null)
                TxtStartupEmptyState.Visibility = _filteredStartupEntries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateFooterState();
        }

        private async void BtnRefreshStartup_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SetBusyState(true, AppLang.T("Başlangıç uygulamaları taranıyor...", "Scanning startup items..."), true);
            try
            {
                _allStartupEntries = await _startupManager.ScanAllAsync();
                ApplyStartupFilters();
            }
            finally
            {
                SetBusyState(false, "", false);
                UpdateFooterState();
            }
        }

        private async void BtnToggleStartup_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry == null) return;

            bool targetState = !entry.IsEnabled;
            entry.IsBusy = true;
            try
            {
                var outcome = await _startupManager.SetEnabledAsync(entry, targetState);
                if (outcome.Item1)
                {
                    entry.IsEnabled = targetState;
                    ApplyStartupFilters();
                    AppSound.Play(AppSoundKind.Info);
                }
                else
                {
                    AppDialog.ShowWarning(this,
                        AppLang.T("Başlangıç Değiştirilemedi", "Startup Toggle Failed"),
                        outcome.Item2);
                }
            }
            finally
            {
                entry.IsBusy = false;
            }
        }

        private async void BtnDeleteStartup_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry == null) return;

            string confirmMsg = string.Format(
                AppLang.T("'{0}' ({1}) başlangıç kaydı sistemden kalıcı olarak silinecektir.\n\nProgramın kendisi bilgisayarınızdan kaldırılmaz, yalnızca Windows açılışında otomatik başlaması tamamen kaldırılır.\n\nHedef:\n{2}",
                          "The startup registration for '{0}' ({1}) will be permanently removed.\n\nThe program itself will remain installed, only its automatic Windows startup entry will be deleted.\n\nTarget:\n{2}"),
                entry.Name, entry.LocationBadgeText, entry.Command ?? "");

            if (!AppDialog.Confirm(this,
                AppLang.T("Başlangıç Kaydını Kalıcı Kaldır", "Permanently Remove Startup Item"),
                confirmMsg,
                AppLang.T("🗑️ Kalıcı Kaldır", "🗑️ Remove Permanently"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            entry.IsBusy = true;
            try
            {
                var outcome = await _startupManager.DeleteEntryAsync(entry);
                if (outcome.Item1)
                {
                    _allStartupEntries.Remove(entry);
                    ApplyStartupFilters();
                    AppSound.Play(AppSoundKind.Info);
                }
                else
                {
                    AppDialog.ShowWarning(this,
                        AppLang.T("Başlangıç Kaydı Kaldırılamadı", "Startup Removal Failed"),
                        outcome.Item2);
                }
            }
            finally
            {
                entry.IsBusy = false;
            }
        }

        private void BtnOpenStartupFolder_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry == null || string.IsNullOrWhiteSpace(entry.ExecutablePath)) return;

            try
            {
                if (File.Exists(entry.ExecutablePath))
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", entry.ExecutablePath));
                else
                {
                    string dir = Path.GetDirectoryName(entry.ExecutablePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        Process.Start("explorer.exe", string.Format("\"{0}\"", dir));
                }
            }
            catch { }
        }

        private void UpdateFooterState()
        {
            if (_activeTab == "Tweaks")
            {
                int selectedCount = _allTweaks.Count(t => t.IsSelected);
                int selectedToApply = _allTweaks.Count(t => t.IsSelected && t.ApplyState != DebloatApplyState.Applied);
                int selectedRevertable = _allTweaks.Count(t => t.IsSelected && t.CanQuickUndo);
                int appliedCount = _allTweaks.Count(t => t.ApplyState == DebloatApplyState.Applied);
                int partialCount = _allTweaks.Count(t => t.ApplyState == DebloatApplyState.Partial);

                string partialPart = partialCount > 0 ? string.Format(AppLang.T(" • {0} kısmi", " • {0} partial"), partialCount) : "";
                TxtFooterSummary.Text = string.Format(AppLang.T("Seçili: {0}  |  Uygulanan: {1}/{2}{3}", "Selected: {0}  |  Applied: {1}/{2}{3}"),
                    selectedCount, appliedCount, _allTweaks.Count, partialPart);

                BtnApplySelectedTweaks.Content = selectedToApply > 0
                    ? string.Format(AppLang.T("🛡️ Eksikleri Uygula ({0})", "🛡️ Apply Missing ({0})"), selectedToApply)
                    : AppLang.T("🛡️ Eksikleri Uygula", "🛡️ Apply Missing");
                BtnApplySelectedTweaks.IsEnabled = !_isBusy && selectedToApply > 0;

                BtnRevertSelectedTweaks.Content = selectedRevertable > 0
                    ? string.Format(AppLang.T("↺ Varsayılana Döndür ({0})", "↺ Revert to Default ({0})"), selectedRevertable)
                    : AppLang.T("↺ Varsayılana Döndür", "↺ Revert to Default");
                BtnRevertSelectedTweaks.IsEnabled = !_isBusy && selectedRevertable > 0;
            }
            else if (_activeTab == "Apps")
            {
                int selectedToRemove = _allApps.Count(a => a.IsSelected && a.IsInstalled);
                int selectedToReinstall = _allApps.Count(a => a.IsSelected && a.CanReinstall);
                int installedApps = _allApps.Count(a => a.IsInstalled);

                TxtFooterSummary.Text = string.Format(AppLang.T("Kaldırılacak: {0}  •  Yüklenecek: {1}  |  Kurulu: {2}", "Remove: {0}  •  Install: {1}  |  Installed: {2}"),
                    selectedToRemove, selectedToReinstall, installedApps);

                BtnRemoveSelectedApps.Content = selectedToRemove > 0
                    ? string.Format(AppLang.T("🗑️ Seçilenleri Kaldır ({0})", "🗑️ Remove Selected ({0})"), selectedToRemove)
                    : AppLang.T("🗑️ Seçilenleri Kaldır", "🗑️ Remove Selected");
                BtnRemoveSelectedApps.IsEnabled = !_isBusy && selectedToRemove > 0;

                BtnReinstallSelectedApps.Content = selectedToReinstall > 0
                    ? string.Format(AppLang.T("⬇️ Seçilenleri Yeniden Yükle ({0})", "⬇️ Reinstall Selected ({0})"), selectedToReinstall)
                    : AppLang.T("⬇️ Seçilenleri Yeniden Yükle", "⬇️ Reinstall Selected");
                BtnReinstallSelectedApps.IsEnabled = !_isBusy && selectedToReinstall > 0;
            }
            else if (_activeTab == "Startup")
            {
                int total = _allStartupEntries.Count;
                int enabled = _allStartupEntries.Count(x => x.IsEnabled);
                int disabled = total - enabled;
                TxtFooterSummary.Text = string.Format(
                    AppLang.T("Başlangıç Öğesi: {0}  •  Etkin: {1}  •  Devre Dışı: {2}  (Görev Yöneticisi ile senkronize)",
                              "Startup Items: {0}  •  Enabled: {1}  •  Disabled: {2}  (Synced with Task Manager)"),
                    total, enabled, disabled);
            }
            else
            {
                TxtFooterSummary.Text = string.Format(AppLang.T("Otomatik yedek: {0}  |  Yeniden yüklenebilir uygulama: {1}", "Auto backups: {0}  |  Reinstallable apps: {1}"),
                    _backups.Count, _removedApps.Count);
            }

            UpdateRiskPillVisuals();
        }

        private static bool ContainsIgnoreCase(string source, string query)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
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

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isBusy)
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (!_isBusy) Close();
        }
    }
}
