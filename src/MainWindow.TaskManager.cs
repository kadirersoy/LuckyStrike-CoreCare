using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class MainWindow : Window
    {
        private async Task RefreshTaskMonitorAsync()
        {
            if (_isTaskSampling || _taskMonitor == null) return;
            _isTaskSampling = true;
            try
            {
                TaskMonitorSnapshot snap = await Task.Run(() => _taskMonitor.Sample());
                _lastTaskSnapshot = snap;
                RenderTaskMonitorSnapshot(snap);
                _allProcesses = snap != null && snap.Processes != null ? snap.Processes : new List<ProcessGroupItem>();
                ApplyProcessFilterAndSort();
            }
            catch { }
            finally
            {
                _isTaskSampling = false;
            }
        }

        private void RenderTaskMonitorSnapshot(TaskMonitorSnapshot snap)
        {
            if (snap == null || TxtRamTotalSummary == null) return;

            var mem = snap.Memory ?? new MemorySnapshot();
            RamUsageBar.Value = mem.UsedPercent;
            TxtRamTotalSummary.Text = AppLang.IsEnglish
                ? string.Format("{0} / {1} ({2}%)", CleanUpEngine.FormatBytes(mem.UsedBytes), CleanUpEngine.FormatBytes(mem.TotalBytes), mem.UsedPercent)
                : string.Format("{0} / {1} (%{2})", CleanUpEngine.FormatBytes(mem.UsedBytes), CleanUpEngine.FormatBytes(mem.TotalBytes), mem.UsedPercent);

            TxtRamStandbyLine.Text = string.Format(
                AppLang.T("Standby: {0}  •  Boş: {1}", "Standby: {0}  •  Free: {1}"),
                CleanUpEngine.FormatBytes(mem.StandbyCacheBytes),
                CleanUpEngine.FormatBytes(mem.FreeBytes));

            var gpu = snap.Gpu ?? new GpuTelemetrySnapshot();
            TxtGpuName.Text = !string.IsNullOrEmpty(gpu.GpuName) ? gpu.GpuName : AppLang.T("EKRAN KARTI (GPU)", "GRAPHICS ADAPTER");
            if (gpu.DedicatedTotalBytes > 0)
            {
                GpuVramBar.Value = gpu.UsedPercent;
                TxtGpuVramSummary.Text = AppLang.IsEnglish
                    ? string.Format("{0} / {1} ({2}%)", CleanUpEngine.FormatBytes(gpu.DedicatedUsedBytes), CleanUpEngine.FormatBytes(gpu.DedicatedTotalBytes), gpu.UsedPercent)
                    : string.Format("{0} / {1} (%{2})", CleanUpEngine.FormatBytes(gpu.DedicatedUsedBytes), CleanUpEngine.FormatBytes(gpu.DedicatedTotalBytes), gpu.UsedPercent);
            }
            else
            {
                GpuVramBar.Value = Math.Min(100, gpu.GpuUtilizationPercent);
                TxtGpuVramSummary.Text = gpu.DedicatedUsedBytes > 0 ? CleanUpEngine.FormatBytes(gpu.DedicatedUsedBytes) : "—";
            }

            TxtGpuLoadLine.Text = AppLang.IsEnglish
                ? string.Format("GPU Load: {0:0}%  •  Shader cache ready", gpu.GpuUtilizationPercent)
                : string.Format("GPU Yükü: %{0:0}  •  Shader önbellek hazır", gpu.GpuUtilizationPercent);

            TxtHdrCpuTotal.Text = AppLang.IsEnglish
                ? string.Format("{0:0}%", snap.TotalCpuPercent)
                : string.Format("%{0:0}", snap.TotalCpuPercent);
            TxtHdrRamTotal.Text = AppLang.IsEnglish
                ? string.Format("{0}%", mem.UsedPercent)
                : string.Format("%{0}", mem.UsedPercent);
            TxtHdrDiskTotal.Text = TaskMonitorEngine.FormatRateMB(snap.TotalDiskBytesPerSec);
            TxtHdrNetTotal.Text = TaskMonitorEngine.FormatRateKB(snap.TotalNetBytesPerSec);
            TxtHdrGpuTotal.Text = AppLang.IsEnglish
                ? string.Format("{0:0}%", snap.TotalGpuPercent)
                : string.Format("%{0:0}", snap.TotalGpuPercent);
            TxtHdrVramTotal.Text = snap.TotalVramBytes > 0 ? CleanUpEngine.FormatBytes(snap.TotalVramBytes) : "0 MB";
        }

        private void ApplyProcessFilterAndSort()
        {
            if (Processes == null) return;
            string query = TxtProcessSearch != null ? (TxtProcessSearch.Text ?? "").Trim() : "";

            IEnumerable<ProcessGroupItem> list = _allProcesses ?? new List<ProcessGroupItem>();
            if (!string.IsNullOrEmpty(query))
            {
                list = list.Where(p => p.ProcessName != null && p.ProcessName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            IOrderedEnumerable<ProcessGroupItem> ordered;
            switch (_taskSortColumn)
            {
                case "name":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
                        : list.OrderBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase);
                    break;
                case "cpu":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.CpuPercent).ThenByDescending(p => p.MemoryBytes)
                        : list.OrderBy(p => p.CpuPercent).ThenBy(p => p.MemoryBytes);
                    break;
                case "disk":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.DiskBytesPerSec).ThenByDescending(p => p.MemoryBytes)
                        : list.OrderBy(p => p.DiskBytesPerSec).ThenBy(p => p.MemoryBytes);
                    break;
                case "net":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.NetIoBytesPerSec).ThenByDescending(p => p.MemoryBytes)
                        : list.OrderBy(p => p.NetIoBytesPerSec).ThenBy(p => p.MemoryBytes);
                    break;
                case "gpu":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.GpuPercent).ThenByDescending(p => p.VramBytes)
                        : list.OrderBy(p => p.GpuPercent).ThenBy(p => p.VramBytes);
                    break;
                case "vram":
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.VramBytes).ThenByDescending(p => p.GpuPercent)
                        : list.OrderBy(p => p.VramBytes).ThenBy(p => p.GpuPercent);
                    break;
                default: // "ram"
                    ordered = _taskSortDescending
                        ? list.OrderByDescending(p => p.MemoryBytes).ThenByDescending(p => p.CpuPercent)
                        : list.OrderBy(p => p.MemoryBytes).ThenBy(p => p.CpuPercent);
                    break;
            }

            var materialized = ordered.ToList();
            Processes.Clear();
            foreach (var item in materialized)
            {
                if (!item.IsProtectedSystem && _selectedProcessNames.Contains(item.ProcessName ?? ""))
                    item.IsSelected = true;
                Processes.Add(item);
            }

            UpdateProcessSelectionState();
        }

        private void UpdateProcessHeaderLabels()
        {
            if (TxtHdrNameLabel == null) return;
            string arrow = _taskSortDescending ? " ▾" : " ▴";

            TxtHdrNameLabel.Text = AppLang.T("Ad", "Name") + (_taskSortColumn == "name" ? arrow : "");
            TxtHdrCpuLabel.Text = "CPU" + (_taskSortColumn == "cpu" ? arrow : "");
            TxtHdrRamLabel.Text = AppLang.T("Bellek", "Memory") + (_taskSortColumn == "ram" ? arrow : "");
            TxtHdrDiskLabel.Text = "Disk" + (_taskSortColumn == "disk" ? arrow : "");
            TxtHdrNetLabel.Text = AppLang.T("Diğer I/O", "Other I/O") + (_taskSortColumn == "net" ? arrow : "");
            TxtHdrGpuLabel.Text = "GPU" + (_taskSortColumn == "gpu" ? arrow : "");
            TxtHdrVramLabel.Text = "VRAM" + (_taskSortColumn == "vram" ? arrow : "");

            if (BtnHdrNetColumn != null)
            {
                BtnHdrNetColumn.ToolTip = AppLang.T(
                    "Üst değer: Toplam ağ kartı trafiği. İşlem satırları: Disk dışı Win32 I/O hızı (ağ + IPC/aygıt I/O).",
                    "Header total: Physical network adapter throughput. Process rows: Non-disk Win32 I/O rate (network + IPC/device I/O).");
            }

            var activeBrush = new SolidColorBrush(Color.FromRgb(0, 210, 255));
            var mutedBrush = new SolidColorBrush(Color.FromRgb(125, 137, 166));
            var nameDefault = new SolidColorBrush(Color.FromRgb(203, 213, 225));

            TxtHdrNameLabel.Foreground = _taskSortColumn == "name" ? activeBrush : nameDefault;
            TxtHdrCpuLabel.Foreground = _taskSortColumn == "cpu" ? activeBrush : mutedBrush;
            TxtHdrRamLabel.Foreground = _taskSortColumn == "ram" ? activeBrush : mutedBrush;
            TxtHdrDiskLabel.Foreground = _taskSortColumn == "disk" ? activeBrush : mutedBrush;
            TxtHdrNetLabel.Foreground = _taskSortColumn == "net" ? activeBrush : mutedBrush;
            TxtHdrGpuLabel.Foreground = _taskSortColumn == "gpu" ? activeBrush : mutedBrush;
            TxtHdrVramLabel.Foreground = _taskSortColumn == "vram" ? activeBrush : mutedBrush;
        }

        private void UpdateProcessSelectionState()
        {
            if (Processes == null || TxtProcessCountBadge == null) return;
            int selGroups = Processes.Count(p => p.IsSelected);
            int totalRaw = _lastTaskSnapshot != null ? _lastTaskSnapshot.RawProcessCount : Processes.Sum(p => p.ProcessCount);

            TxtProcessCountBadge.Text = selGroups > 0
                ? string.Format(AppLang.T("{0} grup ({1} işlem)  •  {2} seçili", "{0} apps ({1} processes)  •  {2} selected"), Processes.Count, totalRaw, selGroups)
                : string.Format(AppLang.T("{0} uygulama ({1} işlem)", "{0} apps ({1} processes)"), Processes.Count, totalRaw);

            BtnClearProcessSelection.Visibility = selGroups > 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnEndSelectedTasks.IsEnabled = !_isBusy && selGroups > 0;
            BtnEndSelectedTasks.Content = selGroups > 0
                ? string.Format(AppLang.T("⏹ Görevi Sonlandır ({0})", "⏹ End Task ({0})"), selGroups)
                : AppLang.T("⏹ Görevi Sonlandır", "⏹ End Task");

            if (ChkSelectAllProcesses != null)
            {
                int selectable = Processes.Count(p => p.CanSelect);
                ChkSelectAllProcesses.IsChecked = selectable > 0 && selGroups == selectable;
            }
        }

        private void ProcessHeader_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            string col = btn != null ? (btn.Tag as string) : null;
            if (string.IsNullOrEmpty(col)) return;

            if (string.Equals(_taskSortColumn, col, StringComparison.OrdinalIgnoreCase))
            {
                _taskSortDescending = !_taskSortDescending;
            }
            else
            {
                _taskSortColumn = col;
                _taskSortDescending = col != "name";
            }

            UpdateProcessHeaderLabels();
            ApplyProcessFilterAndSort();
        }

        private void BtnToggleLiveMonitor_Click(object sender, RoutedEventArgs e)
        {
            _isTaskMonitorPaused = !_isTaskMonitorPaused;
            if (_isTaskMonitorPaused)
            {
                _taskMonitorTimer.Stop();
                BtnToggleLiveMonitor.Content = AppLang.T("▶ Canlı İzle", "▶ Resume Live");
                TxtRamLastResult.Text = AppLang.T("Canlı işlem izleme duraklatıldı (sıralama ve seçim daha rahat yapılabilir).", "Live refresh paused.");
            }
            else
            {
                if (_activeNav == "ram") _taskMonitorTimer.Start();
                BtnToggleLiveMonitor.Content = AppLang.T("⏸ Duraklat", "⏸ Pause Live");
                TxtRamLastResult.Text = AppLang.T("Canlı işlem izleme yeniden başlatıldı.", "Live refresh resumed.");
                var _ignored = RefreshTaskMonitorAsync();
            }
        }

        private void TxtProcessSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool empty = string.IsNullOrEmpty(TxtProcessSearch.Text);
            TxtProcessSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            BtnClearProcessSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            ApplyProcessFilterAndSort();
        }

        private void BtnClearProcessSearch_Click(object sender, RoutedEventArgs e)
        {
            TxtProcessSearch.Clear();
            TxtProcessSearch.Focus();
        }

        private void ChkSelectAllProcesses_Click(object sender, RoutedEventArgs e)
        {
            bool check = ChkSelectAllProcesses.IsChecked == true;
            foreach (var p in Processes)
            {
                if (!p.CanSelect) continue;
                p.IsSelected = check;
                if (check) _selectedProcessNames.Add(p.ProcessName ?? "");
                else _selectedProcessNames.Remove(p.ProcessName ?? "");
            }
            UpdateProcessSelectionState();
        }

        private void ProcessCheckBox_Click(object sender, RoutedEventArgs e)
        {
            var cb = sender as System.Windows.Controls.CheckBox;
            var item = cb != null ? cb.DataContext as ProcessGroupItem : null;
            if (item != null)
            {
                if (item.IsSelected) _selectedProcessNames.Add(item.ProcessName ?? "");
                else _selectedProcessNames.Remove(item.ProcessName ?? "");
            }
            UpdateProcessSelectionState();
        }

        private void ProcessRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null)
            {
                if (dep is System.Windows.Controls.CheckBox || dep is Button) return;
                dep = VisualTreeHelper.GetParent(dep);
            }
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as ProcessGroupItem : null;
            if (item != null && item.CanSelect)
            {
                item.IsSelected = !item.IsSelected;
                if (item.IsSelected) _selectedProcessNames.Add(item.ProcessName ?? "");
                else _selectedProcessNames.Remove(item.ProcessName ?? "");
                UpdateProcessSelectionState();
            }
        }

        private void BtnClearProcessSelection_Click(object sender, RoutedEventArgs e)
        {
            _selectedProcessNames.Clear();
            foreach (var p in Processes) p.IsSelected = false;
            UpdateProcessSelectionState();
        }

        private async void BtnEndSelectedTasks_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var targets = Processes.Where(p => p.IsSelected && p.CanSelect).ToList();
            if (targets.Count == 0) return;

            int pidCount = targets.Sum(t => t.ProcessCount);
            string listPreview = string.Join(", ", targets.Take(8).Select(t => t.DisplayTitle).ToArray());
            if (targets.Count > 8) listPreview += string.Format(" (+{0})", targets.Count - 8);

            string msg = string.Format(
                AppLang.T("Seçilen {0} uygulama grubu (toplam {1} işlem) hemen sonlandırılacaktır.\nKaydedilmemiş veriler kaybolabilir.",
                          "{0} selected app groups ({1} processes total) will be terminated immediately.\nUnsaved data may be lost."),
                targets.Count, pidCount);

            if (!AppDialog.Confirm(this,
                AppLang.T("Görevi Sonlandır", "End Selected Tasks"),
                msg,
                AppLang.T("⏹ Görevi Sonlandır", "⏹ End Task"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning,
                listPreview))
                return;

            var summary = await Task.Run(() => _taskMonitor.KillProcessGroups(targets));
            foreach (var t in targets) _selectedProcessNames.Remove(t.ProcessName ?? "");

            TxtRamLastResult.Text = summary.SummaryMessage;
            TxtStatusSummary.Text = summary.SummaryMessage;
            AddActivityLog(summary.FailedCount > 0 ? "WARN" : "INFO", summary.SummaryMessage);
            AppSound.Play(summary.KilledCount > 0 ? AppSoundKind.Success : AppSoundKind.Warning);
            await RefreshTaskMonitorAsync();
        }

        private async void BtnKillSingleProcess_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var btn = sender as Button;
            var target = btn != null ? btn.Tag as ProcessGroupItem : null;
            if (target == null || target.IsProtectedSystem) return;

            string msg = string.Format(
                AppLang.T("'{0}' ({1} işlem) hemen sonlandırılacaktır.", "'{0}' ({1} process(es)) will be terminated immediately."),
                target.DisplayTitle, target.ProcessCount);

            if (!AppDialog.Confirm(this,
                AppLang.T("Görevi Sonlandır", "End Task"),
                msg,
                AppLang.T("⏹ Sonlandır", "⏹ End Task"),
                AppLang.T("İptal", "Cancel"),
                AppDialogTone.Warning))
                return;

            var summary = await Task.Run(() => _taskMonitor.KillProcessGroups(new List<ProcessGroupItem> { target }));
            _selectedProcessNames.Remove(target.ProcessName ?? "");

            TxtRamLastResult.Text = summary.SummaryMessage;
            TxtStatusSummary.Text = summary.SummaryMessage;
            AddActivityLog(summary.FailedCount > 0 ? "WARN" : "INFO", summary.SummaryMessage);
            AppSound.Play(summary.KilledCount > 0 ? AppSoundKind.Success : AppSoundKind.Warning);
            await RefreshTaskMonitorAsync();
        }

        private async void BtnRefreshRam_Click(object sender, RoutedEventArgs e)
        {
            await RefreshTaskMonitorAsync();
            TxtRamLastResult.Text = AppLang.T("RAM, GPU/VRAM ve işlem listesi güncellendi.", "RAM, GPU/VRAM, and process metrics refreshed.");
        }

        private async void BtnCleanGpuCache_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = AppLang.T("GPU shader önbelleği temizleniyor...", "Cleaning GPU shader caches...");
            TxtRamLastResult.Text = AppLang.T("DirectX, NVIDIA, AMD ve Intel shader önbellekleri temizleniyor...", "Cleaning DirectX, NVIDIA, AMD, and Intel shader caches...");

            try
            {
                var res = await _engine.CleanGpuShaderCachesAsync();
                await RefreshTaskMonitorAsync();
                TxtRamLastResult.Text = res.Message;
                TxtStatusSummary.Text = res.Message;
                if (res.FreedBytes > 0)
                {
                    MaintenanceHistoryStore.RecordCleanup(res.FreedBytes);
                    RefreshHistorySummary();
                    TxtFreedDisk.Text = string.Format(AppLang.T("GPU Önbellek: {0}", "GPU Cache: {0}"), CleanUpEngine.FormatBytes(res.FreedBytes));
                    FreedDiskBadge.Visibility = Visibility.Visible;
                }
                AppSound.Play(res.HasWarnings ? AppSoundKind.Warning : AppSoundKind.Success);
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("GPU önbellek temizleme hatası: ", "GPU cache cleanup error: ") + ex.Message);
                AppDialog.ShowError(this, AppLang.T("Hata", "Error"), AppLang.T("GPU shader önbelleği temizlenirken hata oluştu.", "Error while cleaning GPU shader caches."), ex.Message);
            }
            finally
            {
                _isBusy = false;
                SetToolsEnabled(true);
            }
        }

        private async void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            _isBusy = true;
            SetToolsEnabled(false);
            TxtStatusSummary.Text = AppLang.T("RAM Standby önbelleği boşaltılıyor...", "Purging Standby RAM cache...");
            TxtRamLastResult.Text = AppLang.T("Standby önbellek listesi temizleniyor...", "Flushing Standby RAM list...");

            try
            {
                var res = await _engine.PurgeStandbyMemoryAsync();
                await RefreshTaskMonitorAsync();
                if (res.Success)
                {
                    TxtStatusSummary.Text = AppLang.T("Standby RAM temizlendi.", "Standby RAM cleared.");
                    TxtRamLastResult.Text = res.Message;
                    TxtFreedDisk.Text = res.FreedBytes > 0
                        ? string.Format(AppLang.T("RAM: {0} boşaltıldı", "RAM: {0} purged"), CleanUpEngine.FormatBytes(res.FreedBytes))
                        : AppLang.T("RAM: Standby temizlendi", "RAM: Standby cleared");
                    FreedDiskBadge.Visibility = Visibility.Visible;
                    AppSound.Play(AppSoundKind.Success);
                }
                else
                {
                    TxtStatusSummary.Text = res.Message;
                    TxtRamLastResult.Text = res.Message;
                    AppDialog.ShowWarning(this, AppLang.T("RAM Boşaltılamadı", "RAM Purge Failed"), res.Message);
                }
            }
            catch (Exception ex)
            {
                AddActivityLog("ERROR", AppLang.T("Standby RAM hatası: ", "RAM purge error: ") + ex.Message);
                AppDialog.ShowError(this, AppLang.T("RAM Boşaltma Hatası", "RAM Purge Error"), AppLang.T("Standby RAM boşaltılırken hata oluştu.", "Error while purging Standby RAM."), ex.Message);
            }
            finally
            {
                _isBusy = false;
                SetToolsEnabled(true);
            }
        }
    }
}
