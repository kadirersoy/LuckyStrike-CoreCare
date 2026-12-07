using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class RemnantReviewWindow : Window
    {
        private readonly RemnantScanner _scanner;
        private readonly List<RemnantItem> _allItems;
        private readonly ObservableCollection<RemnantItem> _filteredItems;
        private readonly Dictionary<string, RemnantItem> _sessionIgnoredItems;
        private string _activeFilter = "ALL";
        private bool _isCleaning = false;
        private bool _isRescanning = false;

        private bool IsBusy { get { return _isCleaning || _isRescanning; } }

        public RemnantCleanResult CleanResult { get; private set; }

        public RemnantReviewWindow(RemnantScanner scanner, RemnantScanResult scanResult)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _scanner = scanner;
            _allItems = scanResult != null && scanResult.Items != null
                ? new List<RemnantItem>(scanResult.Items)
                : new List<RemnantItem>();
            _filteredItems = new ObservableCollection<RemnantItem>();
            _sessionIgnoredItems = new Dictionary<string, RemnantItem>(StringComparer.OrdinalIgnoreCase);
            RemnantsListBox.ItemsSource = _filteredItems;

            ApplyLocalization();

            if (scanResult != null && scanResult.Inventory != null)
            {
                var inv = scanResult.Inventory;
                int totalProtected = inv.InstalledProgramCount + inv.SteamGameCount + inv.EpicGameCount + inv.PortableAndShortcutCount;
                TxtInventorySummary.Text = string.Format(AppLang.T("🛡️ {0} aktif öğe koruma altında", "🛡️ {0} active items protected"), totalProtected);
                TxtInventorySummary.ToolTip = string.Format(
                    AppLang.T("Kurulu program: {0} • Steam: {1} • Epic: {2} • Portable & Kısayol: {3}",
                              "Installed apps: {0} • Steam: {1} • Epic: {2} • Portable & Shortcuts: {3}"),
                    inv.InstalledProgramCount, inv.SteamGameCount, inv.EpicGameCount, inv.PortableAndShortcutCount);
            }

            if (scanResult != null && scanResult.IgnoredSkippedCount > 0)
            {
                TxtActionHint.Text = string.Format(
                    AppLang.T("🛡️ Silinen Registry anahtarları otomatik yedeklenir • {0} öğe Hariç Tutulanlar nedeniyle gizlendi.",
                              "🛡️ Deleted Registry keys are backed up automatically • {0} items hidden via Ignore List."),
                    scanResult.IgnoredSkippedCount);
            }

            UpdateFilterButtonStyles();
            UpdateIgnoreListButton();
            ApplyFilters();
            UpdateSelectionSummary();
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Kalıntı Temizleyici - Önizleme ve Onay", "Remnant Cleaner - Preview & Confirm");
            TxtTitleMain.Text = AppLang.T("Kalıntı Temizleyici", "Remnant Cleaner");
            TxtTitleSub.Text = AppLang.T("Önizleme & Onay", "Preview & Confirm");
            BtnSelectSafe.Content = AppLang.T("✓ Güvenli Seç", "✓ Select Safe");
            BtnSelectSafe.ToolTip = AppLang.T("Belgeler ve Saved Games hariç klasör/cache kalıntılarını seçer", "Selects folder/cache remnants excluding Documents and Saved Games");
            BtnIgnoreList.ToolTip = AppLang.T("Tarama dışı bırakılan öğeleri görüntüle ve yönet", "View and manage excluded items");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            BtnSelectAllVisible.Content = AppLang.T("Tümü", "All");
            BtnDeselectAll.Content = AppLang.T("Temizle", "Clear");

            BtnFilterAll.Content = AppLang.T("Tümü", "All");
            BtnFilterFolder.Content = AppLang.T("Klasör", "Folder");
            BtnFilterCache.Content = "Cache";
            BtnFilterDocument.Content = AppLang.T("⚠ Belge", "⚠ Document");
            BtnFilterRegistry.Content = "Registry";

            TxtSearchPlaceholder.Text = AppLang.T("🔍 İsim veya yol ara...", "🔍 Search name or path...");
            TxtEmptyState.Text = AppLang.T("Bu kategoride herhangi bir kalıntı bulunamadı.", "No remnants found in this category.");

            ChkUseRecycleBin.Content = AppLang.T("♻️ Klasörleri Geri Dönüşüm Kutusuna taşı", "♻️ Move folders to Recycle Bin");
            TxtActionHint.Text = AppLang.T("🛡️ Silinen Registry anahtarları otomatik yedeklenir.", "🛡️ Deleted Registry keys are backed up automatically.");

            BtnRescan.Content = AppLang.T("🔄 Yeniden Tara", "🔄 Rescan");
            BtnIgnoreSelected.Content = AppLang.T("🚫 Seçilenleri Hariç Tut", "🚫 Ignore Selected");
            BtnCleanSelected.Content = AppLang.T("🗑️ Seçilenleri Temizle", "🗑️ Clean Selected");
            BtnCancel.Content = AppLang.T("Kapat", "Close");
        }

        private void UpdateIgnoreListButton()
        {
            int ignoreCount = RemnantScanner.LoadIgnoreList().Count;
            BtnIgnoreList.Content = ignoreCount > 0
                ? string.Format(AppLang.T("🚫 Hariç Tutulanlar ({0})", "🚫 Ignore List ({0})"), ignoreCount)
                : AppLang.T("🚫 Hariç Tutulanlar", "🚫 Ignore List");
        }

        private void ApplyFilters()
        {
            string query = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";
            _filteredItems.Clear();

            foreach (var item in _allItems)
            {
                if (_activeFilter != "ALL")
                {
                    if (_activeFilter == "Folder" && item.Category != RemnantCategory.Folder) continue;
                    if (_activeFilter == "Cache" && item.Category != RemnantCategory.Cache) continue;
                    if (_activeFilter == "Document" && item.Category != RemnantCategory.Document) continue;
                    if (_activeFilter == "Registry" && item.Category != RemnantCategory.Registry) continue;
                }

                if (!string.IsNullOrEmpty(query))
                {
                    bool matchName = item.Name != null && item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchPath = item.FullPath != null && item.FullPath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchSrc = item.SourceLocation != null && item.SourceLocation.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchPath && !matchSrc) continue;
                }

                _filteredItems.Add(item);
            }

            long visibleSize = _filteredItems.Sum(i => i.SizeBytes);
            TxtScanSummary.Text = string.Format(AppLang.T("{0}/{1} öğe ({2})", "{0}/{1} items ({2})"),
                _filteredItems.Count, _allItems.Count, CleanUpEngine.FormatBytes(visibleSize));

            TxtEmptyState.Visibility = _filteredItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateSelectionSummary()
        {
            int selectedCount = 0;
            int selectedRegCount = 0;
            int selectedDocCount = 0;
            long selectedBytes = 0;

            foreach (var item in _allItems)
            {
                if (item.IsSelected)
                {
                    selectedCount++;
                    selectedBytes += item.SizeBytes;
                    if (item.Category == RemnantCategory.Registry) selectedRegCount++;
                    if (item.HasSaveWarning) selectedDocCount++;
                }
            }

            string extra = "";
            if (selectedRegCount > 0) extra += string.Format(" | {0} Registry", selectedRegCount);
            if (selectedDocCount > 0) extra += string.Format(AppLang.T(" | ⚠ {0} Belge", " | ⚠ {0} Document"), selectedDocCount);

            TxtSelectedSummary.Text = string.Format(AppLang.T("Seçili: {0} öğe ({1}){2}", "Selected: {0} items ({1}){2}"),
                selectedCount, CleanUpEngine.FormatBytes(selectedBytes), extra);

            BtnCleanSelected.IsEnabled = !IsBusy && selectedCount > 0;
            BtnIgnoreSelected.IsEnabled = !IsBusy && selectedCount > 0;
            BtnRescan.IsEnabled = !IsBusy;
            ChkUseRecycleBin.IsEnabled = !IsBusy;
        }

        private void UpdateFilterButtonStyles()
        {
            Button[] buttons = new Button[] { BtnFilterAll, BtnFilterFolder, BtnFilterCache, BtnFilterDocument, BtnFilterRegistry };
            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var defaultBrush = new SolidColorBrush(Color.FromRgb(49, 55, 84));

            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                btn.BorderBrush = (btn.Tag as string) == _activeFilter ? activeBrush : defaultBrush;
            }
        }

        private void BtnFilter_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeFilter = btn.Tag as string ?? "ALL";
            UpdateFilterButtonStyles();
            ApplyFilters();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            TxtSearch.Focus();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtSearch.Text);
            TxtSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyFilters();
        }

        private void ItemCheckBox_Click(object sender, RoutedEventArgs e) { UpdateSelectionSummary(); }

        private void ItemCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (IsBusy) return;
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is CheckBox || dep is Button) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as RemnantItem : null;
            if (item != null)
            {
                item.IsSelected = !item.IsSelected;
                UpdateSelectionSummary();
            }
        }

        private void BtnIgnoreSingleItem_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RemnantItem : null;
            if (item == null) return;

            IgnoreItems(new List<RemnantItem> { item });
        }

        private void BtnIgnoreSelected_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            var selected = _allItems.Where(i => i.IsSelected).ToList();
            if (selected.Count == 0) return;

            IgnoreItems(selected);
        }

        private void IgnoreItems(List<RemnantItem> itemsToIgnore)
        {
            if (itemsToIgnore == null || itemsToIgnore.Count == 0) return;

            int added = RemnantScanner.AddToIgnoreList(itemsToIgnore);
            foreach (var item in itemsToIgnore)
            {
                item.IsSelected = false;
                string norm = RemnantScanner.NormalizeIgnorePath(item.FullPath);
                if (!string.IsNullOrEmpty(norm))
                    _sessionIgnoredItems[norm] = item;
                _allItems.Remove(item);
            }

            UpdateIgnoreListButton();
            ApplyFilters();
            UpdateSelectionSummary();

            TxtActionHint.Text = itemsToIgnore.Count == 1
                ? string.Format("🚫 '{0}' Hariç Tutulanlar listesine eklendi (bir daha taramada gösterilmeyecek).", itemsToIgnore[0].Name)
                : string.Format("🚫 {0} öğe Hariç Tutulanlar listesine eklendi.", added > 0 ? added : itemsToIgnore.Count);
            AppSound.Play(AppSoundKind.Info);
        }

        private void BtnIgnoreList_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            var dlg = new RemnantIgnoreListWindow();
            dlg.Owner = this;
            dlg.ShowDialog();

            if (dlg.WasModified)
            {
                int restoredNow = 0;
                int needsRescanCount = 0;
                foreach (var path in dlg.RemovedPaths)
                {
                    string norm = RemnantScanner.NormalizeIgnorePath(path);
                    RemnantItem cached;
                    if (!string.IsNullOrEmpty(norm) && _sessionIgnoredItems.TryGetValue(norm, out cached))
                    {
                        _sessionIgnoredItems.Remove(norm);
                        if (!_allItems.Contains(cached))
                        {
                            _allItems.Add(cached);
                            restoredNow++;
                        }
                    }
                    else
                    {
                        needsRescanCount++;
                    }
                }

                if (restoredNow > 0)
                {
                    _allItems.Sort(delegate(RemnantItem a, RemnantItem b)
                    {
                        int regCmp = (a.Category == RemnantCategory.Registry ? 1 : 0).CompareTo(b.Category == RemnantCategory.Registry ? 1 : 0);
                        if (regCmp != 0) return regCmp;
                        int sizeCmp = b.SizeBytes.CompareTo(a.SizeBytes);
                        if (sizeCmp != 0) return sizeCmp;
                        return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    });
                }

                UpdateIgnoreListButton();
                ApplyFilters();
                UpdateSelectionSummary();

                if (needsRescanCount > 0)
                {
                    TxtActionHint.Text = string.Format("ℹ️ {0} öğe Hariç Tutulanlardan çıkarıldı — güncel liste için 'Yeniden Tara' butonuna basabilirsiniz.", needsRescanCount);
                }
                else if (restoredNow > 0)
                {
                    TxtActionHint.Text = string.Format("ℹ️ {0} öğe Hariç Tutulanlardan çıkarılıp listeye geri eklendi.", restoredNow);
                }
            }
            else
            {
                UpdateIgnoreListButton();
            }
        }

        private async void BtnRescan_Click(object sender, RoutedEventArgs e)
        {
            if (IsBusy || _scanner == null) return;

            _isRescanning = true;
            BtnRescan.IsEnabled = false;
            BtnCleanSelected.IsEnabled = false;
            BtnIgnoreSelected.IsEnabled = false;
            BtnIgnoreList.IsEnabled = false;
            BtnCancel.IsEnabled = false;
            BtnTitleClose.IsEnabled = false;
            RescanProgressBar.Visibility = Visibility.Visible;
            TxtActionHint.Text = "Sistem envanteri ve kalıntılar yeniden taranıyor...";

            try
            {
                var newResult = await _scanner.ScanAsync(delegate(string status)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtActionHint.Text = status; }));
                }, CancellationToken.None);

                _sessionIgnoredItems.Clear();
                _allItems.Clear();
                if (newResult != null && newResult.Items != null)
                {
                    _allItems.AddRange(newResult.Items);
                }

                if (newResult != null && newResult.Inventory != null)
                {
                    var inv = newResult.Inventory;
                    int totalProtected = inv.InstalledProgramCount + inv.SteamGameCount + inv.EpicGameCount + inv.PortableAndShortcutCount;
                    TxtInventorySummary.Text = string.Format("🛡️ {0} aktif öğe koruma altında", totalProtected);
                    TxtInventorySummary.ToolTip = string.Format(
                        "Kurulu program: {0} • Steam: {1} • Epic: {2} • Portable & Kısayol: {3}",
                        inv.InstalledProgramCount, inv.SteamGameCount, inv.EpicGameCount, inv.PortableAndShortcutCount);
                }

                UpdateIgnoreListButton();
                ApplyFilters();

                int skipped = newResult != null ? newResult.IgnoredSkippedCount : 0;
                TxtActionHint.Text = skipped > 0
                    ? string.Format("✓ Yeniden tarama tamamlandı: {0} olası kalıntı bulundu ({1} öğe Hariç Tutulanlar nedeniyle gizlendi).", _allItems.Count, skipped)
                    : string.Format("✓ Yeniden tarama tamamlandı: {0} olası kalıntı bulundu.", _allItems.Count);
                AppSound.Play(AppSoundKind.Info);
            }
            catch (Exception ex)
            {
                TxtActionHint.Text = "Yeniden tarama sırasında hata oluştu.";
                AppDialog.ShowError(this, "Tarama Hatası", "Kalıntılar yeniden taranırken bir hata oluştu.", ex.Message);
            }
            finally
            {
                _isRescanning = false;
                RescanProgressBar.Visibility = Visibility.Collapsed;
                BtnIgnoreList.IsEnabled = true;
                BtnCancel.IsEnabled = true;
                BtnTitleClose.IsEnabled = true;
                UpdateSelectionSummary();
            }
        }

        private void BtnSelectSafe_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _filteredItems)
                item.IsSelected = !item.HasSaveWarning && item.Category != RemnantCategory.Document;
            UpdateSelectionSummary();
        }

        private void BtnSelectAllVisible_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _filteredItems) item.IsSelected = true;
            UpdateSelectionSummary();
        }

        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _allItems) item.IsSelected = false;
            UpdateSelectionSummary();
        }

        private void BtnOpenItemFolder_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            string path = btn.Tag as string;
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                try { Process.Start("explorer.exe", string.Format("\"{0}\"", path)); }
                catch { }
            }
        }

        private async void BtnCleanSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = _allItems.Where(i => i.IsSelected).ToList();
            if (selected.Count == 0) return;

            int docCount = selected.Count(i => i.HasSaveWarning);
            int regCount = selected.Count(i => i.Category == RemnantCategory.Registry);
            int folderCount = selected.Count - regCount;
            long totalBytes = selected.Sum(i => i.SizeBytes);
            bool useRecycleBin = ChkUseRecycleBin.IsChecked == true;

            string confirmMsg = (useRecycleBin && folderCount > 0)
                ? string.Format(AppLang.T(
                    "Seçilen {0} kalıntı öğesi ({1}) temizlenecektir. Klasörler Geri Dönüşüm Kutusuna taşınacaktır.",
                    "{0} selected remnant items ({1}) will be cleaned. Folders will be moved to the Recycle Bin."),
                    selected.Count, CleanUpEngine.FormatBytes(totalBytes))
                : string.Format(AppLang.T(
                    "Seçilen {0} kalıntı öğesi ({1}) kalıcı olarak temizlenecektir.",
                    "{0} selected remnant items ({1}) will be permanently deleted."),
                    selected.Count, CleanUpEngine.FormatBytes(totalBytes));

            string detail = "";
            if (docCount > 0)
                detail += string.Format(AppLang.T(
                    "⚠ Seçiminizde {0} adet Belge/Save klasörü bulunuyor (oyun kayıtları içerebilir).\n",
                    "⚠ Selection includes {0} Document/Save folders (may contain game saves).\n"), docCount);
            if (regCount > 0)
                detail += string.Format(AppLang.T(
                    "🛡️ {0} Registry kaydı silinmeden önce otomatik .reg dosyasına yedeklenecektir.",
                    "🛡️ {0} Registry keys will be backed up to .reg files before deletion."), regCount);

            if (!AppDialog.Confirm(this,
                AppLang.T("Kalıntı Temizliği Onayı", "Confirm Remnant Cleanup"),
                confirmMsg,
                useRecycleBin && folderCount > 0 ? AppLang.T("♻️ Temizle", "♻️ Clean") : AppLang.T("🗑️ Kalıcı Sil", "🗑️ Delete Permanently"),
                AppLang.T("İptal", "Cancel"),
                docCount > 0 ? AppDialogTone.Warning : AppDialogTone.Question,
                string.IsNullOrWhiteSpace(detail) ? null : detail.Trim()))
            {
                return;
            }

            _isCleaning = true;
            BtnRescan.IsEnabled = false;
            BtnCleanSelected.IsEnabled = false;
            BtnIgnoreSelected.IsEnabled = false;
            BtnIgnoreList.IsEnabled = false;
            BtnCancel.IsEnabled = false;
            BtnTitleClose.IsEnabled = false;
            ChkUseRecycleBin.IsEnabled = false;

            bool shouldClose = false;
            try
            {
                CleanResult = await _scanner.CleanSelectedAsync(selected, useRecycleBin, delegate(string status)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtActionHint.Text = status; }));
                }, CancellationToken.None);

                foreach (var s in selected)
                {
                    if (CleanResult.SucceededItems.Contains(s))
                        _allItems.Remove(s);
                    else
                        s.IsSelected = false;
                }

                ApplyFilters();
                UpdateSelectionSummary();

                string folderLabel = CleanResult.UsedRecycleBin
                    ? AppLang.T("Geri Dönüşüm Kutusuna Taşınan Klasör", "Folders Moved to Recycle Bin")
                    : AppLang.T("Silinen Klasör/Cache", "Deleted Folders/Caches");

                string summary = string.Format(
                    AppLang.T("{0}: {1} ({2})\nSilinen Registry Kaydı: {3}\nAtlanan / Kilitli: {4}",
                              "{0}: {1} ({2})\nDeleted Registry Keys: {3}\nSkipped / Locked: {4}"),
                    folderLabel,
                    CleanResult.DeletedFolderCount,
                    CleanUpEngine.FormatBytes(CleanResult.FreedBytes),
                    CleanResult.DeletedRegistryCount,
                    CleanResult.SkippedOrFailedCount);

                string backupDetail = !string.IsNullOrEmpty(CleanResult.RegistryBackupFolder)
                    ? (AppLang.T("🛡️ Registry Yedek Konumu:\n", "🛡️ Registry Backup Location:\n") + CleanResult.RegistryBackupFolder)
                    : null;

                AppDialog.ShowSuccess(this, AppLang.T("Kalıntı Temizliği Tamamlandı", "Remnant Cleanup Completed"), summary, backupDetail);
                shouldClose = true;
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Temizlik Hatası", "Cleanup Error"), AppLang.T("Kalıntı temizliği sırasında bir hata oluştu.", "An error occurred during remnant cleanup."), ex.Message);
            }
            finally
            {
                _isCleaning = false;
                BtnIgnoreList.IsEnabled = true;
                BtnCancel.IsEnabled = true;
                BtnTitleClose.IsEnabled = true;
                UpdateSelectionSummary();
            }

            if (shouldClose)
            {
                DialogResult = true;
                Close();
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
            if (IsBusy)
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (!IsBusy) Close();
        }
    }
}
