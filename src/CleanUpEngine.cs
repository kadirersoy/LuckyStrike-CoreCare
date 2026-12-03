using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public enum StepStatus
    {
        Idle,
        Pending,
        Running,
        Completed,
        Warning,
        Error,
        Skipped
    }

    public enum StepRecommendation
    {
        Recommended,
        Optional,
        Caution
    }

    public class CleanStepItem : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public string Key { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string WarningNote { get; set; }
        public string DetailedTooltip { get; set; }
        public StepRecommendation Recommendation { get; set; }
        public bool IsDefaultSelected { get; set; }

        public bool HasWarningNote
        {
            get { return !string.IsNullOrEmpty(WarningNote); }
        }

        public string RecommendationBadgeText
        {
            get
            {
                switch (Recommendation)
                {
                    case StepRecommendation.Recommended: return "✓ Önerilir";
                    case StepRecommendation.Caution: return "⚠ Dikkat";
                    default: return "◐ Tercihe Bağlı";
                }
            }
        }

        private bool _isSelected = true;
        public bool IsSelected
        {
            get { return _isSelected; }
            set { _isSelected = value; OnPropertyChanged("IsSelected"); }
        }

        private StepStatus _status = StepStatus.Idle;
        public StepStatus Status
        {
            get { return _status; }
            set { _status = value; OnPropertyChanged("Status"); OnPropertyChanged("StatusText"); }
        }

        private string _duration = "";
        public string Duration
        {
            get { return _duration; }
            set { _duration = value; OnPropertyChanged("Duration"); }
        }

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case StepStatus.Pending: return "Sırada";
                    case StepStatus.Running: return "İşleniyor...";
                    case StepStatus.Completed: return string.IsNullOrEmpty(Duration) ? "Tamamlandı" : string.Format("Tamamlandı ({0})", Duration);
                    case StepStatus.Warning: return string.IsNullOrEmpty(Duration) ? "Uyarı" : string.Format("Uyarı ({0})", Duration);
                    case StepStatus.Error: return string.IsNullOrEmpty(Duration) ? "Hata" : string.Format("Hata ({0})", Duration);
                    case StepStatus.Skipped: return "Atlandı";
                    default: return "Bekliyor";
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs(name));
            }
        }
    }

    public class CleanUpEngine
    {
        [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
        static extern uint SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        const uint SHERB_NOCONFIRMATION = 0x00000001;
        const uint SHERB_NOPROGRESSUI = 0x00000002;
        const uint SHERB_NOSOUND = 0x00000004;

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
        static extern UInt32 DnsFlushResolverCache();

        private static readonly object _logLock = new object();

        private long _totalDeletedBytes = 0;
        private int _totalFilesDeleted = 0;
        private long _freedRamBytes = 0;

        public long TotalDeletedBytes { get { return Interlocked.Read(ref _totalDeletedBytes); } }
        public int TotalFilesDeleted { get { return _totalFilesDeleted; } }
        public long FreedRamBytes { get { return Interlocked.Read(ref _freedRamBytes); } }

        public string LogDirectory { get; private set; }
        public string MasterLogFile { get; private set; }
        public string PreferencesFile { get; private set; }

        public Action<string, string> LogCallback { get; set; }
        public Action<int, string> ProgressCallback { get; set; }

        public CleanUpEngine()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDataRoot = Path.Combine(localApp, "CoreCare");
            LogDirectory = Path.Combine(appDataRoot, "Logs");
            MasterLogFile = Path.Combine(LogDirectory, "CoreCare_Log.txt");
            PreferencesFile = Path.Combine(appDataRoot, "step_preferences.ini");

            try
            {
                if (!Directory.Exists(LogDirectory))
                    Directory.CreateDirectory(LogDirectory);

                // Önceki LuckyStrikeCleanUP tercihlerini otomatik taşı (ilk açılışta veri kaybı olmasın)
                string legacyPrefs = Path.Combine(localApp, @"LuckyStrikeCleanUP\step_preferences.ini");
                if (!File.Exists(PreferencesFile) && File.Exists(legacyPrefs))
                {
                    File.Copy(legacyPrefs, PreferencesFile, false);
                }
            }
            catch { }
        }

        public bool LoadStepPreferences(IEnumerable<CleanStepItem> steps)
        {
            if (steps == null || !File.Exists(PreferencesFile))
                return false;

            try
            {
                var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(PreferencesFile, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("#") || line.StartsWith(";")) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0 || eq >= line.Length - 1) continue;

                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (string.IsNullOrEmpty(k)) continue;

                    bool parsed = (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
                    map[k] = parsed;
                }

                if (map.Count == 0)
                    return false;

                bool appliedAny = false;
                foreach (var step in steps)
                {
                    if (string.IsNullOrEmpty(step.Key)) continue;
                    bool savedVal;
                    if (map.TryGetValue(step.Key, out savedVal))
                    {
                        step.IsSelected = savedVal;
                        appliedAny = true;
                    }
                }
                return appliedAny;
            }
            catch
            {
                return false;
            }
        }

        public void SaveStepPreferences(IEnumerable<CleanStepItem> steps)
        {
            if (steps == null) return;
            try
            {
                string dir = Path.GetDirectoryName(PreferencesFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("# CoreCare - Kullanici Modul Tercihleri");
                foreach (var step in steps)
                {
                    if (string.IsNullOrEmpty(step.Key)) continue;
                    sb.AppendFormat("{0}={1}", step.Key, step.IsSelected ? "1" : "0");
                    sb.AppendLine();
                }

                File.WriteAllText(PreferencesFile, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public void ResetStepPreferences()
        {
            try
            {
                if (File.Exists(PreferencesFile))
                    File.Delete(PreferencesFile);
            }
            catch { }
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public void RestartAsAdmin()
        {
            try
            {
                var proc = new ProcessStartInfo
                {
                    FileName = Process.GetCurrentProcess().MainModule.FileName,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(proc);
                Environment.Exit(0);
            }
            catch { }
        }

        public void WriteLog(string level, string message)
        {
            string line = string.Format("[{0:HH:mm:ss}] [{1}] {2}", DateTime.Now, level, message);
            lock (_logLock)
            {
                try
                {
                    File.AppendAllText(MasterLogFile, line + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }

            if (LogCallback != null)
            {
                LogCallback(level, message);
            }
        }

        public long GetFreeDiskSpaceBytes(string driveLetter = "C")
        {
            try
            {
                var drive = new DriveInfo(driveLetter);
                if (drive.IsReady)
                    return drive.AvailableFreeSpace;
            }
            catch { }
            return 0;
        }

        public Tuple<long, long> GetDriveSpaceStats(string driveLetter = "C")
        {
            try
            {
                var drive = new DriveInfo(driveLetter);
                if (drive.IsReady)
                    return Tuple.Create(drive.AvailableFreeSpace, drive.TotalSize);
            }
            catch { }
            return Tuple.Create(0L, 0L);
        }

        public string GetDriveSpaceFormatted(string driveLetter = "C")
        {
            var stats = GetDriveSpaceStats(driveLetter);
            if (stats.Item2 > 0)
            {
                return string.Format("{0} Boş / {1}", FormatBytes(stats.Item1), FormatBytes(stats.Item2));
            }
            return "";
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int counter = 0;
            decimal number = (decimal)bytes;
            while (Math.Round(number / 1024m) >= 1 && counter < suffixes.Length - 1)
            {
                number = number / 1024m;
                counter++;
            }
            return string.Format("{0:n2} {1}", number, suffixes[counter]);
        }

        public async Task<bool> CreateRestorePointAsync()
        {
            return await Task.Run(() =>
            {
                WriteLog("INFO", "Sistem Geri Yükleme Noktası oluşturuluyor...");
                try
                {
                    string psCmd = "-NoProfile -ExecutionPolicy Bypass -Command \"" +
                        "Enable-ComputerRestore -Drive ($env:SystemDrive + '\\') -ErrorAction SilentlyContinue; " +
                        "Checkpoint-Computer -Description 'CoreCare_Backup' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\"";
                    int res = RunCommandSync("powershell.exe", psCmd);
                    if (res == 0)
                    {
                        WriteLog("SUCCESS", "Sistem Geri Yükleme Noktası başarıyla oluşturuldu.");
                        return true;
                    }
                    else
                    {
                        WriteLog("WARN", "Geri yükleme noktası oluşturulamadı (Sistem koruması kapalı olabilir veya 24 saatlik Windows sınırı dolmuş olabilir).");
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    WriteLog("ERROR", "Geri yükleme noktası hatası: " + ex.Message);
                    return false;
                }
            });
        }

        public async Task<string> ExecuteStepsAsync(List<CleanStepItem> steps, CancellationToken token)
        {
            Interlocked.Exchange(ref _totalDeletedBytes, 0);
            Interlocked.Exchange(ref _totalFilesDeleted, 0);
            Interlocked.Exchange(ref _freedRamBytes, 0);

            WriteLog("INFO", "================================================================================");
            WriteLog("INFO", string.Format("CoreCare Temizlik Başlatıldı. Yönetici: {0}", IsAdministrator()));
            WriteLog("INFO", "================================================================================");

            long initialFree = GetFreeDiskSpaceBytes("C");
            var stopwatchTotal = Stopwatch.StartNew();
            int selectedCount = steps.Count(s => s.IsSelected);
            int currentStepIndex = 0;
            bool wasCancelled = false;

            if (selectedCount == 0)
            {
                WriteLog("WARN", "Seçili temizlik adımı bulunamadı.");
                return "";
            }

            for (int i = 0; i < steps.Count; i++)
            {
                if (token.IsCancellationRequested)
                {
                    wasCancelled = true;
                    WriteLog("WARN", "Kullanıcı tarafından temizlik durduruldu.");
                    break;
                }

                var step = steps[i];
                if (!step.IsSelected)
                {
                    step.Status = StepStatus.Skipped;
                    step.Duration = "";
                    continue;
                }

                currentStepIndex++;
                int percent = (int)((double)currentStepIndex / selectedCount * 100);
                if (ProgressCallback != null)
                {
                    ProgressCallback(percent, string.Format("[{0}/{1}] {2}", step.Id, steps.Count, step.Title));
                }

                step.Status = StepStatus.Running;
                WriteLog("INFO", string.Format("Adım {0}/{1} Başlatıldı: {2}", step.Id, steps.Count, step.Title));

                var stepStopwatch = Stopwatch.StartNew();
                StepStatus resultStatus = StepStatus.Completed;

                try
                {
                    await Task.Run(() =>
                    {
                        ExecuteStepByKey(step.Key, out resultStatus, token);
                    }, token);
                }
                catch (OperationCanceledException)
                {
                    wasCancelled = true;
                    step.Status = StepStatus.Skipped;
                    WriteLog("WARN", "Kullanıcı tarafından temizlik durduruldu.");
                    break;
                }
                catch (Exception ex)
                {
                    resultStatus = StepStatus.Error;
                    WriteLog("ERROR", string.Format("Adım {0} sırasında hata: {1}", step.Id, ex.Message));
                }

                stepStopwatch.Stop();
                step.Duration = string.Format("{0:F2} sn", stepStopwatch.Elapsed.TotalSeconds);

                if (token.IsCancellationRequested)
                {
                    wasCancelled = true;
                    step.Status = StepStatus.Skipped;
                    WriteLog("WARN", string.Format("Adım {0}/{1} yarıda durduruldu: {2}", step.Id, steps.Count, step.Title));
                    break;
                }

                step.Status = resultStatus;

                WriteLog(resultStatus == StepStatus.Completed ? "SUCCESS" : (resultStatus == StepStatus.Warning ? "WARN" : "ERROR"),
                    string.Format("Adım {0}/{1} Bitti ({2}): {3} [{4}]", step.Id, steps.Count, step.Duration, step.Title, step.StatusText));
            }

            stopwatchTotal.Stop();
            long finalFree = GetFreeDiskSpaceBytes("C");
            long freedBytes = finalFree - initialFree;
            long deletedBytes = TotalDeletedBytes;
            int deletedFiles = TotalFilesDeleted;

            string totalTimeStr = stopwatchTotal.Elapsed.TotalMinutes >= 1
                ? string.Format("{0} dk {1} sn", (int)stopwatchTotal.Elapsed.TotalMinutes, stopwatchTotal.Elapsed.Seconds)
                : string.Format("{0:F2} sn", stopwatchTotal.Elapsed.TotalSeconds);

            if (ProgressCallback != null)
            {
                if (wasCancelled)
                    ProgressCallback((int)((double)currentStepIndex / selectedCount * 100), "Temizlik kullanıcı tarafından durduruldu.");
                else
                    ProgressCallback(100, "Tüm işlemler tamamlandı!");
            }

            string resultSummary = "";
            long freedRam = FreedRamBytes;
            if (freedBytes > 0)
            {
                resultSummary = string.Format("{0} boş alan (Silinen: {1}, {2:N0} dosya)", FormatBytes(freedBytes), FormatBytes(deletedBytes), deletedFiles);
            }
            else if (deletedBytes > 0)
            {
                resultSummary = string.Format("{0} önbellek temizlendi ({1:N0} dosya)", FormatBytes(deletedBytes), deletedFiles);
            }
            else if (freedRam > 0)
            {
                resultSummary = string.Format("RAM: {0} boşaltıldı", FormatBytes(freedRam));
            }
            else
            {
                resultSummary = wasCancelled ? "" : "Önbellekler temizlendi";
            }

            if (freedRam > 0 && (freedBytes > 0 || deletedBytes > 0))
            {
                resultSummary = string.Format("{0} | RAM: {1}", resultSummary, FormatBytes(freedRam));
            }

            WriteLog("INFO", "================================================================================");
            if (wasCancelled)
                WriteLog("WARN", string.Format("Temizlik durduruldu! Geçen Süre: {0}", totalTimeStr));
            else
                WriteLog("SUCCESS", string.Format("Tüm işlemler tamamlandı! Toplam Süre: {0}", totalTimeStr));
            if (!string.IsNullOrEmpty(resultSummary))
                WriteLog("SUCCESS", string.Format("Temizlik Özeti: {0} (Silinen dosya sayısı: {1:N0})", resultSummary, deletedFiles));
            WriteLog("INFO", string.Format("Log Dosyası: {0}", MasterLogFile));
            WriteLog("INFO", "================================================================================");

            return resultSummary;
        }

        public async Task<MemoryPurgeResult> PurgeStandbyMemoryAsync()
        {
            return await Task.Run(() =>
            {
                WriteLog("INFO", "Yalnızca RAM Standby önbelleği boşaltılıyor (aktif uygulamalara dokunulmaz)...");
                var res = MemoryOptimizer.PurgeStandbyMemory();
                if (res.Success)
                    WriteLog("SUCCESS", res.Message);
                else
                    WriteLog("WARN", res.Message);
                return res;
            });
        }

        private void ExecuteStepByKey(string stepKey, out StepStatus status, CancellationToken token)
        {
            status = StepStatus.Completed;
            bool hasWarning = false;

            switch (stepKey)
            {
                // ======================== VARSAYILAN ÖNERİLENLER (1 - 14) ========================
                case "StandbyRam": // RAM Standby Önbelleğini Boşalt
                    var ramRes = MemoryOptimizer.PurgeStandbyMemory();
                    if (ramRes.Success)
                    {
                        if (ramRes.FreedBytes > 0)
                            Interlocked.Add(ref _freedRamBytes, ramRes.FreedBytes);
                        WriteLog("SUCCESS", ramRes.Message);
                    }
                    else
                    {
                        WriteLog("WARN", ramRes.Message);
                        hasWarning = true;
                    }
                    break;

                case "TempFolders": // Windows ve Kullanıcı Temp Klasörleri
                    SmartDeleteDirectory(@"C:\Windows\Temp", ref hasWarning, token);
                    SmartDeleteDirectory(Path.GetTempPath(), ref hasWarning, token);
                    break;

                case "WindowsUpdate": // Windows Update Ön Belleği (yalnızca aktif olan servisler durdurulup geri açılır)
                    bool wuWasRunning = IsServiceRunning("wuauserv");
                    bool bitsWasRunning = IsServiceRunning("bits");
                    bool dosvcWasRunning = IsServiceRunning("dosvc");
                    try
                    {
                        if (wuWasRunning) RunCommandSync("net", "stop wuauserv", token);
                        if (bitsWasRunning) RunCommandSync("net", "stop bits", token);
                        if (dosvcWasRunning) RunCommandSync("net", "stop dosvc", token);
                        SmartDeleteDirectory(@"C:\Windows\SoftwareDistribution\Download", ref hasWarning, token);
                    }
                    finally
                    {
                        if (wuWasRunning) RunCommandSync("net", "start wuauserv", token);
                        if (bitsWasRunning) RunCommandSync("net", "start bits", token);
                        if (dosvcWasRunning) RunCommandSync("net", "start dosvc", token);
                    }
                    break;

                case "DeliveryOpt": // Teslim İyileştirme (Delivery Optimization)
                    bool doWasRunning = IsServiceRunning("dosvc");
                    try
                    {
                        if (doWasRunning) RunCommandSync("net", "stop dosvc", token);
                        SmartDeleteDirectory(@"C:\Windows\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache", ref hasWarning, token);
                    }
                    finally
                    {
                        if (doWasRunning) RunCommandSync("net", "start dosvc", token);
                    }
                    break;

                case "RecycleBin": // Tüm Disklerdeki Geri Dönüşüm Kutuları
                    try
                    {
                        SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                        foreach (var drive in DriveInfo.GetDrives())
                        {
                            if (drive.IsReady && (drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable))
                            {
                                try
                                {
                                    SHEmptyRecycleBin(IntPtr.Zero, drive.Name, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                                }
                                catch { }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        WriteLog("WARN", "RecycleBin API uyarısı, PowerShell deneniyor: " + ex.Message);
                        RunCommandSync("powershell.exe", "-NoProfile -Command Clear-RecycleBin -Force -ErrorAction SilentlyContinue", token);
                    }
                    break;

                case "ErrorReports": // Hata Raporları ve Bellek Dökümleri
                    SmartDeleteFile(@"C:\Windows\MEMORY.DMP", ref hasWarning);
                    SmartDeleteDirectory(@"C:\Windows\Minidump", ref hasWarning, token);
                    SmartDeleteDirectory(@"C:\Windows\LiveKernelReports", ref hasWarning, token);
                    string localAppCrash = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    SmartDeleteDirectory(Path.Combine(localAppCrash, "CrashDumps"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localAppCrash, @"Microsoft\Windows\WER"), ref hasWarning, token);
                    SmartDeleteDirectory(@"C:\ProgramData\Microsoft\Windows\WER", ref hasWarning, token);
                    break;

                case "GpuShaderCache": // DirectX ve Ekran Kartı Shader Ön Belleği (NVIDIA + AMD + Intel + D3D)
                    string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    SmartDeleteDirectory(Path.Combine(localApp, "D3DSCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"NVIDIA\GLCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"NVIDIA\DXCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"NVIDIA Corporation\NV_Cache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(userProfile, @"AppData\LocalLow\NVIDIA\PerDriverVersion\DXCache"), ref hasWarning, token);
                    // KRİTİK: UpdateFramework altındaki plugins, profile-catalog, registry, status klasörlerine dokunmadan sadece ota-artifacts içeriği temizlenir
                    SmartDeleteDirectory(@"C:\ProgramData\NVIDIA Corporation\NVIDIA App\UpdateFramework\ota-artifacts", ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"AMD\DXCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"AMD\GLCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"Intel\ShaderCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localApp, @"Microsoft\DirectX Shader Cache"), ref hasWarning, token);
                    break;

                case "BrowserCaches": // Web Tarayıcı Önbellekleri (Chrome, Edge, Brave, Firefox, Opera, Vivaldi, WebView2)
                    CleanBrowserCaches(ref hasWarning, token);
                    break;

                case "ThumbIconCache": // Küçük Resim ve Simge Ön Belleği (Explorer güvenli yenilenir)
                    try
                    {
                        WriteLog("INFO", "Simge veritabanı kilitlerini açmak için Explorer geçici olarak yenileniyor...");
                        RunCommandSync("taskkill", "/f /im explorer.exe", token);
                        Thread.Sleep(400);

                        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                        SmartDeleteFile(Path.Combine(localData, "IconCache.db"), ref hasWarning);

                        string explorerCache = Path.Combine(localData, @"Microsoft\Windows\Explorer");
                        if (Directory.Exists(explorerCache))
                        {
                            try
                            {
                                var files = Directory.GetFiles(explorerCache, "thumbcache_*.db");
                                foreach (var f in files)
                                {
                                    SmartDeleteFile(f, ref hasWarning);
                                }
                                var iconFiles = Directory.GetFiles(explorerCache, "iconcache_*.db");
                                foreach (var f in iconFiles)
                                {
                                    SmartDeleteFile(f, ref hasWarning);
                                }
                            }
                            catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        WriteLog("WARN", "Simge temizliği uyarısı: " + ex.Message);
                        hasWarning = true;
                    }
                    finally
                    {
                        if (Process.GetProcessesByName("explorer").Length == 0)
                        {
                            try
                            {
                                Process.Start("explorer.exe");
                            }
                            catch { }
                        }
                    }
                    break;

                case "ExplorerMru": // Dosya Gezgini Geçmişi ve RunMRU
                    string recent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent");
                    SmartDeleteDirectory(recent, ref hasWarning, token);
                    ClearRegistryValues(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU", ref hasWarning);
                    break;

                case "SearchHistory": // Windows Arama Geçmişi (Başlat / Görev Çubuğu & Dosya Gezgini)
                    ClearRegistryValues(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\WordWheelQuery", ref hasWarning);
                    ClearRegistryValues(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths", ref hasWarning);
                    ClearRegistrySubKeys(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search\RecentApps", ref hasWarning);
                    ClearRegistryValues(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search\JumplistData", ref hasWarning);

                    string searchLocalApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string win10SearchCache = Path.Combine(searchLocalApp, @"Packages\Microsoft.Windows.Search_cw5n1h2txyewy\LocalState\DeviceSearchCache");
                    string win11SearchWebView = Path.Combine(searchLocalApp, @"Packages\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\LocalState\EBWebView\Default");

                    bool searchHostWasRunning = false;
                    try { searchHostWasRunning = Process.GetProcessesByName("SearchHost").Length > 0; } catch { }
                    if (searchHostWasRunning && Directory.Exists(win11SearchWebView))
                    {
                        WriteLog("INFO", "Windows Arama geçmişi dosyalarını serbest bırakmak için SearchHost yenileniyor...");
                        RunCommandSync("taskkill", "/f /im SearchHost.exe", token);
                        Thread.Sleep(250);
                    }

                    SmartDeleteDirectory(win10SearchCache, ref hasWarning, token);

                    if (Directory.Exists(win11SearchWebView))
                    {
                        SmartDeleteFile(Path.Combine(win11SearchWebView, "History"), ref hasWarning);
                        SmartDeleteFile(Path.Combine(win11SearchWebView, "History-journal"), ref hasWarning);
                        SmartDeleteDirectory(Path.Combine(win11SearchWebView, @"Local Storage\leveldb"), ref hasWarning, token);
                        SmartDeleteDirectory(Path.Combine(win11SearchWebView, @"IndexedDB\https_searchapp.bundleassets.example_0.indexeddb.leveldb"), ref hasWarning, token);
                        SmartDeleteDirectory(Path.Combine(win11SearchWebView, "Session Storage"), ref hasWarning, token);
                    }
                    break;

                case "EventLogs": // Windows Olay Günlükleri (Hızlı Native .NET EventLog API)
                    try
                    {
                        WriteLog("INFO", "Olay günlükleri yerel .NET motoruyla temizleniyor...");
                        using (var session = new EventLogSession())
                        {
                            var logNames = session.GetLogNames();
                            foreach (var logName in logNames)
                            {
                                if (token.IsCancellationRequested) break;
                                try
                                {
                                    session.ClearLog(logName);
                                }
                                catch { }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        WriteLog("WARN", "Olay günlükleri uyarısı: " + ex.Message);
                        hasWarning = true;
                    }
                    break;

                case "DefenderHistory": // Windows Defender Tarama Geçmişi
                    try
                    {
                        RunCommandSync("takeown", "/f \"C:\\ProgramData\\Microsoft\\Windows Defender\\Scans\\History\\Service\\DetectionHistory\" /r /d y", token);
                        RunCommandSync("icacls", "\"C:\\ProgramData\\Microsoft\\Windows Defender\\Scans\\History\\Service\\DetectionHistory\" /grant administrators:F /t", token);
                        SmartDeleteDirectory(@"C:\ProgramData\Microsoft\Windows Defender\Scans\History\Service\DetectionHistory", ref hasWarning, token);
                        SmartDeleteDirectory(@"C:\ProgramData\Microsoft\Windows Defender\Scans\History\Results\Quick", ref hasWarning, token);
                        SmartDeleteDirectory(@"C:\ProgramData\Microsoft\Windows Defender\Scans\History\Results\Resource", ref hasWarning, token);
                        RunCommandSync("wevtutil.exe", "cl \"Microsoft-Windows-Windows Defender/Operational\"", token);
                    }
                    catch (Exception ex) { WriteLog("WARN", "Defender uyarısı: " + ex.Message); hasWarning = true; }
                    break;

                case "DnsCache": // DNS Ön Belleği
                    try
                    {
                        DnsFlushResolverCache();
                    }
                    catch { }
                    RunCommandSync("ipconfig", "/flushdns", token);
                    break;

                case "ArpNetCache": // ARP Tablosu ve Ağ Ön Belleği
                    RunCommandSync("arp", "-d *", token);
                    RunCommandSync("nbtstat", "-R", token);
                    RunCommandSync("nbtstat", "-RR", token);
                    break;

                // ======================== TERCİHE BAĞLI & DİKKAT (15 - 17) ========================
                case "Prefetch": // Windows Prefetch
                    SmartDeleteDirectory(@"C:\Windows\Prefetch", ref hasWarning, token);
                    break;

                case "DismWinSxS": // DISM Bileşen Temizliği
                    WriteLog("INFO", "DISM WinSxS bileşen deposu temizleniyor (sistem hızına bağlı olarak 2-5 dakika sürebilir)...");
                    int dismExit = RunCommandSync("dism.exe", "/online /cleanup-image /startcomponentcleanup /quiet", token);
                    if (dismExit != 0 && dismExit != -1)
                    {
                        WriteLog("WARN", string.Format("DISM çıkış kodu: {0}", dismExit));
                        hasWarning = true;
                    }
                    break;

                case "WindowsOld": // Windows Eski Yükseltme Dosyaları (Windows.old, $Windows.~BT, $Windows.~WS, $GetCurrent)
                    CleanWindowsOld(ref hasWarning, token);
                    break;
            }

            if (hasWarning)
                status = StepStatus.Warning;
        }

        private void ClearRegistryValues(RegistryKey root, string subKeyPath, ref bool hasWarning)
        {
            try
            {
                using (var key = root.OpenSubKey(subKeyPath, true))
                {
                    if (key == null) return;
                    foreach (var val in key.GetValueNames())
                    {
                        try { key.DeleteValue(val, false); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                WriteLog("WARN", string.Format("Kayıt defteri temizleme uyarısı ({0}): {1}", subKeyPath, ex.Message));
                hasWarning = true;
            }
        }

        private void ClearRegistrySubKeys(RegistryKey root, string subKeyPath, ref bool hasWarning)
        {
            try
            {
                using (var key = root.OpenSubKey(subKeyPath, true))
                {
                    if (key == null) return;
                    foreach (var sub in key.GetSubKeyNames())
                    {
                        try { key.DeleteSubKeyTree(sub, false); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                WriteLog("WARN", string.Format("Kayıt defteri alt anahtar uyarısı ({0}): {1}", subKeyPath, ex.Message));
                hasWarning = true;
            }
        }

        private void CleanBrowserCaches(ref bool hasWarning, CancellationToken token)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            // 1. Google Chrome (Tüm Profiller)
            string chromeUser = Path.Combine(localApp, @"Google\Chrome\User Data");
            CleanChromiumBase(chromeUser, ref hasWarning, token);

            // 2. Microsoft Edge (Tüm Profiller)
            string edgeUser = Path.Combine(localApp, @"Microsoft\Edge\User Data");
            CleanChromiumBase(edgeUser, ref hasWarning, token);

            // 3. Brave Browser (Tüm Profiller)
            string braveUser = Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data");
            CleanChromiumBase(braveUser, ref hasWarning, token);

            // 4. Vivaldi Browser
            string vivaldiUser = Path.Combine(localApp, @"Vivaldi\User Data");
            CleanChromiumBase(vivaldiUser, ref hasWarning, token);

            // 5. Opera & Opera GX
            SmartDeleteDirectory(Path.Combine(localApp, @"Opera Software\Opera Stable\Cache"), ref hasWarning, token);
            SmartDeleteDirectory(Path.Combine(appData, @"Opera Software\Opera Stable\Cache"), ref hasWarning, token);
            SmartDeleteDirectory(Path.Combine(localApp, @"Opera Software\Opera GX Stable\Cache"), ref hasWarning, token);
            SmartDeleteDirectory(Path.Combine(appData, @"Opera Software\Opera GX Stable\Cache"), ref hasWarning, token);

            // 6. Mozilla Firefox (Tüm Profiller)
            string ffProfiles = Path.Combine(localApp, @"Mozilla\Firefox\Profiles");
            if (Directory.Exists(ffProfiles))
            {
                try
                {
                    foreach (var pDir in Directory.GetDirectories(ffProfiles))
                    {
                        if (token.IsCancellationRequested) break;
                        SmartDeleteDirectory(Path.Combine(pDir, "cache2"), ref hasWarning, token);
                        SmartDeleteDirectory(Path.Combine(pDir, "jumpListCache"), ref hasWarning, token);
                        SmartDeleteDirectory(Path.Combine(pDir, "startupCache"), ref hasWarning, token);
                    }
                }
                catch { }
            }

            // 7. Microsoft Edge WebView2 (Uygulamaların gömülü web motoru önbellekleri)
            string webView2User = Path.Combine(localApp, @"Microsoft\EdgeWebView\User Data");
            CleanChromiumBase(webView2User, ref hasWarning, token);
        }

        private void CleanChromiumBase(string userDataPath, ref bool hasWarning, CancellationToken token)
        {
            if (!Directory.Exists(userDataPath)) return;

            try
            {
                // Root caches
                SmartDeleteDirectory(Path.Combine(userDataPath, "ShaderCache"), ref hasWarning, token);
                SmartDeleteDirectory(Path.Combine(userDataPath, "GrShaderCache"), ref hasWarning, token);

                // Default & Profile dirs
                var profileDirs = Directory.GetDirectories(userDataPath, "*Profile*")
                    .Concat(Directory.GetDirectories(userDataPath, "Default"))
                    .Distinct();

                foreach (var profile in profileDirs)
                {
                    if (token.IsCancellationRequested) break;
                    SmartDeleteDirectory(Path.Combine(profile, "Cache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(profile, "Code Cache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(profile, "GPUCache"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(profile, @"Service Worker\CacheStorage"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(profile, @"Service Worker\ScriptCache"), ref hasWarning, token);
                }
            }
            catch { }
        }

        private void CleanWindowsOld(ref bool hasWarning, CancellationToken token)
        {
            string winOld = @"C:\Windows.old";
            string winBt = @"C:\$Windows.~BT";
            string winWs = @"C:\$Windows.~WS";
            string winCurrent = @"C:\$GetCurrent";

            if (Directory.Exists(winOld))
            {
                WriteLog("INFO", "C:\\Windows.old tespit edildi, izinler alınıp temizleniyor...");
                RunCommandSync("takeown", "/F \"C:\\Windows.old\" /A /R /D Y", token);
                RunCommandSync("icacls", "\"C:\\Windows.old\" /grant *S-1-5-32-544:F /T /C /Q", token);
                SmartDeleteDirectory(winOld, ref hasWarning, token);
            }
            if (Directory.Exists(winBt))
            {
                WriteLog("INFO", "C:\\$Windows.~BT tespit edildi, temizleniyor...");
                RunCommandSync("takeown", "/F \"C:\\$Windows.~BT\" /A /R /D Y", token);
                RunCommandSync("icacls", "\"C:\\$Windows.~BT\" /grant *S-1-5-32-544:F /T /C /Q", token);
                SmartDeleteDirectory(winBt, ref hasWarning, token);
            }
            if (Directory.Exists(winWs))
            {
                WriteLog("INFO", "C:\\$Windows.~WS tespit edildi, temizleniyor...");
                RunCommandSync("takeown", "/F \"C:\\$Windows.~WS\" /A /R /D Y", token);
                RunCommandSync("icacls", "\"C:\\$Windows.~WS\" /grant *S-1-5-32-544:F /T /C /Q", token);
                SmartDeleteDirectory(winWs, ref hasWarning, token);
            }
            if (Directory.Exists(winCurrent))
            {
                WriteLog("INFO", "C:\\$GetCurrent tespit edildi, temizleniyor...");
                RunCommandSync("takeown", "/F \"C:\\$GetCurrent\" /A /R /D Y", token);
                RunCommandSync("icacls", "\"C:\\$GetCurrent\" /grant *S-1-5-32-544:F /T /C /Q", token);
                SmartDeleteDirectory(winCurrent, ref hasWarning, token);
            }
        }

        public void SmartDeleteDirectory(string path, ref bool hasWarning, CancellationToken token = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;

            try
            {
                var dirInfo = new DirectoryInfo(path);
                DeleteDirectoryInternal(dirInfo, ref hasWarning, token);
            }
            catch (Exception ex)
            {
                hasWarning = true;
                WriteLog("DEBUG", string.Format("Dizin atlandı ({0}): {1}", path, ex.Message));
            }
        }

        private void DeleteDirectoryInternal(DirectoryInfo dir, ref bool hasWarning, CancellationToken token)
        {
            if (token.IsCancellationRequested) return;

            // Sembolik bağ veya junction noktalarını atla (başka klasörlere zarar vermemek için)
            if ((dir.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
            {
                try
                {
                    dir.Delete();
                }
                catch { }
                return;
            }

            // 1. Önce bu dizindeki dosyaları sil
            FileInfo[] files = null;
            try
            {
                files = dir.GetFiles();
            }
            catch (Exception)
            {
                hasWarning = true;
                return;
            }

            if (files != null)
            {
                foreach (var file in files)
                {
                    if (token.IsCancellationRequested) return;
                    try
                    {
                        long len = 0;
                        try { len = file.Length; } catch { }
                        file.Attributes = FileAttributes.Normal;
                        file.Delete();
                        Interlocked.Add(ref _totalDeletedBytes, len);
                        Interlocked.Increment(ref _totalFilesDeleted);
                    }
                    catch (IOException)
                    {
                        hasWarning = true;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        hasWarning = true;
                    }
                    catch { }
                }
            }

            // 2. Alt dizinleri yinelemeli tara ve boşalanları sil
            DirectoryInfo[] subDirs = null;
            try
            {
                subDirs = dir.GetDirectories();
            }
            catch (Exception)
            {
                hasWarning = true;
                return;
            }

            if (subDirs != null)
            {
                foreach (var sub in subDirs)
                {
                    if (token.IsCancellationRequested) return;
                    DeleteDirectoryInternal(sub, ref hasWarning, token);
                    try
                    {
                        sub.Attributes = FileAttributes.Normal;
                        sub.Delete();
                    }
                    catch { }
                }
            }
        }

        public void SmartDeleteFile(string path, ref bool hasWarning)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

            try
            {
                long len = 0;
                try
                {
                    var fi = new FileInfo(path);
                    len = fi.Length;
                }
                catch { }

                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                Interlocked.Add(ref _totalDeletedBytes, len);
                Interlocked.Increment(ref _totalFilesDeleted);
            }
            catch (IOException)
            {
                hasWarning = true;
            }
            catch (UnauthorizedAccessException)
            {
                hasWarning = true;
            }
            catch { }
        }

        public int RunCommandSync(string fileName, string args, CancellationToken token = default(CancellationToken))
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
                    RedirectStandardError = true
                };

                using (var p = Process.Start(psi))
                {
                    if (p == null) return -1;

                    // Boruların dolup kilitlenmesini (pipe deadlock) önlemek için asenkron boşalt
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    while (!p.WaitForExit(150))
                    {
                        if (token.IsCancellationRequested)
                        {
                            try { p.Kill(); } catch { }
                            return -1;
                        }
                    }
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                WriteLog("DEBUG", string.Format("Komut çalıştırma hatası ({0} {1}): {2}", fileName, args, ex.Message));
                return -1;
            }
        }

        public static bool IsServiceRunning(string serviceName)
        {
            try
            {
                using (var sc = new ServiceController(serviceName))
                {
                    return sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending;
                }
            }
            catch { return false; }
        }

        public RemnantScanner CreateRemnantScanner()
        {
            return new RemnantScanner(this);
        }

        public async Task RunWingetUpgradeAsync(Action<string> lineCallback)
        {
            await Task.Run(() =>
            {
                WriteLog("INFO", "Winget güncellemesi başlatılıyor (winget upgrade --all)...");
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "winget",
                        Arguments = "upgrade --all --accept-source-agreements --accept-package-agreements",
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };

                    using (var p = Process.Start(psi))
                    {
                        p.OutputDataReceived += (s, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data) && lineCallback != null)
                            {
                                lineCallback(e.Data);
                            }
                        };
                        p.ErrorDataReceived += (s, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data) && lineCallback != null)
                            {
                                lineCallback("[WINGET HATA] " + e.Data);
                            }
                        };

                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        p.WaitForExit();
                        WriteLog("SUCCESS", string.Format("Winget tamamlandı. Çıkış kodu: {0}", p.ExitCode));
                    }
                }
                catch (Exception ex)
                {
                    WriteLog("ERROR", "Winget çalıştırılamadı: " + ex.Message);
                    if (lineCallback != null)
                    {
                        lineCallback("[HATA] Winget çalıştırılamadı: " + ex.Message);
                    }
                }
            });
        }
    }
}

