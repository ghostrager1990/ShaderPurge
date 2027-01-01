using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShaderPurge.Models;
using ShaderPurge.Services;
using Wpf.Ui.Appearance;

namespace ShaderPurge.ViewModels
{
    public partial class MainViewModel : ObservableObject, IDisposable
    {
        private readonly CacheScannerService _scannerService;
        private readonly CachePurgeService _purgeService;
        private readonly GpuDetectionService _gpuService;
        private readonly SettingsService _settingsService;
        private readonly LauncherManagerService _launcherManager;
        private CancellationTokenSource? _cts;

        // Smooth count-up animation timer
        private readonly DispatcherTimer _animTimer;
        private long _animCurrentTotalBytes;
        private long _animTargetTotalBytes;
        private int _animCurrentTotalFiles;
        private int _animTargetTotalFiles;
        private long _animCurrentSelectedBytes;
        private long _animTargetSelectedBytes;

        private AppSettings _settings;

        [ObservableProperty]
        private ObservableCollection<ShaderCacheEntry> _cacheEntries = new();

        [ObservableProperty]
        private ObservableCollection<ShaderCacheEntry> _filteredEntries = new();

        [ObservableProperty]
        private ObservableCollection<GpuInfo> _detectedGpus = new();

        [ObservableProperty]
        private GpuInfo? _primaryGpu;

        [ObservableProperty]
        private string _detectedGpuSummary = "Detecting GPU...";

        [ObservableProperty]
        private string _detectedGpuColor = "#60CDFF";

        [ObservableProperty]
        private string _gpuAccentColor = "#FF4655";

        [ObservableProperty]
        private string _gpuAccentSecondaryColor = "#FF7A85";

        [ObservableProperty]
        private string _totalCacheSizeFormatted = "0 B";

        [ObservableProperty]
        private int _totalFilesCount;

        [ObservableProperty]
        private string _selectedCacheSizeFormatted = "0 B";

        [ObservableProperty]
        private int _selectedFilesCount;

        [ObservableProperty]
        private int _selectedEntriesCount;

        [ObservableProperty]
        private int _totalDetectedLocations;

        [ObservableProperty]
        private int _activeLocationsCount;

        [ObservableProperty]
        private bool _isScanning;

        [ObservableProperty]
        private bool _isPurging;

        [ObservableProperty]
        private string _statusMessage = "Ready. Click 'Scan Caches' to analyze GPU shader cache targets.";

        [ObservableProperty]
        private double _progressValue;

        [ObservableProperty]
        private bool _isIndeterminateProgress;

        [ObservableProperty]
        private string _selectedFilter = "Non-Empty";

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private bool _showBanner;

        [ObservableProperty]
        private string _bannerMessage = string.Empty;

        [ObservableProperty]
        private bool _bannerIsSuccess = true;

        [ObservableProperty]
        private string _currentThemeName = "Dark";

        [ObservableProperty]
        private bool _closeLaunchersBeforePurge = true;

        [ObservableProperty]
        private bool _isSettingsViewActive;

        [ObservableProperty]
        private bool _startWithWindows;

        [ObservableProperty]
        private int _closeActionIndex; // 0 = ExitApplication, 1 = MinimizeToTray

        [ObservableProperty]
        private bool _showCloseToTrayNotice = true;

        [ObservableProperty]
        private bool _enableSizeTrigger;

        [ObservableProperty]
        private double _sizeTriggerValue = 500;

        [ObservableProperty]
        private int _sizeTriggerUnitIndex; // 0 = MB, 1 = GB

        [ObservableProperty]
        private bool _enableScheduleTrigger;

        [ObservableProperty]
        private int _scheduleIntervalIndex = 2; // 0 = Daily, 1 = Every3Days, 2 = Weekly, 3 = Monthly

        [ObservableProperty]
        private string _scheduleTimeString = "03:00";

        [ObservableProperty]
        private bool _notifyOnAutoPurge = true;

        [ObservableProperty]
        private bool _safePurgeLaunchers = true;

        [ObservableProperty]
        private bool _minimizeToTrayOnClose = false;

        [ObservableProperty]
        private bool _hasClosedLaunchersToRestore;

        [ObservableProperty]
        private List<RunningLauncherInfo> _lastClosedLaunchers = new();

        public bool IsBusy => IsScanning || IsPurging;
        public AutomationService Automation => _automationService;
        private readonly AutomationService _automationService;

        public string AppVersionShort { get; } = GetAppVersionString(includePatch: false);
        public string AppVersionFull { get; } = GetAppVersionString(includePatch: true);
        public string AppAboutSubtitle => $"ShaderPurge {AppVersionFull} — High-Performance DirectX, GPU & Steam Pipeline Cache Purge Engine";
        public string AppFooterText => $"ShaderPurge {AppVersionFull} • Developed by Stanorius © 2026";

        private static string GetAppVersionString(bool includePatch)
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return "v1.0";
            return includePatch ? $"v{v.Major}.{v.Minor}.{v.Build}" : $"v{v.Major}.{v.Minor}";
        }

        public MainViewModel()
        {
            _scannerService = new CacheScannerService();
            _purgeService = new CachePurgeService();
            _gpuService = new GpuDetectionService();
            _settingsService = new SettingsService();
            _launcherManager = new LauncherManagerService();
            _automationService = new AutomationService(_scannerService, _purgeService, _launcherManager, _settingsService);

            _settings = _settingsService.LoadSettings();
            LoadSettingsIntoViewModel();

            // Setup smooth count-up animation timer (60 FPS interpolation over ~350ms)
            _animTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _animTimer.Tick += AnimTimer_Tick;

            ApplyLoadedTheme();
            InitializeGpu();

            if (_settings.AutoScanOnStartup)
            {
                _ = ScanCachesAsync();
            }
        }

        private void LoadSettingsIntoViewModel()
        {
            CloseLaunchersBeforePurge = _settings.CloseLaunchersBeforePurge;
            SafePurgeLaunchers = _settings.SafePurgeLaunchers;
            StartWithWindows = _settings.StartWithWindows;
            CloseActionIndex = _settings.CloseAction == WindowCloseAction.MinimizeToTray ? 1 : 0;
            MinimizeToTrayOnClose = _settings.MinimizeToTrayOnClose;
            ShowCloseToTrayNotice = _settings.ShowCloseToTrayNotice;
            EnableSizeTrigger = _settings.EnableSizeTrigger;
            SizeTriggerValue = _settings.SizeTriggerValue;
            SizeTriggerUnitIndex = _settings.SizeTriggerUnit == SizeUnit.GB ? 1 : 0;
            EnableScheduleTrigger = _settings.EnableScheduleTrigger;
            ScheduleIntervalIndex = (int)_settings.ScheduleInterval;
            ScheduleTimeString = $"{_settings.ScheduleTime.Hours:D2}:{_settings.ScheduleTime.Minutes:D2}";
            NotifyOnAutoPurge = _settings.NotifyOnAutoPurge;
            CurrentThemeName = _settings.Theme;
        }

        public void PersistCurrentSettings()
        {
            _settings.StartWithWindows = StartWithWindows;
            _settings.CloseAction = CloseActionIndex == 1 ? WindowCloseAction.MinimizeToTray : WindowCloseAction.ExitApplication;
            _settings.MinimizeToTrayOnClose = CloseActionIndex == 1;
            _settings.ShowCloseToTrayNotice = ShowCloseToTrayNotice;
            _settings.EnableSizeTrigger = EnableSizeTrigger;
            _settings.SizeTriggerValue = SizeTriggerValue;
            _settings.SizeTriggerUnit = SizeTriggerUnitIndex == 1 ? SizeUnit.GB : SizeUnit.MB;
            _settings.EnableScheduleTrigger = EnableScheduleTrigger;
            _settings.ScheduleInterval = (PurgeScheduleInterval)Math.Clamp(ScheduleIntervalIndex, 0, 3);
            
            if (TimeSpan.TryParse(ScheduleTimeString, out var parsedTime))
            {
                _settings.ScheduleTime = parsedTime;
            }

            _settings.NotifyOnAutoPurge = NotifyOnAutoPurge;
            _settings.SafePurgeLaunchers = SafePurgeLaunchers;
            _settings.CloseLaunchersBeforePurge = SafePurgeLaunchers;
            _settings.Theme = CurrentThemeName;

            _settingsService.SaveSettings(_settings);
        }

        [ObservableProperty]
        private bool _showThirdPartyLicenses;

        [RelayCommand]
        public void ToggleThirdPartyLicenses()
        {
            ShowThirdPartyLicenses = !ShowThirdPartyLicenses;
        }

        [RelayCommand]
        public void ToggleSettingsView()
        {
            IsSettingsViewActive = !IsSettingsViewActive;
            if (!IsSettingsViewActive)
            {
                PersistCurrentSettings();
            }
        }

        [RelayCommand]
        public void ResetSettingsToDefault()
        {
            _settings = _settingsService.ResetToDefaults();
            LoadSettingsIntoViewModel();
            ShowNotificationBanner("Settings have been restored to defaults.", true);
        }

        private void ApplyLoadedTheme()
        {
            try
            {
                var theme = CurrentThemeName switch
                {
                    "Light" => ApplicationTheme.Light,
                    "HighContrast" => ApplicationTheme.HighContrast,
                    _ => ApplicationTheme.Dark
                };
                ApplicationThemeManager.Apply(theme);
            }
            catch
            {
                // Fallback
            }
        }

        [RelayCommand]
        public void ToggleTheme()
        {
            var nextTheme = CurrentThemeName switch
            {
                "Dark" => ApplicationTheme.Light,
                "Light" => ApplicationTheme.Dark,
                _ => ApplicationTheme.Dark
            };

            CurrentThemeName = nextTheme.ToString();
            _settings.Theme = CurrentThemeName;
            _settingsService.SaveSettings(_settings);

            UpdateGpuColorsForTheme();

            try
            {
                ApplicationThemeManager.Apply(nextTheme);
            }
            catch
            {
            }
        }

        private void InitializeGpu()
        {
            try
            {
                var gpus = _gpuService.DetectGpus();
                DetectedGpus.Clear();
                foreach (var gpu in gpus)
                {
                    DetectedGpus.Add(gpu);
                }

                PrimaryGpu = gpus.FirstOrDefault();
                if (PrimaryGpu != null)
                {
                    DetectedGpuSummary = string.IsNullOrEmpty(PrimaryGpu.RamFormatted)
                        ? PrimaryGpu.Name
                        : $"{PrimaryGpu.Name} ({PrimaryGpu.RamFormatted})";
                }
                UpdateGpuColorsForTheme();
            }
            catch
            {
                DetectedGpuSummary = "DirectX Graphics System";
                UpdateGpuColorsForTheme();
            }
        }

        private void UpdateGpuColorsForTheme()
        {
            string vendor = PrimaryGpu?.Vendor ?? "Generic";
            bool isLight = CurrentThemeName.Equals("Light", StringComparison.OrdinalIgnoreCase);

            if (isLight)
            {
                GpuAccentColor = vendor switch
                {
                    "AMD" => "#C9182B",       // Deep High-Contrast Radeon Crimson
                    "NVIDIA" => "#3D7800",    // Deep Forest GeForce Green
                    "Intel" => "#005A9E",     // Deep Arc Blue
                    _ => "#0078D4"            // Deep Fluent Blue
                };
                GpuAccentSecondaryColor = vendor switch
                {
                    "AMD" => "#E02438",
                    "NVIDIA" => "#4C9100",
                    "Intel" => "#0071C5",
                    _ => "#1A9FFF"
                };
            }
            else
            {
                GpuAccentColor = vendor switch
                {
                    "AMD" => "#FF4655",
                    "NVIDIA" => "#76B900",
                    "Intel" => "#0071C5",
                    _ => "#60CDFF"
                };
                GpuAccentSecondaryColor = vendor switch
                {
                    "AMD" => "#FF7A85",
                    "NVIDIA" => "#A6F01A",
                    "Intel" => "#40B4FF",
                    _ => "#99E5FF"
                };
            }

            DetectedGpuColor = GpuAccentColor;
        }

        [RelayCommand]
        public async Task ScanCachesAsync()
        {
            if (IsBusy) return;

            IsScanning = true;
            OnPropertyChanged(nameof(IsBusy));
            StatusMessage = "Scanning GPU, DirectX, Steam, and game shader cache locations...";
            ProgressValue = 0;
            IsIndeterminateProgress = false;
            ShowBanner = false;

            _cts?.Cancel();
            _cts = new CancellationTokenSource();

            var progress = new Progress<ScanProgressReport>(report =>
            {
                if (report.TotalCount > 0)
                {
                    ProgressValue = ((double)report.CurrentIndex / report.TotalCount) * 100.0;
                }
                StatusMessage = $"Scanning ({report.CurrentIndex}/{report.TotalCount}): {Path.GetFileName(report.CurrentPath)}";
            });

            try
            {
                var results = await _scannerService.ScanAllCachesAsync(_settings.CustomDirectories, progress, _cts.Token);

                foreach (var item in CacheEntries)
                {
                    item.PropertyChanged -= Entry_PropertyChanged;
                }

                CacheEntries.Clear();
                foreach (var item in results)
                {
                    item.PropertyChanged += Entry_PropertyChanged;
                    CacheEntries.Add(item);
                }

                UpdateTotals(animate: true);
                ApplyFilter(SelectedFilter);

                StatusMessage = $"Scan completed: {ActiveLocationsCount} active cache locations found ({ShaderCacheEntry.FormatBytes(_animTargetTotalBytes)}).";
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Scan cancelled.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Scan error: {ex.Message}";
            }
            finally
            {
                IsScanning = false;
                OnPropertyChanged(nameof(IsBusy));
                ProgressValue = 100;
            }
        }

        [RelayCommand]
        public async Task PurgeSelectedAsync()
        {
            if (IsBusy) return;

            var selected = CacheEntries.Where(e => e.IsSelected && e.Exists && e.SizeBytes > 0).ToList();
            if (selected.Count == 0)
            {
                ShowNotificationBanner("No non-empty cache targets are selected for purging.", false);
                return;
            }

            IsPurging = true;
            OnPropertyChanged(nameof(IsBusy));
            ProgressValue = 0;
            IsIndeterminateProgress = false;
            ShowBanner = false;
            HasClosedLaunchersToRestore = false;

            _cts?.Cancel();
            _cts = new CancellationTokenSource();

            // Safe Launcher Closing Step
            if (CloseLaunchersBeforePurge)
            {
                StatusMessage = "Checking and closing running game launchers to prevent file locks...";
                try
                {
                    var closed = await _launcherManager.TerminateRunningLaunchersAsync();
                    if (closed.Count > 0)
                    {
                        LastClosedLaunchers = closed;
                        HasClosedLaunchersToRestore = true;
                        await Task.Delay(400); // Give filesystem handles a moment to unlock
                    }
                }
                catch
                {
                    // Continue with purge
                }
            }

            StatusMessage = $"Purging {selected.Count} selected cache locations...";

            var progress = new Progress<PurgeProgressReport>(report =>
            {
                if (report.TotalEntries > 0)
                {
                    ProgressValue = ((double)report.ProcessedEntries / report.TotalEntries) * 100.0;
                }
                StatusMessage = $"Purging {report.CurrentEntryName}... ({report.FilesDeleted:N0} deleted, {report.FilesLocked} locked)";
            });

            try
            {
                var summary = await _purgeService.PurgeEntriesAsync(selected, progress, _cts.Token);

                UpdateTotals(animate: true);
                ApplyFilter(SelectedFilter);

                string message = $"Successfully purged {summary.TotalDeletedFiles:N0} files and reclaimed {summary.BytesFreedFormatted}!";
                if (summary.TotalLockedFiles > 0)
                {
                    message += $" ({summary.TotalLockedFiles} files currently locked were skipped safely).";
                }

                if (HasClosedLaunchersToRestore && LastClosedLaunchers.Count > 0)
                {
                    message += $" [Closed {string.Join(", ", LastClosedLaunchers.Select(l => l.DisplayName))}]";
                }

                StatusMessage = message;
                ShowNotificationBanner(message, true);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Purge cancelled.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Purge error: {ex.Message}";
                ShowNotificationBanner($"Error during purge: {ex.Message}", false);
            }
            finally
            {
                IsPurging = false;
                OnPropertyChanged(nameof(IsBusy));
                ProgressValue = 100;
            }
        }

        [RelayCommand]
        public void RelaunchClosedApps()
        {
            if (LastClosedLaunchers.Count > 0)
            {
                _launcherManager.RelaunchLaunchers(LastClosedLaunchers);
                ShowNotificationBanner($"Relaunched {LastClosedLaunchers.Count} game launcher(s).", true);
                HasClosedLaunchersToRestore = false;
            }
        }

        [RelayCommand]
        public void AddCustomDirectory(string? folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return;

            string normalized = Path.GetFullPath(folderPath).TrimEnd('\\');
            if (_settings.CustomDirectories.Any(c => c.Path.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
            {
                ShowNotificationBanner($"Directory '{Path.GetFileName(normalized)}' is already in the list.", false);
                return;
            }

            var custom = new CustomCacheDirectory
            {
                Path = normalized,
                Name = $"Custom: {Path.GetFileName(normalized)}",
                Description = "User-added custom game or shader cache folder.",
                IsEnabled = true
            };

            _settings.CustomDirectories.Add(custom);
            _settingsService.SaveSettings(_settings);

            // Rescan
            _ = ScanCachesAsync();
            ShowNotificationBanner($"Added custom cache location: {Path.GetFileName(normalized)}", true);
        }

        [RelayCommand]
        public void SelectAll()
        {
            foreach (var entry in FilteredEntries)
            {
                if (entry.Exists)
                {
                    entry.IsSelected = true;
                }
            }
            UpdateTotals(animate: true);
        }

        [RelayCommand]
        public void DeselectAll()
        {
            foreach (var entry in FilteredEntries)
            {
                if (entry.Exists)
                {
                    entry.IsSelected = false;
                }
            }
            UpdateTotals(animate: true);
        }

        [RelayCommand]
        public void SelectNonEmptyOnly()
        {
            foreach (var entry in CacheEntries)
            {
                entry.IsSelected = entry.Exists && entry.SizeBytes > 0;
            }
            UpdateTotals(animate: true);
        }

        [RelayCommand]
        public void OpenFolder(ShaderCacheEntry? entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Path)) return;

            try
            {
                if (!Directory.Exists(entry.Path))
                {
                    var parent = Directory.GetParent(entry.Path);
                    if (parent != null && parent.Exists)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = parent.FullName,
                            UseShellExecute = true
                        });
                        return;
                    }
                    Directory.CreateDirectory(entry.Path);
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = entry.Path,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ShowNotificationBanner($"Failed to open directory: {ex.Message}", false);
            }
        }

        [RelayCommand]
        public void DismissBanner()
        {
            ShowBanner = false;
        }

        [RelayCommand]
        public void ApplyFilter(string filter)
        {
            SelectedFilter = filter;
            FilterList();
        }

        partial void OnSearchTextChanged(string value)
        {
            FilterList();
        }

        partial void OnSelectedFilterChanged(string value)
        {
            FilterList();
        }

        partial void OnCloseLaunchersBeforePurgeChanged(bool value)
        {
            _settings.CloseLaunchersBeforePurge = value;
            _settingsService.SaveSettings(_settings);
        }

        partial void OnMinimizeToTrayOnCloseChanged(bool value)
        {
            _settings.MinimizeToTrayOnClose = value;
            _settingsService.SaveSettings(_settings);
        }

        private void FilterList()
        {
            var query = CacheEntries.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SelectedFilter) && SelectedFilter != "All")
            {
                query = SelectedFilter switch
                {
                    "DirectX" => query.Where(e => e.Category == CacheCategory.DirectX),
                    "NVIDIA" => query.Where(e => e.Category == CacheCategory.Nvidia),
                    "AMD" => query.Where(e => e.Category == CacheCategory.AMD),
                    "Intel" => query.Where(e => e.Category == CacheCategory.Intel),
                    "Steam" => query.Where(e => e.Category == CacheCategory.Steam),
                    "Engines" => query.Where(e => e.Category == CacheCategory.GameEngine),
                    "Custom" => query.Where(e => e.Category == CacheCategory.Other),
                    "Non-Empty" => query.Where(e => e.Exists && e.SizeBytes > 0),
                    _ => query
                };
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var st = SearchText.Trim().ToLowerInvariant();
                query = query.Where(e =>
                    e.Name.ToLowerInvariant().Contains(st) ||
                    e.Path.ToLowerInvariant().Contains(st) ||
                    e.CategoryName.ToLowerInvariant().Contains(st) ||
                    e.Description.ToLowerInvariant().Contains(st));
            }

            FilteredEntries.Clear();
            foreach (var item in query)
            {
                FilteredEntries.Add(item);
            }
        }

        private void Entry_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ShaderCacheEntry.IsSelected) ||
                e.PropertyName == nameof(ShaderCacheEntry.SizeBytes) ||
                e.PropertyName == nameof(ShaderCacheEntry.FileCount))
            {
                UpdateTotals(animate: true);
            }
        }

        private void UpdateTotals(bool animate = false)
        {
            long totalBytes = AutomationService.ComputeDeduplicatedTotalBytes(CacheEntries);
            long selectedBytes = AutomationService.ComputeDeduplicatedTotalBytes(CacheEntries.Where(e => e.IsSelected));
            int totalFiles = 0;
            int selectedFiles = 0;
            int selectedCount = 0;
            int activeLocations = 0;

            foreach (var entry in CacheEntries)
            {
                if (entry.Exists)
                {
                    totalFiles += entry.FileCount;

                    if (entry.SizeBytes > 0 || entry.FileCount > 0)
                    {
                        activeLocations++;
                    }

                    if (entry.IsSelected)
                    {
                        selectedFiles += entry.FileCount;
                        selectedCount++;
                    }
                }
            }

            SelectedFilesCount = selectedFiles;
            SelectedEntriesCount = selectedCount;
            TotalDetectedLocations = CacheEntries.Count;
            ActiveLocationsCount = activeLocations;

            if (animate)
            {
                _animTargetTotalBytes = totalBytes;
                _animTargetTotalFiles = totalFiles;
                _animTargetSelectedBytes = selectedBytes;
                if (!_animTimer.IsEnabled)
                {
                    _animTimer.Start();
                }
            }
            else
            {
                _animCurrentTotalBytes = totalBytes;
                _animCurrentTotalFiles = totalFiles;
                _animCurrentSelectedBytes = selectedBytes;
                TotalCacheSizeFormatted = ShaderCacheEntry.FormatBytes(totalBytes);
                TotalFilesCount = totalFiles;
                SelectedCacheSizeFormatted = ShaderCacheEntry.FormatBytes(selectedBytes);
            }
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            bool doneBytes = StepInterpolation(ref _animCurrentTotalBytes, _animTargetTotalBytes, 0.2);
            bool doneFiles = StepInterpolation(ref _animCurrentTotalFiles, _animTargetTotalFiles, 0.2);
            bool doneSel = StepInterpolation(ref _animCurrentSelectedBytes, _animTargetSelectedBytes, 0.2);

            TotalCacheSizeFormatted = ShaderCacheEntry.FormatBytes(_animCurrentTotalBytes);
            TotalFilesCount = _animCurrentTotalFiles;
            SelectedCacheSizeFormatted = ShaderCacheEntry.FormatBytes(_animCurrentSelectedBytes);

            if (doneBytes && doneFiles && doneSel)
            {
                _animTimer.Stop();
            }
        }

        private static bool StepInterpolation(ref long current, long target, double factor)
        {
            if (current == target) return true;
            long diff = target - current;
            long step = (long)Math.Ceiling(Math.Abs(diff) * factor);
            if (step < 1) step = 1;

            if (diff > 0)
            {
                current = Math.Min(current + step, target);
            }
            else
            {
                current = Math.Max(current - step, target);
            }
            return current == target;
        }

        private static bool StepInterpolation(ref int current, int target, double factor)
        {
            if (current == target) return true;
            int diff = target - current;
            int step = (int)Math.Ceiling(Math.Abs(diff) * factor);
            if (step < 1) step = 1;

            if (diff > 0)
            {
                current = Math.Min(current + step, target);
            }
            else
            {
                current = Math.Max(current - step, target);
            }
            return current == target;
        }

        private void ShowNotificationBanner(string message, bool isSuccess)
        {
            BannerMessage = message;
            BannerIsSuccess = isSuccess;
            ShowBanner = true;
        }

        public void Dispose()
        {
            try
            {
                _automationService.Dispose();
                _animTimer.Stop();
                _animTimer.Tick -= AnimTimer_Tick;
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = null;
            }
            catch
            {
            }
        }
    }
}
