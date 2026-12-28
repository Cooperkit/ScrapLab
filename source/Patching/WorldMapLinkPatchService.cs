using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace RaidRescue
{
    internal static class WorldMapLinkPatchService
    {
        private const string RuntimeResourceName = "RaidRescue.WorldMap.WorldMapLink.lua";
        private const string TerrainResourceName = "RaidRescue.WorldMap.WorldMapTerrainSampler.lua";
        private const string BeginMarker = "-- SCRAPLAB WORLD MAP LINK v6";
        private const string Loader = "dofile( \"$SURVIVAL_DATA/Scripts/ScrapLab/MapLink/WorldMapLink.lua\" )";
        private const string EndMarker = "-- END SCRAPLAB WORLD MAP LINK v6";
        private const string PreviousBeginMarker = "-- SCRAPLAB WORLD MAP LINK v5";
        private const string PreviousEndMarker = "-- END SCRAPLAB WORLD MAP LINK v5";
        private const string PreviousRuntimeHash =
            "7AFCB6A83FEEA29A23EFA4EF7BBB5258C0F7D697E2EFBDA0953C76053ADD05F7";
        private const string SpatialCreationRuntimeHash =
            "99E9CC78F8393F1337E68207B8150C7E585F53EFC0E2AA22EC10152EC1C2FD8F";
        private const string PlayerWorldRuntimeHash =
            "315958C713CAA567A04E5BD66B58F08A81DED80458B94D2D7C34E2EB41F2FF22";
        private const string Version4BeginMarker = "-- SCRAPLAB WORLD MAP LINK v4";
        private const string Version4EndMarker = "-- END SCRAPLAB WORLD MAP LINK v4";
        private const string Version4RuntimeHash =
            "A8FB229AF6D264F7E9F34BB1B3BF63034EFCAB57D030961AAE2654AD419C7DE7";
        private const string CachedReadbackRuntimeHash =
            "C015F6360D2520D24D8A89EA178FF62AB252D9FA4F9C8DC4FA72556E28C14EA2";
        private const string Version3BeginMarker = "-- SCRAPLAB WORLD MAP LINK v3";
        private const string Version3EndMarker = "-- END SCRAPLAB WORLD MAP LINK v3";
        private const string Version3RuntimeHash =
            "987159C2A18C6542330D7B852AC2B33355D8EE47415559D69DBF373F4CC7F291";
        private const string Version2BeginMarker = "-- SCRAPLAB WORLD MAP LINK v2";
        private const string Version2EndMarker = "-- END SCRAPLAB WORLD MAP LINK v2";
        private const string Version2RuntimeHash =
            "BE731B07A193373FE94C06BF85D61AE3DD00B56D219ED39E562188833DB42CD6";
        private const string LegacyBeginMarker = "-- SCRAPLAB WORLD MAP LINK v1";
        private const string LegacyEndMarker = "-- END SCRAPLAB WORLD MAP LINK v1";
        private const string LegacyRuntimeHash =
            "76751E9204F5BBB4E5F83270F6261D6EF623755FAB825B9E561DC848E9B4A4F7";
        private const string Phase0Begin = "-- SCRAPLAB WORLD MAP PHASE 0 PROBE";
        private const string Phase0Loader = "dofile( \"$SURVIVAL_DATA/Scripts/ScrapLab/MapLink/WorldMapPhase0Probe.lua\" )";
        private const string Phase0End = "-- END SCRAPLAB WORLD MAP PHASE 0 PROBE";
        private const string TerrainBeginMarker = "-- SCRAPLAB WORLD MAP TERRAIN BRIDGE v1";
        private const string TerrainLoader =
            "dofile( \"$SURVIVAL_DATA/Scripts/ScrapLab/MapLink/WorldMapTerrainSampler.lua\" )";
        private const string TerrainEndMarker = "-- END SCRAPLAB WORLD MAP TERRAIN BRIDGE v1";

        internal static GamePatchResult GetStatus()
        {
            string game = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(game)) return Failure("Scrap Mechanic was not found.");
            return GetStatusAt(game);
        }

        internal static GamePatchResult GetStatusAt(string game)
        {
            try
            {
                Paths paths = Resolve(game);
                bool marker = HasExactBlock(ReadText(paths.SurvivalGame), ProductionBlock());
                bool script = File.Exists(paths.Script) &&
                    BytesEqual(File.ReadAllBytes(paths.Script), RuntimeResource());
                bool spatialCreationScript = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), SpatialCreationRuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool cachedReadbackScript = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), CachedReadbackRuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool playerWorldScript = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), PlayerWorldRuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool terrainMarker = HasExactBlock(ReadText(paths.TerrainOverworld), TerrainBlock());
                bool terrainScript = File.Exists(paths.TerrainScript) &&
                    BytesEqual(File.ReadAllBytes(paths.TerrainScript), TerrainResource());
                bool previousMarker = HasExactBlock(ReadText(paths.SurvivalGame), PreviousBlock());
                bool previousScript = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), PreviousRuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool version4Marker = HasExactBlock(ReadText(paths.SurvivalGame), Version4Block());
                bool version4Script = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), Version4RuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool version3Marker = HasExactBlock(ReadText(paths.SurvivalGame), Version3Block());
                bool version3Script = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), Version3RuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool version2Marker = HasExactBlock(ReadText(paths.SurvivalGame), Version2Block());
                bool version2Script = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), Version2RuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                bool legacyMarker = HasExactBlock(ReadText(paths.SurvivalGame), LegacyBlock());
                bool legacyScript = File.Exists(paths.Script) && String.Equals(
                    AdaptivePatchSupport.Sha256(paths.Script), LegacyRuntimeHash,
                    StringComparison.OrdinalIgnoreCase);
                GamePatchResult result = NewResult(game);
                result.Success = true;
                bool current = marker && script && terrainMarker && terrainScript;
                bool previousV6 = marker && spatialCreationScript && terrainMarker && terrainScript;
                bool previousV5 = previousMarker && (previousScript || playerWorldScript) &&
                    terrainMarker && terrainScript;
                bool previousV4 = (previousMarker && cachedReadbackScript ||
                    version4Marker && (version4Script || cachedReadbackScript)) &&
                    terrainMarker && terrainScript;
                bool previousLegacy = (version3Marker && version3Script ||
                    version2Marker && version2Script || legacyMarker && legacyScript) &&
                    !terrainMarker && !terrainScript;
                bool previous = previousV6 || previousV5 || previousV4 || previousLegacy;
                bool partial = marker || script || spatialCreationScript || cachedReadbackScript || playerWorldScript ||
                    terrainMarker || terrainScript ||
                    previousMarker || previousScript || version4Marker || version4Script ||
                    version3Marker || version3Script ||
                    version2Marker || version2Script ||
                    legacyMarker || legacyScript;
                result.Installed = current || previous;
                result.NeedsUpdate = previous;
                result.CanApply = !GamePatchService.IsGameRunning();
                result.CompatibilityState = result.NeedsUpdate ? "UPDATE AVAILABLE" :
                    current ? "INSTALLED" : partial ? "PARTIAL PATCH - REPAIR REQUIRED" : "READY";
                result.CompatibilityReason = result.NeedsUpdate
                    ? previousV6
                        ? "Update Map Link so creation targeting works in every loaded Survival world."
                        : previousV5
                        ? "Update Map Link to add the read-only physical-creation transform probe."
                        : previousV4
                        ? "Update Map Link to add the read-only object-orientation reference probe."
                        : "Update Map Link to the current terrain sampler and orientation diagnostic."
                    : current
                    ? "Map Link can export terrain and capture exact read-only physical-creation transforms."
                    : partial
                    ? "Map Link components are missing or changed. Reapply to repair verified surviving components; edited code remains protected."
                    : "Install Map Link while Scrap Mechanic is closed.";
                return result;
            }
            catch (Exception ex) { return Failure(ex.Message); }
        }

        internal static GamePatchResult SetEnabled(bool enabled)
        {
            if (GamePatchService.IsGameRunning())
                return Failure("Close Scrap Mechanic completely before changing Map Link.");
            string game = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(game)) return Failure("Scrap Mechanic was not found.");
            return SetEnabledAt(game, ProductPaths.LocalDataPath(
                "Game Backups", "Scrap Mechanic", "Map Link"), enabled);
        }

        internal static GamePatchResult SetEnabledAt(
            string game, string backupRoot, bool enabled)
        {
            Paths paths = Resolve(game);
            GamePatchResult result = NewResult(game);
            string originalGame = ReadText(paths.SurvivalGame);
            string originalTerrain = ReadText(paths.TerrainOverworld);
            byte[] originalScript = File.Exists(paths.Script) ? File.ReadAllBytes(paths.Script) : null;
            byte[] originalTerrainScript = File.Exists(paths.TerrainScript)
                ? File.ReadAllBytes(paths.TerrainScript) : null;
            byte[] owned = RuntimeResource();
            byte[] ownedTerrain = TerrainResource();
            bool hasMarker = HasExactBlock(originalGame, ProductionBlock());
            bool previousMarker = HasExactBlock(originalGame, PreviousBlock());
            bool version4Marker = HasExactBlock(originalGame, Version4Block());
            bool version3Marker = HasExactBlock(originalGame, Version3Block());
            bool version2Marker = HasExactBlock(originalGame, Version2Block());
            bool legacyMarker = HasExactBlock(originalGame, LegacyBlock());
            bool hasAnyMarker = originalGame.IndexOf(BeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(EndMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Loader, StringComparison.Ordinal) >= 0;
            bool scriptOwned = originalScript != null && BytesEqual(originalScript, owned);
            bool spatialCreationScript = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), SpatialCreationRuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool cachedReadbackScript = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), CachedReadbackRuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool playerWorldScript = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), PlayerWorldRuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool previousScript = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), PreviousRuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool version4Script = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), Version4RuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool version3Script = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), Version3RuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool version2Script = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), Version2RuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            bool legacyScript = originalScript != null && String.Equals(
                AdaptivePatchSupport.Sha256(paths.Script), LegacyRuntimeHash,
                StringComparison.OrdinalIgnoreCase);
            hasAnyMarker = hasAnyMarker || originalGame.IndexOf(
                PreviousBeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(PreviousEndMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version4BeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version4EndMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version3BeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version3EndMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version2BeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(Version2EndMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(
                LegacyBeginMarker, StringComparison.Ordinal) >= 0 ||
                originalGame.IndexOf(LegacyEndMarker, StringComparison.Ordinal) >= 0;
            bool terrainMarker = HasExactBlock(originalTerrain, TerrainBlock());
            bool hasAnyTerrainMarker = originalTerrain.IndexOf(
                TerrainBeginMarker, StringComparison.Ordinal) >= 0 ||
                originalTerrain.IndexOf(TerrainEndMarker, StringComparison.Ordinal) >= 0 ||
                originalTerrain.IndexOf(TerrainLoader, StringComparison.Ordinal) >= 0;
            bool terrainScriptOwned = originalTerrainScript != null &&
                BytesEqual(originalTerrainScript, ownedTerrain);
            if (hasAnyMarker && !hasMarker && !previousMarker && !version4Marker && !version3Marker &&
                !version2Marker && !legacyMarker)
                return Failure("The Map Link loader is partial or edited. Verify game files before repairing it.");
            if (hasAnyTerrainMarker && !terrainMarker)
                return Failure("The Map Link terrain bridge is partial or edited. Verify game files before repairing it.");
            if (originalScript != null && !scriptOwned && !spatialCreationScript && !cachedReadbackScript &&
                !playerWorldScript && !previousScript && !version4Script &&
                !version3Script && !version2Script && !legacyScript)
                return Failure("WorldMapLink.lua was edited. ScrapLab will not overwrite an unknown runtime.");
            if (originalTerrainScript != null && !terrainScriptOwned)
                return Failure("WorldMapTerrainSampler.lua was edited. ScrapLab will not overwrite an unknown runtime.");
            bool current = hasMarker && scriptOwned && terrainMarker && terrainScriptOwned;
            bool previousV6Current = hasMarker && spatialCreationScript &&
                terrainMarker && terrainScriptOwned;
            bool previousV5Current = previousMarker && (previousScript || playerWorldScript) &&
                terrainMarker && terrainScriptOwned;
            bool previousV4Current = (previousMarker && cachedReadbackScript ||
                version4Marker && (version4Script || cachedReadbackScript)) &&
                terrainMarker && terrainScriptOwned;
            bool previousLegacyCurrent = (version3Marker && version3Script ||
                version2Marker && version2Script || legacyMarker && legacyScript) &&
                !terrainMarker && originalTerrainScript == null;
            bool partialCurrent = hasMarker || scriptOwned || spatialCreationScript || cachedReadbackScript ||
                playerWorldScript || previousScript || version4Script ||
                terrainMarker || terrainScriptOwned || previousMarker || version4Marker ||
                version3Marker || version2Marker || legacyMarker;
            // Steam can replace either vanilla loader while leaving our owned
            // runtimes intact. Every present component was verified above;
            // reconstruct missing components without requiring Steam Verify.
            if (!enabled && partialCurrent && !current && !previousV6Current && !previousV5Current &&
                !previousV4Current && !previousLegacyCurrent)
                return Failure("Map Link is partially installed. Verify game files before repairing it.");
            if (enabled && current)
            {
                EnsureExchange(paths.Exchange);
                result.Success = true; result.Installed = true; result.AlreadyPatched = true;
                result.CompatibilityState = "INSTALLED";
                return result;
            }
            if (!enabled && !hasAnyMarker && originalScript == null &&
                !hasAnyTerrainMarker && originalTerrainScript == null)
            {
                result.Success = true; result.Installed = false; result.AlreadyPatched = true;
                result.CompatibilityState = "NOT INSTALLED";
                return result;
            }

            string withoutLegacy = RemoveBlock(RemoveBlock(RemoveBlock(RemoveBlock(
                RemoveBlock(RemoveBlock(originalGame, LegacyBlock()), Version2Block()),
                Version3Block()), Version4Block()), PreviousBlock()), ProductionBlock());
            string outputGame = enabled
                ? InstallBlock(RemovePhase0(withoutLegacy))
                : withoutLegacy;
            string outputTerrain = RemoveBlock(originalTerrain, TerrainBlock());
            if (enabled) outputTerrain = InstallTerrainBlock(outputTerrain);
            string backup = Path.Combine(backupRoot,
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(backup);
            string gameBackup = Path.Combine(backup, "SurvivalGame.lua");
            string terrainBackup = Path.Combine(backup, "terrain_overworld.lua");
            File.WriteAllBytes(gameBackup, File.ReadAllBytes(paths.SurvivalGame));
            File.WriteAllBytes(terrainBackup, File.ReadAllBytes(paths.TerrainOverworld));
            if (!String.Equals(AdaptivePatchSupport.Sha256(gameBackup),
                AdaptivePatchSupport.Sha256(paths.SurvivalGame), StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(AdaptivePatchSupport.Sha256(terrainBackup),
                AdaptivePatchSupport.Sha256(paths.TerrainOverworld), StringComparison.OrdinalIgnoreCase))
                return Failure("The Map Link backup failed checksum verification.");
            if (originalScript != null)
                File.WriteAllBytes(Path.Combine(backup, "WorldMapLink.lua"), originalScript);
            if (originalTerrainScript != null)
                File.WriteAllBytes(Path.Combine(backup, "WorldMapTerrainSampler.lua"), originalTerrainScript);
            result.BackupPath = backup;
            try
            {
                WriteTextAtomic(paths.SurvivalGame, outputGame);
                WriteTextAtomic(paths.TerrainOverworld, outputTerrain);
                if (enabled)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(paths.Script));
                    WriteBytesAtomic(paths.Script, owned);
                    WriteBytesAtomic(paths.TerrainScript, ownedTerrain);
                    EnsureExchange(paths.Exchange);
                }
                else
                {
                    if (File.Exists(paths.Script)) File.Delete(paths.Script);
                    if (File.Exists(paths.TerrainScript)) File.Delete(paths.TerrainScript);
                }
                Require(ReadText(paths.SurvivalGame), enabled);
                RequireTerrain(ReadText(paths.TerrainOverworld), enabled);
                if (enabled && (!BytesEqual(File.ReadAllBytes(paths.Script), owned) ||
                    !BytesEqual(File.ReadAllBytes(paths.TerrainScript), ownedTerrain)))
                    throw new IOException("The installed Map Link runtimes failed verification.");
                InvalidateSurfaceCache(paths.Exchange);
                result.Success = true;
                result.Installed = enabled;
                result.FilesPatched = 4;
                result.CompatibilityState = enabled ? "INSTALLED" : "NOT INSTALLED";
                result.Changes.Add(enabled
                    ? "Installed the read-only World Map Link command runtime and terrain-context sampler."
                    : "Removed the World Map Link runtimes and both loaders.");
                return GameScriptCacheInvalidator.DeleteAfterChanges(game, result);
            }
            catch
            {
                WriteBytesAtomic(paths.SurvivalGame, File.ReadAllBytes(gameBackup));
                WriteBytesAtomic(paths.TerrainOverworld, File.ReadAllBytes(terrainBackup));
                if (originalScript == null) { if (File.Exists(paths.Script)) File.Delete(paths.Script); }
                else WriteBytesAtomic(paths.Script, originalScript);
                if (originalTerrainScript == null)
                { if (File.Exists(paths.TerrainScript)) File.Delete(paths.TerrainScript); }
                else WriteBytesAtomic(paths.TerrainScript, originalTerrainScript);
                throw;
            }
        }

        private static void EnsureExchange(string path)
        {
            Directory.CreateDirectory(path);
            try
            {
                SecurityIdentifier user = WindowsIdentity.GetCurrent().User;
                DirectorySecurity security = Directory.GetAccessControl(path);
                security.AddAccessRule(new FileSystemAccessRule(user,
                    FileSystemRights.Modify | FileSystemRights.Synchronize,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(path, security);
            }
            catch (Exception ex)
            {
                throw new UnauthorizedAccessException(
                    "Map Link could not grant access to its dedicated exchange folder: " + ex.Message);
            }
        }

        private static void InvalidateSurfaceCache(string exchange)
        {
            if (!Directory.Exists(exchange)) return;
            foreach (string file in Directory.GetFiles(exchange, "surface-cache-*.json",
                SearchOption.TopDirectoryOnly))
                File.Delete(file);
        }

        internal static bool MatchesNativeWithLoader(string path, string nativeHash)
        {
            LuaTextDocument doc = AdaptivePatchSupport.ReadLua(path);
            if (doc.MixedNewlines || !HasExactBlock(doc.NormalizedText, ProductionBlock()))
                return false;
            string clean = RemoveBlock(doc.NormalizedText, ProductionBlock());
            return String.Equals(InstallBlock(clean), doc.NormalizedText, StringComparison.Ordinal) &&
                String.Equals(AdaptivePatchSupport.Sha256(doc.Render(clean)), nativeHash,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static string InstallBlock(string text)
        {
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.TrimEnd('\r', '\n') + newline + newline +
                ProductionBlock().Replace("\n", newline) + newline;
        }

        private static string InstallTerrainBlock(string text)
        {
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.TrimEnd('\r', '\n') + newline + newline +
                TerrainBlock().Replace("\n", newline) + newline;
        }

        private static string RemovePhase0(string text)
        {
            string block = Phase0Begin + "\n" + Phase0Loader + "\n" + Phase0End;
            return RemoveBlock(text, block);
        }

        private static string RemoveBlock(string text, string block)
        {
            string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
            string clean = normalized.Replace("\n\n" + block, "").Replace(block + "\n", "").Replace(block, "");
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return clean.Replace("\n", newline).TrimEnd('\r', '\n') + newline;
        }

        private static bool HasExactBlock(string text, string block)
        {
            string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
            return Count(normalized, block) == 1;
        }

        private static int Count(string text, string value)
        {
            int count = 0, at = 0;
            while ((at = text.IndexOf(value, at, StringComparison.Ordinal)) >= 0)
            { count++; at += value.Length; }
            return count;
        }

        private static string ProductionBlock() { return BeginMarker + "\n" + Loader + "\n" + EndMarker; }
        private static string PreviousBlock() { return PreviousBeginMarker + "\n" + Loader + "\n" + PreviousEndMarker; }
        private static string Version4Block() { return Version4BeginMarker + "\n" + Loader + "\n" + Version4EndMarker; }
        private static string Version3Block() { return Version3BeginMarker + "\n" + Loader + "\n" + Version3EndMarker; }
        private static string Version2Block() { return Version2BeginMarker + "\n" + Loader + "\n" + Version2EndMarker; }
        private static string LegacyBlock() { return LegacyBeginMarker + "\n" + Loader + "\n" + LegacyEndMarker; }
        private static string TerrainBlock()
        { return TerrainBeginMarker + "\n" + TerrainLoader + "\n" + TerrainEndMarker; }
        private static void Require(string text, bool installed)
        {
            if (HasExactBlock(text, ProductionBlock()) != installed)
                throw new IOException("The Map Link loader failed post-write verification.");
        }

        private static void RequireTerrain(string text, bool installed)
        {
            if (HasExactBlock(text, TerrainBlock()) != installed)
                throw new IOException("The Map Link terrain bridge failed post-write verification.");
        }

        private static string ReadText(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
            return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
        }

        private static void WriteTextAtomic(string path, string text)
        {
            byte[] current = File.ReadAllBytes(path);
            bool bom = current.Length >= 3 && current[0] == 0xef && current[1] == 0xbb && current[2] == 0xbf;
            byte[] body = new UTF8Encoding(false).GetBytes(text);
            if (!bom) { WriteBytesAtomic(path, body); return; }
            byte[] bytes = new byte[body.Length + 3]; bytes[0] = 0xef; bytes[1] = 0xbb; bytes[2] = 0xbf;
            Buffer.BlockCopy(body, 0, bytes, 3, body.Length); WriteBytesAtomic(path, bytes);
        }

        private static void WriteBytesAtomic(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".scraplab-" + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
        }

        private static byte[] RuntimeResource()
        {
            return Resource(RuntimeResourceName);
        }

        private static byte[] TerrainResource()
        {
            return Resource(TerrainResourceName);
        }

        private static byte[] Resource(string name)
        {
            using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (input == null) throw new InvalidOperationException("The embedded Map Link runtime is missing.");
                using (MemoryStream output = new MemoryStream()) { input.CopyTo(output); return output.ToArray(); }
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int difference = 0; for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }

        private static Paths Resolve(string game)
        {
            return new Paths
            {
                SurvivalGame = Path.Combine(game, "Survival", "Scripts", "game", "SurvivalGame.lua"),
                Script = Path.Combine(game, "Survival", "Scripts", "ScrapLab", "MapLink", "WorldMapLink.lua"),
                TerrainOverworld = Path.Combine(game, "Survival", "Scripts", "terrain", "terrain_overworld.lua"),
                TerrainScript = Path.Combine(game, "Survival", "Scripts", "ScrapLab", "MapLink", "WorldMapTerrainSampler.lua"),
                Exchange = Path.Combine(game, "Survival", "ScrapLab", "MapLink", "Exchange")
            };
        }

        private static GamePatchResult NewResult(string game)
        {
            string executable = Path.Combine(game, "Release", "ScrapMechanic.exe");
            return new GamePatchResult
            {
                GamePath = game,
                GameVersion = File.Exists(executable) ? FileVersionInfo.GetVersionInfo(executable).FileVersion : "",
                Changes = new List<string>()
            };
        }

        private static GamePatchResult Failure(string message)
        {
            return new GamePatchResult { Success = false, Error = message, Changes = new List<string>() };
        }

        private sealed class Paths
        {
            internal string SurvivalGame;
            internal string Script;
            internal string TerrainOverworld;
            internal string TerrainScript;
            internal string Exchange;
        }
    }
}
