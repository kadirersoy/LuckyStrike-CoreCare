using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LuckyStrikeCleanUp
{
    public class LargeFileItem
    {
        public string FileName { get; set; }
        public string DirectoryPath { get; set; }
        public string FullPath { get; set; }
        public long SizeBytes { get; set; }
        public DateTime LastModified { get; set; }
        public bool IsSystemProtected { get; set; }

        public string SizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(SizeBytes); }
        }

        public string ExtensionBadge
        {
            get
            {
                string ext = Path.GetExtension(FileName ?? "");
                if (string.IsNullOrEmpty(ext))
                    return AppLang.T("DOSYA", "FILE");
                return ext.TrimStart('.').ToUpperInvariant();
            }
        }

        public string LastModifiedFormatted
        {
            get
            {
                return LastModified == DateTime.MinValue ? "-" : LastModified.ToString("dd.MM.yyyy HH:mm");
            }
        }

        public bool CanDelete
        {
            get { return !IsSystemProtected; }
        }

        public string SystemBadgeText
        {
            get { return AppLang.T("Sistem Korumalı", "System Protected"); }
        }

        public string OpenLocationTooltip
        {
            get { return AppLang.T("Dosya konumunu Explorer'da aç", "Open file location in Explorer"); }
        }

        public string RecycleTooltip
        {
            get
            {
                return IsSystemProtected
                    ? AppLang.T("Kritik Windows sistem dosyası korunuyor", "Critical Windows system file is protected")
                    : AppLang.T("Geri Dönüşüm Kutusuna taşı", "Move to Recycle Bin");
            }
        }
    }

    public partial class LargeFileFinderWindow : Window
    {
        private class DriveChoice
        {
            public string RootPath { get; set; }
            public string DisplayText { get; set; }
            public override string ToString() { return DisplayText; }
        }

        private class SizeChoice
        {
            public long MinBytes { get; set; }
            public string Label { get; set; }
            public override string ToString() { return Label; }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pTo;
            public ushort fFlags;
            public int fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

        private const uint FO_DELETE = 0x0003;
        private const ushort FOF_ALLOWUNDO = 0x0040;
        private const ushort FOF_NOCONFIRMATION = 0x0010;
        private const ushort FOF_SILENT = 0x0004;
        private const ushort FOF_NOERRORUI = 0x0400;

        private const int MaxDisplayedFiles = 300;

        private readonly CleanUpEngine _engine;
        private readonly List<LargeFileItem> _allFiles = new List<LargeFileItem>();
        private readonly ObservableCollection<LargeFileItem> _filteredFiles = new ObservableCollection<LargeFileItem>();
        private CancellationTokenSource _cts;
        private bool _isScanning = false;

        public LargeFileFinderWindow(CleanUpEngine engine)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height + 12;

            _engine = engine;
            FilesListBox.ItemsSource = _filteredFiles;

            PopulatePickers();
            ApplyLocalization();
        }

        private void PopulatePickers()
        {
            CmbDrive.Items.Clear();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;

                    string text = string.Format("{0}  ({1} {2} / {3})",
                        d.Name,
                        CleanUpEngine.FormatBytes(d.AvailableFreeSpace),
                        AppLang.T("boş", "free"),
                        CleanUpEngine.FormatBytes(d.TotalSize));
                    CmbDrive.Items.Add(new DriveChoice { RootPath = d.Name, DisplayText = text });
                }
            }
            catch { }
            if (CmbDrive.Items.Count > 0) CmbDrive.SelectedIndex = 0;

            CmbMinSize.Items.Clear();
            CmbMinSize.Items.Add(new SizeChoice { MinBytes = 100L * 1024L * 1024L, Label = "100 MB" });
            CmbMinSize.Items.Add(new SizeChoice { MinBytes = 250L * 1024L * 1024L, Label = "250 MB" });
            CmbMinSize.Items.Add(new SizeChoice { MinBytes = 500L * 1024L * 1024L, Label = "500 MB" });
            CmbMinSize.Items.Add(new SizeChoice { MinBytes = 1024L * 1024L * 1024L, Label = "1 GB" });
            CmbMinSize.Items.Add(new SizeChoice { MinBytes = 5L * 1024L * 1024L * 1024L, Label = "5 GB" });
            CmbMinSize.SelectedIndex = 1; // 250 MB default
        }

        private void ApplyLocalization()
        {
            Title = AppLang.T("Büyük Dosya Bulucu - CoreCare", "Large File Finder - CoreCare");
            TxtTitle.Text = AppLang.T("Büyük Dosya Bulucu", "Large File Finder");
            TxtSubtitle.Text = AppLang.T(
                "Disk alanını tüketen büyük dosyaları hızla bulun ve güvenle temizleyin",
                "Quickly find and safely remove space-hogging large files");

            LblDrive.Text = AppLang.T("Sürücü:", "Drive:");
            LblMinSize.Text = AppLang.T("En Az:", "Min Size:");
            BtnScan.Content = AppLang.T("🔍 Tara", "🔍 Scan");
            BtnStop.Content = AppLang.T("⏹ Durdur", "⏹ Stop");
            TxtSearchPlaceholder.Text = AppLang.T("🔍 Dosya veya klasör ara...", "🔍 Search file or folder...");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            TxtEmptyState.Text = AppLang.T(
                "Taramayı başlatmak için sürücü ve boyut seçip 'Tara' butonuna tıklayın.",
                "Select a drive and minimum size, then click 'Scan' to find large files.");
            TxtStatusSummary.Text = AppLang.T("Taramaya hazır.", "Ready to scan.");
            BtnClose.Content = AppLang.T("Kapat", "Close");
        }

        private async void BtnScan_Click(object sender, RoutedEventArgs e)
        {
            if (_isScanning) return;
            var driveChoice = CmbDrive.SelectedItem as DriveChoice;
            var sizeChoice = CmbMinSize.SelectedItem as SizeChoice;
            if (driveChoice == null || sizeChoice == null) return;

            _isScanning = true;
            BtnScan.Visibility = Visibility.Collapsed;
            BtnStop.Visibility = Visibility.Visible;
            CmbDrive.IsEnabled = false;
            CmbMinSize.IsEnabled = false;
            ScanProgressBar.Visibility = Visibility.Visible;

            _allFiles.Clear();
            _filteredFiles.Clear();
            TxtEmptyState.Text = AppLang.T("Sürücü taranıyor...", "Scanning drive...");
            TxtEmptyState.Visibility = Visibility.Visible;

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            string root = driveChoice.RootPath;
            long minBytes = sizeChoice.MinBytes;

            try
            {
                var found = await Task.Run(() => ScanDrive(root, minBytes, token), token);
                _allFiles.Clear();
                _allFiles.AddRange(found);
                ApplyFilter();

                long totalBytes = _allFiles.Sum(f => f.SizeBytes);
                if (token.IsCancellationRequested)
                {
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("Tarama durduruldu — {0} dosya bulundu ({1}).", "Scan stopped — {0} files found ({1})."),
                        _allFiles.Count, CleanUpEngine.FormatBytes(totalBytes));
                }
                else
                {
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("{0} büyük dosya bulundu — Toplam: {1}", "Found {0} large files — Total: {1}"),
                        _allFiles.Count, CleanUpEngine.FormatBytes(totalBytes));
                    AppSound.Play(AppSoundKind.Info);
                }
            }
            catch (OperationCanceledException)
            {
                TxtStatusSummary.Text = AppLang.T("Tarama durduruldu.", "Scan cancelled.");
            }
            catch (Exception ex)
            {
                TxtStatusSummary.Text = AppLang.T("Tarama hatası: ", "Scan error: ") + ex.Message;
            }
            finally
            {
                _isScanning = false;
                BtnScan.Visibility = Visibility.Visible;
                BtnStop.Visibility = Visibility.Collapsed;
                CmbDrive.IsEnabled = true;
                CmbMinSize.IsEnabled = true;
                ScanProgressBar.Visibility = Visibility.Collapsed;
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private List<LargeFileItem> ScanDrive(string rootPath, long minBytes, CancellationToken token)
        {
            var results = new List<LargeFileItem>();
            var stack = new Stack<string>();
            stack.Push(rootPath);

            int visitedFiles = 0;
            int foundCount = 0;

            while (stack.Count > 0)
            {
                if (token.IsCancellationRequested) break;
                string dirPath = stack.Pop();

                try
                {
                    var dirInfo = new DirectoryInfo(dirPath);
                    if ((dirInfo.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        continue;

                    string[] subDirs = Directory.GetDirectories(dirPath);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        stack.Push(subDirs[i]);
                    }

                    string[] files = Directory.GetFiles(dirPath);
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (token.IsCancellationRequested) break;
                        visitedFiles++;
                        try
                        {
                            var fi = new FileInfo(files[i]);
                            if (fi.Length >= minBytes)
                            {
                                foundCount++;
                                results.Add(new LargeFileItem
                                {
                                    FileName = fi.Name,
                                    DirectoryPath = fi.DirectoryName ?? "",
                                    FullPath = fi.FullName,
                                    SizeBytes = fi.Length,
                                    LastModified = fi.LastWriteTime,
                                    IsSystemProtected = IsProtectedSystemFile(fi.Name, fi.FullName)
                                });
                            }
                        }
                        catch { }

                        if (visitedFiles % 2500 == 0)
                        {
                            int curVisited = visitedFiles;
                            int curFound = foundCount;
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                if (_isScanning)
                                {
                                    TxtStatusSummary.Text = string.Format(
                                        AppLang.T("Taranıyor... {0:N0} dosya incelendi • {1} büyük dosya bulundu",
                                                  "Scanning... {0:N0} files checked • {1} large files found"),
                                        curVisited, curFound);
                                }
                            }));
                        }
                    }
                }
                catch { }
            }

            results.Sort(delegate(LargeFileItem a, LargeFileItem b)
            {
                return b.SizeBytes.CompareTo(a.SizeBytes);
            });

            if (results.Count > MaxDisplayedFiles)
                results = results.Take(MaxDisplayedFiles).ToList();

            return results;
        }

        private static bool IsProtectedSystemFile(string fileName, string fullPath)
        {
            string lowerName = (fileName ?? "").ToLowerInvariant();
            if (lowerName == "pagefile.sys" || lowerName == "hiberfil.sys" ||
                lowerName == "swapfile.sys" || lowerName == "dumpstack.log.tmp")
                return true;

            string lowerPath = (fullPath ?? "").ToLowerInvariant();
            return lowerPath.IndexOf(@"\windows\winsxs\", StringComparison.Ordinal) >= 0 ||
                   lowerPath.IndexOf(@"\windows\system32\", StringComparison.Ordinal) >= 0 ||
                   lowerPath.IndexOf(@"\windows\syswow64\", StringComparison.Ordinal) >= 0 ||
                   lowerPath.IndexOf(@"\$recycle.bin\", StringComparison.Ordinal) >= 0 ||
                   lowerPath.IndexOf(@"\system volume information\", StringComparison.Ordinal) >= 0;
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
                _cts.Cancel();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtSearch.Text);
            TxtSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyFilter();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            TxtSearch.Focus();
        }

        private void ApplyFilter()
        {
            string q = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";
            _filteredFiles.Clear();

            foreach (var item in _allFiles)
            {
                if (!string.IsNullOrEmpty(q))
                {
                    bool hitName = item.FileName != null && item.FileName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool hitDir = item.DirectoryPath != null && item.DirectoryPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hitName && !hitDir) continue;
                }
                _filteredFiles.Add(item);
            }

            if (_filteredFiles.Count == 0 && !_isScanning)
            {
                TxtEmptyState.Text = _allFiles.Count == 0
                    ? AppLang.T("Belirtilen boyutta büyük dosya bulunamadı.", "No files matching the selected minimum size were found.")
                    : AppLang.T("Aramayla eşleşen dosya bulunamadı.", "No files match your search.");
                TxtEmptyState.Visibility = Visibility.Visible;
            }
            else if (_filteredFiles.Count > 0)
            {
                TxtEmptyState.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnOpenLocation_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as LargeFileItem : null;
            if (item == null || string.IsNullOrWhiteSpace(item.FullPath)) return;

            try
            {
                if (File.Exists(item.FullPath))
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", item.FullPath));
                else if (Directory.Exists(item.DirectoryPath))
                    Process.Start("explorer.exe", string.Format("\"{0}\"", item.DirectoryPath));
            }
            catch { }
        }

        private void BtnRecycleFile_Click(object sender, RoutedEventArgs e)
        {
            if (_isScanning) return;
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as LargeFileItem : null;
            if (item == null || item.IsSystemProtected) return;

            string msg = string.Format(
                AppLang.T("'{0}' ({1}) Geri Dönüşüm Kutusuna taşınacaktır.\n\nKonum:\n{2}",
                          "'{0}' ({1}) will be moved to the Recycle Bin.\n\nLocation:\n{2}"),
                item.FileName, item.SizeFormatted, item.FullPath);

            if (!AppDialog.Confirm(this,
                AppLang.T("Geri Dönüşüm Kutusuna Taşı", "Move to Recycle Bin"),
                msg,
                AppLang.T("♻️ Taşı", "♻️ Move"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Question))
                return;

            try
            {
                var shf = new SHFILEOPSTRUCT
                {
                    hwnd = IntPtr.Zero,
                    wFunc = FO_DELETE,
                    pFrom = item.FullPath + "\0\0",
                    pTo = null,
                    fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT),
                    fAnyOperationsAborted = 0,
                    hNameMappings = IntPtr.Zero,
                    lpszProgressTitle = null
                };

                int res = SHFileOperation(ref shf);
                if (res == 0 && shf.fAnyOperationsAborted == 0 && !File.Exists(item.FullPath))
                {
                    _allFiles.Remove(item);
                    _filteredFiles.Remove(item);
                    if (_engine != null)
                        _engine.WriteLog("SUCCESS", string.Format("Large file moved to Recycle Bin: {0} ({1})", item.FullPath, item.SizeFormatted));
                    long remain = _allFiles.Sum(f => f.SizeBytes);
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("Geri Dönüşüm Kutusuna taşındı: {0} ({1}) • Kalan: {2} dosya ({3})",
                                  "Moved to Recycle Bin: {0} ({1}) • Remaining: {2} files ({3})"),
                        item.FileName, item.SizeFormatted, _allFiles.Count, CleanUpEngine.FormatBytes(remain));
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    AppDialog.ShowWarning(this,
                        AppLang.T("Taşınamadı", "Move Failed"),
                        AppLang.T("Dosya başka bir program tarafından kullanılıyor veya yönetici yetkisi gerektiriyor.",
                                  "File may be locked by another process or require Administrator permissions."));
                }
            }
            catch (Exception ex)
            {
                AppDialog.ShowError(this, AppLang.T("Hata", "Error"), ex.Message);
            }
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) ToggleMaximize();
            else if (e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e) { ToggleMaximize(); }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            bool isMax = WindowState == WindowState.Maximized;
            RootWindowBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12);
            TitleBarBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12, 12, 0, 0);
            FooterBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(0, 0, 12, 12);
            BtnMaximize.Content = isMax ? "🗗" : "🗖";
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isScanning && _cts != null)
            {
                try { _cts.Cancel(); } catch { }
            }
            base.OnClosing(e);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
