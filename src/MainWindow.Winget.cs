using System;
using System.Threading;
using System.Windows;

namespace LuckyStrikeCleanUp
{
    public partial class MainWindow : Window
    {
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
    }
}
