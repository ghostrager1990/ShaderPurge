using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace ShaderPurge.Services
{
    public class SteamAppIdResolver
    {
        private static readonly Dictionary<string, string> AppIdToNameCache = new(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized = false;

        public static void Initialize(IEnumerable<string> steamLibraries)
        {
            if (_initialized) return;

            foreach (var lib in steamLibraries)
            {
                try
                {
                    // If lib path is direct to shadercache or steamapps, find steamapps folder
                    string steamAppsDir = lib.EndsWith("steamapps", StringComparison.OrdinalIgnoreCase)
                        ? lib
                        : (lib.EndsWith("shadercache", StringComparison.OrdinalIgnoreCase)
                            ? Path.GetDirectoryName(lib) ?? lib
                            : Path.Combine(lib, "steamapps"));

                    if (Directory.Exists(steamAppsDir))
                    {
                        var acfFiles = Directory.GetFiles(steamAppsDir, "appmanifest_*.acf");
                        foreach (var acf in acfFiles)
                        {
                            try
                            {
                                string fileName = Path.GetFileNameWithoutExtension(acf);
                                string appId = fileName.Replace("appmanifest_", "", StringComparison.OrdinalIgnoreCase);

                                string content = File.ReadAllText(acf);
                                var match = Regex.Match(content, @"""name""\s*""([^""]+)""", RegexOptions.IgnoreCase);
                                if (match.Success && match.Groups.Count > 1)
                                {
                                    string gameName = match.Groups[1].Value;
                                    AppIdToNameCache[appId] = gameName;
                                }
                            }
                            catch
                            {
                                // Ignore individual acf file parse errors
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore library errors
                }
            }

            _initialized = true;
        }

        public static string ResolveGameTitle(string appId)
        {
            if (AppIdToNameCache.TryGetValue(appId, out var name))
            {
                return name;
            }

            // Common well-known Steam AppIDs if uninstalled
            return appId switch
            {
                "1091500" => "Cyberpunk 2077",
                "271590" => "Grand Theft Auto V",
                "1245620" => "ELDEN RING",
                "730" => "Counter-Strike 2",
                "570" => "Dota 2",
                "1172470" => "Apex Legends",
                "892970" => "Valheim",
                "1086940" => "Baldur's Gate 3",
                "221100" => "DayZ",
                "252490" => "Rust",
                "359550" => "Tom Clancy's Rainbow Six Siege",
                "578080" => "PUBG: BATTLEGROUNDS",
                "1446780" => "MONSTER HUNTER RISE",
                "582010" => "Monster Hunter: World",
                "1151640" => "Horizon Zero Dawn",
                "1817070" => "Marvel's Spider-Man Remastered",
                "1888930" => "The Last of Us Part I",
                "1551360" => "Forza Horizon 5",
                "1172620" => "Sea of Thieves",
                "1938090" => "Call of Duty: Warzone",
                _ => $"Steam App {appId}"
            };
        }
    }
}
