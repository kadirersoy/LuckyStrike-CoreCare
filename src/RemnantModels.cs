using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace LuckyStrikeCleanUp
{
    public enum RemnantCategory
    {
        Folder,
        Cache,
        Document,
        Registry
    }

    public class RemnantItem : INotifyPropertyChanged
    {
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

        public string Name { get; set; }
        public string FullPath { get; set; }
        public RemnantCategory Category { get; set; }
        public string SourceLocation { get; set; }
        public long SizeBytes { get; set; }
        public DateTime LastModified { get; set; }
        public bool HasSaveWarning { get; set; }
        public string Reason { get; set; }

        // Registry deletion metadata
        public string RegistryHiveName { get; set; } // HKCU, HKLM64, HKLM32
        public string RegistrySubKeyPath { get; set; }

        public string CategoryText
        {
            get
            {
                switch (Category)
                {
                    case RemnantCategory.Cache: return "Cache";
                    case RemnantCategory.Document: return AppLang.T("Belge", "Document");
                    case RemnantCategory.Registry: return "Registry";
                    default: return AppLang.T("Klasör", "Folder");
                }
            }
        }

        public string SizeFormatted
        {
            get
            {
                if (Category == RemnantCategory.Registry)
                    return AppLang.T("Reg Anahtarı", "Reg Key");
                if (SizeBytes <= 0)
                    return AppLang.T("0 B (Boş)", "0 B (Empty)");
                return CleanUpEngine.FormatBytes(SizeBytes);
            }
        }

        public string LastModifiedFormatted
        {
            get
            {
                if (LastModified == DateTime.MinValue)
                    return "-";
                return LastModified.ToString("dd.MM.yyyy HH:mm");
            }
        }

        public string WarningText
        {
            get
            {
                return HasSaveWarning ? AppLang.T("⚠️ Save / Ayar İçerebilir", "⚠️ May Contain Saves / Settings") : "";
            }
        }

        public string OpenFolderTooltip
        {
            get { return AppLang.T("Klasörü Explorer'da aç", "Open folder in Explorer"); }
        }

        public string IgnoreItemTooltip
        {
            get { return AppLang.T("Bu öğeyi Hariç Tutulanlara ekle (sonraki taramalarda gösterme)", "Add this item to Ignore List (hide from future scans)"); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public class SystemInventory
    {
        public HashSet<string> NormalizedNames { get; private set; }
        public HashSet<string> SignificantTokens { get; private set; }
        public HashSet<string> ActivePaths { get; private set; }
        public Dictionary<string, HashSet<string>> SteamLibrariesActiveDirs { get; private set; }

        public int InstalledProgramCount { get; set; }
        public int SteamGameCount { get; set; }
        public int EpicGameCount { get; set; }
        public int PortableAndShortcutCount { get; set; }

        public SystemInventory()
        {
            NormalizedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SignificantTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ActivePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SteamLibrariesActiveDirs = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public class RemnantIgnoreEntry : INotifyPropertyChanged
    {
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

        public string Name { get; set; }
        public string FullPath { get; set; }
        public RemnantCategory Category { get; set; }
        public string SourceLocation { get; set; }
        public DateTime AddedAt { get; set; }

        public string CategoryText
        {
            get
            {
                switch (Category)
                {
                    case RemnantCategory.Cache: return "Cache";
                    case RemnantCategory.Document: return AppLang.T("Belge", "Document");
                    case RemnantCategory.Registry: return "Registry";
                    default: return AppLang.T("Klasör", "Folder");
                }
            }
        }

        public string AddedAtFormatted
        {
            get
            {
                if (AddedAt == DateTime.MinValue) return "-";
                return AddedAt.ToString("dd.MM.yyyy HH:mm");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public class RemnantScanResult
    {
        public SystemInventory Inventory { get; set; }
        public List<RemnantItem> Items { get; set; }
        public TimeSpan Elapsed { get; set; }
        public long TotalSizeBytes { get; set; }
        public int IgnoredSkippedCount { get; set; }

        public RemnantScanResult()
        {
            Items = new List<RemnantItem>();
        }
    }

    public class RemnantCleanResult
    {
        public int DeletedFolderCount { get; set; }
        public int DeletedRegistryCount { get; set; }
        public int SkippedOrFailedCount { get; set; }
        public long FreedBytes { get; set; }
        public bool UsedRecycleBin { get; set; }
        public string RegistryBackupFolder { get; set; }
        public HashSet<RemnantItem> SucceededItems { get; private set; }

        public RemnantCleanResult()
        {
            SucceededItems = new HashSet<RemnantItem>();
        }
    }
}
