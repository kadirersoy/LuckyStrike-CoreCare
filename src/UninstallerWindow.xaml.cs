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
    public partial class UninstallerWindow : Window
    {
        private readonly CleanUpEngine _cleanEngine;
        private readonly ProgramUninstallerEngine _uninstallerEngine;

        private readonly List<InstalledProgramItem> _allPrograms = new List<InstalledProgramItem>();
        private readonly ObservableCollection<InstalledProgramItem> _filteredPrograms = new ObservableCollection<InstalledProgramItem>();

        private readonly List<UninstallerLeftoverItem> _allLeftovers = new List<UninstallerLeftoverItem>();
        private readonly ObservableCollection<UninstallerLeftoverItem> _filteredLeftovers = new ObservableCollection<UninstallerLeftoverItem>();

        private InstalledProgramItem _activeTargetApp;
        private string _leftoverFilter = "ALL";
        private bool _isBusy = false;

        public UninstallerWindow(CleanUpEngine cleanEngine)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _cleanEngine = cleanEngine;
            _uninstallerEngine = new ProgramUninstallerEngine(cleanEngine);

            ProgramsListBox.ItemsSource = _filteredPrograms;
            LeftoversListBox.ItemsSource = _filteredLeftovers;

            ApplyLocalization();
            UpdateLeftoverFilterButtonStyles();

            Loaded += async delegate
            {
                await RefreshProgramsListAsync();
            };
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Program Kaldırıcı - CoreCare", "Program Uninstaller - CoreCare");
            TxtTitle.Text = AppLang.T("Program Kaldırıcı", "Program Uninstaller");
            TxtSubtitle.Text = AppLang.T(
                "Uygulama kaldırma, derin kalıntı ve Registry temizliği",
                "Uninstall programs and clean deep file & Registry leftovers");

            TxtSearchPlaceholder.Text = AppLang.T("🔍 Program adı veya yayıncı ara...", "🔍 Search program or publisher...");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            LblSort.Text = AppLang.T("Sırala:", "Sort:");
            int prevSort = CmbSort.SelectedIndex;
            CmbSort.Items.Clear();
            CmbSort.Items.Add(AppLang.T("Ad (A–Z)", "Name (A–Z)"));
            CmbSort.Items.Add(AppLang.T("Boyut (En Büyük)", "Size (Largest)"));
            CmbSort.Items.Add(AppLang.T("Tarih (En Yeni)", "Date (Newest)"));
            CmbSort.SelectedIndex = prevSort >= 0 ? prevSort : 0;

            BtnRefreshPrograms.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");
            ChkRestorePointBeforeUninstall.Content = AppLang.T(
                "🛡️ Kaldırmadan önce Sistem Geri Yükleme Noktası oluştur",
                "🛡️ Create System Restore Point before uninstalling");

            TxtEmptyPrograms.Text = AppLang.T("Aramayla eşleşen kurulu program bulunamadı.", "No installed programs match your search.");
            TxtEmptyLeftovers.Text = AppLang.T("Bu program için herhangi bir dosya veya Registry kalıntısı bulunamadı.", "No file or Registry leftovers were found for this program.");

            BtnSelectSafeLeftovers.Content = AppLang.T("✓ Güvenli Seç", "✓ Select Safe");
            BtnSelectAllLeftovers.Content = AppLang.T("Tümü", "All");
            BtnDeselectAllLeftovers.Content = AppLang.T("Temizle", "Clear");

            BtnLFilterAll.Content = AppLang.T("Tümü", "All");
            BtnLFilterFiles.Content = AppLang.T("Klasör / Dosya", "Folders / Files");
            BtnLFilterShortcuts.Content = AppLang.T("Kısayol", "Shortcuts");
            BtnLFilterRegistry.Content = "Registry";
            BtnLFilterSystem.Content = AppLang.T("Görev / Servis", "Tasks / Services");
            BtnLFilterDocs.Content = AppLang.T("⚠ Belge", "⚠ Docs");

            BtnBackToPrograms.Content = AppLang.T("← Programlara Dön", "← Back to Programs");
            BtnRescanLeftovers.Content = AppLang.T("🔄 Yeniden Tara", "🔄 Rescan");
            BtnCleanLeftovers.Content = AppLang.T("🗑️ Seçilen Artıkları Temizle", "🗑️ Clean Selected Leftovers");
            BtnClose.Content = AppLang.T("Kapat", "Close");

            TxtActionHint.Text = AppLang.T(
                "🛡️ Silinen Registry anahtarları otomatik yedeklenir • Dosya/klasörler kalıcı silinir.",
                "🛡️ Deleted Registry keys are backed up automatically • Files/folders are deleted permanently.");
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            WorkProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            ProgramsListBox.IsEnabled = !busy;
            LeftoversListBox.IsEnabled = !busy;
            BtnRefreshPrograms.IsEnabled = !busy;
            CmbSort.IsEnabled = !busy;
            ChkRestorePointBeforeUninstall.IsEnabled = !busy;
            BtnBackToPrograms.IsEnabled = !busy;
            BtnRescanLeftovers.IsEnabled = !busy;
            BtnClose.IsEnabled = !busy;
            BtnTitleClose.IsEnabled = !busy;
            UpdateLeftoverSelectionSummary();
        }

        public async Task RefreshProgramsListAsync()
        {
            if (_isBusy) return;
            SetBusy(true);
            TxtStatusSummary.Text = AppLang.T("Kurulu programlar taranıyor...", "Loading installed programs...");

            try
            {
                var list = await _uninstallerEngine.LoadInstalledProgramsAsync();
                _allPrograms.Clear();
                _allPrograms.AddRange(list);
                ApplyProgramFilterAndSort();

                TxtStatusSummary.Text = string.Format(
                    AppLang.T("{0} kurulu program listelendi. Kaldırabilir veya 🔍 ile artıklarını tarayabilirsiniz.",
                              "{0} installed programs loaded. Uninstall or click 🔍 to scan leftovers."),
                    _allPrograms.Count);
            }
            catch (Exception ex)
            {
                TxtStatusSummary.Text = AppLang.T("Programlar yüklenirken hata: ", "Failed to load programs: ") + ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ApplyProgramFilterAndSort()
        {
            string q = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";
            var matched = new List<InstalledProgramItem>();

            foreach (var p in _allPrograms)
            {
                if (!string.IsNullOrEmpty(q))
                {
                    bool hitName = p.DisplayName != null && p.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool hitPub = p.Publisher != null && p.Publisher.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool hitLoc = p.InstallLocation != null && p.InstallLocation.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hitName && !hitPub && !hitLoc) continue;
                }
                matched.Add(p);
            }

            int sortIdx = CmbSort != null ? CmbSort.SelectedIndex : 0;
            matched.Sort(delegate(InstalledProgramItem a, InstalledProgramItem b)
            {
                if (sortIdx == 1)
                {
                    int c = b.EstimatedSizeBytes.CompareTo(a.EstimatedSizeBytes);
                    return c != 0 ? c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                }
                if (sortIdx == 2)
                {
                    int c = b.InstallDateSortValue.CompareTo(a.InstallDateSortValue);
                    return c != 0 ? c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                }
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            _filteredPrograms.Clear();
            foreach (var item in matched)
                _filteredPrograms.Add(item);

            TxtEmptyPrograms.Visibility = _filteredPrograms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (PanelPrograms.Visibility == Visibility.Visible)
            {
                TxtStageBadge.Text = string.Format(AppLang.T("{0} program", "{0} apps"), _filteredPrograms.Count);
            }
        }

        private void SwitchToStage(bool showLeftovers)
        {
            PanelPrograms.Visibility = showLeftovers ? Visibility.Collapsed : Visibility.Visible;
            PanelLeftovers.Visibility = showLeftovers ? Visibility.Visible : Visibility.Collapsed;

            BtnBackToPrograms.Visibility = showLeftovers ? Visibility.Visible : Visibility.Collapsed;
            BtnRescanLeftovers.Visibility = showLeftovers ? Visibility.Visible : Visibility.Collapsed;
            BtnCleanLeftovers.Visibility = showLeftovers ? Visibility.Visible : Visibility.Collapsed;

            if (!showLeftovers)
                ApplyProgramFilterAndSort();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtSearch.Text);
            TxtSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyProgramFilterAndSort();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            TxtSearch.Focus();
        }

        private void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
                ApplyProgramFilterAndSort();
        }

        private async void BtnRefreshPrograms_Click(object sender, RoutedEventArgs e)
        {
            await RefreshProgramsListAsync();
        }

        private void BtnOpenAppFolder_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as InstalledProgramItem : null;
            if (item == null || !item.CanOpenFolder) return;
            try { Process.Start("explorer.exe", string.Format("\"{0}\"", item.InstallLocation)); }
            catch { }
        }

        private async void BtnForceScanApp_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var app = btn != null ? btn.Tag as InstalledProgramItem : null;
            if (app == null) return;

            await ScanAndShowLeftoversAsync(app);
        }

        private async void BtnUninstallApp_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var app = btn != null ? btn.Tag as InstalledProgramItem : null;
            if (app == null) return;

            string msg = string.Format(AppLang.T(
                "'{0}' programının kendi kaldırıcısı çalıştırılacak, işlem tamamlandıktan sonra geride kalan dosya, kısayol, servis ve Registry artıkları otomatik taranacaktır.",
                "The built-in uninstaller for '{0}' will be launched, followed by a deep scan for leftover files, shortcuts, services, and Registry keys."),
                app.DisplayName);

            if (!AppDialog.Confirm(this,
                AppLang.T("Program Kaldırma Onayı", "Confirm Uninstall"),
                msg,
                AppLang.T("🗑️ Kaldırmayı Başlat", "🗑️ Start Uninstall"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Question,
                string.IsNullOrWhiteSpace(app.InstallLocation) ? null : (AppLang.T("Konum: ", "Location: ") + app.InstallLocation)))
                return;

            if (ChkRestorePointBeforeUninstall.IsChecked == true)
            {
                if (!CleanUpEngine.IsAdministrator())
                {
                    AppDialog.ShowWarning(this,
                        AppLang.T("Yönetici Yetkisi Gerekli", "Administrator Required"),
                        AppLang.T("Sistem Geri Yükleme Noktası oluşturmak için Yönetici yetkisi gerekir.",
                                  "Administrator privileges are required to create a System Restore Point."));
                    return;
                }

                SetBusy(true);
                TxtStatusSummary.Text = AppLang.T("Sistem Geri Yükleme Noktası oluşturuluyor...", "Creating System Restore Point...");
                bool rpOk = await _cleanEngine.CreateRestorePointAsync();
                SetBusy(false);

                if (!rpOk)
                {
                    if (!AppDialog.Confirm(this,
                        AppLang.T("Geri Yükleme Noktası Başarısız", "Restore Point Failed"),
                        AppLang.T("Sistem Geri Yükleme Noktası oluşturulamadı. Yine de program kaldırma işlemine devam edilsin mi?",
                                  "Could not create System Restore Point. Continue uninstalling anyway?"),
                        AppLang.T("Devam Et", "Continue"),
                        AppLang.T("İptal", "Cancel"),
                        AppDialogTone.Warning))
                        return;
                }
            }

            SetBusy(true);
            try
            {
                TxtStatusSummary.Text = string.Format(AppLang.T("Kaldırıcı çalıştırılıyor: {0}...", "Running uninstaller for {0}..."), app.DisplayName);
                await _uninstallerEngine.RunBuiltInUninstallerAsync(app, delegate(string s)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtStatusSummary.Text = s; }));
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppDialog.ShowWarning(this,
                    AppLang.T("Kaldırıcı Uyarısı", "Uninstaller Notice"),
                    AppLang.T("Programın yerleşik kaldırıcısı başlatılamadı veya hata ile kapandı; artık taramasına yine de devam edebilirsiniz.",
                              "Built-in uninstaller could not run or exited with an error; you can still run a leftover scan."),
                    ex.Message);
            }
            finally
            {
                SetBusy(false);
            }

            await ScanAndShowLeftoversAsync(app);
        }

        private async Task ScanAndShowLeftoversAsync(InstalledProgramItem app)
        {
            _activeTargetApp = app;
            _leftoverFilter = "ALL";
            UpdateLeftoverFilterButtonStyles();
            TxtTargetAppHeader.Text = string.Format(
                AppLang.T("Kalıntılar: {0}", "Leftovers: {0}"),
                app.DisplayName);
            SwitchToStage(true);

            SetBusy(true);
            _allLeftovers.Clear();
            _filteredLeftovers.Clear();
            TxtStatusSummary.Text = string.Format(
                AppLang.T("Derin kalıntı ve Registry taraması yapılıyor: {0}...", "Scanning deep file & Registry leftovers for {0}..."),
                app.DisplayName);

            try
            {
                var found = await _uninstallerEngine.ScanProgramLeftoversAsync(app, delegate(string s)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtStatusSummary.Text = s; }));
                }, CancellationToken.None);

                _allLeftovers.AddRange(found);
                ApplyLeftoverFilter();
                UpdateLeftoverSelectionSummary();

                long totalBytes = _allLeftovers.Sum(i => i.SizeBytes);
                TxtStatusSummary.Text = _allLeftovers.Count > 0
                    ? string.Format(
                        AppLang.T("{0} için {1} kalıntı bulundu ({2}). İnceleyip temizleyebilirsiniz.",
                                  "Found {1} leftovers ({2}) for {0}. Review and clean safely."),
                        app.DisplayName, _allLeftovers.Count, CleanUpEngine.FormatBytes(totalBytes))
                    : string.Format(
                        AppLang.T("{0} tamamen temiz görünüyor — geride kalıntı bulunamadı.",
                                  "{0} appears completely clean — no leftovers detected."),
                        app.DisplayName);

                AppSound.Play(_allLeftovers.Count > 0 ? AppSoundKind.Info : AppSoundKind.Success);
            }
            catch (Exception ex)
            {
                TxtStatusSummary.Text = AppLang.T("Tarama hatası: ", "Scan error: ") + ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ApplyLeftoverFilter()
        {
            _filteredLeftovers.Clear();
            foreach (var item in _allLeftovers)
            {
                if (_leftoverFilter == "FILES" &&
                    item.Kind != UninstallerLeftoverKind.Folder &&
                    item.Kind != UninstallerLeftoverKind.File)
                    continue;
                if (_leftoverFilter == "SHORTCUT" && item.Kind != UninstallerLeftoverKind.Shortcut)
                    continue;
                if (_leftoverFilter == "REGISTRY" &&
                    item.Kind != UninstallerLeftoverKind.RegistryKey &&
                    item.Kind != UninstallerLeftoverKind.RegistryValue)
                    continue;
                if (_leftoverFilter == "SYSTEM" &&
                    item.Kind != UninstallerLeftoverKind.ScheduledTask &&
                    item.Kind != UninstallerLeftoverKind.WindowsService)
                    continue;
                if (_leftoverFilter == "DOCS" && !item.HasSaveWarning)
                    continue;

                _filteredLeftovers.Add(item);
            }

            TxtEmptyLeftovers.Visibility = _filteredLeftovers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            TxtStageBadge.Text = string.Format(AppLang.T("{0} kalıntı", "{0} leftovers"), _allLeftovers.Count);
        }

        private void UpdateLeftoverFilterButtonStyles()
        {
            Button[] btns = new Button[] { BtnLFilterAll, BtnLFilterFiles, BtnLFilterShortcuts, BtnLFilterRegistry, BtnLFilterSystem, BtnLFilterDocs };
            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var defaultBrush = new SolidColorBrush(Color.FromRgb(49, 55, 84));
            foreach (var b in btns)
            {
                if (b == null) continue;
                b.BorderBrush = (b.Tag as string) == _leftoverFilter ? activeBrush : defaultBrush;
            }
        }

        private void UpdateLeftoverSelectionSummary()
        {
            if (TxtLeftoverStats == null || BtnCleanLeftovers == null) return;
            var sel = _allLeftovers.Where(i => i.IsSelected).ToList();
            long bytes = sel.Sum(i => i.SizeBytes);
            TxtLeftoverStats.Text = string.Format(AppLang.T("Seçili: {0}/{1} ({2})", "Selected: {0}/{1} ({2})"),
                sel.Count, _allLeftovers.Count, CleanUpEngine.FormatBytes(bytes));
            BtnCleanLeftovers.IsEnabled = !_isBusy && sel.Count > 0;
            BtnSelectSafeLeftovers.IsEnabled = !_isBusy && _allLeftovers.Count > 0;
            BtnSelectAllLeftovers.IsEnabled = !_isBusy && _filteredLeftovers.Count > 0;
            BtnDeselectAllLeftovers.IsEnabled = !_isBusy && sel.Count > 0;
        }

        private void BtnLeftoverFilter_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _leftoverFilter = btn.Tag as string ?? "ALL";
            UpdateLeftoverFilterButtonStyles();
            ApplyLeftoverFilter();
            UpdateLeftoverSelectionSummary();
        }

        private void LeftoverCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateLeftoverSelectionSummary();
        }

        private void LeftoverCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isBusy) return;
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is CheckBox || dep is Button) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as UninstallerLeftoverItem : null;
            if (item != null)
            {
                item.IsSelected = !item.IsSelected;
                UpdateLeftoverSelectionSummary();
            }
        }

        private void BtnSelectSafeLeftovers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var i in _allLeftovers)
                i.IsSelected = !i.HasSaveWarning;
            UpdateLeftoverSelectionSummary();
        }

        private void BtnSelectAllLeftovers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var i in _filteredLeftovers)
                i.IsSelected = true;
            UpdateLeftoverSelectionSummary();
        }

        private void BtnDeselectAllLeftovers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var i in _allLeftovers)
                i.IsSelected = false;
            UpdateLeftoverSelectionSummary();
        }

        private void BtnOpenLeftoverLocation_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as UninstallerLeftoverItem : null;
            if (item == null || string.IsNullOrWhiteSpace(item.FullPath)) return;
            try
            {
                if (Directory.Exists(item.FullPath))
                    Process.Start("explorer.exe", string.Format("\"{0}\"", item.FullPath));
                else if (File.Exists(item.FullPath))
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", item.FullPath));
            }
            catch { }
        }

        private async void BtnBackToPrograms_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SwitchToStage(false);
            await RefreshProgramsListAsync();
        }

        private async void BtnRescanLeftovers_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || _activeTargetApp == null) return;
            await ScanAndShowLeftoversAsync(_activeTargetApp);
        }

        private async void BtnCleanLeftovers_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _allLeftovers.Where(i => i.IsSelected).ToList();
            if (selected.Count == 0) return;

            bool needsAdmin = selected.Any(i =>
                i.Kind == UninstallerLeftoverKind.WindowsService ||
                i.Kind == UninstallerLeftoverKind.ScheduledTask ||
                string.Equals(i.RegistryHiveName, "HKLM64", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(i.RegistryHiveName, "HKLM32", StringComparison.OrdinalIgnoreCase));

            if (needsAdmin && !CleanUpEngine.IsAdministrator())
            {
                AppDialog.ShowWarning(this,
                    AppLang.T("Yönetici Yetkisi Gerekli", "Administrator Required"),
                    AppLang.T("HKLM Registry kayıtlarını, servisleri veya zamanlanmış görevleri silmek için Yönetici yetkisi gerekir.",
                              "Administrator privileges are required to remove HKLM Registry entries, Services, or Scheduled Tasks."));
                return;
            }

            long totalBytes = selected.Sum(i => i.SizeBytes);
            int regCount = selected.Count(i => i.Kind == UninstallerLeftoverKind.RegistryKey || i.Kind == UninstallerLeftoverKind.RegistryValue);
            int docCount = selected.Count(i => i.HasSaveWarning);

            string msg = string.Format(AppLang.T(
                "Seçilen {0} kalıntı öğesi ({1}) doğrudan ve kalıcı olarak silinecektir.",
                "{0} selected leftover items ({1}) will be permanently deleted directly."),
                selected.Count, CleanUpEngine.FormatBytes(totalBytes));

            string detail = "";
            if (docCount > 0)
                detail += string.Format(AppLang.T("⚠ Seçimde {0} adet Belge/Save klasörü var.\n", "⚠ Selection contains {0} Document/Save folders.\n"), docCount);
            if (regCount > 0)
                detail += string.Format(AppLang.T("🛡️ {0} Registry öğesi silinmeden önce otomatik .reg dosyasına yedeklenecektir.", "🛡️ {0} Registry entries will be backed up to .reg before deletion."), regCount);

            if (!AppDialog.Confirm(this,
                AppLang.T("Artık Temizliği Onayı", "Confirm Leftover Cleanup"),
                msg,
                AppLang.T("🗑️ Kalıcı Sil", "🗑️ Delete Permanently"),
                AppLang.T("İptal", "Cancel"),
                docCount > 0 ? AppDialogTone.Warning : AppDialogTone.Question,
                string.IsNullOrWhiteSpace(detail) ? null : detail.Trim()))
                return;

            SetBusy(true);
            try
            {
                var res = await _uninstallerEngine.CleanLeftoversAsync(_activeTargetApp, selected, delegate(string s)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtStatusSummary.Text = s; }));
                }, CancellationToken.None);

                foreach (var s in selected)
                {
                    if (res.SucceededItems.Contains(s))
                        _allLeftovers.Remove(s);
                    else
                        s.IsSelected = false;
                }

                ApplyLeftoverFilter();
                UpdateLeftoverSelectionSummary();

                string summary = string.Format(AppLang.T(
                    "Klasör/Dosya: {0} ({1})\nKısayol: {2}\nRegistry Öğesi: {3}\nGörev/Servis: {4}\nAtlanan/Kilitli: {5}",
                    "Folders/Files: {0} ({1})\nShortcuts: {2}\nRegistry Items: {3}\nTasks/Services: {4}\nSkipped/Locked: {5}"),
                    res.DeletedFilesOrFolders,
                    CleanUpEngine.FormatBytes(res.FreedBytes),
                    res.DeletedShortcuts,
                    res.DeletedRegistryItems,
                    res.DeletedServicesOrTasks,
                    res.SkippedOrFailed);

                string backupInfo = !string.IsNullOrEmpty(res.RegistryBackupFolder)
                    ? (AppLang.T("🛡️ Registry Yedek Konumu:\n", "🛡️ Registry Backup Location:\n") + res.RegistryBackupFolder)
                    : null;

                AppSound.Play(AppSoundKind.Success);
                AppDialog.ShowSuccess(this,
                    AppLang.T("Kalıntı Temizliği Tamamlandı", "Leftover Cleanup Completed"),
                    summary,
                    backupInfo);

                TxtStatusSummary.Text = string.Format(
                    AppLang.T("Temizlik tamamlandı — kalan artık: {0}", "Cleanup finished — remaining leftovers: {0}"),
                    _allLeftovers.Count);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Temizlik Hatası", "Cleanup Error"), ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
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
