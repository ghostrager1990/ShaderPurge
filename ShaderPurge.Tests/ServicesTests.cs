using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ShaderPurge.Models;
using ShaderPurge.Services;

namespace ShaderPurge.Tests
{
    [TestClass]
    public class ServicesTests
    {
        [TestMethod]
        public void Test_FormatBytes()
        {
            Assert.AreEqual("0 B", ShaderCacheEntry.FormatBytes(0));
            Assert.AreEqual("500.00 B", ShaderCacheEntry.FormatBytes(500));
            Assert.AreEqual("1.00 KB", ShaderCacheEntry.FormatBytes(1024));
            Assert.AreEqual("1.50 MB", ShaderCacheEntry.FormatBytes((long)(1.5 * 1024 * 1024)));
            Assert.AreEqual("2.50 GB", ShaderCacheEntry.FormatBytes((long)(2.5 * 1024 * 1024 * 1024)));
        }

        [TestMethod]
        public void Test_GpuDetection_64BitVram()
        {
            var service = new GpuDetectionService();
            var gpus = service.DetectGpus();

            Assert.IsNotNull(gpus);
            Assert.IsTrue(gpus.Count > 0);

            var primary = gpus[0];
            Assert.IsFalse(string.IsNullOrWhiteSpace(primary.Name));
            Assert.IsFalse(string.IsNullOrWhiteSpace(primary.Vendor));

            // Verify VRAM formatting logic & colors
            var testGpuAmd = new GpuInfo
            {
                Name = "AMD Radeon RX 9060 XT",
                Vendor = "AMD",
                AdapterRam = 17095983104 // ~16GB
            };
            Assert.AreEqual("16 GB VRAM", testGpuAmd.RamFormatted);
            Assert.AreEqual("#FF4655", testGpuAmd.VendorColorHex);

            var testGpuNvidia = new GpuInfo
            {
                Name = "NVIDIA GeForce RTX 4090",
                Vendor = "NVIDIA",
                AdapterRam = 25769803776 // 24GB
            };
            Assert.AreEqual("24 GB VRAM", testGpuNvidia.RamFormatted);
            Assert.AreEqual("#76B900", testGpuNvidia.VendorColorHex);

            var testGpuIntel = new GpuInfo
            {
                Name = "Intel Arc A770",
                Vendor = "Intel",
                AdapterRam = 17179869184 // 16GB
            };
            Assert.AreEqual("16 GB VRAM", testGpuIntel.RamFormatted);
            Assert.AreEqual("#0071C5", testGpuIntel.VendorColorHex);
        }

        [TestMethod]
        public void Test_SteamAppIdResolver()
        {
            Assert.AreEqual("Cyberpunk 2077", SteamAppIdResolver.ResolveGameTitle("1091500"));
            Assert.AreEqual("ELDEN RING", SteamAppIdResolver.ResolveGameTitle("1245620"));
            Assert.AreEqual("Grand Theft Auto V", SteamAppIdResolver.ResolveGameTitle("271590"));
            Assert.IsTrue(SteamAppIdResolver.ResolveGameTitle("99999999").Contains("Steam App"));
        }

        [TestMethod]
        public void Test_SettingsService_Persistence()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"ShaderPurge_TestSettings_{Guid.NewGuid():N}.json");
            try
            {
                var service = new SettingsService(tempPath, syncStartupRegistry: false);
                var settings = new AppSettings
                {
                    Theme = "Dark",
                    CloseLaunchersBeforePurge = true,
                    MinimizeToTrayOnClose = true,
                    AutoScanOnStartup = true,
                    CustomDirectories = { new CustomCacheDirectory { Path = @"C:\Games\CustomGame", Name = "Custom Game Cache" } }
                };

                service.SaveSettings(settings);
                var loaded = service.LoadSettings();

                Assert.IsNotNull(loaded);
                Assert.AreEqual("Dark", loaded.Theme);
                Assert.IsTrue(loaded.CloseLaunchersBeforePurge);
                Assert.IsTrue(loaded.MinimizeToTrayOnClose);
                Assert.IsTrue(loaded.CustomDirectories.Any(c => c.Path == @"C:\Games\CustomGame"));
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }

        [TestMethod]
        public void Test_LauncherManagerService_DetectsSafe()
        {
            var service = new LauncherManagerService();
            var running = service.DetectRunningLaunchers();
            Assert.IsNotNull(running);
        }

        [TestMethod]
        public void Test_SteamPathFinder()
        {
            var paths = SteamPathFinder.FindSteamShaderCachePaths();
            Assert.IsNotNull(paths);
            Assert.IsTrue(paths.Count > 0);
        }

        [TestMethod]
        public async Task Test_CacheScannerService_GetsTargets_WithCustom()
        {
            var service = new CacheScannerService();
            var customDirs = new[]
            {
                new CustomCacheDirectory { Path = @"C:\TestCustomPath", Name = "Test Custom Dir", IsEnabled = true }
            };

            var targets = service.GetKnownCacheTargets(customDirs);

            Assert.IsTrue(targets.Count >= 10);
            Assert.IsTrue(targets.Any(t => t.Category == CacheCategory.DirectX));
            Assert.IsTrue(targets.Any(t => t.Category == CacheCategory.Nvidia));
            Assert.IsTrue(targets.Any(t => t.Category == CacheCategory.AMD));
            Assert.IsTrue(targets.Any(t => t.Category == CacheCategory.Intel));
            Assert.IsTrue(targets.Any(t => t.Category == CacheCategory.Steam));
            Assert.IsTrue(targets.Any(t => t.Name == "Test Custom Dir"));

            var scanned = await service.ScanAllCachesAsync(customDirs);
            Assert.IsNotNull(scanned);
            Assert.AreEqual(targets.Count, scanned.Count);
        }

        [TestMethod]
        public async Task Test_CachePurgeService_SafeDeletion()
        {
            var testDir = Path.Combine(Path.GetTempPath(), "ShaderPurge_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDir);
            var subDir = Path.Combine(testDir, "SubCache");
            Directory.CreateDirectory(subDir);

            var file1 = Path.Combine(testDir, "cache1.bin");
            var file2 = Path.Combine(subDir, "cache2.bin");
            var lockedFile = Path.Combine(testDir, "locked_cache.bin");

            File.WriteAllBytes(file1, new byte[1024]);
            File.WriteAllBytes(file2, new byte[2048]);
            File.WriteAllBytes(lockedFile, new byte[512]);

            using (var stream = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var entry = new ShaderCacheEntry
                {
                    Name = "Test Mock Cache",
                    Category = CacheCategory.DirectX,
                    Path = testDir,
                    Exists = true,
                    SizeBytes = 1024 + 2048 + 512,
                    FileCount = 3,
                    IsSelected = true
                };

                var purgeService = new CachePurgeService();
                var summary = await purgeService.PurgeEntriesAsync(new[] { entry });

                Assert.IsFalse(File.Exists(file1));
                Assert.IsFalse(File.Exists(file2));
                Assert.IsTrue(File.Exists(lockedFile));

                Assert.AreEqual(2, summary.TotalDeletedFiles);
                Assert.AreEqual(1, summary.TotalLockedFiles);
                Assert.AreEqual(3072, summary.TotalBytesFreed);
            }

            try { Directory.Delete(testDir, true); } catch { }
        }

        [TestMethod]
        public void Test_SettingsService_DefaultsAndPersistence()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"ShaderPurge_TestDefaults_{Guid.NewGuid():N}.json");
            try
            {
                var service = new SettingsService(tempPath, syncStartupRegistry: false);
                var defaults = new AppSettings();

                Assert.IsFalse(defaults.StartWithWindows);
                Assert.AreEqual(WindowCloseAction.ExitApplication, defaults.CloseAction);
                Assert.IsTrue(defaults.ShowCloseToTrayNotice);
                Assert.IsFalse(defaults.EnableSizeTrigger);
                Assert.AreEqual(500, defaults.SizeTriggerValue);
                Assert.AreEqual(SizeUnit.MB, defaults.SizeTriggerUnit);
                Assert.IsFalse(defaults.EnableScheduleTrigger);
                Assert.AreEqual(PurgeScheduleInterval.Weekly, defaults.ScheduleInterval);
                Assert.AreEqual(new TimeSpan(3, 0, 0), defaults.ScheduleTime);
                Assert.IsTrue(defaults.NotifyOnAutoPurge);
                Assert.IsTrue(defaults.SafePurgeLaunchers);

                // Test serialization / roundtrip
                service.SaveSettings(defaults);
                var loaded = service.LoadSettings();

                Assert.IsNotNull(loaded);
                Assert.AreEqual(defaults.CloseAction, loaded.CloseAction);
                Assert.AreEqual(defaults.SizeTriggerValue, loaded.SizeTriggerValue);
                Assert.AreEqual(defaults.ScheduleInterval, loaded.ScheduleInterval);
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }

        [TestMethod]
        public void Test_AutomationService_DeduplicatesNestedPaths()
        {
            var entries = new[]
            {
                new ShaderCacheEntry { Path = @"C:\Steam\steamapps\shadercache", Exists = true, SizeBytes = 3000 },
                new ShaderCacheEntry { Path = @"C:\Steam\steamapps\shadercache\1091500", Exists = true, SizeBytes = 2000 },
                new ShaderCacheEntry { Path = @"C:\Steam\steamapps\shadercache\1245620", Exists = true, SizeBytes = 1000 },
                new ShaderCacheEntry { Path = @"C:\Users\Test\AppData\Local\D3DSCache", Exists = true, SizeBytes = 500 }
            };

            long total = AutomationService.ComputeDeduplicatedTotalBytes(entries);
            Assert.AreEqual(3500, total);
        }
    }
}
