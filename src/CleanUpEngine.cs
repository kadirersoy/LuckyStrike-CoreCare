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

    public class AnalysisSummary
    {
        public long TotalDiskBytes { get; set; }
        public int TotalFileCount { get; set; }
        public long StandbyRamBytes { get; set; }
        public int AnalyzedStepCount { get; set; }
        public bool WasCancelled { get; set; }
    }

    public class GpuCacheCleanResult
    {
        public long FreedBytes { get; set; }
        public int ClearedDirCount { get; set; }
        public bool HasWarnings { get; set; }
        public string Message { get; set; }
    }

    public class CleanStepItem : INotifyPropertyChanged
    {
        private int _id;
        public int Id
        {
            get { return _id; }
            set
            {
                if (_id != value)
                {
                    _id = value;
                    OnPropertyChanged("Id");
                }
            }
        }

        public string Key { get; set; }

        public string TitleTr { get; set; }
        public string TitleEn { get; set; }
        public string DescriptionTr { get; set; }
        public string DescriptionEn { get; set; }
        public string WarningNoteTr { get; set; }
        public string WarningNoteEn { get; set; }
        public string DetailedTooltipTr { get; set; }
        public string DetailedTooltipEn { get; set; }

        public string Title
        {
            get { return AppLang.T(TitleTr ?? "", TitleEn ?? TitleTr ?? ""); }
        }

        public string Description
        {
            get { return AppLang.T(DescriptionTr ?? "", DescriptionEn ?? DescriptionTr ?? ""); }
        }

        public string WarningNote
        {
            get { return AppLang.T(WarningNoteTr ?? "", WarningNoteEn ?? WarningNoteTr ?? ""); }
        }

        public string DetailedTooltip
        {
            get { return AppLang.T(DetailedTooltipTr ?? "", DetailedTooltipEn ?? DetailedTooltipTr ?? ""); }
        }

        public StepRecommendation Recommendation { get; set; }
        public bool IsDefaultSelected { get; set; }

        public bool HasWarningNote
        {
            get { return !string.IsNullOrEmpty(WarningNote); }
        }

        public bool HasInfoTooltip
        {
            get { return !string.IsNullOrWhiteSpace(CombinedInfoTooltip); }
        }

        public string CombinedInfoTooltip
        {
            get
            {
                string w = WarningNote;
                string d = DetailedTooltip;
                if (!string.IsNullOrWhiteSpace(w) && !string.IsNullOrWhiteSpace(d) && !string.Equals(w, d, StringComparison.OrdinalIgnoreCase))
                    return d + "\n\n⚠ " + w;
                if (!string.IsNullOrWhiteSpace(d)) return d;
                return w ?? "";
            }
        }

        public string RecommendationBadgeText
        {
            get
            {
                switch (Recommendation)
                {
                    case StepRecommendation.Recommended: return AppLang.T("Önerilen", "Recommended");
                    case StepRecommendation.Caution: return AppLang.T("Dikkat", "Caution");
                    default: return AppLang.T("İsteğe Bağlı", "Optional");
                }
            }
        }

        private bool _isSelected = true;
        public bool IsSelected
        {
            get { return _isSelected; }
            set { _isSelected = value; OnPropertyChanged("IsSelected"); }
        }

        private bool _isVisibleInList = true;
        public bool IsVisibleInList
        {
            get { return _isVisibleInList; }
            set
            {
                if (_isVisibleInList != value)
                {
                    _isVisibleInList = value;
                    OnPropertyChanged("IsVisibleInList");
                }
            }
        }

        public bool HasReclaimableData
        {
            get { return _hasAnalysis && (_analyzedBytes > 0 || _analyzedFileCount > 0); }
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
            set { _duration = value; OnPropertyChanged("Duration"); OnPropertyChanged("StatusText"); }
        }

        private long _analyzedBytes = 0;
        public long AnalyzedBytes
        {
            get { return _analyzedBytes; }
        }

        private int _analyzedFileCount = 0;
        public int AnalyzedFileCount
        {
            get { return _analyzedFileCount; }
        }

        private bool _hasAnalysis = false;
        public bool HasAnalysis
        {
            get { return _hasAnalysis; }
        }

        private bool _analysisIsRam = false;
        private string _analysisNoteTr = "";
        private string _analysisNoteEn = "";

        public string AnalysisText
        {
            get
            {
                if (!_hasAnalysis) return "";
                if (!string.IsNullOrEmpty(_analysisNoteTr) || !string.IsNullOrEmpty(_analysisNoteEn))
                    return AppLang.T(_analysisNoteTr, _analysisNoteEn);
                if (_analysisIsRam)
                {
                    return _analyzedBytes > 0
                        ? string.Format("~{0} RAM", CleanUpEngine.FormatBytes(_analyzedBytes))
                        : AppLang.T("RAM hazır", "RAM ready");
                }
                if (_analyzedBytes <= 0 && _analyzedFileCount <= 0)
                    return AppLang.T("Temiz", "Clean");
                if (_analyzedFileCount > 0)
                    return string.Format("~{0} ({1:N0})", CleanUpEngine.FormatBytes(_analyzedBytes), _analyzedFileCount);
                return string.Format("~{0}", CleanUpEngine.FormatBytes(_analyzedBytes));
            }
        }

        public void SetAnalysis(long bytes, int fileCount, bool isRam = false)
        {
            _analyzedBytes = bytes;
            _analyzedFileCount = fileCount;
            _analysisIsRam = isRam;
            _analysisNoteTr = "";
            _analysisNoteEn = "";
            _hasAnalysis = true;
            OnPropertyChanged("AnalyzedBytes");
            OnPropertyChanged("AnalyzedFileCount");
            OnPropertyChanged("HasAnalysis");
            OnPropertyChanged("HasReclaimableData");
            OnPropertyChanged("AnalysisText");
        }

        public void SetAnalysisNote(string tr, string en)
        {
            _analyzedBytes = 0;
            _analyzedFileCount = 0;
            _analysisIsRam = false;
            _analysisNoteTr = tr ?? "";
            _analysisNoteEn = en ?? "";
            _hasAnalysis = true;
            OnPropertyChanged("AnalyzedBytes");
            OnPropertyChanged("AnalyzedFileCount");
            OnPropertyChanged("HasAnalysis");
            OnPropertyChanged("HasReclaimableData");
            OnPropertyChanged("AnalysisText");
        }

        public void ClearAnalysis()
        {
            _analyzedBytes = 0;
            _analyzedFileCount = 0;
            _analysisIsRam = false;
            _analysisNoteTr = "";
            _analysisNoteEn = "";
            _hasAnalysis = false;
            OnPropertyChanged("AnalyzedBytes");
            OnPropertyChanged("AnalyzedFileCount");
            OnPropertyChanged("HasAnalysis");
            OnPropertyChanged("HasReclaimableData");
            OnPropertyChanged("AnalysisText");
        }

        public void RefreshLocalizedTexts()
        {
            OnPropertyChanged("Id");
            OnPropertyChanged("Title");
            OnPropertyChanged("Description");
            OnPropertyChanged("WarningNote");
            OnPropertyChanged("DetailedTooltip");
            OnPropertyChanged("HasWarningNote");
            OnPropertyChanged("HasInfoTooltip");
            OnPropertyChanged("CombinedInfoTooltip");
            OnPropertyChanged("RecommendationBadgeText");
            OnPropertyChanged("StatusText");
            OnPropertyChanged("AnalysisText");
        }

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case StepStatus.Pending: return AppLang.T("Sırada", "Queued");
                    case StepStatus.Running: return AppLang.T("İşleniyor...", "Running...");
                    case StepStatus.Completed:
                        return string.IsNullOrEmpty(Duration)
                            ? AppLang.T("Tamamlandı", "Done")
                            : string.Format(AppLang.T("Tamamlandı ({0})", "Done ({0})"), Duration);
                    case StepStatus.Warning:
                        return string.IsNullOrEmpty(Duration)
                            ? AppLang.T("Uyarı", "Warning")
                            : string.Format(AppLang.T("Uyarı ({0})", "Warning ({0})"), Duration);
                    case StepStatus.Error:
                        return string.IsNullOrEmpty(Duration)
                            ? AppLang.T("Hata", "Error")
                            : string.Format(AppLang.T("Hata ({0})", "Error ({0})"), Duration);
                    case StepStatus.Skipped: return AppLang.T("Atlandı", "Skipped");
                    default: return AppLang.T("Bekliyor", "Ready");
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

        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO
        {
            public int cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

        const uint SHERB_NOCONFIRMATION = 0x00000001;
        const uint SHERB_NOPROGRESSUI = 0x00000002;
        const uint SHERB_NOSOUND = 0x00000004;

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
        static extern UInt32 DnsFlushResolverCache();

        private static readonly object _logLock = new object();
        private const long MaxLogFileBytes = 5L * 1024L * 1024L;

        public static string WindowsDirectory
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows); }
        }

        public static string ProgramDataDirectory
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); }
        }

        public static string SystemDriveRoot
        {
            get
            {
                string r = Path.GetPathRoot(WindowsDirectory);
                return string.IsNullOrEmpty(r) ? @"C:\" : r;
            }
        }

        public static string SystemDriveLetter
        {
            get { return SystemDriveRoot.Substring(0, 1); }
        }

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
                App.ReleaseSingleInstanceMutex();
                var proc = new ProcessStartInfo
                {
                    FileName = Process.GetCurrentProcess().MainModule.FileName,
                    Arguments = "--relaunch",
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
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}", DateTime.Now, level, message);
            lock (_logLock)
            {
                try
                {
                    if (File.Exists(MasterLogFile))
                    {
                        var fi = new FileInfo(MasterLogFile);
                        if (fi.Length >= MaxLogFileBytes)
                        {
                            string oldLog = Path.Combine(LogDirectory, "CoreCare_Log.old.txt");
                            if (File.Exists(oldLog))
                                File.Delete(oldLog);
                            File.Move(MasterLogFile, oldLog);
                        }
                    }
                    File.AppendAllText(MasterLogFile, line + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }

            if (LogCallback != null)
            {
                LogCallback(level, message);
            }
        }

        public long GetFreeDiskSpaceBytes(string driveLetter = null)
        {
            try
            {
                var drive = new DriveInfo(string.IsNullOrEmpty(driveLetter) ? SystemDriveLetter : driveLetter);
                if (drive.IsReady)
                    return drive.AvailableFreeSpace;
            }
            catch { }
            return 0;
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

        public static List<CleanStepItem> BuildRawDefaultSteps()
        {
            return new List<CleanStepItem>
            {
                // --- ÖNERİLEN RUTİN BAKIM (Varsayılan Seçili: 1 - 15) ---
                new CleanStepItem
                {
                    Id = 1, Key = "StandbyRam",
                    TitleTr = "RAM Standby Önbelleğini Boşalt",
                    TitleEn = "Purge Standby RAM Cache",
                    DescriptionTr = @"Yalnızca beklemedeki (Standby) RAM önbelleğini temizler; aktif uygulamalara dokunmaz",
                    DescriptionEn = "Frees only Windows Standby cached memory; never touches active app working sets or pagefile",
                    DetailedTooltipTr = "Yalnızca Windows Standby (önbelleğe alınmış, işi bitmiş) RAM listesini serbest bırakır.\nÇalışan oyun/uygulamaların aktif çalışma kümelerine (Working Set) ve pagefile'a kesinlikle dokunmaz; anlık takılma veya gereksiz disk yazımı oluşturmaz.",
                    DetailedTooltipEn = "Releases only the Windows Standby (cached, idle) RAM list.\nNever touches active Working Sets or forces pagefile writes, avoiding stutters in games and apps.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 2, Key = "TempFolders",
                    TitleTr = "Windows ve Kullanıcı Temp Klasörleri",
                    TitleEn = "Windows & User Temp Folders",
                    DescriptionTr = @"C:\Windows\Temp ve %temp% geçici kurulum/çalışma dosyaları",
                    DescriptionEn = @"C:\Windows\Temp and %temp% temporary installer & working files",
                    DetailedTooltipTr = "Programların ve Windows'un geride bıraktığı geçici kurulum ve çalışma dosyalarını temizler.\nAktif kullanılan kilitli dosyalar güvenle atlanır.",
                    DetailedTooltipEn = "Removes leftover temporary installer and runtime files from Windows and user temp folders.\nLocked files currently in use are safely skipped.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 3, Key = "WindowsUpdate",
                    TitleTr = "Windows Update Ön Bellek Dosyaları",
                    TitleEn = "Windows Update Download Cache",
                    DescriptionTr = @"SoftwareDistribution\Download (aktif servisler kontrollü yenilenir)",
                    DescriptionEn = @"SoftwareDistribution\Download (running services safely cycled)",
                    DetailedTooltipTr = "Kurulmuş eski Windows güncellemelerinin indirme önbelleğini temizler.\nYalnızca aktif olan güncelleme servisleri geçici durdurulup işlem sonunda tekrar açılır.",
                    DetailedTooltipEn = "Clears downloaded Windows Update installation packages.\nOnly currently running update services are paused temporarily and restored afterwards.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 4, Key = "DeliveryOpt",
                    TitleTr = "Teslim İyileştirme (Delivery Opt.)",
                    TitleEn = "Delivery Optimization Cache",
                    DescriptionTr = @"Windows Update P2P indirme önbelleği",
                    DescriptionEn = "Windows Update & Store P2P delivery cache files",
                    DetailedTooltipTr = "Windows Update ve Microsoft Store'un P2P teslim önbelleğinde biriken büyük paketleri temizler.",
                    DetailedTooltipEn = "Removes large cached packages stored by Windows Update and Microsoft Store Delivery Optimization.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 5, Key = "RecycleBin",
                    TitleTr = "Tüm Disklerdeki Geri Dönüşüm Kutuları",
                    TitleEn = "Recycle Bins (All Drives)",
                    DescriptionTr = @"Tüm bağlı sürücülerdeki silinmiş çöp kutusu verileri",
                    DescriptionEn = "Permanently empties Recycle Bins across all connected drives",
                    DetailedTooltipTr = "Sistemdeki tüm sabit ve çıkarılabilir sürücülerin Geri Dönüşüm Kutularını kalıcı olarak boşaltır.",
                    DetailedTooltipEn = "Empties the Recycle Bin on every fixed and removable drive connected to this PC.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 6, Key = "ErrorReports",
                    TitleTr = "Hata Raporları & Bellek Dökümleri",
                    TitleEn = "Error Reports & Crash Dumps",
                    DescriptionTr = @"MEMORY.DMP, Minidump, CrashDumps ve WER hata günlükleri",
                    DescriptionEn = "MEMORY.DMP, Minidump, CrashDumps, and Windows Error Reporting logs",
                    DetailedTooltipTr = "Eski uygulama çökmeleri ve mavi ekranlardan kalan büyük bellek dökümlerini (CrashDumps, Minidump, WER) temizler.",
                    DetailedTooltipEn = "Removes old BSOD memory dumps, app crash dumps, and Windows Error Reporting archives.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 7, Key = "GpuShaderCache",
                    TitleTr = "DirectX ve GPU Shader Ön Belleği",
                    TitleEn = "DirectX & GPU Shader Caches",
                    DescriptionTr = @"NVIDIA (DXCache/ota-artifacts), AMD, Intel ve DirectX önbellekleri",
                    DescriptionEn = "NVIDIA (DXCache/ota-artifacts), AMD, Intel, and DirectX shader caches",
                    WarningNoteTr = "Silinince oyunların ilk açılışında shader önbelleği yeniden derlenirken kısa süreli takılma olabilir.",
                    WarningNoteEn = "Games may briefly stutter on first launch while shader caches recompile.",
                    DetailedTooltipTr = "TERCİHE BAĞLI: Eski GPU sürücü indirme paketleri (NVIDIA ota-artifacts) ve DirectX/Shader önbelleklerini temizler.\nNVIDIA UpdateFramework çekirdek yapılandırmasına dokunulmaz; temizlik sonrası oyunların ilk açılışında shader yeniden derlenebilir.",
                    DetailedTooltipEn = "OPTIONAL: Clears DirectX, NVIDIA, AMD, Intel shader caches and NVIDIA OTA installer artifacts.\nNever touches NVIDIA UpdateFramework core settings or profiles; games may briefly recompile shaders on next launch.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 8, Key = "BrowserCaches",
                    TitleTr = "Web Tarayıcı Önbellekleri",
                    TitleEn = "Web Browser Caches",
                    DescriptionTr = @"Chrome, Edge, Brave, Firefox, Opera, WebView2 (Şifreler korunur)",
                    DescriptionEn = "Chrome, Edge, Brave, Firefox, Opera, Vivaldi, WebView2 (Passwords kept)",
                    DetailedTooltipTr = "Tarayıcıların yalnızca geçici web ve medya önbelleklerini siler.\nKayıtlı şifreler, yer imleri, eklentiler ve oturumlar kesinlikle korunur.",
                    DetailedTooltipEn = "Clears only temporary web, code, and GPU caches across installed browsers.\nSaved passwords, bookmarks, cookies, extensions, and sessions are preserved.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 9, Key = "ThumbIconCache",
                    TitleTr = "Küçük Resim ve Simge Ön Belleği",
                    TitleEn = "Thumbnail & Icon Cache",
                    DescriptionTr = @"IconCache ve thumbcache dosyalarını yeniler (Explorer kısa süre tazelenir)",
                    DescriptionEn = "Rebuilds IconCache & thumbcache databases (Explorer briefly refreshes)",
                    DetailedTooltipTr = "Bozuk veya şişmiş küçük resim ve uygulama simgesi önbelleklerini sıfırlar.\nDosya kilitlerini açmak için Windows Gezgini birkaç saniyeliğine yenilenir.",
                    DetailedTooltipEn = "Resets corrupted or bloated thumbnail and icon cache databases.\nTemporarily refreshes Windows Explorer to release file locks.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 10, Key = "ExplorerMru",
                    TitleTr = "Dosya Gezgini Geçmişi & Çalıştır MRU",
                    TitleEn = "Explorer Recent & Run MRU History",
                    DescriptionTr = @"Hızlı Erişim son kullanılan kısayolları ve Win+R geçmişini temizler",
                    DescriptionEn = "Clears Quick Access recent shortcuts and Win+R command history",
                    DetailedTooltipTr = "Son açılan dosya kısayollarını (Recent) ve Çalıştır (Win+R) komut geçmişini temizler.\nGerçek dosyalarınıza kesinlikle dokunulmaz.",
                    DetailedTooltipEn = "Clears recent file shortcuts and Win+R run dialog history.\nNever touches any of your actual files.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 11, Key = "SearchHistory",
                    TitleTr = "Windows Arama Geçmişi (Başlat & Gezgin)",
                    TitleEn = "Windows Search History (Start & Explorer)",
                    DescriptionTr = @"Cihaz arama geçmişini, Başlat arama önbelleğini ve Gezgin arama kayıtlarını siler",
                    DescriptionEn = "Clears device search history, Start search cache, and Explorer queries",
                    DetailedTooltipTr = "Dosya Gezgini arama/adres geçmişi (WordWheelQuery, TypedPaths) ile Başlat/Görev Çubuğu cihaz arama geçmişi kayıtlarını temizler.\nUygulama ve Ayarlar arama dizinlerine (AppsIndex/settings.db) dokunmaz.",
                    DetailedTooltipEn = "Clears File Explorer search/path history and Start/Taskbar device search history.\nPreserves local AppsIndex and Settings search databases.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 12, Key = "EventLogs",
                    TitleTr = "Windows Olay Günlükleri (Hızlı Motor)",
                    TitleEn = "Windows Event Logs (Fast Native Engine)",
                    DescriptionTr = @"Sistem, uygulama ve güvenlik olay günlükleri (.NET API)",
                    DescriptionEn = "System, Application, and Security event logs via native .NET API",
                    DetailedTooltipTr = "Windows Olay Görüntüleyicisi (Event Viewer) altında biriken eski kayıtları hızlı yerel .NET motoruyla temizler.",
                    DetailedTooltipEn = "Clears accumulated Windows Event Viewer logs rapidly using the native .NET EventLogSession API.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 13, Key = "DefenderHistory",
                    TitleTr = "Windows Defender Tarama Geçmişi",
                    TitleEn = "Windows Defender Scan History",
                    DescriptionTr = @"Eski algılama ve tarama geçmişi kayıtlarını temizler",
                    DescriptionEn = "Clears old detection and scan result logs",
                    DetailedTooltipTr = "Windows Güvenliği altında biriken eski tarama sonuçlarını ve tehdit geçmişi kayıtlarını temizler.\nGerçek zamanlı korumayı etkilemez.",
                    DetailedTooltipEn = "Clears old Windows Security scan results and detection history.\nDoes not affect real-time antivirus protection.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 14, Key = "DnsCache",
                    TitleTr = "DNS Ön Belleği (DNS Cache)",
                    TitleEn = "DNS Resolver Cache",
                    DescriptionTr = @"Eski alan adı çözümleme kayıtları temizlenir",
                    DescriptionEn = "Flushes stale DNS hostname resolution records",
                    DetailedTooltipTr = "Windows DNS çözümleyici önbelleğini sıfırlayarak güncel alan adı çözümlemesi sağlar.",
                    DetailedTooltipEn = "Flushes the Windows DNS resolver cache to refresh domain lookups.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },
                new CleanStepItem
                {
                    Id = 15, Key = "ArpNetCache",
                    TitleTr = "ARP Tablosu ve Ağ Ön Belleği",
                    TitleEn = "ARP Table & NetBIOS Cache",
                    DescriptionTr = @"Adres çözümleme tablosu ve NetBIOS ön belleğini tazeler",
                    DescriptionEn = "Refreshes local ARP table and NetBIOS name cache",
                    DetailedTooltipTr = "Yerel ağ ARP ve NetBIOS ad önbelleğini tazeleyerek eski ağ eşleşmelerini temizler.",
                    DetailedTooltipEn = "Flushes local network ARP mappings and NetBIOS name cache.",
                    Recommendation = StepRecommendation.Recommended,
                    IsSelected = true, IsDefaultSelected = true
                },

                // --- TERCİHE BAĞLI (Varsayılan Kapalı: 16 - 20) ---
                new CleanStepItem
                {
                    Id = 16, Key = "AppCaches",
                    TitleTr = "Uygulama Önbellekleri (Discord, Spotify, Steam...)",
                    TitleEn = "App Caches (Discord, Spotify, Steam, Teams...)",
                    DescriptionTr = @"Discord, Spotify, Telegram, Steam, Teams, Slack ve VS Code önbellekleri",
                    DescriptionEn = "Safe media/web caches for Discord, Spotify, Telegram, Steam, Teams, Slack, VS Code",
                    WarningNoteTr = "Oturumlar korunur; ilk açılışta görseller/medya yeniden önbelleğe alınır.",
                    WarningNoteEn = "Logins stay safe; thumbnails and streamed media will re-cache on next launch.",
                    DetailedTooltipTr = "TERCİHE BAĞLI: Discord, Spotify, Telegram Desktop, Steam (depotcache/htmlcache), Teams, Slack ve VS Code'un yalnızca güvenli geçici önbelleklerini temizler.\nOturumlarınıza, oyun dosyalarınıza veya ayarlarınıza dokunmaz.",
                    DetailedTooltipEn = "OPTIONAL: Cleans only safe regenerable caches for Discord, Spotify, Telegram, Steam (depotcache/htmlcache), Teams, Slack, and VS Code.\nNever touches accounts, settings, or installed games.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 17, Key = "DevCaches",
                    TitleTr = "Geliştirici Araç Önbellekleri (npm, NuGet, pip...)",
                    TitleEn = "Developer Tool Caches (npm, NuGet, pip, Yarn...)",
                    DescriptionTr = @"npm-cache, NuGet HTTP/v3-cache, pip, Yarn, Gradle build-cache, go-build",
                    DescriptionEn = "Safe download caches: npm-cache, NuGet v3-cache, pip, Yarn, Gradle, Go",
                    WarningNoteTr = "Yalnızca indirme önbellekleri silinir (.nuget\\packages ve proje klasörlerine dokunulmaz).",
                    WarningNoteEn = "Download caches only (.nuget\\packages and project folders are never touched).",
                    DetailedTooltipTr = "TERCİHE BAĞLI: Yalnızca güvenle yeniden indirilebilen paket önbelleklerini (npm-cache, NuGet v3-cache/plugins-cache, pip/cache, Yarn/Cache, Gradle build-cache-1, go-build) temizler.\nKurulu projelerinize veya .nuget\\packages klasörüne kesinlikle dokunmaz.",
                    DetailedTooltipEn = "OPTIONAL: Cleans only safe download/build caches (npm-cache, NuGet v3-cache/plugins-cache, pip/cache, Yarn/Cache, Gradle build-cache-1, go-build).\nNever touches .nuget\\packages or active project dependencies.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 18, Key = "Prefetch",
                    TitleTr = "Windows Prefetch Ön Belleği",
                    TitleEn = "Windows Prefetch Cache",
                    DescriptionTr = @"C:\Windows\Prefetch uygulama başlatma önbelleğini temizler",
                    DescriptionEn = @"Clears C:\Windows\Prefetch application launch cache",
                    WarningNoteTr = "Silinince sık kullanılan uygulamaların ilk açılışı geçici olarak yavaşlayabilir.",
                    WarningNoteEn = "Frequent apps may open slightly slower once while Windows rebuilds Prefetch.",
                    DetailedTooltipTr = "TERCİHE BAĞLI: Windows, uygulamaları daha hızlı başlatmak için Prefetch önbelleği tutar.\nTemizlendiğinde Windows önbelleği yeniden oluştururken birkaç açılışta geçici yavaşlama olabilir.",
                    DetailedTooltipEn = "OPTIONAL: Windows uses Prefetch to speed up app launches.\nClearing it may briefly slow down the next few launches while Windows rebuilds it.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 19, Key = "DismWinSxS",
                    TitleTr = "DISM Bileşen Deposu Temizliği (WinSxS)",
                    TitleEn = "DISM Component Store Cleanup (WinSxS)",
                    DescriptionTr = "Eski güncelleme kopyalarını temizler (2–5 dk; geri alımı siler)",
                    DescriptionEn = "Compresses old update files (2–5 min; removes rollback data)",
                    WarningNoteTr = "",
                    WarningNoteEn = "",
                    DetailedTooltipTr = "TERCİHE BAĞLI: DISM /StartComponentCleanup çalıştırır.\nSistem hızına göre 2–5 dakika sürebilir ve eski Windows güncellemelerini geri alma paketlerini kalıcı olarak kaldırır. Ayda bir kez önerilir.",
                    DetailedTooltipEn = "OPTIONAL: Runs DISM /StartComponentCleanup.\nMay take 2–5 minutes and permanently removes rollback data for older Windows updates. Recommended once a month.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                },
                new CleanStepItem
                {
                    Id = 20, Key = "WindowsOld",
                    TitleTr = "Eski Windows Sürüm Kalıntıları",
                    TitleEn = "Previous Windows Installation Files",
                    DescriptionTr = "Windows.old klasörlerini temizler (önceki sürüme dönüşü siler)",
                    DescriptionEn = "Cleans Windows.old folders (removes previous Windows rollback)",
                    WarningNoteTr = "",
                    WarningNoteEn = "",
                    DetailedTooltipTr = "TERCİHE BAĞLI: Büyük Windows yükseltmesi sonrası kalan Windows.old klasörünü temizleyerek 15–25 GB alan kazandırır.\nSilindikten sonra önceki Windows sürümüne geri dönme (Rollback) seçeneği kaldırılır; güncel sisteminiz sorunsuzsa seçebilirsiniz.",
                    DetailedTooltipEn = "OPTIONAL: Reclaims 15–25 GB left behind after major Windows upgrades.\nOnce deleted, rolling back to the previous Windows version is removed; safe to clean if Windows runs fine.",
                    Recommendation = StepRecommendation.Optional,
                    IsSelected = false, IsDefaultSelected = false
                }
            };
        }

        public static List<CleanStepItem> CreateDefaultSteps()
        {
            var list = BuildRawDefaultSteps();
            SortSteps(list);
            return list;
        }

        public static void SortSteps(IList<CleanStepItem> steps)
        {
            if (steps == null || steps.Count == 0) return;
            var culture = new System.Globalization.CultureInfo(AppLang.IsEnglish ? "en-US" : "tr-TR");
            var comparer = StringComparer.Create(culture, true);

            var sorted = steps
                .OrderBy(s => s.IsSelected ? 0 : 1)
                .ThenBy(s => s.Title ?? "", comparer)
                .ToList();

            steps.Clear();
            for (int i = 0; i < sorted.Count; i++)
            {
                sorted[i].Id = i + 1;
                steps.Add(sorted[i]);
            }
        }

        public async Task<bool> CreateRestorePointAsync()
        {
            return await Task.Run(() =>
            {
                WriteLog("INFO", AppLang.T("Sistem Geri Yükleme Noktası oluşturuluyor...", "Creating Windows System Restore Point..."));
                try
                {
                    string psCmd = "-NoProfile -Command \"" +
                        "Enable-ComputerRestore -Drive ($env:SystemDrive + '\\') -ErrorAction SilentlyContinue; " +
                        "Checkpoint-Computer -Description 'CoreCare_Backup' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\"";
                    int res = RunCommandSync("powershell.exe", psCmd);
                    if (res == 0)
                    {
                        WriteLog("SUCCESS", AppLang.T("Sistem Geri Yükleme Noktası başarıyla oluşturuldu.", "System Restore Point created successfully."));
                        return true;
                    }
                    else
                    {
                        WriteLog("WARN", AppLang.T(
                            "Geri yükleme noktası oluşturulamadı (Sistem koruması kapalı olabilir veya 24 saatlik Windows sınırı dolmuş olabilir).",
                            "Could not create restore point (System Protection may be disabled or Windows 24-hour frequency limit reached)."));
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    WriteLog("ERROR", AppLang.T("Geri yükleme noktası hatası: ", "Restore point error: ") + ex.Message);
                    return false;
                }
            });
        }

        public async Task<AnalysisSummary> AnalyzeStepsAsync(List<CleanStepItem> steps, CancellationToken token)
        {
            var summary = new AnalysisSummary();
            if (steps == null || steps.Count == 0) return summary;

            WriteLog("INFO", AppLang.T(
                "Ön Analiz (Dry-Run) başlatıldı — hiçbir dosya silinmeyecek...",
                "Dry-Run Analysis started — read-only scan, no files will be deleted..."));

            var sw = Stopwatch.StartNew();
            int total = steps.Count;

            for (int i = 0; i < total; i++)
            {
                if (token.IsCancellationRequested)
                {
                    summary.WasCancelled = true;
                    break;
                }

                var step = steps[i];
                int percent = (int)((double)(i + 1) / total * 100);
                if (ProgressCallback != null)
                {
                    ProgressCallback(percent, string.Format(
                        AppLang.T("Analiz [{0}/{1}]: {2}", "Analyzing [{0}/{1}]: {2}"),
                        i + 1, total, step.Title));
                }

                long stepBytes = 0;
                int stepFiles = 0;
                bool isRam = false;
                string noteTr = null;
                string noteEn = null;

                await Task.Run(() =>
                {
                    AnalyzeStepByKey(step.Key, out stepBytes, out stepFiles, out isRam, out noteTr, out noteEn, token);
                });

                if (token.IsCancellationRequested)
                {
                    summary.WasCancelled = true;
                    break;
                }

                if (!string.IsNullOrEmpty(noteTr) || !string.IsNullOrEmpty(noteEn))
                {
                    step.SetAnalysisNote(noteTr, noteEn);
                }
                else
                {
                    step.SetAnalysis(stepBytes, stepFiles, isRam);
                }

                if (isRam)
                {
                    summary.StandbyRamBytes = stepBytes;
                }
                else if (step.IsSelected)
                {
                    summary.TotalDiskBytes += stepBytes;
                    summary.TotalFileCount += stepFiles;
                }

                summary.AnalyzedStepCount++;
            }

            sw.Stop();
            if (ProgressCallback != null)
            {
                ProgressCallback(summary.WasCancelled ? 0 : 100,
                    summary.WasCancelled
                        ? AppLang.T("Analiz durduruldu.", "Analysis cancelled.")
                        : AppLang.T("Ön analiz tamamlandı (salt okunur).", "Dry-run analysis completed (read-only)."));
            }

            WriteLog("SUCCESS", string.Format(
                AppLang.T(
                    "Ön Analiz tamamlandı ({0:F2} sn): Seçili modüllerde tahmini ~{1} disk alanı ({2:N0} dosya) + ~{3} Standby RAM.",
                    "Dry-Run Analysis completed ({0:F2} s): Selected modules ~{1} reclaimable ({2:N0} files) + ~{3} Standby RAM."),
                sw.Elapsed.TotalSeconds,
                FormatBytes(summary.TotalDiskBytes),
                summary.TotalFileCount,
                FormatBytes(summary.StandbyRamBytes)));

            return summary;
        }

        private void AnalyzeStepByKey(string stepKey, out long bytes, out int files, out bool isRam, out string noteTr, out string noteEn, CancellationToken token)
        {
            bytes = 0;
            files = 0;
            isRam = false;
            noteTr = null;
            noteEn = null;

            switch (stepKey)
            {
                case "StandbyRam":
                    isRam = true;
                    bytes = MemoryOptimizer.GetSystemCacheBytes();
                    break;

                case "TempFolders":
                    MeasureDirectories(GetTempTargetDirs(), ref bytes, ref files, token);
                    break;

                case "WindowsUpdate":
                    MeasureDirectorySafe(Path.Combine(WindowsDirectory, @"SoftwareDistribution\Download"), ref bytes, ref files, token);
                    break;

                case "DeliveryOpt":
                    MeasureDirectorySafe(Path.Combine(WindowsDirectory, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"), ref bytes, ref files, token);
                    break;

                case "RecycleBin":
                    QueryRecycleBinStats(out bytes, out files);
                    break;

                case "ErrorReports":
                    List<string> errDirs;
                    List<string> errFiles;
                    GetErrorReportTargets(out errDirs, out errFiles);
                    MeasureFiles(errFiles, ref bytes, ref files);
                    MeasureDirectories(errDirs, ref bytes, ref files, token);
                    break;

                case "GpuShaderCache":
                    MeasureDirectories(GetGpuShaderCacheDirs(), ref bytes, ref files, token);
                    break;

                case "BrowserCaches":
                    MeasureDirectories(GetBrowserCacheDirs(), ref bytes, ref files, token);
                    break;

                case "ThumbIconCache":
                    MeasureFiles(GetThumbIconCacheFiles(), ref bytes, ref files);
                    break;

                case "ExplorerMru":
                    string recent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent");
                    MeasureDirectorySafe(recent, ref bytes, ref files, token);
                    break;

                case "SearchHistory":
                    List<string> searchDirs;
                    List<string> searchFiles;
                    GetSearchHistoryTargets(out searchDirs, out searchFiles);
                    MeasureFiles(searchFiles, ref bytes, ref files);
                    MeasureDirectories(searchDirs, ref bytes, ref files, token);
                    break;

                case "EventLogs":
                    noteTr = "Olay günlükleri";
                    noteEn = "Event logs";
                    break;

                case "DefenderHistory":
                    MeasureDirectories(GetDefenderHistoryDirs(), ref bytes, ref files, token);
                    break;

                case "DnsCache":
                    noteTr = "DNS önbelleği";
                    noteEn = "DNS cache";
                    break;

                case "ArpNetCache":
                    noteTr = "Ağ tablosu";
                    noteEn = "Network cache";
                    break;

                case "AppCaches":
                    MeasureDirectories(GetAppCacheDirs(), ref bytes, ref files, token);
                    break;

                case "DevCaches":
                    MeasureDirectories(GetDevCacheDirs(), ref bytes, ref files, token);
                    break;

                case "Prefetch":
                    MeasureDirectorySafe(Path.Combine(WindowsDirectory, "Prefetch"), ref bytes, ref files, token);
                    break;

                case "DismWinSxS":
                    noteTr = "Derin WinSxS";
                    noteEn = "Deep WinSxS";
                    break;

                case "WindowsOld":
                    MeasureDirectories(GetWindowsOldDirs(), ref bytes, ref files, token, 60000);
                    break;
            }
        }

        private void QueryRecycleBinStats(out long bytes, out int items)
        {
            bytes = 0;
            items = 0;
            try
            {
                var info = new SHQUERYRBINFO();
                info.cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO));
                int hr = SHQueryRecycleBin(null, ref info);
                if (hr == 0)
                {
                    bytes = Math.Max(0L, info.i64Size);
                    items = (int)Math.Min(int.MaxValue, Math.Max(0L, info.i64NumItems));
                }
            }
            catch { }
        }

        private void MeasureFiles(IEnumerable<string> paths, ref long bytes, ref int files)
        {
            if (paths == null) return;
            foreach (var path in paths)
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) continue;
                try
                {
                    var fi = new FileInfo(path);
                    bytes += fi.Length;
                    files++;
                }
                catch { }
            }
        }

        private void MeasureDirectories(IEnumerable<string> paths, ref long bytes, ref int files, CancellationToken token, int maxFilesCap = 120000)
        {
            if (paths == null) return;
            foreach (var path in paths)
            {
                if (token.IsCancellationRequested || files >= maxFilesCap) break;
                MeasureDirectorySafe(path, ref bytes, ref files, token, maxFilesCap);
            }
        }

        private void MeasureDirectorySafe(string path, ref long bytes, ref int files, CancellationToken token, int maxFilesCap = 120000)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            var stack = new Stack<DirectoryInfo>();
            try { stack.Push(new DirectoryInfo(path)); }
            catch { return; }

            while (stack.Count > 0)
            {
                if (token.IsCancellationRequested || files >= maxFilesCap) break;
                var dir = stack.Pop();
                try
                {
                    if ((dir.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        continue;

                    FileInfo[] dirFiles = null;
                    try { dirFiles = dir.GetFiles(); } catch { }
                    if (dirFiles != null)
                    {
                        for (int i = 0; i < dirFiles.Length; i++)
                        {
                            if (token.IsCancellationRequested || files >= maxFilesCap) break;
                            try
                            {
                                bytes += dirFiles[i].Length;
                                files++;
                            }
                            catch { }
                        }
                    }

                    DirectoryInfo[] subDirs = null;
                    try { subDirs = dir.GetDirectories(); } catch { }
                    if (subDirs != null)
                    {
                        for (int i = 0; i < subDirs.Length; i++)
                            stack.Push(subDirs[i]);
                    }
                }
                catch { }
            }
        }

        public async Task<string> ExecuteStepsAsync(List<CleanStepItem> steps, CancellationToken token)
        {
            Interlocked.Exchange(ref _totalDeletedBytes, 0);
            Interlocked.Exchange(ref _totalFilesDeleted, 0);
            Interlocked.Exchange(ref _freedRamBytes, 0);

            WriteLog("INFO", "================================================================================");
            WriteLog("INFO", string.Format("CoreCare Temizlik Başlatıldı. Yönetici: {0}", IsAdministrator()));
            WriteLog("INFO", "================================================================================");

            long initialFree = GetFreeDiskSpaceBytes();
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
                step.Duration = string.Format(AppLang.T("{0:F2} sn", "{0:F2} s"), stepStopwatch.Elapsed.TotalSeconds);

                if (token.IsCancellationRequested)
                {
                    wasCancelled = true;
                    step.Status = StepStatus.Skipped;
                    WriteLog("WARN", string.Format(AppLang.T("Adım {0}/{1} yarıda durduruldu: {2}", "Step {0}/{1} interrupted: {2}"), step.Id, steps.Count, step.Title));
                    break;
                }

                step.Status = resultStatus;

                WriteLog(resultStatus == StepStatus.Completed ? "SUCCESS" : (resultStatus == StepStatus.Warning ? "WARN" : "ERROR"),
                    string.Format(AppLang.T("Adım {0}/{1} Bitti ({2}): {3} [{4}]", "Step {0}/{1} Finished ({2}): {3} [{4}]"), step.Id, steps.Count, step.Duration, step.Title, step.StatusText));
            }

            stopwatchTotal.Stop();
            long finalFree = GetFreeDiskSpaceBytes();
            long freedBytes = finalFree - initialFree;
            long deletedBytes = TotalDeletedBytes;
            int deletedFiles = TotalFilesDeleted;

            string totalTimeStr = stopwatchTotal.Elapsed.TotalMinutes >= 1
                ? string.Format(AppLang.T("{0} dk {1} sn", "{0}m {1}s"), (int)stopwatchTotal.Elapsed.TotalMinutes, stopwatchTotal.Elapsed.Seconds)
                : string.Format(AppLang.T("{0:F2} sn", "{0:F2} s"), stopwatchTotal.Elapsed.TotalSeconds);

            if (ProgressCallback != null)
            {
                if (wasCancelled)
                    ProgressCallback((int)((double)currentStepIndex / selectedCount * 100), AppLang.T("Temizlik kullanıcı tarafından durduruldu.", "Cleanup stopped by user."));
                else
                    ProgressCallback(100, AppLang.T("Tüm işlemler tamamlandı!", "All tasks completed!"));
            }

            string resultSummary = "";
            long freedRam = FreedRamBytes;
            if (freedBytes > 0)
            {
                resultSummary = string.Format(AppLang.T("{0} boş alan (Silinen: {1}, {2:N0} dosya)", "{0} freed (Deleted: {1}, {2:N0} files)"), FormatBytes(freedBytes), FormatBytes(deletedBytes), deletedFiles);
            }
            else if (deletedBytes > 0)
            {
                resultSummary = string.Format(AppLang.T("{0} önbellek temizlendi ({1:N0} dosya)", "{0} cache cleaned ({1:N0} files)"), FormatBytes(deletedBytes), deletedFiles);
            }
            else if (freedRam > 0)
            {
                resultSummary = string.Format(AppLang.T("RAM: {0} boşaltıldı", "RAM: {0} purged"), FormatBytes(freedRam));
            }
            else
            {
                resultSummary = wasCancelled ? "" : AppLang.T("Önbellekler temizlendi", "Caches cleaned");
            }

            if (freedRam > 0 && (freedBytes > 0 || deletedBytes > 0))
            {
                resultSummary = string.Format("{0} | RAM: {1}", resultSummary, FormatBytes(freedRam));
            }

            WriteLog("INFO", "================================================================================");
            if (wasCancelled)
                WriteLog("WARN", string.Format(AppLang.T("Temizlik durduruldu! Geçen Süre: {0}", "Cleanup stopped! Elapsed: {0}"), totalTimeStr));
            else
                WriteLog("SUCCESS", string.Format(AppLang.T("Tüm işlemler tamamlandı! Toplam Süre: {0}", "All operations completed! Total time: {0}"), totalTimeStr));
            if (!string.IsNullOrEmpty(resultSummary))
                WriteLog("SUCCESS", string.Format(AppLang.T("Temizlik Özeti: {0} (Silinen dosya sayısı: {1:N0})", "Cleanup Summary: {0} (Files deleted: {1:N0})"), resultSummary, deletedFiles));
            WriteLog("INFO", string.Format(AppLang.T("Log Dosyası: {0}", "Log File: {0}"), MasterLogFile));
            WriteLog("INFO", "================================================================================");

            return resultSummary;
        }

        public async Task<MemoryPurgeResult> PurgeStandbyMemoryAsync()
        {
            return await Task.Run(() =>
            {
                WriteLog("INFO", AppLang.T(
                    "Yalnızca RAM Standby önbelleği boşaltılıyor (aktif uygulamalara dokunulmaz)...",
                    "Purging Standby RAM cache only (active apps untouched)..."));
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
                    SmartDeleteDirectory(Path.Combine(WindowsDirectory, "Temp"), ref hasWarning, token);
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
                        SmartDeleteDirectory(Path.Combine(WindowsDirectory, @"SoftwareDistribution\Download"), ref hasWarning, token);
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
                        SmartDeleteDirectory(Path.Combine(WindowsDirectory, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"), ref hasWarning, token);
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
                    SmartDeleteFile(Path.Combine(WindowsDirectory, "MEMORY.DMP"), ref hasWarning);
                    SmartDeleteDirectory(Path.Combine(WindowsDirectory, "Minidump"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(WindowsDirectory, "LiveKernelReports"), ref hasWarning, token);
                    string localAppCrash = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    SmartDeleteDirectory(Path.Combine(localAppCrash, "CrashDumps"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(localAppCrash, @"Microsoft\Windows\WER"), ref hasWarning, token);
                    SmartDeleteDirectory(Path.Combine(ProgramDataDirectory, @"Microsoft\Windows\WER"), ref hasWarning, token);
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
                    SmartDeleteDirectory(Path.Combine(ProgramDataDirectory, @"NVIDIA Corporation\NVIDIA App\UpdateFramework\ota-artifacts"), ref hasWarning, token);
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
                        string detDir = Path.Combine(ProgramDataDirectory, @"Microsoft\Windows Defender\Scans\History\Service\DetectionHistory");
                        RunCommandSync("takeown", string.Format("/f \"{0}\" /r /d y", detDir), token);
                        RunCommandSync("icacls", string.Format("\"{0}\" /grant *S-1-5-32-544:F /t", detDir), token);
                        foreach (var dir in GetDefenderHistoryDirs())
                        {
                            SmartDeleteDirectory(dir, ref hasWarning, token);
                        }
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

                // ======================== TERCİHE BAĞLI & DİKKAT (16 - 20) ========================
                case "AppCaches": // Uygulama Önbellekleri (Discord, Spotify, Telegram, Steam, Teams, Slack, VS Code)
                    foreach (var dir in GetAppCacheDirs())
                    {
                        if (token.IsCancellationRequested) break;
                        SmartDeleteDirectory(dir, ref hasWarning, token);
                    }
                    break;

                case "DevCaches": // Geliştirici Araç Önbellekleri (npm, NuGet v3-cache, pip, Yarn, Gradle, Go)
                    foreach (var dir in GetDevCacheDirs())
                    {
                        if (token.IsCancellationRequested) break;
                        SmartDeleteDirectory(dir, ref hasWarning, token);
                    }
                    break;

                case "Prefetch": // Windows Prefetch
                    SmartDeleteDirectory(Path.Combine(WindowsDirectory, "Prefetch"), ref hasWarning, token);
                    break;

                case "DismWinSxS": // DISM Bileşen Temizliği
                    WriteLog("INFO", AppLang.T(
                        "DISM WinSxS bileşen deposu temizleniyor (sistem hızına bağlı olarak 2-5 dakika sürebilir)...",
                        "Cleaning DISM WinSxS component store (may take 2-5 minutes depending on system speed)..."));
                    int dismExit = RunCommandSync("dism.exe", "/online /cleanup-image /startcomponentcleanup /quiet", token);
                    if (dismExit != 0 && dismExit != -1)
                    {
                        WriteLog("WARN", string.Format(AppLang.T("DISM çıkış kodu: {0}", "DISM exit code: {0}"), dismExit));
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

        private List<string> GetTempTargetDirs()
        {
            return new List<string>
            {
                Path.Combine(WindowsDirectory, "Temp"),
                Path.GetTempPath()
            };
        }

        private void GetErrorReportTargets(out List<string> dirs, out List<string> files)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            files = new List<string> { Path.Combine(WindowsDirectory, "MEMORY.DMP") };
            dirs = new List<string>
            {
                Path.Combine(WindowsDirectory, "Minidump"),
                Path.Combine(WindowsDirectory, "LiveKernelReports"),
                Path.Combine(localApp, "CrashDumps"),
                Path.Combine(localApp, @"Microsoft\Windows\WER"),
                Path.Combine(ProgramDataDirectory, @"Microsoft\Windows\WER")
            };
        }

        private List<string> GetGpuShaderCacheDirs()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return new List<string>
            {
                Path.Combine(localApp, "D3DSCache"),
                Path.Combine(localApp, @"NVIDIA\GLCache"),
                Path.Combine(localApp, @"NVIDIA\DXCache"),
                Path.Combine(localApp, @"NVIDIA Corporation\NV_Cache"),
                Path.Combine(userProfile, @"AppData\LocalLow\NVIDIA\PerDriverVersion\DXCache"),
                Path.Combine(ProgramDataDirectory, @"NVIDIA Corporation\NVIDIA App\UpdateFramework\ota-artifacts"),
                Path.Combine(localApp, @"AMD\DXCache"),
                Path.Combine(localApp, @"AMD\GLCache"),
                Path.Combine(localApp, @"Intel\ShaderCache"),
                Path.Combine(localApp, @"Microsoft\DirectX Shader Cache")
            };
        }

        private List<string> GetThumbIconCacheFiles()
        {
            var result = new List<string>();
            string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string iconDb = Path.Combine(localData, "IconCache.db");
            if (File.Exists(iconDb)) result.Add(iconDb);

            string explorerCache = Path.Combine(localData, @"Microsoft\Windows\Explorer");
            if (Directory.Exists(explorerCache))
            {
                try
                {
                    result.AddRange(Directory.GetFiles(explorerCache, "thumbcache_*.db"));
                    result.AddRange(Directory.GetFiles(explorerCache, "iconcache_*.db"));
                }
                catch { }
            }
            return result;
        }

        private void GetSearchHistoryTargets(out List<string> dirs, out List<string> files)
        {
            string searchLocalApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string win10SearchCache = Path.Combine(searchLocalApp, @"Packages\Microsoft.Windows.Search_cw5n1h2txyewy\LocalState\DeviceSearchCache");
            string win11SearchWebView = Path.Combine(searchLocalApp, @"Packages\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\LocalState\EBWebView\Default");

            dirs = new List<string> { win10SearchCache };
            files = new List<string>();

            if (Directory.Exists(win11SearchWebView))
            {
                files.Add(Path.Combine(win11SearchWebView, "History"));
                files.Add(Path.Combine(win11SearchWebView, "History-journal"));
                dirs.Add(Path.Combine(win11SearchWebView, @"Local Storage\leveldb"));
                dirs.Add(Path.Combine(win11SearchWebView, @"IndexedDB\https_searchapp.bundleassets.example_0.indexeddb.leveldb"));
                dirs.Add(Path.Combine(win11SearchWebView, "Session Storage"));
            }
        }

        private List<string> GetDefenderHistoryDirs()
        {
            return new List<string>
            {
                Path.Combine(ProgramDataDirectory, @"Microsoft\Windows Defender\Scans\History\Service\DetectionHistory"),
                Path.Combine(ProgramDataDirectory, @"Microsoft\Windows Defender\Scans\History\Results\Quick"),
                Path.Combine(ProgramDataDirectory, @"Microsoft\Windows Defender\Scans\History\Results\Resource")
            };
        }

        private List<string> GetBrowserCacheDirs()
        {
            var result = new List<string>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            AddChromiumCacheDirs(Path.Combine(localApp, @"Google\Chrome\User Data"), result);
            AddChromiumCacheDirs(Path.Combine(localApp, @"Microsoft\Edge\User Data"), result);
            AddChromiumCacheDirs(Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data"), result);
            AddChromiumCacheDirs(Path.Combine(localApp, @"Vivaldi\User Data"), result);

            result.Add(Path.Combine(localApp, @"Opera Software\Opera Stable\Cache"));
            result.Add(Path.Combine(appData, @"Opera Software\Opera Stable\Cache"));
            result.Add(Path.Combine(localApp, @"Opera Software\Opera GX Stable\Cache"));
            result.Add(Path.Combine(appData, @"Opera Software\Opera GX Stable\Cache"));

            string ffProfiles = Path.Combine(localApp, @"Mozilla\Firefox\Profiles");
            if (Directory.Exists(ffProfiles))
            {
                try
                {
                    foreach (var pDir in Directory.GetDirectories(ffProfiles))
                    {
                        result.Add(Path.Combine(pDir, "cache2"));
                        result.Add(Path.Combine(pDir, "jumpListCache"));
                        result.Add(Path.Combine(pDir, "startupCache"));
                    }
                }
                catch { }
            }

            AddChromiumCacheDirs(Path.Combine(localApp, @"Microsoft\EdgeWebView\User Data"), result);
            return result;
        }

        private void AddChromiumCacheDirs(string userDataPath, List<string> target)
        {
            if (!Directory.Exists(userDataPath)) return;
            try
            {
                target.Add(Path.Combine(userDataPath, "ShaderCache"));
                target.Add(Path.Combine(userDataPath, "GrShaderCache"));

                var profileDirs = Directory.GetDirectories(userDataPath, "*Profile*")
                    .Concat(Directory.GetDirectories(userDataPath, "Default"))
                    .Distinct();

                foreach (var profile in profileDirs)
                {
                    target.Add(Path.Combine(profile, "Cache"));
                    target.Add(Path.Combine(profile, "Code Cache"));
                    target.Add(Path.Combine(profile, "GPUCache"));
                    target.Add(Path.Combine(profile, @"Service Worker\CacheStorage"));
                    target.Add(Path.Combine(profile, @"Service Worker\ScriptCache"));
                }
            }
            catch { }
        }

        private List<string> GetAppCacheDirs()
        {
            var result = new List<string>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            // 1. Discord (Stable / PTB / Canary)
            string[] discordVariants = { "discord", "discordptb", "discordcanary" };
            foreach (var variant in discordVariants)
            {
                string dRoot = Path.Combine(appData, variant);
                if (Directory.Exists(dRoot))
                {
                    result.Add(Path.Combine(dRoot, "Cache"));
                    result.Add(Path.Combine(dRoot, "Code Cache"));
                    result.Add(Path.Combine(dRoot, "GPUCache"));
                }
            }

            // 2. Spotify (Media & Web UI cache only; user settings & accounts untouched)
            result.Add(Path.Combine(localApp, @"Spotify\Storage"));
            result.Add(Path.Combine(localApp, @"Spotify\Browser\Cache"));
            result.Add(Path.Combine(localApp, @"Spotify\Browser\Code Cache"));
            result.Add(Path.Combine(localApp, @"Spotify\Browser\GPUCache"));

            // 3. Telegram Desktop (Media cache only; session keys in tdata root untouched)
            result.Add(Path.Combine(appData, @"Telegram Desktop\tdata\user_data\cache"));
            result.Add(Path.Combine(appData, @"Telegram Desktop\tdata\user_data\media_cache"));
            result.Add(Path.Combine(localApp, @"Telegram Desktop\tdata\user_data\cache"));

            // 4. Steam (Depot/HTTP/HTML caches only; steamapps & userdata untouched)
            var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            steamRoots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", false))
                {
                    if (key != null)
                    {
                        var val = key.GetValue("SteamPath") as string;
                        if (!string.IsNullOrWhiteSpace(val))
                            steamRoots.Add(val.Replace('/', '\\'));
                    }
                }
            }
            catch { }

            foreach (var sRoot in steamRoots)
            {
                if (Directory.Exists(sRoot))
                {
                    result.Add(Path.Combine(sRoot, "depotcache"));
                    result.Add(Path.Combine(sRoot, @"appcache\httpcache"));
                }
            }
            result.Add(Path.Combine(localApp, @"Steam\htmlcache\Cache"));
            result.Add(Path.Combine(localApp, @"Steam\htmlcache\Code Cache"));
            result.Add(Path.Combine(localApp, @"Steam\htmlcache\GPUCache"));

            // 5. Microsoft Teams (Classic & New Teams WebView)
            result.Add(Path.Combine(appData, @"Microsoft\Teams\Cache"));
            result.Add(Path.Combine(appData, @"Microsoft\Teams\Code Cache"));
            result.Add(Path.Combine(appData, @"Microsoft\Teams\GPUCache"));
            result.Add(Path.Combine(localApp, @"Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\Default\Cache"));
            result.Add(Path.Combine(localApp, @"Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\Default\Code Cache"));
            result.Add(Path.Combine(localApp, @"Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\Default\GPUCache"));

            // 6. Slack
            result.Add(Path.Combine(appData, @"Slack\Cache"));
            result.Add(Path.Combine(appData, @"Slack\Code Cache"));
            result.Add(Path.Combine(appData, @"Slack\GPUCache"));

            // 7. VS Code (Safe UI/V8 caches only; settings & extensions untouched)
            result.Add(Path.Combine(appData, @"Code\Cache"));
            result.Add(Path.Combine(appData, @"Code\CachedData"));
            result.Add(Path.Combine(appData, @"Code\Code Cache"));
            result.Add(Path.Combine(appData, @"Code\GPUCache"));

            return result;
        }

        private List<string> GetDevCacheDirs()
        {
            var result = new List<string>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            // Pure regenerable download/build caches ONLY (NEVER touches .nuget\packages or node_modules)
            result.Add(Path.Combine(localApp, "npm-cache"));
            result.Add(Path.Combine(appData, "npm-cache"));
            result.Add(Path.Combine(localApp, @"NuGet\v3-cache"));
            result.Add(Path.Combine(localApp, @"NuGet\plugins-cache"));
            result.Add(Path.Combine(localApp, @"pip\cache"));
            result.Add(Path.Combine(localApp, @"Yarn\Cache"));
            result.Add(Path.Combine(userProfile, @".gradle\caches\build-cache-1"));
            result.Add(Path.Combine(localApp, "go-build"));

            return result;
        }

        private List<string> GetWindowsOldDirs()
        {
            string sysRoot = SystemDriveRoot;
            return new List<string>
            {
                Path.Combine(sysRoot, "Windows.old"),
                Path.Combine(sysRoot, "$Windows.~BT"),
                Path.Combine(sysRoot, "$Windows.~WS"),
                Path.Combine(sysRoot, "$GetCurrent")
            };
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
            foreach (var dir in GetBrowserCacheDirs())
            {
                if (token.IsCancellationRequested) break;
                SmartDeleteDirectory(dir, ref hasWarning, token);
            }
        }

        private void CleanWindowsOld(ref bool hasWarning, CancellationToken token)
        {
            foreach (var path in GetWindowsOldDirs())
            {
                if (token.IsCancellationRequested) break;
                if (Directory.Exists(path))
                {
                    WriteLog("INFO", string.Format(AppLang.T("{0} tespit edildi, izinler alınıp temizleniyor...", "{0} detected, taking ownership and cleaning..."), path));
                    RunCommandSync("takeown", string.Format("/F \"{0}\" /A /R /D Y", path), token);
                    RunCommandSync("icacls", string.Format("\"{0}\" /grant *S-1-5-32-544:F /T /C /Q", path), token);
                    SmartDeleteDirectory(path, ref hasWarning, token);
                }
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

        public async Task<GpuCacheCleanResult> CleanGpuShaderCachesAsync()
        {
            return await Task.Run(() =>
            {
                var result = new GpuCacheCleanResult();
                var dirs = GetGpuShaderCacheDirs();
                long bytesBefore = 0;
                int filesBefore = 0;
                MeasureDirectories(dirs, ref bytesBefore, ref filesBefore, CancellationToken.None, 80000);

                bool hasWarning = false;
                int touchedDirs = 0;
                foreach (var dir in dirs)
                {
                    if (!Directory.Exists(dir)) continue;
                    touchedDirs++;
                    SmartDeleteDirectory(dir, ref hasWarning, CancellationToken.None);
                }

                long bytesAfter = 0;
                int filesAfter = 0;
                MeasureDirectories(dirs, ref bytesAfter, ref filesAfter, CancellationToken.None, 80000);

                long freed = Math.Max(0L, bytesBefore - bytesAfter);
                result.FreedBytes = freed;
                result.ClearedDirCount = touchedDirs;
                result.HasWarnings = hasWarning;
                result.Message = freed > 0
                    ? string.Format(AppLang.T("GPU önbelleği temizlendi ({0} serbest bırakıldı).", "GPU shader cache cleared ({0} freed)."), FormatBytes(freed))
                    : AppLang.T("DirectX ve GPU shader önbelleği temizlendi (kilitli aktif dosyalar korundu).", "DirectX and GPU shader cache cleared (locked active files skipped).");

                WriteLog(hasWarning ? "WARN" : "SUCCESS", result.Message);
                return result;
            });
        }

        public static bool IsNoisyWingetLine(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return true;
            string s = raw.Replace("\r", "").Trim();
            if (s.Length == 0) return true;
            if (s == "\\" || s == "|" || s == "/" || s == "-") return true;

            bool onlyRule = true;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\u2588' || c == '\u2593' || c == '\u2592' || c == '\u2591' || c == '\u25A0')
                    return true;
                if (c != '-' && c != '=' && c != '*' && c != ' ')
                    onlyRule = false;
            }
            if (onlyRule) return true;
            return false;
        }

        public Task RunWingetUpgradeAsync(Action<string> lineCallback)
        {
            return RunWingetUpgradeAsync(lineCallback, CancellationToken.None);
        }

        public async Task RunWingetUpgradeAsync(Action<string> lineCallback, CancellationToken token)
        {
            await Task.Run(() =>
            {
                WriteLog("INFO", AppLang.T(
                    "Winget güncellemesi başlatılıyor (winget upgrade --all)...",
                    "Starting Winget upgrade (winget upgrade --all)..."));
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
                        if (p == null) return;

                        p.OutputDataReceived += (s, e) =>
                        {
                            if (!IsNoisyWingetLine(e.Data) && lineCallback != null)
                            {
                                lineCallback(e.Data.Replace("\r", "").Trim());
                            }
                        };
                        p.ErrorDataReceived += (s, e) =>
                        {
                            if (!IsNoisyWingetLine(e.Data) && lineCallback != null)
                            {
                                lineCallback("[ERROR] " + e.Data.Replace("\r", "").Trim());
                            }
                        };

                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();

                        while (!p.WaitForExit(150))
                        {
                            if (token.IsCancellationRequested)
                            {
                                try { p.Kill(); } catch { }
                                WriteLog("WARN", AppLang.T("Winget güncellemesi kullanıcı tarafından durduruldu.", "Winget upgrade stopped by user."));
                                return;
                            }
                        }
                        p.WaitForExit();
                        WriteLog("SUCCESS", string.Format(AppLang.T("Winget tamamlandı (kod: {0}).", "Winget completed (exit code: {0})."), p.ExitCode));
                    }
                }
                catch (Exception ex)
                {
                    WriteLog("ERROR", AppLang.T("Winget çalıştırılamadı: ", "Failed to run Winget: ") + ex.Message);
                    if (lineCallback != null)
                    {
                        lineCallback("[ERROR] " + ex.Message);
                    }
                }
            }, token);
        }
    }
}

