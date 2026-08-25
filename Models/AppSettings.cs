using System;
using System.Collections.Generic;

namespace ShaderPurge.Models
{
    public enum WindowCloseAction
    {
        ExitApplication,
        MinimizeToTray
    }

    public enum SizeUnit
    {
        MB,
        GB
    }

    public enum PurgeScheduleInterval
    {
        Daily,
        Every3Days,
        Weekly,
        Monthly
    }

    public class CustomCacheDirectory
    {
        public string Path { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = "User-added custom game or engine shader directory.";
        public bool IsEnabled { get; set; } = true;
    }

    public class AppSettings
    {
        public string Theme { get; set; } = "Dark";
        public bool StartWithWindows { get; set; } = false;
        public WindowCloseAction CloseAction { get; set; } = WindowCloseAction.ExitApplication;
        public bool ShowCloseToTrayNotice { get; set; } = true;
        public bool EnableSizeTrigger { get; set; } = false;
        public double SizeTriggerValue { get; set; } = 500;
        public SizeUnit SizeTriggerUnit { get; set; } = SizeUnit.MB;
        public bool EnableScheduleTrigger { get; set; } = false;
        public PurgeScheduleInterval ScheduleInterval { get; set; } = PurgeScheduleInterval.Weekly;
        public TimeSpan ScheduleTime { get; set; } = new TimeSpan(3, 0, 0); // 03:00 AM
        public bool NotifyOnAutoPurge { get; set; } = true;
        public bool SafePurgeLaunchers { get; set; } = true;
        public bool AutoScanOnStartup { get; set; } = true;
        public DateTime? LastAutoPurgeTimestamp { get; set; }
        public List<CustomCacheDirectory> CustomDirectories { get; set; } = new();

        // Backward compatibility helpers
        public bool CloseLaunchersBeforePurge
        {
            get => SafePurgeLaunchers;
            set => SafePurgeLaunchers = value;
        }

        public bool MinimizeToTrayOnClose
        {
            get => CloseAction == WindowCloseAction.MinimizeToTray;
            set => CloseAction = value ? WindowCloseAction.MinimizeToTray : WindowCloseAction.ExitApplication;
        }
    }
}
