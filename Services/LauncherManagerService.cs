using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ShaderPurge.Services
{
    public class RunningLauncherInfo
    {
        public string ProcessName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? ExecutablePath { get; set; }
        public int ProcessId { get; set; }
    }

    public class LauncherManagerService
    {
        private static readonly Dictionary<string, string> KnownLaunchers = new(StringComparer.OrdinalIgnoreCase)
        {
            { "steam", "Steam" },
            { "EpicGamesLauncher", "Epic Games Launcher" },
            { "UbisoftConnect", "Ubisoft Connect" },
            { "upc", "Ubisoft Connect" },
            { "Battle.net", "Battle.net" },
            { "Agent", "Battle.net Update Agent" },
            { "EADesktop", "EA Desktop" },
            { "Origin", "EA Origin" }
        };

        public List<RunningLauncherInfo> DetectRunningLaunchers()
        {
            var detected = new List<RunningLauncherInfo>();
            var processes = Process.GetProcesses();

            foreach (var p in processes)
            {
                try
                {
                    if (KnownLaunchers.TryGetValue(p.ProcessName, out var displayName))
                    {
                        string? exePath = null;
                        try
                        {
                            exePath = p.MainModule?.FileName;
                        }
                        catch
                        {
                            // Access denied or 32-bit/64-bit boundary
                        }

                        // Avoid duplicate display names unless different exe
                        if (!detected.Any(d => d.DisplayName == displayName))
                        {
                            detected.Add(new RunningLauncherInfo
                            {
                                ProcessName = p.ProcessName,
                                DisplayName = displayName,
                                ExecutablePath = exePath,
                                ProcessId = p.Id
                            });
                        }
                    }
                }
                catch
                {
                    // Process may have exited
                }
                finally
                {
                    p.Dispose();
                }
            }

            return detected;
        }

        public async Task<List<RunningLauncherInfo>> TerminateRunningLaunchersAsync()
        {
            var closedLaunchers = new List<RunningLauncherInfo>();
            var running = DetectRunningLaunchers();

            if (running.Count == 0)
            {
                return closedLaunchers;
            }

            await Task.Run(() =>
            {
                foreach (var launcher in running)
                {
                    try
                    {
                        var procList = Process.GetProcessesByName(launcher.ProcessName);
                        foreach (var proc in procList)
                        {
                            try
                            {
                                if (!proc.HasExited)
                                {
                                    // Try gentle close first
                                    if (proc.CloseMainWindow())
                                    {
                                        proc.WaitForExit(1000);
                                    }

                                    if (!proc.HasExited)
                                    {
                                        proc.Kill(entireProcessTree: true);
                                        proc.WaitForExit(1500);
                                    }
                                }
                            }
                            catch
                            {
                                // Ignore termination errors
                            }
                            finally
                            {
                                proc.Dispose();
                            }
                        }

                        closedLaunchers.Add(launcher);
                    }
                    catch
                    {
                        // Ignore
                    }
                }
            });

            return closedLaunchers;
        }

        public void RelaunchLaunchers(IEnumerable<RunningLauncherInfo> launchers)
        {
            foreach (var launcher in launchers)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(launcher.ExecutablePath) && File.Exists(launcher.ExecutablePath))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = launcher.ExecutablePath,
                            UseShellExecute = true
                        });
                    }
                    else
                    {
                        // Fallback: try launching by process name or protocol
                        if (launcher.ProcessName.Equals("steam", StringComparison.OrdinalIgnoreCase))
                        {
                            Process.Start(new ProcessStartInfo { FileName = "steam://open/main", UseShellExecute = true });
                        }
                        else if (launcher.ProcessName.Equals("EpicGamesLauncher", StringComparison.OrdinalIgnoreCase))
                        {
                            Process.Start(new ProcessStartInfo { FileName = "com.epicgames.launcher://", UseShellExecute = true });
                        }
                    }
                }
                catch
                {
                    // Ignore relaunch failures
                }
            }
        }
    }
}
