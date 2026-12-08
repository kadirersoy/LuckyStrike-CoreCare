using System;
using System.Runtime.InteropServices;

namespace LuckyStrikeCleanUp
{
    public class MemoryPurgeResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public long FreedBytes { get; set; }
    }

    public class MemorySnapshot
    {
        public long TotalBytes { get; set; }
        public long AvailableBytes { get; set; }
        public long UsedBytes { get; set; }
        public long StandbyCacheBytes { get; set; }
        public long FreeBytes { get; set; }
        public int UsedPercent { get; set; }
    }

    public static class MemoryOptimizer
    {
        private const int SystemMemoryListInformation = 0x0050;
        private const int MemoryPurgeStandbyList = 4;

        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        private const string SE_PROFILE_SINGLE_PROCESS_NAME = "SeProfileSingleProcessPrivilege";

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out long lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, int cb);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public long Luid;
            public int Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PERFORMANCE_INFORMATION
        {
            public int cb;
            public IntPtr CommitTotal;
            public IntPtr CommitLimit;
            public IntPtr CommitPeak;
            public IntPtr PhysicalTotal;
            public IntPtr PhysicalAvailable;
            public IntPtr SystemCache;
            public IntPtr KernelTotal;
            public IntPtr KernelPaged;
            public IntPtr KernelNonpaged;
            public IntPtr PageSize;
            public int HandleCount;
            public int ProcessCount;
            public int ThreadCount;
        }

        /// <summary>
        /// Yalnızca Windows Standby (Önbelleğe Alınmış) RAM listesini boşaltır.
        /// Çalışan uygulamaların aktif çalışma kümelerine (Working Set) ve pagefile'a kesinlikle dokunmaz.
        /// </summary>
        public static MemoryPurgeResult PurgeStandbyMemory()
        {
            if (!CleanUpEngine.IsAdministrator())
            {
                return new MemoryPurgeResult
                {
                    Success = false,
                    Message = AppLang.T(
                        "Standby RAM belleğini boşaltmak için uygulama Yönetici olarak çalıştırılmalıdır.",
                        "CoreCare must be run as Administrator to purge Standby RAM cache."),
                    FreedBytes = 0
                };
            }

            long cacheBefore = GetSystemCacheBytes();

            try
            {
                // 1. Standby listesi temizliği için gerekli Windows NT yetkisini etkinleştir
                EnablePrivilege(SE_PROFILE_SINGLE_PROCESS_NAME);

                // 2. Yalnızca Standby listesini (önbelleğe alınmış belleği) boşalt
                // (MemoryEmptyWorkingSets KESİNLİKLE çağrılmaz; çalışan uygulamalar pagefile'a itilmez)
                int cmdPurge = MemoryPurgeStandbyList;
                int status = NtSetSystemInformation(SystemMemoryListInformation, ref cmdPurge, sizeof(int));

                long cacheAfter = GetSystemCacheBytes();
                long freed = Math.Max(0L, cacheBefore - cacheAfter);

                if (status == 0)
                {
                    string text = freed > 0
                        ? string.Format(AppLang.T("Standby RAM boşaltıldı ({0} önbellek serbest bırakıldı)", "Standby RAM purged ({0} cache freed)"), CleanUpEngine.FormatBytes(freed))
                        : AppLang.T("Standby RAM önbelleği temizlendi", "Standby RAM cache cleared");
                    return new MemoryPurgeResult
                    {
                        Success = true,
                        Message = text,
                        FreedBytes = freed
                    };
                }

                return new MemoryPurgeResult
                {
                    Success = false,
                    Message = string.Format(AppLang.T("Standby listesi temizlenemedi (NTSTATUS: 0x{0:X8})", "Failed to purge Standby list (NTSTATUS: 0x{0:X8})"), status),
                    FreedBytes = 0
                };
            }
            catch (Exception ex)
            {
                return new MemoryPurgeResult
                {
                    Success = false,
                    Message = AppLang.T("Bellek optimizasyonu hatası: ", "Memory optimization error: ") + ex.Message,
                    FreedBytes = 0
                };
            }
        }

        public static long GetSystemCacheBytes()
        {
            try
            {
                var perf = new PERFORMANCE_INFORMATION();
                perf.cb = Marshal.SizeOf(perf);
                if (GetPerformanceInfo(out perf, perf.cb))
                {
                    return perf.SystemCache.ToInt64() * perf.PageSize.ToInt64();
                }
            }
            catch { }
            return 0L;
        }

        public static MemorySnapshot GetMemorySnapshot()
        {
            var snap = new MemorySnapshot();
            try
            {
                var perf = new PERFORMANCE_INFORMATION();
                perf.cb = Marshal.SizeOf(perf);
                if (GetPerformanceInfo(out perf, perf.cb))
                {
                    long pageSize = perf.PageSize.ToInt64();
                    long total = perf.PhysicalTotal.ToInt64() * pageSize;
                    long avail = perf.PhysicalAvailable.ToInt64() * pageSize;
                    long cache = perf.SystemCache.ToInt64() * pageSize;
                    long used = Math.Max(0L, total - avail);
                    long free = Math.Max(0L, avail - cache);
                    int pct = total > 0 ? (int)Math.Round(used * 100.0 / total) : 0;
                    if (pct < 0) pct = 0;
                    if (pct > 100) pct = 100;

                    snap.TotalBytes = total;
                    snap.AvailableBytes = avail;
                    snap.UsedBytes = used;
                    snap.StandbyCacheBytes = cache;
                    snap.FreeBytes = free;
                    snap.UsedPercent = pct;
                }
            }
            catch { }
            return snap;
        }

        private static void EnablePrivilege(string privilegeName)
        {
            IntPtr tokenHandle = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out tokenHandle))
                    return;

                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Attributes = (int)SE_PRIVILEGE_ENABLED
                };

                if (!LookupPrivilegeValue(null, privilegeName, out tp.Luid))
                    return;

                AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                if (tokenHandle != IntPtr.Zero)
                    CloseHandle(tokenHandle);
            }
        }
    }
}
