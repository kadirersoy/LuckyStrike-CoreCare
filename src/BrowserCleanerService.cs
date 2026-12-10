using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LuckyStrikeCleanUp
{
    public class BrowserProfileInfo : INotifyPropertyChanged
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string EngineFamily { get; set; } // Chromium / Gecko
        public string[] ProcessNames { get; set; }
        public bool IsInstalled { get; set; }

        private bool _isRunning;
        public bool IsRunning
        {
            get { return _isRunning; }
            set
            {
                if (_isRunning != value)
                {
                    _isRunning = value;
                    OnPropertyChanged("IsRunning");
                    OnPropertyChanged("RunningBadgeText");
                }
            }
        }

        private bool _isSelected = true;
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

        private bool _cleanCache = true;
        public bool CleanCache
        {
            get { return _cleanCache; }
            set
            {
                if (_cleanCache != value)
                {
                    _cleanCache = value;
                    OnPropertyChanged("CleanCache");
                    OnPropertyChanged("SelectedSizeFormatted");
                }
            }
        }

        private bool _cleanHistory = false;
        public bool CleanHistory
        {
            get { return _cleanHistory; }
            set
            {
                if (_cleanHistory != value)
                {
                    _cleanHistory = value;
                    OnPropertyChanged("CleanHistory");
                    OnPropertyChanged("SelectedSizeFormatted");
                }
            }
        }

        private bool _cleanCookies = false;
        public bool CleanCookies
        {
            get { return _cleanCookies; }
            set
            {
                if (_cleanCookies != value)
                {
                    _cleanCookies = value;
                    OnPropertyChanged("CleanCookies");
                    OnPropertyChanged("SelectedSizeFormatted");
                }
            }
        }

        public long CacheBytes { get; set; }
        public long HistoryBytes { get; set; }
        public long CookiesBytes { get; set; }

        public List<string> CacheDirs { get; set; }
        public List<string> HistoryFiles { get; set; }
        public List<string> CookieFiles { get; set; }

        public BrowserProfileInfo()
        {
            CacheDirs = new List<string>();
            HistoryFiles = new List<string>();
            CookieFiles = new List<string>();
            ProcessNames = new string[0];
        }

        public string RunningBadgeText
        {
            get { return IsRunning ? AppLang.T("Açık (Kilitli Olabilir)", "Running (May Lock Files)") : AppLang.T("Kapalı", "Closed"); }
        }

        public string CacheSizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(CacheBytes); }
        }

        public string HistorySizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(HistoryBytes); }
        }

        public string CookiesSizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(CookiesBytes); }
        }

        public long SelectedTotalBytes
        {
            get
            {
                long total = 0;
                if (CleanCache) total += CacheBytes;
                if (CleanHistory) total += HistoryBytes;
                if (CleanCookies) total += CookiesBytes;
                return total;
            }
        }

        public string SelectedSizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(SelectedTotalBytes); }
        }

        public string CacheOptLabel { get { return AppLang.T("Önbellek", "Cache") + " (" + CacheSizeFormatted + ")"; } }
        public string HistoryOptLabel { get { return AppLang.T("Geçmiş", "History") + " (" + HistorySizeFormatted + ")"; } }
        public string CookiesOptLabel { get { return AppLang.T("Çerezler", "Cookies") + " (" + CookiesSizeFormatted + ")"; } }

        public void RefreshLocalizedTexts()
        {
            OnPropertyChanged("RunningBadgeText");
            OnPropertyChanged("CacheOptLabel");
            OnPropertyChanged("HistoryOptLabel");
            OnPropertyChanged("CookiesOptLabel");
            OnPropertyChanged("SelectedSizeFormatted");
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    public static class BrowserCleanerService
    {
        private class BrowserDef
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string EngineFamily { get; set; }
            public string[] ProcessNames { get; set; }
            public string[] RootPaths { get; set; }
            public bool SingleProfileStyle { get; set; }
        }

        private static List<BrowserDef> BuildDefinitions()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            var defs = new List<BrowserDef>();

            defs.Add(new BrowserDef
            {
                Id = "chrome",
                Name = "Google Chrome",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "chrome" },
                RootPaths = new[] { Path.Combine(localApp, @"Google\Chrome\User Data") }
            });

            defs.Add(new BrowserDef
            {
                Id = "edge",
                Name = "Microsoft Edge",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "msedge" },
                RootPaths = new[] { Path.Combine(localApp, @"Microsoft\Edge\User Data") }
            });

            defs.Add(new BrowserDef
            {
                Id = "brave",
                Name = "Brave Browser",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "brave" },
                RootPaths = new[] { Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data") }
            });

            defs.Add(new BrowserDef
            {
                Id = "opera",
                Name = "Opera",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "opera" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"Opera Software\Opera Stable"),
                    Path.Combine(appData, @"Opera Software\Opera Stable")
                },
                SingleProfileStyle = true
            });

            defs.Add(new BrowserDef
            {
                Id = "operagx",
                Name = "Opera GX",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "opera" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"Opera Software\Opera GX Stable"),
                    Path.Combine(appData, @"Opera Software\Opera GX Stable")
                },
                SingleProfileStyle = true
            });

            defs.Add(new BrowserDef
            {
                Id = "vivaldi",
                Name = "Vivaldi",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "vivaldi" },
                RootPaths = new[] { Path.Combine(localApp, @"Vivaldi\User Data") }
            });

            var arcRoots = new List<string> { Path.Combine(localApp, @"Arc\User Data") };
            try
            {
                string pkgRoot = Path.Combine(localApp, "Packages");
                if (Directory.Exists(pkgRoot))
                {
                    foreach (string pkg in Directory.GetDirectories(pkgRoot, "TheBrowserCompany.Arc_*"))
                    {
                        arcRoots.Add(Path.Combine(pkg, @"LocalCache\Local\Arc\User Data"));
                    }
                }
            }
            catch { }

            defs.Add(new BrowserDef
            {
                Id = "arc",
                Name = "Arc Browser",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "Arc" },
                RootPaths = arcRoots.ToArray()
            });

            defs.Add(new BrowserDef
            {
                Id = "yandex",
                Name = "Yandex Browser",
                EngineFamily = "Chromium",
                ProcessNames = new[] { "browser" },
                RootPaths = new[] { Path.Combine(localApp, @"Yandex\YandexBrowser\User Data") }
            });

            defs.Add(new BrowserDef
            {
                Id = "firefox",
                Name = "Mozilla Firefox",
                EngineFamily = "Gecko",
                ProcessNames = new[] { "firefox" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"Mozilla\Firefox\Profiles"),
                    Path.Combine(appData, @"Mozilla\Firefox\Profiles")
                }
            });

            defs.Add(new BrowserDef
            {
                Id = "zen",
                Name = "Zen Browser",
                EngineFamily = "Gecko",
                ProcessNames = new[] { "zen" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"zen\Profiles"),
                    Path.Combine(appData, @"zen\Profiles")
                }
            });

            defs.Add(new BrowserDef
            {
                Id = "floorp",
                Name = "Floorp",
                EngineFamily = "Gecko",
                ProcessNames = new[] { "floorp" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"Floorp\Profiles"),
                    Path.Combine(appData, @"Floorp\Profiles")
                }
            });

            defs.Add(new BrowserDef
            {
                Id = "librewolf",
                Name = "LibreWolf",
                EngineFamily = "Gecko",
                ProcessNames = new[] { "librewolf" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"LibreWolf\Profiles"),
                    Path.Combine(appData, @"LibreWolf\Profiles")
                }
            });

            defs.Add(new BrowserDef
            {
                Id = "waterfox",
                Name = "Waterfox",
                EngineFamily = "Gecko",
                ProcessNames = new[] { "waterfox" },
                RootPaths = new[]
                {
                    Path.Combine(localApp, @"Waterfox\Profiles"),
                    Path.Combine(appData, @"Waterfox\Profiles")
                }
            });

            defs.Add(new BrowserDef
            {
                Id = "webview2",
                Name = "Microsoft Edge WebView2",
                EngineFamily = "Chromium",
                ProcessNames = new string[0],
                RootPaths = new[] { Path.Combine(localApp, @"Microsoft\EdgeWebView\User Data") }
            });

            return defs;
        }

        public static List<string> GetAllCacheDirs()
        {
            var result = new List<string>();
            foreach (BrowserDef def in BuildDefinitions())
            {
                BrowserProfileInfo info = BuildProfileInfo(def, false);
                if (info != null && info.CacheDirs.Count > 0)
                    result.AddRange(info.CacheDirs);
            }
            return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<string> GetRunningBrowserNames()
        {
            var running = new List<string>();
            foreach (BrowserDef def in BuildDefinitions())
            {
                if (def.ProcessNames == null || def.ProcessNames.Length == 0) continue;
                bool exists = false;
                foreach (string root in def.RootPaths)
                {
                    if (Directory.Exists(root)) { exists = true; break; }
                }
                if (!exists) continue;

                if (IsAnyProcessRunning(def.ProcessNames))
                    running.Add(def.Name);
            }
            return running.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static Task<List<BrowserProfileInfo>> ScanInstalledBrowsersAsync()
        {
            return Task.Run(() =>
            {
                var list = new List<BrowserProfileInfo>();
                foreach (BrowserDef def in BuildDefinitions())
                {
                    BrowserProfileInfo info = BuildProfileInfo(def, true);
                    if (info != null && info.IsInstalled)
                        list.Add(info);
                }
                return list.OrderByDescending(b => b.IsRunning)
                           .ThenByDescending(b => b.CacheBytes)
                           .ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
                           .ToList();
            });
        }

        private static BrowserProfileInfo BuildProfileInfo(BrowserDef def, bool measureSizes)
        {
            var info = new BrowserProfileInfo
            {
                Id = def.Id,
                Name = def.Name,
                EngineFamily = def.EngineFamily,
                ProcessNames = def.ProcessNames ?? new string[0],
                IsInstalled = false
            };

            foreach (string root in def.RootPaths)
            {
                if (!Directory.Exists(root)) continue;
                info.IsInstalled = true;

                if (def.EngineFamily == "Chromium")
                {
                    if (def.SingleProfileStyle)
                    {
                        info.CacheDirs.Add(Path.Combine(root, "ShaderCache"));
                        info.CacheDirs.Add(Path.Combine(root, "GrShaderCache"));
                        info.CacheDirs.Add(Path.Combine(root, "System Cache"));
                        AddChromiumProfilePaths(root, info);
                    }
                    else
                    {
                        info.CacheDirs.Add(Path.Combine(root, "ShaderCache"));
                        info.CacheDirs.Add(Path.Combine(root, "GrShaderCache"));
                        try
                        {
                            var profiles = Directory.GetDirectories(root, "*Profile*")
                                .Concat(Directory.GetDirectories(root, "Default"))
                                .Distinct(StringComparer.OrdinalIgnoreCase);
                            foreach (string p in profiles)
                            {
                                AddChromiumProfilePaths(p, info);
                            }
                        }
                        catch { }
                    }
                }
                else
                {
                    try
                    {
                        foreach (string p in Directory.GetDirectories(root))
                        {
                            info.CacheDirs.Add(Path.Combine(p, "cache2"));
                            info.CacheDirs.Add(Path.Combine(p, "jumpListCache"));
                            info.CacheDirs.Add(Path.Combine(p, "startupCache"));
                            info.CacheDirs.Add(Path.Combine(p, "shader-cache"));

                            // Gecko bookmarks live inside places.sqlite alongside history; NEVER delete places.sqlite.
                            // Cookies live separately in cookies.sqlite (passwords live in logins.json / key4.db).
                            info.CookieFiles.Add(Path.Combine(p, "cookies.sqlite"));
                            info.CookieFiles.Add(Path.Combine(p, "cookies.sqlite-wal"));
                            info.CookieFiles.Add(Path.Combine(p, "cookies.sqlite-shm"));
                        }
                    }
                    catch { }
                }
            }

            info.CacheDirs = info.CacheDirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            info.HistoryFiles = info.HistoryFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            info.CookieFiles = info.CookieFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            if (!info.IsInstalled) return info;

            if (measureSizes)
            {
                info.IsRunning = IsAnyProcessRunning(info.ProcessNames);

                long cacheBytes = 0;
                foreach (string dir in info.CacheDirs)
                    cacheBytes += MeasureDirSafe(dir, 30000);
                info.CacheBytes = cacheBytes;

                long historyBytes = 0;
                foreach (string f in info.HistoryFiles)
                    historyBytes += MeasureFileSafe(f);
                info.HistoryBytes = historyBytes;

                long cookieBytes = 0;
                foreach (string f in info.CookieFiles)
                    cookieBytes += MeasureFileSafe(f);
                info.CookiesBytes = cookieBytes;
            }

            return info;
        }

        private static void AddChromiumProfilePaths(string profileDir, BrowserProfileInfo info)
        {
            info.CacheDirs.Add(Path.Combine(profileDir, "Cache"));
            info.CacheDirs.Add(Path.Combine(profileDir, @"Cache\Cache_Data"));
            info.CacheDirs.Add(Path.Combine(profileDir, "Code Cache"));
            info.CacheDirs.Add(Path.Combine(profileDir, "GPUCache"));
            info.CacheDirs.Add(Path.Combine(profileDir, "DawnCache"));
            info.CacheDirs.Add(Path.Combine(profileDir, "DawnGraphiteCache"));
            info.CacheDirs.Add(Path.Combine(profileDir, "DawnWebGPUCache"));
            info.CacheDirs.Add(Path.Combine(profileDir, @"Service Worker\CacheStorage"));
            info.CacheDirs.Add(Path.Combine(profileDir, @"Service Worker\ScriptCache"));

            // Never touch Login Data, Web Data, Bookmarks, or Preferences
            info.HistoryFiles.Add(Path.Combine(profileDir, "History"));
            info.HistoryFiles.Add(Path.Combine(profileDir, "History-journal"));
            info.HistoryFiles.Add(Path.Combine(profileDir, "Visited Links"));
            info.HistoryFiles.Add(Path.Combine(profileDir, "Top Sites"));

            info.CookieFiles.Add(Path.Combine(profileDir, @"Network\Cookies"));
            info.CookieFiles.Add(Path.Combine(profileDir, @"Network\Cookies-journal"));
            info.CookieFiles.Add(Path.Combine(profileDir, "Cookies"));
            info.CookieFiles.Add(Path.Combine(profileDir, "Cookies-journal"));
        }

        public static bool IsAnyProcessRunning(string[] processNames)
        {
            if (processNames == null || processNames.Length == 0) return false;
            foreach (string name in processNames)
            {
                try
                {
                    if (Process.GetProcessesByName(name).Length > 0)
                        return true;
                }
                catch { }
            }
            return false;
        }

        public static Task CloseBrowserProcessesAsync(IEnumerable<BrowserProfileInfo> browsers)
        {
            return Task.Run(() =>
            {
                if (browsers == null) return;
                var procNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (BrowserProfileInfo b in browsers)
                {
                    if (b.ProcessNames == null) continue;
                    foreach (string pn in b.ProcessNames)
                        if (!string.IsNullOrWhiteSpace(pn))
                            procNames.Add(pn);
                }

                foreach (string pn in procNames)
                {
                    try
                    {
                        Process[] procs = Process.GetProcessesByName(pn);
                        foreach (Process p in procs)
                        {
                            try
                            {
                                if (p.MainWindowHandle != IntPtr.Zero)
                                    p.CloseMainWindow();
                            }
                            catch { }
                        }
                    }
                    catch { }
                }

                Thread.Sleep(600);

                foreach (string pn in procNames)
                {
                    try
                    {
                        Process[] procs = Process.GetProcessesByName(pn);
                        foreach (Process p in procs)
                        {
                            try
                            {
                                if (!p.HasExited)
                                    p.Kill();
                            }
                            catch { }
                        }
                    }
                    catch { }
                }

                Thread.Sleep(250);
            });
        }

        public static Task<long> CleanSelectedAsync(
            IEnumerable<BrowserProfileInfo> browsers,
            CleanUpEngine engine,
            Action<string> onStatus,
            CancellationToken ct)
        {
            return Task.Run(() =>
            {
                if (browsers == null) return 0L;
                var list = browsers.Where(b => b != null && b.IsSelected).ToList();
                long totalFreed = 0;

                foreach (BrowserProfileInfo b in list)
                {
                    if (ct.IsCancellationRequested) break;
                    if (onStatus != null)
                    {
                        onStatus(string.Format(AppLang.T("{0} temizleniyor...", "Cleaning {0}..."), b.Name));
                    }

                    bool hasWarn = false;
                    long before = 0;
                    long after = 0;

                    if (b.CleanCache)
                    {
                        foreach (string dir in b.CacheDirs)
                            before += MeasureDirSafe(dir, 30000);

                        foreach (string dir in b.CacheDirs)
                        {
                            if (ct.IsCancellationRequested) break;
                            if (engine != null)
                                engine.SmartDeleteDirectory(dir, ref hasWarn, ct);
                            else
                                DeleteDirectoryFallback(dir);
                        }

                        foreach (string dir in b.CacheDirs)
                            after += MeasureDirSafe(dir, 30000);
                    }

                    if (b.CleanHistory)
                    {
                        foreach (string f in b.HistoryFiles)
                            before += MeasureFileSafe(f);

                        foreach (string f in b.HistoryFiles)
                        {
                            if (ct.IsCancellationRequested) break;
                            if (engine != null)
                                engine.SmartDeleteFile(f, ref hasWarn);
                            else
                                DeleteFileFallback(f);
                        }

                        foreach (string f in b.HistoryFiles)
                            after += MeasureFileSafe(f);
                    }

                    if (b.CleanCookies)
                    {
                        foreach (string f in b.CookieFiles)
                            before += MeasureFileSafe(f);

                        foreach (string f in b.CookieFiles)
                        {
                            if (ct.IsCancellationRequested) break;
                            if (engine != null)
                                engine.SmartDeleteFile(f, ref hasWarn);
                            else
                                DeleteFileFallback(f);
                        }

                        foreach (string f in b.CookieFiles)
                            after += MeasureFileSafe(f);
                    }

                    long delta = Math.Max(0L, before - after);
                    totalFreed += delta;

                    if (engine != null)
                    {
                        engine.WriteLog(hasWarn ? "WARN" : "SUCCESS", string.Format(
                            AppLang.T("Tarayıcı temizliği ({0}): {1} alan serbest bırakıldı.",
                                      "Browser cleanup ({0}): {1} freed."),
                            b.Name, CleanUpEngine.FormatBytes(delta)));
                    }
                }

                if (totalFreed > 0)
                    MaintenanceHistoryStore.RecordCleanup(totalFreed);

                return totalFreed;
            }, ct);
        }

        private static long MeasureDirSafe(string dirPath, int maxFiles)
        {
            if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath)) return 0;
            long bytes = 0;
            int count = 0;
            var stack = new Stack<string>();
            stack.Push(dirPath);

            while (stack.Count > 0 && count < maxFiles)
            {
                string current = stack.Pop();
                try
                {
                    foreach (string sub in Directory.EnumerateDirectories(current))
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
                    foreach (string file in Directory.EnumerateFiles(current))
                    {
                        count++;
                        try { bytes += new FileInfo(file).Length; } catch { }
                        if (count >= maxFiles) break;
                    }
                }
                catch { }
            }
            return bytes;
        }

        private static long MeasureFileSafe(string path)
        {
            try
            {
                if (File.Exists(path))
                    return new FileInfo(path).Length;
            }
            catch { }
            return 0;
        }

        private static void DeleteDirectoryFallback(string dirPath)
        {
            try
            {
                if (!Directory.Exists(dirPath)) return;
                foreach (string f in Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static void DeleteFileFallback(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.SetAttributes(filePath, FileAttributes.Normal);
                    File.Delete(filePath);
                }
            }
            catch { }
        }
    }
}
