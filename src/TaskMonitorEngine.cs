using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public class GpuTelemetrySnapshot
    {
        public string GpuName { get; set; }
        public long DedicatedUsedBytes { get; set; }
        public long DedicatedTotalBytes { get; set; }
        public int UsedPercent { get; set; }
        public double GpuUtilizationPercent { get; set; }
        public bool HasGpu { get; set; }
    }

    public class TaskMonitorSnapshot
    {
        public MemorySnapshot Memory { get; set; }
        public GpuTelemetrySnapshot Gpu { get; set; }
        public List<ProcessGroupItem> Processes { get; set; }
        public double TotalCpuPercent { get; set; }
        public double TotalDiskBytesPerSec { get; set; }
        public double TotalNetBytesPerSec { get; set; }
        public double TotalGpuPercent { get; set; }
        public long TotalVramBytes { get; set; }
        public int RawProcessCount { get; set; }
    }

    public class ProcessKillSummary
    {
        public int KilledCount { get; set; }
        public int FailedCount { get; set; }
        public int SkippedProtectedCount { get; set; }
        public string SummaryMessage { get; set; }
    }

    public class ProcessGroupItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                bool next = CanSelect && value;
                if (_isSelected != next)
                {
                    _isSelected = next;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

        public string ProcessName { get; set; }
        public int ProcessCount { get; set; }
        public List<int> ProcessIds { get; set; }
        public double CpuPercent { get; set; }
        public long MemoryBytes { get; set; }
        public double DiskBytesPerSec { get; set; }
        public double NetIoBytesPerSec { get; set; }
        public double GpuPercent { get; set; }
        public long VramBytes { get; set; }
        public bool IsProtectedSystem { get; set; }

        public bool CanSelect
        {
            get { return !IsProtectedSystem; }
        }

        public string DisplayTitle
        {
            get
            {
                string name = ProcessName ?? "";
                return ProcessCount > 1
                    ? string.Format("{0} ({1})", name, ProcessCount)
                    : name;
            }
        }

        public string CpuText
        {
            get
            {
                return AppLang.IsEnglish
                    ? string.Format("{0:0.0}%", CpuPercent)
                    : string.Format("%{0:0.0}", CpuPercent);
            }
        }

        public string MemoryText
        {
            get
            {
                double mb = MemoryBytes / (1024.0 * 1024.0);
                if (mb >= 1024.0)
                    return string.Format("{0:0.00} GB", mb / 1024.0);
                return string.Format("{0:0.0} MB", mb);
            }
        }

        public string DiskText
        {
            get { return TaskMonitorEngine.FormatRateMB(DiskBytesPerSec); }
        }

        public string NetText
        {
            get { return TaskMonitorEngine.FormatRateKB(NetIoBytesPerSec); }
        }

        public string GpuText
        {
            get
            {
                return AppLang.IsEnglish
                    ? string.Format("{0:0.0}%", GpuPercent)
                    : string.Format("%{0:0.0}", GpuPercent);
            }
        }

        public string VramText
        {
            get
            {
                if (VramBytes <= 0) return "—";
                double mb = VramBytes / (1024.0 * 1024.0);
                if (mb >= 1024.0)
                    return string.Format("{0:0.00} GB", mb / 1024.0);
                return string.Format("{0:0} MB", mb);
            }
        }

        public string ProtectedTooltip
        {
            get
            {
                return IsProtectedSystem
                    ? AppLang.T("Kritik Windows veya CoreCare işlemi — güvenlik amacıyla kapatılamaz", "Critical Windows or CoreCare process — protected from termination")
                    : AppLang.T("Bu görevi sonlandır", "End this task");
            }
        }

        private static readonly Brush TintTransparent = Brushes.Transparent;
        private static readonly Brush TintLow = CreateFrozenBrush(22, 34, 52);
        private static readonly Brush TintMed = CreateFrozenBrush(26, 46, 72);
        private static readonly Brush TintHigh = CreateFrozenBrush(34, 62, 96);

        private static Brush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public Brush CpuCellBg
        {
            get
            {
                if (CpuPercent >= 25.0) return TintHigh;
                if (CpuPercent >= 8.0) return TintMed;
                if (CpuPercent >= 1.5) return TintLow;
                return TintTransparent;
            }
        }

        public Brush MemCellBg
        {
            get
            {
                double mb = MemoryBytes / (1024.0 * 1024.0);
                if (mb >= 1536.0) return TintHigh;
                if (mb >= 512.0) return TintMed;
                if (mb >= 150.0) return TintLow;
                return TintTransparent;
            }
        }

        public Brush GpuCellBg
        {
            get
            {
                if (GpuPercent >= 25.0) return TintHigh;
                if (GpuPercent >= 5.0) return TintMed;
                if (GpuPercent >= 1.0) return TintLow;
                return TintTransparent;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propName));
        }
    }

    public sealed class TaskMonitorEngine : IDisposable
    {
        private const uint PDH_FMT_DOUBLE = 0x00000200;
        private const uint PDH_FMT_LARGE = 0x00000400;
        private const uint PDH_MORE_DATA = 0x800007D2;

        private static readonly Regex PidRegex = new Regex(@"pid_(\d+)_", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LuidEngRegex = new Regex(@"(luid_0x[0-9a-f]+_0x[0-9a-f]+_phys_\d+_eng_\d+_engtype_[^_\s]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly HashSet<string> ProtectedProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "system",
            "idle",
            "registry",
            "memory compression",
            "secure system",
            "smss",
            "csrss",
            "wininit",
            "winlogon",
            "services",
            "lsass",
            "lsaiso",
            "svchost",
            "dwm",
            "fontdrvhost",
            "sihost",
            "ntoskrnl",
            "audiodg",
            "wudfhost",
            "corecare"
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PDH_FMT_COUNTERVALUE_ITEM_RAW
        {
            [FieldOffset(0)]
            public IntPtr szName;
            [FieldOffset(8)]
            public uint CStatus;
            [FieldOffset(16)]
            public long largeValue;
            [FieldOffset(16)]
            public double doubleValue;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQueryW(string szDataSource, IntPtr dwUserData, out IntPtr phQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounterW(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr hQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhGetFormattedCounterArrayW(IntPtr hCounter, uint dwFormat, ref uint lpdwBufferSize, out uint lpdwBufferCount, IntPtr ItemBuffer);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr hQuery);

        private sealed class PidIoSample
        {
            public TimeSpan CpuTime;
            public ulong DiskTransferBytes;
            public ulong OtherTransferBytes;
        }

        private readonly object _sync = new object();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<int, PidIoSample> _prevPidSamples = new Dictionary<int, PidIoSample>();
        private double _lastSampleSeconds;
        private long _prevNetBytes = -1;

        private string _gpuName = "";
        private long _gpuTotalVramBytes = 0;

        private IntPtr _pdhQuery = IntPtr.Zero;
        private IntPtr _pdhGpuAdapterMemCounter = IntPtr.Zero;
        private IntPtr _pdhGpuProcessMemCounter = IntPtr.Zero;
        private IntPtr _pdhGpuEngineCounter = IntPtr.Zero;
        private bool _pdhReady = false;
        private bool _disposed = false;

        public TaskMonitorEngine()
        {
            LoadPrimaryGpuInfo();
            InitializePdh();
        }

        private void LoadPrimaryGpuInfo()
        {
            try
            {
                const string displayClassPath = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
                using (var classKey = Registry.LocalMachine.OpenSubKey(displayClassPath))
                {
                    if (classKey == null) return;

                    string bestName = "";
                    long bestBytes = 0;

                    foreach (var subName in classKey.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(subName, @"^\d{4}$")) continue;
                        try
                        {
                            using (var adapterKey = classKey.OpenSubKey(subName))
                            {
                                if (adapterKey == null) continue;
                                string desc = adapterKey.GetValue("DriverDesc") as string;
                                if (string.IsNullOrWhiteSpace(desc)) continue;

                                long vram = ReadRegistryMemorySize(adapterKey, "HardwareInformation.qwMemorySize");
                                if (vram <= 0)
                                    vram = ReadRegistryMemorySize(adapterKey, "HardwareInformation.MemorySize");

                                if (vram > bestBytes || (bestBytes == 0 && string.IsNullOrEmpty(bestName)))
                                {
                                    bestBytes = vram;
                                    bestName = desc.Trim();
                                }
                            }
                        }
                        catch { }
                    }

                    _gpuName = bestName ?? "";
                    _gpuTotalVramBytes = bestBytes;
                }
            }
            catch { }
        }

        private static long ReadRegistryMemorySize(RegistryKey key, string valueName)
        {
            try
            {
                object raw = key.GetValue(valueName);
                if (raw == null) return 0;
                if (raw is long) return Math.Max(0L, (long)raw);
                if (raw is int) return Math.Max(0L, (uint)(int)raw);
                byte[] bytes = raw as byte[];
                if (bytes != null)
                {
                    if (bytes.Length >= 8) return Math.Max(0L, BitConverter.ToInt64(bytes, 0));
                    if (bytes.Length >= 4) return Math.Max(0L, (long)BitConverter.ToUInt32(bytes, 0));
                }
            }
            catch { }
            return 0;
        }

        private void InitializePdh()
        {
            try
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out _pdhQuery) != 0)
                {
                    _pdhQuery = IntPtr.Zero;
                    return;
                }

                PdhAddEnglishCounterW(_pdhQuery, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out _pdhGpuAdapterMemCounter);
                PdhAddEnglishCounterW(_pdhQuery, @"\GPU Process Memory(*)\Dedicated Usage", IntPtr.Zero, out _pdhGpuProcessMemCounter);
                PdhAddEnglishCounterW(_pdhQuery, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _pdhGpuEngineCounter);

                PdhCollectQueryData(_pdhQuery);
                _pdhReady = true;
            }
            catch
            {
                _pdhReady = false;
            }
        }

        private static List<KeyValuePair<string, PDH_FMT_COUNTERVALUE_ITEM_RAW>> ReadPdhArray(IntPtr hCounter, uint format)
        {
            var result = new List<KeyValuePair<string, PDH_FMT_COUNTERVALUE_ITEM_RAW>>();
            if (hCounter == IntPtr.Zero) return result;

            uint bufSize = 0;
            uint count = 0;
            uint status = PdhGetFormattedCounterArrayW(hCounter, format, ref bufSize, out count, IntPtr.Zero);
            if (status != PDH_MORE_DATA && status != 0) return result;
            if (bufSize == 0 || count == 0) return result;

            IntPtr buffer = Marshal.AllocHGlobal((int)bufSize);
            try
            {
                status = PdhGetFormattedCounterArrayW(hCounter, format, ref bufSize, out count, buffer);
                if (status != 0) return result;

                int stride = Marshal.SizeOf(typeof(PDH_FMT_COUNTERVALUE_ITEM_RAW));
                long baseAddr = buffer.ToInt64();
                for (uint i = 0; i < count; i++)
                {
                    IntPtr itemPtr = new IntPtr(baseAddr + (long)i * stride);
                    var item = (PDH_FMT_COUNTERVALUE_ITEM_RAW)Marshal.PtrToStructure(itemPtr, typeof(PDH_FMT_COUNTERVALUE_ITEM_RAW));
                    string name = item.szName != IntPtr.Zero ? (Marshal.PtrToStringUni(item.szName) ?? "") : "";
                    result.Add(new KeyValuePair<string, PDH_FMT_COUNTERVALUE_ITEM_RAW>(name, item));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return result;
        }

        private void CollectGpuTelemetry(
            out long adapterDedicatedUsedBytes,
            out double totalGpuPercent,
            out Dictionary<int, long> pidVramBytes,
            out Dictionary<int, double> pidGpuPercent)
        {
            adapterDedicatedUsedBytes = 0;
            totalGpuPercent = 0.0;
            pidVramBytes = new Dictionary<int, long>();
            pidGpuPercent = new Dictionary<int, double>();

            if (!_pdhReady || _pdhQuery == IntPtr.Zero) return;

            try
            {
                if (PdhCollectQueryData(_pdhQuery) != 0) return;

                var adapterItems = ReadPdhArray(_pdhGpuAdapterMemCounter, PDH_FMT_LARGE);
                foreach (var kv in adapterItems)
                {
                    if (kv.Value.CStatus > 1) continue;
                    if (kv.Value.largeValue > adapterDedicatedUsedBytes)
                        adapterDedicatedUsedBytes = kv.Value.largeValue;
                }

                var procMemItems = ReadPdhArray(_pdhGpuProcessMemCounter, PDH_FMT_LARGE);
                foreach (var kv in procMemItems)
                {
                    if (kv.Value.CStatus > 1 || kv.Value.largeValue <= 0) continue;
                    var m = PidRegex.Match(kv.Key);
                    if (!m.Success) continue;
                    int pid;
                    if (int.TryParse(m.Groups[1].Value, out pid))
                    {
                        long existing;
                        pidVramBytes.TryGetValue(pid, out existing);
                        pidVramBytes[pid] = existing + kv.Value.largeValue;
                    }
                }

                var engineBucketSums = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                var engineItems = ReadPdhArray(_pdhGpuEngineCounter, PDH_FMT_DOUBLE);
                foreach (var kv in engineItems)
                {
                    if (kv.Value.CStatus > 1 || double.IsNaN(kv.Value.doubleValue) || kv.Value.doubleValue <= 0.0) continue;
                    double val = kv.Value.doubleValue;

                    var pm = PidRegex.Match(kv.Key);
                    if (pm.Success)
                    {
                        int pid;
                        if (int.TryParse(pm.Groups[1].Value, out pid))
                        {
                            double existingPidGpu;
                            pidGpuPercent.TryGetValue(pid, out existingPidGpu);
                            pidGpuPercent[pid] = Math.Min(100.0, existingPidGpu + val);
                        }
                    }

                    // Aggregate by (luid, engtype) like Windows Task Manager to find max engine load
                    var lm = LuidEngRegex.Match(kv.Key);
                    string bucketKey = lm.Success ? lm.Groups[1].Value : "default";
                    double bucketSum;
                    engineBucketSums.TryGetValue(bucketKey, out bucketSum);
                    engineBucketSums[bucketKey] = bucketSum + val;
                }

                foreach (var bVal in engineBucketSums.Values)
                {
                    if (bVal > totalGpuPercent)
                        totalGpuPercent = bVal;
                }
                totalGpuPercent = Math.Max(0.0, Math.Min(100.0, totalGpuPercent));
            }
            catch { }
        }

        private long ReadSystemNetworkTotalBytes()
        {
            long sum = 0;
            try
            {
                var nics = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var nic in nics)
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    try
                    {
                        var stats = nic.GetIPv4Statistics();
                        sum += stats.BytesReceived + stats.BytesSent;
                    }
                    catch { }
                }
            }
            catch { }
            return sum;
        }

        public TaskMonitorSnapshot Sample()
        {
            lock (_sync)
            {
                if (_disposed)
                    return new TaskMonitorSnapshot
                    {
                        Memory = new MemorySnapshot(),
                        Gpu = new GpuTelemetrySnapshot(),
                        Processes = new List<ProcessGroupItem>()
                    };

                double nowSec = _clock.Elapsed.TotalSeconds;
                double elapsedSec = _lastSampleSeconds > 0 ? Math.Max(0.15, nowSec - _lastSampleSeconds) : 0.0;
                _lastSampleSeconds = nowSec;
                int cpuCores = Math.Max(1, Environment.ProcessorCount);

                MemorySnapshot memSnap = MemoryOptimizer.GetMemorySnapshot();

                long gpuUsedBytes;
                double gpuTotalLoad;
                Dictionary<int, long> pidVram;
                Dictionary<int, double> pidGpu;
                CollectGpuTelemetry(out gpuUsedBytes, out gpuTotalLoad, out pidVram, out pidGpu);

                long netNow = ReadSystemNetworkTotalBytes();
                double totalNetBytesPerSec = 0.0;
                if (_prevNetBytes >= 0 && elapsedSec > 0 && netNow >= _prevNetBytes)
                {
                    totalNetBytesPerSec = (netNow - _prevNetBytes) / elapsedSec;
                }
                _prevNetBytes = netNow;

                var activePids = new HashSet<int>();
                var grouped = new Dictionary<string, ProcessGroupItem>(StringComparer.OrdinalIgnoreCase);
                double totalCpu = 0.0;
                double totalDisk = 0.0;
                long sumProcVram = 0;
                int selfPid = Process.GetCurrentProcess().Id;

                Process[] rawProcs = Process.GetProcesses();
                int rawCount = rawProcs.Length;

                foreach (var p in rawProcs)
                {
                    try
                    {
                        int pid = p.Id;
                        if (pid == 0) continue; // System Idle Process distorts CPU%
                        activePids.Add(pid);

                        string procName = p.ProcessName ?? ("PID " + pid);
                        long memBytes = 0;
                        try { memBytes = p.WorkingSet64; } catch { }

                        TimeSpan cpuTimeNow = TimeSpan.Zero;
                        bool hasCpu = false;
                        try { cpuTimeNow = p.TotalProcessorTime; hasCpu = true; } catch { }

                        ulong diskBytesNow = 0;
                        ulong otherBytesNow = 0;
                        bool hasIo = false;
                        try
                        {
                            IO_COUNTERS io;
                            if (GetProcessIoCounters(p.Handle, out io))
                            {
                                diskBytesNow = io.ReadTransferCount + io.WriteTransferCount;
                                otherBytesNow = io.OtherTransferCount;
                                hasIo = true;
                            }
                        }
                        catch { }

                        double pidCpuPct = 0.0;
                        double pidDiskRate = 0.0;
                        double pidNetIoRate = 0.0;

                        PidIoSample prev;
                        if (_prevPidSamples.TryGetValue(pid, out prev) && elapsedSec > 0)
                        {
                            if (hasCpu)
                            {
                                double cpuMsDelta = (cpuTimeNow - prev.CpuTime).TotalMilliseconds;
                                if (cpuMsDelta > 0)
                                    pidCpuPct = Math.Min(100.0, (cpuMsDelta / (elapsedSec * 1000.0 * cpuCores)) * 100.0);
                            }
                            if (hasIo)
                            {
                                if (diskBytesNow >= prev.DiskTransferBytes)
                                    pidDiskRate = (diskBytesNow - prev.DiskTransferBytes) / elapsedSec;
                                if (otherBytesNow >= prev.OtherTransferBytes)
                                    pidNetIoRate = (otherBytesNow - prev.OtherTransferBytes) / elapsedSec;
                            }
                        }

                        _prevPidSamples[pid] = new PidIoSample
                        {
                            CpuTime = cpuTimeNow,
                            DiskTransferBytes = diskBytesNow,
                            OtherTransferBytes = otherBytesNow
                        };

                        long pVram = 0;
                        pidVram.TryGetValue(pid, out pVram);
                        double pGpu = 0.0;
                        pidGpu.TryGetValue(pid, out pGpu);

                        totalCpu += pidCpuPct;
                        totalDisk += pidDiskRate;
                        sumProcVram += pVram;

                        bool isProtected = pid == selfPid || ProtectedProcessNames.Contains(procName);

                        ProcessGroupItem group;
                        if (!grouped.TryGetValue(procName, out group))
                        {
                            group = new ProcessGroupItem
                            {
                                ProcessName = procName,
                                ProcessIds = new List<int>(),
                                IsProtectedSystem = isProtected
                            };
                            grouped[procName] = group;
                        }

                        group.ProcessCount++;
                        group.ProcessIds.Add(pid);
                        group.CpuPercent = Math.Min(100.0, group.CpuPercent + pidCpuPct);
                        group.MemoryBytes += memBytes;
                        group.DiskBytesPerSec += pidDiskRate;
                        group.NetIoBytesPerSec += pidNetIoRate;
                        group.GpuPercent = Math.Min(100.0, group.GpuPercent + pGpu);
                        group.VramBytes += pVram;
                        if (isProtected) group.IsProtectedSystem = true;
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }

                // Prune exited PIDs so dictionary never grows unbounded
                var stalePids = new List<int>();
                foreach (var oldPid in _prevPidSamples.Keys)
                {
                    if (!activePids.Contains(oldPid))
                        stalePids.Add(oldPid);
                }
                foreach (var oldPid in stalePids)
                    _prevPidSamples.Remove(oldPid);

                if (gpuUsedBytes <= 0 && sumProcVram > 0)
                    gpuUsedBytes = sumProcVram;

                int gpuMemPct = (_gpuTotalVramBytes > 0 && gpuUsedBytes > 0)
                    ? (int)Math.Min(100, Math.Round((double)gpuUsedBytes / _gpuTotalVramBytes * 100.0))
                    : 0;

                var gpuSnap = new GpuTelemetrySnapshot
                {
                    GpuName = string.IsNullOrEmpty(_gpuName)
                        ? AppLang.T("Ekran Kartı", "Graphics Adapter")
                        : _gpuName,
                    DedicatedUsedBytes = gpuUsedBytes,
                    DedicatedTotalBytes = _gpuTotalVramBytes,
                    UsedPercent = gpuMemPct,
                    GpuUtilizationPercent = gpuTotalLoad,
                    HasGpu = !string.IsNullOrEmpty(_gpuName) || _gpuTotalVramBytes > 0
                };

                return new TaskMonitorSnapshot
                {
                    Memory = memSnap,
                    Gpu = gpuSnap,
                    Processes = grouped.Values.ToList(),
                    TotalCpuPercent = Math.Min(100.0, totalCpu),
                    TotalDiskBytesPerSec = totalDisk,
                    TotalNetBytesPerSec = totalNetBytesPerSec,
                    TotalGpuPercent = gpuTotalLoad,
                    TotalVramBytes = gpuUsedBytes > 0 ? gpuUsedBytes : sumProcVram,
                    RawProcessCount = rawCount
                };
            }
        }

        public ProcessKillSummary KillProcessGroups(IEnumerable<ProcessGroupItem> targets)
        {
            var summary = new ProcessKillSummary();
            if (targets == null) return summary;

            int selfPid = Process.GetCurrentProcess().Id;

            foreach (var group in targets)
            {
                if (group == null) continue;
                if (group.IsProtectedSystem || ProtectedProcessNames.Contains(group.ProcessName ?? ""))
                {
                    summary.SkippedProtectedCount++;
                    continue;
                }

                if (group.ProcessIds == null) continue;
                foreach (int pid in group.ProcessIds)
                {
                    if (pid <= 4 || pid == selfPid)
                    {
                        summary.SkippedProtectedCount++;
                        continue;
                    }

                    try
                    {
                        using (var p = Process.GetProcessById(pid))
                        {
                            p.Kill();
                            summary.KilledCount++;
                        }
                    }
                    catch
                    {
                        summary.FailedCount++;
                    }
                }
            }

            if (summary.KilledCount > 0 && summary.FailedCount == 0 && summary.SkippedProtectedCount == 0)
            {
                summary.SummaryMessage = string.Format(
                    AppLang.T("{0} işlem başarıyla sonlandırıldı.", "{0} process(es) terminated."),
                    summary.KilledCount);
            }
            else if (summary.KilledCount > 0)
            {
                summary.SummaryMessage = string.Format(
                    AppLang.T("{0} işlem sonlandırıldı ({1} yetki/erişim nedeniyle kapatılamadı).", "{0} terminated ({1} skipped due to access/protection)."),
                    summary.KilledCount, summary.FailedCount + summary.SkippedProtectedCount);
            }
            else if (summary.SkippedProtectedCount > 0)
            {
                summary.SummaryMessage = AppLang.T(
                    "Kritik sistem işlemleri koruma altında olduğu için kapatılmadı.",
                    "Critical system processes are protected and were skipped.");
            }
            else
            {
                summary.SummaryMessage = AppLang.T(
                    "Seçilen işlemler sonlandırılamadı (Yönetici yetkisi gerekebilir).",
                    "Could not terminate selected processes (Administrator privileges may be required).");
            }

            return summary;
        }

        public static string FormatRateMB(double bytesPerSec)
        {
            double mb = bytesPerSec / (1024.0 * 1024.0);
            string unit = AppLang.IsEnglish ? "MB/s" : "MB/sn";
            return mb < 0.05 ? ("0.0 " + unit) : string.Format("{0:0.0} {1}", mb, unit);
        }

        public static string FormatRateKB(double bytesPerSec)
        {
            double kb = bytesPerSec / 1024.0;
            if (kb >= 1024.0)
            {
                string unitMb = AppLang.IsEnglish ? "MB/s" : "MB/sn";
                return string.Format("{0:0.0} {1}", kb / 1024.0, unitMb);
            }
            string unitKb = AppLang.IsEnglish ? "KB/s" : "KB/sn";
            return kb < 0.5 ? ("0 " + unitKb) : string.Format("{0:0} {1}", kb, unitKb);
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                if (_pdhQuery != IntPtr.Zero)
                {
                    try { PdhCloseQuery(_pdhQuery); } catch { }
                    _pdhQuery = IntPtr.Zero;
                }
            }
        }
    }
}
