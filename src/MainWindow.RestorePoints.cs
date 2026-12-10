using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace LuckyStrikeCleanUp
{
    public partial class MainWindow : Window
    {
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
    }
}
