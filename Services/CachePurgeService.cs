using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ShaderPurge.Models;

namespace ShaderPurge.Services
{
    public class PurgeProgressReport
    {
        public int ProcessedEntries { get; set; }
        public int TotalEntries { get; set; }
        public string CurrentEntryName { get; set; } = string.Empty;
        public int CurrentFileIndex { get; set; }
        public int TotalFiles { get; set; }
        public long BytesFreed { get; set; }
        public int FilesDeleted { get; set; }
        public int FilesLocked { get; set; }
    }

    public class PurgeSummary
    {
        public int TotalDeletedFiles { get; set; }
        public int TotalLockedFiles { get; set; }
        public long TotalBytesFreed { get; set; }
        public int TotalEntriesProcessed { get; set; }
        public List<string> Errors { get; } = new();

        public string BytesFreedFormatted => ShaderCacheEntry.FormatBytes(TotalBytesFreed);
    }

    public class CachePurgeService
    {
        public async Task<PurgeSummary> PurgeEntriesAsync(
            IEnumerable<ShaderCacheEntry> entries,
            IProgress<PurgeProgressReport>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var targetList = entries.Where(e => e.IsSelected && e.Exists && e.SizeBytes > 0).ToList();
            var summary = new PurgeSummary();

            if (targetList.Count == 0)
            {
                return summary;
            }

            return await Task.Run(() =>
            {
                int entryIndex = 0;
                int totalEntries = targetList.Count;

                foreach (var entry in targetList)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    entryIndex++;

                    entry.IsBusy = true;
                    entry.Status = "Purging...";

                    int entryDeleted = 0;
                    int entryLocked = 0;
                    long entryBytesFreed = 0;

                    try
                    {
                        if (Directory.Exists(entry.Path))
                        {
                            var dirInfo = new DirectoryInfo(entry.Path);

                            // Get all files
                            var files = new List<FileInfo>();
                            try
                            {
                                var enumOptions = new EnumerationOptions
                                {
                                    IgnoreInaccessible = true,
                                    RecurseSubdirectories = true,
                                    ReturnSpecialDirectories = false
                                };
                                files = dirInfo.EnumerateFiles("*", enumOptions).ToList();
                            }
                            catch (Exception ex)
                            {
                                summary.Errors.Add($"Could not enumerate {entry.Name}: {ex.Message}");
                            }

                            int fileIdx = 0;
                            foreach (var file in files)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                fileIdx++;

                                try
                                {
                                    long fileLength = file.Length;
                                    file.Attributes = FileAttributes.Normal;
                                    file.Delete();

                                    entryDeleted++;
                                    entryBytesFreed += fileLength;
                                    summary.TotalDeletedFiles++;
                                    summary.TotalBytesFreed += fileLength;
                                }
                                catch (IOException)
                                {
                                    // File is locked by active process (e.g. running game / driver)
                                    entryLocked++;
                                    summary.TotalLockedFiles++;
                                }
                                catch (UnauthorizedAccessException)
                                {
                                    // Permissions issue or file in use
                                    entryLocked++;
                                    summary.TotalLockedFiles++;
                                }
                                catch (Exception)
                                {
                                    entryLocked++;
                                    summary.TotalLockedFiles++;
                                }

                                if (fileIdx % 50 == 0 || fileIdx == files.Count)
                                {
                                    progress?.Report(new PurgeProgressReport
                                    {
                                        ProcessedEntries = entryIndex,
                                        TotalEntries = totalEntries,
                                        CurrentEntryName = entry.Name,
                                        CurrentFileIndex = fileIdx,
                                        TotalFiles = files.Count,
                                        BytesFreed = summary.TotalBytesFreed,
                                        FilesDeleted = summary.TotalDeletedFiles,
                                        FilesLocked = summary.TotalLockedFiles
                                    });
                                }
                            }

                            // Try cleaning up empty subdirectories
                            try
                            {
                                DeleteEmptySubdirectories(entry.Path);
                            }
                            catch
                            {
                                // Subdir cleanup is best-effort
                            }

                            // Re-evaluate size & file count
                            UpdateEntryAfterPurge(entry, entryDeleted, entryLocked, entryBytesFreed);
                        }
                    }
                    catch (Exception ex)
                    {
                        entry.Status = $"Error: {ex.Message}";
                        summary.Errors.Add($"Error purging {entry.Name}: {ex.Message}");
                    }
                    finally
                    {
                        entry.IsBusy = false;
                        summary.TotalEntriesProcessed++;
                    }
                }

                return summary;
            }, cancellationToken);
        }

        private void UpdateEntryAfterPurge(ShaderCacheEntry entry, int deleted, int locked, long bytesFreed)
        {
            try
            {
                if (!Directory.Exists(entry.Path))
                {
                    entry.SizeBytes = 0;
                    entry.FileCount = 0;
                    entry.Status = "Purged (Folder Removed)";
                    entry.IsSelected = false;
                    return;
                }

                var dirInfo = new DirectoryInfo(entry.Path);
                long newSize = 0;
                int newCount = 0;
                DateTime? latest = null;

                var enumOptions = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true
                };

                foreach (var file in dirInfo.EnumerateFiles("*", enumOptions))
                {
                    try
                    {
                        newCount++;
                        newSize += file.Length;
                        if (!latest.HasValue || file.LastWriteTime > latest.Value)
                        {
                            latest = file.LastWriteTime;
                        }
                    }
                    catch
                    {
                    }
                }

                entry.SizeBytes = newSize;
                entry.FileCount = newCount;
                entry.LastModified = latest;
                entry.IsSelected = newCount > 0;

                if (newCount == 0)
                {
                    entry.Status = $"Purged ({ShaderCacheEntry.FormatBytes(bytesFreed)} freed)";
                }
                else if (locked > 0)
                {
                    entry.Status = $"Partially Purged ({locked} locked files skipped)";
                }
                else
                {
                    entry.Status = $"Purged ({ShaderCacheEntry.FormatBytes(bytesFreed)} freed)";
                }
            }
            catch
            {
                entry.Status = "Purged";
            }
        }

        private static void DeleteEmptySubdirectories(string root)
        {
            try
            {
                foreach (var directory in Directory.GetDirectories(root))
                {
                    DeleteEmptySubdirectories(directory);
                    if (Directory.GetFiles(directory).Length == 0 &&
                        Directory.GetDirectories(directory).Length == 0)
                    {
                        try
                        {
                            Directory.Delete(directory, false);
                        }
                        catch
                        {
                            // Best-effort
                        }
                    }
                }
            }
            catch
            {
                // Best-effort
            }
        }
    }
}
