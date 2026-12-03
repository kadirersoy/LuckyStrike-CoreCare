using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public class DebloatEngine
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam,
            uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        private readonly CleanUpEngine _core;
        public string BackupRootDirectory { get; private set; }
        public string RemovedAppsHistoryPath { get; private set; }
        public int CurrentWindowsBuild { get; private set; }

        private static readonly string[] KnownTelemetryTasks = new string[]
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser Exp",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Application Experience\StartupAppTask",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
            @"\Microsoft\Windows\Autochk\Proxy"
        };

        public DebloatEngine(CleanUpEngine core)
        {
            _core = core;
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            BackupRootDirectory = Path.Combine(localApp, @"CoreCare\DebloatBackups");
            RemovedAppsHistoryPath = Path.Combine(BackupRootDirectory, "removed_apps.xml");
            try
            {
                if (!Directory.Exists(BackupRootDirectory))
                    Directory.CreateDirectory(BackupRootDirectory);
            }
            catch { }

            CurrentWindowsBuild = DetectWindowsBuild();
        }

        private void Log(string level, string msg)
        {
            if (_core != null)
                _core.WriteLog(level, "[ARINDIRMA] " + msg);
        }

        public static int DetectWindowsBuild()
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("CurrentBuildNumber");
                        int b;
                        if (val != null && int.TryParse(val.ToString(), out b))
                            return b;
                    }
                }
            }
            catch { }
            return Environment.OSVersion.Version.Build;
        }

        public string GetWindowsVersionLabel()
        {
            if (CurrentWindowsBuild >= 22000)
                return string.Format("Windows 11 • Derleme {0}", CurrentWindowsBuild);
            if (CurrentWindowsBuild >= 10240)
                return string.Format("Windows 10 • Derleme {0}", CurrentWindowsBuild);
            return string.Format("Windows • Derleme {0}", CurrentWindowsBuild);
        }

        // =========================================================================
        // 1. ATOMIC, MODERN WINDOWS 10/11 (24H2/25H2/26300+) VERIFIED TWEAKS
        // =========================================================================

        public List<DebloatCategoryGroup> BuildCategorizedTweaks()
        {
            var allTweaks = BuildDefaultTweaks();
            var groups = new List<DebloatCategoryGroup>
            {
                new DebloatCategoryGroup { Category = DebloatCategory.PrivacyTelemetry, Icon = "🔒", Title = "Gizlilik ve Telemetri" },
                new DebloatCategoryGroup { Category = DebloatCategory.AiFeatures, Icon = "🤖", Title = "Yapay Zeka (AI)" },
                new DebloatCategoryGroup { Category = DebloatCategory.SearchStart, Icon = "🔍", Title = "Başlat ve Arama" },
                new DebloatCategoryGroup { Category = DebloatCategory.TaskbarExplorer, Icon = "🖥️", Title = "Görev Çubuğu ve Gezgin" },
                new DebloatCategoryGroup { Category = DebloatCategory.GamingPerformance, Icon = "🎮", Title = "Oyun ve Performans" },
                new DebloatCategoryGroup { Category = DebloatCategory.UpdateSystem, Icon = "🔄", Title = "Güncelleme ve Sistem" }
            };

            foreach (var g in groups)
            {
                foreach (var t in allTweaks)
                {
                    if (t.Category == g.Category)
                        g.Items.Add(t);
                }
            }

            return groups;
        }

        public List<DebloatTweakItem> BuildDefaultTweaks()
        {
            var list = new List<DebloatTweakItem>();
            string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            string edgePol = @"SOFTWARE\Policies\Microsoft\Edge";
            bool isWin11 = CurrentWindowsBuild >= 22000;

            // =================================================================
            // GROUP 1: GİZLİLİK VE TELEMETRİ (Atomic)
            // =================================================================
            var tTelemetry = new DebloatTweakItem
            {
                Id = "DisableTelemetry",
                Title = "Windows Telemetri ve Veri Toplamayı Kapat",
                ShortDescription = "Tanılama verisi, reklam kimliği, DiagTrack hizmeti ve aktif telemetri görevlerini kapatır.",
                DetailedTooltip = "Microsoft'a giden tanılama verilerini, reklam kimliğini, konuşma/yazma takibini, etkinlik geçmişini, DiagTrack hizmetini ve sistemde bulunan telemetri zamanlanmış görevlerini kapatır. (Windows Defender veya Edge'e dokunmaz.)",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Recommended,
                CustomActionId = "TelemetryTasks"
            };
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Input\TIPC", "Enabled", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0));
            tTelemetry.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\DiagTrack", "Start", 4));

            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 3));
            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 1));
            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 1));
            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 1));
            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Input\TIPC", "Enabled", 1));
            tTelemetry.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection"));
            tTelemetry.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection"));
            tTelemetry.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities"));
            tTelemetry.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"SOFTWARE\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod"));
            tTelemetry.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\DiagTrack", "Start", 2));
            list.Add(tTelemetry);

            var tSuggestions = new DebloatTweakItem
            {
                Id = "DisableSuggestions",
                Title = "Windows Reklam, Öneri ve Otomatik Uygulama Yüklemeyi Kapat",
                ShortDescription = "Sponsorlu oyun/uygulamaların sessiz kurulumunu ve sistem ipucu önerilerini durdurur.",
                DetailedTooltip = "ContentDeliveryManager sponsorlu içeriklerini, sessiz uygulama kurulumlarını (SilentInstalledAppsEnabled) ve tüketici promosyon ilkesini kapatır.",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SilentInstalledAppsEnabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SystemPaneSuggestionsEnabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SoftLandingEnabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-310093Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338388Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338389Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338393Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-353694Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-353696Enabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0));
            tSuggestions.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1));

            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SilentInstalledAppsEnabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SystemPaneSuggestionsEnabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SoftLandingEnabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-310093Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338388Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338389Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338393Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-353694Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-353696Enabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 1));
            tSuggestions.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures"));
            list.Add(tSuggestions);

            var tLockscreen = new DebloatTweakItem
            {
                Id = "DisableLockscreenTips",
                Title = "Kilit Ekranı Spotlight İpuçlarını Kapat",
                ShortDescription = "Kilit ekranında görünen eğlenceli bilgi ve tanıtım metinlerini kaldırır.",
                DetailedTooltip = "Kilit ekranı duvar kağıdınız üzerindeki Spotlight ipucu ve reklam metinlerini gizler.",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tLockscreen.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338387Enabled", 0));
            tLockscreen.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "RotatingLockScreenOverlayEnabled", 0));
            tLockscreen.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "SubscribedContent-338387Enabled", 1));
            tLockscreen.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", cdm, "RotatingLockScreenOverlayEnabled", 1));
            list.Add(tLockscreen);

            if (isWin11)
            {
                var tSettingsAds = new DebloatTweakItem
                {
                    Id = "DisableSettings365Ads",
                    Title = "Ayarlar Giriş Sayfası Microsoft 365 Tanıtımlarını Gizle",
                    ShortDescription = "Windows Ayarlar giriş ekranındaki hesap ve abonelik reklamlarını gizler.",
                    DetailedTooltip = "Ayarlar uygulamasındaki tüketici hesap durumu / Microsoft 365 tanıtım kartlarını kapatır.",
                    Category = DebloatCategory.PrivacyTelemetry,
                    RiskLevel = DebloatRiskLevel.Recommended
                };
                tSettingsAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent", 1));
                tSettingsAds.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent"));
                list.Add(tSettingsAds);
            }

            var tEdgeAds = new DebloatTweakItem
            {
                Id = "DisableEdgeAdsTelemetry",
                Title = "Microsoft Edge Reklam, Haber Akışı ve Telemetrisini Kapat",
                ShortDescription = "Edge yeni sekme MSN haberleri, alışveriş asistanı, ödüller ve tanılama verisini kapatır.",
                DetailedTooltip = "Edge içindeki reklam/öneri akışını ve Edge telemetrisini ilke ile kapatır. Not: İlke uygulandığında Edge ayarlarında 'Kuruluşunuz tarafından yönetiliyor' ibaresi görünür.",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "NewTabPageContentEnabled", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "EdgeShoppingAssistantEnabled", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "ShowRecommendationsEnabled", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "ShowMicrosoftRewards", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "SpotlightExperiencesAndRecommendationsEnabled", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "HideFirstRunExperience", 1));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "UserFeedbackAllowed", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "PersonalizationReportingEnabled", 0));
            tEdgeAds.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "DiagnosticData", 0));
            foreach (var op in tEdgeAds.ApplyOps)
                tEdgeAds.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", edgePol, op.ValueName));
            list.Add(tEdgeAds);

            var tLocation = new DebloatTweakItem
            {
                Id = "DisableLocationServices",
                Title = "Windows Konum Hizmetlerini Kapat",
                ShortDescription = "Uygulamaların cihaz konumunuza erişmesini sistem ilkesiyle engeller.",
                DetailedTooltip = "Tüm konum servislerini kapatır. Dikkat: Haritalar, hava durumu veya otomatik saat dilimi konum özelliği çalışmaz.",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Caution
            };
            tLocation.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation", 1));
            tLocation.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation"));
            list.Add(tLocation);

            var tFindMyDevice = new DebloatTweakItem
            {
                Id = "DisableFindMyDevice",
                Title = "'Cihazımı Bul' Konum Raporlamasını Kapat",
                ShortDescription = "Cihaz konumunun Microsoft hesabına periyodik gönderilmesini durdurur.",
                DetailedTooltip = "Cihazımı Bul özelliğini kapatır. Dikkat: Dizüstü bilgisayarınız kaybolduğunda Microsoft hesabı üzerinden konumunu göremezsiniz.",
                Category = DebloatCategory.PrivacyTelemetry,
                RiskLevel = DebloatRiskLevel.Caution
            };
            tFindMyDevice.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\FindMyDevice", "AllowFindMyDevice", 0));
            tFindMyDevice.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\FindMyDevice", "AllowFindMyDevice"));
            list.Add(tFindMyDevice);

            // =================================================================
            // GROUP 2: YAPAY ZEKA (AI) (Atomic - Zero Duplication!)
            // =================================================================
            if (isWin11)
            {
                var tCopilot = new DebloatTweakItem
                {
                    Id = "DisableCopilotPolicy",
                    Title = "Windows Copilot İlkesini Kapat",
                    ShortDescription = "Görev çubuğu ve sistem genelinde Windows Copilot entegrasyonunu ilke ile kapatır.",
                    DetailedTooltip = "Yalnızca Windows Copilot ilkesini ve görev çubuğu düğmesini kapatır (Bing aramasına veya Edge'e dokunmaz). Copilot uygulamasını tamamen kaldırmak isterseniz 'Uygulamalar' sekmesini kullanabilirsiniz.",
                    Category = DebloatCategory.AiFeatures,
                    RiskLevel = DebloatRiskLevel.Recommended,
                    RequiresExplorerRestart = true
                };
                tCopilot.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0));
                tCopilot.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1));
                tCopilot.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1));
                tCopilot.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 1));
                tCopilot.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot"));
                tCopilot.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot"));
                list.Add(tCopilot);

                var tRecall = new DebloatTweakItem
                {
                    Id = "DisableRecall",
                    Title = "Windows Recall (AI Ekran Kaydı) Kapat",
                    ShortDescription = "Ekran etkinliklerini kaydedip analiz eden AI Recall özelliğini kapatır.",
                    DetailedTooltip = "Recall anlık görüntü kaydını ve yapay zeka veri analizini kullanıcı ve sistem ilkesiyle devre dışı bırakır. Not: Yeni Windows 11 derlemelerinde Ekran Alıntısı Aracı (Print Screen) AI bileşenleriyle etkileşebilir; sorun yaşarsanız tek tıkla geri alabilirsiniz.",
                    Category = DebloatCategory.AiFeatures,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                tRecall.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1));
                tRecall.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1));
                tRecall.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0));
                tRecall.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "TurnOffSavingSnapshots", 1));
                tRecall.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis"));
                tRecall.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis"));
                tRecall.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement"));
                tRecall.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "TurnOffSavingSnapshots"));
                list.Add(tRecall);

                var tClickToDo = new DebloatTweakItem
                {
                    Id = "DisableClickToDo",
                    Title = "Click to Do (AI Metin & Görüntü Analizi) Kapat",
                    ShortDescription = "Ekrandaki metin ve görselleri analiz eden Click to Do katmanını kapatır.",
                    DetailedTooltip = "Windows 11 yapay zeka destekli ekran analizi (Click to Do) özelliğini ilke ile devre dışı bırakır. Not: Ekran Alıntısı Aracı ile entegredir; istemiyorsanız kapatabilirsiniz.",
                    Category = DebloatCategory.AiFeatures,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                tClickToDo.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1));
                tClickToDo.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1));
                tClickToDo.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo"));
                tClickToDo.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo"));
                list.Add(tClickToDo);

                if (ServiceExists("WSAIFabricSvc"))
                {
                    var tAiSvc = new DebloatTweakItem
                    {
                        Id = "DisableAISvcAutoStart",
                        Title = "Windows AI Hizmetini (WSAIFabricSvc) Manuel Yap",
                        ShortDescription = "Yapay zeka arka plan hizmetinin açılışta otomatik çalışmasını engeller.",
                        DetailedTooltip = "WSAIFabricSvc hizmetinin başlangıç türünü El ile (Manual) olarak ayarlar; boşta RAM ve CPU tüketimini azaltır.",
                        Category = DebloatCategory.AiFeatures,
                        RiskLevel = DebloatRiskLevel.Recommended,
                        CustomActionId = "AiFabricService"
                    };
                    tAiSvc.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WSAIFabricSvc", "Start", 3));
                    tAiSvc.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WSAIFabricSvc", "Start", 2));
                    list.Add(tAiSvc);
                }
            }

            var tEdgeAi = new DebloatTweakItem
            {
                Id = "DisableEdgeAI",
                Title = "Microsoft Edge Yapay Zeka ve Kenar Çubuğunu Kapat",
                ShortDescription = "Edge kenar çubuğu, sayfa AI bağlamı ve AI yazma önerilerini kapatır.",
                DetailedTooltip = "Yalnızca Microsoft Edge tarayıcısındaki yapay zeka kenar çubuğunu ve AI araçlarını ilke ile kapatır.",
                Category = DebloatCategory.AiFeatures,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "HubsSidebarEnabled", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "CopilotPageContext", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "CopilotCDPPageContext", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "Microsoft365CopilotChatIconEnabled", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "EdgeHistoryAISearchEnabled", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "ComposeInlineEnabled", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "NewTabPageBingChatEnabled", 0));
            tEdgeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", edgePol, "GenAILocalFoundationalModelSettings", 1));
            foreach (var op in tEdgeAi.ApplyOps)
                tEdgeAi.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", edgePol, op.ValueName));
            list.Add(tEdgeAi);

            if (isWin11)
            {
                var tPaintAi = new DebloatTweakItem
                {
                    Id = "DisablePaintAI",
                    Title = "Paint Yapay Zeka Araçlarını Kapat",
                    ShortDescription = "Paint içindeki Cocreator, görsel oluşturma ve AI silme araçlarını kapatır.",
                    DetailedTooltip = "Yalnızca Windows Paint uygulamasındaki yapay zeka özelliklerini devre dışı bırakır.",
                    Category = DebloatCategory.AiFeatures,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                string paintPol = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint";
                tPaintAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", paintPol, "DisableCocreator", 1));
                tPaintAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", paintPol, "DisableGenerativeFill", 1));
                tPaintAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", paintPol, "DisableImageCreator", 1));
                tPaintAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", paintPol, "DisableGenerativeErase", 1));
                tPaintAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", paintPol, "DisableRemoveBackground", 1));
                foreach (var op in tPaintAi.ApplyOps)
                    tPaintAi.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", paintPol, op.ValueName));
                list.Add(tPaintAi);

                var tNotepadAi = new DebloatTweakItem
                {
                    Id = "DisableNotepadAI",
                    Title = "Not Defteri Yapay Zeka Özelliklerini Kapat",
                    ShortDescription = "Not Defteri içindeki AI yeniden yazma ve özetleme araçlarını kapatır.",
                    DetailedTooltip = "Yalnızca Windows Not Defteri uygulamasındaki yapay zeka özelliklerini kapatır.",
                    Category = DebloatCategory.AiFeatures,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                tNotepadAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1));
                tNotepadAi.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures"));
                list.Add(tNotepadAi);
            }

            var tChromeAi = new DebloatTweakItem
            {
                Id = "DisableChromeAI",
                Title = "Google Chrome Yerleşik Yapay Zeka Özelliklerini Kapat",
                ShortDescription = "Chrome içindeki Gemini, AI sekme/geçmiş ve yazma yardımı politikalarını kapatır.",
                DetailedTooltip = "Google Chrome tarayıcısındaki yerleşik yapay zeka politikalarını devre dışı bırakır. Not: Chrome ayarlarında 'Kuruluşunuz tarafından yönetiliyor' ibaresi görünür.",
                Category = DebloatCategory.AiFeatures,
                RiskLevel = DebloatRiskLevel.Optional
            };
            string chromePol = @"SOFTWARE\Policies\Google\Chrome";
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "AIModeSettings", 1));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "GeminiSettings", 1));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "GenAILocalFoundationalModelSettings", 1));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "HelpMeWriteSettings", 2));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "HistorySearchSettings", 2));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "TabCompareSettings", 2));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "CreateThemesSettings", 2));
            tChromeAi.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", chromePol, "DevToolsGenAiSettings", 2));
            foreach (var op in tChromeAi.ApplyOps)
                tChromeAi.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", chromePol, op.ValueName));
            list.Add(tChromeAi);

            // =================================================================
            // GROUP 3: BAŞLAT VE ARAMA (Atomic)
            // =================================================================
            var tBingSearch = new DebloatTweakItem
            {
                Id = "DisableBingWebSearch",
                Title = "Arama Seçeneklerini Kapat (Web, Store, Bulut — Yerel Arama Aktif)",
                ShortDescription = "Web/Bing aramaları, Microsoft Store önerileri ile Microsoft ve İş/Okul hesabı bulut aramalarını kapatır; yerel arama ve geçmiş aktif kalır.",
                DetailedTooltip = "Ayarlar > Gizlilik ve güvenlik > Ara altındaki Web Aramaları, Microsoft Store önerileri, Microsoft hesabı ve İş/Okul hesabı bulut aramaları ile Bing web sonuçlarını kapatır.\nYerel dosya/uygulama araması ve 'Geçmişte ara' aktif kalmaya devam eder. Tek tıkla geri alınabilir.",
                Category = DebloatCategory.SearchStart,
                RiskLevel = DebloatRiskLevel.Recommended,
                RequiresExplorerRestart = true
            };
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsWebSuggestionsEnabled", 0));
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsStoreSuggestionsEnabled", 0));
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled", 0));
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled", 0));
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1));
            tBingSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0));
            tBingSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsWebSuggestionsEnabled", 1));
            tBingSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsStoreSuggestionsEnabled", 1));
            tBingSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled", 1));
            tBingSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled", 1));
            tBingSearch.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions"));
            tBingSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 1));
            list.Add(tBingSearch);

            var tDeviceSearchHistory = new DebloatTweakItem
            {
                Id = "DisableDeviceSearchHistory",
                Title = "Cihaz Arama Geçmişini Kapat (Geçmişte Ara)",
                ShortDescription = "Windows'un bu cihazda yapılan aramaları depolamasını ('Geçmişte ara') kapatır.",
                DetailedTooltip = "Ayarlar > Gizlilik ve güvenlik > Ara > 'Geçmişte ara' (IsDeviceSearchHistoryEnabled) seçeneğini kapatır.\nArama önerilerini kapatma ayarıyla birlikte uygulandığında Gizlilik > Ara ekranındaki tüm geçmiş ve öneri anahtarları kapanır. Tek tıkla geri açılabilir.",
                Category = DebloatCategory.SearchStart,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tDeviceSearchHistory.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 0));
            tDeviceSearchHistory.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 1));
            list.Add(tDeviceSearchHistory);

            if (isWin11)
            {
                var tStartRec = new DebloatTweakItem
                {
                    Id = "DisableStartRecommended",
                    Title = "Başlat Menüsü 'Önerilen' Bölümünü Gizle",
                    ShortDescription = "Başlat menüsündeki önerilen dosya ve uygulama akışını gizler.",
                    DetailedTooltip = "Windows 11 Başlat menüsünün alt kısmındaki 'Önerilen' alanını ilke ile gizler.",
                    Category = DebloatCategory.SearchStart,
                    RiskLevel = DebloatRiskLevel.Recommended,
                    RequiresExplorerRestart = true
                };
                tStartRec.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", 1));
                tStartRec.UndoOps.Add(DebloatRegOp.DeleteValue("HKCU", @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection"));
                list.Add(tStartRec);

                var tStartPhone = new DebloatTweakItem
                {
                    Id = "DisableStartPhoneLink",
                    Title = "Başlat Menüsü Telefon Bağlantısı Yan Panelini Gizle",
                    ShortDescription = "Başlat menüsünün sağ tarafındaki mobil cihaz eşlikçi panelini kapatır.",
                    DetailedTooltip = "Telefon Bağlantısı uygulamasını kaldırmadan yalnızca Başlat menüsündeki yan panelini kapatır.",
                    Category = DebloatCategory.SearchStart,
                    RiskLevel = DebloatRiskLevel.Optional,
                    RequiresExplorerRestart = true
                };
                tStartPhone.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 0));
                tStartPhone.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 1));
                list.Add(tStartPhone);
            }

            var tStartTrackProgs = new DebloatTweakItem
            {
                Id = "DisableStartAppTracking",
                Title = "Başlat Menüsü Uygulama Takibini Kapat",
                ShortDescription = "Windows'un Başlat menüsünde en çok kullandığınız uygulamaları izlemesini kapatır.",
                DetailedTooltip = "Başlat menüsü ve arama sonuçlarını kişiselleştirmek için uygulama başlatma sıklığının takip edilmesini (Start_TrackProgs) kapatır. Tek tıkla Windows varsayılanına geri alınabilir.",
                Category = DebloatCategory.SearchStart,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tStartTrackProgs.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0));
            tStartTrackProgs.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 1));
            list.Add(tStartTrackProgs);

            var tWSearch = new DebloatTweakItem
            {
                Id = "DisableWindowsSearchService",
                Title = "Windows Search Dizin Oluşturma Hizmetini (WSearch) Kapat",
                ShortDescription = "Arka plan dosya indekslemeyi durdurur; disk/CPU rahatlar (dizin oluşturma 'Çalışmıyor' olur).",
                DetailedTooltip = "WSearch hizmetini durdurur ve Devre Dışı yapar (Ayarlar > Ara ekranında 'Dizin oluşturma durumu: Çalışmıyor' görünür). Dikkat: Dosya Gezgini ve Outlook içi derin dosya araması yavaşlar. Geri alındığında hizmet otomatik gecikmeli başlangıca döner.",
                Category = DebloatCategory.SearchStart,
                RiskLevel = DebloatRiskLevel.Caution,
                CustomActionId = "WSearchService"
            };
            tWSearch.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WSearch", "Start", 4));
            tWSearch.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WSearch", "Start", 2));
            list.Add(tWSearch);

            // =================================================================
            // GROUP 4: GÖREV ÇUBUĞU VE GEZGİN (Atomic)
            // =================================================================
            var tWidgets = new DebloatTweakItem
            {
                Id = "DisableWidgetsPolicy",
                Title = "Görev Çubuğu Widget'larını (Haberler) Gizle",
                ShortDescription = "Görev çubuğundaki Widget / haber düğmesini paket silmeden kapatır (UCPD uyumlu).",
                DetailedTooltip = "Resmi kullanıcı ayarıyla (TaskbarDa = 0) görev çubuğu Widget düğmesini kapatır ve çalışan Widget süreçlerini durdurur. Windows 11 24H2/25H2 UCPD korumasıyla çakışmaz ve tek tıkla geri açılabilir.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Recommended,
                CustomActionId = "WidgetsStop"
            };
            tWidgets.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0));
            tWidgets.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 1));
            list.Add(tWidgets);

            if (CurrentWindowsBuild >= 22631)
            {
                var tEndTask = new DebloatTweakItem
                {
                    Id = "EnableEndTask",
                    Title = "Görev Çubuğu Sağ Tıkına 'Görevi Sonlandır' Ekle",
                    ShortDescription = "Donan uygulamaları Görev Yöneticisi açmadan doğrudan görev çubuğundan kapatır.",
                    DetailedTooltip = "Windows 11 görev çubuğu sağ tık menüsüne yerleşik 'Görevi sonlandır' seçeneğini ekler.",
                    Category = DebloatCategory.TaskbarExplorer,
                    RiskLevel = DebloatRiskLevel.Recommended
                };
                tEndTask.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1));
                tEndTask.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 0));
                list.Add(tEndTask);
            }

            var tFileExt = new DebloatTweakItem
            {
                Id = "ShowKnownFileExt",
                Title = "Bilinen Dosya Uzantılarını Göster (.exe, .pdf vb.)",
                ShortDescription = "Güvenlik için tüm dosya uzantılarını Dosya Gezgini'nde görünür yapar.",
                DetailedTooltip = "Sahte uzantılı zararlı dosyaları (.pdf.exe) fark etmek için dosya uzantılarını sürekli görünür tutar.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Recommended,
                RequiresExplorerRestart = true
            };
            tFileExt.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0));
            tFileExt.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1));
            list.Add(tFileExt);

            if (isWin11)
            {
                var tClassicCtx = new DebloatTweakItem
                {
                    Id = "RevertContextMenu",
                    Title = "Klasik Windows 10 Sağ Tık Menüsünü Kullan",
                    ShortDescription = "'Daha fazla seçenek göster' olmadan doğrudan klasik tam sağ tık menüsünü açar.",
                    DetailedTooltip = "Not: Güncel Windows 11 sürümlerinde modern sağ tık menüsü hızlandırılıp iyileştirildi; yalnızca klasik menü alışkanlığınız varsa seçin.",
                    Category = DebloatCategory.TaskbarExplorer,
                    RiskLevel = DebloatRiskLevel.Optional,
                    RequiresExplorerRestart = true
                };
                tClassicCtx.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", ""));
                tClassicCtx.UndoOps.Add(DebloatRegOp.DeleteKey("HKCU", @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}"));
                list.Add(tClassicCtx);

                var tTaskbarLeft = new DebloatTweakItem
                {
                    Id = "TaskbarAlignLeft",
                    Title = "Görev Çubuğunu Sola Hizala",
                    ShortDescription = "Görev çubuğu simgelerini ortadan klasik sol konuma alır.",
                    DetailedTooltip = "Yalnızca görev çubuğu hizalamasını sola çeker; diğer düğmelere dokunmaz.",
                    Category = DebloatCategory.TaskbarExplorer,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                tTaskbarLeft.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 0));
                tTaskbarLeft.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 1));
                list.Add(tTaskbarLeft);
            }

            var tHideSearchBox = new DebloatTweakItem
            {
                Id = "HideSearchTaskbar",
                Title = "Görev Çubuğunda Arama Kutusunu Gizle",
                ShortDescription = "Görev çubuğundaki arama çubuğunu gizler (Win tuşuyla arama çalışmaya devam eder).",
                DetailedTooltip = "Görev çubuğunda yer açmak için arama kutusunu gizler; Başlat menüsünü açıp yazarak aramaya devam edebilirsiniz.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tHideSearchBox.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0));
            tHideSearchBox.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 2));
            list.Add(tHideSearchBox);

            var tHideTaskView = new DebloatTweakItem
            {
                Id = "HideTaskviewTaskbar",
                Title = "Görev Çubuğunda Görev Görünümü Düğmesini Gizle",
                ShortDescription = "Sanal masaüstü / Görev Görünümü simgesini gizler (Win+Tab çalışmaya devam eder).",
                DetailedTooltip = "Görev çubuğundaki Görev Görünümü düğmesini gizler.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tHideTaskView.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0));
            tHideTaskView.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 1));
            list.Add(tHideTaskView);

            var tExpThisPc = new DebloatTweakItem
            {
                Id = "ExplorerToThisPC",
                Title = "Dosya Gezgini'ni 'Bu Bilgisayar' ile Aç",
                ShortDescription = "Gezgin açıldığında Giriş/Hızlı Erişim yerine doğrudan diskleri gösterir.",
                DetailedTooltip = "Dosya Gezgini varsayılan başlangıç konumunu 'Bu Bilgisayar' olarak ayarlar.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tExpThisPc.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1));
            tExpThisPc.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 2));
            list.Add(tExpThisPc);

            var tExpRecent = new DebloatTweakItem
            {
                Id = "DisableExplorerRecentTracking",
                Title = "Son Açılan ve Sık Kullanılan Dosya Takibini Kapat",
                ShortDescription = "Dosya Gezgini Hızlı Erişim'de son açılan dosya ve sık kullanılan klasör kaydını kapatır.",
                DetailedTooltip = "Dosya Gezgini'nin son açılan dosyaları (ShowRecent) ve sık kullanılan klasörleri (ShowFrequent) Hızlı Erişim'de takip etmesini kapatır. İstenirse tek tıkla geri açılabilir.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tExpRecent.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 0));
            tExpRecent.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0));
            tExpRecent.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 1));
            tExpRecent.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 1));
            list.Add(tExpRecent);

            if (isWin11)
            {
                var tHideHome = new DebloatTweakItem
                {
                    Id = "HideExplorerHome",
                    Title = "Gezgin Sol Menüsünden 'Giriş' Bölümünü Gizle",
                    ShortDescription = "Dosya Gezgini gezinti bölmesindeki 'Giriş' kısayolunu gizler.",
                    DetailedTooltip = "Kullanıcı bazlı CLSID ayarıyla Gezgin sol panelindeki Giriş öğesini gizler.",
                    Category = DebloatCategory.TaskbarExplorer,
                    RiskLevel = DebloatRiskLevel.Optional,
                    RequiresExplorerRestart = true
                };
                tHideHome.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0));
                tHideHome.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 1));
                list.Add(tHideHome);

                var tHideGallery = new DebloatTweakItem
                {
                    Id = "HideExplorerGallery",
                    Title = "Gezgin Sol Menüsünden 'Galeri' Bölümünü Gizle",
                    ShortDescription = "Dosya Gezgini gezinti bölmesindeki 'Galeri' kısayolunu gizler.",
                    DetailedTooltip = "Kullanıcı bazlı CLSID ayarıyla Gezgin sol panelindeki Galeri öğesini gizler.",
                    Category = DebloatCategory.TaskbarExplorer,
                    RiskLevel = DebloatRiskLevel.Optional,
                    RequiresExplorerRestart = true
                };
                tHideGallery.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0));
                tHideGallery.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 1));
                list.Add(tHideGallery);
            }

            var tHideOneDriveNav = new DebloatTweakItem
            {
                Id = "HideExplorerOneDrive",
                Title = "Gezgin Sol Menüsünden 'OneDrive' Kısayolunu Gizle",
                ShortDescription = "OneDrive'ı kaldırmadan yalnızca Gezgin yan menüsünden gizler.",
                DetailedTooltip = "Dosya Gezgini gezinti bölmesindeki OneDrive kısayolunu gizler; dosyalarınıza dokunmaz.",
                Category = DebloatCategory.TaskbarExplorer,
                RiskLevel = DebloatRiskLevel.Optional,
                RequiresExplorerRestart = true
            };
            tHideOneDriveNav.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{018D5C66-4533-4307-9B53-224DE2ED1FE6}", "System.IsPinnedToNameSpaceTree", 0));
            tHideOneDriveNav.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Classes\CLSID\{018D5C66-4533-4307-9B53-224DE2ED1FE6}", "System.IsPinnedToNameSpaceTree", 1));
            list.Add(tHideOneDriveNav);

            // =================================================================
            // GROUP 5: OYUN VE PERFORMANS (Atomic & Safe on Modern Win11!)
            // =================================================================
            var tGameDvr = new DebloatTweakItem
            {
                Id = "DisableGameDVR",
                Title = "Xbox Game DVR (Arka Plan Oyun Kaydı) Kapat",
                ShortDescription = "Oyun sırasında FPS düşüren arka plan video yakalamayı (Win+Alt+R / DVR) kapatır.",
                DetailedTooltip = "Game Bar paketini silmeden arka plan video kaydını (GameDVR) kapatır. Ekran kaydı veya Game Bar yakalama kısayollarını kullanıyorsanız kapalı bırakmayın.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tGameDvr.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0));
            tGameDvr.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0));
            tGameDvr.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0));
            tGameDvr.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 1));
            tGameDvr.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1));
            tGameDvr.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"));
            list.Add(tGameDvr);

            var tGameBarNexus = new DebloatTweakItem
            {
                Id = "DisableGameBarControllerButton",
                Title = "Kontrolcü Tuşuyla Game Bar Açılmasını Kapat",
                ShortDescription = "Oyun kolu orta tuşuna basıldığında Game Bar penceresinin açılmasını engeller.",
                DetailedTooltip = "Resmi Windows GameBar ayarıyla (UseNexusForGameBarEnabled) kontrolcü kısayolunu kapatır; sistem protokollerine zarar vermez.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tGameBarNexus.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0));
            tGameBarNexus.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"SOFTWARE\Microsoft\GameBar", "UseNexusForGameBarEnabled", 1));
            list.Add(tGameBarNexus);

            var tMouseAccel = new DebloatTweakItem
            {
                Id = "DisableMouseAcceleration",
                Title = "Fare İvmesini Kapat (İşaretçi Hassasiyeti)",
                ShortDescription = "FPS oyunları ve tutarlı fare hareketi için ivmelenmeyi kapatır.",
                DetailedTooltip = "'İşaretçi hassasiyetini geliştir' ayarını kapatarak 1:1 doğal fare hareketi sağlar.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional,
                RequiresReboot = true
            };
            tMouseAccel.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0"));
            tMouseAccel.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0"));
            tMouseAccel.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0"));
            tMouseAccel.UndoOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseSpeed", "1"));
            tMouseAccel.UndoOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "6"));
            tMouseAccel.UndoOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "10"));
            list.Add(tMouseAccel);

            var tStickyKeys = new DebloatTweakItem
            {
                Id = "DisableStickyKeys",
                Title = "Yapışkan Tuşlar Kısayolunu Kapat (5 kez Shift)",
                ShortDescription = "Oyunlarda 5 kez Shift'e basınca çıkan Yapışkan Tuşlar uyarısını kapatır.",
                DetailedTooltip = "Shift tuşuna art arda 5 kez basıldığında Yapışkan Tuşlar penceresinin açılmasını engeller.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional,
                RequiresReboot = true
            };
            tStickyKeys.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506"));
            tStickyKeys.UndoOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "510"));
            list.Add(tStickyKeys);

            var tTransparency = new DebloatTweakItem
            {
                Id = "DisableTransparency",
                Title = "Saydamlık Efektlerini Kapat",
                ShortDescription = "Görev çubuğu ve pencere şeffaflığını kapatarak GPU yükünü azaltır.",
                DetailedTooltip = "Windows şeffaflık (Mica/Acrylic) efektlerini kapatır; düşük/orta donanımda akıcılığı artırır.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional
            };
            tTransparency.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0));
            tTransparency.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1));
            list.Add(tTransparency);

            var tAnimations = new DebloatTweakItem
            {
                Id = "DisableWindowAnimations",
                Title = "Pencere ve Görev Çubuğu Animasyonlarını Kapat",
                ShortDescription = "Küçültme/büyütme ve görev çubuğu animasyonlarını güvenle kapatır.",
                DetailedTooltip = "Diğer görsel ayarlarınıza (yazı tipi yumuşatma vb.) dokunmadan yalnızca pencere ve görev çubuğu animasyonlarını kapatır.",
                Category = DebloatCategory.GamingPerformance,
                RiskLevel = DebloatRiskLevel.Optional,
                RequiresExplorerRestart = true
            };
            tAnimations.ApplyOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0"));
            tAnimations.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0));
            tAnimations.UndoOps.Add(DebloatRegOp.SetString("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "1"));
            tAnimations.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 1));
            list.Add(tAnimations);

            // =================================================================
            // GROUP 6: GÜNCELLEME VE SİSTEM (Atomic)
            // =================================================================
            var tDeliveryOpt = new DebloatTweakItem
            {
                Id = "DisableDeliveryOptimization",
                Title = "Teslim İyileştirme (P2P Güncelleme Paylaşımı) Kapat",
                ShortDescription = "Windows Update dosyalarının internetinizden başka cihazlara yüklenmesini durdurur.",
                DetailedTooltip = "Güncellemelerin yalnızca Microsoft sunucularından indirilmesini sağlar; yükleme (upload) bant genişliğinizi korur.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tDeliveryOpt.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0));
            tDeliveryOpt.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode"));
            list.Add(tDeliveryOpt);

            var tAutoReboot = new DebloatTweakItem
            {
                Id = "PreventUpdateAutoReboot",
                Title = "Güncelleme Sonrası Otomatik Yeniden Başlatmayı Engelle",
                ShortDescription = "Oturum açıkken Windows'un çalışmalarınızı kapatıp zorla yeniden başlamasını önler.",
                DetailedTooltip = "Kullanıcı oturumu açıkken güncelleme kaynaklı otomatik yeniden başlatmayı engeller.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tAutoReboot.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1));
            tAutoReboot.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers"));
            list.Add(tAutoReboot);

            var tDeviceAutoApp = new DebloatTweakItem
            {
                Id = "DisableDeviceAutoAppDownload",
                Title = "Cihaz Yardımcı Uygulamalarının Otomatik Kurulumunu Engelle",
                ShortDescription = "Monitör/donanım takınca üretici bloatware uygulamalarının sessizce kurulmasını önler.",
                DetailedTooltip = "Sürücüler normal çalışır; yalnızca aygıt meta verileri üzerinden gelen ek üretici yazılımlarının otomatik kurulumu engellenir.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Recommended
            };
            tDeviceAutoApp.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1));
            tDeviceAutoApp.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork"));
            list.Add(tDeviceAutoApp);

            var tWerSvc = new DebloatTweakItem
            {
                Id = "DisableWerService",
                Title = "Windows Hata Raporlama Hizmetini (WerSvc) Kapat",
                ShortDescription = "Uygulama çökmelerinde Microsoft'a hata raporu gönderen hizmeti devre dışı bırakır.",
                DetailedTooltip = "WerSvc zaten varsayılan olarak El ile (Manual) çalışır; yalnızca hata raporu gönderimini tamamen kapatmak istiyorsanız seçin.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Optional,
                CustomActionId = "WerService"
            };
            tWerSvc.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WerSvc", "Start", 4));
            tWerSvc.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\WerSvc", "Start", 3));
            list.Add(tWerSvc);

            if (isWin11)
            {
                var tStandbyNet = new DebloatTweakItem
                {
                    Id = "DisableModernStandbyNetworking",
                    Title = "Modern Bekleme (Uyku) Ağ Bağlantısını Kapat",
                    ShortDescription = "Uyku modundayken bilgisayarın ağ üzerinden arka planda uyanmasını engeller.",
                    DetailedTooltip = "Dizüstü bilgisayarlarda uyku sırasında pil tüketimini ve ısınmayı azaltır.",
                    Category = DebloatCategory.UpdateSystem,
                    RiskLevel = DebloatRiskLevel.Optional
                };
                string standbyKey = @"SOFTWARE\Policies\Microsoft\Power\PowerSettings\f15576e8-98b7-4186-b944-eafa664402d9";
                tStandbyNet.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", standbyKey, "ACSettingIndex", 0));
                tStandbyNet.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", standbyKey, "DCSettingIndex", 0));
                tStandbyNet.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", standbyKey, "ACSettingIndex"));
                tStandbyNet.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", standbyKey, "DCSettingIndex"));
                list.Add(tStandbyNet);
            }

            var tDriverUpdates = new DebloatTweakItem
            {
                Id = "DisableDriverUpdates",
                Title = "Windows Update Sürücü Güncellemelerini Kapat",
                ShortDescription = "Windows Update'in ekran kartı/donanım sürücülerini otomatik ezmesini engeller.",
                DetailedTooltip = "Dikkat: Donanım sürücülerinizi (NVIDIA/AMD/Intel) üretici araçlarıyla kendiniz takip etmeniz gerekir.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Caution,
                RequiresReboot = true
            };
            tDriverUpdates.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1));
            tDriverUpdates.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0));
            tDriverUpdates.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate"));
            tDriverUpdates.UndoOps.Add(DebloatRegOp.SetDWord("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 1));
            list.Add(tDriverUpdates);

            var tNotifications = new DebloatTweakItem
            {
                Id = "DisableNotifications",
                Title = "Tüm Windows Masaüstü Bildirimlerini Kapat",
                ShortDescription = "Sistem ve tüm uygulamaların (Discord, WhatsApp vb.) masaüstü bildirimlerini kapatır.",
                DetailedTooltip = "Dikkat: Güvenlik uyarıları ve sohbet uygulamaları dahil hiçbir masaüstü bildirimi görünmez.",
                Category = DebloatCategory.UpdateSystem,
                RiskLevel = DebloatRiskLevel.Caution
            };
            tNotifications.ApplyOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0));
            tNotifications.UndoOps.Add(DebloatRegOp.SetDWord("HKCU", @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1));
            list.Add(tNotifications);

            if (isWin11)
            {
                var tBitlocker = new DebloatTweakItem
                {
                    Id = "DisableBitlockerAutoEncryption",
                    Title = "BitLocker Otomatik Cihaz Şifrelemesini Kapat",
                    ShortDescription = "Yeni sürücülerin otomatik BitLocker şifrelemesine alınmasını önler.",
                    DetailedTooltip = "Mevcut şifreli diskleri çözmez; yalnızca yeni otomatik şifrelemeyi durdurur.",
                    Category = DebloatCategory.UpdateSystem,
                    RiskLevel = DebloatRiskLevel.Caution
                };
                tBitlocker.ApplyOps.Add(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", 1));
                tBitlocker.UndoOps.Add(DebloatRegOp.DeleteValue("HKLM", @"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption"));
                list.Add(tBitlocker);
            }

            return list;
        }

        // =========================================================================
        // 2. CURATED APPS CATALOG (Atomic, Clear Risk, Full Reinstall Support)
        // =========================================================================

        public List<DebloatAppItem> BuildDefaultApps()
        {
            return new List<DebloatAppItem>
            {
                // --- RECOMMENDED ---
                App("Microsoft.BingSearch", "Microsoft Bing Arama Paketi",
                    "Windows Arama içine Bing web sonuçlarını ekleyen paket.",
                    "Arama & AI", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9NZBF4GTDC9G", "msstore", "9NZBF4GTDC9G", false, "Microsoft.BingSearch"),

                App("Microsoft.Copilot", "Microsoft Copilot Uygulaması",
                    "Windows yerleşik yapay zeka asistanı uygulaması (Microsoft Store paketi).",
                    "Arama & AI", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    "XP9CXNGPPJ97XX", "9NHT9RB2F4HD", "msstore", "9NHT9RB2F4HD", false, "Microsoft.Copilot"),

                App("Microsoft.MicrosoftOfficeHub", "Microsoft 365 Hub",
                    "Microsoft 365 kısayol/tanıtım merkezi (kurulu Office uygulamalarını etkilemez).",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRD29V9", "msstore", "9WZDNCRD29V9", false, "Microsoft.MicrosoftOfficeHub"),

                App("Clipchamp.Clipchamp", "Microsoft Clipchamp",
                    "Önceden yüklü gelen çevrimiçi video düzenleyici.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9P1J8S7CCWWT", "msstore", "9P1J8S7CCWWT", false, "Clipchamp.Clipchamp"),

                App("Microsoft.BingNews", "MSN Haberler",
                    "Arka planda haber akışı çeken MSN Haberler uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRFHVFW", "msstore", "9WZDNCRFHVFW", false, "Microsoft.BingNews"),

                App("Microsoft.BingFinance", "MSN Finans",
                    "Microsoft finans ve borsa takip uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRFHV4V", "msstore", "9WZDNCRFHV4V", true, "Microsoft.BingFinance"),

                App("Microsoft.MicrosoftSolitaireCollection", "Solitaire & Casual Games",
                    "Reklam destekli kart oyunları paketi.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRFHWD2", "msstore", "9WZDNCRFHWD2", false, "Microsoft.MicrosoftSolitaireCollection"),

                App("Microsoft.WindowsFeedbackHub", "Geri Bildirim Merkezi",
                    "Microsoft'a hata ve geri bildirim gönderme uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9NBLGGH4R32N", "msstore", "9NBLGGH4R32N", false, "Microsoft.WindowsFeedbackHub"),

                App("Microsoft.Getstarted", "Windows İpuçları (Tips)",
                    "Kullanımdan kaldırılan Windows tanıtım uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRDTBJJ", "msstore", "9WZDNCRDTBJJ", false, "Microsoft.Getstarted"),

                App("Microsoft.WindowsMaps", "Windows Haritalar",
                    "Microsoft'un kullanımdan kaldırdığı harita uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRDTBVB", "msstore", "9WZDNCRDTBVB", false, "Microsoft.WindowsMaps"),

                App("Microsoft.PowerAutomateDesktop", "Power Automate Desktop",
                    "Kurumsal otomasyon aracı.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9NFTCH6J7FHV", "msstore", "9NFTCH6J7FHV", false, "Microsoft.PowerAutomateDesktop"),

                App("Microsoft.Windows.DevHome", "Dev Home",
                    "Desteği sonlandırılan Microsoft geliştirici panosu.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9N8MHTPHNGVV", "msstore", "9N8MHTPHNGVV", true, "Microsoft.Windows.DevHome"),

                App("MicrosoftCorporationII.MicrosoftFamily", "Microsoft Family Safety",
                    "Aile ekran süresi ve ebeveyn kontrolü uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9PDJDJS743XF", "msstore", "9PDJDJS743XF", false, "MicrosoftCorporationII.MicrosoftFamily"),

                App("MicrosoftCorporationII.QuickAssist", "Hızlı Yardım (Quick Assist)",
                    "Uzaktan destek ekran paylaşımı uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9P7BP5VNWKX5", "msstore", "9P7BP5VNWKX5", false, "MicrosoftCorporationII.QuickAssist"),

                App("Microsoft.ZuneVideo", "Filmler ve TV",
                    "Eski Microsoft video uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJ3P2", "msstore", "9WZDNCRFJ3P2", false, "Microsoft.ZuneVideo"),

                App("Microsoft.PCManager", "Microsoft PC Manager",
                    "Microsoft sistem temizleme aracı.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9PM860492SZD", "msstore", "9PM860492SZD", true, "Microsoft.PCManager", "Microsoft.MicrosoftPCManager"),

                App("Microsoft.People", "Kişiler (Eski)",
                    "Desteklenmeyen eski Kişiler uygulaması.",
                    "Microsoft", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx,
                    null, "9NBLGGH10PG8", "msstore", "9NBLGGH10PG8", true, "Microsoft.People"),

                // --- OPTIONAL ---
                App("Microsoft.BingWeather", "Hava Durumu",
                    "MSN Hava Durumu uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJ3Q2", "msstore", "9WZDNCRFJ3Q2", false, "Microsoft.BingWeather"),

                App("Microsoft.OutlookForWindows", "Yeni Outlook (Windows)",
                    "Web tabanlı yeni Microsoft Outlook e-posta istemcisi.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9NRX63209R7B", "msstore", "9NRX63209R7B", false, "Microsoft.OutlookForWindows"),

                App("MSTeams", "Microsoft Teams",
                    "Toplantı ve sohbet uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "XP8BT8DW290MPQ", "msstore", "XP8BT8DW290MPQ", false, "MSTeams", "MicrosoftTeams"),

                App("Microsoft.OneDrive", "Microsoft OneDrive",
                    "Bulut dosya senkronizasyon istemcisi.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.OneDriveSpecial,
                    "Microsoft.OneDrive", "Microsoft.OneDrive", "winget", null, false, "Microsoft.OneDrive"),

                App("Microsoft.YourPhone", "Telefon Bağlantısı (Phone Link)",
                    "Android / iPhone bildirim ve arama senkronizasyonu.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9NMPJ99VJBWV", "msstore", "9NMPJ99VJBWV", false, "Microsoft.YourPhone"),

                App("Microsoft.Todos", "Microsoft To Do",
                    "Yapılacaklar listesi uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9NBLGGH5R558", "msstore", "9NBLGGH5R558", false, "Microsoft.Todos"),

                App("Microsoft.MicrosoftStickyNotes", "Yapışkan Notlar",
                    "Masaüstü not alma uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9NBLGGH4QGHW", "msstore", "9NBLGGH4QGHW", false, "Microsoft.MicrosoftStickyNotes"),

                App("Microsoft.WindowsAlarms", "Saat & Alarm",
                    "Alarm, kronometre ve odak zamanlayıcısı.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJ3PR", "msstore", "9WZDNCRFJ3PR", false, "Microsoft.WindowsAlarms"),

                App("Microsoft.WindowsSoundRecorder", "Ses Kaydedici",
                    "Temel mikrofon kayıt uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFHWKN", "msstore", "9WZDNCRFHWKN", false, "Microsoft.WindowsSoundRecorder"),

                App("Microsoft.WindowsCamera", "Kamera",
                    "Web kamerası fotoğraf/video uygulaması.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJBBG", "msstore", "9WZDNCRFJBBG", false, "Microsoft.WindowsCamera"),

                App("Microsoft.ZuneMusic", "Medya Oynatıcı",
                    "Yerleşik ses ve video oynatıcısı.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJ3PT", "msstore", "9WZDNCRFJ3PT", false, "Microsoft.ZuneMusic"),

                App("Microsoft.Windows.Photos", "Fotoğraflar",
                    "Windows fotoğraf görüntüleyici.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9WZDNCRFJBH4", "msstore", "9WZDNCRFJBH4", false, "Microsoft.Windows.Photos"),

                App("Microsoft.ScreenSketch", "Ekran Alıntısı Aracı",
                    "Win+Shift+S ekran görüntüsü aracı.",
                    "Tercihe Bağlı", DebloatRiskLevel.Optional, AppRemovalMethod.Appx,
                    null, "9MZ95KL8MR0L", "msstore", "9MZ95KL8MR0L", false, "Microsoft.ScreenSketch"),

                // --- CAUTION ---
                App("Microsoft.GamingApp", "Xbox Uygulaması",
                    "Game Pass ve bazı Store oyunları için gereklidir.",
                    "Oyun & Xbox", DebloatRiskLevel.Caution, AppRemovalMethod.Appx,
                    null, "9MV0B5HZVK9Z", "msstore", "9MV0B5HZVK9Z", false, "Microsoft.GamingApp"),

                App("Microsoft.XboxGamingOverlay", "Xbox Game Bar",
                    "Dikkat: Kaldırılması AMD X3D / hibrit işlemcilerde oyun performansını düşürebilir ve ms-gamebar uyarısı çıkarabilir.",
                    "Oyun & Xbox", DebloatRiskLevel.Caution, AppRemovalMethod.Appx,
                    null, "9NZKPSTSNW4P", "msstore", "9NZKPSTSNW4P", false, "Microsoft.XboxGamingOverlay"),

                App("MicrosoftWindows.Client.WebExperience", "Windows Widget Paketi",
                    "Bunun yerine Sistem Ayarları'ndan Widget ilkesini kapatmanız daha güvenlidir.",
                    "Sistem Bileşeni", DebloatRiskLevel.Caution, AppRemovalMethod.Appx,
                    null, "9MSSGKG348SP", "msstore", "9MSSGKG348SP", false, "MicrosoftWindows.Client.WebExperience"),

                App("MicrosoftWindows.CrossDevice", "Mobil Cihazlar Entegrasyonu",
                    "Dosya Gezgini ve kamera mobil cihaz paylaşım altyapısı.",
                    "Sistem Bileşeni", DebloatRiskLevel.Caution, AppRemovalMethod.Appx,
                    null, null, null, null, true, "MicrosoftWindows.CrossDevice"),

                // --- THIRD-PARTY SPONSORED (ONLY IF INSTALLED OR REMOVED) ---
                App("king.com.CandyCrushSaga", "Candy Crush Saga", "Sponsorlu oyun paketi.", "Sponsorlu", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx, null, null, null, null, true, "king.com.CandyCrushSaga"),
                App("BytedancePte.Ltd.TikTok", "TikTok", "Sponsorlu TikTok Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx, null, "9NH2GPH4JZS4", "msstore", "9NH2GPH4JZS4", true, "BytedancePte.Ltd.TikTok"),
                App("FACEBOOK.FACEBOOK", "Facebook", "Sponsorlu Facebook Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx, null, "9WZDNCRFJ2WL", "msstore", "9WZDNCRFJ2WL", true, "FACEBOOK.FACEBOOK"),
                App("Facebook.Instagram", "Instagram", "Sponsorlu Instagram Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx, null, "9NBLGGH5L9XT", "msstore", "9NBLGGH5L9XT", true, "Facebook.Instagram"),
                App("LinkedInforWindows", "LinkedIn", "Sponsorlu LinkedIn Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Recommended, AppRemovalMethod.Appx, null, "9WZDNCRFJ4Q7", "msstore", "9WZDNCRFJ4Q7", true, "LinkedInforWindows"),
                App("SpotifyAB.SpotifyMusic", "Spotify (Mağaza)", "Spotify Mağaza sürümü.", "Sponsorlu", DebloatRiskLevel.Optional, AppRemovalMethod.Appx, null, "9NCBCSZSJRSB", "msstore", "9NCBCSZSJRSB", true, "SpotifyAB.SpotifyMusic"),
                App("4DF9E0F8.Netflix", "Netflix", "Netflix Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Optional, AppRemovalMethod.Appx, null, "9WZDNCRFJ3TJ", "msstore", "9WZDNCRFJ3TJ", true, "4DF9E0F8.Netflix"),
                App("Disney.37853FC22B2CE", "Disney+", "Disney+ Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Optional, AppRemovalMethod.Appx, null, "9NXQXXLFST89", "msstore", "9NXQXXLFST89", true, "Disney.37853FC22B2CE"),
                App("AmazonVideo.PrimeVideo", "Amazon Prime Video", "Prime Video Mağaza uygulaması.", "Sponsorlu", DebloatRiskLevel.Optional, AppRemovalMethod.Appx, null, "9P6RC76MSMMJ", "msstore", "9P6RC76MSMMJ", true, "AmazonVideo.PrimeVideo"),

                // --- INDIVIDUAL OEM APPS (ONLY IF INSTALLED) ---
                App("9426MICRO-STARINTERNATION.MSICenter", "MSI Center", "MSI donanım/fan/RGB yönetim yazılımı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "9426MICRO-STARINTERNATION.MSICenter"),
                App("B9ECED6F.ASUSPCAssistant", "MyASUS", "ASUS cihaz, pil ve fan kontrol yazılımı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "B9ECED6F.ASUSPCAssistant"),
                App("E046963F.LenovoCompanion", "Lenovo Vantage", "Lenovo cihaz ve pil kontrol yazılımı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "E046963F.LenovoCompanion"),
                App("AD2F1837.HPSupportAssistant", "HP Support Assistant", "HP destek ve güncelleme aracı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "AD2F1837.HPSupportAssistant"),
                App("DellInc.DellSupportAssistforPCs", "Dell SupportAssist", "Dell destek ve tanılama aracı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "DellInc.DellSupportAssistforPCs"),
                App("AcerIncorporated.AcerCareCenterS", "Acer Care Center", "Acer cihaz bakım aracı.", "Üretici (OEM)", DebloatRiskLevel.Caution, AppRemovalMethod.Appx, null, null, null, null, true, "AcerIncorporated.AcerCareCenterS"),

                // --- NOT RECOMMENDED (SYSTEM CRITICAL) ---
                App("Microsoft.Edge", "Microsoft Edge",
                    "ÖNERİLMEZ: Kaldırılması Windows Sandbox ve bazı sistem ekranlarını bozabilir.",
                    "Sistem Kritik", DebloatRiskLevel.NotRecommended, AppRemovalMethod.Winget,
                    "Microsoft.Edge", "Microsoft.Edge", "winget", null, false, "Microsoft.Edge"),

                App("Microsoft.WindowsStore", "Microsoft Store",
                    "ÖNERİLMEZ: Kaldırılırsa diğer Windows uygulamalarını yeniden kurmak zorlaşır.",
                    "Sistem Kritik", DebloatRiskLevel.NotRecommended, AppRemovalMethod.Appx,
                    null, null, null, null, false, "Microsoft.WindowsStore"),

                App("Microsoft.WindowsTerminal", "Windows Terminal",
                    "ÖNERİLMEZ: Windows 11'in varsayılan PowerShell / CMD terminalidir.",
                    "Sistem Kritik", DebloatRiskLevel.NotRecommended, AppRemovalMethod.Appx,
                    null, "9N0DX20HK701", "msstore", "9N0DX20HK701", false, "Microsoft.WindowsTerminal"),

                App("Microsoft.GetHelp", "Yardım Alın (Get Help)",
                    "ÖNERİLMEZ: Windows 11 sorun gidericileri için gereklidir.",
                    "Sistem Kritik", DebloatRiskLevel.NotRecommended, AppRemovalMethod.Appx,
                    null, "9PKDZBMV1H3T", "msstore", "9PKDZBMV1H3T", false, "Microsoft.GetHelp"),

                App("Microsoft.XboxIdentityProvider", "Xbox Identity Provider",
                    "ÖNERİLMEZ: Oyun ve Microsoft Store oturum açma altyapısıdır.",
                    "Sistem Kritik", DebloatRiskLevel.NotRecommended, AppRemovalMethod.Appx,
                    null, "9WZDNCRD1HKW", "msstore", "9WZDNCRD1HKW", false, "Microsoft.XboxIdentityProvider")
            };
        }

        private static DebloatAppItem App(
            string id, string friendlyName, string description, string category,
            DebloatRiskLevel risk, AppRemovalMethod method,
            string wingetUninstallId, string reinstallWingetId, string reinstallSource, string storeProductId,
            bool onlyShowIfInstalledOrRemoved, params string[] patterns)
        {
            return new DebloatAppItem
            {
                Id = id,
                FriendlyName = friendlyName,
                Description = description,
                CategoryName = category,
                RiskLevel = risk,
                RemovalMethod = method,
                WingetUninstallId = wingetUninstallId,
                ReinstallWingetId = reinstallWingetId,
                ReinstallSource = reinstallSource,
                StoreProductId = storeProductId,
                OnlyShowIfInstalledOrRemoved = onlyShowIfInstalledOrRemoved,
                PackagePatterns = patterns
            };
        }

        // =========================================================================
        // 3. LIVE TRI-STATE DETECTION (Green / Yellow / Red + Detailed Tooltips)
        // =========================================================================

        public async Task ScanTweaksStateAsync(IEnumerable<DebloatTweakItem> tweaks)
        {
            var list = tweaks != null ? tweaks.ToList() : new List<DebloatTweakItem>();
            var computed = await Task.Run(() =>
            {
                var results = new List<Tuple<DebloatTweakItem, DebloatApplyState, string>>(list.Count);
                var telemetryTaskStates = QueryExistingTelemetryTaskStates();

                foreach (var tweak in list)
                {
                    DebloatApplyState st;
                    string tip;
                    ComputeTweakTriState(tweak, telemetryTaskStates, out st, out tip);
                    results.Add(Tuple.Create(tweak, st, tip));
                }
                return results;
            });

            // Assign on caller (UI) thread so WPF INotifyPropertyChanged updates never drop
            foreach (var item in computed)
            {
                item.Item1.ApplyState = item.Item2;
                item.Item1.StateTooltip = item.Item3;
            }
        }

        private void EvaluateTweakTriState(DebloatTweakItem tweak, Dictionary<string, bool> telemetryTaskStates)
        {
            DebloatApplyState st;
            string tip;
            ComputeTweakTriState(tweak, telemetryTaskStates, out st, out tip);
            tweak.ApplyState = st;
            tweak.StateTooltip = tip;
        }

        private void ComputeTweakTriState(DebloatTweakItem tweak, Dictionary<string, bool> telemetryTaskStates, out DebloatApplyState state, out string tooltip)
        {
            var ops = tweak.ApplyOps.Where(op => !op.IgnoreOnDetect).ToList();
            int total = ops.Count;
            int matched = 0;

            foreach (var op in ops)
            {
                if (IsRegOpCurrentlyMatched(op))
                    matched++;
            }

            // Include actual existing telemetry scheduled tasks for DisableTelemetry
            if (tweak.CustomActionId == "TelemetryTasks" && telemetryTaskStates != null && telemetryTaskStates.Count > 0)
            {
                total += telemetryTaskStates.Count;
                foreach (var kv in telemetryTaskStates)
                {
                    if (kv.Value) matched++; // kv.Value == true means task is Disabled
                }
            }

            if (total == 0)
            {
                state = DebloatApplyState.NotApplied;
                tooltip = AppLang.T("Durum: Bilinmiyor.", "Status: Unknown.");
                return;
            }

            if (matched >= total)
            {
                state = DebloatApplyState.Applied;
                tooltip = string.Format(AppLang.T(
                    "🟢 Uygulandı (Arındırıldı) — Bu ayar sisteminizde zaten devrede ({0}/{1} kural tamam). Tekrar çalıştırıldığında otomatik atlanır.",
                    "🟢 Applied — Already enabled on your system ({0}/{1} rules). Skipped automatically if run again."), matched, total);
            }
            else if (matched > 0)
            {
                state = DebloatApplyState.Partial;
                tooltip = string.Format(AppLang.T(
                    "🟡 Kısmen Uygulandı ({0}/{1} kural) — Eksik kayıtlar mevcut; 'Eksikleri Uygula' ile tamamlayabilirsiniz.",
                    "🟡 Partially Applied ({0}/{1} rules) — Click 'Apply Missing' to complete."), matched, total);
            }
            else
            {
                state = DebloatApplyState.NotApplied;
                tooltip = string.Format(AppLang.T(
                    "🔴 Uygulanmadı (Windows Varsayılanı) — Henüz uygulanmadı (0/{0}).",
                    "🔴 Not Applied (Windows Default) — Not yet applied (0/{0})."), total);
            }
        }

        private Dictionary<string, bool> QueryExistingTelemetryTaskStates()
        {
            var dict = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string ps = "-NoProfile -Command \"$ErrorActionPreference='SilentlyContinue'; " +
                    "$paths = @('\\Microsoft\\Windows\\Application Experience\\','\\Microsoft\\Windows\\Customer Experience Improvement Program\\','\\Microsoft\\Windows\\DiskDiagnostic\\','\\Microsoft\\Windows\\Autochk\\'); " +
                    "foreach($p in $paths){ Get-ScheduledTask -TaskPath $p | ForEach-Object { Write-Output ($_.TaskPath + $_.TaskName + '|' + $_.State) } }\"";
                string output = RunCommandCaptureOutput("powershell.exe", ps, 10000);
                if (!string.IsNullOrEmpty(output))
                {
                    var knownSet = new HashSet<string>(KnownTelemetryTasks, StringComparer.OrdinalIgnoreCase);
                    foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int sep = line.LastIndexOf('|');
                        if (sep <= 0) continue;
                        string fullPath = line.Substring(0, sep).Trim();
                        string state = line.Substring(sep + 1).Trim();
                        if (knownSet.Contains(fullPath))
                        {
                            dict[fullPath] = string.Equals(state, "Disabled", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }
            }
            catch { }
            return dict;
        }

        private bool ServiceExists(string serviceName)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, false))
                    return key != null;
            }
            catch { return false; }
        }

        private bool IsServiceStartMode(string serviceName, int expectedStart)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("Start");
                    return val != null && Convert.ToInt32(val) == expectedStart;
                }
            }
            catch { return false; }
        }

        private bool IsRegOpCurrentlyMatched(DebloatRegOp op)
        {
            try
            {
                using (var root = OpenHiveBase(op.Hive))
                {
                    if (root == null) return false;
                    using (var key = root.OpenSubKey(op.SubKey, false))
                    {
                        if (op.OpType == RegOpType.DeleteKey)
                            return key == null;

                        if (op.OpType == RegOpType.DeleteValue)
                            return key == null || key.GetValue(op.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) == null;

                        if (key == null) return false;
                        object raw = key.GetValue(op.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (raw == null) return false;

                        if (op.OpType == RegOpType.SetDWord)
                        {
                            if (raw is int) return (int)raw == op.DWordValue;
                            int parsed;
                            return int.TryParse(raw.ToString(), out parsed) && parsed == op.DWordValue;
                        }
                        if (op.OpType == RegOpType.SetString)
                        {
                            return string.Equals(raw.ToString(), op.StringValue ?? "", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public async Task ScanInstalledAppsAsync(List<DebloatAppItem> apps)
        {
            var computed = await Task.Run(() =>
            {
                var results = new List<Tuple<DebloatAppItem, AppInstallState, string, bool>>(apps.Count);
                var userPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var systemPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                QueryInstalledAppxSplit(userPackages, systemPackages);

                var removedHistory = LoadRemovedAppsHistory();
                bool oneDriveInstalled = IsOneDriveInstalled();
                bool edgeInstalled = IsEdgeInstalled();

                foreach (var app in apps)
                {
                    bool wasRemoved = removedHistory.Contains(app.Id);
                    AppInstallState state;
                    string tip;

                    if (app.RemovalMethod == AppRemovalMethod.OneDriveSpecial)
                    {
                        state = oneDriveInstalled ? AppInstallState.Installed : AppInstallState.NotInstalled;
                        tip = oneDriveInstalled
                            ? AppLang.T("🟢 Kurulu — OneDrive sistemde yüklü. Seçip 'Seçilenleri Kaldır' ile kaldırabilirsiniz.", "🟢 Installed — OneDrive is installed. Select to remove.")
                            : AppLang.T("🔴 Yüklü Değil — Seçip 'Seçilenleri Yeniden Yükle' veya '⬇ Yükle' ile kurabilirsiniz.", "🔴 Not Installed — Click '⬇ Install' or select to reinstall.");
                        results.Add(Tuple.Create(app, state, tip, wasRemoved));
                        continue;
                    }
                    if (app.Id == "Microsoft.Edge")
                    {
                        state = edgeInstalled ? AppInstallState.Installed : AppInstallState.NotInstalled;
                        tip = edgeInstalled
                            ? AppLang.T("🟢 Kurulu — Microsoft Edge sistemde yüklü.", "🟢 Installed — Microsoft Edge is installed.")
                            : AppLang.T("🔴 Yüklü Değil — Seçip 'Seçilenleri Yeniden Yükle' ile kurabilirsiniz.", "🔴 Not Installed — Select to reinstall.");
                        results.Add(Tuple.Create(app, state, tip, wasRemoved));
                        continue;
                    }

                    bool inUser = false;
                    bool inSystem = false;
                    if (app.PackagePatterns != null)
                    {
                        foreach (var pattern in app.PackagePatterns)
                        {
                            if (userPackages.Any(n => n.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0))
                                inUser = true;
                            if (systemPackages.Any(n => n.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0))
                                inSystem = true;
                        }
                    }

                    if (inUser)
                    {
                        state = AppInstallState.Installed;
                        tip = AppLang.T("🟢 Kurulu — Uygulama kullanıcınızda yüklü. Seçip 'Seçilenleri Kaldır' ile kaldırabilirsiniz.", "🟢 Installed — Installed for current user. Select to remove.");
                    }
                    else if (inSystem)
                    {
                        state = AppInstallState.Partial;
                        tip = AppLang.T("🟡 Kısmen Kalmış — Kullanıcınızdan kaldırılmış ancak sistem paket deposunda (AllUsers/Provisioned) kalıntı mevcut.", "🟡 Partial — Removed for user, staged/provisioned remnant remains.");
                    }
                    else
                    {
                        state = AppInstallState.NotInstalled;
                        tip = wasRemoved
                            ? AppLang.T("🔴 Kaldırıldı — CoreCare ile kaldırıldı. Seçip 'Seçilenleri Yeniden Yükle' veya '⬇ Yükle' ile geri kurabilirsiniz.", "🔴 Removed — Removed via CoreCare. Click '⬇ Install' to restore.")
                            : AppLang.T("🔴 Yüklü Değil — Sistemde bulunmuyor. Seçip 'Seçilenleri Yeniden Yükle' veya '⬇ Yükle' ile kurabilirsiniz.", "🔴 Not Installed — Click '⬇ Install' to install.");
                    }
                    results.Add(Tuple.Create(app, state, tip, wasRemoved));
                }
                return results;
            });

            // Assign on caller (UI) thread so WPF bindings always update immediately
            foreach (var item in computed)
            {
                item.Item1.WasRemovedByTool = item.Item4;
                item.Item1.InstallState = item.Item2;
                item.Item1.StateTooltip = item.Item3;
            }
        }

        private void QueryInstalledAppxSplit(HashSet<string> userPackages, HashSet<string> systemPackages)
        {
            try
            {
                string psCmd = "-NoProfile -Command \"$ErrorActionPreference='SilentlyContinue'; " +
                    "Get-AppxPackage | ForEach-Object { Write-Output ('U|' + $_.Name) }; " +
                    "Get-AppxPackage -AllUsers | ForEach-Object { Write-Output ('S|' + $_.Name) }; " +
                    "Get-AppxProvisionedPackage -Online | ForEach-Object { Write-Output ('S|' + $_.DisplayName) }\"";

                string output = RunCommandCaptureOutput("powershell.exe", psCmd, 20000);
                if (!string.IsNullOrEmpty(output))
                {
                    foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (line.Length < 3 || line[1] != '|') continue;
                        string name = line.Substring(2).Trim();
                        if (name.Length == 0) continue;
                        if (line[0] == 'U') userPackages.Add(name);
                        else if (line[0] == 'S') systemPackages.Add(name);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("WARN", "Uygulama tarama uyarısı: " + ex.Message);
            }
        }

        private bool IsOneDriveInstalled()
        {
            try
            {
                string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\OneDrive\OneDrive.exe");
                string progFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft OneDrive\OneDrive.exe");
                string progFilesX86 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft OneDrive\OneDrive.exe");
                return File.Exists(local) || File.Exists(progFiles) || File.Exists(progFilesX86);
            }
            catch { return false; }
        }

        private bool IsEdgeInstalled()
        {
            try
            {
                string p1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
                string p2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe");
                return File.Exists(p1) || File.Exists(p2);
            }
            catch { return false; }
        }

        // =========================================================================
        // 4. APPLY & UNDO SYSTEM TWEAKS
        // =========================================================================

        public async Task<DebloatExecutionResult> ApplyTweaksAsync(
            List<DebloatTweakItem> selectedTweaks,
            bool createRestorePoint,
            Action<int, string> progressCallback,
            CancellationToken token)
        {
            var result = new DebloatExecutionResult();
            if (selectedTweaks == null || selectedTweaks.Count == 0) return result;

            // Live pre-check on caller (UI) thread: SKIP any tweak that is already fully Applied (🟢)
            await ScanTweaksStateAsync(selectedTweaks);
            var toRun = new List<DebloatTweakItem>();
            foreach (var tweak in selectedTweaks)
            {
                if (tweak.ApplyState == DebloatApplyState.Applied)
                {
                    result.SkippedCount++;
                    Log("INFO", "Atlandı (zaten uygulanmış): " + tweak.Title);
                }
                else
                {
                    toRun.Add(tweak);
                }
            }

            if (toRun.Count == 0)
            {
                ReportProgress(progressCallback, 1, 1, "Seçilen tüm ayarlar zaten uygulanmış.");
                return result;
            }

            Log("INFO", string.Format("{0} yeni/eksik sistem ayarı uygulanıyor ({1} zaten uygulanmış atlandı)...", toRun.Count, result.SkippedCount));

            int totalSteps = toRun.Count + 1 + (createRestorePoint ? 1 : 0);
            int currentStep = 0;

            currentStep++;
            ReportProgress(progressCallback, currentStep, totalSteps, "Otomatik Kayıt Defteri yedeği alınıyor...");
            try
            {
                var allOps = new List<DebloatRegOp>();
                foreach (var t in toRun) allOps.AddRange(t.ApplyOps);
                string desc = string.Format("Uygulama Öncesi Yedek ({0} ayar)", toRun.Count);
                result.BackupFolderPath = await Task.Run(() => CreatePreChangeBackup(allOps, toRun.Count, desc));
                Log("INFO", "Otomatik yedek kaydedildi: " + result.BackupFolderPath);
            }
            catch (Exception ex)
            {
                Log("WARN", "Otomatik yedek uyarısı: " + ex.Message);
                result.Warnings.Add("• Yedekleme uyarısı: " + ex.Message);
            }

            if (createRestorePoint)
            {
                if (token.IsCancellationRequested) return result;
                currentStep++;
                result.RestorePointAttempted = true;
                ReportProgress(progressCallback, currentStep, totalSteps, "Sistem Geri Yükleme Noktası oluşturuluyor...");
                result.RestorePointSucceeded = await CreateDebloatRestorePointAsync();
                if (!result.RestorePointSucceeded)
                    result.Warnings.Add("• Sistem Geri Yükleme Noktası oluşturulamadı (Sistem Koruması kapalı olabilir; otomatik Kayıt Defteri yedeği yine de kaydedildi).");
            }

            await Task.Run(() =>
            {
                foreach (var tweak in toRun)
                {
                    if (token.IsCancellationRequested) break;
                    currentStep++;
                    ReportProgress(progressCallback, currentStep, totalSteps, "Uygulanıyor: " + tweak.Title);

                    try
                    {
                        string failDetail;
                        bool ok = ExecuteSingleTweakApply(tweak, token, out failDetail);
                        if (ok)
                        {
                            result.SucceededCount++;
                            if (tweak.RequiresExplorerRestart) result.RequiresExplorerRestart = true;
                            if (tweak.RequiresReboot) result.RequiresReboot = true;
                            Log("SUCCESS", "Uygulandı: " + tweak.Title);
                        }
                        else
                        {
                            result.FailedCount++;
                            string reason = string.IsNullOrEmpty(failDetail) ? "Kayıt Defteri yazma yetkisi reddedildi" : failDetail;
                            result.Warnings.Add(string.Format("• {0}: {1}", tweak.Title, reason));
                            Log("WARN", string.Format("Uygulanamadı ({0}): {1}", tweak.Title, reason));
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedCount++;
                        result.Warnings.Add(string.Format("• {0}: {1}", tweak.Title, ex.Message));
                        Log("ERROR", "Hata (" + tweak.Title + "): " + ex.Message);
                    }
                }

                // Non-destructive shell broadcast (NEVER force-kill explorer.exe so Print Screen / Lightshot / tray hooks stay intact!)
                if ((result.SucceededCount > 0 || result.RequiresExplorerRestart) && !token.IsCancellationRequested)
                {
                    ReportProgress(progressCallback, totalSteps, totalSteps, "Sistem ayarları bildiriliyor...");
                    NotifyShellSettingsChanged();
                }
            }, token);

            // Re-evaluate tri-state cleanly on caller (UI) thread
            await ScanTweaksStateAsync(selectedTweaks);

            ReportProgress(progressCallback, totalSteps, totalSteps, "İşlem tamamlandı.");
            return result;
        }

        public async Task<DebloatExecutionResult> UndoTweaksAsync(
            List<DebloatTweakItem> targetTweaks,
            Action<int, string> progressCallback,
            CancellationToken token)
        {
            var result = new DebloatExecutionResult();
            if (targetTweaks == null || targetTweaks.Count == 0) return result;

            await ScanTweaksStateAsync(targetTweaks);
            var toUndo = new List<DebloatTweakItem>();
            foreach (var tweak in targetTweaks)
            {
                if (!tweak.CanQuickUndo)
                    result.SkippedCount++;
                else
                    toUndo.Add(tweak);
            }

            if (toUndo.Count == 0)
            {
                ReportProgress(progressCallback, 1, 1, "Seçilen ayarlar zaten Windows varsayılanında.");
                return result;
            }

            Log("INFO", string.Format("{0} sistem ayarı Windows varsayılanına döndürülüyor...", toUndo.Count));
            int totalSteps = toUndo.Count;
            int currentStep = 0;

            await Task.Run(() =>
            {
                foreach (var tweak in toUndo)
                {
                    if (token.IsCancellationRequested) break;
                    currentStep++;
                    ReportProgress(progressCallback, currentStep, totalSteps, "Varsayılana döndürülüyor: " + tweak.Title);

                    try
                    {
                        string failDetail;
                        bool ok = ExecuteSingleTweakUndo(tweak, token, out failDetail);
                        if (ok)
                        {
                            result.SucceededCount++;
                            if (tweak.RequiresExplorerRestart) result.RequiresExplorerRestart = true;
                            if (tweak.RequiresReboot) result.RequiresReboot = true;
                            Log("SUCCESS", "Varsayılana döndürüldü: " + tweak.Title);
                        }
                        else
                        {
                            result.FailedCount++;
                            string reason = string.IsNullOrEmpty(failDetail) ? "Kayıt Defteri yetki hatası" : failDetail;
                            result.Warnings.Add(string.Format("• {0}: {1}", tweak.Title, reason));
                            Log("WARN", string.Format("Geri alınamadı ({0}): {1}", tweak.Title, reason));
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedCount++;
                        result.Warnings.Add(string.Format("• {0}: {1}", tweak.Title, ex.Message));
                        Log("ERROR", "Geri alma hatası (" + tweak.Title + "): " + ex.Message);
                    }
                }

                if ((result.SucceededCount > 0 || result.RequiresExplorerRestart) && !token.IsCancellationRequested)
                {
                    ReportProgress(progressCallback, totalSteps, totalSteps, "Sistem ayarları bildiriliyor...");
                    NotifyShellSettingsChanged();
                }
            }, token);

            await ScanTweaksStateAsync(targetTweaks);

            ReportProgress(progressCallback, totalSteps, totalSteps, "Geri alma tamamlandı.");
            return result;
        }

        private bool ExecuteSingleTweakApply(DebloatTweakItem tweak, CancellationToken token, out string errorDetail)
        {
            bool allOk = true;
            var errors = new List<string>();

            foreach (var op in tweak.ApplyOps)
            {
                string opErr;
                if (!ExecuteRegOp(op, out opErr) && !op.IgnoreOnDetect)
                {
                    allOk = false;
                    if (!string.IsNullOrEmpty(opErr) && !errors.Contains(opErr))
                        errors.Add(opErr);
                }
            }

            if (!string.IsNullOrEmpty(tweak.CustomActionId))
            {
                switch (tweak.CustomActionId)
                {
                    case "TelemetryTasks":
                        SetTelemetryTasksEnabled(false, token);
                        TryStopService("DiagTrack", token);
                        break;
                    case "WerService":
                        TryStopService("WerSvc", token);
                        break;
                    case "WSearchService":
                        _core.RunCommandSync("sc", "config WSearch start= disabled", token);
                        TryStopService("WSearch", token);
                        break;
                    case "AiFabricService":
                        TryStopService("WSAIFabricSvc", token);
                        break;
                    case "WidgetsStop":
                        KillExactProcesses("Widgets", "WidgetService");
                        break;
                }
            }

            errorDetail = errors.Count > 0 ? string.Join("; ", errors.ToArray()) : null;
            return allOk;
        }

        private bool ExecuteSingleTweakUndo(DebloatTweakItem tweak, CancellationToken token, out string errorDetail)
        {
            bool allOk = true;
            var errors = new List<string>();

            foreach (var op in tweak.UndoOps)
            {
                string opErr;
                if (!ExecuteRegOp(op, out opErr))
                {
                    allOk = false;
                    if (!string.IsNullOrEmpty(opErr) && !errors.Contains(opErr))
                        errors.Add(opErr);
                }
            }

            if (!string.IsNullOrEmpty(tweak.CustomActionId))
            {
                switch (tweak.CustomActionId)
                {
                    case "TelemetryTasks":
                        SetTelemetryTasksEnabled(true, token);
                        _core.RunCommandSync("sc", "config DiagTrack start= auto", token);
                        TryStartService("DiagTrack", token);
                        break;
                    case "WerService":
                        _core.RunCommandSync("sc", "config WerSvc start= demand", token);
                        break;
                    case "WSearchService":
                        _core.RunCommandSync("sc", "config WSearch start= delayed-auto", token);
                        TryStartService("WSearch", token);
                        break;
                    case "AiFabricService":
                        _core.RunCommandSync("sc", "config WSAIFabricSvc start= auto", token);
                        TryStartService("WSAIFabricSvc", token);
                        break;
                }
            }

            errorDetail = errors.Count > 0 ? string.Join("; ", errors.ToArray()) : null;
            return allOk;
        }

        private bool ExecuteRegOp(DebloatRegOp op)
        {
            string ignored;
            return ExecuteRegOp(op, out ignored);
        }

        private bool ExecuteRegOp(DebloatRegOp op, out string errorDetail)
        {
            errorDetail = null;
            try
            {
                using (var root = OpenHiveBase(op.Hive))
                {
                    if (root == null)
                    {
                        errorDetail = "Geçersiz kayıt defteri kökü: " + op.Hive;
                        return false;
                    }
                    if (op.OpType == RegOpType.DeleteKey)
                    {
                        root.DeleteSubKeyTree(op.SubKey, false);
                        return true;
                    }
                    if (op.OpType == RegOpType.DeleteValue)
                    {
                        using (var key = root.OpenSubKey(op.SubKey, true))
                        {
                            if (key != null) key.DeleteValue(op.ValueName, false);
                        }
                        return true;
                    }
                    using (var key = root.CreateSubKey(op.SubKey))
                    {
                        if (key == null)
                        {
                            errorDetail = string.Format("Anahtar açılamadı ({0}\\{1})", op.Hive, op.SubKey);
                            return false;
                        }
                        if (op.OpType == RegOpType.SetDWord)
                            key.SetValue(op.ValueName, op.DWordValue, RegistryValueKind.DWord);
                        else if (op.OpType == RegOpType.SetString)
                            key.SetValue(op.ValueName, op.StringValue ?? "", RegistryValueKind.String);
                        else if (op.OpType == RegOpType.SetBinary)
                            key.SetValue(op.ValueName, op.BinaryValue ?? new byte[0], RegistryValueKind.Binary);
                        return true;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                errorDetail = string.Format("Windows koruması / erişim engellendi ({0}\\{1})", op.Hive, op.SubKey);
                return false;
            }
            catch (System.Security.SecurityException)
            {
                errorDetail = string.Format("Güvenlik izni reddedildi ({0}\\{1})", op.Hive, op.SubKey);
                return false;
            }
            catch (Exception ex)
            {
                errorDetail = string.Format("{0} ({1}\\{2})", ex.Message, op.Hive, op.SubKey);
                return false;
            }
        }

        private RegistryKey OpenHiveBase(string hive)
        {
            switch ((hive ?? "").ToUpperInvariant())
            {
                case "HKCU": return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
                case "HKLM": return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                case "HKCR": return RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Registry64);
                case "HKU": return RegistryKey.OpenBaseKey(RegistryHive.Users, RegistryView.Registry64);
                default: return null;
            }
        }

        private static string GetFullHiveName(string hive)
        {
            switch ((hive ?? "").ToUpperInvariant())
            {
                case "HKCU": return "HKEY_CURRENT_USER";
                case "HKLM": return "HKEY_LOCAL_MACHINE";
                case "HKCR": return "HKEY_CLASSES_ROOT";
                case "HKU": return "HKEY_USERS";
                default: return "HKEY_CURRENT_USER";
            }
        }

        // =========================================================================
        // 5. APP REMOVAL & REINSTALLATION
        // =========================================================================

        public async Task<DebloatExecutionResult> RemoveAppsAsync(
            List<DebloatAppItem> selectedApps,
            bool createRestorePoint,
            Action<int, string> progressCallback,
            CancellationToken token)
        {
            var result = new DebloatExecutionResult();
            if (selectedApps == null || selectedApps.Count == 0) return result;

            var toRemove = new List<DebloatAppItem>();
            foreach (var app in selectedApps)
            {
                if (!app.IsInstalled) result.SkippedCount++;
                else toRemove.Add(app);
            }
            if (toRemove.Count == 0)
            {
                ReportProgress(progressCallback, 1, 1, "Seçilen uygulamalar zaten kaldırılmış.");
                return result;
            }

            Log("INFO", string.Format("{0} uygulama kaldırılıyor...", toRemove.Count));
            int totalSteps = toRemove.Count + (createRestorePoint ? 1 : 0);
            int currentStep = 0;

            if (createRestorePoint)
            {
                currentStep++;
                result.RestorePointAttempted = true;
                ReportProgress(progressCallback, currentStep, totalSteps, "Sistem Geri Yükleme Noktası oluşturuluyor...");
                result.RestorePointSucceeded = await CreateDebloatRestorePointAsync();
                if (!result.RestorePointSucceeded)
                    result.Warnings.Add("• Sistem Geri Yükleme Noktası oluşturulamadı.");
            }

            var removedHistory = LoadRemovedAppsHistory();

            foreach (var app in toRemove)
            {
                if (token.IsCancellationRequested) break;
                currentStep++;
                app.IsBusy = true;
                ReportProgress(progressCallback, currentStep, totalSteps, "Kaldırılıyor: " + app.FriendlyName);

                try
                {
                    var currentApp = app;
                    bool removed = await Task.Run(() => RemoveSingleAppSync(currentApp, token), token);
                    if (removed)
                    {
                        result.SucceededCount++;
                        app.InstallState = AppInstallState.NotInstalled;
                        app.WasRemovedByTool = true;
                        removedHistory.Add(app.Id);
                        Log("SUCCESS", "Uygulama kaldırıldı: " + app.FriendlyName);
                    }
                    else
                    {
                        result.FailedCount++;
                        result.Warnings.Add(string.Format("• {0}: Kaldırılamadı (paket sistem korumalı veya kullanımda olabilir)", app.FriendlyName));
                        Log("WARN", "Uygulama kaldırılamadı: " + app.FriendlyName);
                    }
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    result.Warnings.Add(string.Format("• {0}: {1}", app.FriendlyName, ex.Message));
                }
                finally
                {
                    app.IsBusy = false;
                }
            }

            await Task.Run(() => SaveRemovedAppsHistory(removedHistory));

            ReportProgress(progressCallback, totalSteps, totalSteps, "Tamamlandı.");
            return result;
        }

        public async Task<DebloatExecutionResult> ReinstallAppsBatchAsync(
            List<DebloatAppItem> selectedApps,
            Action<int, string> progressCallback,
            CancellationToken token)
        {
            var result = new DebloatExecutionResult();
            if (selectedApps == null || selectedApps.Count == 0) return result;

            var toInstall = new List<DebloatAppItem>();
            foreach (var app in selectedApps)
            {
                if (app.InstallState == AppInstallState.Installed) result.SkippedCount++;
                else toInstall.Add(app);
            }
            if (toInstall.Count == 0)
            {
                ReportProgress(progressCallback, 1, 1, "Seçilen uygulamalar zaten kurulu.");
                return result;
            }

            Log("INFO", string.Format("{0} uygulama toplu yeniden yükleniyor...", toInstall.Count));
            int totalSteps = toInstall.Count;
            int currentStep = 0;

            foreach (var app in toInstall)
            {
                if (token.IsCancellationRequested) break;
                currentStep++;
                ReportProgress(progressCallback, currentStep, totalSteps, "Yükleniyor: " + app.FriendlyName);

                try
                {
                    var outcome = await ReinstallAppAsync(app, token);
                    if (outcome.Item1)
                    {
                        result.SucceededCount++;
                        Log("SUCCESS", "Yeniden yüklendi: " + app.FriendlyName);
                    }
                    else
                    {
                        result.FailedCount++;
                        result.Warnings.Add(string.Format("• {0}: {1}", app.FriendlyName, outcome.Item2));
                        Log("WARN", "Yeniden yüklenemedi (" + app.FriendlyName + "): " + outcome.Item2);
                    }
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    result.Warnings.Add(string.Format("• {0}: {1}", app.FriendlyName, ex.Message));
                }
            }

            ReportProgress(progressCallback, totalSteps, totalSteps, "Yeniden yükleme tamamlandı.");
            return result;
        }

        private bool RemoveSingleAppSync(DebloatAppItem app, CancellationToken token)
        {
            if (app.RemovalMethod == AppRemovalMethod.OneDriveSpecial)
            {
                KillExactProcesses("OneDrive", "OneDriveStandaloneUpdater");
                int wc = _core.RunCommandSync("winget", "uninstall --id Microsoft.OneDrive --accept-source-agreements --disable-interactivity", token);
                if (IsOneDriveInstalled())
                {
                    string sysWow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SysWOW64\OneDriveSetup.exe");
                    string sys32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\OneDriveSetup.exe");
                    if (File.Exists(sysWow)) _core.RunCommandSync(sysWow, "/uninstall", token);
                    else if (File.Exists(sys32)) _core.RunCommandSync(sys32, "/uninstall", token);
                }
                return !IsOneDriveInstalled() || wc == 0;
            }

            if (app.RemovalMethod == AppRemovalMethod.Winget)
            {
                string wid = !string.IsNullOrEmpty(app.WingetUninstallId) ? app.WingetUninstallId : app.Id;
                return _core.RunCommandSync("winget", string.Format("uninstall --id \"{0}\" --accept-source-agreements --disable-interactivity", wid), token) == 0;
            }

            if (app.Id == "MicrosoftWindows.Client.WebExperience")
                KillExactProcesses("Widgets", "WidgetService");

            bool anyOk = false;
            if (app.PackagePatterns != null)
            {
                foreach (var pattern in app.PackagePatterns)
                {
                    if (RemoveAppxPackageByPattern(pattern, token))
                        anyOk = true;
                }
            }
            if (!string.IsNullOrEmpty(app.WingetUninstallId))
            {
                if (_core.RunCommandSync("winget", string.Format("uninstall --id \"{0}\" --accept-source-agreements --disable-interactivity", app.WingetUninstallId), token) == 0)
                    anyOk = true;
            }
            return anyOk;
        }

        private bool RemoveAppxPackageByPattern(string pattern, CancellationToken token)
        {
            string safe = pattern.Replace("'", "''");
            string script =
                "$ErrorActionPreference='SilentlyContinue'; $p='*" + safe + "*'; " +
                "Get-AppxPackage -AllUsers -Name $p | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName -AllUsers -ErrorAction SilentlyContinue }; " +
                "Get-AppxPackage -Name $p | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName -ErrorAction SilentlyContinue }; " +
                "Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like $p -or $_.PackageName -like $p } | ForEach-Object { Remove-AppxProvisionedPackage -Online -AllUsers -PackageName $_.PackageName -ErrorAction SilentlyContinue }; " +
                "$rem = @(Get-AppxPackage -Name $p); if ($rem.Count -eq 0) { exit 0 } else { exit 1 }";
            return _core.RunCommandSync("powershell.exe", "-NoProfile -Command \"" + script + "\"", token) == 0;
        }

        public async Task<Tuple<bool, string>> ReinstallAppAsync(DebloatAppItem app, CancellationToken token)
        {
            if (app == null) return Tuple.Create(false, "Geçersiz uygulama.");
            app.IsBusy = true;
            Log("INFO", "Uygulama yeniden yükleniyor: " + app.FriendlyName);

            try
            {
                return await Task.Run(() =>
                {
                    if (app.RemovalMethod == AppRemovalMethod.OneDriveSpecial)
                    {
                        int wc = _core.RunCommandSync("winget", "install --id Microsoft.OneDrive --accept-package-agreements --accept-source-agreements --silent", token);
                        if (wc != 0 && !IsOneDriveInstalled())
                        {
                            string sysWow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SysWOW64\OneDriveSetup.exe");
                            string sys32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\OneDriveSetup.exe");
                            if (File.Exists(sysWow)) _core.RunCommandSync(sysWow, "", token);
                            else if (File.Exists(sys32)) _core.RunCommandSync(sys32, "", token);
                        }
                        if (IsOneDriveInstalled() || wc == 0)
                        {
                            MarkAppReinstalled(app);
                            return Tuple.Create(true, AppLang.T("OneDrive başarıyla yeniden yüklendi.", "OneDrive reinstalled successfully."));
                        }
                        return Tuple.Create(false, AppLang.T("OneDrive otomatik kurulamadı.", "Could not reinstall OneDrive automatically."));
                    }

                    if (app.RemovalMethod == AppRemovalMethod.Appx && app.PackagePatterns != null)
                    {
                        foreach (var pattern in app.PackagePatterns)
                        {
                            if (TryReregisterAppxLocal(pattern, token))
                            {
                                MarkAppReinstalled(app);
                                return Tuple.Create(true, app.FriendlyName + AppLang.T(" yerel Windows paketlerinden anında geri yüklendi.", " restored from local Windows packages."));
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(app.ReinstallWingetId))
                    {
                        string sourceArg = !string.IsNullOrEmpty(app.ReinstallSource) ? (" --source " + app.ReinstallSource) : "";
                        string args = string.Format("install --id \"{0}\"{1} --accept-package-agreements --accept-source-agreements --disable-interactivity",
                            app.ReinstallWingetId, sourceArg);

                        if (_core.RunCommandSync("winget", args, token) == 0)
                        {
                            MarkAppReinstalled(app);
                            return Tuple.Create(true, app.FriendlyName + AppLang.T(" WinGet / Microsoft Store üzerinden yeniden yüklendi.", " reinstalled via WinGet / Microsoft Store."));
                        }
                    }

                    return Tuple.Create(false,
                        string.IsNullOrEmpty(app.StoreProductId)
                            ? (app.FriendlyName + AppLang.T(" otomatik yeniden yüklenemedi.", " could not be reinstalled automatically."))
                            : (app.FriendlyName + AppLang.T(" WinGet ile kurulamadı; doğrudan Microsoft Store sayfasından tek tıkla yükleyebilirsiniz.", " could not be installed via WinGet; you can install it from the Microsoft Store page.")));
                }, token);
            }
            finally
            {
                app.IsBusy = false;
            }
        }

        private void MarkAppReinstalled(DebloatAppItem app)
        {
            app.InstallState = AppInstallState.Installed;
            app.WasRemovedByTool = false;
            var history = LoadRemovedAppsHistory();
            if (history.Remove(app.Id))
                SaveRemovedAppsHistory(history);
        }

        private bool TryReregisterAppxLocal(string pattern, CancellationToken token)
        {
            string safe = pattern.Replace("'", "''");
            string script =
                "$ErrorActionPreference='SilentlyContinue'; $p='*" + safe + "*'; " +
                "$pkgs = @(Get-AppxPackage -AllUsers -Name $p); if ($pkgs.Count -eq 0) { exit 2 } " +
                "foreach ($pkg in $pkgs) { $m = Join-Path $pkg.InstallLocation 'AppXManifest.xml'; if (Test-Path $m) { Add-AppxPackage -DisableDevelopmentMode -Register $m -ErrorAction SilentlyContinue } } " +
                "$check = @(Get-AppxPackage -Name $p); if ($check.Count -gt 0) { exit 0 } else { exit 1 }";
            return _core.RunCommandSync("powershell.exe", "-NoProfile -Command \"" + script + "\"", token) == 0;
        }

        public void OpenInMicrosoftStore(string storeProductId)
        {
            if (string.IsNullOrWhiteSpace(storeProductId)) return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "ms-windows-store://pdp/?productid=" + storeProductId, UseShellExecute = true });
            }
            catch { }
        }

        // =========================================================================
        // 6. RESTORE POINT, BACKUP & RESTORE
        // =========================================================================

        public async Task<bool> CreateDebloatRestorePointAsync()
        {
            return await Task.Run(() =>
            {
                Log("INFO", "Sistem Geri Yükleme Noktası oluşturuluyor...");
                try
                {
                    string psCmd = "-NoProfile -Command \"" +
                        "Enable-ComputerRestore -Drive ($env:SystemDrive + '\\') -ErrorAction SilentlyContinue; " +
                        "Checkpoint-Computer -Description 'CoreCare_Debloat_Backup' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\"";
                    int res = _core.RunCommandSync("powershell.exe", psCmd);
                    if (res == 0)
                    {
                        Log("SUCCESS", "Sistem Geri Yükleme Noktası oluşturuldu.");
                        return true;
                    }
                    Log("WARN", "Sistem Geri Yükleme Noktası oluşturulamadı.");
                    return false;
                }
                catch (Exception ex)
                {
                    Log("ERROR", "Geri yükleme noktası hatası: " + ex.Message);
                    return false;
                }
            });
        }

        public void OpenWindowsSystemRestoreWizard()
        {
            try { Process.Start(new ProcessStartInfo { FileName = "rstrui.exe", UseShellExecute = true }); }
            catch { }
        }

        private string CreatePreChangeBackup(List<DebloatRegOp> plannedOps, int itemCount, string description)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string folder = Path.Combine(BackupRootDirectory, "Backup_" + stamp);
            Directory.CreateDirectory(folder);

            string regPath = Path.Combine(folder, "backup.reg");
            string metaPath = Path.Combine(folder, "meta.xml");

            var sb = new StringBuilder();
            sb.AppendLine("Windows Registry Editor Version 5.00");
            sb.AppendLine("; CoreCare Windows Arindirma Otomatik Yedek");
            sb.AppendLine("; Tarih: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            var grouped = new Dictionary<string, List<DebloatRegOp>>(StringComparer.OrdinalIgnoreCase);
            foreach (var op in plannedOps)
            {
                string keyId = op.Hive + "|" + op.SubKey;
                List<DebloatRegOp> bucket;
                if (!grouped.TryGetValue(keyId, out bucket))
                {
                    bucket = new List<DebloatRegOp>();
                    grouped[keyId] = bucket;
                }
                if (op.OpType == RegOpType.DeleteKey ||
                    !bucket.Any(b => b.OpType != RegOpType.DeleteKey && string.Equals(b.ValueName ?? "", op.ValueName ?? "", StringComparison.OrdinalIgnoreCase)))
                {
                    bucket.Add(op);
                }
            }

            foreach (var kv in grouped)
            {
                string[] parts = kv.Key.Split(new[] { '|' }, 2);
                string hive = parts[0];
                string subKey = parts[1];
                try
                {
                    using (var root = OpenHiveBase(hive))
                    {
                        if (root == null) continue;
                        using (var key = root.OpenSubKey(subKey, false))
                        {
                            sb.AppendLine(string.Format("[{0}\\{1}]", GetFullHiveName(hive), subKey));
                            bool hasDeleteKey = kv.Value.Any(o => o.OpType == RegOpType.DeleteKey);
                            if (hasDeleteKey && key != null)
                            {
                                foreach (var existingValName in key.GetValueNames())
                                {
                                    AppendRegValueLine(sb, key, existingValName);
                                }
                            }
                            foreach (var op in kv.Value)
                            {
                                if (op.OpType == RegOpType.DeleteKey) continue;
                                string valName = op.ValueName ?? "";
                                string formattedName = string.IsNullOrEmpty(valName) ? "@" : ("\"" + EscapeRegString(valName) + "\"");

                                if (key == null) { sb.AppendLine(formattedName + "=-"); continue; }
                                object raw = key.GetValue(valName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                                if (raw == null) { sb.AppendLine(formattedName + "=-"); continue; }

                                AppendRegValueLine(sb, key, valName);
                            }
                            sb.AppendLine();
                        }
                    }
                }
                catch { }
            }

            File.WriteAllText(regPath, sb.ToString(), Encoding.Unicode);

            var meta = new XDocument(
                new XElement("DebloatBackup",
                    new XAttribute("Id", "Backup_" + stamp),
                    new XAttribute("CreatedAt", DateTime.Now.ToString("o")),
                    new XAttribute("ItemCount", itemCount),
                    new XElement("Description", description),
                    new XElement("Services",
                        new XElement("Service", new XAttribute("Name", "WSearch"), new XAttribute("Start", ReadServiceStart("WSearch"))),
                        new XElement("Service", new XAttribute("Name", "DiagTrack"), new XAttribute("Start", ReadServiceStart("DiagTrack"))),
                        new XElement("Service", new XAttribute("Name", "WerSvc"), new XAttribute("Start", ReadServiceStart("WerSvc"))),
                        new XElement("Service", new XAttribute("Name", "WSAIFabricSvc"), new XAttribute("Start", ReadServiceStart("WSAIFabricSvc")))
                    )
                )
            );
            meta.Save(metaPath);
            return folder;
        }

        private int ReadServiceStart(string serviceName)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, false))
                {
                    if (key == null) return -1;
                    object val = key.GetValue("Start");
                    return val != null ? Convert.ToInt32(val) : -1;
                }
            }
            catch { return -1; }
        }

        private static void AppendRegValueLine(StringBuilder sb, RegistryKey key, string valName)
        {
            object raw = key.GetValue(valName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return;
            string formattedName = string.IsNullOrEmpty(valName) ? "@" : ("\"" + EscapeRegString(valName) + "\"");
            RegistryValueKind kind = key.GetValueKind(valName);

            if (kind == RegistryValueKind.DWord)
            {
                sb.AppendLine(string.Format("{0}=dword:{1:x8}", formattedName, unchecked((uint)Convert.ToInt32(raw))));
            }
            else if (kind == RegistryValueKind.String)
            {
                sb.AppendLine(string.Format("{0}=\"{1}\"", formattedName, EscapeRegString(raw.ToString())));
            }
            else if (kind == RegistryValueKind.Binary && raw is byte[])
            {
                sb.AppendLine(string.Format("{0}=hex:{1}", formattedName, FormatRegHexBytes((byte[])raw)));
            }
            else if (kind == RegistryValueKind.ExpandString)
            {
                byte[] bytes = Encoding.Unicode.GetBytes((raw.ToString() ?? "") + "\0");
                sb.AppendLine(string.Format("{0}=hex(2):{1}", formattedName, FormatRegHexBytes(bytes)));
            }
            else if (kind == RegistryValueKind.QWord)
            {
                byte[] bytes = BitConverter.GetBytes(Convert.ToInt64(raw));
                sb.AppendLine(string.Format("{0}=hex(b):{1}", formattedName, FormatRegHexBytes(bytes)));
            }
            else if (kind == RegistryValueKind.MultiString && raw is string[])
            {
                string joined = string.Join("\0", (string[])raw) + "\0\0";
                byte[] bytes = Encoding.Unicode.GetBytes(joined);
                sb.AppendLine(string.Format("{0}=hex(7):{1}", formattedName, FormatRegHexBytes(bytes)));
            }
        }

        private static string FormatRegHexBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            return string.Join(",", bytes.Select(b => b.ToString("x2")).ToArray());
        }

        private static string EscapeRegString(string input)
        {
            return string.IsNullOrEmpty(input) ? "" : input.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        public List<DebloatBackupRecord> ListBackups()
        {
            var result = new List<DebloatBackupRecord>();
            try
            {
                if (!Directory.Exists(BackupRootDirectory)) return result;
                foreach (var dir in Directory.GetDirectories(BackupRootDirectory, "Backup_*"))
                {
                    string regFile = Path.Combine(dir, "backup.reg");
                    string metaFile = Path.Combine(dir, "meta.xml");
                    if (!File.Exists(regFile)) continue;

                    var rec = new DebloatBackupRecord
                    {
                        BackupId = Path.GetFileName(dir),
                        FolderPath = dir,
                        RegFilePath = regFile,
                        MetaFilePath = metaFile,
                        CreatedAt = Directory.GetCreationTime(dir),
                        Description = "Otomatik Kayıt Defteri Yedeği"
                    };

                    if (File.Exists(metaFile))
                    {
                        try
                        {
                            var root = XDocument.Load(metaFile).Root;
                            if (root != null)
                            {
                                DateTime dt;
                                if (root.Attribute("CreatedAt") != null && DateTime.TryParse(root.Attribute("CreatedAt").Value, out dt))
                                    rec.CreatedAt = dt;
                                int cnt;
                                if (root.Attribute("ItemCount") != null && int.TryParse(root.Attribute("ItemCount").Value, out cnt))
                                    rec.ItemCount = cnt;
                                if (root.Element("Description") != null && !string.IsNullOrWhiteSpace(root.Element("Description").Value))
                                    rec.Description = root.Element("Description").Value;
                            }
                        }
                        catch { }
                    }
                    result.Add(rec);
                }
                result.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
            }
            catch { }
            return result;
        }

        public async Task<bool> RestoreBackupAsync(DebloatBackupRecord backup, CancellationToken token)
        {
            if (backup == null || !File.Exists(backup.RegFilePath)) return false;
            Log("INFO", "Yedek geri yükleniyor: " + backup.BackupId);
            return await Task.Run(() =>
            {
                try
                {
                    int code = _core.RunCommandSync("reg.exe", string.Format("import \"{0}\"", backup.RegFilePath), token);
                    if (File.Exists(backup.MetaFilePath))
                    {
                        try
                        {
                            var doc = XDocument.Load(backup.MetaFilePath);
                            foreach (var svc in doc.Descendants("Service"))
                            {
                                string name = svc.Attribute("Name") != null ? svc.Attribute("Name").Value : "";
                                int start;
                                if (string.IsNullOrEmpty(name) || svc.Attribute("Start") == null || !int.TryParse(svc.Attribute("Start").Value, out start) || start < 0)
                                    continue;
                                if (ServiceExists(name))
                                {
                                    ExecuteRegOp(DebloatRegOp.SetDWord("HKLM", @"SYSTEM\CurrentControlSet\Services\" + name, "Start", start));
                                    if (start == 2) TryStartService(name, token);
                                }
                            }
                        }
                        catch { }
                    }
                    if (IsServiceStartMode("DiagTrack", 2))
                        SetTelemetryTasksEnabled(true, token);

                    NotifyShellSettingsChanged();
                    return code == 0;
                }
                catch { return false; }
            }, token);
        }

        // =========================================================================
        // 7. HELPERS
        // =========================================================================

        private void SetTelemetryTasksEnabled(bool enable, CancellationToken token)
        {
            string flag = enable ? "/ENABLE" : "/DISABLE";
            var existing = QueryExistingTelemetryTaskStates();
            foreach (var kv in existing)
            {
                if (token.IsCancellationRequested) break;
                _core.RunCommandSync("schtasks.exe", string.Format("/Change /TN \"{0}\" {1}", kv.Key, flag), token);
            }
        }

        private void TryStopService(string serviceName, CancellationToken token)
        {
            try
            {
                using (var sc = new ServiceController(serviceName))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                    }
                }
            }
            catch { _core.RunCommandSync("net", "stop " + serviceName, token); }
        }

        private void TryStartService(string serviceName, CancellationToken token)
        {
            try
            {
                using (var sc = new ServiceController(serviceName))
                {
                    if (sc.Status != ServiceControllerStatus.Running && sc.Status != ServiceControllerStatus.StartPending)
                    {
                        sc.Start();
                        sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(5));
                    }
                }
            }
            catch { _core.RunCommandSync("net", "start " + serviceName, token); }
        }

        private void KillExactProcesses(params string[] exactNames)
        {
            if (exactNames == null || exactNames.Length == 0) return;
            foreach (var name in exactNames)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                try
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try { p.Kill(); }
                        catch { }
                        finally
                        {
                            try { p.Dispose(); } catch { }
                        }
                    }
                }
                catch { }
            }
        }

        public void NotifyShellSettingsChanged()
        {
            try
            {
                UIntPtr res;
                // WM_SETTINGCHANGE = 0x001A, SMTO_ABORTIFHUNG = 0x0002
                SendMessageTimeout((IntPtr)0xffff, 0x001A, UIntPtr.Zero, "Policy", 0x0002, 1500, out res);
                SendMessageTimeout((IntPtr)0xffff, 0x001A, UIntPtr.Zero, "Environment", 0x0002, 1500, out res);
                SendMessageTimeout((IntPtr)0xffff, 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 1500, out res);
            }
            catch { }
        }

        public void RestartExplorerSafely()
        {
            try
            {
                _core.RunCommandSync("taskkill", "/f /im explorer.exe");
                Thread.Sleep(450);
            }
            catch { }
            finally
            {
                if (Process.GetProcessesByName("explorer").Length == 0)
                {
                    try { Process.Start("explorer.exe"); } catch { }
                }
            }
        }

        private HashSet<string> LoadRemovedAppsHistory()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(RemovedAppsHistoryPath))
                {
                    var doc = XDocument.Load(RemovedAppsHistoryPath);
                    foreach (var el in doc.Descendants("App"))
                    {
                        var idAttr = el.Attribute("Id");
                        if (idAttr != null && !string.IsNullOrWhiteSpace(idAttr.Value))
                            set.Add(idAttr.Value);
                    }
                }
            }
            catch { }
            return set;
        }

        private void SaveRemovedAppsHistory(HashSet<string> ids)
        {
            try
            {
                if (!Directory.Exists(BackupRootDirectory))
                    Directory.CreateDirectory(BackupRootDirectory);
                new XDocument(new XElement("RemovedApps", ids.Select(id => new XElement("App", new XAttribute("Id", id))))).Save(RemovedAppsHistoryPath);
            }
            catch { }
        }

        private string RunCommandCaptureOutput(string fileName, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    var sb = new StringBuilder();
                    var sbLock = new object();
                    p.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data != null)
                        {
                            lock (sbLock) { sb.AppendLine(e.Data); }
                        }
                    };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (p.WaitForExit(timeoutMs))
                    {
                        // Parameterless WaitForExit ensures async stdout/stderr callbacks finish draining
                        p.WaitForExit();
                    }
                    else
                    {
                        try { p.Kill(); } catch { }
                    }
                    lock (sbLock) { return sb.ToString(); }
                }
            }
            catch { return ""; }
        }

        private static void ReportProgress(Action<int, string> cb, int step, int total, string message)
        {
            if (cb != null)
                cb(total > 0 ? Math.Min(100, (int)((double)step / total * 100)) : 100, message);
        }
    }
}
