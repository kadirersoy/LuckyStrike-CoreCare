using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public class RemnantScanner
    {
        private readonly CleanUpEngine _engine;

        // Generic words excluded from token-based matching to prevent false matches
        private static readonly HashSet<string> GenericTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "app", "apps", "application", "applications", "game", "games", "data", "cache", "temp", "tmp",
            "local", "roaming", "software", "studio", "studios", "inc", "llc", "corp", "corporation", "ltd",
            "limited", "gmbh", "pro", "windows", "win", "win32", "win64", "x64", "x86", "update", "updater",
            "launcher", "client", "helper", "tool", "tools", "setup", "install", "installer", "uninstall",
            "bin", "common", "files", "program", "programs", "user", "users", "default", "public", "shared",
            "system", "microsoft", "the", "and", "for", "with", "edition", "remastered", "definitive",
            "ultimate", "deluxe", "complete", "collection", "interactive", "entertainment", "digital",
            "media", "network", "services", "service", "runtime", "redist", "package", "packages", "sdk",
            "driver", "drivers", "audio", "video", "graphics", "manager", "control", "panel", "settings",
            "config", "logs", "log", "backup", "backups", "save", "saves", "saved", "storage", "portable",
            "programlar", "oyun", "oyunlar", "belgeler", "indirilenler", "masaustu", "temp", "new", "folder"
        };

        // Protected system, driver, platform, core app and known studio/engine names
        private static readonly HashSet<string> ProtectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Windows & System
            "Microsoft", "Windows", "WindowsApps", "WindowsPowerShell", "PowerShell", "System", "System32",
            "SysWOW64", "Common Files", "Internet Explorer", "Windows Defender", "Windows Defender Advanced Threat Protection",
            "Windows Mail", "Windows Media Player", "Windows Multimedia Platform", "Windows NT",
            "Windows Photo Viewer", "Windows Portable Devices", "Windows Security", "Windows Sidebar",
            "ModifiableWindowsApps", "Package Cache", "Packages", "Temp", "Tmp", "ElevatedDiagnostics",
            "D3DSCache", "ConnectedDevicesPlatform", "Comms", "CrashDumps", "Diagnostics", "History",
            "INetCache", "INetCookies", "Low", "Publishers", "VirtualStore", "Speech", "IdentityCRL",
            "OneDrive", "Edge", "EdgeWebView", "AppData", "Application Data", "Desktop", "Downloads",
            "Favorites", "Links", "Music", "Pictures", "Videos", "Contacts", "Searches", "My Games",
            "My Music", "My Pictures", "My Videos", "Custom Office Templates", "Default", "Public",
            "All Users", "InstallShield Installation Information", "Uninstall Information",
            "Reference Assemblies", "MSBuild", "dotnet", "NuGet", "npm", "npm-cache", "pip", "Python",
            "Node", "nvm", "Git", "GitHub", "GitForWindows", "TortoiseGit", "SSH", "OpenSSH",
            "CoreCare", "CorePulse", "LuckyCleanTemp", "LuckyStrikeCleanUP", "LuckyStrike", "LuckyStrike-Windows-CleanUP",
            "CEF", "SquirrelTemp", "SquirrelMachineInstalls", "Downloaded Installations", "ToastNotificationManagerCompat",
            "CrashReportClient", "PeerDistRepub", "regid.1991-06.com.microsoft",
            "USOPrivate", "USOShared", "WindowsHolographicDevices", "Application Verifier", "WER",
            "FontCache", "IconCache", "ThumbCache", "Credentials", "Crypto", "Protect", "SystemCertificates",
            "Network", "Printers", "Templates", "SendTo", "Start Menu", "Recent", "NetHood", "PrintHood",
            "Cookies", "Local Settings", "Saved Games", "Documents", "My Documents", "3D Objects",
            "AppDataLow", "Classes", "Clients", "Policies", "RegisteredApplications", "ODBC", "WOW6432Node",
            "Direct3D", "DirectInput", "DirectPlay", "DirectShow", "DirectSound", "DirectMusic", "DirectDraw",
            "Control Panel", "Console", "Environment", "Keyboard Layout", "EUDC", "Fonts", "IME", "InputMethod",
            "Volatile Environment", "W32Time", "Winlogon", "InstallShield", "Macrovision", "FlexNet",
            "Wise Solutions", "Nullsoft", "Inno Setup", "WiX", "WindowsInstaller", "MSI", "Speech_OneCore",

            // Drivers & Hardware Vendors
            "NVIDIA", "NVIDIA Corporation", "NvContainer", "NvBackend", "NvTelemetry", "GeForce",
            "AMD", "ATI", "ATI Technologies", "Radeon", "AMDLOG", "ASIO", "ENE_RGB_HAL", "Intel", "Intel Corporation", "Realtek",
            "Realtek Audio", "Dolby", "DolbyLaboratories", "Nahimic", "Razer", "Logitech", "LGHUB",
            "LogiOptionsPlus", "Corsair", "SteelSeries", "ASUS", "ASUSTeK", "Armoury Crate", "Aura",
            "Micro-Star", "Gigabyte", "HyperX", "Creative", "Elgato", "Wacom", "HP", "Hewlett-Packard",
            "Dell", "Lenovo", "Samsung", "Crucial", "Kingston", "Western Digital", "SanDisk", "Seagate",
            "Vulkan", "Khronos", "OpenCL", "DirectX", "CUDA", "PhysX", "OpenAL", "DisplayLink", "Synaptics",
            "Qualcomm", "Broadcom", "MediaTek", "KillerNetworking", "Atheros", "Marvell", "ASMedia",

            // Active Platforms, Productivity, Security & Dev Tools
            "Steam", "Valve", "Epic", "EpicGamesLauncher", "Epic Games", "EA", "Electronic Arts",
            "EA Desktop", "Origin", "Link2EA", "EALaunchHelper", "eaanticheat", "EAAntiCheat", "Ubisoft", "Uplay", "Ubisoft Game Launcher", "Battle.net",
            "Blizzard", "Blizzard Entertainment", "Riot Games", "GOG.com", "GOG", "GalaxyClient",
            "Xbox", "XboxLive", "XboxGames", "Discord", "Telegram Desktop", "WhatsApp", "Spotify",
            "Adobe", "SolidDocuments", "Solid Documents", "Google", "Chrome", "BraveSoftware",
            "Mozilla", "MozillaPlugins", "Firefox", "Opera Software", "Vivaldi", "Kaspersky",
            "Kaspersky Lab", "AVP", "Malwarebytes", "ESET", "Bitdefender", "Antigravity", "Gemini",
            "Cursor", "Visual Studio", "Code", "VSCode", "JetBrains", "WinRAR", "7-Zip", "VLC",
            "VideoLAN", "OBS Studio", "obs-studio", "Notepad++", "Everything", "ShareX", "PowerToys",
            "Sysinternals", "HWiNFO", "HWiNFO64", "MSI Afterburner", "RivaTuner", "RTSS", "CPU-Z",
            "GPU-Z", "Docker", "WSL", "VirtualBox", "VMware", "Oracle", "Java", "JavaSoft", "Sun",
            "OpenJDK", "FFmpeg", "VCRedist", "DirectXRedist", "OpenSSL", "PuTTY", "WinSCP",
            "FileZilla", "Postman", "Insomnia", "Slack", "Zoom", "Teams", "Skype", "Notion",
            "Obsidian", "Anthropic", "Claude", "OpenAI", "ChatGPT", "Cloudflare", "WireGuard",
            "OpenVPN", "Tailscale", "ZeroTier", "qBittorrent", "uTorrent", "IDM", "Internet Download Manager",
            "Tonec", "DaVinci Resolve", "Blackmagic Design", "Blender", "Blender Foundation",
            "GIMP", "Audacity", "HandBrake", "MPV", "MPC-HC", "K-Lite", "LAVFilters", "madVR",
            "AutoHotkey", "PowerShell", "WindowsTerminal", "ConEmu", "Cmder", "Starship",

            // Known Game Engines, Middleware & Studio Aliases
            "REDEngine", "CD Projekt Red", "Avalanche Studios", "LOTF2", "MOProject", "Pal", "Palworld",
            "UnrealEngine", "Unreal Engine", "Unity", "Unity3D", "CryEngine", "Frostbite", "Source",
            "Rockstar Games", "Social Club", "Bethesda", "Bethesda Softworks", "FromSoftware",
            "Capcom", "Bandai Namco", "Square Enix", "Sega", "Konami", "Larian Studios", "Re-Logic",
            "Mojang", "Minecraft", "Roblox", "HoYoverse", "miHoYo", "Kuro Games", "Wargaming",
            "Wargaming.net", "Gaijin", "Activision", "Bungie", "2K", "Take-Two", "Paradox Interactive",
            "Devolver Digital", "Focus Entertainment", "CI Games", "HEXWORKS", "Pocketpair",
            "EasyAntiCheat", "BattlEye", "Vanguard", "Denuvo", "EOS", "DirectStorage", "Bink",
            "FMOD", "Wwise", "SpeedTree", "Havok", "OpenXR", "Oculus", "Meta", "OpenVR", "SteamVR"
        };

        // Top-level system folders on C:\ to skip during portable drive scan
        private static readonly HashSet<string> SystemRootFoldersToSkip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Windows", "$Recycle.Bin", "System Volume Information", "Users", "ProgramData",
            "Program Files", "Program Files (x86)", "Recovery", "PerfLogs", "MSOCache",
            "Config.Msi", "Documents and Settings", "Intel", "AMD", "NVIDIA", "OneDriveTemp",
            "$Windows.~BT", "$Windows.~WS", "$GetCurrent", "Windows.old", "hiberfil.sys", "pagefile.sys"
        };

        // Container directory names where portable apps / games may live at 3rd level
        private static readonly string[] DeepScanContainerHints = new string[]
        {
            "portable", "programlar", "emulator", "emulators", "games", "oyun", "storage", "tools", "apps", "software", "utils", "arsiv", "archive"
        };

        // Binary extensions that indicate an active program in Program Files
        private static readonly HashSet<string> ActiveBinaryExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".dll", ".sys", ".ocx", ".msi", ".cpl"
        };

        public RemnantScanner(CleanUpEngine engine)
        {
            _engine = engine;
        }

        public static string IgnoreListFilePath
        {
            get
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string newPath = Path.Combine(localApp, @"CoreCare\remnant_ignore_list.tsv");
                try
                {
                    string legacyPath = Path.Combine(localApp, @"LuckyStrikeCleanUP\remnant_ignore_list.tsv");
                    if (!File.Exists(newPath) && File.Exists(legacyPath))
                    {
                        string dir = Path.GetDirectoryName(newPath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                            Directory.CreateDirectory(dir);
                        File.Copy(legacyPath, newPath, false);
                    }
                }
                catch { }
                return newPath;
            }
        }

        public static string NormalizeIgnorePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            return path.Trim().TrimEnd('\\', '/');
        }

        private static string SanitizeTsvField(string val)
        {
            if (string.IsNullOrEmpty(val)) return "";
            return val.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        public static List<RemnantIgnoreEntry> LoadIgnoreList()
        {
            var entries = new List<RemnantIgnoreEntry>();
            string file = IgnoreListFilePath;
            if (!File.Exists(file)) return entries;

            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("#")) continue;

                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;

                    RemnantCategory cat = RemnantCategory.Folder;
                    try { cat = (RemnantCategory)Enum.Parse(typeof(RemnantCategory), parts[0].Trim(), true); }
                    catch { }

                    string name = parts[1].Trim();
                    string fullPath = parts[2].Trim();
                    string sourceLoc = parts.Length > 3 ? parts[3].Trim() : "";
                    DateTime addedAt = DateTime.MinValue;
                    if (parts.Length > 4)
                    {
                        DateTime parsed;
                        if (DateTime.TryParse(parts[4].Trim(), System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out parsed))
                        {
                            addedAt = parsed;
                        }
                    }

                    string norm = NormalizeIgnorePath(fullPath);
                    if (string.IsNullOrEmpty(norm) || !seen.Add(norm)) continue;

                    entries.Add(new RemnantIgnoreEntry
                    {
                        Name = string.IsNullOrEmpty(name) ? norm : name,
                        FullPath = fullPath,
                        Category = cat,
                        SourceLocation = sourceLoc,
                        AddedAt = addedAt
                    });
                }
            }
            catch { }

            return entries;
        }

        public static void SaveIgnoreList(IEnumerable<RemnantIgnoreEntry> entries)
        {
            try
            {
                string file = IgnoreListFilePath;
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("# CoreCare - Kalinti Tarama Haric Tutulanlar Listesi");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (entries != null)
                {
                    foreach (var entry in entries)
                    {
                        if (entry == null) continue;
                        string norm = NormalizeIgnorePath(entry.FullPath);
                        if (string.IsNullOrEmpty(norm) || !seen.Add(norm)) continue;

                        string dateStr = entry.AddedAt != DateTime.MinValue
                            ? entry.AddedAt.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                            : DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

                        sb.AppendFormat("{0}\t{1}\t{2}\t{3}\t{4}",
                            entry.Category.ToString(),
                            SanitizeTsvField(entry.Name),
                            SanitizeTsvField(entry.FullPath),
                            SanitizeTsvField(entry.SourceLocation),
                            dateStr);
                        sb.AppendLine();
                    }
                }

                File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static HashSet<string> LoadIgnoredPathsSet()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in LoadIgnoreList())
            {
                string norm = NormalizeIgnorePath(entry.FullPath);
                if (!string.IsNullOrEmpty(norm))
                    set.Add(norm);
            }
            return set;
        }

        public static int AddToIgnoreList(IEnumerable<RemnantItem> items)
        {
            if (items == null) return 0;
            var existing = LoadIgnoreList();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in existing)
            {
                string norm = NormalizeIgnorePath(e.FullPath);
                if (!string.IsNullOrEmpty(norm)) seen.Add(norm);
            }

            int added = 0;
            DateTime now = DateTime.Now;
            foreach (var item in items)
            {
                if (item == null) continue;
                string norm = NormalizeIgnorePath(item.FullPath);
                if (string.IsNullOrEmpty(norm) || !seen.Add(norm)) continue;

                existing.Add(new RemnantIgnoreEntry
                {
                    Name = item.Name,
                    FullPath = item.FullPath,
                    Category = item.Category,
                    SourceLocation = item.SourceLocation,
                    AddedAt = now
                });
                added++;
            }

            if (added > 0)
                SaveIgnoreList(existing);

            return added;
        }

        public static int RemoveFromIgnoreList(IEnumerable<string> fullPaths)
        {
            if (fullPaths == null) return 0;
            var toRemove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in fullPaths)
            {
                string norm = NormalizeIgnorePath(p);
                if (!string.IsNullOrEmpty(norm)) toRemove.Add(norm);
            }
            if (toRemove.Count == 0) return 0;

            var existing = LoadIgnoreList();
            int before = existing.Count;
            var kept = existing.Where(e => !toRemove.Contains(NormalizeIgnorePath(e.FullPath))).ToList();
            int removed = before - kept.Count;

            if (removed > 0)
                SaveIgnoreList(kept);

            return removed;
        }

        public static void ClearIgnoreList()
        {
            SaveIgnoreList(new List<RemnantIgnoreEntry>());
        }

        public static string NormalizeName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            char[] buffer = new char[input.Length];
            int idx = 0;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (char.IsLetterOrDigit(c))
                {
                    buffer[idx++] = char.ToLowerInvariant(c);
                }
            }
            return new string(buffer, 0, idx);
        }

        public static List<string> ExtractSignificantTokens(string input)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(input)) return result;

            var matches = Regex.Matches(input, @"[A-Za-z0-9]+");
            foreach (Match m in matches)
            {
                string tok = m.Value.ToLowerInvariant();
                if (tok.Length >= 4 && !GenericTokens.Contains(tok))
                {
                    // Skip pure version numbers like "2024", "1000"
                    int num;
                    if (!int.TryParse(tok, out num))
                    {
                        result.Add(tok);
                    }
                }
            }
            return result;
        }

        private void RegisterInventoryName(SystemInventory inv, string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return;
            string norm = NormalizeName(rawName);
            if (norm.Length >= 2)
            {
                inv.NormalizedNames.Add(norm);
            }
            foreach (var tok in ExtractSignificantTokens(rawName))
            {
                if (tok.Length >= 4)
                {
                    inv.SignificantTokens.Add(tok);
                }
            }
        }

        private void RegisterInventoryPath(SystemInventory inv, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string trimmed = path.Trim().Trim('"');
                if (trimmed.Length < 3) return;
                inv.ActivePaths.Add(trimmed);

                string leaf = Path.GetFileName(trimmed.TrimEnd('\\', '/'));
                if (!string.IsNullOrWhiteSpace(leaf))
                {
                    if (leaf.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                        leaf.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    {
                        leaf = Path.GetFileNameWithoutExtension(leaf);
                    }
                    RegisterInventoryName(inv, leaf);
                }

                string parent = Path.GetDirectoryName(trimmed.TrimEnd('\\', '/'));
                if (!string.IsNullOrWhiteSpace(parent))
                {
                    string parentName = Path.GetFileName(parent);
                    if (!string.IsNullOrWhiteSpace(parentName) && !SystemRootFoldersToSkip.Contains(parentName))
                    {
                        RegisterInventoryName(inv, parentName);
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Aşama 1: Tam Sistem Envanterini Toplar (Salt Okunur)
        /// </summary>
        public SystemInventory BuildSystemInventory(Action<string> statusCallback, CancellationToken token)
        {
            var inv = new SystemInventory();

            // 0. Whitelist isimlerini envantere ön-kayıt et
            foreach (var p in ProtectedNames)
            {
                RegisterInventoryName(inv, p);
            }

            // 1. Kurulu Programlar (HKLM 64, HKLM 32 / WOW6432Node, HKCU)
            ReportStatus(statusCallback, "Envanter [1/5]: Kurulu programlar taranıyor...");
            ScanUninstallRegistry(inv, RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", token);
            ScanUninstallRegistry(inv, RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", token);
            ScanUninstallRegistry(inv, RegistryHive.CurrentUser, RegistryView.Default, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", token);

            // 2. Oyun Kütüphaneleri (Steam, Epic Games, EA/Xbox/Özel Oyun Klasörleri)
            if (!token.IsCancellationRequested)
            {
                ReportStatus(statusCallback, "Envanter [2/5]: Steam, Epic ve oyun kütüphaneleri taranıyor...");
                ScanSteamLibraries(inv, token);
                ScanEpicGamesManifests(inv, token);
                ScanKnownGameFolders(inv, token);
            }

            // 3. Tüm Disklerdeki Portable Uygulamalar & Emülatörler
            if (!token.IsCancellationRequested)
            {
                ReportStatus(statusCallback, "Envanter [3/5]: Tüm disklerdeki portable uygulama ve emülatörler taranıyor...");
                ScanAllDrivesForPortables(inv, token);
            }

            // 4. Başlat Menüsü ve Masaüstü Kısayolları (.lnk & .url)
            if (!token.IsCancellationRequested)
            {
                ReportStatus(statusCallback, "Envanter [4/5]: Başlat Menüsü ve Masaüstü kısayolları taranıyor...");
                ScanShortcuts(inv, token);
            }

            // 5. Çalışan İşlemler ve Microsoft Store (UWP) Paketleri
            if (!token.IsCancellationRequested)
            {
                ReportStatus(statusCallback, "Envanter [5/5]: Aktif işlemler ve UWP paketleri kaydediliyor...");
                ScanRunningProcessesAndUwp(inv, token);
            }

            if (_engine != null)
            {
                _engine.WriteLog("INFO", string.Format(
                    "Sistem envanteri tamamlandı: {0} program, {1} Steam oyunu, {2} Epic oyunu, {3} portable/kısayol kaydı ({4} benzersiz koruma imzası).",
                    inv.InstalledProgramCount, inv.SteamGameCount, inv.EpicGameCount, inv.PortableAndShortcutCount, inv.NormalizedNames.Count));
            }

            return inv;
        }

        private void ScanUninstallRegistry(SystemInventory inv, RegistryHive hive, RegistryView view, string subKeyPath, CancellationToken token)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var uninstallKey = baseKey.OpenSubKey(subKeyPath, false))
                {
                    if (uninstallKey == null) return;

                    foreach (var subName in uninstallKey.GetSubKeyNames())
                    {
                        if (token.IsCancellationRequested) return;
                        try
                        {
                            using (var appKey = uninstallKey.OpenSubKey(subName, false))
                            {
                                if (appKey == null) continue;

                                string displayName = appKey.GetValue("DisplayName") as string;
                                string publisher = appKey.GetValue("Publisher") as string;
                                string installLoc = appKey.GetValue("InstallLocation") as string;
                                string displayIcon = appKey.GetValue("DisplayIcon") as string;

                                if (!string.IsNullOrWhiteSpace(displayName))
                                {
                                    inv.InstalledProgramCount++;
                                    RegisterInventoryName(inv, displayName);
                                }
                                if (!string.IsNullOrWhiteSpace(publisher))
                                {
                                    RegisterInventoryName(inv, publisher);
                                }
                                if (!string.IsNullOrWhiteSpace(installLoc))
                                {
                                    RegisterInventoryPath(inv, installLoc);
                                }
                                if (!string.IsNullOrWhiteSpace(displayIcon))
                                {
                                    int commaIdx = displayIcon.IndexOf(',');
                                    string iconPath = commaIdx > 0 ? displayIcon.Substring(0, commaIdx) : displayIcon;
                                    RegisterInventoryPath(inv, iconPath);
                                }
                                if (!subName.StartsWith("{"))
                                {
                                    RegisterInventoryName(inv, subName);
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private void ScanSteamLibraries(SystemInventory inv, CancellationToken token)
        {
            var libraryRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Registry üzerinden Steam kurulum yolunu bul
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", false))
                {
                    if (key != null)
                    {
                        string sp = key.GetValue("SteamPath") as string;
                        if (!string.IsNullOrWhiteSpace(sp) && Directory.Exists(sp))
                            libraryRoots.Add(sp.Replace('/', '\\'));
                    }
                }
            }
            catch { }

            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                using (var key = baseKey.OpenSubKey(@"SOFTWARE\Valve\Steam", false))
                {
                    if (key != null)
                    {
                        string ip = key.GetValue("InstallPath") as string;
                        if (!string.IsNullOrWhiteSpace(ip) && Directory.Exists(ip))
                            libraryRoots.Add(ip.Replace('/', '\\'));
                    }
                }
            }
            catch { }

            string defaultSteam = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam");
            if (Directory.Exists(defaultSteam))
                libraryRoots.Add(defaultSteam);

            // Tüm sürücülerde yaygın SteamLibrary yollarını kontrol et
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string[] candidates = new string[]
                    {
                        Path.Combine(drive.Name, "SteamLibrary"),
                        Path.Combine(drive.Name, "Steam"),
                        Path.Combine(drive.Name, @"Games\SteamLibrary"),
                        Path.Combine(drive.Name, @"Oyunlar\SteamLibrary")
                    };
                    foreach (var c in candidates)
                    {
                        if (Directory.Exists(c))
                            libraryRoots.Add(c);
                    }
                }
            }
            catch { }

            // libraryfolders.vdf ayrıştır
            var vdfFoundPaths = new List<string>();
            foreach (var root in libraryRoots)
            {
                string vdfPath = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    try
                    {
                        string content = File.ReadAllText(vdfPath);
                        var matches = Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        foreach (Match m in matches)
                        {
                            string p = m.Groups[1].Value.Replace("\\\\", "\\");
                            if (Directory.Exists(p))
                                vdfFoundPaths.Add(p);
                        }
                    }
                    catch { }
                }
            }
            foreach (var p in vdfFoundPaths) libraryRoots.Add(p);

            // Her Steam kütüphanesindeki appmanifest_*.acf dosyalarını oku
            foreach (var libRoot in libraryRoots)
            {
                if (token.IsCancellationRequested) return;
                string steamAppsDir = Path.Combine(libRoot, "steamapps");
                if (!Directory.Exists(steamAppsDir)) continue;

                var activeInstallDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var acf in Directory.GetFiles(steamAppsDir, "appmanifest_*.acf"))
                    {
                        if (token.IsCancellationRequested) return;
                        try
                        {
                            string text = File.ReadAllText(acf);
                            Match mName = Regex.Match(text, "\"name\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                            Match mDir = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);

                            if (mName.Success)
                            {
                                RegisterInventoryName(inv, mName.Groups[1].Value);
                                inv.SteamGameCount++;
                            }
                            if (mDir.Success)
                            {
                                string dirName = mDir.Groups[1].Value.Trim();
                                if (!string.IsNullOrWhiteSpace(dirName))
                                {
                                    activeInstallDirs.Add(dirName);
                                    RegisterInventoryName(inv, dirName);
                                }
                            }
                        }
                        catch { }
                    }
                }
                catch { }

                inv.SteamLibrariesActiveDirs[steamAppsDir] = activeInstallDirs;
            }
        }

        private void ScanEpicGamesManifests(SystemInventory inv, CancellationToken token)
        {
            string epicManifestsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(epicManifestsDir)) return;

            try
            {
                foreach (var itemFile in Directory.GetFiles(epicManifestsDir, "*.item"))
                {
                    if (token.IsCancellationRequested) return;
                    try
                    {
                        string json = File.ReadAllText(itemFile);
                        Match mDisp = Regex.Match(json, "\"DisplayName\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        Match mLoc = Regex.Match(json, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        Match mApp = Regex.Match(json, "\"AppName\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);

                        if (mDisp.Success)
                        {
                            RegisterInventoryName(inv, mDisp.Groups[1].Value);
                            inv.EpicGameCount++;
                        }
                        if (mLoc.Success)
                        {
                            string loc = mLoc.Groups[1].Value.Replace("\\\\", "\\");
                            RegisterInventoryPath(inv, loc);
                        }
                        if (mApp.Success)
                        {
                            RegisterInventoryName(inv, mApp.Groups[1].Value);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        private void ScanKnownGameFolders(SystemInventory inv, CancellationToken token)
        {
            string[] gameFolderNames = new string[]
            {
                "Games", "EA Games", "Epic Games", "XboxGames", "Origin Games",
                "GOG Games", "Ubisoft", "Riot Games", "Battle.net", "Oyunlar", "Emulators"
            };

            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (token.IsCancellationRequested) return;
                    if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)) continue;

                    foreach (var folderName in gameFolderNames)
                    {
                        string[] roots = new string[]
                        {
                            Path.Combine(drive.Name, folderName),
                            Path.Combine(drive.Name, @"Program Files\" + folderName),
                            Path.Combine(drive.Name, @"Program Files (x86)\" + folderName)
                        };

                        foreach (var root in roots)
                        {
                            if (!Directory.Exists(root)) continue;
                            try
                            {
                                foreach (var sub in Directory.GetDirectories(root))
                                {
                                    if (token.IsCancellationRequested) return;
                                    RegisterInventoryPath(inv, sub);
                                    inv.PortableAndShortcutCount++;
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }
        }

        private void ScanAllDrivesForPortables(SystemInventory inv, CancellationToken token)
        {
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (token.IsCancellationRequested) return;
                    if (!drive.IsReady) continue;
                    if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) continue;

                    bool isSystemDrive = drive.Name.StartsWith("C:", StringComparison.OrdinalIgnoreCase);

                    string[] level1Dirs = null;
                    try { level1Dirs = Directory.GetDirectories(drive.Name); }
                    catch { continue; }

                    foreach (var d1 in level1Dirs)
                    {
                        if (token.IsCancellationRequested) return;
                        string d1Name = Path.GetFileName(d1);
                        if (string.IsNullOrWhiteSpace(d1Name)) continue;
                        if (d1Name.StartsWith("$") || SystemRootFoldersToSkip.Contains(d1Name)) continue;
                        if (isSystemDrive && d1Name.StartsWith(".")) continue;

                        RegisterInventoryName(inv, d1Name);
                        inv.ActivePaths.Add(d1);
                        inv.PortableAndShortcutCount++;

                        bool d1IsContainer = IsContainerFolder(d1Name);

                        // 2. seviye klasörler (örn. D:\Emulators\Ryujinx, Z:\Storage\Programlar_Portable)
                        string[] level2Dirs = null;
                        try { level2Dirs = Directory.GetDirectories(d1); }
                        catch { continue; }

                        foreach (var d2 in level2Dirs)
                        {
                            if (token.IsCancellationRequested) return;
                            string d2Name = Path.GetFileName(d2);
                            if (string.IsNullOrWhiteSpace(d2Name) || d2Name.StartsWith("$")) continue;

                            RegisterInventoryName(inv, d2Name);
                            inv.ActivePaths.Add(d2);
                            inv.PortableAndShortcutCount++;

                            // 3. seviye: container klasörlerin içindeki portable uygulamalar (örn. Z:\Storage\Programlar_Portable\*)
                            if (d1IsContainer || IsContainerFolder(d2Name))
                            {
                                try
                                {
                                    foreach (var d3 in Directory.GetDirectories(d2))
                                    {
                                        if (token.IsCancellationRequested) return;
                                        string d3Name = Path.GetFileName(d3);
                                        if (!string.IsNullOrWhiteSpace(d3Name) && !d3Name.StartsWith("$"))
                                        {
                                            RegisterInventoryName(inv, d3Name);
                                            inv.ActivePaths.Add(d3);
                                            inv.PortableAndShortcutCount++;
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private bool IsContainerFolder(string folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName)) return false;
            string lower = folderName.ToLowerInvariant();
            for (int i = 0; i < DeepScanContainerHints.Length; i++)
            {
                if (lower.Contains(DeepScanContainerHints[i]))
                    return true;
            }
            return false;
        }

        private void ScanShortcuts(SystemInventory inv, CancellationToken token)
        {
            string[] shortcutRoots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            foreach (var root in shortcutRoots)
            {
                if (token.IsCancellationRequested) return;
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;

                ScanShortcutDirectoryRecursive(root, inv, token, 0);
            }
        }

        private void ScanShortcutDirectoryRecursive(string dir, SystemInventory inv, CancellationToken token, int depth)
        {
            if (token.IsCancellationRequested || depth > 5) return;

            try
            {
                foreach (var file in Directory.GetFiles(dir))
                {
                    if (token.IsCancellationRequested) return;
                    string ext = Path.GetExtension(file);
                    if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        string shortcutName = Path.GetFileNameWithoutExtension(file);
                        RegisterInventoryName(inv, shortcutName);
                        inv.PortableAndShortcutCount++;

                        string targetPath = ShortcutSyncService.ReadShortcutTarget(file);
                        if (!string.IsNullOrWhiteSpace(targetPath))
                        {
                            RegisterInventoryPath(inv, targetPath);
                        }
                    }
                    else if (string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
                    {
                        string urlName = Path.GetFileNameWithoutExtension(file);
                        RegisterInventoryName(inv, urlName);
                        inv.PortableAndShortcutCount++;

                        try
                        {
                            foreach (var line in File.ReadAllLines(file))
                            {
                                if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                                {
                                    RegisterInventoryPath(inv, line.Substring(9));
                                }
                            }
                        }
                        catch { }
                    }
                }

                foreach (var sub in Directory.GetDirectories(dir))
                {
                    if (token.IsCancellationRequested) return;
                    string subName = Path.GetFileName(sub);
                    if (!string.IsNullOrWhiteSpace(subName) &&
                        !string.Equals(subName, "Programs", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(subName, "Startup", StringComparison.OrdinalIgnoreCase))
                    {
                        RegisterInventoryName(inv, subName);
                    }
                    ScanShortcutDirectoryRecursive(sub, inv, token, depth + 1);
                }
            }
            catch { }
        }

        private void ScanRunningProcessesAndUwp(SystemInventory inv, CancellationToken token)
        {
            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    if (token.IsCancellationRequested) break;
                    try
                    {
                        RegisterInventoryName(inv, proc.ProcessName);
                        if (proc.MainModule != null && !string.IsNullOrWhiteSpace(proc.MainModule.FileName))
                        {
                            RegisterInventoryPath(inv, proc.MainModule.FileName);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { proc.Dispose(); } catch { }
                    }
                }
            }
            catch { }

            try
            {
                string packagesDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
                if (Directory.Exists(packagesDir))
                {
                    foreach (var pkg in Directory.GetDirectories(packagesDir))
                    {
                        if (token.IsCancellationRequested) break;
                        string pkgName = Path.GetFileName(pkg);
                        if (!string.IsNullOrWhiteSpace(pkgName))
                        {
                            int underIdx = pkgName.LastIndexOf('_');
                            string cleanPkg = underIdx > 0 ? pkgName.Substring(0, underIdx) : pkgName;
                            RegisterInventoryName(inv, cleanPkg);
                        }
                    }
                }
            }
            catch { }
        }

        private bool IsProtectedOrActive(string candidateName, SystemInventory inv)
        {
            if (string.IsNullOrWhiteSpace(candidateName)) return true;

            // Gizli veya sistem önekli klasörleri/anahtarları ve GUID kayıtlarını koru
            if (candidateName.StartsWith(".") || candidateName.StartsWith("$") || candidateName.StartsWith("{"))
                return true;

            Guid parsedGuid;
            if (Guid.TryParse(candidateName, out parsedGuid))
                return true;

            if (ProtectedNames.Contains(candidateName))
                return true;

            string norm = NormalizeName(candidateName);
            if (norm.Length < 3)
                return true;

            if (inv.NormalizedNames.Contains(norm))
                return true;

            // Alt/üst dize eşleşmesi (en az 4 karakterlik anlamlı isimlerde)
            if (norm.Length >= 4)
            {
                foreach (var activeNorm in inv.NormalizedNames)
                {
                    if (activeNorm.Length >= 4)
                    {
                        if (activeNorm.Contains(norm) || norm.Contains(activeNorm))
                        {
                            return true;
                        }
                    }
                }
            }

            // Anlamlı kelime (token) eşleşmesi
            var candidateTokens = ExtractSignificantTokens(candidateName);
            foreach (var tok in candidateTokens)
            {
                if (tok.Length >= 5 && inv.SignificantTokens.Contains(tok))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Aşama 2: Salt Okunur Tam Kalıntı Taraması
        /// </summary>
        public async Task<RemnantScanResult> ScanAsync(Action<string> statusCallback, CancellationToken token)
        {
            return await Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                var result = new RemnantScanResult();

                if (_engine != null)
                {
                    _engine.WriteLog("INFO", "================================================================================");
                    _engine.WriteLog("INFO", "Kalıntı Temizleme Aracı: Salt okunur sistem envanteri ve kalıntı taraması başlatıldı...");
                }

                // Aşama 1: Tam Sistem Envanteri
                var inv = BuildSystemInventory(statusCallback, token);
                result.Inventory = inv;

                if (token.IsCancellationRequested)
                {
                    sw.Stop();
                    result.Elapsed = sw.Elapsed;
                    return result;
                }

                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string roamingApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string localLow = Path.Combine(userProfile, @"AppData\LocalLow");
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string savedGames = Path.Combine(userProfile, "Saved Games");

                HashSet<string> ignoredPaths = LoadIgnoredPathsSet();
                int ignoredSkipped = 0;

                // Aşama 2.1: AppData & ProgramData taraması
                ReportStatus(statusCallback, "Kalıntı Taraması [1/6]: AppData (Local / LocalLow / Roaming) taranıyor...");
                ScanDirectoryForRemnants(localApp, "AppData\\Local", RemnantCategory.Cache, false, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                ScanDirectoryForRemnants(localLow, "AppData\\LocalLow", RemnantCategory.Cache, false, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                ScanDirectoryForRemnants(roamingApp, "AppData\\Roaming", RemnantCategory.Folder, false, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);

                if (!token.IsCancellationRequested)
                {
                    ReportStatus(statusCallback, AppLang.T("Kalıntı Taraması [2/6]: ProgramData taranıyor...", "Remnant Scan [2/6]: Scanning ProgramData..."));
                    string programDataDir = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    ScanDirectoryForRemnants(programDataDir, "ProgramData", RemnantCategory.Folder, false, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                }

                // Aşama 2.2: Belgeler & Saved Games (Save uyarısı ile, varsayılan seçili DEĞİL)
                if (!token.IsCancellationRequested)
                {
                    ReportStatus(statusCallback, AppLang.T("Kalıntı Taraması [3/6]: Belgeler ve Saved Games taranıyor...", "Remnant Scan [3/6]: Scanning Documents and Saved Games..."));
                    ScanDirectoryForRemnants(documents, "Documents", RemnantCategory.Document, true, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                    string myGamesDir = Path.Combine(documents, "My Games");
                    if (Directory.Exists(myGamesDir))
                    {
                        ScanDirectoryForRemnants(myGamesDir, "Documents\\My Games", RemnantCategory.Document, true, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                    }
                    ScanDirectoryForRemnants(savedGames, "Saved Games", RemnantCategory.Document, true, false, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                }

                // Aşama 2.3: Program Files & Program Files (x86) (Sadece boş veya yürütülebilir dosyası kalmamış klasörler)
                if (!token.IsCancellationRequested)
                {
                    ReportStatus(statusCallback, AppLang.T("Kalıntı Taraması [4/6]: Program Files boş/kalıntı klasörleri taranıyor...", "Remnant Scan [4/6]: Scanning Program Files folders..."));
                    string pf64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                    ScanDirectoryForRemnants(pf64, "Program Files", RemnantCategory.Folder, false, true, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                    if (!string.Equals(pf86, pf64, StringComparison.OrdinalIgnoreCase))
                        ScanDirectoryForRemnants(pf86, "Program Files (x86)", RemnantCategory.Folder, false, true, inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                }

                // Aşama 2.4: Steam steamapps\common\* sahipsiz oyun klasörleri (.acf manifesti olmayanlar)
                if (!token.IsCancellationRequested)
                {
                    ReportStatus(statusCallback, "Kalıntı Taraması [5/6]: Steam kütüphanelerindeki sahipsiz klasörler kontrol ediliyor...");
                    ScanOrphanedSteamCommonFolders(inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                }

                // Aşama 2.5: Kayıt Defteri (HKCU\Software, HKLM\SOFTWARE, HKLM\SOFTWARE\WOW6432Node)
                if (!token.IsCancellationRequested)
                {
                    ReportStatus(statusCallback, "Kalıntı Taraması [6/6]: Kayıt Defteri (Registry) kalıntıları taranıyor...");
                    ScanRegistrySoftwareForRemnants(RegistryHive.CurrentUser, RegistryView.Default, "HKCU", "HKEY_CURRENT_USER", "Software", inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                    ScanRegistrySoftwareForRemnants(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64", "HKEY_LOCAL_MACHINE", "SOFTWARE", inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                    ScanRegistrySoftwareForRemnants(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM32", "HKEY_LOCAL_MACHINE", @"SOFTWARE\WOW6432Node", inv, ignoredPaths, ref ignoredSkipped, result.Items, token);
                }

                // Sırala: önce en büyük boyutlular, sonra Registry anahtarları alfabetik
                result.Items = result.Items
                    .OrderBy(i => i.Category == RemnantCategory.Registry ? 1 : 0)
                    .ThenByDescending(i => i.SizeBytes)
                    .ThenBy(i => i.Name)
                    .ToList();

                result.TotalSizeBytes = result.Items.Sum(i => i.SizeBytes);
                result.IgnoredSkippedCount = ignoredSkipped;
                sw.Stop();
                result.Elapsed = sw.Elapsed;

                if (_engine != null)
                {
                    string ignoreNote = ignoredSkipped > 0
                        ? string.Format(" | {0} öğe Hariç Tutulanlar nedeniyle atlandı", ignoredSkipped)
                        : "";
                    _engine.WriteLog("SUCCESS", string.Format(
                        "Kalıntı taraması tamamlandı ({0:F2} sn): {1} olası kalıntı bulundu (Toplam boyut: {2}{3}).",
                        sw.Elapsed.TotalSeconds, result.Items.Count, CleanUpEngine.FormatBytes(result.TotalSizeBytes), ignoreNote));
                }

                return result;
            }, token);
        }

        private void ScanDirectoryForRemnants(
            string rootPath,
            string sourceLabel,
            RemnantCategory category,
            bool hasSaveWarning,
            bool requireEmptyOrNoBinaries,
            SystemInventory inv,
            HashSet<string> ignoredPaths,
            ref int ignoredSkipped,
            List<RemnantItem> output,
            CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath)) return;

            string[] subDirs = null;
            try { subDirs = Directory.GetDirectories(rootPath); }
            catch { return; }

            foreach (var dirPath in subDirs)
            {
                if (token.IsCancellationRequested) return;

                try
                {
                    if (ignoredPaths != null && ignoredPaths.Count > 0 && ignoredPaths.Contains(NormalizeIgnorePath(dirPath)))
                    {
                        ignoredSkipped++;
                        continue;
                    }

                    var di = new DirectoryInfo(dirPath);
                    // Sembolik bağ / junction klasörlerine dokunma
                    if ((di.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        continue;

                    string name = di.Name;
                    if (IsProtectedOrActive(name, inv))
                        continue;

                    // Program Files altında aktif yürütülebilir/DLL içeren klasörleri atla (güvenlik kalkanı)
                    if (requireEmptyOrNoBinaries && DirectoryContainsActiveBinaries(dirPath, token))
                        continue;

                    DateTime lastMod = di.LastWriteTime;
                    long size = CalculateDirectorySizeSafe(dirPath, token, ref lastMod);

                    string reason = requireEmptyOrNoBinaries
                        ? (size == 0 ? "Boş kalmış Program Files klasörü" : "Program dosyaları silinmiş, yalnızca kalıntı dosya içeren klasör")
                        : (hasSaveWarning ? "Kaldırılmış oyun/program belge klasörü (Save/Ayar içerebilir)" : "Aktif envanterde eşleşmeyen kalıntı klasörü");

                    output.Add(new RemnantItem
                    {
                        IsSelected = false,
                        Name = name,
                        FullPath = dirPath,
                        Category = category,
                        SourceLocation = sourceLabel,
                        SizeBytes = size,
                        LastModified = lastMod,
                        HasSaveWarning = hasSaveWarning,
                        Reason = reason
                    });
                }
                catch { }
            }
        }

        private void ScanOrphanedSteamCommonFolders(
            SystemInventory inv,
            HashSet<string> ignoredPaths,
            ref int ignoredSkipped,
            List<RemnantItem> output,
            CancellationToken token)
        {
            foreach (var kvp in inv.SteamLibrariesActiveDirs)
            {
                if (token.IsCancellationRequested) return;
                string steamAppsDir = kvp.Key;
                HashSet<string> activeDirs = kvp.Value;

                string commonDir = Path.Combine(steamAppsDir, "common");
                if (!Directory.Exists(commonDir)) continue;

                string[] gameDirs = null;
                try { gameDirs = Directory.GetDirectories(commonDir); }
                catch { continue; }

                foreach (var gameDir in gameDirs)
                {
                    if (token.IsCancellationRequested) return;
                    try
                    {
                        if (ignoredPaths != null && ignoredPaths.Count > 0 && ignoredPaths.Contains(NormalizeIgnorePath(gameDir)))
                        {
                            ignoredSkipped++;
                            continue;
                        }

                        var di = new DirectoryInfo(gameDir);
                        if ((di.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                            continue;

                        string folderName = di.Name;
                        if (activeDirs.Contains(folderName))
                            continue;

                        // Steamworks Shared, Steam Controller Configs vb. ortak sistem klasörlerini koru
                        if (folderName.IndexOf("Steamworks", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            folderName.IndexOf("Steam Controller", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            folderName.IndexOf("Redist", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            folderName.IndexOf("Proton", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            folderName.IndexOf("SteamLinuxRuntime", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        DateTime lastMod = di.LastWriteTime;
                        long size = CalculateDirectorySizeSafe(gameDir, token, ref lastMod);

                        output.Add(new RemnantItem
                        {
                            IsSelected = false,
                            Name = folderName,
                            FullPath = gameDir,
                            Category = RemnantCategory.Folder,
                            SourceLocation = "Steam (Sahipsiz)",
                            SizeBytes = size,
                            LastModified = lastMod,
                            HasSaveWarning = false,
                            Reason = "Steam steamapps\\common altında .acf manifesti bulunmayan sahipsiz oyun klasörü"
                        });
                    }
                    catch { }
                }
            }
        }

        private void ScanRegistrySoftwareForRemnants(
            RegistryHive hive,
            RegistryView view,
            string hiveTag,
            string hiveDisplayRoot,
            string softwareSubKey,
            SystemInventory inv,
            HashSet<string> ignoredPaths,
            ref int ignoredSkipped,
            List<RemnantItem> output,
            CancellationToken token)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var swKey = baseKey.OpenSubKey(softwareSubKey, false))
                {
                    if (swKey == null) return;

                    foreach (var subName in swKey.GetSubKeyNames())
                    {
                        if (token.IsCancellationRequested) return;
                        if (IsProtectedOrActive(subName, inv)) continue;

                        string fullRegPath = string.Format("{0}\\{1}\\{2}", hiveDisplayRoot, softwareSubKey, subName);
                        if (ignoredPaths != null && ignoredPaths.Count > 0 && ignoredPaths.Contains(NormalizeIgnorePath(fullRegPath)))
                        {
                            ignoredSkipped++;
                            continue;
                        }

                        output.Add(new RemnantItem
                        {
                            IsSelected = false,
                            Name = subName,
                            FullPath = fullRegPath,
                            Category = RemnantCategory.Registry,
                            SourceLocation = string.Format("Registry ({0})", hiveTag),
                            SizeBytes = 0,
                            LastModified = DateTime.MinValue,
                            HasSaveWarning = false,
                            Reason = "Aktif envanterde eşleşmeyen Kayıt Defteri anahtarı (silmeden önce .reg yedeği alınır)",
                            RegistryHiveName = hiveTag,
                            RegistrySubKeyPath = softwareSubKey + "\\" + subName
                        });
                    }
                }
            }
            catch { }
        }

        private bool DirectoryContainsActiveBinaries(string dirPath, CancellationToken token)
        {
            var stack = new Stack<string>();
            stack.Push(dirPath);
            int visitedDirs = 0;

            while (stack.Count > 0 && visitedDirs < 200)
            {
                if (token.IsCancellationRequested) return true;
                string current = stack.Pop();
                visitedDirs++;

                try
                {
                    foreach (var file in Directory.EnumerateFiles(current))
                    {
                        string ext = Path.GetExtension(file);
                        if (!string.IsNullOrEmpty(ext) && ActiveBinaryExtensions.Contains(ext))
                        {
                            // Uninstall.exe tek başına kalmışsa aktif uygulama sayma
                            string fname = Path.GetFileName(file);
                            if (fname.IndexOf("unins", StringComparison.OrdinalIgnoreCase) >= 0)
                                continue;
                            return true;
                        }
                    }

                    foreach (var sub in Directory.EnumerateDirectories(current))
                    {
                        try
                        {
                            var attrs = File.GetAttributes(sub);
                            if ((attrs & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
                                stack.Push(sub);
                        }
                        catch { }
                    }
                }
                catch
                {
                    // Erişilemeyen klasörü güvenli tarafta kalarak aktif kabul et
                    return true;
                }
            }

            return false;
        }

        private long CalculateDirectorySizeSafe(string dirPath, CancellationToken token, ref DateTime latestWrite)
        {
            long total = 0;
            var stack = new Stack<string>();
            stack.Push(dirPath);
            int fileCount = 0;

            while (stack.Count > 0 && fileCount < 25000)
            {
                if (token.IsCancellationRequested) break;
                string current = stack.Pop();

                try
                {
                    var di = new DirectoryInfo(current);
                    if ((di.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        continue;

                    foreach (var fi in di.EnumerateFiles())
                    {
                        if (token.IsCancellationRequested) break;
                        fileCount++;
                        try
                        {
                            total += fi.Length;
                            if (fi.LastWriteTime > latestWrite)
                                latestWrite = fi.LastWriteTime;
                        }
                        catch { }
                    }

                    foreach (var sub in di.EnumerateDirectories())
                    {
                        if ((sub.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
                            stack.Push(sub.FullName);
                    }
                }
                catch { }
            }

            return total;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public int fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

        private const uint FO_DELETE = 0x0003;
        private const ushort FOF_SILENT = 0x0004;
        private const ushort FOF_NOCONFIRMATION = 0x0010;
        private const ushort FOF_ALLOWUNDO = 0x0040;
        private const ushort FOF_NOERRORUI = 0x0400;

        /// <summary>
        /// Aşama 3: Kullanıcı Onaylı Seçili Kalıntıları Güvenle Temizler (Otomatik Registry Yedeği + Opsiyonel Geri Dönüşüm Kutusu)
        /// </summary>
        public Task<RemnantCleanResult> CleanSelectedAsync(
            List<RemnantItem> selectedItems,
            Action<string> statusCallback,
            CancellationToken token)
        {
            return CleanSelectedAsync(selectedItems, true, statusCallback, token);
        }

        public async Task<RemnantCleanResult> CleanSelectedAsync(
            List<RemnantItem> selectedItems,
            bool sendFoldersToRecycleBin,
            Action<string> statusCallback,
            CancellationToken token)
        {
            return await Task.Run(() =>
            {
                var cleanResult = new RemnantCleanResult();
                cleanResult.UsedRecycleBin = sendFoldersToRecycleBin;
                if (selectedItems == null || selectedItems.Count == 0)
                    return cleanResult;

                bool hasRegistryItems = selectedItems.Any(i => i.Category == RemnantCategory.Registry);
                string regBackupDir = null;

                if (hasRegistryItems)
                {
                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                    regBackupDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"CoreCare\RegistryBackups",
                        timestamp);
                    try
                    {
                        Directory.CreateDirectory(regBackupDir);
                        cleanResult.RegistryBackupFolder = regBackupDir;
                        if (_engine != null)
                            _engine.WriteLog("INFO", "Registry yedekleme dizini oluşturuldu: " + regBackupDir);
                    }
                    catch (Exception ex)
                    {
                        if (_engine != null)
                            _engine.WriteLog("ERROR", "Registry yedek dizini oluşturulamadı: " + ex.Message);
                    }
                }

                int index = 0;
                foreach (var item in selectedItems)
                {
                    if (token.IsCancellationRequested)
                    {
                        if (_engine != null) _engine.WriteLog("WARN", "Kalıntı temizliği kullanıcı tarafından durduruldu.");
                        break;
                    }

                    index++;
                    ReportStatus(statusCallback, string.Format(AppLang.T("Temizleniyor [{0}/{1}]: {2}", "Cleaning [{0}/{1}]: {2}"), index, selectedItems.Count, item.Name));

                    if (item.Category == RemnantCategory.Registry)
                    {
                        bool ok = BackupAndDeleteRegistryKey(item, regBackupDir, token);
                        if (ok)
                        {
                            cleanResult.DeletedRegistryCount++;
                            cleanResult.SucceededItems.Add(item);
                        }
                        else
                        {
                            cleanResult.SkippedOrFailedCount++;
                        }
                    }
                    else
                    {
                        bool ok = sendFoldersToRecycleBin
                            ? MoveRemnantFolderToRecycleBinSafe(item)
                            : DeleteRemnantFolderSafe(item, token);
                        if (ok)
                        {
                            cleanResult.DeletedFolderCount++;
                            cleanResult.FreedBytes += item.SizeBytes;
                            cleanResult.SucceededItems.Add(item);
                        }
                        else
                        {
                            cleanResult.SkippedOrFailedCount++;
                        }
                    }
                }

                if (_engine != null)
                {
                    _engine.WriteLog("SUCCESS", string.Format(
                        AppLang.T(
                            "Kalıntı temizliği tamamlandı: {0} klasör ({1}, {2}), {3} Registry kaydı silindi. Atlanan/kilitli: {4}.",
                            "Remnant cleanup finished: {0} folders ({1}, {2}), {3} Registry keys deleted. Skipped/locked: {4}."),
                        cleanResult.DeletedFolderCount,
                        CleanUpEngine.FormatBytes(cleanResult.FreedBytes),
                        sendFoldersToRecycleBin ? AppLang.T("Geri Dönüşüm Kutusu", "Recycle Bin") : AppLang.T("Kalıcı Silme", "Permanent Delete"),
                        cleanResult.DeletedRegistryCount,
                        cleanResult.SkippedOrFailedCount));
                }

                return cleanResult;
            }, token);
        }

        private bool MoveRemnantFolderToRecycleBinSafe(RemnantItem item)
        {
            if (string.IsNullOrWhiteSpace(item.FullPath) || !Directory.Exists(item.FullPath))
                return false;

            try
            {
                string trimmedPath = item.FullPath.TrimEnd('\\');
                var shf = new SHFILEOPSTRUCT
                {
                    hwnd = IntPtr.Zero,
                    wFunc = FO_DELETE,
                    pFrom = trimmedPath + "\0\0",
                    pTo = null,
                    fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT),
                    fAnyOperationsAborted = 0,
                    hNameMappings = IntPtr.Zero,
                    lpszProgressTitle = null
                };

                int res = SHFileOperation(ref shf);
                if (res == 0 && shf.fAnyOperationsAborted == 0 && !Directory.Exists(trimmedPath))
                {
                    if (_engine != null)
                        _engine.WriteLog("SUCCESS", string.Format(
                            AppLang.T("Kalıntı Geri Dönüşüm Kutusuna taşındı: {0} ({1})", "Remnant moved to Recycle Bin: {0} ({1})"),
                            item.FullPath, item.SizeFormatted));
                    return true;
                }

                if (_engine != null)
                    _engine.WriteLog("WARN", string.Format(
                        AppLang.T("Geri Dönüşüm Kutusuna taşınamadı (kod {0}): {1}", "Failed to move to Recycle Bin (code {0}): {1}"),
                        res, item.FullPath));
                return false;
            }
            catch (Exception ex)
            {
                if (_engine != null)
                    _engine.WriteLog("WARN", string.Format(
                        AppLang.T("Geri Dönüşüm Kutusu hatası ({0}): {1}", "Recycle Bin error ({0}): {1}"),
                        item.FullPath, ex.Message));
                return false;
            }
        }

        private bool DeleteRemnantFolderSafe(RemnantItem item, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(item.FullPath) || !Directory.Exists(item.FullPath))
                return false;

            try
            {
                bool hasWarning = false;
                if (_engine != null)
                {
                    _engine.SmartDeleteDirectory(item.FullPath, ref hasWarning, token);
                }

                // Kök klasörü de sil (boşsa)
                try
                {
                    var di = new DirectoryInfo(item.FullPath);
                    di.Attributes = FileAttributes.Normal;
                    di.Delete(false);
                }
                catch { }

                if (_engine != null)
                {
                    if (!Directory.Exists(item.FullPath))
                    {
                        _engine.WriteLog("SUCCESS", string.Format(
                            AppLang.T("Kalıntı silindi: {0} ({1})", "Remnant deleted: {0} ({1})"),
                            item.FullPath, item.SizeFormatted));
                        return true;
                    }
                    else
                    {
                        _engine.WriteLog("WARN", string.Format(
                            AppLang.T("Kısmen temizlendi (kilitli dosya olabilir): {0}", "Partially cleaned (files may be locked): {0}"),
                            item.FullPath));
                        return true;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                if (_engine != null)
                    _engine.WriteLog("WARN", string.Format(
                        AppLang.T("Klasör silinemedi ({0}): {1}", "Could not delete folder ({0}): {1}"),
                        item.FullPath, ex.Message));
                return false;
            }
        }

        private bool BackupAndDeleteRegistryKey(RemnantItem item, string backupDir, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(backupDir) || !Directory.Exists(backupDir))
            {
                if (_engine != null)
                    _engine.WriteLog("WARN", AppLang.T(
                        "Registry yedeği alınamadığı için silme atlandı: ",
                        "Skipped deletion because Registry backup failed: ") + item.FullPath);
                return false;
            }

            try
            {
                string safeFileName = Regex.Replace(item.RegistryHiveName + "_" + item.Name, @"[^A-Za-z0-9_\-\.]", "_") + ".reg";
                string backupFilePath = Path.Combine(backupDir, safeFileName);

                // 1. Önce reg.exe export ile .reg yedeğini al
                string regArgs = string.Format("export \"{0}\" \"{1}\" /y", item.FullPath, backupFilePath);
                int exportExit = _engine != null ? _engine.RunCommandSync("reg.exe", regArgs, token) : -1;

                if (exportExit != 0 || !File.Exists(backupFilePath))
                {
                    if (_engine != null)
                        _engine.WriteLog("WARN", string.Format(
                            AppLang.T("Registry yedeği başarısız (kod {0}), güvenlik nedeniyle silme atlandı: {1}",
                                      "Registry backup failed (code {0}); deletion skipped for safety: {1}"),
                            exportExit, item.FullPath));
                    return false;
                }

                // 2. Yedek doğrulandıktan sonra anahtarı sil
                RegistryHive hive = item.RegistryHiveName == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                RegistryView view = item.RegistryHiveName == "HKCU" ? RegistryView.Default : RegistryView.Registry64;

                string parentPath;
                string leafKeyName = item.Name;
                if (item.RegistryHiveName == "HKCU")
                {
                    parentPath = "Software";
                }
                else if (item.RegistryHiveName == "HKLM32")
                {
                    parentPath = @"SOFTWARE\WOW6432Node";
                }
                else
                {
                    parentPath = "SOFTWARE";
                }

                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var parentKey = baseKey.OpenSubKey(parentPath, true))
                {
                    if (parentKey != null)
                    {
                        parentKey.DeleteSubKeyTree(leafKeyName, false);
                        if (_engine != null)
                            _engine.WriteLog("SUCCESS", string.Format(
                                AppLang.T("Registry kalıntısı yedeklendi ve silindi: {0} -> {1}",
                                          "Registry remnant backed up and deleted: {0} -> {1}"),
                                item.FullPath, safeFileName));
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                if (_engine != null)
                    _engine.WriteLog("WARN", string.Format(
                        AppLang.T("Registry silme uyarısı ({0}): {1}", "Registry deletion warning ({0}): {1}"),
                        item.FullPath, ex.Message));
            }
            return false;
        }

        private void ReportStatus(Action<string> statusCallback, string message)
        {
            if (statusCallback != null)
            {
                statusCallback(message);
            }
        }
    }
}
