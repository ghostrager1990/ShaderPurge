using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ShaderPurge.Models
{
    public enum CacheCategory
    {
        DirectX,
        Nvidia,
        AMD,
        Intel,
        Steam,
        GameEngine,
        Other
    }

    public partial class ShaderCacheEntry : ObservableObject
    {
        [ObservableProperty]
        private string _name = string.Empty;

        [ObservableProperty]
        private string _description = string.Empty;

        [ObservableProperty]
        private CacheCategory _category;

        [ObservableProperty]
        private string _path = string.Empty;

        [ObservableProperty]
        private long _sizeBytes;

        [ObservableProperty]
        private int _fileCount;

        [ObservableProperty]
        private DateTime? _lastModified;

        [ObservableProperty]
        private bool _isSelected = true;

        [ObservableProperty]
        private bool _exists;

        [ObservableProperty]
        private string _status = "Pending";

        [ObservableProperty]
        private bool _isBusy;

        public string SizeFormatted => FormatBytes(SizeBytes);

        public string LastModifiedFormatted => LastModified.HasValue
            ? LastModified.Value.ToString("yyyy-MM-dd HH:mm")
            : "-";

        public string CategoryName => Category switch
        {
            CacheCategory.DirectX => "DirectX",
            CacheCategory.Nvidia => "NVIDIA",
            CacheCategory.AMD => "AMD Radeon",
            CacheCategory.Intel => "Intel",
            CacheCategory.Steam => "Steam",
            CacheCategory.GameEngine => "Engine / Launcher",
            _ => "Other"
        };

        public string CategoryBadgeColor => Category switch
        {
            CacheCategory.DirectX => "#0078D4",      // Microsoft Blue
            CacheCategory.Nvidia => "#76B900",       // NVIDIA Green
            CacheCategory.AMD => "#ED1C24",          // AMD Red
            CacheCategory.Intel => "#0071C5",        // Intel Cyan/Blue
            CacheCategory.Steam => "#1A9FFF",        // Steam Blue
            CacheCategory.GameEngine => "#9B59B6",   // Purple
            _ => "#7F8C8D"
        };

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int counter = 0;
            decimal number = bytes;
            while (Math.Round(number / 1024) >= 1 && counter < suffixes.Length - 1)
            {
                number /= 1024;
                counter++;
            }
            return $"{number:n2} {suffixes[counter]}";
        }

        partial void OnSizeBytesChanged(long value)
        {
            OnPropertyChanged(nameof(SizeFormatted));
        }

        partial void OnLastModifiedChanged(DateTime? value)
        {
            OnPropertyChanged(nameof(LastModifiedFormatted));
        }
    }
}
