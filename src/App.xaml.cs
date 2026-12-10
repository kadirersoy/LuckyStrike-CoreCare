using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class App : Application
    {
        private const int HWND_BROADCAST = 0xffff;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public static readonly uint ActivateExistingMessage = RegisterWindowMessage("CoreCare_ActivateExistingInstance");
        private static Mutex _singleInstanceMutex;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            // Kullanıcı dil tercihini yükle
            AppLang.Load();

            bool silentMode = e != null && e.Args != null && e.Args.Any(a =>
                string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "-silent", StringComparison.OrdinalIgnoreCase));

            if (silentMode)
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                int exitCode = 0;
                try
                {
                    var engine = new CleanUpEngine();
                    engine.WriteLog("INFO", "================================================================================");
                    engine.WriteLog("INFO", AppLang.T(
                        "CoreCare ZAMANLANMIŞ SESSİZ BAKIM (--silent) başlatıldı.",
                        "CoreCare SCHEDULED SILENT MAINTENANCE (--silent) started."));

                    List<CleanStepItem> steps = CleanUpEngine.CreateDefaultSteps();
                    bool loadedPrefs = engine.LoadStepPreferences(steps);
                    engine.WriteLog("INFO", loadedPrefs
                        ? AppLang.T("Kayıtlı modül tercihleri yüklendi.", "Loaded saved module preferences.")
                        : AppLang.T("Varsayılan 14 önerilen modül kullanılıyor.", "Using default 14 recommended modules."));

                    // Sessiz arka plan bakımında Explorer yenilenmesini önlemek için ThumbIconCache atlanır
                    foreach (var step in steps)
                    {
                        if (string.Equals(step.Key, "ThumbIconCache", StringComparison.OrdinalIgnoreCase) && step.IsSelected)
                        {
                            step.IsSelected = false;
                            engine.WriteLog("INFO", AppLang.T(
                                "Sessiz modda masaüstü kesintisini önlemek için 'Küçük Resim ve Simge Ön Belleği' atlandı.",
                                "Skipped 'Thumbnail & Icon Cache' in silent mode to avoid interrupting Explorer."));
                        }
                    }

                    await engine.ExecuteStepsAsync(steps, CancellationToken.None);
                    engine.WriteLog("SUCCESS", AppLang.T(
                        "Sessiz bakım başarıyla tamamlandı.",
                        "Silent maintenance completed successfully."));
                }
                catch (Exception ex)
                {
                    exitCode = 1;
                    try
                    {
                        var fallbackEngine = new CleanUpEngine();
                        fallbackEngine.WriteLog("ERROR", "Silent mode error: " + ex.Message);
                    }
                    catch { }
                }
                finally
                {
                    Shutdown(exitCode);
                }
                return;
            }

            bool isRelaunch = e != null && e.Args != null && e.Args.Any(a =>
                string.Equals(a, "--relaunch", StringComparison.OrdinalIgnoreCase));

            bool createdNew = false;
            try
            {
                _singleInstanceMutex = new Mutex(true, @"Local\CoreCare_SingleInstance_Mutex", out createdNew);
                if (!createdNew && isRelaunch)
                {
                    for (int attempt = 0; attempt < 10 && !createdNew; attempt++)
                    {
                        try { if (_singleInstanceMutex != null) { _singleInstanceMutex.Dispose(); _singleInstanceMutex = null; } } catch { }
                        Thread.Sleep(200);
                        _singleInstanceMutex = new Mutex(true, @"Local\CoreCare_SingleInstance_Mutex", out createdNew);
                    }
                }
            }
            catch
            {
                createdNew = true;
            }

            if (!createdNew)
            {
                try
                {
                    if (ActivateExistingMessage != 0)
                        PostMessage(new IntPtr(HWND_BROADCAST), ActivateExistingMessage, IntPtr.Zero, IntPtr.Zero);
                }
                catch { }
                try
                {
                    if (_singleInstanceMutex != null)
                    {
                        _singleInstanceMutex.Dispose();
                        _singleInstanceMutex = null;
                    }
                }
                catch { }
                Shutdown(0);
                return;
            }

            try
            {
                if (ShortcutSyncService.ConsumePostInstallSyncFlag())
                {
                    ShortcutSyncService.SyncAfterInstall();
                }
            }
            catch { }

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { UpdateChecker.CleanupOldDownloadedUpdates(); } catch { }
            });

            SessionEnding += App_SessionEnding;

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
        }

        public static void ReleaseSingleInstanceMutex()
        {
            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                try { _singleInstanceMutex.Dispose(); } catch { }
                _singleInstanceMutex = null;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            ReleaseSingleInstanceMutex();
            base.OnExit(e);
        }

        private void App_SessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            var mw = MainWindow as MainWindow;
            if (mw != null)
            {
                mw.ForceShutdownForInstaller();
            }
            else
            {
                Shutdown();
            }
        }
    }
}
