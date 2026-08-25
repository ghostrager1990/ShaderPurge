using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ShaderPurge.Services
{
    public class SteamPathFinder
    {
        public static List<string> FindSteamShaderCachePaths()
        {
            var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string? steamInstallPath = GetSteamInstallPath();
            if (!string.IsNullOrEmpty(steamInstallPath) && Directory.Exists(steamInstallPath))
            {
                // Default shadercache folder in steam install
                var defaultCache = Path.Combine(steamInstallPath, "steamapps", "shadercache");
                results.Add(defaultCache);

                // Parse libraryfolders.vdf for secondary libraries
                var libraryVdf = Path.Combine(steamInstallPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(libraryVdf))
                {
                    try
                    {
                        var content = File.ReadAllText(libraryVdf);
                        // Regex matches "path" "\s*" "..."
                        var matches = Regex.Matches(content, @"""path""\s*""([^""]+)""", RegexOptions.IgnoreCase);
                        foreach (Match match in matches)
                        {
                            if (match.Groups.Count > 1)
                            {
                                var libPath = match.Groups[1].Value.Replace(@"\\", @"\");
                                if (Directory.Exists(libPath))
                                {
                                    var customShaderCache = Path.Combine(libPath, "steamapps", "shadercache");
                                    results.Add(customShaderCache);
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Ignore parse errors
                    }
                }
            }

            // Also check standard Program Files (x86) if not already found
            var progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var defaultProgFilesSteamCache = Path.Combine(progFilesX86, "Steam", "steamapps", "shadercache");
            results.Add(defaultProgFilesSteamCache);

            return new List<string>(results);
        }

        private static string? GetSteamInstallPath()
        {
            try
            {
                // Check CurrentUser
                using var cuKey = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                var path = cuKey?.GetValue("SteamPath")?.ToString();
                if (!string.IsNullOrEmpty(path)) return path.Replace('/', '\\');

                // Check LocalMachine 32-bit / 64-bit
                using var lmKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam") ??
                                  Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam");
                path = lmKey?.GetValue("InstallPath")?.ToString();
                if (!string.IsNullOrEmpty(path)) return path.Replace('/', '\\');
            }
            catch
            {
                // Ignore registry errors
            }

            return null;
        }
    }
}
