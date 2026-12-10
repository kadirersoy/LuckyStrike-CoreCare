using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LuckyStrikeCleanUp
{
    public class MaintenanceHistoryData
    {
        public DateTime LastMaintenanceUtc { get; set; }
        public long TotalFreedBytes { get; set; }
        public int TotalRuns { get; set; }
    }

    public static class MaintenanceHistoryStore
    {
        private static readonly object SyncLock = new object();

        public static string HistoryFilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "LuckyStrike", "CoreCare", "history.json");
            }
        }

        public static MaintenanceHistoryData Load()
        {
            lock (SyncLock)
            {
                var data = new MaintenanceHistoryData
                {
                    LastMaintenanceUtc = DateTime.MinValue,
                    TotalFreedBytes = 0,
                    TotalRuns = 0
                };

                try
                {
                    string path = HistoryFilePath;
                    if (!File.Exists(path)) return data;

                    string json = File.ReadAllText(path, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(json)) return data;

                    Match mTicks = Regex.Match(json, @"""lastMaintenanceTicks""\s*:\s*(\d+)");
                    if (mTicks.Success)
                    {
                        long ticks;
                        if (long.TryParse(mTicks.Groups[1].Value, out ticks) && ticks > 0)
                        {
                            try { data.LastMaintenanceUtc = new DateTime(ticks, DateTimeKind.Utc); } catch { }
                        }
                    }

                    Match mBytes = Regex.Match(json, @"""totalFreedBytes""\s*:\s*(\d+)");
                    if (mBytes.Success)
                    {
                        long bytes;
                        if (long.TryParse(mBytes.Groups[1].Value, out bytes))
                            data.TotalFreedBytes = Math.Max(0, bytes);
                    }

                    Match mRuns = Regex.Match(json, @"""totalRuns""\s*:\s*(\d+)");
                    if (mRuns.Success)
                    {
                        int runs;
                        if (int.TryParse(mRuns.Groups[1].Value, out runs))
                            data.TotalRuns = Math.Max(0, runs);
                    }
                }
                catch { }

                return data;
            }
        }

        public static void RecordCleanup(long freedBytes)
        {
            lock (SyncLock)
            {
                try
                {
                    MaintenanceHistoryData data = Load();
                    data.LastMaintenanceUtc = DateTime.UtcNow;
                    if (freedBytes > 0)
                        data.TotalFreedBytes += freedBytes;
                    data.TotalRuns += 1;

                    string dir = Path.GetDirectoryName(HistoryFilePath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    string iso = data.LastMaintenanceUtc.ToString("o", CultureInfo.InvariantCulture);
                    string json = string.Format(
                        CultureInfo.InvariantCulture,
                        "{{\r\n  \"lastMaintenanceUtc\": \"{0}\",\r\n  \"lastMaintenanceTicks\": {1},\r\n  \"totalFreedBytes\": {2},\r\n  \"totalRuns\": {3}\r\n}}",
                        iso,
                        data.LastMaintenanceUtc.Ticks,
                        data.TotalFreedBytes,
                        data.TotalRuns);

                    File.WriteAllText(HistoryFilePath, json, new UTF8Encoding(false));
                }
                catch { }
            }
        }

        public static string FormatSummaryText()
        {
            MaintenanceHistoryData data = Load();
            if (data.TotalRuns <= 0 || data.LastMaintenanceUtc == DateTime.MinValue)
            {
                return AppLang.T("Henüz bakım kaydı yok", "No maintenance recorded yet");
            }

            string agoText = FormatRelativeTime(data.LastMaintenanceUtc);
            string freedText = CleanUpEngine.FormatBytes(data.TotalFreedBytes);
            return string.Format(
                AppLang.T("Son bakım: {0}  ·  Toplam açılan: {1} ({2} işlem)",
                          "Last cleanup: {0}  ·  Total freed: {1} ({2} runs)"),
                agoText, freedText, data.TotalRuns);
        }

        private static string FormatRelativeTime(DateTime utcTime)
        {
            TimeSpan diff = DateTime.UtcNow - utcTime;
            if (diff.TotalSeconds < 60)
                return AppLang.T("az önce", "just now");
            if (diff.TotalMinutes < 60)
            {
                int mins = (int)Math.Floor(diff.TotalMinutes);
                return string.Format(AppLang.T("{0} dk önce", "{0}m ago"), mins);
            }
            if (diff.TotalHours < 24)
            {
                int hours = (int)Math.Floor(diff.TotalHours);
                return string.Format(AppLang.T("{0} sa önce", "{0}h ago"), hours);
            }
            int days = (int)Math.Floor(diff.TotalDays);
            return string.Format(AppLang.T("{0} gün önce", "{0}d ago"), days);
        }
    }
}
