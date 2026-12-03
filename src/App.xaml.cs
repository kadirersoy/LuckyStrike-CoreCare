using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;

namespace LuckyStrikeCleanUp
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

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

            try
            {
                if (ShortcutSyncService.ConsumePostInstallSyncFlag())
                {
                    ShortcutSyncService.SyncAfterInstall();
                }
            }
            catch { }

            SessionEnding += App_SessionEnding;

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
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
