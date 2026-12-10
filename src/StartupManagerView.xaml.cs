using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public partial class StartupManagerView : UserControl
    {
        private readonly StartupManager _startupManager;
        private List<StartupEntry> _allEntries = new List<StartupEntry>();
        private readonly ObservableCollection<StartupEntry> _filteredEntries = new ObservableCollection<StartupEntry>();
        private string _activeFilter = "ALL";
        private bool _isBusy = false;
        private bool _hasLoadedOnce = false;

        public bool IsBusy { get { return _isBusy; } }

        public StartupManagerView(CleanUpEngine coreEngine)
        {
            InitializeComponent();
            _startupManager = new StartupManager(coreEngine);
            StartupListBox.ItemsSource = _filteredEntries;

            ApplyLocalization();
            UpdateFilterButtonStyles();
            Loaded += StartupManagerView_Loaded;
        }

        private async void StartupManagerView_Loaded(object sender, RoutedEventArgs e)
        {
            if (_hasLoadedOnce) return;
            _hasLoadedOnce = true;
            await RefreshAsync();
        }

        public void RefreshLocalization()
        {
            ApplyLocalization();
            foreach (StartupEntry entry in _allEntries)
                entry.RefreshLocalizedTexts();
            ApplyFilters();
        }

        private void ApplyLocalization()
        {
            TxtTitle.Text = AppLang.T("Başlangıç Yöneticisi", "Startup Manager");
            TxtSubtitle.Text = AppLang.T(
                "Windows açılışında otomatik başlayan programları ve zamanlanmış görevleri yönetin (Görev Yöneticisi ile senkronize).",
                "Manage programs and scheduled tasks that run at Windows logon (synced with Task Manager).");
            BtnToggleAddPanel.Content = AppLang.T("➕ Yeni Başlangıç Ekle", "➕ Add Startup Entry");
            BtnRefresh.Content = AppLang.T("🔄 Yenile", "🔄 Refresh");

            TxtAddHeader.Text = AppLang.T("Yeni Başlangıç Programı Ekle", "Add New Startup Entry");
            LblNewName.Text = AppLang.T("Görünen Ad", "Display Name");
            LblNewPath.Text = AppLang.T("Program Yolu (.exe)", "Executable Path (.exe)");
            BtnBrowseExe.Content = AppLang.T("📂 Gözat...", "📂 Browse...");
            LblNewArgs.Text = AppLang.T("Başlatma Parametreleri (İsteğe Bağlı)", "Launch Arguments (Optional)");
            ChkNewAllUsers.Content = AppLang.T("Tüm Kullanıcılar (HKLM)", "All Users (HKLM)");
            BtnCancelAdd.Content = AppLang.T("İptal", "Cancel");
            BtnSaveAdd.Content = AppLang.T("✓ Kaydet", "✓ Save");

            TxtLegendEnabled.Text = AppLang.T("Etkin", "Enabled");
            TxtLegendDisabled.Text = AppLang.T("Devre Dışı", "Disabled");
            BtnFilterAll.Content = AppLang.T("Tümü", "All");
            BtnFilterEnabled.Content = AppLang.T("Etkin", "Enabled");
            BtnFilterDisabled.Content = AppLang.T("Devre Dışı", "Disabled");
            TxtSearchPlaceholder.Text = AppLang.T("🔍 Uygulama, yayıncı veya yol ara...", "🔍 Search app, publisher, or path...");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            TxtEmptyState.Text = AppLang.T("Bu filtreye uygun başlangıç öğesi bulunamadı.", "No startup items match this filter.");
        }

        public async Task RefreshAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetBusyUi(true, AppLang.T("Başlangıç uygulamaları ve görevler taranıyor...", "Scanning startup entries and logon tasks..."));
            try
            {
                _allEntries = await _startupManager.ScanAllAsync();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                TxtStatusSummary.Text = AppLang.T("Tarama hatası: ", "Scan error: ") + ex.Message;
            }
            finally
            {
                _isBusy = false;
                SetBusyUi(false, null);
            }
        }

        private void SetBusyUi(bool busy, string statusText)
        {
            StartupProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            BtnRefresh.IsEnabled = !busy;
            BtnToggleAddPanel.IsEnabled = !busy;
            if (!string.IsNullOrEmpty(statusText))
                TxtStatusSummary.Text = statusText;
        }

        private void UpdateFilterButtonStyles()
        {
            Button[] buttons = new Button[] { BtnFilterAll, BtnFilterEnabled, BtnFilterDisabled };
            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var defaultBrush = new SolidColorBrush(Color.FromRgb(40, 49, 77));
            foreach (Button btn in buttons)
            {
                if (btn == null) continue;
                btn.BorderBrush = (btn.Tag as string) == _activeFilter ? activeBrush : defaultBrush;
            }
        }

        private void ApplyFilters()
        {
            string query = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";
            _filteredEntries.Clear();

            int enabledCount = 0;
            foreach (StartupEntry entry in _allEntries)
            {
                if (entry.IsEnabled) enabledCount++;
                if (_activeFilter == "ENABLED" && !entry.IsEnabled) continue;
                if (_activeFilter == "DISABLED" && entry.IsEnabled) continue;

                if (!string.IsNullOrEmpty(query))
                {
                    bool match = ContainsIgnoreCase(entry.Name, query) ||
                                 ContainsIgnoreCase(entry.Publisher, query) ||
                                 ContainsIgnoreCase(entry.Command, query) ||
                                 ContainsIgnoreCase(entry.LocationBadgeText, query);
                    if (!match) continue;
                }

                _filteredEntries.Add(entry);
            }

            TxtCountBadge.Text = string.Format(AppLang.T("{0}/{1} etkin", "{0}/{1} enabled"), enabledCount, _allEntries.Count);
            TxtEmptyState.Visibility = _filteredEntries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            int disabledCount = _allEntries.Count - enabledCount;
            TxtStatusSummary.Text = string.Format(
                AppLang.T("Toplam {0} başlangıç öğesi  •  {1} Etkin  •  {2} Devre Dışı  (Görev Yöneticisi ile senkronize)",
                          "Total {0} startup entries  •  {1} Enabled  •  {2} Disabled  (Synced with Task Manager)"),
                _allEntries.Count, enabledCount, disabledCount);
        }

        private static bool ContainsIgnoreCase(string source, string query)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void BtnFilter_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeFilter = (btn.Tag as string) ?? "ALL";
            UpdateFilterButtonStyles();
            ApplyFilters();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtSearch.Text);
            TxtSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyFilters();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            TxtSearch.Focus();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAsync();
        }

        private void BtnToggleAddPanel_Click(object sender, RoutedEventArgs e)
        {
            bool willShow = AddEntryCard.Visibility != Visibility.Visible;
            AddEntryCard.Visibility = willShow ? Visibility.Visible : Visibility.Collapsed;
            if (willShow)
                TxtNewName.Focus();
        }

        private void BtnCancelAdd_Click(object sender, RoutedEventArgs e)
        {
            AddEntryCard.Visibility = Visibility.Collapsed;
            TxtNewName.Clear();
            TxtNewPath.Clear();
            TxtNewArgs.Clear();
            ChkNewAllUsers.IsChecked = false;
        }

        private void BtnBrowseExe_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog();
            dlg.Filter = AppLang.T("Uygulamalar (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|Tüm Dosyalar (*.*)|*.*",
                                   "Executables (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All Files (*.*)|*.*");
            if (dlg.ShowDialog() == true)
            {
                TxtNewPath.Text = dlg.FileName;
                if (string.IsNullOrWhiteSpace(TxtNewName.Text))
                    TxtNewName.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
            }
        }

        private async void BtnSaveAdd_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            string name = TxtNewName.Text;
            string path = TxtNewPath.Text;
            string args = TxtNewArgs.Text;
            bool allUsers = ChkNewAllUsers.IsChecked == true;

            _isBusy = true;
            SetBusyUi(true, AppLang.T("Başlangıç öğesi kaydediliyor...", "Saving startup entry..."));
            try
            {
                Tuple<bool, string> outcome = await _startupManager.AddStartupEntryAsync(name, path, args, allUsers);
                if (outcome.Item1)
                {
                    AddEntryCard.Visibility = Visibility.Collapsed;
                    TxtNewName.Clear();
                    TxtNewPath.Clear();
                    TxtNewArgs.Clear();
                    ChkNewAllUsers.IsChecked = false;
                    AppSound.Play(AppSoundKind.Success);
                    _isBusy = false;
                    await RefreshAsync();
                }
                else
                {
                    AppDialog.ShowWarning(Window.GetWindow(this),
                        AppLang.T("Başlangıç Öğesi Eklenemedi", "Could Not Add Entry"),
                        outcome.Item2);
                }
            }
            finally
            {
                _isBusy = false;
                SetBusyUi(false, null);
            }
        }

        private async void BtnToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry == null) return;

            bool targetState = !entry.IsEnabled;
            entry.IsBusy = true;
            try
            {
                Tuple<bool, string> outcome = await _startupManager.SetEnabledAsync(entry, targetState);
                if (outcome.Item1)
                {
                    entry.IsEnabled = targetState;
                    ApplyFilters();
                    AppSound.Play(AppSoundKind.Info);
                }
                else
                {
                    AppDialog.ShowWarning(Window.GetWindow(this),
                        AppLang.T("Başlangıç Değiştirilemedi", "Startup Toggle Failed"),
                        outcome.Item2);
                }
            }
            finally
            {
                entry.IsBusy = false;
            }
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry == null) return;

            string confirmMsg = string.Format(
                AppLang.T("'{0}' ({1}) başlangıç kaydı sistemden kalıcı olarak silinecektir.\n\nProgramın kendisi bilgisayarınızdan kaldırılmaz, yalnızca Windows açılışında otomatik başlaması tamamen kaldırılır.\n\nHedef:\n{2}",
                          "The startup registration for '{0}' ({1}) will be permanently removed.\n\nThe program itself will remain installed; only its automatic Windows startup entry will be deleted.\n\nTarget:\n{2}"),
                entry.Name, entry.LocationBadgeText, entry.Command ?? "");

            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Başlangıç Kaydını Kalıcı Kaldır", "Permanently Remove Startup Item"),
                confirmMsg,
                AppLang.T("🗑️ Kalıcı Kaldır", "🗑️ Remove Permanently"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
            {
                return;
            }

            entry.IsBusy = true;
            try
            {
                Tuple<bool, string> outcome = await _startupManager.DeleteEntryAsync(entry);
                if (outcome.Item1)
                {
                    _allEntries.Remove(entry);
                    ApplyFilters();
                    AppSound.Play(AppSoundKind.Info);
                }
                else
                {
                    AppDialog.ShowWarning(Window.GetWindow(this),
                        AppLang.T("Başlangıç Kaydı Kaldırılamadı", "Startup Removal Failed"),
                        outcome.Item2);
                }
            }
            finally
            {
                entry.IsBusy = false;
            }
        }

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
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

        private void BtnOpenRegedit_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as StartupEntry : null;
            if (entry != null)
                StartupManager.OpenInRegedit(entry);
        }
    }
}
