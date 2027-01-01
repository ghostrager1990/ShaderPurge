using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using ShaderPurge.Models;

namespace ShaderPurge.Services
{
    public class AutomationService : IDisposable
    {
        private readonly CacheScannerService _scannerService;
        private readonly CachePurgeService _purgeService;
        private readonly LauncherManagerService _launcherManager;
        private readonly SettingsService _settingsService;
        private readonly DispatcherTimer _timer;
        private bool _isEvaluating;

        public event Action<string, string>? NotificationRequested;

        public AutomationService(
            CacheScannerService scannerService,
            CachePurgeService purgeService,
            LauncherManagerService launcherManager,
            SettingsService settingsService)
        {
            _scannerService = scannerService;
            _purgeService = purgeService;
            _launcherManager = launcherManager;
            _settingsService = settingsService;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(15)
            };
            _timer.Tick += async (s, e) => await EvaluateAutomationTriggersAsync();
            _timer.Start();
        }

        public async Task EvaluateAutomationTriggersAsync()
        {
            if (_isEvaluating) return;
            _isEvaluating = true;

            try
            {
                var settings = _settingsService.LoadSettings();

                // 1. Storage Size Trigger
                if (settings.EnableSizeTrigger)
                {
                    double thresholdBytes = settings.SizeTriggerUnit == SizeUnit.GB
                        ? settings.SizeTriggerValue * 1024.0 * 1024.0 * 1024.0
                        : settings.SizeTriggerValue * 1024.0 * 1024.0;

                    var entries = await _scannerService.ScanAllCachesAsync(settings.CustomDirectories);
                    long totalBytes = ComputeDeduplicatedTotalBytes(entries);

                    if (totalBytes >= thresholdBytes && totalBytes > 0)
                    {
                        await ExecuteSilentPurgeAsync(
                            settings,
                            $"Storage threshold reached ({FormatBytes(totalBytes)} >= {settings.SizeTriggerValue} {settings.SizeTriggerUnit})",
                            entries);
                        return;
                    }
                }

                // 2. Schedule Trigger
                if (settings.EnableScheduleTrigger)
                {
                    DateTime now = DateTime.Now;
                    bool isDue = false;

                    if (!settings.LastAutoPurgeTimestamp.HasValue)
                    {
                        isDue = now.TimeOfDay >= settings.ScheduleTime;
                    }
                    else
                    {
                        TimeSpan elapsed = now - settings.LastAutoPurgeTimestamp.Value;
                        double daysRequired = settings.ScheduleInterval switch
                        {
                            PurgeScheduleInterval.Daily => 1.0,
                            PurgeScheduleInterval.Every3Days => 3.0,
                            PurgeScheduleInterval.Weekly => 7.0,
                            PurgeScheduleInterval.Monthly => 30.0,
                            _ => 7.0
                        };

                        if (elapsed.TotalDays >= daysRequired && now.TimeOfDay >= settings.ScheduleTime)
                        {
                            isDue = true;
                        }
                    }

                    if (isDue)
                    {
                        await ExecuteSilentPurgeAsync(settings, $"Scheduled {settings.ScheduleInterval} Auto-Purge completed");
                        settings.LastAutoPurgeTimestamp = now;
                        _settingsService.SaveSettings(settings);
                    }
                }
            }
            catch
            {
                // Background automation must not crash app
            }
            finally
            {
                _isEvaluating = false;
            }
        }

        /// <summary>
        /// Sums cache sizes without double-counting parent directories whose child folders
        /// are already represented as separate entries (e.g. Steam shadercache root + per-game AppIDs).
        /// </summary>
        public static long ComputeDeduplicatedTotalBytes(IEnumerable<ShaderCacheEntry> entries)
        {
            var existing = entries.Where(e => e.Exists && e.SizeBytes > 0 && !string.IsNullOrWhiteSpace(e.Path)).ToList();
            var normalizedPaths = existing
                .Select(e => NormalizePath(e.Path))
                .ToList();

            long total = 0;
            for (int i = 0; i < existing.Count; i++)
            {
                string currentPath = normalizedPaths[i];
                bool hasChildEntry = false;

                for (int j = 0; j < normalizedPaths.Count; j++)
                {
                    if (i == j) continue;
                    string candidate = normalizedPaths[j];
                    if (candidate.StartsWith(currentPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        hasChildEntry = true;
                        break;
                    }
                }

                if (!hasChildEntry)
                {
                    total += existing[i].SizeBytes;
                }
            }

            return total;
        }

        private static string NormalizePath(string path)
        {
            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }

        private async Task ExecuteSilentPurgeAsync(
            AppSettings settings,
            string triggerReason,
            List<ShaderCacheEntry>? prescannedEntries = null)
        {
            if (settings.SafePurgeLaunchers)
            {
                await _launcherManager.TerminateRunningLaunchersAsync();
            }

            var entries = prescannedEntries ?? await _scannerService.ScanAllCachesAsync(settings.CustomDirectories);
            var targets = entries.Where(e => e.Exists && e.SizeBytes > 0).ToList();

            if (targets.Count > 0)
            {
                var result = await _purgeService.PurgeEntriesAsync(targets);

                if (settings.NotifyOnAutoPurge)
                {
                    string message = $"{triggerReason}. Reclaimed {result.BytesFreedFormatted} across {result.TotalDeletedFiles} files.";
                    NotificationRequested?.Invoke("ShaderPurge Auto-Purge", message);
                }
            }
        }

        private static string FormatBytes(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            double dbl = bytes;
            while (dbl >= 1024 && i < suffixes.Length - 1)
            {
                dbl /= 1024;
                i++;
            }
            return $"{dbl:0.##} {suffixes[i]}";
        }

        public void Dispose()
        {
            _timer.Stop();
        }
    }
}
