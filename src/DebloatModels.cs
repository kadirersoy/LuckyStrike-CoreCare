using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace LuckyStrikeCleanUp
{
    public enum DebloatRiskLevel
    {
        Recommended,
        Optional,
        Caution,
        NotRecommended
    }

    public enum DebloatApplyState
    {
        NotApplied, // Red dot
        Partial,    // Yellow dot
        Applied     // Green dot
    }

    public enum AppInstallState
    {
        NotInstalled, // Red dot
        Partial,      // Yellow dot (e.g. provisioned remnant or partial package set)
        Installed     // Green dot
    }

    public enum DebloatCategory
    {
        PrivacyTelemetry,
        AiFeatures,
        SearchStart,
        TaskbarExplorer,
        GamingPerformance,
        UpdateSystem
    }

    public enum RegOpType
    {
        SetDWord,
        SetString,
        SetBinary,
        DeleteValue,
        DeleteKey
    }

    public enum AppRemovalMethod
    {
        Appx,
        Winget,
        OneDriveSpecial
    }

    public class DebloatRegOp
    {
        public string Hive { get; set; }
        public string SubKey { get; set; }
        public string ValueName { get; set; }
        public RegOpType OpType { get; set; }
        public int DWordValue { get; set; }
        public string StringValue { get; set; }
        public byte[] BinaryValue { get; set; }
        public bool IgnoreOnDetect { get; set; }

        public static DebloatRegOp SetDWord(string hive, string subKey, string valueName, int value, bool ignoreOnDetect = false)
        {
            return new DebloatRegOp
            {
                Hive = hive,
                SubKey = subKey,
                ValueName = valueName,
                OpType = RegOpType.SetDWord,
                DWordValue = value,
                IgnoreOnDetect = ignoreOnDetect
            };
        }

        public static DebloatRegOp SetString(string hive, string subKey, string valueName, string value, bool ignoreOnDetect = false)
        {
            return new DebloatRegOp
            {
                Hive = hive,
                SubKey = subKey,
                ValueName = valueName,
                OpType = RegOpType.SetString,
                StringValue = value,
                IgnoreOnDetect = ignoreOnDetect
            };
        }

        public static DebloatRegOp DeleteValue(string hive, string subKey, string valueName, bool ignoreOnDetect = false)
        {
            return new DebloatRegOp
            {
                Hive = hive,
                SubKey = subKey,
                ValueName = valueName,
                OpType = RegOpType.DeleteValue,
                IgnoreOnDetect = ignoreOnDetect
            };
        }

        public static DebloatRegOp DeleteKey(string hive, string subKey, bool ignoreOnDetect = false)
        {
            return new DebloatRegOp
            {
                Hive = hive,
                SubKey = subKey,
                OpType = RegOpType.DeleteKey,
                IgnoreOnDetect = ignoreOnDetect
            };
        }
    }

    public class DebloatTweakItem : INotifyPropertyChanged
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string ShortDescription { get; set; }
        public string DetailedTooltip { get; set; }
        public DebloatCategory Category { get; set; }
        public DebloatRiskLevel RiskLevel { get; set; }
        public bool RequiresExplorerRestart { get; set; }
        public bool RequiresReboot { get; set; }
        public string CustomActionId { get; set; }

        public List<DebloatRegOp> ApplyOps { get; set; }
        public List<DebloatRegOp> UndoOps { get; set; }

        public DebloatTweakItem()
        {
            ApplyOps = new List<DebloatRegOp>();
            UndoOps = new List<DebloatRegOp>();
        }

        private bool _isSelected;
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

        private DebloatApplyState _applyState = DebloatApplyState.NotApplied;
        public DebloatApplyState ApplyState
        {
            get { return _applyState; }
            set
            {
                if (_applyState != value)
                {
                    _applyState = value;
                    OnPropertyChanged("ApplyState");
                    OnPropertyChanged("IsCurrentlyApplied");
                    OnPropertyChanged("CanQuickUndo");
                }
            }
        }

        private string _stateTooltip = "Durum taranıyor...";
        public string StateTooltip
        {
            get { return _stateTooltip; }
            set
            {
                if (_stateTooltip != value)
                {
                    _stateTooltip = value;
                    OnPropertyChanged("StateTooltip");
                }
            }
        }

        private bool _isVisible = true;
        public bool IsVisible
        {
            get { return _isVisible; }
            set
            {
                if (_isVisible != value)
                {
                    _isVisible = value;
                    OnPropertyChanged("IsVisible");
                }
            }
        }

        public bool IsCurrentlyApplied
        {
            get { return ApplyState == DebloatApplyState.Applied; }
        }

        public bool CanQuickUndo
        {
            get { return ApplyState == DebloatApplyState.Applied || ApplyState == DebloatApplyState.Partial; }
        }

        public string RiskBadgeText
        {
            get { return FormatRiskBadge(RiskLevel); }
        }

        public string QuickUndoTooltip
        {
            get { return AppLang.T("Bu ayarı tek tıkla Windows varsayılanına geri al", "Revert this tweak to Windows default in one click"); }
        }

        public string RebootHintText
        {
            get
            {
                if (RequiresReboot) return AppLang.T("↻ Yeniden başlatma gerekir", "↻ Restart required");
                if (RequiresExplorerRestart) return AppLang.T("⟳ Explorer yenilenir", "⟳ Explorer refreshes");
                return "";
            }
        }

        public bool HasRebootHint
        {
            get { return RequiresReboot || RequiresExplorerRestart; }
        }

        public static string FormatRiskBadge(DebloatRiskLevel level)
        {
            switch (level)
            {
                case DebloatRiskLevel.Recommended: return AppLang.T("✓ Önerilir", "✓ Recommended");
                case DebloatRiskLevel.Optional: return AppLang.T("◐ Tercihe Bağlı", "◐ Optional");
                case DebloatRiskLevel.Caution: return AppLang.T("⚠ Dikkatli", "⚠ Caution");
                case DebloatRiskLevel.NotRecommended: return AppLang.T("✕ Önerilmez", "✕ Not Recommended");
                default: return AppLang.T("◐ Tercihe Bağlı", "◐ Optional");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DebloatCategoryGroup : INotifyPropertyChanged
    {
        public DebloatCategory Category { get; set; }
        public string Icon { get; set; }
        public string Title { get; set; }
        public ObservableCollection<DebloatTweakItem> Items { get; set; }

        private bool _isVisible = true;
        public bool IsVisible
        {
            get { return _isVisible; }
            set
            {
                if (_isVisible != value)
                {
                    _isVisible = value;
                    OnPropertyChanged("IsVisible");
                }
            }
        }

        public string ActiveCountText
        {
            get
            {
                if (Items == null || Items.Count == 0) return "0/0";
                int done = 0;
                foreach (var item in Items)
                {
                    if (item.ApplyState == DebloatApplyState.Applied) done++;
                }
                return string.Format(AppLang.T("{0}/{1} uygulandı", "{0}/{1} applied"), done, Items.Count);
            }
        }

        public DebloatCategoryGroup()
        {
            Items = new ObservableCollection<DebloatTweakItem>();
        }

        public void RefreshSummary()
        {
            OnPropertyChanged("ActiveCountText");
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DebloatAppItem : INotifyPropertyChanged
    {
        public string Id { get; set; }
        public string FriendlyName { get; set; }
        public string Description { get; set; }
        public string CategoryName { get; set; }
        public string[] PackagePatterns { get; set; }
        public DebloatRiskLevel RiskLevel { get; set; }
        public AppRemovalMethod RemovalMethod { get; set; }
        public string WingetUninstallId { get; set; }
        public string ReinstallWingetId { get; set; }
        public string ReinstallSource { get; set; }
        public string StoreProductId { get; set; }
        public bool OnlyShowIfInstalledOrRemoved { get; set; }

        private AppInstallState _installState = AppInstallState.NotInstalled;
        public AppInstallState InstallState
        {
            get { return _installState; }
            set
            {
                if (_installState != value)
                {
                    _installState = value;
                    OnPropertyChanged("InstallState");
                    OnPropertyChanged("IsInstalled");
                    OnPropertyChanged("CanSelectForAction");
                    OnPropertyChanged("CanSelectForRemoval");
                    OnPropertyChanged("CanReinstall");
                    OnPropertyChanged("CanOpenStore");
                }
            }
        }

        private string _stateTooltip = "Durum taranıyor...";
        public string StateTooltip
        {
            get { return _stateTooltip; }
            set
            {
                if (_stateTooltip != value)
                {
                    _stateTooltip = value;
                    OnPropertyChanged("StateTooltip");
                }
            }
        }

        private bool _wasRemovedByTool;
        public bool WasRemovedByTool
        {
            get { return _wasRemovedByTool; }
            set
            {
                if (_wasRemovedByTool != value)
                {
                    _wasRemovedByTool = value;
                    OnPropertyChanged("WasRemovedByTool");
                }
            }
        }

        private bool _isSelected;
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

        private bool _isBusy;
        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                if (_isBusy != value)
                {
                    _isBusy = value;
                    OnPropertyChanged("IsBusy");
                    OnPropertyChanged("CanSelectForAction");
                    OnPropertyChanged("CanSelectForRemoval");
                    OnPropertyChanged("CanReinstall");
                }
            }
        }

        public bool IsInstalled
        {
            get { return InstallState == AppInstallState.Installed || InstallState == AppInstallState.Partial; }
        }

        public bool CanSelectForAction
        {
            get { return !IsBusy && (IsInstalled || CanReinstall); }
        }

        public bool CanSelectForRemoval
        {
            get { return IsInstalled && !IsBusy; }
        }

        public bool CanReinstall
        {
            get
            {
                if (InstallState == AppInstallState.Installed || IsBusy) return false;
                return !string.IsNullOrEmpty(ReinstallWingetId) ||
                       !string.IsNullOrEmpty(StoreProductId) ||
                       RemovalMethod == AppRemovalMethod.Appx ||
                       RemovalMethod == AppRemovalMethod.OneDriveSpecial;
            }
        }

        public bool HasStoreLink
        {
            get { return !string.IsNullOrEmpty(StoreProductId); }
        }

        public bool CanOpenStore
        {
            get { return InstallState != AppInstallState.Installed && HasStoreLink; }
        }

        public string RiskBadgeText
        {
            get { return DebloatTweakItem.FormatRiskBadge(RiskLevel); }
        }

        public string ReinstallButtonText
        {
            get { return AppLang.T("⬇ Yükle", "⬇ Install"); }
        }

        public string RemovedBadgeText
        {
            get { return AppLang.T("Kaldırıldı", "Removed"); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DebloatBackupRecord
    {
        public string BackupId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Description { get; set; }
        public string FolderPath { get; set; }
        public string RegFilePath { get; set; }
        public string MetaFilePath { get; set; }
        public int ItemCount { get; set; }

        public string FormattedDate
        {
            get { return CreatedAt.ToString("dd.MM.yyyy HH:mm:ss"); }
        }

        public string RestoreBackupButtonText
        {
            get { return AppLang.T("↺ Geri Yükle", "↺ Restore"); }
        }

        public string SummaryText
        {
            get
            {
                if (!string.IsNullOrEmpty(Description) && Description.IndexOf("ayar)", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Description;
                return string.Format(AppLang.T("{0} ({1} ayar)", "{0} ({1} tweaks)"), Description, ItemCount);
            }
        }
    }

    public class DebloatExecutionResult
    {
        public int SucceededCount { get; set; }
        public int SkippedCount { get; set; }
        public int FailedCount { get; set; }
        public bool RequiresExplorerRestart { get; set; }
        public bool RequiresReboot { get; set; }
        public bool RestorePointAttempted { get; set; }
        public bool RestorePointSucceeded { get; set; }
        public string BackupFolderPath { get; set; }
        public List<string> Warnings { get; set; }

        public DebloatExecutionResult()
        {
            Warnings = new List<string>();
        }
    }
}
