using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using ShaderPurge.Models;

namespace ShaderPurge.Services
{
    public class SettingsService
    {
        private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryValueName = "ShaderPurge";

        private static readonly string DefaultSettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShaderPurge");

        private static readonly string DefaultSettingsFilePath = Path.Combine(DefaultSettingsDirectory, "settings.json");

        private readonly string _settingsFilePath;
        private readonly string _settingsDirectory;
        private readonly bool _syncStartupRegistry;

        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public SettingsService() : this(null, syncStartupRegistry: true)
        {
        }

        public SettingsService(string? customSettingsFilePath, bool syncStartupRegistry = true)
        {
            _settingsFilePath = string.IsNullOrWhiteSpace(customSettingsFilePath)
                ? DefaultSettingsFilePath
                : customSettingsFilePath;
            _settingsDirectory = Path.GetDirectoryName(_settingsFilePath) ?? DefaultSettingsDirectory;
            _syncStartupRegistry = syncStartupRegistry;
        }

        public AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    string json = File.ReadAllText(_settingsFilePath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                    if (settings != null)
                    {
                        if (_syncStartupRegistry)
                        {
                            // Check actual registry state for start with windows
                            settings.StartWithWindows = IsStartupEnabled();
                        }
                        return settings;
                    }
                }
            }
            catch
            {
                // Fallback to defaults on error
            }

            var defaultSettings = new AppSettings();
            if (_syncStartupRegistry)
            {
                defaultSettings.StartWithWindows = IsStartupEnabled();
            }
            return defaultSettings;
        }

        public void SaveSettings(AppSettings settings)
        {
            try
            {
                if (!Directory.Exists(_settingsDirectory))
                {
                    Directory.CreateDirectory(_settingsDirectory);
                }

                string json = JsonSerializer.Serialize(settings, _jsonOptions);
                File.WriteAllText(_settingsFilePath, json);

                if (_syncStartupRegistry)
                {
                    // Update Windows Startup registry
                    SetStartupEnabled(settings.StartWithWindows);
                }
            }
            catch
            {
                // Ignore save errors gracefully
            }
        }

        public bool IsStartupEnabled()
        {
            if (QuerySchtasksExists()) return true;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, false);
                var val = key?.GetValue(AppRegistryValueName) as string;
                return !string.IsNullOrWhiteSpace(val);
            }
            catch
            {
                return false;
            }
        }

        public void SetStartupEnabled(bool enable)
        {
            if (enable)
            {
                string exePath = Environment.ProcessPath
                                 ?? Process.GetCurrentProcess().MainModule?.FileName
                                 ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ShaderPurge.exe");
                string command = $"\"{exePath}\" --minimized";

                // Prefer Task Scheduler with HIGHEST privileges so elevated startup runs silently without UAC prompt
                if (RunSchtasks($"/Create /F /SC ONLOGON /RL HIGHEST /TN \"{AppRegistryValueName}\" /TR \"{command}\""))
                {
                    RemoveRegistryEntry();
                    return;
                }

                // Fallback to HKCU Run registry key
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true);
                    key?.SetValue(AppRegistryValueName, command);
                }
                catch
                {
                    // Registry write may fail if permissions are restricted
                }
            }
            else
            {
                RunSchtasks($"/Delete /F /TN \"{AppRegistryValueName}\"");
                RemoveRegistryEntry();
            }
        }

        private static bool QuerySchtasksExists()
        {
            return RunSchtasks($"/Query /TN \"{AppRegistryValueName}\"");
        }

        private static bool RunSchtasks(string arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var process = Process.Start(startInfo);
                if (process == null) return false;

                if (!process.WaitForExit(5000))
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveRegistryEntry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true);
                if (key?.GetValue(AppRegistryValueName) != null)
                {
                    key.DeleteValue(AppRegistryValueName, false);
                }
            }
            catch
            {
                // Ignore restricted registry errors
            }
        }

        public AppSettings ResetToDefaults()
        {
            var defaultSettings = new AppSettings();
            SaveSettings(defaultSettings);
            return defaultSettings;
        }
    }
}
