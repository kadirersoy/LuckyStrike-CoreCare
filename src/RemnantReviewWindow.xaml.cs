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

            if (scanResult != null && scanResult.Inventory != null)
            {
                var inv = scanResult.Inventory;
                int totalProtected = inv.InstalledProgramCount + inv.SteamGameCount + inv.EpicGameCount + inv.PortableAndShortcutCount;
                TxtInventorySummary.Text = string.Format("🛡️ {0} aktif öğe koruma altında", totalProtected);
                TxtInventorySummary.ToolTip = string.Format(
                    "Kurulu program: {0} • Steam: {1} • Epic: {2} • Portable & Kısayol: {3}",
                    inv.InstalledProgramCount, inv.SteamGameCount, inv.EpicGameCount, inv.PortableAndShortcutCount);
            }

            if (scanResult != null && scanResult.IgnoredSkippedCount > 0)
            {
                TxtActionHint.Text = string.Format("🛡️ Silinen Registry anahtarları otomatik yedeklenir • {0} öğe Hariç Tutulanlar nedeniyle gizlendi.",
                    scanResult.IgnoredSkippedCount);
            }

            UpdateFilterButtonStyles();
            UpdateIgnoreListButton();
            ApplyFilters();
            UpdateSelectionSummary();
        }

        private void UpdateIgnoreListButton()
        {
            int ignoreCount = RemnantScanner.LoadIgnoreList().Count;
            BtnIgnoreList.Content = ignoreCount > 0
                ? string.Format("🚫 Hariç Tutulanlar ({0})", ignoreCount)
                : "🚫 Hariç Tutulanlar";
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
            TxtScanSummary.Text = string.Format("{0}/{1} öğe ({2})",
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
            if (selectedDocCount > 0) extra += string.Format(" | ⚠ {0} Belge", selectedDocCount);

            TxtSelectedSummary.Text = string.Format("Seçili: {0} öğe ({1}){2}",
                selectedCount, CleanUpEngine.FormatBytes(selectedBytes), extra);

            BtnCleanSelected.IsEnabled = !IsBusy && selectedCount > 0;
            BtnIgnoreSelected.IsEnabled = !IsBusy && selectedCount > 0;
            BtnRescan.IsEnabled = !IsBusy;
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
            long totalBytes = selected.Sum(i => i.SizeBytes);

            string confirmMsg = string.Format("Seçilen {0} kalıntı öğesi ({1}) kalıcı olarak temizlenecektir.",
                selected.Count, CleanUpEngine.FormatBytes(totalBytes));

            string detail = "";
            if (docCount > 0)
                detail += string.Format("⚠ Seçiminizde {0} adet Belge/Save klasörü bulunuyor (oyun kayıtları içerebilir).\n", docCount);
            if (regCount > 0)
                detail += string.Format("🛡️ {0} Registry kaydı silinmeden önce otomatik .reg dosyasına yedeklenecektir.", regCount);

            if (!AppDialog.Confirm(this, "Kalıntı Temizliği Onayı", confirmMsg,
                "🗑️ Temizle", "İptal",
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

            bool shouldClose = false;
            try
            {
                CleanResult = await _scanner.CleanSelectedAsync(selected, delegate(string status)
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

                string summary = string.Format("Silinen Klasör/Cache: {0} ({1})\nSilinen Registry Kaydı: {2}\nAtlanan / Kilitli: {3}",
                    CleanResult.DeletedFolderCount,
                    CleanUpEngine.FormatBytes(CleanResult.FreedBytes),
                    CleanResult.DeletedRegistryCount,
                    CleanResult.SkippedOrFailedCount);

                string backupDetail = !string.IsNullOrEmpty(CleanResult.RegistryBackupFolder)
                    ? ("🛡️ Registry Yedek Konumu:\n" + CleanResult.RegistryBackupFolder)
                    : null;

                AppDialog.ShowSuccess(this, "Kalıntı Temizliği Tamamlandı", summary, backupDetail);
                shouldClose = true;
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, "Temizlik Hatası", "Kalıntı temizliği sırasında bir hata oluştu.", ex.Message);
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
