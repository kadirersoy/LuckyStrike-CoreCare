using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;

namespace LuckyStrikeCleanUp
{
    public partial class ScheduleWindow : UserControl
    {
        public const string TaskName = "CoreCare_AutoMaintenance";
        private readonly CleanUpEngine _engine;
        private bool _taskExists = false;
        private bool _isBusy = false;
        private bool _hasLoadedOnce = false;

        public bool IsBusy { get { return _isBusy; } }

        private static readonly string[] DayCodes = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };

        public ScheduleWindow(CleanUpEngine engine)
        {
            InitializeComponent();
            _engine = engine;

            PopulatePickers();
            ApplyLocalization();
            TxtExePathPreview.Text = string.Format("CLI: \"{0}\" --silent", GetCurrentExecutablePath());

            Loaded += ScheduleWindow_Loaded;
        }

        private void PopulatePickers()
        {
            CmbFrequency.Items.Clear();
            CmbFrequency.Items.Add(AppLang.T("Haftalık (Önerilir)", "Weekly (Recommended)"));
            CmbFrequency.Items.Add(AppLang.T("Aylık", "Monthly"));
            CmbFrequency.Items.Add(AppLang.T("Günlük", "Daily"));
            CmbFrequency.SelectedIndex = 0;

            CmbDayOfWeek.Items.Clear();
            string[] daysTr = { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" };
            string[] daysEn = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            for (int i = 0; i < 7; i++)
                CmbDayOfWeek.Items.Add(AppLang.T(daysTr[i], daysEn[i]));
            CmbDayOfWeek.SelectedIndex = 6; // Pazar / Sunday

            CmbDayOfMonth.Items.Clear();
            for (int d = 1; d <= 28; d++)
                CmbDayOfMonth.Items.Add(d.ToString());
            CmbDayOfMonth.SelectedIndex = 0;

            CmbHour.Items.Clear();
            for (int h = 0; h < 24; h++)
                CmbHour.Items.Add(h.ToString("00"));
            CmbHour.SelectedIndex = 21; // 21:00

            CmbMinute.Items.Clear();
            CmbMinute.Items.Add("00");
            CmbMinute.Items.Add("15");
            CmbMinute.Items.Add("30");
            CmbMinute.Items.Add("45");
            CmbMinute.SelectedIndex = 0;
        }

        public void RefreshLocalization()
        {
            int prevFreq = CmbFrequency.SelectedIndex;
            int prevDow = CmbDayOfWeek.SelectedIndex;
            int prevDom = CmbDayOfMonth.SelectedIndex;
            int prevHour = CmbHour.SelectedIndex;
            int prevMin = CmbMinute.SelectedIndex;

            PopulatePickers();

            if (prevFreq >= 0 && prevFreq < CmbFrequency.Items.Count) CmbFrequency.SelectedIndex = prevFreq;
            if (prevDow >= 0 && prevDow < CmbDayOfWeek.Items.Count) CmbDayOfWeek.SelectedIndex = prevDow;
            if (prevDom >= 0 && prevDom < CmbDayOfMonth.Items.Count) CmbDayOfMonth.SelectedIndex = prevDom;
            if (prevHour >= 0 && prevHour < CmbHour.Items.Count) CmbHour.SelectedIndex = prevHour;
            if (prevMin >= 0 && prevMin < CmbMinute.Items.Count) CmbMinute.SelectedIndex = prevMin;

            ApplyLocalization();
            var _ignored = RefreshTaskStatusAsync();
        }

        private void ApplyLocalization()
        {
            TxtTitle.Text = AppLang.T("Otomatik Sessiz Bakım", "Scheduled Silent Maintenance");
            TxtSubtitle.Text = AppLang.T(
                "Windows Görev Zamanlayıcı ile sıfır RAM tüketimli periyodik sessiz bakım planlayın.",
                "Schedule periodic silent maintenance via native Windows Task Scheduler with 0 MB background RAM.");
            TxtTaskStatusTitle.Text = AppLang.T("Windows Görev Zamanlayıcı Durumu", "Windows Task Scheduler Status");
            LblFrequency.Text = AppLang.T("Bakım Sıklığı:", "Frequency:");
            LblDayOfWeek.Text = AppLang.T("Haftanın Günü:", "Day of Week:");
            LblDayOfMonth.Text = AppLang.T("Ayın Günü:", "Day of Month:");
            LblTime.Text = AppLang.T("Çalışma Saati:", "Run Time:");
            TxtInfoNote.Text = AppLang.T(
                "• Windows Görev Zamanlayıcı'yı kullanır — arka planda çalışan servis yoktur (0 MB RAM).\n• Kayıtlı modül tercihlerinizle (--silent) sessiz çalışır ve masaüstünü kesmemek için Explorer simge yenilemesini atlar.",
                "• Uses native Windows Task Scheduler — zero background service (0 MB RAM).\n• Runs silently (--silent) with your saved module preferences and skips Explorer icon refresh to avoid desktop interruption.");
            BtnRemoveSchedule.Content = AppLang.T("🗑️ Görevi Kaldır", "🗑️ Remove Task");
            BtnSaveSchedule.Content = AppLang.T("✓ Görevi Kaydet", "✓ Save Schedule");
        }

        private async void ScheduleWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_hasLoadedOnce) return;
            _hasLoadedOnce = true;
            await RefreshTaskStatusAsync();
        }

        private void CmbFrequency_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (RowDayOfWeek == null || RowDayOfMonth == null) return;
            int idx = CmbFrequency.SelectedIndex;
            RowDayOfWeek.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;
            RowDayOfMonth.Visibility = idx == 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        private sealed class ScheduleTaskInfo
        {
            public bool Exists;
            public string Summary = "";
            public int FrequencyIndex = -1; // 0=Weekly, 1=Monthly, 2=Daily
            public int DayOfWeekIndex = -1; // 0=Mon..6=Sun
            public string DayOfMonth;
            public string Hour;
            public string Minute;
        }

        private async Task RefreshTaskStatusAsync()
        {
            ScheduleTaskInfo info = await Task.Run(() => InspectExistingTask());
            _taskExists = info.Exists;
            string detail = info.Summary;

            if (_taskExists)
            {
                TxtStatusPill.Text = AppLang.T("✓ Aktif", "✓ Active");
                TxtStatusPill.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                StatusPill.Background = new SolidColorBrush(Color.FromRgb(23, 52, 40));
                StatusPill.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                StatusCardBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(32, 95, 70));
                TxtTaskStatusDetail.Text = detail;

                if (info.FrequencyIndex >= 0 && info.FrequencyIndex < CmbFrequency.Items.Count)
                    CmbFrequency.SelectedIndex = info.FrequencyIndex;
                if (info.DayOfWeekIndex >= 0 && info.DayOfWeekIndex < CmbDayOfWeek.Items.Count)
                    CmbDayOfWeek.SelectedIndex = info.DayOfWeekIndex;
                if (!string.IsNullOrEmpty(info.DayOfMonth))
                {
                    int domIdx = CmbDayOfMonth.Items.IndexOf(info.DayOfMonth);
                    if (domIdx >= 0) CmbDayOfMonth.SelectedIndex = domIdx;
                }
                if (!string.IsNullOrEmpty(info.Hour))
                {
                    int hrIdx = CmbHour.Items.IndexOf(info.Hour);
                    if (hrIdx >= 0) CmbHour.SelectedIndex = hrIdx;
                }
                if (!string.IsNullOrEmpty(info.Minute))
                {
                    int minIdx = CmbMinute.Items.IndexOf(info.Minute);
                    if (minIdx >= 0) CmbMinute.SelectedIndex = minIdx;
                }
            }
            else
            {
                TxtStatusPill.Text = AppLang.T("Kurulu Değil", "Not Scheduled");
                TxtStatusPill.Foreground = new SolidColorBrush(Color.FromRgb(154, 160, 180));
                StatusPill.Background = new SolidColorBrush(Color.FromRgb(34, 40, 63));
                StatusPill.BorderBrush = new SolidColorBrush(Color.FromRgb(60, 70, 107));
                StatusCardBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(42, 49, 79));
                TxtTaskStatusDetail.Text = AppLang.T(
                    "Henüz zamanlanmış otomatik bakım görevi tanımlanmamış.",
                    "No scheduled maintenance task is currently configured.");
            }

            BtnRemoveSchedule.IsEnabled = !_isBusy && _taskExists;
        }

        public static bool TryParseStartBoundary(string startBoundaryText, out string hour, out string minute, out string timeStr)
        {
            hour = "00";
            minute = "00";
            timeStr = "";
            DateTime dt;
            if (!DateTime.TryParse(startBoundaryText, out dt))
                return false;

            timeStr = dt.ToString("HH:mm");
            if (dt.Minute >= 53)
            {
                DateTime rounded = dt.AddHours(1);
                hour = rounded.ToString("HH");
                minute = "00";
            }
            else
            {
                hour = dt.ToString("HH");
                if (dt.Minute < 8) minute = "00";
                else if (dt.Minute < 23) minute = "15";
                else if (dt.Minute < 38) minute = "30";
                else minute = "45";
            }
            return true;
        }

        private ScheduleTaskInfo InspectExistingTask()
        {
            var info = new ScheduleTaskInfo();
            try
            {
                string taskFile = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    @"System32\Tasks\" + TaskName);

                if (File.Exists(taskFile))
                {
                    var doc = new XmlDocument();
                    doc.XmlResolver = null;
                    doc.Load(taskFile);
                    var nsmgr = new XmlNamespaceManager(doc.NameTable);
                    string ns = doc.DocumentElement != null ? doc.DocumentElement.NamespaceURI : "";
                    string p = "";
                    if (!string.IsNullOrEmpty(ns))
                    {
                        nsmgr.AddNamespace("t", ns);
                        p = "t:";
                    }

                    string timeStr = "";
                    XmlNode startNode = doc.SelectSingleNode("//" + p + "Triggers//" + p + "StartBoundary", nsmgr);
                    if (startNode != null && !string.IsNullOrWhiteSpace(startNode.InnerText))
                    {
                        string h, m, ts;
                        if (TryParseStartBoundary(startNode.InnerText, out h, out m, out ts))
                        {
                            info.Hour = h;
                            info.Minute = m;
                            timeStr = ts;
                        }
                    }

                    string freqStr;
                    XmlNode weekNode = doc.SelectSingleNode("//" + p + "ScheduleByWeek", nsmgr);
                    XmlNode monthNode = doc.SelectSingleNode("//" + p + "ScheduleByMonth", nsmgr);
                    if (weekNode != null)
                    {
                        freqStr = AppLang.T("Haftalık", "Weekly");
                        info.FrequencyIndex = 0;

                        string[] xmlDayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
                        for (int i = 0; i < xmlDayNames.Length; i++)
                        {
                            if (doc.SelectSingleNode("//" + p + "ScheduleByWeek//" + p + xmlDayNames[i], nsmgr) != null)
                            {
                                info.DayOfWeekIndex = i;
                                break;
                            }
                        }
                    }
                    else if (monthNode != null)
                    {
                        freqStr = AppLang.T("Aylık", "Monthly");
                        info.FrequencyIndex = 1;

                        XmlNode domNode = doc.SelectSingleNode("//" + p + "ScheduleByMonth//" + p + "DaysOfMonth//" + p + "Day", nsmgr);
                        if (domNode != null && !string.IsNullOrWhiteSpace(domNode.InnerText))
                        {
                            int domVal;
                            if (int.TryParse(domNode.InnerText.Trim(), out domVal))
                            {
                                if (domVal < 1) domVal = 1;
                                if (domVal > 28) domVal = 28;
                                info.DayOfMonth = domVal.ToString();
                            }
                        }
                    }
                    else
                    {
                        freqStr = AppLang.T("Günlük", "Daily");
                        info.FrequencyIndex = 2;
                    }

                    info.Exists = true;
                    info.Summary = string.IsNullOrEmpty(timeStr)
                        ? string.Format(AppLang.T("Görev aktif ({0}) — CoreCare_AutoMaintenance", "Task active ({0}) — CoreCare_AutoMaintenance"), freqStr)
                        : string.Format(AppLang.T("Görev aktif: {0}, saat {1} (CoreCare_AutoMaintenance)", "Task active: {0} at {1} (CoreCare_AutoMaintenance)"), freqStr, timeStr);
                    return info;
                }

                // Fallback check via schtasks
                int code = _engine.RunCommandSync("schtasks.exe", string.Format("/Query /TN \"{0}\"", TaskName));
                if (code == 0)
                {
                    info.Exists = true;
                    info.Summary = AppLang.T("Görev aktif (CoreCare_AutoMaintenance)", "Task active (CoreCare_AutoMaintenance)");
                    return info;
                }
            }
            catch { }

            return info;
        }

        private async void BtnSaveSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (!CleanUpEngine.IsAdministrator())
            {
                AppDialog.ShowWarning(Window.GetWindow(this),
                    AppLang.T("Yönetici Yetkisi Gerekli", "Administrator Required"),
                    AppLang.T("Zamanlanmış bakım görevi oluşturmak için CoreCare'i Yönetici olarak çalıştırın.",
                              "Please run CoreCare as Administrator to register a scheduled maintenance task."));
                return;
            }

            string exePath = GetCurrentExecutablePath();
            string hour = (CmbHour.SelectedItem as string) ?? "21";
            string minute = (CmbMinute.SelectedItem as string) ?? "00";
            string timeArg = hour + ":" + minute;

            string schedulePart;
            if (CmbFrequency.SelectedIndex == 0)
            {
                int dayIdx = Math.Max(0, Math.Min(6, CmbDayOfWeek.SelectedIndex));
                schedulePart = string.Format("/SC WEEKLY /D {0}", DayCodes[dayIdx]);
            }
            else if (CmbFrequency.SelectedIndex == 1)
            {
                string dom = (CmbDayOfMonth.SelectedItem as string) ?? "1";
                schedulePart = string.Format("/SC MONTHLY /D {0}", dom);
            }
            else
            {
                schedulePart = "/SC DAILY";
            }

            string args = string.Format(
                "/Create /TN \"{0}\" {1} /ST {2} /TR \"\\\"{3}\\\" --silent\" /RL HIGHEST /F",
                TaskName, schedulePart, timeArg, exePath);

            SetBusy(true);
            try
            {
                int code = await Task.Run(() => _engine.RunCommandSync("schtasks.exe", args));
                await RefreshTaskStatusAsync();

                if (code == 0)
                {
                    _engine.WriteLog("SUCCESS", string.Format(AppLang.T(
                        "Otomatik bakım görevi kaydedildi: {0} ({1} {2})",
                        "Scheduled maintenance task saved: {0} ({1} {2})"), TaskName, schedulePart, timeArg));
                    AppDialog.ShowSuccess(Window.GetWindow(this),
                        AppLang.T("Otomatik Bakım Kaydedildi", "Schedule Saved"),
                        AppLang.T("Zamanlanmış sessiz bakım görevi Windows Görev Zamanlayıcı'ya başarıyla eklendi.",
                                  "Scheduled silent maintenance task has been registered in Windows Task Scheduler."));
                }
                else
                {
                    AppDialog.ShowError(Window.GetWindow(this),
                        AppLang.T("Görev Kaydedilemedi", "Failed to Save Schedule"),
                        string.Format(AppLang.T("Windows Görev Zamanlayıcı hata kodu döndürdü: {0}", "Windows Task Scheduler returned error code: {0}"), code));
                }
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void BtnRemoveSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || !_taskExists) return;
            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Otomatik Bakımı Kaldır", "Remove Scheduled Maintenance"),
                AppLang.T("CoreCare_AutoMaintenance zamanlanmış görevi Windows Görev Zamanlayıcı'dan kaldırılacak.",
                          "The CoreCare_AutoMaintenance task will be removed from Windows Task Scheduler."),
                AppLang.T("🗑️ Kaldır", "🗑️ Remove"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            SetBusy(true);
            try
            {
                int code = await Task.Run(() => _engine.RunCommandSync("schtasks.exe", string.Format("/Delete /TN \"{0}\" /F", TaskName)));
                await RefreshTaskStatusAsync();

                if (code == 0)
                {
                    _engine.WriteLog("INFO", AppLang.T("Otomatik bakım görevi kaldırıldı: ", "Scheduled maintenance task removed: ") + TaskName);
                    AppDialog.ShowSuccess(Window.GetWindow(this),
                        AppLang.T("Görev Kaldırıldı", "Schedule Removed"),
                        AppLang.T("Otomatik sessiz bakım görevi başarıyla kaldırıldı.", "Scheduled silent maintenance task removed."));
                }
                else
                {
                    AppDialog.ShowWarning(Window.GetWindow(this),
                        AppLang.T("Kaldırılamadı", "Remove Failed"),
                        string.Format(AppLang.T("Görev kaldırılamadı (kod: {0}).", "Could not remove task (code: {0})."), code));
                }
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            BtnSaveSchedule.IsEnabled = !busy;
            BtnRemoveSchedule.IsEnabled = !busy && _taskExists;
        }

        private static string GetCurrentExecutablePath()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch { return System.Reflection.Assembly.GetExecutingAssembly().Location; }
        }
    }
}
