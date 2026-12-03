using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public static class ShortcutSyncService
    {
        private const string RegistryKeyPath = @"Software\LuckyStrike\CoreCare";
        private const string PostInstallValueName = "PostInstallSync";
        private const int SHCNE_ASSOCCHANGED = 0x08000000;
        private const uint SHCNF_IDLIST = 0x0000;
        private const int MaxScanDepth = 4;

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink
        {
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out ushort pwHotkey);
            void SetHotkey(ushort wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        public static bool ConsumePostInstallSyncFlag()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, true))
                {
                    if (key == null) return false;
                    object val = key.GetValue(PostInstallValueName);
                    if (val == null) return false;

                    bool isFlagSet = false;
                    if (val is int)
                        isFlagSet = ((int)val) == 1;
                    else
                        isFlagSet = string.Equals(val.ToString(), "1", StringComparison.OrdinalIgnoreCase);

                    key.DeleteValue(PostInstallValueName, false);
                    return isFlagSet;
                }
            }
            catch
            {
                return false;
            }
        }

        public static int SyncAfterInstall()
        {
            string exePath = GetCurrentExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath)) return 0;

            string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string commonDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

            var desktopRoots = new List<string>();
            if (!string.IsNullOrWhiteSpace(userDesktop)) desktopRoots.Add(userDesktop);
            if (!string.IsNullOrWhiteSpace(commonDesktop)) desktopRoots.Add(commonDesktop);

            var additionalRoots = new List<string>();
            string userPrograms = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string commonPrograms = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrWhiteSpace(userPrograms)) additionalRoots.Add(userPrograms);
            if (!string.IsNullOrWhiteSpace(commonPrograms)) additionalRoots.Add(commonPrograms);
            if (!string.IsNullOrWhiteSpace(appData))
            {
                additionalRoots.Add(Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));
            }

            return SyncShortcuts(exePath, desktopRoots, additionalRoots, userDesktop, true);
        }

        public static int SyncShortcuts(
            string exePath,
            IEnumerable<string> desktopRoots,
            IEnumerable<string> additionalRoots,
            string primaryDesktopDir,
            bool notifyShell)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return 0;

            string exeDir = Path.GetDirectoryName(exePath) ?? "";
            int desktopUpdated = 0;
            int extraUpdated = 0;
            var processed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (desktopRoots != null)
            {
                foreach (string root in desktopRoots)
                {
                    if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                    var matches = FindMatchingShortcuts(root, 0);
                    foreach (string lnk in matches)
                    {
                        if (processed.Add(lnk) && UpdateShortcutInPlace(lnk, exePath, exeDir))
                            desktopUpdated++;
                    }
                }
            }

            if (desktopUpdated == 0 && !string.IsNullOrWhiteSpace(primaryDesktopDir))
            {
                try
                {
                    if (!Directory.Exists(primaryDesktopDir))
                        Directory.CreateDirectory(primaryDesktopDir);
                    string newLnk = Path.Combine(primaryDesktopDir, "CoreCare.lnk");
                    if (CreateShortcut(newLnk, exePath, exeDir))
                        desktopUpdated++;
                }
                catch { }
            }

            if (additionalRoots != null)
            {
                foreach (string root in additionalRoots)
                {
                    if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                    var matches = FindMatchingShortcuts(root, 0);
                    foreach (string lnk in matches)
                    {
                        if (processed.Add(lnk) && UpdateShortcutInPlace(lnk, exePath, exeDir))
                            extraUpdated++;
                    }
                }
            }

            int total = desktopUpdated + extraUpdated;
            if (total > 0 && notifyShell)
            {
                try { SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero); }
                catch { }
            }

            return total;
        }

        public static string ReadShortcutTarget(string lnkPath)
        {
            if (string.IsNullOrWhiteSpace(lnkPath) || !File.Exists(lnkPath)) return "";
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                var persist = (IPersistFile)link;
                persist.Load(lnkPath, 0);
                var sb = new StringBuilder(520);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                return sb.ToString();
            }
            catch
            {
                return "";
            }
            finally
            {
                ReleaseCom(link);
            }
        }

        public static string ReadShortcutIconLocation(string lnkPath)
        {
            if (string.IsNullOrWhiteSpace(lnkPath) || !File.Exists(lnkPath)) return "";
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                var persist = (IPersistFile)link;
                persist.Load(lnkPath, 0);
                var sb = new StringBuilder(520);
                int idx;
                link.GetIconLocation(sb, sb.Capacity, out idx);
                return string.Format("{0},{1}", sb.ToString(), idx);
            }
            catch
            {
                return "";
            }
            finally
            {
                ReleaseCom(link);
            }
        }

        private static List<string> FindMatchingShortcuts(string dir, int depth)
        {
            var results = new List<string>();
            if (depth > MaxScanDepth || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return results;

            try
            {
                var di = new DirectoryInfo(dir);
                if ((di.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                    return results;

                foreach (string file in Directory.GetFiles(dir, "*.lnk"))
                {
                    if (IsCoreCareShortcut(file))
                        results.Add(file);
                }

                if (depth < MaxScanDepth)
                {
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        try
                        {
                            var subInfo = new DirectoryInfo(sub);
                            if ((subInfo.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                                continue;
                            results.AddRange(FindMatchingShortcuts(sub, depth + 1));
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return results;
        }

        private static bool IsCoreCareShortcut(string lnkPath)
        {
            string fileName = Path.GetFileName(lnkPath);
            if (string.Equals(fileName, "CoreCare.lnk", StringComparison.OrdinalIgnoreCase))
                return true;

            string target = ReadShortcutTarget(lnkPath);
            if (!string.IsNullOrWhiteSpace(target))
            {
                string trimmed = target.Trim();
                if (trimmed.EndsWith("\\CoreCare.exe", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(trimmed, "CoreCare.exe", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool UpdateShortcutInPlace(string lnkPath, string exePath, string exeDir)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                var persist = (IPersistFile)link;
                persist.Load(lnkPath, 0);

                link.SetPath(exePath);
                if (!string.IsNullOrEmpty(exeDir))
                    link.SetWorkingDirectory(exeDir);
                link.SetDescription("CoreCare - Windows Bakım ve Arındırma Merkezi");
                link.SetIconLocation(exePath, 0);

                persist.Save(lnkPath, true);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseCom(link);
            }
        }

        private static bool CreateShortcut(string lnkPath, string exePath, string exeDir)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                link.SetPath(exePath);
                if (!string.IsNullOrEmpty(exeDir))
                    link.SetWorkingDirectory(exeDir);
                link.SetDescription("CoreCare - Windows Bakım ve Arındırma Merkezi");
                link.SetIconLocation(exePath, 0);

                var persist = (IPersistFile)link;
                persist.Save(lnkPath, true);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseCom(link);
            }
        }

        private static string GetCurrentExecutablePath()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch { return System.Reflection.Assembly.GetExecutingAssembly().Location; }
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null)
            {
                try { Marshal.FinalReleaseComObject(obj); }
                catch { }
            }
        }
    }
}
