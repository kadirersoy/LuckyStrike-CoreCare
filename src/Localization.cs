using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LuckyStrikeCleanUp
{
    public static class AppLang
    {
        private static bool _isEnglish = false;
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
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line.Substring("Language=".Length).Trim();
                        _isEnglish = string.Equals(val, "en", StringComparison.OrdinalIgnoreCase);
                        break;
                    }
                }
            }
            catch { }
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
    }
}
