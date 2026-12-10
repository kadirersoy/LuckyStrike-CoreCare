using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public enum StartupLocationType
    {
        HkcuRun,
        HklmRun,
        HklmRun32,
        UserStartupFolder,
        CommonStartupFolder,
        ScheduledTask
    }

    public class StartupEntry : INotifyPropertyChanged
    {
        public string Name { get; set; }
        public string Command { get; set; }
        public string ExecutablePath { get; set; }
        public string Publisher { get; set; }
        public StartupLocationType LocationType { get; set; }
        public string RegistryValueName { get; set; }
        public string TaskPath { get; set; }

        private bool _isEnabled = true;
        public bool IsEnabled
        {
            get { return _isEnabled; }
            set
            {
                if (_isEnabled != value)
                {
                    _isEnabled = value;
                    OnPropertyChanged("IsEnabled");
                    OnPropertyChanged("StatusText");
                    OnPropertyChanged("ToggleButtonText");
                    OnPropertyChanged("ApplyDotState");
                }
            }
        }

        private bool _isBusy = false;
        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                if (_isBusy != value)
                {
                    _isBusy = value;
                    OnPropertyChanged("IsBusy");
                    OnPropertyChanged("CanToggle");
                }
            }
        }

        public bool CanToggle
        {
            get { return !_isBusy; }
        }

        // Reuses ApplyStateToDotBrushConverter: Green = Enabled, Red = Disabled
        public DebloatApplyState ApplyDotState
        {
            get { return _isEnabled ? DebloatApplyState.Applied : DebloatApplyState.NotApplied; }
        }

        public string LocationBadgeText
        {
            get
            {
                switch (LocationType)
                {
                    case StartupLocationType.HkcuRun: return "HKCU Run";
                    case StartupLocationType.HklmRun: return "HKLM Run";
                    case StartupLocationType.HklmRun32: return "HKLM Run (32-bit)";
                    case StartupLocationType.UserStartupFolder: return AppLang.T("Kullanıcı Başlangıç", "User Startup");
                    case StartupLocationType.CommonStartupFolder: return AppLang.T("Ortak Başlangıç", "All Users Startup");
                    case StartupLocationType.ScheduledTask: return AppLang.T("Zamanlanmış Görev", "Scheduled Task");
                    default: return "";
                }
            }
        }

        public string DisplaySubtitle
        {
            get
            {
                string target = !string.IsNullOrEmpty(ExecutablePath) ? ExecutablePath : (Command ?? "");
                if (!string.IsNullOrEmpty(Publisher))
                    return string.Format("{0}  •  {1}", Publisher, target);
                return target;
            }
        }

        public string StatusText
        {
            get { return _isEnabled ? AppLang.T("Etkin", "Enabled") : AppLang.T("Devre Dışı", "Disabled"); }
        }

        public string ToggleButtonText
        {
            get { return _isEnabled ? AppLang.T("⏸ Devre Dışı Bırak", "⏸ Disable") : AppLang.T("▶ Etkinleştir", "▶ Enable"); }
        }

        public string DeleteButtonText
        {
            get { return AppLang.T("🗑️ Kaldır", "🗑️ Remove"); }
        }

        public string OpenFolderTooltip
        {
            get { return AppLang.T("Dosya konumunu aç", "Open file location"); }
        }

        public string OpenInRegeditTooltip
        {
            get { return AppLang.T("Kayıt Defteri'nde (Regedit) göster", "Open in Registry Editor"); }
        }

        public bool CanOpenRegistry
        {
            get
            {
                return LocationType == StartupLocationType.HkcuRun ||
                       LocationType == StartupLocationType.HklmRun ||
                       LocationType == StartupLocationType.HklmRun32;
            }
        }

        public string RegistryDisplayPath
        {
            get
            {
                if (LocationType == StartupLocationType.HkcuRun)
                    return @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
                if (LocationType == StartupLocationType.HklmRun)
                    return @"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Run";
                if (LocationType == StartupLocationType.HklmRun32)
                    return @"HKEY_LOCAL_MACHINE\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
                return "";
            }
        }

        public bool CanOpenFolder
        {
            get
            {
                if (string.IsNullOrWhiteSpace(ExecutablePath)) return false;
                try
                {
                    return File.Exists(ExecutablePath) || Directory.Exists(Path.GetDirectoryName(ExecutablePath));
                }
                catch { return false; }
            }
        }

        public void RefreshLocalizedTexts()
        {
            OnPropertyChanged("LocationBadgeText");
            OnPropertyChanged("StatusText");
            OnPropertyChanged("ToggleButtonText");
            OnPropertyChanged("DeleteButtonText");
            OnPropertyChanged("OpenFolderTooltip");
            OnPropertyChanged("OpenInRegeditTooltip");
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class StartupManager
    {
        private readonly CleanUpEngine _coreEngine;

        private const string RegRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RegRun32Path = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        private const string RegApprovedRun = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string RegApprovedRun32 = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
        private const string RegApprovedFolder = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        public StartupManager(CleanUpEngine coreEngine)
        {
            _coreEngine = coreEngine;
        }

        public async Task<List<StartupEntry>> ScanAllAsync()
        {
            return await Task.Run(() =>
            {
                var entries = new List<StartupEntry>();

                // 1. HKCU Run
                ScanRegistryRunKey(RegistryHive.CurrentUser, RegRunPath, RegApprovedRun, StartupLocationType.HkcuRun, entries);

                // 2. HKLM Run (64-bit)
                ScanRegistryRunKey(RegistryHive.LocalMachine, RegRunPath, RegApprovedRun, StartupLocationType.HklmRun, entries);

                // 3. HKLM WOW6432Node Run (32-bit)
                ScanRegistryRunKey(RegistryHive.LocalMachine, RegRun32Path, RegApprovedRun32, StartupLocationType.HklmRun32, entries);

                // 4. User Startup Folder
                string userStartup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                ScanStartupFolder(userStartup, RegistryHive.CurrentUser, StartupLocationType.UserStartupFolder, entries);

                // 5. Common Startup Folder
                string commonStartup = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
                ScanStartupFolder(commonStartup, RegistryHive.LocalMachine, StartupLocationType.CommonStartupFolder, entries);

                // 6. Non-Microsoft Logon Scheduled Tasks
                ScanLogonScheduledTasks(entries);

                return entries
                    .OrderByDescending(e => e.IsEnabled)
                    .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            });
        }

        public async Task<Tuple<bool, string>> SetEnabledAsync(StartupEntry entry, bool enable)
        {
            return await Task.Run(() =>
            {
                if (entry == null)
                    return Tuple.Create(false, AppLang.T("Geçersiz başlangıç öğesi.", "Invalid startup entry."));

                try
                {
                    if (entry.LocationType == StartupLocationType.ScheduledTask)
                    {
                        string flag = enable ? "/ENABLE" : "/DISABLE";
                        string args = string.Format("/Change /TN \"{0}\" {1}", entry.TaskPath, flag);
                        int code = _coreEngine.RunCommandSync("schtasks.exe", args);
                        if (code == 0)
                        {
                            _coreEngine.WriteLog("INFO", string.Format("Startup task '{0}' -> {1}", entry.TaskPath, enable ? "Enabled" : "Disabled"));
                            return Tuple.Create(true, AppLang.T("Zamanlanmış görev durumu güncellendi.", "Scheduled task state updated."));
                        }
                        return Tuple.Create(false, string.Format(AppLang.T("Görev güncellenemedi (kod: {0}). Yönetici yetkisi gerekebilir.", "Could not update task (code: {0}). Administrator rights may be required."), code));
                    }

                    RegistryHive hive = (entry.LocationType == StartupLocationType.HkcuRun || entry.LocationType == StartupLocationType.UserStartupFolder)
                        ? RegistryHive.CurrentUser
                        : RegistryHive.LocalMachine;

                    string approvedPath;
                    if (entry.LocationType == StartupLocationType.HklmRun32)
                        approvedPath = RegApprovedRun32;
                    else if (entry.LocationType == StartupLocationType.UserStartupFolder || entry.LocationType == StartupLocationType.CommonStartupFolder)
                        approvedPath = RegApprovedFolder;
                    else
                        approvedPath = RegApprovedRun;

                    byte[] binaryValue = new byte[12];
                    if (enable)
                    {
                        binaryValue[0] = 0x02;
                    }
                    else
                    {
                        binaryValue[0] = 0x03;
                        byte[] ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc());
                        Array.Copy(ft, 0, binaryValue, 4, 8);
                    }

                    using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var key = baseKey.CreateSubKey(approvedPath))
                    {
                        if (key == null)
                            return Tuple.Create(false, AppLang.T("Kayıt defteri anahtarı açılamadı.", "Failed to open StartupApproved registry key."));

                        key.SetValue(entry.RegistryValueName, binaryValue, RegistryValueKind.Binary);
                    }

                    _coreEngine.WriteLog("INFO", string.Format("Startup item '{0}' ({1}) -> {2}", entry.Name, entry.LocationBadgeText, enable ? "Enabled" : "Disabled"));
                    return Tuple.Create(true, AppLang.T("Başlangıç durumu Görev Yöneticisi ile senkronize güncellendi.", "Startup state updated (synced with Task Manager)."));
                }
                catch (UnauthorizedAccessException)
                {
                    return Tuple.Create(false, AppLang.T(
                        "Bu başlangıç öğesini değiştirmek için CoreCare'i Yönetici olarak çalıştırın.",
                        "Run CoreCare as Administrator to modify this system startup item."));
                }
                catch (Exception ex)
                {
                    return Tuple.Create(false, ex.Message);
                }
            });
        }

        public async Task<Tuple<bool, string>> DeleteEntryAsync(StartupEntry entry)
        {
            return await Task.Run(() =>
            {
                if (entry == null)
                    return Tuple.Create(false, AppLang.T("Geçersiz başlangıç öğesi.", "Invalid startup entry."));

                try
                {
                    if (entry.LocationType == StartupLocationType.ScheduledTask)
                    {
                        string args = string.Format("/Delete /TN \"{0}\" /F", entry.TaskPath);
                        int code = _coreEngine.RunCommandSync("schtasks.exe", args);
                        if (code == 0)
                        {
                            _coreEngine.WriteLog("INFO", string.Format("Startup task permanently removed: '{0}'", entry.TaskPath));
                            return Tuple.Create(true, AppLang.T("Zamanlanmış başlangıç görevi kalıcı olarak kaldırıldı.", "Scheduled startup task permanently removed."));
                        }
                        return Tuple.Create(false, string.Format(AppLang.T("Görev kaldırılamadı (kod: {0}). Yönetici yetkisi gerekebilir.", "Could not remove task (code: {0}). Administrator rights may be required."), code));
                    }

                    if (entry.LocationType == StartupLocationType.UserStartupFolder ||
                        entry.LocationType == StartupLocationType.CommonStartupFolder)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.ExecutablePath) && File.Exists(entry.ExecutablePath))
                            File.Delete(entry.ExecutablePath);

                        RegistryHive folderHive = entry.LocationType == StartupLocationType.UserStartupFolder
                            ? RegistryHive.CurrentUser
                            : RegistryHive.LocalMachine;
                        DeleteApprovedValueSafe(folderHive, RegApprovedFolder, entry.RegistryValueName);

                        _coreEngine.WriteLog("INFO", string.Format("Startup folder item permanently removed: '{0}' ({1})", entry.Name, entry.ExecutablePath));
                        return Tuple.Create(true, AppLang.T("Başlangıç klasörü öğesi kalıcı olarak kaldırıldı.", "Startup folder item permanently removed."));
                    }

                    RegistryHive hive = entry.LocationType == StartupLocationType.HkcuRun
                        ? RegistryHive.CurrentUser
                        : RegistryHive.LocalMachine;
                    string runPath = entry.LocationType == StartupLocationType.HklmRun32 ? RegRun32Path : RegRunPath;
                    string approvedPath = entry.LocationType == StartupLocationType.HklmRun32 ? RegApprovedRun32 : RegApprovedRun;

                    using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var runKey = baseKey.OpenSubKey(runPath, true))
                    {
                        if (runKey == null)
                            return Tuple.Create(false, AppLang.T("Kayıt defteri anahtarı açılamadı.", "Failed to open startup registry key."));

                        if (!string.IsNullOrEmpty(entry.RegistryValueName))
                            runKey.DeleteValue(entry.RegistryValueName, false);
                    }

                    DeleteApprovedValueSafe(hive, approvedPath, entry.RegistryValueName);
                    _coreEngine.WriteLog("INFO", string.Format("Startup registry entry permanently removed: '{0}' ({1})", entry.Name, entry.LocationBadgeText));
                    return Tuple.Create(true, AppLang.T("Başlangıç kayıt defteri girdisi kalıcı olarak kaldırıldı.", "Startup registry entry permanently removed."));
                }
                catch (UnauthorizedAccessException)
                {
                    return Tuple.Create(false, AppLang.T(
                        "Bu başlangıç öğesini kaldırmak için CoreCare'i Yönetici olarak çalıştırın.",
                        "Run CoreCare as Administrator to remove this system startup item."));
                }
                catch (Exception ex)
                {
                    return Tuple.Create(false, ex.Message);
                }
            });
        }

        public async Task<Tuple<bool, string>> AddStartupEntryAsync(string name, string exePath, string arguments, bool allUsers)
        {
            return await Task.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(exePath))
                    return Tuple.Create(false, AppLang.T("Program adı ve yolu zorunludur.", "Entry name and executable path are required."));

                string cleanName = name.Trim();
                string cleanExe = exePath.Trim().Trim('"');
                if (!File.Exists(cleanExe))
                    return Tuple.Create(false, AppLang.T("Belirtilen yürütülebilir dosya bulunamadı.", "Specified executable file does not exist."));

                string cleanArgs = (arguments ?? "").Trim();
                string command = string.IsNullOrEmpty(cleanArgs)
                    ? string.Format("\"{0}\"", cleanExe)
                    : string.Format("\"{0}\" {1}", cleanExe, cleanArgs);

                RegistryHive hive = allUsers ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                try
                {
                    using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var runKey = baseKey.CreateSubKey(RegRunPath))
                    {
                        if (runKey == null)
                            return Tuple.Create(false, AppLang.T("Kayıt defteri Run anahtarı açılamadı.", "Could not open Startup Run registry key."));
                        runKey.SetValue(cleanName, command, RegistryValueKind.String);
                    }

                    // Ensure enabled inside StartupApproved
                    byte[] enabledBytes = new byte[12];
                    enabledBytes[0] = 0x02;
                    using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var appKey = baseKey.CreateSubKey(RegApprovedRun))
                    {
                        if (appKey != null)
                            appKey.SetValue(cleanName, enabledBytes, RegistryValueKind.Binary);
                    }

                    if (_coreEngine != null)
                        _coreEngine.WriteLog("INFO", string.Format("Added startup entry '{0}' ({1}): {2}", cleanName, allUsers ? "HKLM" : "HKCU", command));

                    return Tuple.Create(true, AppLang.T("Yeni başlangıç öğesi eklendi.", "New startup entry added."));
                }
                catch (UnauthorizedAccessException)
                {
                    return Tuple.Create(false, AppLang.T(
                        "Tüm kullanıcılar (HKLM) için eklemek üzere CoreCare'i Yönetici olarak çalıştırın.",
                        "Run CoreCare as Administrator to add an entry for All Users (HKLM)."));
                }
                catch (Exception ex)
                {
                    return Tuple.Create(false, ex.Message);
                }
            });
        }

        public static void OpenInRegedit(StartupEntry entry)
        {
            if (entry == null || !entry.CanOpenRegistry) return;
            string targetKey = entry.RegistryDisplayPath;
            if (string.IsNullOrEmpty(targetKey)) return;

            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit"))
                {
                    if (key != null)
                        key.SetValue("LastKey", targetKey, RegistryValueKind.String);
                }
                Process.Start("regedit.exe");
            }
            catch { }
        }

        private static void DeleteApprovedValueSafe(RegistryHive hive, string approvedPath, string valueName)
        {
            if (string.IsNullOrEmpty(valueName)) return;
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var appKey = baseKey.OpenSubKey(approvedPath, true))
                {
                    if (appKey != null)
                        appKey.DeleteValue(valueName, false);
                }
            }
            catch { }
        }

        private void ScanRegistryRunKey(RegistryHive hive, string runPath, string approvedPath, StartupLocationType locType, List<StartupEntry> list)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var runKey = baseKey.OpenSubKey(runPath, false))
                {
                    if (runKey == null) return;
                    var approvedMap = ReadApprovedMap(baseKey, approvedPath);

                    foreach (string valName in runKey.GetValueNames())
                    {
                        if (string.IsNullOrWhiteSpace(valName)) continue;
                        string cmd = runKey.GetValue(valName) as string;
                        if (string.IsNullOrWhiteSpace(cmd)) continue;

                        string exePath = ExtractExecutablePath(cmd);
                        bool enabled = true;
                        bool approvedState;
                        if (approvedMap.TryGetValue(valName, out approvedState))
                            enabled = approvedState;

                        list.Add(new StartupEntry
                        {
                            Name = valName,
                            RegistryValueName = valName,
                            Command = cmd,
                            ExecutablePath = exePath,
                            Publisher = GetPublisherSafe(exePath),
                            LocationType = locType,
                            IsEnabled = enabled
                        });
                    }
                }
            }
            catch { }
        }

        private void ScanStartupFolder(string folderPath, RegistryHive approvedHive, StartupLocationType locType, List<StartupEntry> list)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return;
            try
            {
                Dictionary<string, bool> approvedMap;
                using (var baseKey = RegistryKey.OpenBaseKey(approvedHive, RegistryView.Registry64))
                {
                    approvedMap = ReadApprovedMap(baseKey, RegApprovedFolder);
                }

                foreach (string file in Directory.GetFiles(folderPath))
                {
                    string fileName = Path.GetFileName(file);
                    if (string.IsNullOrEmpty(fileName)) continue;
                    if (string.Equals(fileName, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    bool enabled = true;
                    bool approvedState;
                    if (approvedMap.TryGetValue(fileName, out approvedState))
                        enabled = approvedState;

                    string displayName = Path.GetFileNameWithoutExtension(fileName);
                    list.Add(new StartupEntry
                    {
                        Name = displayName,
                        RegistryValueName = fileName,
                        Command = file,
                        ExecutablePath = file,
                        Publisher = GetPublisherSafe(file),
                        LocationType = locType,
                        IsEnabled = enabled
                    });
                }
            }
            catch { }
        }

        private void ScanLogonScheduledTasks(List<StartupEntry> list)
        {
            string tasksRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\Tasks");
            if (!Directory.Exists(tasksRoot)) return;

            var stack = new Stack<string>();
            stack.Push(tasksRoot);

            while (stack.Count > 0)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        string rel = sub.Substring(tasksRoot.Length).TrimStart('\\');
                        // Sistem çekirdeği Microsoft görevlerini atla (güvenlik ve temiz liste için)
                        if (rel.Equals("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                            rel.StartsWith("Microsoft\\", StringComparison.OrdinalIgnoreCase))
                            continue;
                        stack.Push(sub);
                    }

                    foreach (string file in Directory.GetFiles(dir))
                    {
                        TryParseLogonTaskXml(tasksRoot, file, list);
                    }
                }
                catch { }
            }
        }

        private void TryParseLogonTaskXml(string tasksRoot, string taskFile, List<StartupEntry> list)
        {
            try
            {
                var doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.Load(taskFile);

                var nsmgr = new XmlNamespaceManager(doc.NameTable);
                string ns = doc.DocumentElement != null ? doc.DocumentElement.NamespaceURI : "";
                string prefix = "";
                if (!string.IsNullOrEmpty(ns))
                {
                    nsmgr.AddNamespace("t", ns);
                    prefix = "t:";
                }

                // Yalnızca oturum açılışında (LogonTrigger) veya önyüklemede (BootTrigger) çalışan görevler
                XmlNode logonNode = doc.SelectSingleNode("//" + prefix + "Triggers/" + prefix + "LogonTrigger", nsmgr);
                XmlNode bootNode = doc.SelectSingleNode("//" + prefix + "Triggers/" + prefix + "BootTrigger", nsmgr);
                if (logonNode == null && bootNode == null) return;

                XmlNode cmdNode = doc.SelectSingleNode("//" + prefix + "Actions/" + prefix + "Exec/" + prefix + "Command", nsmgr);
                if (cmdNode == null || string.IsNullOrWhiteSpace(cmdNode.InnerText)) return;

                XmlNode argsNode = doc.SelectSingleNode("//" + prefix + "Actions/" + prefix + "Exec/" + prefix + "Arguments", nsmgr);
                XmlNode enabledNode = doc.SelectSingleNode("//" + prefix + "Settings/" + prefix + "Enabled", nsmgr);
                XmlNode authorNode = doc.SelectSingleNode("//" + prefix + "RegistrationInfo/" + prefix + "Author", nsmgr);

                bool isEnabled = true;
                if (enabledNode != null && string.Equals(enabledNode.InnerText.Trim(), "false", StringComparison.OrdinalIgnoreCase))
                    isEnabled = false;

                string relPath = "\\" + taskFile.Substring(tasksRoot.Length).TrimStart('\\');
                string taskName = Path.GetFileName(taskFile);
                string rawCmd = cmdNode.InnerText.Trim();
                string rawArgs = argsNode != null ? (argsNode.InnerText ?? "").Trim() : "";
                string fullCmd = string.IsNullOrEmpty(rawArgs) ? rawCmd : (rawCmd + " " + rawArgs);
                string exePath = ExtractExecutablePath(rawCmd);

                string publisher = GetPublisherSafe(exePath);
                if (string.IsNullOrEmpty(publisher) && authorNode != null && !string.IsNullOrWhiteSpace(authorNode.InnerText))
                    publisher = authorNode.InnerText.Trim();

                list.Add(new StartupEntry
                {
                    Name = taskName,
                    TaskPath = relPath,
                    Command = fullCmd,
                    ExecutablePath = exePath,
                    Publisher = publisher,
                    LocationType = StartupLocationType.ScheduledTask,
                    IsEnabled = isEnabled
                });
            }
            catch { }
        }

        private static Dictionary<string, bool> ReadApprovedMap(RegistryKey baseKey, string approvedPath)
        {
            var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var key = baseKey.OpenSubKey(approvedPath, false))
                {
                    if (key == null) return map;
                    foreach (string name in key.GetValueNames())
                    {
                        byte[] data = key.GetValue(name) as byte[];
                        if (data != null && data.Length > 0)
                        {
                            // Windows StartupApproved: even first byte (0x02, 0x06) = enabled, odd (0x03, 0x07) = disabled
                            map[name] = (data[0] & 1) == 0;
                        }
                    }
                }
            }
            catch { }
            return map;
        }

        public static string ExtractExecutablePath(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return "";
            string expanded = Environment.ExpandEnvironmentVariables(command.Trim());
            if (expanded.StartsWith("\""))
            {
                int endQuote = expanded.IndexOf('"', 1);
                if (endQuote > 1)
                    return expanded.Substring(1, endQuote - 1).Trim();
            }

            // Try common executable extensions even if path contains spaces without quotes
            string[] exts = { ".exe", ".bat", ".cmd", ".vbs", ".msc", ".lnk" };
            foreach (string ext in exts)
            {
                int idx = expanded.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
                if (idx > 0)
                {
                    string candidate = expanded.Substring(0, idx + ext.Length).Trim('"');
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            int space = expanded.IndexOf(' ');
            string firstToken = space > 0 ? expanded.Substring(0, space) : expanded;
            return firstToken.Trim('"');
        }

        private static string GetPublisherSafe(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return "";
            try
            {
                string ext = Path.GetExtension(filePath);
                if (!string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase))
                    return "";

                var vi = FileVersionInfo.GetVersionInfo(filePath);
                if (!string.IsNullOrWhiteSpace(vi.CompanyName))
                    return vi.CompanyName.Trim();
            }
            catch { }
            return "";
        }
    }
}
