using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal static class WorldMapMaintenance
    {
        // Shared file leases cover open viewers and workers still unwinding
        // after their window closes, including other ScrapLab processes.
        internal static IDisposable AcquireLease(bool exclusive)
        {
            string root = WorldMapSegmentCache.Root;
            BundleUpdate.NoLinks(root);
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, ".maintenance.lock");
            BundleUpdate.NoLinks(path);
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                exclusive ? FileShare.None : FileShare.ReadWrite); }
            catch (IOException) { throw new IOException("Close all World Map windows and wait for their scans to stop before clearing the map cache."); }
        }

        internal static int ClearCache()
        {
            using (AcquireLease(true))
            {
                List<string> files = OwnedFiles();
                foreach (string file in files) File.Delete(file);
                WorldMapInstalledSourceCache.Clear();
                return files.Count;
            }
        }

        internal static List<string> OwnedFiles()
        {
            var files = new List<string>();
            string root = WorldMapSegmentCache.Root;
            BundleUpdate.NoLinks(root);
            if (!Directory.Exists(root)) return files;
            foreach (string file in Directory.GetFiles(root))
                if (Regex.IsMatch(Path.GetFileName(file), @"^(snapshot-[a-f0-9]{12}\.json|basemap-[a-f0-9]{12}(-\d+-\d+)?\.png|terrain-close-[a-f0-9]{12}\.bin)(\.[a-f0-9]{32}\.(tmp|swap))?$", RegexOptions.IgnoreCase))
                { BundleUpdate.NoLinks(file); files.Add(file); }
            foreach (string family in new[] { "terrain", "terrain-layout", "saves" })
            {
                string directory = Path.Combine(root, family); BundleUpdate.NoLinks(directory);
                if (!Directory.Exists(directory)) continue;
                foreach (string segment in Directory.GetDirectories(directory))
                {
                    if (!Regex.IsMatch(Path.GetFileName(segment), "^[a-f0-9]{24}$", RegexOptions.IgnoreCase)) continue;
                    BundleUpdate.NoLinks(segment);
                    foreach (string file in Directory.GetFiles(segment))
                        if (Regex.IsMatch(Path.GetFileName(file), @"^(manifest\.json\.gz|index\.json\.gz|asset-scene\.bin\.gz|saved-world-assets\.bin\.gz)(\.[a-f0-9]{32}\.(tmp|swap))?$"))
                        { BundleUpdate.NoLinks(file); files.Add(file); }
                }
            }
            return files;
        }

        internal static string Diagnostics()
        {
            // Construct a small allowlisted report. Never serialize scan errors,
            // snapshots, filenames, coordinates, identities or session URLs.
            long bytes = 0; var files = OwnedFiles();
            foreach (string path in files) try { bytes += new FileInfo(path).Length; } catch (IOException) { }
            return WorldMapUtilities.Serialize(new {
                Format = "ScrapLab.MapDiagnostics.1",
                AppVersion = AppUpdateService.CurrentVersion,
                Mode = "OFFLINE_OVERWORLD",
                CacheSchema = WorldMapOfflineScanner.CacheSchemaVersion,
                CacheFiles = files.Count, CacheBytes = bytes,
                InstalledGameAvailable = !String.IsNullOrEmpty(GameInstallLocator.Find()),
                Process64Bit = Environment.Is64BitProcess,
                Sharing = "No save names, paths, Steam IDs, positions, fingerprints or session links are included."
            });
        }
    }
}
