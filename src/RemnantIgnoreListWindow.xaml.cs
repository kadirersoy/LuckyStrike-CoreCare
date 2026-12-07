using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class RemnantIgnoreListWindow : Window
    {
        private readonly List<RemnantIgnoreEntry> _allEntries;
        private readonly ObservableCollection<RemnantIgnoreEntry> _filteredEntries;

        public List<string> RemovedPaths { get; private set; }
        public bool WasModified { get; private set; }

        public RemnantIgnoreListWindow()
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            RemovedPaths = new List<string>();
            _allEntries = RemnantScanner.LoadIgnoreList();
            _filteredEntries = new ObservableCollection<RemnantIgnoreEntry>();
            IgnoreListBox.ItemsSource = _filteredEntries;

            ApplyLocalization();
            ApplyFilter();
            UpdateSummary();
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Hariç Tutulanlar - Kalıntı Tarama İstisnaları", "Ignore List - Remnant Scan Exclusions");
            TxtTitleMain.Text = AppLang.T("Hariç Tutulanlar", "Ignore List");
            TxtTitleSub.Text = AppLang.T("Tarama Dışı Bırakılan Öğeler", "Excluded from Remnant Scans");
            BtnSelectAll.Content = AppLang.T("Tümü", "All");
            BtnDeselectAll.Content = AppLang.T("Seçimi Kaldır", "Clear Selection");
            TxtSearchPlaceholder.Text = AppLang.T("🔍 İsim veya yol ara...", "🔍 Search name or path...");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            TxtEmptyState.Text = AppLang.T(
                "Hariç tutulanlar listesi şu an boş.\nKalıntı taraması ekranından istediğiniz öğeleri 🚫 butonuyla buraya ekleyebilirsiniz.",
                "Ignore list is currently empty.\nClick 🚫 on any item in Remnant Cleaner to exclude it from future scans.");
            TxtFooterHint.Text = AppLang.T(
                "Listeden kaldırılan öğeler bir sonraki kalıntı taramasında tekrar görünür.",
                "Items removed here will appear again in the next remnant scan.");
            BtnRemoveSelected.Content = AppLang.T("✕ Seçilenleri Kaldır", "✕ Remove Selected");
            BtnClearAll.Content = AppLang.T("🧹 Listeyi Boşalt", "🧹 Clear List");
            BtnCloseDlg.Content = AppLang.T("Kapat", "Close");
        }

        private void ApplyFilter()
        {
            string query = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";
            _filteredEntries.Clear();

            foreach (var entry in _allEntries)
            {
                if (!string.IsNullOrEmpty(query))
                {
                    bool matchName = entry.Name != null && entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchPath = entry.FullPath != null && entry.FullPath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchSrc = entry.SourceLocation != null && entry.SourceLocation.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchPath && !matchSrc) continue;
                }
                _filteredEntries.Add(entry);
            }

            TxtTotalCount.Text = string.Format(AppLang.T("{0} öğe tarama dışı", "{0} items excluded"), _allEntries.Count);
            TxtEmptyState.Visibility = _filteredEntries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateSummary()
        {
            int selectedCount = _allEntries.Count(e => e.IsSelected);
            TxtSelectedSummary.Text = string.Format(AppLang.T("Seçili: {0} öğe", "Selected: {0} items"), selectedCount);
            BtnRemoveSelected.IsEnabled = selectedCount > 0;
            BtnClearAll.IsEnabled = _allEntries.Count > 0;
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtSearch.Text);
            TxtSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyFilter();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            TxtSearch.Focus();
        }

        private void ItemCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSummary();
        }

        private void ItemCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is CheckBox || dep is Button) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var entry = fe != null ? fe.DataContext as RemnantIgnoreEntry : null;
            if (entry != null)
            {
                entry.IsSelected = !entry.IsSelected;
                UpdateSummary();
            }
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var entry in _filteredEntries)
                entry.IsSelected = true;
            UpdateSummary();
        }

        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var entry in _allEntries)
                entry.IsSelected = false;
            UpdateSummary();
        }

        private void BtnRemoveSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = _allEntries.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0) return;

            var paths = selected.Select(x => x.FullPath).ToList();
            RemnantScanner.RemoveFromIgnoreList(paths);

            foreach (var item in selected)
            {
                _allEntries.Remove(item);
                RemovedPaths.Add(item.FullPath);
            }

            WasModified = true;
            ApplyFilter();
            UpdateSummary();
            AppSound.Play(AppSoundKind.Info);
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            if (_allEntries.Count == 0) return;

            if (!AppDialog.Confirm(this, "Hariç Tutulanlar Listesini Boşalt",
                string.Format("Listede yer alan tüm {0} öğe hariç tutulanlardan kaldırılacaktır.", _allEntries.Count),
                "🧹 Listeyi Boşalt", "İptal", AppDialogTone.Warning,
                "Kaldırılan tüm öğeler bir sonraki kalıntı taramasında tekrar görünecektir."))
            {
                return;
            }

            foreach (var item in _allEntries)
                RemovedPaths.Add(item.FullPath);

            RemnantScanner.ClearIgnoreList();
            _allEntries.Clear();
            WasModified = true;
            ApplyFilter();
            UpdateSummary();
            AppSound.Play(AppSoundKind.Success);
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

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
