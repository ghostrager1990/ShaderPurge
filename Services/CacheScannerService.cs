using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ShaderPurge.Models;

namespace ShaderPurge.Services
{
    public class ScanProgressReport
    {
        public int CurrentIndex { get; set; }
        public int TotalCount { get; set; }
        public string CurrentPath { get; set; } = string.Empty;
        public ShaderCacheEntry? CurrentEntry { get; set; }
    }

    public class CacheScannerService
    {
        public class CacheTargetDefinition
        {
            public string Name { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public CacheCategory Category { get; set; }
            public string Path { get; set; } = string.Empty;
        }

        public async Task<List<ShaderCacheEntry>> ScanAllCachesAsync(
            IEnumerable<CustomCacheDirectory>? customDirectories = null,
            IProgress<ScanProgressReport>? progress = null,
            CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var targets = GetKnownCacheTargets(customDirectories);
                var results = new List<ShaderCacheEntry>();

                int total = targets.Count;
                int current = 0;

                foreach (var target in targets)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    current++;

                    var entry = ScanSingleDirectory(target);
                    results.Add(entry);

                    progress?.Report(new ScanProgressReport
                    {
                        CurrentIndex = current,
                        TotalCount = total,
                        CurrentPath = target.Path,
                        CurrentEntry = entry
                    });
                }

                return results;
            }, cancellationToken);
        }

        public ShaderCacheEntry ScanSingleDirectory(CacheTargetDefinition target)
        {
            var entry = new ShaderCacheEntry
            {
                Name = target.Name,
                Description = target.Description,
                Category = target.Category,
                Path = target.Path,
                Exists = false,
                SizeBytes = 0,
                FileCount = 0,
                LastModified = null,
                Status = "Not Found",
                IsSelected = false
            };

            try
            {
                if (!Directory.Exists(target.Path))
                {
                    return entry;
                }

                entry.Exists = true;
                var dirInfo = new DirectoryInfo(target.Path);
                long totalSize = 0;
                int fileCount = 0;
                DateTime? latestModified = null;

                var enumOptions = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    ReturnSpecialDirectories = false
                };

                foreach (var file in dirInfo.EnumerateFiles("*", enumOptions))
                {
                    try
                    {
                        fileCount++;
                        totalSize += file.Length;

                        if (!latestModified.HasValue || file.LastWriteTime > latestModified.Value)
                        {
                            latestModified = file.LastWriteTime;
                        }
                    }
                    catch
                    {
                        // Ignore individual inaccessible file errors
                    }
                }

                entry.SizeBytes = totalSize;
                entry.FileCount = fileCount;
                entry.LastModified = latestModified ?? (dirInfo.Exists ? dirInfo.LastWriteTime : null);
                entry.Status = fileCount > 0 ? "Ready to Purge" : "Empty";
                entry.IsSelected = fileCount > 0;
            }
            catch (Exception ex)
            {
                entry.Status = $"Scan Error: {ex.Message}";
            }

            return entry;
        }

        public List<CacheTargetDefinition> GetKnownCacheTargets(IEnumerable<CustomCacheDirectory>? customDirectories = null)
        {
            var list = new List<CacheTargetDefinition>();

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string tempDir = Path.GetTempPath().TrimEnd('\\');

            // --- DirectX Caches ---
            list.Add(new CacheTargetDefinition
            {
                Name = "DirectX D3DSCache",
                Description = "Universal DirectX 11/12 compiled shader pipeline cache used by Windows and modern 3D games.",
                Category = CacheCategory.DirectX,
                Path = Path.Combine(localAppData, "D3DSCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "DirectX D3DDriverCache",
                Description = "Direct3D driver-level compiled shader and state cache.",
                Category = CacheCategory.DirectX,
                Path = Path.Combine(localAppData, "D3DDriverCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Microsoft DirectX Graphics Cache",
                Description = "Windows system graphics pipeline cache for DirectX runtime.",
                Category = CacheCategory.DirectX,
                Path = Path.Combine(localAppData, "Microsoft", "DirectX Graphics Cache")
            });

            // --- NVIDIA Caches ---
            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA DXCache",
                Description = "NVIDIA GeForce driver DirectX 11 and DirectX 12 precompiled binary shader cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(localAppData, "NVIDIA", "DXCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA GLCache",
                Description = "NVIDIA OpenGL and Vulkan compiled shader binaries cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(localAppData, "NVIDIA", "GLCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA ComputeCache",
                Description = "NVIDIA CUDA and GPU compute program cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(appData, "NVIDIA", "ComputeCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA NV_Cache (LocalAppData)",
                Description = "GeForce Experience and legacy NVIDIA display driver shader cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(localAppData, "NVIDIA Corporation", "NV_Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA NV_Cache (ProgramData)",
                Description = "System-wide shared NVIDIA graphics pipeline cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(programData, "NVIDIA Corporation", "NV_Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "NVIDIA NV_Cache (Temp)",
                Description = "Temporary driver compiled binary shader cache.",
                Category = CacheCategory.Nvidia,
                Path = Path.Combine(tempDir, "NVIDIA Corporation", "NV_Cache")
            });

            // --- AMD Caches ---
            list.Add(new CacheTargetDefinition
            {
                Name = "AMD Radeon DxCache",
                Description = "AMD Adrenalin driver DirectX 11/12 compiled shader cache.",
                Category = CacheCategory.AMD,
                Path = Path.Combine(localAppData, "AMD", "DxCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "AMD Radeon GLCache",
                Description = "AMD driver OpenGL and Vulkan compiled shader pipeline cache.",
                Category = CacheCategory.AMD,
                Path = Path.Combine(localAppData, "AMD", "GLCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "AMD Radeon DxcCache",
                Description = "AMD DirectX Raytracing (DXR) and modern DXC shader compiler cache.",
                Category = CacheCategory.AMD,
                Path = Path.Combine(localAppData, "AMD", "DxcCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "AMD Radeon OglCache",
                Description = "AMD legacy OpenGL shader binary cache.",
                Category = CacheCategory.AMD,
                Path = Path.Combine(localAppData, "AMD", "OglCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "AMD Radeon DVR & ReLive Cache",
                Description = "AMD ReLive and video recording buffer cache.",
                Category = CacheCategory.AMD,
                Path = Path.Combine(localAppData, "AMD", "DVR")
            });

            // --- Intel Caches ---
            list.Add(new CacheTargetDefinition
            {
                Name = "Intel Arc & Xe Shader Cache",
                Description = "Intel Arc, Iris Xe, and Core Ultra GPU graphics shader cache.",
                Category = CacheCategory.Intel,
                Path = Path.Combine(localAppData, "Intel", "ShaderCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Intel Processor Graphics Cache",
                Description = "Intel UHD and HD Graphics compiled pipeline cache.",
                Category = CacheCategory.Intel,
                Path = Path.Combine(localAppData, "Intel Corporation", "Intel(R) Processor Graphics", "Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Intel Graphics Compiler (IGC) Cache",
                Description = "Intel Graphics Compiler bytecode and intermediate representation cache.",
                Category = CacheCategory.Intel,
                Path = Path.Combine(localAppData, "Intel", "IGC")
            });

            // --- Steam Caches (Root & Per-Game AppIDs) ---
            var steamShaderPaths = SteamPathFinder.FindSteamShaderCachePaths();
            SteamAppIdResolver.Initialize(steamShaderPaths);

            foreach (var sp in steamShaderPaths)
            {
                if (Directory.Exists(sp))
                {
                    try
                    {
                        var subDirs = Directory.GetDirectories(sp);
                        foreach (var sub in subDirs)
                        {
                            string dirName = Path.GetFileName(sub);
                            if (long.TryParse(dirName, out _))
                            {
                                string gameTitle = SteamAppIdResolver.ResolveGameTitle(dirName);
                                list.Add(new CacheTargetDefinition
                                {
                                    Name = $"Steam: {gameTitle}",
                                    Description = $"Steam Fossilize & DXVK shader pipeline cache for {gameTitle} (AppID: {dirName}).",
                                    Category = CacheCategory.Steam,
                                    Path = sub
                                });
                            }
                        }
                    }
                    catch
                    {
                    }
                }

                // Add general shadercache root
                list.Add(new CacheTargetDefinition
                {
                    Name = steamShaderPaths.Count == 1 ? "Steam Shader Pre-Caching (Root)" : $"Steam Shader Pre-Caching ({Path.GetPathRoot(sp)})",
                    Description = "Steam global pre-cached shaders and Fossilize Vulkan/DXVK translation cache repository.",
                    Category = CacheCategory.Steam,
                    Path = sp
                });
            }

            list.Add(new CacheTargetDefinition
            {
                Name = "Steam Web & UI Cache",
                Description = "Steam embedded browser and interface render cache.",
                Category = CacheCategory.Steam,
                Path = Path.Combine(localAppData, "Steam", "htmlcache")
            });

            // --- Game Engines & Launchers ---
            list.Add(new CacheTargetDefinition
            {
                Name = "Unreal Engine Derived Data Cache",
                Description = "Unreal Engine local DDC shader compiler and cooked asset cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "UnrealEngine", "Common", "DerivedDataCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Epic Games Web Cache",
                Description = "Epic Games Launcher web cache and background store cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "EpicGamesLauncher", "Saved", "webcache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Battle.net Client Cache",
                Description = "Blizzard Battle.net launcher compiled UI and update cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "Battle.net", "Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "EA Desktop App Cache",
                Description = "Electronic Arts desktop client temporary rendering cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "Electronic Arts", "EA Desktop", "Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Ubisoft Connect Cache",
                Description = "Ubisoft Connect launcher shader and web cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "Ubisoft Game Launcher", "cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Riot Client Cache",
                Description = "Riot Client (Valorant / League of Legends) local data and web cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "Riot Games", "Riot Client", "Data", "Cache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Xbox App Local Cache",
                Description = "Microsoft Store / Xbox PC gaming app local web and rendering cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(localAppData, "Packages", "Microsoft.GamingApp_8wekyb3d8bbwe", "LocalCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Discord GPU Cache",
                Description = "Discord Electron Chromium GPU shader and graphics cache.",
                Category = CacheCategory.GameEngine,
                Path = Path.Combine(appData, "discord", "GPUCache")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Vulkan Fossilize Cache (LocalAppData)",
                Description = "User-level Vulkan pipeline and Fossilize shader cache.",
                Category = CacheCategory.DirectX,
                Path = Path.Combine(localAppData, "vulkan")
            });

            list.Add(new CacheTargetDefinition
            {
                Name = "Vulkan Cache (ProgramData)",
                Description = "System-wide Vulkan runtime cache.",
                Category = CacheCategory.DirectX,
                Path = Path.Combine(programData, "Vulkan")
            });

            // --- Custom User-Added Directories ---
            if (customDirectories != null)
            {
                foreach (var custom in customDirectories.Where(c => c.IsEnabled && !string.IsNullOrWhiteSpace(c.Path)))
                {
                    list.Add(new CacheTargetDefinition
                    {
                        Name = string.IsNullOrWhiteSpace(custom.Name) ? $"Custom: {Path.GetFileName(custom.Path)}" : custom.Name,
                        Description = custom.Description,
                        Category = CacheCategory.Other,
                        Path = custom.Path
                    });
                }
            }

            return list;
        }
    }
}
