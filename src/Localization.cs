using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LuckyStrikeCleanUp
{
    public static class AppLang
    {
        private static bool _isEnglish = false;
        private static bool _soundEnabled = true;
        private static bool _loaded = false;

        public static event Action LanguageChanged;

        public static bool IsEnglish
        {
            get
            {
                if (!_loaded) Load();
                return _isEnglish;
            }
        }

        public static bool SoundEnabled
        {
            get
            {
                if (!_loaded) Load();
                return _soundEnabled;
            }
        }

        public static string CurrentCode
        {
            get { return IsEnglish ? "EN" : "TR"; }
        }

        public static string SettingsFilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CoreCare",
                    "settings.ini");
            }
        }

        public static string T(string tr, string en)
        {
            return IsEnglish ? en : tr;
        }

        public static void Load()
        {
            _loaded = true;
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path))
                {
                    AppSound.IsMuted = !_soundEnabled;
                    return;
                }
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line.Substring("Language=".Length).Trim();
                        _isEnglish = string.Equals(val, "en", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (line.StartsWith("SoundEnabled=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line.Substring("SoundEnabled=".Length).Trim();
                        _soundEnabled = !string.Equals(val, "false", StringComparison.OrdinalIgnoreCase) &&
                                        !string.Equals(val, "0", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            AppSound.IsMuted = !_soundEnabled;
        }

        public static void SetLanguage(bool english)
        {
            _loaded = true;
            if (_isEnglish == english && File.Exists(SettingsFilePath))
                return;

            _isEnglish = english;
            Save();

            if (LanguageChanged != null)
                LanguageChanged();
        }

        public static void ToggleLanguage()
        {
            SetLanguage(!IsEnglish);
        }

        public static void SetSoundEnabled(bool enabled)
        {
            if (!_loaded) Load();
            _soundEnabled = enabled;
            AppSound.IsMuted = !enabled;
            Save();
        }

        public static void ToggleSound()
        {
            SetSoundEnabled(!SoundEnabled);
        }

        private static void Save()
        {
            try
            {
                string path = SettingsFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("# CoreCare User Settings");
                sb.AppendLine("Language=" + (_isEnglish ? "en" : "tr"));
                sb.AppendLine("SoundEnabled=" + (_soundEnabled ? "true" : "false"));
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static string GetDebloatCategoryTitle(DebloatCategory cat)
        {
            switch (cat)
            {
                case DebloatCategory.PrivacyTelemetry: return T("Gizlilik ve Telemetri", "Privacy & Telemetry");
                case DebloatCategory.AiFeatures: return T("Yapay Zeka (AI)", "AI Features");
                case DebloatCategory.SearchStart: return T("Başlat ve Arama", "Start & Search");
                case DebloatCategory.TaskbarExplorer: return T("Görev Çubuğu ve Gezgin", "Taskbar & Explorer");
                case DebloatCategory.GamingPerformance: return T("Oyun ve Performans", "Gaming & Performance");
                case DebloatCategory.UpdateSystem: return T("Güncelleme ve Sistem", "Updates & System");
                default: return cat.ToString();
            }
        }

        private static readonly Dictionary<string, string[]> DebloatTweakEn = BuildDebloatEnMap();

        private static Dictionary<string, string[]> BuildDebloatEnMap()
        {
            var m = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            m["DisableTelemetry"] = new[] { "Disable Windows Telemetry & Diagnostics", "Disables diagnostic data, advertising ID, DiagTrack service, and active telemetry tasks." };
            m["DisableSuggestions"] = new[] { "Disable Windows Ads, Tips & Auto-Installed Apps", "Stops silent installation of sponsored apps/games and OS tips suggestions." };
            m["DisableLockscreenTips"] = new[] { "Disable Lock Screen Spotlight Tips", "Removes fun facts, tips, and promotional text overlays on the lock screen." };
            m["DisableSettings365Ads"] = new[] { "Hide Microsoft 365 Ads in Settings Home", "Hides Microsoft account and subscription promos on the Windows Settings home page." };
            m["DisableEdgeAdsTelemetry"] = new[] { "Disable Microsoft Edge News, Ads & Telemetry", "Disables Edge new-tab MSN news feed, shopping assistant, rewards, and telemetry." };
            m["DisableLocationServices"] = new[] { "Disable Windows Location Services", "Blocks apps from accessing device location via system policy." };
            m["DisableFindMyDevice"] = new[] { "Disable 'Find My Device' Location Reporting", "Stops periodic device location reporting to your Microsoft account." };
            m["DisableCopilotPolicy"] = new[] { "Disable Windows Copilot Policy", "Disables Windows Copilot integration on the taskbar and system-wide via policy." };
            m["DisableRecall"] = new[] { "Disable Windows Recall (AI Snapshots)", "Disables AI Recall background screen capture and data analysis via policy." };
            m["DisableClickToDo"] = new[] { "Disable Click to Do (AI Screen Overlay)", "Disables the AI Click to Do text & image screen analysis overlay." };
            m["DisableAISvcAutoStart"] = new[] { "Set Windows AI Service (WSAIFabricSvc) to Manual", "Prevents the AI Fabric background service from auto-starting on boot." };
            m["DisableEdgeAI"] = new[] { "Disable Microsoft Edge AI & Sidebar", "Disables Edge sidebar, page AI context, and AI writing suggestions." };
            m["DisablePaintAI"] = new[] { "Disable Paint AI Tools", "Disables Cocreator, generative image creation, and AI erase tools in Paint." };
            m["DisableNotepadAI"] = new[] { "Disable Notepad AI Features", "Disables AI rewrite and summarization features inside Windows Notepad." };
            m["DisableChromeAI"] = new[] { "Disable Google Chrome Built-in AI Features", "Disables Chrome Gemini, AI history/tab search, and writing help policies." };
            m["DisableBingWebSearch"] = new[] { "Disable Online Search Suggestions (Local Search Active)", "Disables Web/Bing, Store, Microsoft & Work/School cloud search while keeping local search & history active." };
            m["DisableDeviceSearchHistory"] = new[] { "Disable Device Search History", "Stops Windows from storing local search history on this device." };
            m["DisableStartRecommended"] = new[] { "Hide Start Menu 'Recommended' Section", "Hides the recommended files and apps feed in the Windows 11 Start menu." };
            m["DisableStartPhoneLink"] = new[] { "Hide Start Menu Phone Link Side Panel", "Disables the mobile device companion sidebar in the Start menu." };
            m["DisableStartAppTracking"] = new[] { "Disable Start Menu App Launch Tracking", "Stops Windows from tracking your most-used apps in the Start menu." };
            m["DisableWindowsSearchService"] = new[] { "Disable Windows Search Indexing Service (WSearch)", "Stops background file indexing to save CPU/disk (indexing status becomes 'Not running')." };
            m["DisableWidgetsPolicy"] = new[] { "Hide Taskbar Widgets (News & Interests)", "Hides the taskbar Widgets button safely without breaking UCPD or packages." };
            m["EnableEndTask"] = new[] { "Add 'End Task' to Taskbar Right-Click", "Allows force-closing frozen apps directly from the taskbar context menu." };
            m["ShowKnownFileExt"] = new[] { "Show Known File Extensions (.exe, .pdf, etc.)", "Displays full file extensions in File Explorer for better security." };
            m["RevertContextMenu"] = new[] { "Use Classic Windows 10 Right-Click Menu", "Opens the full classic context menu immediately without 'Show more options'." };
            m["TaskbarAlignLeft"] = new[] { "Align Taskbar to the Left", "Moves Windows 11 taskbar icons from center to classic left alignment." };
            m["HideSearchTaskbar"] = new[] { "Hide Taskbar Search Box", "Hides the search bar on the taskbar (Win key search remains fully functional)." };
            m["HideTaskviewTaskbar"] = new[] { "Hide Task View Button on Taskbar", "Hides the virtual desktop / Task View button (Win+Tab remains active)." };
            m["ExplorerToThisPC"] = new[] { "Open File Explorer to 'This PC'", "Opens drives directly instead of Home / Quick Access when launching Explorer." };
            m["DisableExplorerRecentTracking"] = new[] { "Disable Recent & Frequent File Tracking", "Stops File Explorer Quick Access from recording recent files and frequent folders." };
            m["HideExplorerHome"] = new[] { "Hide 'Home' from File Explorer Sidebar", "Hides the Home entry in the File Explorer navigation pane." };
            m["HideExplorerGallery"] = new[] { "Hide 'Gallery' from File Explorer Sidebar", "Hides the Gallery entry in the File Explorer navigation pane." };
            m["HideExplorerOneDrive"] = new[] { "Hide 'OneDrive' from File Explorer Sidebar", "Hides the OneDrive shortcut in Explorer navigation without uninstalling OneDrive." };
            m["DisableGameDVR"] = new[] { "Disable Xbox Game DVR Background Recording", "Disables background game video capture (Win+Alt+R / DVR) to protect FPS." };
            m["DisableGameBarControllerButton"] = new[] { "Disable Controller Button Opening Game Bar", "Prevents the gamepad guide button from launching Xbox Game Bar." };
            m["DisableMouseAcceleration"] = new[] { "Disable Mouse Acceleration (Enhance Pointer Precision)", "Disables Windows pointer acceleration for consistent 1:1 mouse aim." };
            m["DisableStickyKeys"] = new[] { "Disable Sticky Keys Shortcut (5x Shift)", "Disables the Sticky Keys popup triggered by pressing Shift 5 times in games." };
            m["DisableTransparency"] = new[] { "Disable Visual Transparency Effects", "Turns off taskbar and window acrylic transparency to reduce GPU overhead." };
            m["DisableWindowAnimations"] = new[] { "Disable Window & Taskbar Animations", "Safely disables minimize/maximize and taskbar animations for snappier feel." };
            m["DisableDeliveryOptimization"] = new[] { "Disable Delivery Optimization (P2P Update Uploads)", "Stops Windows from uploading update packages to other PCs over your network." };
            m["PreventUpdateAutoReboot"] = new[] { "Prevent Forced Reboot After Windows Update", "Prevents Windows from auto-restarting while you are actively signed in." };
            m["DisableDeviceAutoAppDownload"] = new[] { "Disable Automatic Hardware Companion App Downloads", "Stops Windows from silently installing OEM bloatware when plugging in devices." };
            m["DisableWerService"] = new[] { "Disable Windows Error Reporting Service (WerSvc)", "Disables the background service that sends crash dumps to Microsoft." };
            m["DisableModernStandbyNetworking"] = new[] { "Disable Modern Standby Network Connectivity", "Prevents the PC from waking up on network activity during sleep." };
            m["DisableDriverUpdates"] = new[] { "Exclude Drivers from Windows Update", "Prevents Windows Update from overwriting your GPU and hardware drivers." };
            m["DisableNotifications"] = new[] { "Disable All Windows Desktop Notifications", "Disables toast notifications system-wide (including Discord, WhatsApp, etc.)." };
            m["DisableBitlockerAutoEncryption"] = new[] { "Disable Automatic BitLocker Device Encryption", "Prevents Windows from automatically encrypting new drives with BitLocker." };
            return m;
        }

        public static void LocalizeDebloatTweak(DebloatTweakItem item)
        {
            if (item == null || !IsEnglish) return;
            string[] pair;
            if (DebloatTweakEn.TryGetValue(item.Id ?? "", out pair) && pair.Length >= 2)
            {
                item.Title = pair[0];
                item.ShortDescription = pair[1];
                item.DetailedTooltip = pair[1];
            }
        }

        private static readonly Dictionary<string, string[]> DebloatAppEn = BuildDebloatAppEnMap();

        private static Dictionary<string, string[]> BuildDebloatAppEnMap()
        {
            var m = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            m["Microsoft.BingSearch"] = new[] { "Microsoft Bing Search Package", "Adds Bing web results inside Windows Search." };
            m["Microsoft.Copilot"] = new[] { "Microsoft Copilot App", "Windows built-in AI assistant Store package." };
            m["Microsoft.MicrosoftOfficeHub"] = new[] { "Microsoft 365 Hub", "Microsoft 365 launcher hub (does not affect installed Office apps)." };
            m["Clipchamp.Clipchamp"] = new[] { "Microsoft Clipchamp", "Preinstalled online video editor." };
            m["Microsoft.BingNews"] = new[] { "MSN News", "Background news feed app." };
            m["Microsoft.BingFinance"] = new[] { "MSN Money", "Microsoft finance and stock market app." };
            m["Microsoft.MicrosoftSolitaireCollection"] = new[] { "Solitaire & Casual Games", "Ad-supported card game collection." };
            m["Microsoft.WindowsFeedbackHub"] = new[] { "Feedback Hub", "App for sending feedback and diagnostics to Microsoft." };
            m["Microsoft.Getstarted"] = new[] { "Windows Tips", "Deprecated Windows onboarding tips app." };
            m["Microsoft.WindowsMaps"] = new[] { "Windows Maps", "Deprecated Microsoft maps app." };
            m["Microsoft.PowerAutomateDesktop"] = new[] { "Power Automate Desktop", "Enterprise desktop automation tool." };
            m["Microsoft.Windows.DevHome"] = new[] { "Dev Home", "Discontinued Microsoft developer dashboard." };
            m["MicrosoftCorporationII.MicrosoftFamily"] = new[] { "Microsoft Family Safety", "Family screen time and parental control app." };
            m["MicrosoftCorporationII.QuickAssist"] = new[] { "Quick Assist", "Remote support screen sharing app." };
            m["Microsoft.ZuneVideo"] = new[] { "Movies & TV", "Legacy Microsoft video player app." };
            m["Microsoft.PCManager"] = new[] { "Microsoft PC Manager", "Microsoft system cleanup utility." };
            m["Microsoft.People"] = new[] { "People (Legacy)", "Unsupported legacy People app." };
            m["Microsoft.BingWeather"] = new[] { "Weather", "MSN Weather app." };
            m["Microsoft.OutlookForWindows"] = new[] { "Outlook (New)", "Web-based new Microsoft Outlook email client." };
            m["MSTeams"] = new[] { "Microsoft Teams", "Meetings and messaging app." };
            m["Microsoft.OneDrive"] = new[] { "Microsoft OneDrive", "Cloud file synchronization client." };
            m["Microsoft.YourPhone"] = new[] { "Phone Link", "Android / iPhone notification and call sync." };
            m["Microsoft.Todos"] = new[] { "Microsoft To Do", "Task management and to-do list app." };
            m["Microsoft.MicrosoftStickyNotes"] = new[] { "Sticky Notes", "Desktop sticky notes app." };
            m["Microsoft.WindowsAlarms"] = new[] { "Clock & Alarms", "Alarms, stopwatch, and focus timer." };
            m["Microsoft.WindowsSoundRecorder"] = new[] { "Sound Recorder", "Basic microphone audio recorder." };
            m["Microsoft.WindowsCamera"] = new[] { "Camera", "Webcam photo and video capture app." };
            m["Microsoft.ZuneMusic"] = new[] { "Media Player", "Built-in audio and video player." };
            m["Microsoft.Windows.Photos"] = new[] { "Photos", "Windows photo viewer and editor." };
            m["Microsoft.ScreenSketch"] = new[] { "Snipping Tool", "Win+Shift+S screenshot utility." };
            m["Microsoft.GamingApp"] = new[] { "Xbox App", "Required for PC Game Pass and select Microsoft Store games." };
            m["Microsoft.XboxGamingOverlay"] = new[] { "Xbox Game Bar", "Caution: Removing may degrade AMD X3D / hybrid CPU scheduling and trigger ms-gamebar prompts." };
            m["MicrosoftWindows.Client.WebExperience"] = new[] { "Windows Widgets Package", "Safer to disable Widgets via System Tweaks policy instead of removing." };
            m["MicrosoftWindows.CrossDevice"] = new[] { "Cross-Device Experience", "Phone camera and File Explorer cross-device sharing service." };
            m["king.com.CandyCrushSaga"] = new[] { "Candy Crush Saga", "Sponsored game package." };
            m["BytedancePte.Ltd.TikTok"] = new[] { "TikTok", "Sponsored TikTok Store app." };
            m["FACEBOOK.FACEBOOK"] = new[] { "Facebook", "Sponsored Facebook Store app." };
            m["Facebook.Instagram"] = new[] { "Instagram", "Sponsored Instagram Store app." };
            m["LinkedInforWindows"] = new[] { "LinkedIn", "Sponsored LinkedIn Store app." };
            m["SpotifyAB.SpotifyMusic"] = new[] { "Spotify (Store)", "Spotify Microsoft Store edition." };
            m["4DF9E0F8.Netflix"] = new[] { "Netflix", "Netflix Store app." };
            m["Disney.37853FC22B2CE"] = new[] { "Disney+", "Disney+ Store app." };
            m["AmazonVideo.PrimeVideo"] = new[] { "Amazon Prime Video", "Prime Video Store app." };
            m["9426MICRO-STARINTERNATION.MSICenter"] = new[] { "MSI Center", "MSI hardware, fan, and RGB control suite." };
            m["B9ECED6F.ASUSPCAssistant"] = new[] { "MyASUS", "ASUS device, battery, and fan utility." };
            m["E046963F.LenovoCompanion"] = new[] { "Lenovo Vantage", "Lenovo device and battery utility." };
            m["AD2F1837.HPSupportAssistant"] = new[] { "HP Support Assistant", "HP diagnostics and driver update tool." };
            m["DellInc.DellSupportAssistforPCs"] = new[] { "Dell SupportAssist", "Dell support and hardware diagnostics tool." };
            m["AcerIncorporated.AcerCareCenterS"] = new[] { "Acer Care Center", "Acer system maintenance utility." };
            m["Microsoft.Edge"] = new[] { "Microsoft Edge", "NOT RECOMMENDED: Removing may break Windows Sandbox and WebView/system UI." };
            m["Microsoft.WindowsStore"] = new[] { "Microsoft Store", "NOT RECOMMENDED: Removing makes reinstalling Windows apps much harder." };
            m["Microsoft.WindowsTerminal"] = new[] { "Windows Terminal", "NOT RECOMMENDED: Default PowerShell / CMD terminal on Windows 11." };
            m["Microsoft.GetHelp"] = new[] { "Get Help", "NOT RECOMMENDED: Required by Windows 11 troubleshooters." };
            m["Microsoft.XboxIdentityProvider"] = new[] { "Xbox Identity Provider", "NOT RECOMMENDED: Required for Xbox and Store sign-in." };
            return m;
        }

        public static void LocalizeDebloatApp(DebloatAppItem app)
        {
            if (app == null || !IsEnglish) return;
            switch (app.CategoryName ?? "")
            {
                case "Arama & AI": app.CategoryName = "Search & AI"; break;
                case "Tercihe Bağlı": app.CategoryName = "Optional"; break;
                case "Oyun & Xbox": app.CategoryName = "Gaming & Xbox"; break;
                case "Sistem Bileşeni": app.CategoryName = "System Component"; break;
                case "Sponsorlu": app.CategoryName = "Sponsored"; break;
                case "Üretici (OEM)": app.CategoryName = "Manufacturer (OEM)"; break;
                case "Sistem Kritik": app.CategoryName = "System Critical"; break;
            }
            string[] pair;
            if (DebloatAppEn.TryGetValue(app.Id ?? "", out pair) && pair.Length >= 2)
            {
                app.FriendlyName = pair[0];
                app.Description = pair[1];
            }
        }
    }
}
