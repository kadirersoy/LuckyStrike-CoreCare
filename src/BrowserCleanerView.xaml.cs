using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace LuckyStrikeCleanUp
{
    public partial class BrowserCleanerView : UserControl
    {
        private readonly CleanUpEngine _engine;
        private readonly ObservableCollection<BrowserProfileInfo> _browsers = new ObservableCollection<BrowserProfileInfo>();
        private bool _isBusy = false;

        public event Action<long> CleanupCompleted;

        public BrowserCleanerView(CleanUpEngine engine)
        {
            InitializeComponent();
            _engine = engine;
            BrowsersListBox.ItemsSource = _browsers;
            ApplyLocalization();
            var _ = ScanBrowsersAsync();
        }

        public void RefreshLocalization()
        {
            ApplyLocalization();
            foreach (BrowserProfileInfo b in _browsers)
                b.RefreshLocalizedTexts();
            UpdateSummary();
        }

        private void ApplyLocalization()
        {
            TxtSafetyBanner.Text = AppLang.T(
                "🛡️ Kayıtlı şifreler, yer imleri (bookmarks) ve eklentiler kesinlikle korunur. Firefox/Zen gibi tarayıcılarda yer imlerini korumak için geçmiş veritabanına dokunulmaz.",
                "🛡️ Saved passwords, bookmarks, and extensions are always preserved. History databases on Gecko browsers (Firefox/Zen) are untouched to protect bookmarks.");
            BtnRescan.Content = AppLang.T("🔄 Tara / Yenile", "🔄 Scan / Refresh");
            BtnCloseRunning.Content = AppLang.T("⏹ Açık Tarayıcıları Kapat", "⏹ Close Open Browsers");
            ChkToggleAllHistory.Content = AppLang.T("Geçmiş", "History");
            ChkToggleAllCookies.Content = AppLang.T("Çerezler", "Cookies");
            BtnCleanSelected.Content = AppLang.T("🧹 Seçili Tarayıcıları Temizle", "🧹 Clean Selected Browsers");
            if (_browsers.Count == 0 && !_isBusy)
                TxtEmptyState.Text = AppLang.T("Sistemde desteklenen kurulu tarayıcı bulunamadı.", "No supported installed browsers detected.");
            UpdateSummary();
        }

        public async System.Threading.Tasks.Task ScanBrowsersAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetBusyUi(true);
            TxtEmptyState.Text = AppLang.T("Kurulu tarayıcılar ve önbellek boyutları taranıyor...", "Scanning installed browsers and cache sizes...");
            TxtEmptyState.Visibility = Visibility.Visible;

            try
            {
                List<BrowserProfileInfo> found = await BrowserCleanerService.ScanInstalledBrowsersAsync();
                _browsers.Clear();
                foreach (BrowserProfileInfo b in found)
                    _browsers.Add(b);

                TxtEmptyState.Visibility = _browsers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (_browsers.Count == 0)
                    TxtEmptyState.Text = AppLang.T("Sistemde desteklenen kurulu tarayıcı bulunamadı.", "No supported installed browsers detected.");

                int runningCount = _browsers.Count(b => b.IsRunning);
                TxtStatus.Text = runningCount > 0
                    ? string.Format(AppLang.T("{0} tarayıcı bulundu ({1} açık — tam temizlik için kapatmanız önerilir).",
                                              "{0} browsers found ({1} running — closing recommended for full cleanup)."), _browsers.Count, runningCount)
                    : string.Format(AppLang.T("{0} kurulu tarayıcı bulundu ve temizliğe hazır.",
                                              "{0} installed browsers found and ready."), _browsers.Count);
            }
            catch (Exception ex)
            {
                TxtStatus.Text = AppLang.T("Tarama hatası: ", "Scan error: ") + ex.Message;
            }
            finally
            {
                _isBusy = false;
                SetBusyUi(false);
                UpdateSummary();
            }
        }

        private void SetBusyUi(bool busy)
        {
            BrowserProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            BtnRescan.IsEnabled = !busy;
            BtnCloseRunning.IsEnabled = !busy;
            BtnCleanSelected.IsEnabled = !busy && _browsers.Any(b => b.IsSelected);
            ChkToggleAllHistory.IsEnabled = !busy;
            ChkToggleAllCookies.IsEnabled = !busy;
        }

        private void UpdateSummary()
        {
            long totalBytes = _browsers.Where(b => b.IsSelected).Sum(b => b.SelectedTotalBytes);
            int runningSelected = _browsers.Count(b => b.IsSelected && b.IsRunning);
            TxtSelectedTotalBadge.Text = string.Format(AppLang.T("Seçili: {0}", "Selected: {0}"), CleanUpEngine.FormatBytes(totalBytes));
            BtnCloseRunning.IsEnabled = !_isBusy && _browsers.Any(b => b.IsRunning);
            BtnCleanSelected.IsEnabled = !_isBusy && _browsers.Any(b => b.IsSelected && (b.CleanCache || b.CleanHistory || b.CleanCookies));
            if (runningSelected == 0 && !_isBusy && _browsers.Count > 0)
            {
                BtnCloseRunning.Opacity = 0.65;
            }
            else
            {
                BtnCloseRunning.Opacity = 1.0;
            }
        }

        private async void BtnRescan_Click(object sender, RoutedEventArgs e)
        {
            await ScanBrowsersAsync();
        }

        private async void BtnCloseRunning_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var running = _browsers.Where(b => b.IsRunning).ToList();
            if (running.Count == 0) return;

            string names = string.Join(", ", running.Select(b => b.Name).ToArray());
            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Açık Tarayıcıları Kapat", "Close Open Browsers"),
                string.Format(AppLang.T(
                    "Şu çalışan tarayıcılar kapatılacaktır:\n{0}\n\nDevam edilsin mi?",
                    "The following running browsers will be closed:\n{0}\n\nContinue?"), names),
                AppLang.T("Kapat", "Close"), AppLang.T("İptal", "Cancel"), AppDialogTone.Warning))
            {
                return;
            }

            _isBusy = true;
            SetBusyUi(true);
            TxtStatus.Text = AppLang.T("Açık tarayıcılar kapatılıyor...", "Closing open browsers...");
            try
            {
                await BrowserCleanerService.CloseBrowserProcessesAsync(running);
                TxtStatus.Text = AppLang.T("Tarayıcılar kapatıldı, yeniden taranıyor...", "Browsers closed, refreshing scan...");
            }
            finally
            {
                _isBusy = false;
            }

            await ScanBrowsersAsync();
        }

        private async void BtnCleanSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _browsers.Where(b => b.IsSelected && (b.CleanCache || b.CleanHistory || b.CleanCookies)).ToList();
            if (selected.Count == 0) return;

            var runningSelected = selected.Where(b => b.IsRunning).ToList();
            bool closeBeforeClean = false;
            if (runningSelected.Count > 0)
            {
                string names = string.Join(", ", runningSelected.Select(b => b.Name).ToArray());
                bool closeConfirm = AppDialog.Confirm(Window.GetWindow(this),
                    AppLang.T("Açık Tarayıcı Tespit Edildi", "Running Browser Detected"),
                    string.Format(AppLang.T(
                        "Seçili tarayıcılardan bazıları şu an açık ({0}).\nTam temizlik için temizlemeden önce otomatik kapatılsın mı?",
                        "Some selected browsers are currently running ({0}).\nClose them automatically before cleaning?"), names),
                    AppLang.T("Kapat ve Temizle", "Close & Clean"),
                    AppLang.T("Açık Bırak ve Devam Et", "Keep Open & Continue"),
                    AppDialogTone.Question);
                closeBeforeClean = closeConfirm;
            }

            _isBusy = true;
            SetBusyUi(true);

            try
            {
                if (closeBeforeClean && runningSelected.Count > 0)
                {
                    TxtStatus.Text = AppLang.T("Açık tarayıcılar kapatılıyor...", "Closing open browsers...");
                    await BrowserCleanerService.CloseBrowserProcessesAsync(runningSelected);
                }

                long freed = await BrowserCleanerService.CleanSelectedAsync(selected, _engine, delegate(string status)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { TxtStatus.Text = status; }));
                }, CancellationToken.None);

                TxtStatus.Text = string.Format(
                    AppLang.T("✓ Tarayıcı temizliği tamamlandı — {0} alan serbest bırakıldı.",
                              "✓ Browser cleanup finished — {0} freed."),
                    CleanUpEngine.FormatBytes(freed));

                AppSound.Play(AppSoundKind.Success);
                if (CleanupCompleted != null)
                    CleanupCompleted(freed);
            }
            catch (Exception ex)
            {
                TxtStatus.Text = AppLang.T("Temizlik hatası: ", "Cleanup error: ") + ex.Message;
            }
            finally
            {
                _isBusy = false;
            }

            await ScanBrowsersAsync();
        }

        private void ChkToggleAllHistory_Click(object sender, RoutedEventArgs e)
        {
            bool val = ChkToggleAllHistory.IsChecked == true;
            foreach (BrowserProfileInfo b in _browsers)
                b.CleanHistory = val;
            UpdateSummary();
        }

        private void ChkToggleAllCookies_Click(object sender, RoutedEventArgs e)
        {
            bool val = ChkToggleAllCookies.IsChecked == true;
            foreach (BrowserProfileInfo b in _browsers)
                b.CleanCookies = val;
            UpdateSummary();
        }

        private void BrowserOptionChanged_Click(object sender, RoutedEventArgs e)
        {
            UpdateSummary();
        }
    }
}
