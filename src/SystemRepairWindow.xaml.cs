using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace LuckyStrikeCleanUp
{
    public partial class SystemRepairWindow : Window
    {
        private readonly CleanUpEngine _engine;
        private readonly ObservableCollection<ActivityLogEntry> _logs = new ObservableCollection<ActivityLogEntry>();
        private CancellationTokenSource _cts;
        private bool _isBusy = false;

        public SystemRepairWindow(CleanUpEngine engine)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _engine = engine;
            RepairLogList.ItemsSource = _logs;
            AdminWarningBadge.Visibility = CleanUpEngine.IsAdministrator() ? Visibility.Collapsed : Visibility.Visible;

            ApplyLocalization();
            AddLog("INFO", AppLang.T(
                "Sistem Onarım Araçları hazır. Başlatmak istediğiniz aracı seçin.",
                "System Repair Tools ready. Choose an operation above."));
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Sistem Onarım Araçları - CoreCare", "System Repair Tools - CoreCare");
            TxtTitle.Text = AppLang.T("Sistem Onarım Araçları", "System Repair Tools");
            TxtSubtitle.Text = AppLang.T(
                "Windows sistem dosyalarını, imaj sağlığını ve ağ yığınını onarın",
                "Repair Windows system files, image health, and network stack");
            TxtAdminWarning.Text = AppLang.T("⚠ Yönetici Değil", "⚠ Not Administrator");

            TxtCard1Title.Text = AppLang.T("🔍 Hızlı Sağlık Kontrolü (DISM)", "🔍 Quick Health Check (DISM)");
            TxtCard1Time.Text = AppLang.T("~2 sn", "~2 sec");
            TxtCard1Desc.Text = AppLang.T(
                "Windows sistem bileşen deposunda hasar olup olmadığını hızlıca denetler.",
                "Quickly checks whether Windows component store corruption has been flagged.");

            TxtCard2Title.Text = AppLang.T("🛡️ Sistem Dosyalarını Onar (SFC)", "🛡️ Repair System Files (SFC)");
            TxtCard2Time.Text = AppLang.T("~2–5 dk", "~2–5 min");
            TxtCard2Desc.Text = AppLang.T(
                "Bozulmuş veya eksik korunan Windows sistem dosyalarını tarar ve onarır (sfc /scannow).",
                "Scans and repairs corrupted or missing protected Windows system files (sfc /scannow).");

            TxtCard3Title.Text = AppLang.T("🧩 Windows Görüntü Onarımı (DISM)", "🧩 Repair Windows Image (DISM)");
            TxtCard3Time.Text = AppLang.T("~3–10 dk", "~3–10 min");
            TxtCard3Desc.Text = AppLang.T(
                "Windows Update üzerinden sağlam bileşenleri indirip sistem imajını onarır (/RestoreHealth).",
                "Downloads healthy components via Windows Update and repairs the Windows image (/RestoreHealth).");

            TxtCard4Title.Text = AppLang.T("🌐 Ağ & İnternet Sıfırlama", "🌐 Network & Internet Reset");
            TxtCard4Time.Text = AppLang.T("~5 sn", "~5 sec");
            TxtCard4Desc.Text = AppLang.T(
                "Winsock kataloğu, TCP/IP yığını ve DNS önbelleğini sıfırlar (bağlantı sorunları için).",
                "Resets Winsock catalog, TCP/IP stack, and DNS resolver cache.");

            string runLabel = AppLang.T("▶ Çalıştır", "▶ Run");
            BtnRunCheckHealth.Content = runLabel;
            BtnRunSfc.Content = runLabel;
            BtnRunRestoreHealth.Content = runLabel;
            BtnRunNetworkReset.Content = runLabel;

            TxtLogHeader.Text = AppLang.T("Onarım Günlüğü", "Repair Log");
            BtnCopyLog.ToolTip = AppLang.T("Onarım günlüğünü kopyala", "Copy repair log");
            BtnClearLog.ToolTip = AppLang.T("Günlüğü temizle", "Clear log");
            BtnStop.Content = AppLang.T("⏹ Durdur", "⏹ Stop");
            BtnClose.Content = AppLang.T("Kapat", "Close");
            TxtStatusSummary.Text = AppLang.T("Hazır.", "Ready.");
        }

        private void AddLog(string level, string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return;
            string cleaned = msg.Replace("\0", "").Replace("\r", "").Trim();
            if (string.IsNullOrEmpty(cleaned)) return;

            if (_logs.Count >= 400)
                _logs.RemoveAt(0);

            var entry = ActivityLogEntry.Create(level, cleaned);
            _logs.Add(entry);
            try { RepairLogList.ScrollIntoView(entry); } catch { }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            BtnRunCheckHealth.IsEnabled = !busy;
            BtnRunSfc.IsEnabled = !busy;
            BtnRunRestoreHealth.IsEnabled = !busy;
            BtnRunNetworkReset.IsEnabled = !busy;
            BtnClose.IsEnabled = !busy;
            RepairProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            BtnStop.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool EnsureAdmin()
        {
            if (CleanUpEngine.IsAdministrator()) return true;
            AppDialog.ShowWarning(this,
                AppLang.T("Yönetici Yetkisi Gerekli", "Administrator Required"),
                AppLang.T("SFC, DISM ve Ağ Sıfırlama araçları Yönetici yetkisi gerektirir.",
                          "SFC, DISM, and Network Reset tools require Administrator privileges."),
                AppLang.T("Ana ekrandan 'Yönetici Başlat' butonunu kullanın.", "Use 'Run as Admin' from the main window."));
            return false;
        }

        private async void BtnRunCheckHealth_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || !EnsureAdmin()) return;
            await RunSingleToolAsync(
                AppLang.T("DISM Hızlı Sağlık Kontrolü", "DISM Quick Health Check"),
                "dism.exe",
                "/Online /Cleanup-Image /CheckHealth",
                false);
        }

        private async void BtnRunSfc_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || !EnsureAdmin()) return;
            bool sawUnrepaired = false;
            bool success = await RunSingleToolAsync(
                AppLang.T("Sistem Dosyası Denetleyicisi (SFC)", "System File Checker (SFC)"),
                "sfc.exe",
                "/scannow",
                true,
                delegate(string line)
                {
                    string lower = (line ?? "").ToLowerInvariant();
                    if (lower.IndexOf("unable to fix", StringComparison.Ordinal) >= 0 ||
                        lower.IndexOf("could not fix", StringComparison.Ordinal) >= 0 ||
                        lower.IndexOf("onaramadı", StringComparison.Ordinal) >= 0 ||
                        lower.IndexOf("düzeltemedi", StringComparison.Ordinal) >= 0)
                    {
                        sawUnrepaired = true;
                    }
                });

            if (sawUnrepaired || !success)
            {
                AddLog("WARN", AppLang.T(
                    "İpucu: SFC bazı sistem dosyalarını onaramadıysa önce yukarıdaki 'Windows Görüntü Onarımı (DISM /RestoreHealth)' aracını çalıştırıp ardından SFC'yi tekrarlayın.",
                    "Tip: If SFC could not repair some files, run 'Repair Windows Image (DISM /RestoreHealth)' above first, then re-run SFC."));
            }
        }

        private async void BtnRunRestoreHealth_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || !EnsureAdmin()) return;
            if (!AppDialog.Confirm(this,
                AppLang.T("DISM Görüntü Onarımı", "DISM Image Repair"),
                AppLang.T("Bu işlem internet bağlantısı ve Windows Update servisi gerektirir ve 3–10 dakika sürebilir. Başlatılsın mı?",
                          "This operation requires an internet connection and Windows Update service, and may take 3–10 minutes. Start now?"),
                AppLang.T("▶ Başlat", "▶ Start"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Question))
                return;

            await RunSingleToolAsync(
                AppLang.T("DISM Görüntü Onarımı (/RestoreHealth)", "DISM Image Repair (/RestoreHealth)"),
                "dism.exe",
                "/Online /Cleanup-Image /RestoreHealth",
                false);
        }

        private async void BtnRunNetworkReset_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || !EnsureAdmin()) return;
            SetBusy(true);
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            AddLog("INFO", AppLang.T("Ağ ve İnternet yığını sıfırlanıyor...", "Resetting Network & Internet stack..."));
            TxtStatusSummary.Text = AppLang.T("Ağ sıfırlanıyor...", "Resetting network...");

            try
            {
                bool ok1 = await ExecuteProcessStepAsync("netsh.exe", "winsock reset", false, token);
                bool ok2 = !token.IsCancellationRequested && await ExecuteProcessStepAsync("netsh.exe", "int ip reset", false, token);
                bool ok3 = !token.IsCancellationRequested && await ExecuteProcessStepAsync("ipconfig.exe", "/flushdns", false, token);

                if (token.IsCancellationRequested)
                {
                    AddLog("WARN", AppLang.T("Ağ sıfırlama durduruldu.", "Network reset stopped."));
                    TxtStatusSummary.Text = AppLang.T("Durduruldu.", "Stopped.");
                    AppSound.Play(AppSoundKind.Warning);
                }
                else if (ok1 || ok2 || ok3)
                {
                    AddLog("SUCCESS", AppLang.T(
                        "Ağ sıfırlama tamamlandı. Değişikliklerin tam uygulanması için bilgisayarı yeniden başlatmanız önerilir.",
                        "Network reset completed. Restarting your PC is recommended for full effect."));
                    if (_engine != null)
                        _engine.WriteLog("SUCCESS", "System Repair: Network & Internet reset completed.");
                    TxtStatusSummary.Text = AppLang.T("Ağ sıfırlama tamamlandı (yeniden başlatma önerilir).", "Network reset finished (restart recommended).");
                    AppSound.Play(AppSoundKind.Success);

                    if (AppDialog.Confirm(this,
                        AppLang.T("Yeniden Başlatma Önerilir", "Restart Recommended"),
                        AppLang.T("Winsock, TCP/IP ve DNS yığını sıfırlandı. Değişikliklerin tam etkili olması için bilgisayarı şimdi yeniden başlatmak ister misiniz?",
                                  "Winsock, TCP/IP, and DNS stack have been reset. Would you like to restart your PC now for full effect?"),
                        AppLang.T("🔄 Şimdi Yeniden Başlat", "🔄 Restart Now"),
                        AppLang.T("Daha Sonra", "Later"),
                        AppDialogTone.Info))
                    {
                        try { Process.Start("shutdown", "/r /t 0"); } catch { }
                    }
                }
                else
                {
                    AddLog("WARN", AppLang.T("Ağ sıfırlama adımlarında uyarı oluştu.", "Warnings occurred during network reset."));
                    TxtStatusSummary.Text = AppLang.T("Uyarılarla tamamlandı.", "Finished with warnings.");
                    AppSound.Play(AppSoundKind.Warning);
                }
            }
            catch (Exception ex)
            {
                AddLog("ERROR", ex.Message);
                AppSound.Play(AppSoundKind.Error);
            }
            finally
            {
                SetBusy(false);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        private Task<bool> RunSingleToolAsync(string title, string fileName, string args, bool unicodeOutput)
        {
            return RunSingleToolAsync(title, fileName, args, unicodeOutput, null);
        }

        private async Task<bool> RunSingleToolAsync(string title, string fileName, string args, bool unicodeOutput, Action<string> lineObserver)
        {
            SetBusy(true);
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            AddLog("INFO", string.Format(AppLang.T("{0} başlatıldı...", "{0} started..."), title));
            TxtStatusSummary.Text = string.Format(AppLang.T("{0} çalışıyor...", "{0} running..."), title);

            try
            {
                bool success = await ExecuteProcessStepAsync(fileName, args, unicodeOutput, token, lineObserver);
                if (token.IsCancellationRequested)
                {
                    AddLog("WARN", string.Format(AppLang.T("{0} kullanıcı tarafından durduruldu.", "{0} stopped by user."), title));
                    TxtStatusSummary.Text = AppLang.T("İşlem durduruldu.", "Operation stopped.");
                    AppSound.Play(AppSoundKind.Warning);
                }
                else if (success)
                {
                    AddLog("SUCCESS", string.Format(AppLang.T("{0} başarıyla tamamlandı.", "{0} completed successfully."), title));
                    if (_engine != null)
                        _engine.WriteLog("SUCCESS", string.Format("System Repair: {0} succeeded.", title));
                    TxtStatusSummary.Text = string.Format(AppLang.T("{0} tamamlandı.", "{0} completed."), title);
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    AddLog("WARN", string.Format(AppLang.T("{0} uyarı veya hata kodu ile tamamlandı.", "{0} finished with warnings or error code."), title));
                    if (_engine != null)
                        _engine.WriteLog("WARN", string.Format("System Repair: {0} exited with non-zero status.", title));
                    TxtStatusSummary.Text = AppLang.T("Uyarı/hata kodu ile tamamlandı.", "Completed with non-zero code.");
                    AppSound.Play(AppSoundKind.Warning);
                }
                return success;
            }
            catch (Exception ex)
            {
                AddLog("ERROR", ex.Message);
                TxtStatusSummary.Text = AppLang.T("Hata oluştu.", "Error occurred.");
                AppSound.Play(AppSoundKind.Error);
                return false;
            }
            finally
            {
                SetBusy(false);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        public static Encoding GetConsoleOemEncoding()
        {
            try
            {
                int cp = CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
                if (cp > 0)
                    return Encoding.GetEncoding(cp);
            }
            catch { }
            return Encoding.Default;
        }

        private Task<bool> ExecuteProcessStepAsync(string fileName, string args, bool unicodeOutput, CancellationToken token)
        {
            return ExecuteProcessStepAsync(fileName, args, unicodeOutput, token, null);
        }

        private async Task<bool> ExecuteProcessStepAsync(string fileName, string args, bool unicodeOutput, CancellationToken token, Action<string> lineObserver)
        {
            return await Task.Run(() =>
            {
                try
                {
                    Encoding enc = unicodeOutput ? Encoding.Unicode : GetConsoleOemEncoding();
                    var psi = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = args,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = enc,
                        StandardErrorEncoding = enc
                    };

                    using (var p = Process.Start(psi))
                    {
                        if (p == null) return false;

                        string lastReported = "";
                        DataReceivedEventHandler handler = delegate(object s, DataReceivedEventArgs e)
                        {
                            if (string.IsNullOrWhiteSpace(e.Data)) return;
                            string clean = e.Data.Replace("\0", "").Replace("\r", "").Trim();
                            if (string.IsNullOrWhiteSpace(clean)) return;
                            if (clean.StartsWith("[") && clean.EndsWith("]") && clean.Contains("=")) return; // DISM progress bar [=== 45% ===]
                            if (clean == lastReported) return;
                            lastReported = clean;

                            if (lineObserver != null)
                            {
                                try { lineObserver(clean); } catch { }
                            }
                            Dispatcher.BeginInvoke(new Action(delegate { AddLog("INFO", clean); }));
                        };

                        p.OutputDataReceived += handler;
                        p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (string.IsNullOrWhiteSpace(e.Data)) return;
                            string clean = e.Data.Replace("\0", "").Replace("\r", "").Trim();
                            if (string.IsNullOrWhiteSpace(clean)) return;
                            Dispatcher.BeginInvoke(new Action(delegate { AddLog("WARN", clean); }));
                        };

                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();

                        while (!p.WaitForExit(200))
                        {
                            if (token.IsCancellationRequested)
                            {
                                try { p.Kill(); } catch { }
                                return false;
                            }
                        }
                        p.WaitForExit();
                        return p.ExitCode == 0;
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { AddLog("ERROR", fileName + ": " + ex.Message); }));
                    return false;
                }
            }, token);
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
                _cts.Cancel();
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var item in _logs)
                {
                    sb.AppendLine(string.Format("[{0}] [{1}] {2}", item.TimeText, item.Level, item.Message));
                }
                Clipboard.SetText(sb.ToString());
                TxtStatusSummary.Text = AppLang.T("Onarım günlüğü panoya kopyalandı.", "Repair log copied to clipboard.");
                AppSound.Play(AppSoundKind.Info);
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Kopyalama Hatası", "Copy Error"), ex.Message);
            }
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _logs.Clear();
            AddLog("INFO", AppLang.T("Onarım günlüğü temizlendi.", "Repair log cleared."));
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
                AppDialog.ShowWarning(this,
                    AppLang.T("Onarım Devam Ediyor", "Repair In Progress"),
                    AppLang.T("Sistem onarımı devam ederken pencere kapatılamaz.", "Cannot close window while system repair is running."),
                    AppLang.T("Lütfen işlemin bitmesini bekleyin veya önce 'Durdur'a basın.", "Please wait for completion or click 'Stop' first."));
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
