using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public class LargeFileItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                bool effective = CanDelete && value;
                if (_isSelected != effective)
                {
                    _isSelected = effective;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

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

        public string DeleteTooltip
        {
            get
            {
                return IsSystemProtected
                    ? AppLang.T("Kritik Windows sistem dosyası korunuyor", "Critical Windows system file is protected")
                    : AppLang.T("Dosyayı kalıcı olarak sil", "Delete file permanently");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    public class LargeFolderItem
    {
        public string FolderName { get; set; }
        public string FullPath { get; set; }
        public long SizeBytes { get; set; }
        public int FileCount { get; set; }
        public double SizePercent { get; set; }
        public bool IsSystemProtected { get; set; }

        public string SizeFormatted
        {
            get { return CleanUpEngine.FormatBytes(SizeBytes); }
        }

        public string FileCountFormatted
        {
            get { return string.Format(AppLang.T("{0:N0} dosya", "{0:N0} files"), FileCount); }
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
            get { return AppLang.T("Klasörü Explorer'da aç", "Open folder in Explorer"); }
        }

        public string DeleteTooltip
        {
            get
            {
                return IsSystemProtected
                    ? AppLang.T("Kritik Windows/Program klasörü korunuyor", "Critical Windows/Program folder is protected")
                    : AppLang.T("Klasörü kalıcı olarak sil", "Delete folder permanently");
            }
        }
    }

    public partial class LargeFileFinderWindow : UserControl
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

        private const int MaxDisplayedFiles = 300;
        private const int MaxDisplayedFolders = 150;

        private readonly CleanUpEngine _engine;
        private readonly List<LargeFileItem> _allFiles = new List<LargeFileItem>();
        private readonly ObservableCollection<LargeFileItem> _filteredFiles = new ObservableCollection<LargeFileItem>();
        private readonly List<LargeFolderItem> _allFolders = new List<LargeFolderItem>();
        private readonly ObservableCollection<LargeFolderItem> _filteredFolders = new ObservableCollection<LargeFolderItem>();
        private CancellationTokenSource _cts;
        private bool _isScanning = false;
        private string _activeMode = "FILES";

        public bool IsBusy { get { return _isScanning; } }

        public LargeFileFinderWindow(CleanUpEngine engine)
        {
            InitializeComponent();

            _engine = engine;
            FilesListBox.ItemsSource = _filteredFiles;
            FoldersListBox.ItemsSource = _filteredFolders;

            PopulatePickers();
            ApplyLocalization();
            UpdateModeVisuals();
        }

        public void RefreshLocalization()
        {
            ApplyLocalization();
            if (_allFiles != null && _allFiles.Count > 0)
                FilesListBox.Items.Refresh();
            if (_allFolders != null && _allFolders.Count > 0)
                FoldersListBox.Items.Refresh();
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

            CmbSort.Items.Clear();
            CmbSort.Items.Add(AppLang.T("En Büyük", "Largest First"));
            CmbSort.Items.Add(AppLang.T("En Eski", "Oldest First"));
            CmbSort.SelectedIndex = 0;
        }

        private void ApplyLocalization()
        {
            TxtTitle.Text = AppLang.T("Büyük Dosya & Klasör Bulucu", "Large File & Folder Finder");
            TxtSubtitle.Text = AppLang.T(
                "Disk alanını tüketen dev dosyaları ve en çok yer kaplayan klasörleri tek taramada bulun.",
                "Find space-hogging large files and largest folders in one fast scan.");
            BtnModeFiles.Content = AppLang.T("📄 Büyük Dosyalar", "📄 Large Files");
            BtnModeFolders.Content = AppLang.T("📁 En Büyük Klasörler", "📁 Largest Folders");

            LblDrive.Text = AppLang.T("Sürücü:", "Drive:");
            LblMinSize.Text = AppLang.T("En Az:", "Min Size:");
            LblSort.Text = AppLang.T("Sırala:", "Sort:");
            int prevSort = CmbSort.SelectedIndex;
            CmbSort.Items.Clear();
            CmbSort.Items.Add(AppLang.T("En Büyük", "Largest First"));
            CmbSort.Items.Add(AppLang.T("En Eski", "Oldest First"));
            CmbSort.SelectedIndex = prevSort >= 0 ? prevSort : 0;

            BtnScan.Content = AppLang.T("🔍 Tara", "🔍 Scan");
            BtnStop.Content = AppLang.T("⏹ Durdur", "⏹ Stop");
            TxtSearchPlaceholder.Text = AppLang.T("🔍 Dosya veya klasör ara...", "🔍 Search file or folder...");
            BtnClearSearch.ToolTip = AppLang.T("Aramayı temizle", "Clear search");
            if (_allFiles.Count == 0 && _allFolders.Count == 0 && !_isScanning)
            {
                TxtEmptyState.Text = AppLang.T(
                    "Taramayı başlatmak için sürücü ve boyut seçip 'Tara' butonuna tıklayın.",
                    "Select a drive and minimum size, then click 'Scan' to analyze large files and folders.");
                TxtStatusSummary.Text = AppLang.T("Taramaya hazır.", "Ready to scan.");
            }
            BtnSelectAll.Content = AppLang.T("Tümü", "All");
            BtnDeselectAll.Content = AppLang.T("Temizle", "Clear");
            UpdateSelectionFooter();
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
            CmbSort.IsEnabled = false;
            ScanProgressBar.Visibility = Visibility.Visible;

            _allFiles.Clear();
            _filteredFiles.Clear();
            _allFolders.Clear();
            _filteredFolders.Clear();
            UpdateSelectionFooter();
            TxtEmptyState.Text = AppLang.T("Sürücü taranıyor...", "Scanning drive...");
            TxtEmptyState.Visibility = Visibility.Visible;

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            string root = driveChoice.RootPath;
            long minBytes = sizeChoice.MinBytes;

            try
            {
                List<LargeFolderItem> scannedFolders = null;
                var found = await Task.Run(() => ScanDrive(root, minBytes, token, out scannedFolders), token);
                _allFiles.Clear();
                _allFiles.AddRange(found);
                _allFolders.Clear();
                if (scannedFolders != null)
                    _allFolders.AddRange(scannedFolders);
                ApplyFilter();

                long totalBytes = _allFiles.Sum(f => f.SizeBytes);
                if (token.IsCancellationRequested)
                {
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("Tarama durduruldu — {0} büyük dosya • {1} büyük klasör bulundu.",
                                  "Scan stopped — {0} large files • {1} largest folders found."),
                        _allFiles.Count, _allFolders.Count);
                }
                else
                {
                    TxtStatusSummary.Text = string.Format(
                        AppLang.T("{0} büyük dosya ({1}) • {2} en büyük klasör analiz edildi.",
                                  "Found {0} large files ({1}) • {2} largest folders analyzed."),
                        _allFiles.Count, CleanUpEngine.FormatBytes(totalBytes), _allFolders.Count);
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
                CmbSort.IsEnabled = true;
                ScanProgressBar.Visibility = Visibility.Collapsed;
                UpdateSelectionFooter();
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private List<LargeFileItem> ScanDrive(string rootPath, long minBytes, CancellationToken token, out List<LargeFolderItem> topFolders)
        {
            var results = new List<LargeFileItem>();
            var folderBytes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var folderCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(rootPath);

            string normRoot = rootPath.TrimEnd('\\');
            int visitedFiles = 0;
            int foundCount = 0;

            while (stack.Count > 0)
            {
                if (token.IsCancellationRequested) break;
                string dirPath = stack.Pop();

                try
                {
                    foreach (string subDir in Directory.EnumerateDirectories(dirPath))
                    {
                        if (token.IsCancellationRequested) break;
                        try
                        {
                            var subInfo = new DirectoryInfo(subDir);
                            if ((subInfo.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
                                stack.Push(subDir);
                        }
                        catch { }
                    }
                }
                catch { }

                List<string> trackedAncestors = CollectTrackedAncestors(dirPath, normRoot, 4);

                try
                {
                    foreach (string filePath in Directory.EnumerateFiles(dirPath))
                    {
                        if (token.IsCancellationRequested) break;
                        visitedFiles++;
                        try
                        {
                            var fi = new FileInfo(filePath);
                            long len = fi.Length;

                            foreach (string anc in trackedAncestors)
                            {
                                long curB;
                                folderBytes.TryGetValue(anc, out curB);
                                folderBytes[anc] = curB + len;

                                int curC;
                                folderCounts.TryGetValue(anc, out curC);
                                folderCounts[anc] = curC + 1;
                            }

                            if (len >= minBytes)
                            {
                                foundCount++;
                                results.Add(new LargeFileItem
                                {
                                    FileName = fi.Name,
                                    DirectoryPath = fi.DirectoryName ?? "",
                                    FullPath = fi.FullName,
                                    SizeBytes = len,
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

            var rawFolders = new List<LargeFolderItem>();
            foreach (KeyValuePair<string, long> kv in folderBytes)
            {
                if (kv.Value < 50L * 1024L * 1024L) continue; // only folders >= 50 MB
                int fc = 0;
                folderCounts.TryGetValue(kv.Key, out fc);
                rawFolders.Add(new LargeFolderItem
                {
                    FolderName = Path.GetFileName(kv.Key),
                    FullPath = kv.Key,
                    SizeBytes = kv.Value,
                    FileCount = fc,
                    IsSystemProtected = IsProtectedSystemFolder(kv.Key)
                });
            }

            rawFolders.Sort(delegate(LargeFolderItem a, LargeFolderItem b)
            {
                return b.SizeBytes.CompareTo(a.SizeBytes);
            });

            if (rawFolders.Count > MaxDisplayedFolders)
                rawFolders = rawFolders.Take(MaxDisplayedFolders).ToList();

            long maxFolderSize = rawFolders.Count > 0 ? Math.Max(1L, rawFolders[0].SizeBytes) : 1L;
            foreach (LargeFolderItem f in rawFolders)
                f.SizePercent = Math.Round((double)f.SizeBytes * 100.0 / maxFolderSize, 1);

            topFolders = rawFolders;
            return results;
        }

        private static List<string> CollectTrackedAncestors(string dirPath, string normRoot, int maxDepth)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(dirPath) || dirPath.Length <= normRoot.Length)
                return list;

            string rel = dirPath.Substring(normRoot.Length).TrimStart('\\');
            if (string.IsNullOrEmpty(rel)) return list;

            string[] parts = rel.Split('\\');
            int limit = Math.Min(maxDepth, parts.Length);
            string current = normRoot;
            for (int i = 0; i < limit; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                current = current + "\\" + parts[i];
                list.Add(current);
            }
            return list;
        }

        private static bool IsProtectedSystemFolder(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath)) return true;
            string p = fullPath.TrimEnd('\\').ToLowerInvariant();
            if (p.EndsWith(@":\windows") || p.IndexOf(@":\windows\", StringComparison.Ordinal) >= 0) return true;
            if (p.EndsWith(@":\program files") || p.EndsWith(@":\program files (x86)") || p.EndsWith(@":\programdata")) return true;
            if (p.IndexOf(@"\$recycle.bin", StringComparison.Ordinal) >= 0) return true;
            if (p.IndexOf(@"\system volume information", StringComparison.Ordinal) >= 0) return true;
            if (p.EndsWith(@"\users") || p.EndsWith(@"\appdata")) return true;
            return false;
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

        private void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
                ApplyFilter();
        }

        private void BtnMode_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            _activeMode = (btn.Tag as string) ?? "FILES";
            UpdateModeVisuals();
            ApplyFilter();
        }

        private void UpdateModeVisuals()
        {
            bool filesMode = _activeMode == "FILES";
            FilesListBox.Visibility = filesMode ? Visibility.Visible : Visibility.Collapsed;
            FoldersListBox.Visibility = filesMode ? Visibility.Collapsed : Visibility.Visible;
            FileBulkActionsPanel.Visibility = filesMode ? Visibility.Visible : Visibility.Collapsed;

            var activeBorder = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var activeBg = new SolidColorBrush(Color.FromRgb(22, 35, 54));
            var defaultBorder = new SolidColorBrush(Color.FromRgb(49, 55, 84));
            var defaultBg = new SolidColorBrush(Color.FromRgb(32, 36, 56));

            BtnModeFiles.BorderBrush = filesMode ? activeBorder : defaultBorder;
            BtnModeFiles.Background = filesMode ? activeBg : defaultBg;
            BtnModeFiles.Foreground = filesMode ? Brushes.White : new SolidColorBrush(Color.FromRgb(203, 213, 225));

            BtnModeFolders.BorderBrush = !filesMode ? activeBorder : defaultBorder;
            BtnModeFolders.Background = !filesMode ? activeBg : defaultBg;
            BtnModeFolders.Foreground = !filesMode ? Brushes.White : new SolidColorBrush(Color.FromRgb(203, 213, 225));
        }

        private void ApplyFilter()
        {
            string q = TxtSearch != null ? (TxtSearch.Text ?? "").Trim() : "";

            if (_activeMode == "FILES")
            {
                var matched = new List<LargeFileItem>();

                foreach (var item in _allFiles)
                {
                    if (!string.IsNullOrEmpty(q))
                    {
                        bool hitName = item.FileName != null && item.FileName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        bool hitDir = item.DirectoryPath != null && item.DirectoryPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!hitName && !hitDir) continue;
                    }
                    matched.Add(item);
                }

                bool sortByOldest = CmbSort != null && CmbSort.SelectedIndex == 1;
                matched.Sort(delegate(LargeFileItem a, LargeFileItem b)
                {
                    if (sortByOldest)
                    {
                        int c = a.LastModified.CompareTo(b.LastModified);
                        return c != 0 ? c : b.SizeBytes.CompareTo(a.SizeBytes);
                    }
                    return b.SizeBytes.CompareTo(a.SizeBytes);
                });

                _filteredFiles.Clear();
                foreach (var item in matched)
                    _filteredFiles.Add(item);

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
            else
            {
                _filteredFolders.Clear();
                foreach (LargeFolderItem f in _allFolders)
                {
                    if (!string.IsNullOrEmpty(q))
                    {
                        bool hitName = f.FolderName != null && f.FolderName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        bool hitPath = f.FullPath != null && f.FullPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!hitName && !hitPath) continue;
                    }
                    _filteredFolders.Add(f);
                }

                if (_filteredFolders.Count == 0 && !_isScanning)
                {
                    TxtEmptyState.Text = _allFolders.Count == 0
                        ? AppLang.T("50 MB üzeri klasör analizi için 'Tara' butonuna tıklayın.", "Click 'Scan' to analyze folders above 50 MB.")
                        : AppLang.T("Aramayla eşleşen klasör bulunamadı.", "No folders match your search.");
                    TxtEmptyState.Visibility = Visibility.Visible;
                }
                else if (_filteredFolders.Count > 0)
                {
                    TxtEmptyState.Visibility = Visibility.Collapsed;
                }
            }
            UpdateSelectionFooter();
        }

        private void UpdateSelectionFooter()
        {
            if (BtnDeleteSelected == null || _allFiles == null) return;
            var selected = _allFiles.Where(f => f.CanDelete && f.IsSelected).ToList();
            long bytes = selected.Sum(f => f.SizeBytes);
            BtnDeleteSelected.IsEnabled = !_isScanning && selected.Count > 0;
            BtnDeleteSelected.Content = selected.Count > 0
                ? string.Format(AppLang.T("🗑️ Seçilenleri Sil ({0} • {1})", "🗑️ Delete Selected ({0} • {1})"),
                    selected.Count, CleanUpEngine.FormatBytes(bytes))
                : AppLang.T("🗑️ Seçilenleri Sil", "🗑️ Delete Selected");
            if (BtnSelectAll != null) BtnSelectAll.IsEnabled = !_isScanning && _filteredFiles.Any(f => f.CanDelete);
            if (BtnDeselectAll != null) BtnDeselectAll.IsEnabled = !_isScanning && selected.Count > 0;
        }

        private void FileCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectionFooter();
        }

        private void FileCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isScanning) return;
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is CheckBox || dep is Button) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as LargeFileItem : null;
            if (item != null && item.CanDelete)
            {
                item.IsSelected = !item.IsSelected;
                UpdateSelectionFooter();
            }
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _filteredFiles)
            {
                if (item.CanDelete) item.IsSelected = true;
            }
            UpdateSelectionFooter();
        }

        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _allFiles)
                item.IsSelected = false;
            UpdateSelectionFooter();
        }

        private void RefreshSelectedDriveFreeSpace()
        {
            try
            {
                int idx = CmbDrive.SelectedIndex;
                var choice = CmbDrive.SelectedItem as DriveChoice;
                if (idx < 0 || choice == null || string.IsNullOrWhiteSpace(choice.RootPath)) return;

                var d = new DriveInfo(choice.RootPath);
                if (!d.IsReady) return;
                string updatedText = string.Format("{0}  ({1} {2} / {3})",
                    d.Name,
                    CleanUpEngine.FormatBytes(d.AvailableFreeSpace),
                    AppLang.T("boş", "free"),
                    CleanUpEngine.FormatBytes(d.TotalSize));
                choice.DisplayText = updatedText;
                CmbDrive.Items.Refresh();
            }
            catch { }
        }

        public static bool TryDeleteFileDirect(string fullPath, out string errorMsg)
        {
            errorMsg = "";
            if (string.IsNullOrWhiteSpace(fullPath)) return false;
            try
            {
                if (!File.Exists(fullPath))
                {
                    errorMsg = AppLang.T("Dosya artık mevcut değil.", "File no longer exists.");
                    return false;
                }
                try { File.SetAttributes(fullPath, FileAttributes.Normal); } catch { }
                File.Delete(fullPath);
                return !File.Exists(fullPath);
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }
        }

        private void BtnOpenFolderLocation_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var folder = btn != null ? btn.Tag as LargeFolderItem : null;
            if (folder == null || string.IsNullOrWhiteSpace(folder.FullPath)) return;
            try
            {
                if (Directory.Exists(folder.FullPath))
                    Process.Start("explorer.exe", string.Format("\"{0}\"", folder.FullPath));
            }
            catch { }
        }

        private async void BtnDeleteFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_isScanning) return;
            var btn = sender as Button;
            var folder = btn != null ? btn.Tag as LargeFolderItem : null;
            if (folder == null || folder.IsSystemProtected) return;

            string msg = string.Format(
                AppLang.T("'{0}' klasörü ({1}, {2:N0} dosya) ve içindeki TÜM alt dosyalar kalıcı olarak silinecektir!\n\nKonum:\n{3}",
                          "The folder '{0}' ({1}, {2:N0} files) and ALL files inside it will be permanently deleted!\n\nLocation:\n{3}"),
                folder.FolderName, folder.SizeFormatted, folder.FileCount, folder.FullPath);

            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Klasörü Kalıcı Sil", "Confirm Permanent Folder Deletion"),
                msg,
                AppLang.T("🗑️ Klasörü Sil", "🗑️ Delete Folder"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Error))
            {
                return;
            }

            _isScanning = true;
            ScanProgressBar.Visibility = Visibility.Visible;
            TxtStatusSummary.Text = string.Format(AppLang.T("'{0}' siliniyor...", "Deleting '{0}'..."), folder.FolderName);
            try
            {
                string path = folder.FullPath;
                await Task.Run(() =>
                {
                    if (_engine != null)
                    {
                        bool warn = false;
                        _engine.SmartDeleteDirectory(path, ref warn, CancellationToken.None);
                        try
                        {
                            if (Directory.Exists(path) && Directory.GetFiles(path).Length == 0 && Directory.GetDirectories(path).Length == 0)
                                Directory.Delete(path, false);
                        }
                        catch { }
                    }
                    else
                    {
                        Directory.Delete(path, true);
                    }
                });

                _allFolders.RemoveAll(f => string.Equals(f.FullPath, folder.FullPath, StringComparison.OrdinalIgnoreCase) ||
                                           f.FullPath.StartsWith(folder.FullPath + "\\", StringComparison.OrdinalIgnoreCase));
                _allFiles.RemoveAll(f => f.FullPath.StartsWith(folder.FullPath + "\\", StringComparison.OrdinalIgnoreCase));

                MaintenanceHistoryStore.RecordCleanup(folder.SizeBytes);
                RefreshSelectedDriveFreeSpace();
                ApplyFilter();
                TxtStatusSummary.Text = string.Format(AppLang.T("Klasör silindi: {0} ({1})", "Folder deleted: {0} ({1})"),
                    folder.FolderName, folder.SizeFormatted);
                AppSound.Play(AppSoundKind.Success);
            }
            catch (Exception ex)
            {
                AppDialog.ShowWarning(Window.GetWindow(this),
                    AppLang.T("Klasör Silinemedi", "Folder Deletion Failed"),
                    ex.Message);
            }
            finally
            {
                _isScanning = false;
                ScanProgressBar.Visibility = Visibility.Collapsed;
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

        private void BtnDeleteFile_Click(object sender, RoutedEventArgs e)
        {
            if (_isScanning) return;
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as LargeFileItem : null;
            if (item == null || item.IsSystemProtected) return;

            string msg = string.Format(
                AppLang.T("'{0}' ({1}) Geri Dönüşüm Kutusuna atılmadan doğrudan ve kalıcı olarak silinecektir.\n\nKonum:\n{2}",
                          "'{0}' ({1}) will be permanently deleted directly (bypassing Recycle Bin).\n\nLocation:\n{2}"),
                item.FileName, item.SizeFormatted, item.FullPath);

            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Kalıcı Silme Onayı", "Confirm Permanent Deletion"),
                msg,
                AppLang.T("🗑️ Kalıcı Sil", "🗑️ Delete Permanently"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            string err;
            if (TryDeleteFileDirect(item.FullPath, out err))
            {
                _allFiles.Remove(item);
                _filteredFiles.Remove(item);
                MaintenanceHistoryStore.RecordCleanup(item.SizeBytes);
                if (_engine != null)
                    _engine.WriteLog("SUCCESS", string.Format("Large file permanently deleted: {0} ({1})", item.FullPath, item.SizeFormatted));
                RefreshSelectedDriveFreeSpace();
                ApplyFilter();
                long remain = _allFiles.Sum(f => f.SizeBytes);
                TxtStatusSummary.Text = string.Format(
                    AppLang.T("Kalıcı silindi: {0} ({1}) • Kalan: {2} dosya ({3})",
                              "Permanently deleted: {0} ({1}) • Remaining: {2} files ({3})"),
                    item.FileName, item.SizeFormatted, _allFiles.Count, CleanUpEngine.FormatBytes(remain));
                AppSound.Play(AppSoundKind.Success);
            }
            else
            {
                AppDialog.ShowWarning(Window.GetWindow(this),
                    AppLang.T("Silinemedi", "Deletion Failed"),
                    AppLang.T("Dosya başka bir program tarafından kullanılıyor veya yönetici yetkisi gerektiriyor.",
                              "File may be locked by another process or require Administrator permissions."),
                    err);
            }
        }

        private void BtnDeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_isScanning) return;
            var selected = _allFiles.Where(f => f.CanDelete && f.IsSelected).ToList();
            if (selected.Count == 0) return;

            long totalBytes = selected.Sum(f => f.SizeBytes);
            string msg = string.Format(
                AppLang.T("Seçilen {0} büyük dosya (toplam {1}) Geri Dönüşüm Kutusuna atılmadan doğrudan ve kalıcı olarak silinecektir. Bu işlem geri alınamaz.",
                          "{0} selected large files ({1} total) will be permanently deleted directly (bypassing Recycle Bin). This action cannot be undone."),
                selected.Count, CleanUpEngine.FormatBytes(totalBytes));

            if (!AppDialog.Confirm(Window.GetWindow(this),
                AppLang.T("Toplu Kalıcı Silme Onayı", "Confirm Bulk Permanent Deletion"),
                msg,
                AppLang.T("🗑️ Kalıcı Sil", "🗑️ Delete Permanently"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            int deletedCount = 0;
            int failedCount = 0;
            long freedBytes = 0;

            foreach (var item in selected)
            {
                string err;
                if (TryDeleteFileDirect(item.FullPath, out err))
                {
                    deletedCount++;
                    freedBytes += item.SizeBytes;
                    _allFiles.Remove(item);
                    _filteredFiles.Remove(item);
                    if (_engine != null)
                        _engine.WriteLog("SUCCESS", string.Format("Large file permanently deleted: {0} ({1})", item.FullPath, item.SizeFormatted));
                }
                else
                {
                    failedCount++;
                    item.IsSelected = false;
                }
            }

            if (deletedCount > 0)
            {
                MaintenanceHistoryStore.RecordCleanup(freedBytes);
                RefreshSelectedDriveFreeSpace();
                AppSound.Play(AppSoundKind.Success);
            }
            else
            {
                AppSound.Play(AppSoundKind.Warning);
            }

            ApplyFilter();
            TxtStatusSummary.Text = string.Format(
                AppLang.T("{0} dosya kalıcı silindi ({1}) • Başarısız/kilitli: {2}",
                          "{0} files permanently deleted ({1}) • Failed/locked: {2}"),
                deletedCount, CleanUpEngine.FormatBytes(freedBytes), failedCount);

            if (failedCount > 0)
            {
                AppDialog.ShowWarning(Window.GetWindow(this),
                    AppLang.T("Kısmi Tamamlandı", "Partially Completed"),
                    TxtStatusSummary.Text,
                    AppLang.T("Bazı dosyalar kullanımda veya yönetici izni gerektiriyor olabilir.",
                              "Some files may be in use or require Administrator permissions."));
            }
        }
    }
}
