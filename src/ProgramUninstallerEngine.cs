using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public class InstalledProgramItem
    {
        public string DisplayName { get; set; }
        public string DisplayVersion { get; set; }
        public string Publisher { get; set; }
        public string InstallLocation { get; set; }
        public string InstallDateRaw { get; set; }
        public long EstimatedSizeBytes { get; set; }
        public string UninstallString { get; set; }
        public string QuietUninstallString { get; set; }
        public string DisplayIcon { get; set; }
        public string RegistryHiveName { get; set; } // HKLM64, HKLM32, HKCU
        public string RegistrySubKeyPath { get; set; }
        public string RegistryKeyName { get; set; }
        public string ProductCode { get; set; }
        public string ArchitectureBadge { get; set; }

        public string FullRegistryPath
        {
            get
            {
                string root = RegistryHiveName == "HKCU" ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE";
                return root + "\\" + RegistrySubKeyPath;
            }
        }

        public string SizeFormatted
        {
            get
            {
                if (EstimatedSizeBytes <= 0) return "-";
                return CleanUpEngine.FormatBytes(EstimatedSizeBytes);
            }
        }

        public string InstallDateFormatted
        {
            get
            {
                if (string.IsNullOrWhiteSpace(InstallDateRaw) || InstallDateRaw.Length != 8)
                    return "-";
                DateTime dt;
                if (DateTime.TryParseExact(InstallDateRaw, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                    return dt.ToString("dd.MM.yyyy");
                return "-";
            }
        }

        public DateTime InstallDateSortValue
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(InstallDateRaw) && InstallDateRaw.Length == 8)
                {
                    DateTime dt;
                    if (DateTime.TryParseExact(InstallDateRaw, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                        return dt;
                }
                return DateTime.MinValue;
            }
        }

        public string PublisherDisplay
        {
            get
            {
                return string.IsNullOrWhiteSpace(Publisher)
                    ? AppLang.T("Bilinmeyen Yayıncı", "Unknown Publisher")
                    : Publisher;
            }
        }

        public string VersionBadge
        {
            get
            {
                return string.IsNullOrWhiteSpace(DisplayVersion) ? "" : ("v" + DisplayVersion.Trim().TrimStart('v', 'V'));
            }
        }

        public bool HasVersionBadge
        {
            get { return !string.IsNullOrWhiteSpace(DisplayVersion); }
        }

        public bool CanOpenFolder
        {
            get { return !string.IsNullOrWhiteSpace(InstallLocation) && Directory.Exists(InstallLocation); }
        }

        public string OpenFolderTooltip
        {
            get
            {
                return CanOpenFolder
                    ? AppLang.T("Kurulum klasörünü Explorer'da aç", "Open installation folder in Explorer")
                    : AppLang.T("Kurulum klasörü tespit edilemedi", "Installation folder not available");
            }
        }

        public string ForceScanTooltip
        {
            get
            {
                return AppLang.T(
                    "Kaldırıcıyı çalıştırmadan bu programa ait dosya ve Registry artıklarını tara",
                    "Scan leftover files and Registry entries for this app without running its uninstaller");
            }
        }

        public string UninstallButtonText
        {
            get { return AppLang.T("🗑️ Kaldır", "🗑️ Uninstall"); }
        }
    }

    public enum UninstallerLeftoverKind
    {
        Folder,
        File,
        Shortcut,
        RegistryKey,
        RegistryValue,
        ScheduledTask,
        WindowsService
    }

    public class UninstallerLeftoverItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

        public UninstallerLeftoverKind Kind { get; set; }
        public string Name { get; set; }
        public string FullPath { get; set; }
        public string DetailText { get; set; }
        public long SizeBytes { get; set; }
        public bool HasSaveWarning { get; set; }

        public string RegistryHiveName { get; set; } // HKCU, HKLM64, HKLM32
        public string RegistrySubKeyPath { get; set; }
        public string RegistryValueName { get; set; }
        public string ServiceOrTaskName { get; set; }

        public string KindBadgeText
        {
            get
            {
                switch (Kind)
                {
                    case UninstallerLeftoverKind.Folder:
                        return HasSaveWarning ? AppLang.T("Belge/Save", "Doc/Save") : AppLang.T("Klasör", "Folder");
                    case UninstallerLeftoverKind.File:
                        return AppLang.T("Dosya", "File");
                    case UninstallerLeftoverKind.Shortcut:
                        return AppLang.T("Kısayol", "Shortcut");
                    case UninstallerLeftoverKind.RegistryKey:
                        return "Registry Key";
                    case UninstallerLeftoverKind.RegistryValue:
                        return "Registry Val";
                    case UninstallerLeftoverKind.ScheduledTask:
                        return AppLang.T("Zamanlı Görev", "Task");
                    case UninstallerLeftoverKind.WindowsService:
                        return AppLang.T("Servis", "Service");
                    default:
                        return "Item";
                }
            }
        }

        public string SizeFormatted
        {
            get
            {
                if (Kind == UninstallerLeftoverKind.RegistryKey ||
                    Kind == UninstallerLeftoverKind.RegistryValue ||
                    Kind == UninstallerLeftoverKind.ScheduledTask ||
                    Kind == UninstallerLeftoverKind.WindowsService)
                {
                    return AppLang.T("Sistem Öğesi", "System Entry");
                }
                if (SizeBytes <= 0) return AppLang.T("0 B", "0 B");
                return CleanUpEngine.FormatBytes(SizeBytes);
            }
        }

        public string WarningText
        {
            get { return HasSaveWarning ? AppLang.T("⚠️ Save / Belge İçerebilir", "⚠️ May Contain Saves / Docs") : ""; }
        }

        public bool CanOpenLocation
        {
            get
            {
                if (Kind == UninstallerLeftoverKind.Folder)
                    return !string.IsNullOrWhiteSpace(FullPath) && Directory.Exists(FullPath);
                if (Kind == UninstallerLeftoverKind.File || Kind == UninstallerLeftoverKind.Shortcut)
                    return !string.IsNullOrWhiteSpace(FullPath) && File.Exists(FullPath);
                return false;
            }
        }

        public string OpenLocationTooltip
        {
            get { return AppLang.T("Konumu Explorer'da aç", "Open location in Explorer"); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class UninstallerCleanResult
    {
        public int DeletedFilesOrFolders { get; set; }
        public int DeletedShortcuts { get; set; }
        public int DeletedRegistryItems { get; set; }
        public int DeletedServicesOrTasks { get; set; }
        public int SkippedOrFailed { get; set; }
        public long FreedBytes { get; set; }
        public string RegistryBackupFolder { get; set; }
        public HashSet<UninstallerLeftoverItem> SucceededItems { get; private set; }

        public UninstallerCleanResult()
        {
            SucceededItems = new HashSet<UninstallerLeftoverItem>();
        }
    }

    public class ProgramUninstallerEngine
    {
        private const string UninstallRegSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        private static readonly HashSet<string> SharedOrProtectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft", "Windows", "WindowsApps", "Windows NT", "Common Files", "Program Files", "Program Files (x86)",
            "ProgramData", "AppData", "Local", "Roaming", "LocalLow", "Users", "Temp", "Tmp", "Documents", "Saved Games",
            "Desktop", "Downloads", "System32", "SysWOW64", "WinSxS", "Installer", "Package Cache", "Packages",
            "Google", "Adobe", "NVIDIA", "NVIDIA Corporation", "AMD", "ATI", "Intel", "Intel Corporation",
            "Valve", "Steam", "Epic Games", "Electronic Arts", "EA", "Ubisoft", "Riot Games", "Blizzard", "Blizzard Entertainment",
            "GOG.com", "JetBrains", "Oracle", "Java", "Realtek", "Razer", "Corsair", "Logitech", "SteelSeries", "ASUS",
            "CoreCare", "CorePulse", "LuckyStrike", "WinRAR", "7-Zip", "Git", "Python", "dotnet", "Mozilla", "BraveSoftware"
        };

        private static readonly HashSet<string> GenericSuffixWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "app", "application", "x64", "x86", "64-bit", "32-bit", "bit", "win64", "win32", "setup", "edition", "pro", "free"
        };

        private readonly CleanUpEngine _engine;

        public ProgramUninstallerEngine(CleanUpEngine engine)
        {
            _engine = engine;
        }

        public async Task<List<InstalledProgramItem>> LoadInstalledProgramsAsync()
        {
            return await Task.Run(() =>
            {
                var raw = new List<InstalledProgramItem>();
                ReadUninstallHive(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64", "x64", raw);
                ReadUninstallHive(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM32", "x86", raw);
                ReadUninstallHive(RegistryHive.CurrentUser, RegistryView.Default, "HKCU", "User", raw);

                var deduped = new Dictionary<string, InstalledProgramItem>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in raw)
                {
                    string key = (item.DisplayName ?? "").Trim() + "|" + (item.Publisher ?? "").Trim() + "|" + (item.InstallLocation ?? "").Trim();
                    InstalledProgramItem existing;
                    if (!deduped.TryGetValue(key, out existing))
                    {
                        deduped[key] = item;
                    }
                    else
                    {
                        int scoreNew = (item.EstimatedSizeBytes > 0 ? 2 : 0) + (!string.IsNullOrWhiteSpace(item.InstallLocation) ? 2 : 0) + (!string.IsNullOrWhiteSpace(item.DisplayVersion) ? 1 : 0);
                        int scoreOld = (existing.EstimatedSizeBytes > 0 ? 2 : 0) + (!string.IsNullOrWhiteSpace(existing.InstallLocation) ? 2 : 0) + (!string.IsNullOrWhiteSpace(existing.DisplayVersion) ? 1 : 0);
                        if (scoreNew > scoreOld)
                            deduped[key] = item;
                    }
                }

                var result = deduped.Values.ToList();
                result.Sort(delegate(InstalledProgramItem a, InstalledProgramItem b)
                {
                    return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                });
                return result;
            });
        }

        private void ReadUninstallHive(
            RegistryHive hive,
            RegistryView view,
            string hiveName,
            string archLabel,
            List<InstalledProgramItem> output)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var uninstallKey = baseKey.OpenSubKey(UninstallRegSubKey, false))
                {
                    if (uninstallKey == null) return;
                    foreach (string subName in uninstallKey.GetSubKeyNames())
                    {
                        try
                        {
                            using (var sub = uninstallKey.OpenSubKey(subName, false))
                            {
                                if (sub == null) continue;

                                object sysComp = sub.GetValue("SystemComponent");
                                if (sysComp is int && ((int)sysComp) == 1) continue;

                                string parentKeyName = sub.GetValue("ParentKeyName") as string;
                                if (!string.IsNullOrWhiteSpace(parentKeyName)) continue;

                                string releaseType = sub.GetValue("ReleaseType") as string;
                                if (!string.IsNullOrWhiteSpace(releaseType))
                                {
                                    if (releaseType.IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        releaseType.IndexOf("Hotfix", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        releaseType.IndexOf("Security", StringComparison.OrdinalIgnoreCase) >= 0)
                                        continue;
                                }

                                string displayName = (sub.GetValue("DisplayName") as string ?? "").Trim();
                                if (string.IsNullOrWhiteSpace(displayName)) continue;

                                string uninstallStr = (sub.GetValue("UninstallString") as string ?? "").Trim();
                                string quietUninstallStr = (sub.GetValue("QuietUninstallString") as string ?? "").Trim();
                                if (string.IsNullOrWhiteSpace(uninstallStr) && string.IsNullOrWhiteSpace(quietUninstallStr))
                                    continue;

                                string version = (sub.GetValue("DisplayVersion") as string ?? "").Trim();
                                string publisher = (sub.GetValue("Publisher") as string ?? "").Trim();
                                string installLoc = CleanFolderPath(sub.GetValue("InstallLocation") as string);
                                string displayIcon = (sub.GetValue("DisplayIcon") as string ?? "").Trim();
                                string installDate = (sub.GetValue("InstallDate") as string ?? "").Trim();

                                long estSizeBytes = 0;
                                object estVal = sub.GetValue("EstimatedSize");
                                if (estVal is int) estSizeBytes = ((long)(int)estVal) * 1024L;
                                else if (estVal is long) estSizeBytes = ((long)estVal) * 1024L;

                                if (string.IsNullOrWhiteSpace(installLoc))
                                    installLoc = InferInstallLocation(displayIcon, uninstallStr);

                                string productCode = ExtractMsiGuid(subName);
                                if (string.IsNullOrEmpty(productCode))
                                    productCode = ExtractMsiGuid(uninstallStr);

                                string badge = !string.IsNullOrEmpty(productCode) ? ("MSI • " + archLabel) : archLabel;
                                string fullSubPath = hiveName == "HKLM32"
                                    ? @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\" + subName
                                    : UninstallRegSubKey + @"\" + subName;

                                output.Add(new InstalledProgramItem
                                {
                                    DisplayName = displayName,
                                    DisplayVersion = version,
                                    Publisher = publisher,
                                    InstallLocation = installLoc,
                                    InstallDateRaw = installDate,
                                    EstimatedSizeBytes = estSizeBytes,
                                    UninstallString = uninstallStr,
                                    QuietUninstallString = quietUninstallStr,
                                    DisplayIcon = displayIcon,
                                    RegistryHiveName = hiveName,
                                    RegistrySubKeyPath = fullSubPath,
                                    RegistryKeyName = subName,
                                    ProductCode = productCode,
                                    ArchitectureBadge = badge
                                });
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static string ExtractMsiGuid(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            Match m = Regex.Match(text, @"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}");
            return m.Success ? m.Value.ToUpperInvariant() : "";
        }

        private static string CleanFolderPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim().Trim('"');
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            s = s.TrimEnd('\\');
            return IsSafeInstallLocationCandidate(s) ? s : "";
        }

        private static string InferInstallLocation(string displayIcon, string uninstallStr)
        {
            foreach (string candidate in new string[] { displayIcon, uninstallStr })
            {
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                string exe;
                string args;
                if (TryParseExecutablePathOnly(candidate, out exe))
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(exe);
                        if (IsSafeInstallLocationCandidate(dir))
                            return dir;
                    }
                    catch { }
                }
                else
                {
                    TryParseUninstallCommand(candidate, out exe, out args);
                    if (!string.IsNullOrWhiteSpace(exe))
                    {
                        try
                        {
                            string dir = Path.GetDirectoryName(exe);
                            if (IsSafeInstallLocationCandidate(dir))
                                return dir;
                        }
                        catch { }
                    }
                }
            }
            return "";
        }

        private static bool TryParseExecutablePathOnly(string raw, out string exePath)
        {
            exePath = "";
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                if (end > 1) s = s.Substring(1, end - 1);
            }
            int commaIdx = s.LastIndexOf(',');
            if (commaIdx > 2 && commaIdx > s.Length - 6)
                s = s.Substring(0, commaIdx);
            s = s.Trim().Trim('"');
            if (s.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (File.Exists(s))
            {
                exePath = s;
                return true;
            }
            return false;
        }

        private static bool IsSafeInstallLocationCandidate(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string trimmed = dir.Trim().TrimEnd('\\');
            if (trimmed.Length < 4 || !Path.IsPathRooted(trimmed)) return false;
            string root = (Path.GetPathRoot(trimmed) ?? "").TrimEnd('\\');
            if (string.Equals(trimmed, root, StringComparison.OrdinalIgnoreCase)) return false;

            string lower = trimmed.ToLowerInvariant();
            if (lower == Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).ToLowerInvariant() ||
                lower == Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).ToLowerInvariant() ||
                lower == Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).ToLowerInvariant() ||
                lower == Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).ToLowerInvariant() ||
                lower == Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).ToLowerInvariant() ||
                lower == Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant())
                return false;

            if (lower.IndexOf(@"\windows\system32", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(@"\windows\syswow64", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(@"\windows\installer", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(@"\appdata\local\temp", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf(@"\package cache\", StringComparison.Ordinal) >= 0)
                return false;

            string leaf = Path.GetFileName(trimmed) ?? "";
            if (SharedOrProtectedNames.Contains(leaf)) return false;
            return true;
        }

        public static bool TryParseUninstallCommand(string rawCommand, out string fileName, out string arguments)
        {
            fileName = "";
            arguments = "";
            if (string.IsNullOrWhiteSpace(rawCommand)) return false;

            string cmd = rawCommand.Trim();
            try { cmd = Environment.ExpandEnvironmentVariables(cmd); } catch { }

            // Handle direct .msi file path
            string unquoted = cmd.Trim('"');
            if (unquoted.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) && !unquoted.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase))
            {
                fileName = "msiexec.exe";
                arguments = string.Format("/x \"{0}\"", unquoted);
                return true;
            }

            if (cmd.StartsWith("\""))
            {
                int close = cmd.IndexOf('"', 1);
                if (close > 1)
                {
                    fileName = cmd.Substring(1, close - 1).Trim();
                    arguments = cmd.Substring(close + 1).Trim();
                }
            }
            else
            {
                // Unquoted command that might contain spaces (e.g. C:\Program Files\App\unins000.exe /SILENT)
                Match extMatch = Regex.Match(cmd, @"^(.+?\.(?:exe|msi|bat|cmd))(?:\s+(.*))?$", RegexOptions.IgnoreCase);
                if (extMatch.Success)
                {
                    fileName = extMatch.Groups[1].Value.Trim();
                    arguments = extMatch.Groups[2].Success ? extMatch.Groups[2].Value.Trim() : "";
                }
                else
                {
                    int sp = cmd.IndexOf(' ');
                    if (sp > 0)
                    {
                        fileName = cmd.Substring(0, sp).Trim();
                        arguments = cmd.Substring(sp + 1).Trim();
                    }
                    else
                    {
                        fileName = cmd;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(fileName)) return false;

            // If installer registered MsiExec.exe /I{GUID}, switch /I -> /X so uninstall triggers directly
            string leafExe = Path.GetFileName(fileName) ?? "";
            if (string.Equals(leafExe, "msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(leafExe, "msiexec", StringComparison.OrdinalIgnoreCase))
            {
                fileName = "msiexec.exe";
                if (!string.IsNullOrWhiteSpace(arguments))
                    arguments = Regex.Replace(arguments, @"(?i)(^|\s)/I(?=\{|[A-Za-z0-9])", "$1/X");
            }

            return true;
        }

        public bool IsUninstallRegistryKeyPresent(InstalledProgramItem app)
        {
            if (app == null || string.IsNullOrWhiteSpace(app.RegistrySubKeyPath)) return false;
            try
            {
                RegistryHive hive = app.RegistryHiveName == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                RegistryView view = app.RegistryHiveName == "HKCU"
                    ? RegistryView.Default
                    : (app.RegistryHiveName == "HKLM32" ? RegistryView.Registry32 : RegistryView.Registry64);
                string openPath = app.RegistryHiveName == "HKLM32"
                    ? UninstallRegSubKey + @"\" + app.RegistryKeyName
                    : app.RegistrySubKeyPath;
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var sub = baseKey.OpenSubKey(openPath, false))
                {
                    return sub != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> RunBuiltInUninstallerAsync(
            InstalledProgramItem app,
            Action<string> statusCallback,
            CancellationToken token)
        {
            if (app == null) return false;
            string rawCmd = !string.IsNullOrWhiteSpace(app.UninstallString) ? app.UninstallString : app.QuietUninstallString;
            string exe;
            string args;
            if (!TryParseUninstallCommand(rawCmd, out exe, out args))
                return false;

            return await Task.Run(() =>
            {
                ReportStatus(statusCallback, string.Format(
                    AppLang.T("Program kaldırıcısı başlatılıyor: {0}...", "Launching uninstaller: {0}..."),
                    app.DisplayName));
                if (_engine != null)
                    _engine.WriteLog("INFO", string.Format("Running built-in uninstaller for {0}: {1} {2}", app.DisplayName, exe, args));

                var sw = Stopwatch.StartNew();
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args ?? "",
                    UseShellExecute = true
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return false;
                    while (!proc.WaitForExit(300))
                    {
                        if (token.IsCancellationRequested)
                            return false;
                    }
                    sw.Stop();

                    // Inno/NSIS wrappers often fork a temp helper and exit immediately.
                    if (sw.ElapsedMilliseconds < 2500 && IsUninstallRegistryKeyPresent(app))
                    {
                        ReportStatus(statusCallback, AppLang.T(
                            "Arka plan kaldırıcı süreci bekleniyor...",
                            "Waiting for child uninstaller process to complete..."));
                        for (int i = 0; i < 30; i++)
                        {
                            if (token.IsCancellationRequested) break;
                            Thread.Sleep(500);
                            if (!IsUninstallRegistryKeyPresent(app))
                                break;
                        }
                    }
                    return proc.ExitCode == 0 || !IsUninstallRegistryKeyPresent(app);
                }
            }, token);
        }

        public async Task<List<UninstallerLeftoverItem>> ScanProgramLeftoversAsync(
            InstalledProgramItem app,
            Action<string> statusCallback,
            CancellationToken token)
        {
            return await Task.Run(() =>
            {
                var found = new List<UninstallerLeftoverItem>();
                var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (app == null) return found;

                string cleanName = NormalizeAppMatchName(app.DisplayName);
                string cleanPub = NormalizePublisherName(app.Publisher);
                string folderLeaf = !string.IsNullOrWhiteSpace(app.InstallLocation) ? Path.GetFileName(app.InstallLocation.TrimEnd('\\')) : "";
                string installLoc = !string.IsNullOrWhiteSpace(app.InstallLocation) ? app.InstallLocation.TrimEnd('\\') : "";

                var matchNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (IsValidSpecificTerm(cleanName)) matchNames.Add(cleanName);
                if (IsValidSpecificTerm(app.DisplayName)) matchNames.Add((app.DisplayName ?? "").Trim());
                if (IsValidSpecificTerm(folderLeaf)) matchNames.Add(folderLeaf);

                // 1. Residual InstallLocation directory
                ReportStatus(statusCallback, AppLang.T("Kurulum klasörü taranıyor...", "Scanning installation folder..."));
                if (!string.IsNullOrWhiteSpace(installLoc) && IsSafeInstallLocationCandidate(installLoc) && Directory.Exists(installLoc))
                {
                    AddFolderLeftover(found, seenPaths, installLoc,
                        AppLang.T("Kurulum klasörü", "Installation directory"), false, token);
                }

                // 2. Standard Program / AppData / ProgramData / Temp locations
                ReportStatus(statusCallback, AppLang.T("AppData, Program Files ve ProgramData taranıyor...", "Scanning AppData, Program Files, and ProgramData..."));
                var standardRoots = new List<string>();
                TryAddRoot(standardRoots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
                TryAddRoot(standardRoots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
                TryAddRoot(standardRoots, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
                TryAddRoot(standardRoots, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                string localPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
                TryAddRoot(standardRoots, localPrograms);
                string localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow");
                TryAddRoot(standardRoots, localLow);
                TryAddRoot(standardRoots, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
                TryAddRoot(standardRoots, Path.GetTempPath().TrimEnd('\\'));

                foreach (string root in standardRoots)
                {
                    if (token.IsCancellationRequested) break;
                    ScanRootForAppDirectories(root, matchNames, cleanPub, cleanName, false,
                        AppLang.T("Uygulama veri/program kalıntısı", "Application data/program leftover"),
                        found, seenPaths, token);
                }

                // 3. Documents & Saved Games (marked with save warning, unselected by default!)
                ReportStatus(statusCallback, AppLang.T("Belgeler ve Saved Games taranıyor...", "Scanning Documents and Saved Games..."));
                var docRoots = new List<string>();
                TryAddRoot(docRoots, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                TryAddRoot(docRoots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games"));
                foreach (string docRoot in docRoots)
                {
                    if (token.IsCancellationRequested) break;
                    ScanRootForAppDirectories(docRoot, matchNames, cleanPub, cleanName, true,
                        AppLang.T("Kullanıcı belgesi / kayıt kalıntısı", "User document / save leftover"),
                        found, seenPaths, token);
                }

                // 4. Desktop & Start Menu shortcuts pointing to InstallLocation or matching exact app name
                ReportStatus(statusCallback, AppLang.T("Kısayollar taranıyor...", "Scanning Desktop and Start Menu shortcuts..."));
                ScanShortcuts(installLoc, matchNames, found, seenPaths, token);

                // 5. Residual Uninstall Registry key + Software keys + Run/AppPaths/MuiCache values
                ReportStatus(statusCallback, AppLang.T("Registry artıkları taranıyor...", "Scanning Registry leftovers..."));
                ScanRegistryLeftovers(app, cleanPub, cleanName, matchNames, installLoc, found, seenPaths, token);

                // 6. Services & Scheduled Tasks explicitly referencing InstallLocation
                if (!string.IsNullOrWhiteSpace(installLoc) && IsSafeInstallLocationCandidate(installLoc))
                {
                    ReportStatus(statusCallback, AppLang.T("Servisler ve Zamanlanmış Görevler kontrol ediliyor...", "Checking Windows Services and Scheduled Tasks..."));
                    ScanTasksAndServices(installLoc, found, seenPaths, token);
                }

                found.Sort(delegate(UninstallerLeftoverItem a, UninstallerLeftoverItem b)
                {
                    int k = a.Kind.CompareTo(b.Kind);
                    return k != 0 ? k : b.SizeBytes.CompareTo(a.SizeBytes);
                });

                return found;
            }, token);
        }

        private void ScanRootForAppDirectories(
            string root,
            HashSet<string> matchNames,
            string cleanPub,
            string cleanName,
            bool hasSaveWarning,
            string detailLabel,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;

            foreach (string term in matchNames)
            {
                if (token.IsCancellationRequested) break;
                string direct = Path.Combine(root, term);
                if (Directory.Exists(direct))
                    AddFolderLeftover(found, seenPaths, direct, detailLabel, hasSaveWarning, token);
            }

            if (IsValidSpecificTerm(cleanPub) && IsValidSpecificTerm(cleanName))
            {
                string nested = Path.Combine(Path.Combine(root, cleanPub), cleanName);
                if (Directory.Exists(nested))
                    AddFolderLeftover(found, seenPaths, nested, detailLabel, hasSaveWarning, token);
            }
        }

        private void AddFolderLeftover(
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            string path,
            string detail,
            bool hasSaveWarning,
            CancellationToken token)
        {
            string normalized = path.TrimEnd('\\');
            string leaf = Path.GetFileName(normalized) ?? "";
            if (SharedOrProtectedNames.Contains(leaf)) return;
            if (!seenPaths.Add(normalized)) return;

            long size = SafeDirectorySize(normalized, token);
            found.Add(new UninstallerLeftoverItem
            {
                IsSelected = !hasSaveWarning,
                Kind = UninstallerLeftoverKind.Folder,
                Name = leaf,
                FullPath = normalized,
                DetailText = detail + " • " + normalized,
                SizeBytes = size,
                HasSaveWarning = hasSaveWarning
            });
        }

        private void ScanShortcuts(
            string installLoc,
            HashSet<string> matchNames,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            CancellationToken token)
        {
            var roots = new List<string>();
            TryAddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            TryAddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
            TryAddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.Programs));
            TryAddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));

            foreach (string root in roots)
            {
                if (token.IsCancellationRequested) break;
                var stack = new Stack<string>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    if (token.IsCancellationRequested) break;
                    string cur = stack.Pop();
                    try
                    {
                        foreach (string sub in Directory.EnumerateDirectories(cur))
                        {
                            try
                            {
                                var di = new DirectoryInfo(sub);
                                if ((di.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
                                    stack.Push(sub);
                            }
                            catch { }
                        }
                    }
                    catch { }

                    try
                    {
                        foreach (string lnk in Directory.EnumerateFiles(cur, "*.lnk"))
                        {
                            if (token.IsCancellationRequested) break;
                            try
                            {
                                string target = ShortcutSyncService.ReadShortcutTarget(lnk);
                                bool targetMatch = !string.IsNullOrWhiteSpace(installLoc) &&
                                                   !string.IsNullOrWhiteSpace(target) &&
                                                   target.IndexOf(installLoc, StringComparison.OrdinalIgnoreCase) >= 0;

                                string stem = Path.GetFileNameWithoutExtension(lnk) ?? "";
                                bool nameMatch = matchNames.Contains(stem);

                                if ((targetMatch || nameMatch) && seenPaths.Add(lnk))
                                {
                                    long sz = 0;
                                    try { sz = new FileInfo(lnk).Length; } catch { }
                                    found.Add(new UninstallerLeftoverItem
                                    {
                                        IsSelected = true,
                                        Kind = UninstallerLeftoverKind.Shortcut,
                                        Name = Path.GetFileName(lnk),
                                        FullPath = lnk,
                                        DetailText = AppLang.T("Kısayol (.lnk) • ", "Shortcut (.lnk) • ") + lnk,
                                        SizeBytes = sz
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
        }

        private void ScanRegistryLeftovers(
            InstalledProgramItem app,
            string cleanPub,
            string cleanName,
            HashSet<string> matchNames,
            string installLoc,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            CancellationToken token)
        {
            // A. Residual Uninstall Registry key itself
            if (IsUninstallRegistryKeyPresent(app))
            {
                string keyId = app.FullRegistryPath;
                if (seenPaths.Add(keyId))
                {
                    found.Add(new UninstallerLeftoverItem
                    {
                        IsSelected = true,
                        Kind = UninstallerLeftoverKind.RegistryKey,
                        Name = app.RegistryKeyName,
                        FullPath = app.FullRegistryPath,
                        DetailText = AppLang.T("Programlar Listesi (Uninstall) kaydı • ", "Programs List (Uninstall) entry • ") + app.FullRegistryPath,
                        RegistryHiveName = app.RegistryHiveName,
                        RegistrySubKeyPath = app.RegistrySubKeyPath
                    });
                }
            }

            // B. HKCU\Software, HKLM\SOFTWARE, HKLM\SOFTWARE\WOW6432Node exact app key or Publisher\App key
            ScanSoftwareHive(RegistryHive.CurrentUser, RegistryView.Default, "HKCU", "HKEY_CURRENT_USER", "Software", matchNames, cleanPub, cleanName, found, seenPaths, token);
            ScanSoftwareHive(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64", "HKEY_LOCAL_MACHINE", "SOFTWARE", matchNames, cleanPub, cleanName, found, seenPaths, token);
            ScanSoftwareHive(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM32", "HKEY_LOCAL_MACHINE", "SOFTWARE", matchNames, cleanPub, cleanName, found, seenPaths, token);

            // C. Run startup entries + MuiCache referencing InstallLocation
            if (!string.IsNullOrWhiteSpace(installLoc))
            {
                ScanRunValues(RegistryHive.CurrentUser, RegistryView.Default, "HKCU", "HKEY_CURRENT_USER", @"Software\Microsoft\Windows\CurrentVersion\Run", installLoc, found, seenPaths);
                ScanRunValues(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64", "HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", installLoc, found, seenPaths);
                ScanRunValues(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM32", "HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", installLoc, found, seenPaths);
                ScanMuiCacheValues(installLoc, found, seenPaths);
            }
        }

        private void ScanSoftwareHive(
            RegistryHive hive,
            RegistryView view,
            string hiveName,
            string rootPrefix,
            string softwarePath,
            HashSet<string> matchNames,
            string cleanPub,
            string cleanName,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            CancellationToken token)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var swKey = baseKey.OpenSubKey(softwarePath, false))
                {
                    if (swKey == null) return;
                    foreach (string term in matchNames)
                    {
                        if (token.IsCancellationRequested) break;
                        if (SharedOrProtectedNames.Contains(term)) continue;

                        using (var hit = swKey.OpenSubKey(term, false))
                        {
                            if (hit != null)
                            {
                                string subPath = (hiveName == "HKLM32" ? @"SOFTWARE\WOW6432Node\" : softwarePath + @"\") + term;
                                string fullReg = rootPrefix + @"\" + subPath;
                                if (seenPaths.Add(fullReg))
                                {
                                    found.Add(new UninstallerLeftoverItem
                                    {
                                        IsSelected = true,
                                        Kind = UninstallerLeftoverKind.RegistryKey,
                                        Name = term,
                                        FullPath = fullReg,
                                        DetailText = AppLang.T("Yazılım ayarları anahtarı • ", "Software configuration key • ") + fullReg,
                                        RegistryHiveName = hiveName,
                                        RegistrySubKeyPath = subPath
                                    });
                                }
                            }
                        }
                    }

                    if (IsValidSpecificTerm(cleanPub) && IsValidSpecificTerm(cleanName))
                    {
                        using (var pubKey = swKey.OpenSubKey(cleanPub, false))
                        {
                            if (pubKey != null)
                            {
                                using (var nested = pubKey.OpenSubKey(cleanName, false))
                                {
                                    if (nested != null)
                                    {
                                        string subPath = (hiveName == "HKLM32" ? @"SOFTWARE\WOW6432Node\" : softwarePath + @"\") + cleanPub + @"\" + cleanName;
                                        string fullReg = rootPrefix + @"\" + subPath;
                                        if (seenPaths.Add(fullReg))
                                        {
                                            found.Add(new UninstallerLeftoverItem
                                            {
                                                IsSelected = true,
                                                Kind = UninstallerLeftoverKind.RegistryKey,
                                                Name = cleanPub + "\\" + cleanName,
                                                FullPath = fullReg,
                                                DetailText = AppLang.T("Yayıncı altında yazılım anahtarı • ", "Vendor software subkey • ") + fullReg,
                                                RegistryHiveName = hiveName,
                                                RegistrySubKeyPath = subPath
                                            });
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void ScanRunValues(
            RegistryHive hive,
            RegistryView view,
            string hiveName,
            string rootPrefix,
            string subPath,
            string installLoc,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var key = baseKey.OpenSubKey(subPath, false))
                {
                    if (key == null) return;
                    string displaySubPath = hiveName == "HKLM32" ? subPath.Replace(@"SOFTWARE\", @"SOFTWARE\WOW6432Node\") : subPath;
                    foreach (string valName in key.GetValueNames())
                    {
                        string valData = key.GetValue(valName) as string;
                        if (!string.IsNullOrWhiteSpace(valData) && valData.IndexOf(installLoc, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string id = rootPrefix + @"\" + displaySubPath + "::" + valName;
                            if (seenPaths.Add(id))
                            {
                                found.Add(new UninstallerLeftoverItem
                                {
                                    IsSelected = true,
                                    Kind = UninstallerLeftoverKind.RegistryValue,
                                    Name = valName,
                                    FullPath = rootPrefix + @"\" + displaySubPath,
                                    DetailText = AppLang.T("Başlangıç Run değeri • ", "Startup Run value • ") + valName,
                                    RegistryHiveName = hiveName,
                                    RegistrySubKeyPath = displaySubPath,
                                    RegistryValueName = valName
                                });
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void ScanMuiCacheValues(string installLoc, List<UninstallerLeftoverItem> found, HashSet<string> seenPaths)
        {
            const string muiPath = @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache";
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(muiPath, false))
                {
                    if (key == null) return;
                    foreach (string valName in key.GetValueNames())
                    {
                        if (valName.IndexOf(installLoc, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string id = @"HKEY_CURRENT_USER\" + muiPath + "::" + valName;
                            if (seenPaths.Add(id))
                            {
                                found.Add(new UninstallerLeftoverItem
                                {
                                    IsSelected = true,
                                    Kind = UninstallerLeftoverKind.RegistryValue,
                                    Name = Path.GetFileName(valName.Split('.')[0] == valName ? valName : valName),
                                    FullPath = @"HKEY_CURRENT_USER\" + muiPath,
                                    DetailText = "MuiCache • " + valName,
                                    RegistryHiveName = "HKCU",
                                    RegistrySubKeyPath = muiPath,
                                    RegistryValueName = valName
                                });
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void ScanTasksAndServices(
            string installLoc,
            List<UninstallerLeftoverItem> found,
            HashSet<string> seenPaths,
            CancellationToken token)
        {
            // Services referencing InstallLocation
            try
            {
                using (var svcs = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services", false))
                {
                    if (svcs != null)
                    {
                        foreach (string svcName in svcs.GetSubKeyNames())
                        {
                            if (token.IsCancellationRequested) break;
                            try
                            {
                                using (var svc = svcs.OpenSubKey(svcName, false))
                                {
                                    string imgPath = svc != null ? (svc.GetValue("ImagePath") as string ?? "") : "";
                                    if (!string.IsNullOrWhiteSpace(imgPath) &&
                                        imgPath.IndexOf(installLoc, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                        imgPath.IndexOf(@"\windows\", StringComparison.OrdinalIgnoreCase) < 0)
                                    {
                                        string id = "SERVICE::" + svcName;
                                        if (seenPaths.Add(id))
                                        {
                                            found.Add(new UninstallerLeftoverItem
                                            {
                                                IsSelected = true,
                                                Kind = UninstallerLeftoverKind.WindowsService,
                                                Name = svcName,
                                                FullPath = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\" + svcName,
                                                DetailText = AppLang.T("Windows Servisi • ", "Windows Service • ") + imgPath.Trim(),
                                                RegistryHiveName = "HKLM64",
                                                RegistrySubKeyPath = @"SYSTEM\CurrentControlSet\Services\" + svcName,
                                                ServiceOrTaskName = svcName
                                            });
                                        }
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }

            // Scheduled Tasks referencing InstallLocation
            try
            {
                string tasksRoot = Path.Combine(CleanUpEngine.WindowsDirectory, @"System32\Tasks");
                if (Directory.Exists(tasksRoot))
                {
                    foreach (string taskFile in Directory.EnumerateFiles(tasksRoot, "*", SearchOption.TopDirectoryOnly))
                    {
                        if (token.IsCancellationRequested) break;
                        try
                        {
                            var doc = new XmlDocument();
                            doc.XmlResolver = null;
                            doc.Load(taskFile);
                            XmlNodeList cmdNodes = doc.GetElementsByTagName("Command");
                            for (int i = 0; i < cmdNodes.Count; i++)
                            {
                                string cmdText = cmdNodes[i].InnerText ?? "";
                                if (cmdText.IndexOf(installLoc, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    string taskName = Path.GetFileName(taskFile);
                                    string id = "TASK::" + taskName;
                                    if (seenPaths.Add(id))
                                    {
                                        found.Add(new UninstallerLeftoverItem
                                        {
                                            IsSelected = true,
                                            Kind = UninstallerLeftoverKind.ScheduledTask,
                                            Name = taskName,
                                            FullPath = taskFile,
                                            DetailText = AppLang.T("Zamanlanmış Görev • ", "Scheduled Task • ") + cmdText.Trim(),
                                            ServiceOrTaskName = taskName
                                        });
                                    }
                                    break;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        public async Task<UninstallerCleanResult> CleanLeftoversAsync(
            InstalledProgramItem app,
            List<UninstallerLeftoverItem> selected,
            Action<string> statusCallback,
            CancellationToken token)
        {
            return await Task.Run(() =>
            {
                var result = new UninstallerCleanResult();
                if (selected == null || selected.Count == 0) return result;

                bool needsRegBackup = selected.Any(i =>
                    i.Kind == UninstallerLeftoverKind.RegistryKey ||
                    i.Kind == UninstallerLeftoverKind.RegistryValue ||
                    i.Kind == UninstallerLeftoverKind.WindowsService);

                string backupDir = null;
                if (needsRegBackup)
                {
                    string safeApp = Regex.Replace(app != null ? (app.DisplayName ?? "App") : "App", @"[^A-Za-z0-9_\-\.]", "_");
                    if (safeApp.Length > 36) safeApp = safeApp.Substring(0, 36);
                    backupDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"CoreCare\RegistryBackups",
                        "Uninstall_" + safeApp + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
                    try
                    {
                        Directory.CreateDirectory(backupDir);
                        result.RegistryBackupFolder = backupDir;
                    }
                    catch { }
                }

                var backedUpPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int idx = 0;

                foreach (var item in selected)
                {
                    if (token.IsCancellationRequested) break;
                    idx++;
                    ReportStatus(statusCallback, string.Format(
                        AppLang.T("Temizleniyor [{0}/{1}]: {2}", "Cleaning [{0}/{1}]: {2}"),
                        idx, selected.Count, item.Name));

                    if (item.Kind == UninstallerLeftoverKind.RegistryKey)
                    {
                        if (BackupRegistryPath(item.FullPath, backupDir, backedUpPaths, token) && DeleteRegistrySubKey(item))
                        {
                            result.DeletedRegistryItems++;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                    else if (item.Kind == UninstallerLeftoverKind.RegistryValue)
                    {
                        if (BackupRegistryPath(item.FullPath, backupDir, backedUpPaths, token) && DeleteRegistryValue(item))
                        {
                            result.DeletedRegistryItems++;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                    else if (item.Kind == UninstallerLeftoverKind.WindowsService)
                    {
                        if (BackupRegistryPath(item.FullPath, backupDir, backedUpPaths, token) && DeleteService(item.ServiceOrTaskName, token))
                        {
                            result.DeletedServicesOrTasks++;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                    else if (item.Kind == UninstallerLeftoverKind.ScheduledTask)
                    {
                        if (DeleteScheduledTask(item.ServiceOrTaskName, token))
                        {
                            result.DeletedServicesOrTasks++;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                    else if (item.Kind == UninstallerLeftoverKind.Shortcut || item.Kind == UninstallerLeftoverKind.File)
                    {
                        string err;
                        if (LargeFileFinderWindow.TryDeleteFileDirect(item.FullPath, out err))
                        {
                            if (item.Kind == UninstallerLeftoverKind.Shortcut) result.DeletedShortcuts++;
                            else result.DeletedFilesOrFolders++;
                            result.FreedBytes += item.SizeBytes;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                    else if (item.Kind == UninstallerLeftoverKind.Folder)
                    {
                        if (DeleteFolderDirect(item.FullPath, token))
                        {
                            result.DeletedFilesOrFolders++;
                            result.FreedBytes += item.SizeBytes;
                            result.SucceededItems.Add(item);
                        }
                        else result.SkippedOrFailed++;
                    }
                }

                if (_engine != null)
                {
                    _engine.WriteLog("SUCCESS", string.Format(
                        AppLang.T(
                            "Program kaldırma temizliği ({0}): {1} klasör/dosya ({2}), {3} kısayol, {4} Registry, {5} görev/servis silindi.",
                            "Uninstaller cleanup ({0}): {1} folders/files ({2}), {3} shortcuts, {4} Registry items, {5} tasks/services removed."),
                        app != null ? app.DisplayName : "-",
                        result.DeletedFilesOrFolders,
                        CleanUpEngine.FormatBytes(result.FreedBytes),
                        result.DeletedShortcuts,
                        result.DeletedRegistryItems,
                        result.DeletedServicesOrTasks));
                }

                return result;
            }, token);
        }

        private bool BackupRegistryPath(string regPath, string backupDir, HashSet<string> alreadyBackedUp, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(backupDir) || !Directory.Exists(backupDir)) return false;
            if (alreadyBackedUp.Contains(regPath)) return true;

            string safe = Regex.Replace(regPath, @"[^A-Za-z0-9_\-\.]", "_");
            if (safe.Length > 72) safe = safe.Substring(safe.Length - 72);
            string regFile = Path.Combine(backupDir, safe + ".reg");
            string args = string.Format("export \"{0}\" \"{1}\" /y", regPath, regFile);
            int code = _engine != null ? _engine.RunCommandSync("reg.exe", args, token) : -1;
            if (code == 0 && File.Exists(regFile))
            {
                alreadyBackedUp.Add(regPath);
                return true;
            }
            return false;
        }

        private static bool DeleteRegistrySubKey(UninstallerLeftoverItem item)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(item.RegistrySubKeyPath)) return false;
                int lastSlash = item.RegistrySubKeyPath.LastIndexOf('\\');
                if (lastSlash <= 0) return false;
                string parent = item.RegistrySubKeyPath.Substring(0, lastSlash);
                string leaf = item.RegistrySubKeyPath.Substring(lastSlash + 1);

                RegistryHive hive = item.RegistryHiveName == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                RegistryView view = item.RegistryHiveName == "HKCU" ? RegistryView.Default : RegistryView.Registry64;
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var parentKey = baseKey.OpenSubKey(parent, true))
                {
                    if (parentKey == null) return false;
                    parentKey.DeleteSubKeyTree(leaf, false);
                    return true;
                }
            }
            catch { return false; }
        }

        private static bool DeleteRegistryValue(UninstallerLeftoverItem item)
        {
            try
            {
                RegistryHive hive = item.RegistryHiveName == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                RegistryView view = item.RegistryHiveName == "HKCU" ? RegistryView.Default : RegistryView.Registry64;
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var sub = baseKey.OpenSubKey(item.RegistrySubKeyPath, true))
                {
                    if (sub == null) return false;
                    sub.DeleteValue(item.RegistryValueName, false);
                    return true;
                }
            }
            catch { return false; }
        }

        private bool DeleteService(string serviceName, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(serviceName) || _engine == null) return false;
            _engine.RunCommandSync("sc.exe", string.Format("stop \"{0}\"", serviceName), token);
            return _engine.RunCommandSync("sc.exe", string.Format("delete \"{0}\"", serviceName), token) == 0;
        }

        private bool DeleteScheduledTask(string taskName, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(taskName) || _engine == null) return false;
            return _engine.RunCommandSync("schtasks.exe", string.Format("/Delete /TN \"{0}\" /F", taskName), token) == 0;
        }

        private bool DeleteFolderDirect(string path, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return false;
            try
            {
                bool warn = false;
                long beforeBytes = _engine != null ? _engine.TotalDeletedBytes : 0;
                if (_engine != null)
                    _engine.SmartDeleteDirectory(path, ref warn, token);
                try
                {
                    var di = new DirectoryInfo(path);
                    di.Attributes = FileAttributes.Normal;
                    di.Delete(false);
                }
                catch { }
                return !Directory.Exists(path) || (_engine != null && _engine.TotalDeletedBytes > beforeBytes);
            }
            catch { return false; }
        }

        private static string NormalizeAppMatchName(string displayName)
        {
            string s = (displayName ?? "").Trim();
            s = Regex.Replace(s, @"\s*\([^)]*(?:x64|x86|64-bit|32-bit|v?\d+\.\d+[^)]*)\)", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+v?\d+(?:\.\d+)+.*$", "", RegexOptions.IgnoreCase);
            return s.Trim();
        }

        private static string NormalizePublisherName(string publisher)
        {
            string s = (publisher ?? "").Trim();
            s = Regex.Replace(s, @",?\s*\b(?:Inc\.?|LLC|Ltd\.?|Corp\.?|Corporation|GmbH|Co\.?|S\.A\.|Software)\b\.?", "", RegexOptions.IgnoreCase);
            return s.Trim().Trim(',');
        }

        private static bool IsValidSpecificTerm(string term)
        {
            if (string.IsNullOrWhiteSpace(term)) return false;
            string t = term.Trim();
            if (t.Length < 4) return false;
            if (SharedOrProtectedNames.Contains(t)) return false;
            if (GenericSuffixWords.Contains(t)) return false;
            return true;
        }

        private static void TryAddRoot(List<string> roots, string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                roots.Add(path.TrimEnd('\\'));
        }

        private static long SafeDirectorySize(string dirPath, CancellationToken token)
        {
            long total = 0;
            try
            {
                var stack = new Stack<string>();
                stack.Push(dirPath);
                while (stack.Count > 0)
                {
                    if (token.IsCancellationRequested) break;
                    string cur = stack.Pop();
                    try
                    {
                        foreach (string sub in Directory.EnumerateDirectories(cur))
                        {
                            try
                            {
                                var di = new DirectoryInfo(sub);
                                if ((di.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
                                    stack.Push(sub);
                            }
                            catch { }
                        }
                    }
                    catch { }
                    try
                    {
                        foreach (string f in Directory.EnumerateFiles(cur))
                        {
                            try { total += new FileInfo(f).Length; } catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return total;
        }

        private static void ReportStatus(Action<string> statusCallback, string msg)
        {
            if (statusCallback != null)
                statusCallback(msg);
        }
    }
}
