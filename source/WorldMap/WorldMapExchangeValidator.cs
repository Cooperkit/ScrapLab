using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ScrapLab.WorldMap
{
    public sealed class WorldMapProbeManifest
    {
        public int SchemaVersion { get; set; }
        public string State { get; set; }
        public string Generation { get; set; }
        public string IntegrityMode { get; set; }
        public int ExporterVersion { get; set; }
        public string RequestId { get; set; }
        public string Bank { get; set; }
        public int WorldId { get; set; }
        public long Seed { get; set; }
        public int CellSize { get; set; }
        public int Padding { get; set; }
        public MapCellBounds Bounds { get; set; }
        public MapCellBounds RawBounds { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int CellCount { get; set; }
        public int ChunkCount { get; set; }
        public int SurfaceProfileCount { get; set; }
        public int SurfaceSampleResolution { get; set; }
        public int SurfaceChunkCount { get; set; }
        public string GameVersion { get; set; }
        public string SteamBuildId { get; set; }
        public long GameTick { get; set; }
        public double LoadSeconds { get; set; }
        public double WriteSeconds { get; set; }
        public bool SurvivalDataWrite { get; set; }
        public bool UserDataWrite { get; set; }
        public string UserDataWriteError { get; set; }
        public List<WorldMapProbeChunkReference> Chunks { get; set; }
        public List<WorldMapSurfaceChunkReference> SurfaceChunks { get; set; }
    }

    public sealed class WorldMapProbeChunkReference
    {
        public string File { get; set; }
        public int Index { get; set; }
        public int RowCount { get; set; }
        public long ByteLength { get; set; }
        public string Sha256 { get; set; }
    }

    public sealed class WorldMapProbeChunk
    {
        public int SchemaVersion { get; set; }
        public string Generation { get; set; }
        public int Index { get; set; }
        public bool Complete { get; set; }
        public int RowCount { get; set; }
        public List<MapTerrainCell> Cells { get; set; }
    }

    public sealed class WorldMapSurfaceChunkReference
    {
        public string File { get; set; }
        public int Index { get; set; }
        public int ProfileCount { get; set; }
        public long ByteLength { get; set; }
        public string Sha256 { get; set; }
    }

    public sealed class WorldMapSurfaceChunk
    {
        public int SchemaVersion { get; set; }
        public string Generation { get; set; }
        public int Index { get; set; }
        public bool Complete { get; set; }
        public int ProfileCount { get; set; }
        public List<MapTerrainSurfaceProfile> Profiles { get; set; }
    }

    public sealed class WorldMapExchangeValidationResult
    {
        public bool Valid { get; set; }
        public string Error { get; set; }
        public string ImportHash { get; set; }
        public WorldMapProbeManifest Manifest { get; set; }
        public List<MapTerrainCell> Cells { get; set; }
        public List<MapTerrainSurfaceProfile> SurfaceProfiles { get; set; }
        public long TotalBytes { get; set; }
        public double ParseMilliseconds { get; set; }
    }

    internal static class WorldMapExchangeValidator
    {
        private const int MaximumManifestBytes = 1024 * 1024;
        private const int MaximumChunkBytes = 8 * 1024 * 1024;
        // Forty-eight cell chunks plus as many as 256 bounded surface chunks
        // when every permitted reusable profile is present.
        private const int MaximumChunks = 320;
        private const long MaximumTotalBytes = 96L * 1024 * 1024;
        private static readonly Regex SafeGeneration = new Regex(
            "^[A-Za-z0-9_-]{1,64}$",
            RegexOptions.CultureInvariant);

        internal static WorldMapExchangeValidationResult Validate(
            string root, string manifestFileName)
        {
            DateTime started = DateTime.UtcNow;
            try
            {
                string fullRoot = RequireDirectory(root);
                string manifestPath = ResolveOwnedFile(
                    fullRoot, manifestFileName);
                byte[] manifestBytes = ReadBounded(
                    manifestPath, MaximumManifestBytes);
                WorldMapProbeManifest manifest = WorldMapUtilities
                    .CreateSerializer().Deserialize<WorldMapProbeManifest>(
                        NormalizeIntegralJsonNumbers(
                            Encoding.UTF8.GetString(manifestBytes)));
                RequireManifest(manifest);

                List<MapTerrainCell> cells = new List<MapTerrainCell>();
                List<MapTerrainSurfaceProfile> profiles =
                    new List<MapTerrainSurfaceProfile>();
                HashSet<string> coordinates = new HashSet<string>(
                    StringComparer.Ordinal);
                List<byte[]> importParts = new List<byte[]> { manifestBytes };
                long totalBytes = manifestBytes.Length;
                HashSet<int> indexes = new HashSet<int>();
                HashSet<string> files = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);
                int expectedIndex = 0;
                foreach (WorldMapProbeChunkReference reference in
                    manifest.Chunks)
                {
                    if (reference == null || reference.Index < 0 ||
                        !indexes.Add(reference.Index))
                        throw new InvalidDataException(
                            "The probe manifest contains a duplicate or invalid chunk index.");
                    if (manifest.SchemaVersion >= 2 && reference.Index != expectedIndex++)
                        throw new InvalidDataException(
                            "The exact terrain chunks are out of order.");
                    if (!files.Add(reference.File ?? String.Empty))
                        throw new InvalidDataException(
                            "The probe manifest contains a duplicate chunk path.");
                    string chunkPath = ResolveOwnedFile(fullRoot,
                        reference.File);
                    byte[] chunkBytes = ReadBounded(
                        chunkPath, MaximumChunkBytes);
                    totalBytes = checked(totalBytes + chunkBytes.Length);
                    if (totalBytes > MaximumTotalBytes)
                        throw new InvalidDataException(
                            "The terrain probe exceeds the Phase 0 size limit.");
                    if (reference.ByteLength > 0 &&
                        reference.ByteLength != chunkBytes.Length)
                        throw new InvalidDataException(
                            "A terrain probe chunk has an unexpected byte length.");
                    string hash = WorldMapUtilities.Sha256(chunkBytes);
                    if (String.Equals(manifest.IntegrityMode, "SHA256",
                        StringComparison.OrdinalIgnoreCase) &&
                        !String.Equals(hash, reference.Sha256,
                            StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "A terrain probe chunk failed SHA-256 verification.");
                    WorldMapProbeChunk chunk = WorldMapUtilities
                        .CreateSerializer().Deserialize<WorldMapProbeChunk>(
                            NormalizeIntegralJsonNumbers(
                                Encoding.UTF8.GetString(chunkBytes)));
                    RequireChunk(manifest, reference, chunk);
                    foreach (MapTerrainCell cell in chunk.Cells)
                    {
                        RequireCell(manifest, cell);
                        string key = cell.X.ToString() + "," +
                            cell.Y.ToString();
                        if (!coordinates.Add(key))
                            throw new InvalidDataException(
                                "The terrain probe repeats cell " + key + ".");
                        cells.Add(cell);
                    }
                    importParts.Add(chunkBytes);
                }

                if (manifest.SchemaVersion >= 3)
                {
                    HashSet<string> profileIds = new HashSet<string>(
                        StringComparer.Ordinal);
                    int expectedSurfaceIndex = 0;
                    foreach (WorldMapSurfaceChunkReference reference in
                        manifest.SurfaceChunks)
                    {
                        if (reference == null || reference.Index !=
                            expectedSurfaceIndex++)
                            throw new InvalidDataException(
                                "The terrain surface chunks are out of order.");
                        if (!files.Add(reference.File ?? String.Empty))
                            throw new InvalidDataException(
                                "The terrain export repeats a chunk path.");
                        string surfacePath = ResolveOwnedFile(fullRoot,
                            reference.File);
                        byte[] surfaceBytes = ReadBounded(surfacePath,
                            MaximumChunkBytes);
                        totalBytes = checked(totalBytes + surfaceBytes.Length);
                        if (totalBytes > MaximumTotalBytes)
                            throw new InvalidDataException(
                                "The sampled terrain export exceeds its size limit.");
                        if (reference.ByteLength > 0 &&
                            reference.ByteLength != surfaceBytes.Length)
                            throw new InvalidDataException(
                                "A sampled terrain chunk has an unexpected byte length.");
                        string surfaceHash = WorldMapUtilities.Sha256(surfaceBytes);
                        if (String.Equals(manifest.IntegrityMode, "SHA256",
                            StringComparison.OrdinalIgnoreCase) &&
                            !String.Equals(surfaceHash, reference.Sha256,
                                StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException(
                                "A sampled terrain chunk failed SHA-256 verification.");
                        WorldMapSurfaceChunk surfaceChunk = WorldMapUtilities
                            .CreateSerializer().Deserialize<WorldMapSurfaceChunk>(
                                NormalizeIntegralJsonNumbers(
                                    Encoding.UTF8.GetString(surfaceBytes)));
                        RequireSurfaceChunk(manifest, reference, surfaceChunk);
                        foreach (MapTerrainSurfaceProfile profile in
                            surfaceChunk.Profiles)
                        {
                            RequireSurfaceProfile(manifest, profile);
                            if (!profileIds.Add(profile.Id))
                                throw new InvalidDataException(
                                    "The sampled terrain export repeats profile " +
                                    profile.Id + ".");
                            profiles.Add(profile);
                        }
                        importParts.Add(surfaceBytes);
                    }
                    if (profiles.Count != manifest.SurfaceProfileCount)
                        throw new InvalidDataException(
                            "The sampled terrain profile total does not match its manifest.");
                    foreach (MapTerrainCell cell in cells)
                        if (String.IsNullOrWhiteSpace(cell.SurfaceChunkRef) ||
                            !profileIds.Contains(cell.SurfaceChunkRef))
                            throw new InvalidDataException(
                                "A terrain cell references a missing sampled surface profile.");
                }

                if (manifest.SchemaVersion >= 2 && cells.Count != manifest.CellCount)
                    throw new InvalidDataException(
                        "The exact terrain cell total does not match its manifest.");

                using (MemoryStream combined = new MemoryStream())
                {
                    foreach (byte[] part in importParts)
                        combined.Write(part, 0, part.Length);
                    return new WorldMapExchangeValidationResult
                    {
                        Valid = true,
                        Error = String.Empty,
                        ImportHash = WorldMapUtilities.Sha256(
                            combined.ToArray()),
                        Manifest = manifest,
                        Cells = cells,
                        SurfaceProfiles = profiles,
                        TotalBytes = totalBytes,
                        ParseMilliseconds =
                            (DateTime.UtcNow - started).TotalMilliseconds
                    };
                }
            }
            catch (Exception ex)
            {
                return new WorldMapExchangeValidationResult
                {
                    Valid = false,
                    Error = ex.Message,
                    ImportHash = String.Empty,
                    Cells = new List<MapTerrainCell>(),
                    SurfaceProfiles = new List<MapTerrainSurfaceProfile>(),
                    ParseMilliseconds =
                        (DateTime.UtcNow - started).TotalMilliseconds
                };
            }
        }

        private static void RequireManifest(WorldMapProbeManifest manifest)
        {
            if (manifest == null)
                throw new InvalidDataException(
                    "The terrain probe manifest is empty.");
            if (manifest.SchemaVersion != WorldMapContract.SchemaVersion &&
                manifest.SchemaVersion != 2 && manifest.SchemaVersion != 3)
                throw new InvalidDataException(
                    "The terrain probe schema is not supported.");
            if (!String.Equals(manifest.State, "COMPLETE",
                StringComparison.Ordinal))
                throw new InvalidDataException(
                    "The terrain probe was not committed completely.");
            if (!SafeGeneration.IsMatch(manifest.Generation ?? String.Empty))
                throw new InvalidDataException(
                    "The terrain probe generation is invalid.");
            if (manifest.SchemaVersion == 1 && !String.Equals(manifest.IntegrityMode,
                    "COMMIT_LAST_COUNTS", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(manifest.IntegrityMode,
                    "SHA256", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    "The terrain probe integrity mode is unsupported.");
            if (manifest.WorldId <= 0 || manifest.CellSize !=
                WorldMapContract.CellSize)
                throw new InvalidDataException(
                    "The terrain probe world metadata is invalid.");
            if (manifest.Bounds == null ||
                manifest.Bounds.XMin > manifest.Bounds.XMax ||
                manifest.Bounds.YMin > manifest.Bounds.YMax ||
                manifest.Bounds.XMin < -4096 || manifest.Bounds.XMax > 4096 ||
                manifest.Bounds.YMin < -4096 || manifest.Bounds.YMax > 4096)
                throw new InvalidDataException(
                    "The terrain probe bounds are invalid.");
            if (manifest.Chunks == null || manifest.Chunks.Count == 0 ||
                    manifest.Chunks.Count > MaximumChunks)
                throw new InvalidDataException(
                    "The terrain probe chunk list is invalid.");
            if (manifest.SchemaVersion == 2)
            {
                if (manifest.ExporterVersion != 1 ||
                    !String.Equals(manifest.Bank, "A", StringComparison.Ordinal) &&
                    !String.Equals(manifest.Bank, "B", StringComparison.Ordinal) ||
                    !SafeGeneration.IsMatch(manifest.RequestId ?? String.Empty))
                    throw new InvalidDataException(
                        "The exact terrain export identity is invalid.");
                if (manifest.Padding != 8 || manifest.Width != 128 ||
                    manifest.Height != 96 || manifest.CellCount != 12288 ||
                    manifest.ChunkCount != manifest.Chunks.Count ||
                    manifest.Bounds.XMin != -64 || manifest.Bounds.XMax != 63 ||
                    manifest.Bounds.YMin != -48 || manifest.Bounds.YMax != 47)
                    throw new InvalidDataException(
                        "The exact Overworld terrain dimensions are invalid.");
                if (manifest.RawBounds == null ||
                    manifest.RawBounds.XMin + manifest.Padding != manifest.Bounds.XMin ||
                    manifest.RawBounds.XMax - manifest.Padding != manifest.Bounds.XMax ||
                    manifest.RawBounds.YMin + manifest.Padding != manifest.Bounds.YMin ||
                    manifest.RawBounds.YMax - manifest.Padding != manifest.Bounds.YMax)
                    throw new InvalidDataException(
                        "The exact terrain padding or raw bounds are inconsistent.");
            }
            if (manifest.SchemaVersion == 3)
            {
                if (manifest.ExporterVersion != 2 && manifest.ExporterVersion != 3 ||
                    !String.Equals(manifest.IntegrityMode,
                        "COMMIT_LAST_COUNTS", StringComparison.OrdinalIgnoreCase) &&
                    !String.Equals(manifest.IntegrityMode,
                        "SHA256", StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(manifest.Bank, "A", StringComparison.Ordinal) &&
                    !String.Equals(manifest.Bank, "B", StringComparison.Ordinal) ||
                    !SafeGeneration.IsMatch(manifest.RequestId ?? String.Empty))
                    throw new InvalidDataException(
                        "The sampled terrain export identity is invalid.");
                if (manifest.Padding != 8 || manifest.Width != 128 ||
                    manifest.Height != 96 || manifest.CellCount != 12288 ||
                    manifest.ChunkCount != manifest.Chunks.Count ||
                    manifest.Bounds.XMin != -64 || manifest.Bounds.XMax != 63 ||
                    manifest.Bounds.YMin != -48 || manifest.Bounds.YMax != 47)
                    throw new InvalidDataException(
                        "The sampled Overworld terrain dimensions are invalid.");
                if (manifest.RawBounds == null ||
                    manifest.RawBounds.XMin + manifest.Padding != manifest.Bounds.XMin ||
                    manifest.RawBounds.XMax - manifest.Padding != manifest.Bounds.XMax ||
                    manifest.RawBounds.YMin + manifest.Padding != manifest.Bounds.YMin ||
                    manifest.RawBounds.YMax - manifest.Padding != manifest.Bounds.YMax)
                    throw new InvalidDataException(
                        "The sampled terrain padding or raw bounds are inconsistent.");
                if (manifest.SurfaceSampleResolution != 9 ||
                    manifest.SurfaceProfileCount <= 0 ||
                    manifest.SurfaceProfileCount > 8192 ||
                    manifest.SurfaceChunks == null ||
                    manifest.SurfaceChunks.Count == 0 ||
                    manifest.SurfaceChunks.Count > MaximumChunks ||
                    manifest.SurfaceChunkCount != manifest.SurfaceChunks.Count ||
                    manifest.Chunks.Count + manifest.SurfaceChunks.Count > MaximumChunks)
                    throw new InvalidDataException(
                        "The sampled terrain surface manifest is invalid.");
            }
        }

        private static void RequireChunk(
            WorldMapProbeManifest manifest,
            WorldMapProbeChunkReference reference,
            WorldMapProbeChunk chunk)
        {
            if (chunk == null || !chunk.Complete ||
                chunk.SchemaVersion != manifest.SchemaVersion ||
                !String.Equals(chunk.Generation, manifest.Generation,
                    StringComparison.Ordinal) ||
                chunk.Index != reference.Index || chunk.Cells == null ||
                chunk.Cells.Count != reference.RowCount)
                throw new InvalidDataException(
                    "A terrain probe chunk is incomplete or belongs to another generation.");
        }

        private static void RequireCell(
            WorldMapProbeManifest manifest, MapTerrainCell cell)
        {
            if (cell == null || cell.X < manifest.Bounds.XMin ||
                cell.X > manifest.Bounds.XMax ||
                cell.Y < manifest.Bounds.YMin ||
                cell.Y > manifest.Bounds.YMax)
                throw new InvalidDataException(
                    "A terrain probe cell is outside its declared bounds.");
            Guid tile;
            if (!Guid.TryParse(cell.TileUuid, out tile))
                throw new InvalidDataException(
                    "A terrain probe cell contains an invalid tile UUID.");
            if (cell.Rotation < 0 || cell.Rotation > 3 ||
                Math.Abs(cell.OffsetX) > 128 || Math.Abs(cell.OffsetY) > 128)
                throw new InvalidDataException(
                    "A terrain probe cell transform is invalid.");
            RequireCorner(cell.SouthWest);
            RequireCorner(cell.SouthEast);
            RequireCorner(cell.NorthWest);
            RequireCorner(cell.NorthEast);
        }

        private static void RequireSurfaceChunk(
            WorldMapProbeManifest manifest,
            WorldMapSurfaceChunkReference reference,
            WorldMapSurfaceChunk chunk)
        {
            if (chunk == null || !chunk.Complete ||
                chunk.SchemaVersion != manifest.SchemaVersion ||
                !String.Equals(chunk.Generation, manifest.Generation,
                    StringComparison.Ordinal) || chunk.Index != reference.Index ||
                chunk.Profiles == null ||
                chunk.Profiles.Count != reference.ProfileCount ||
                chunk.ProfileCount != reference.ProfileCount)
                throw new InvalidDataException(
                    "A sampled terrain chunk is incomplete or belongs to another generation.");
        }

        private static void RequireSurfaceProfile(
            WorldMapProbeManifest manifest, MapTerrainSurfaceProfile profile)
        {
            Guid tile;
            int count = manifest.SurfaceSampleResolution *
                manifest.SurfaceSampleResolution;
            if (profile == null || String.IsNullOrWhiteSpace(profile.Id) ||
                profile.Id.Length > 96 ||
                !Guid.TryParse(profile.TileUuid, out tile) ||
                profile.Resolution != manifest.SurfaceSampleResolution ||
                Math.Abs(profile.OffsetX) > 128 ||
                Math.Abs(profile.OffsetY) > 128 ||
                profile.DetailHeights == null || profile.Colors == null ||
                profile.MaterialWeights0 == null ||
                profile.MaterialWeights1 == null ||
                profile.DetailHeights.Count != count ||
                profile.Colors.Count != count ||
                profile.MaterialWeights0.Count != count ||
                profile.MaterialWeights1.Count != count)
                throw new InvalidDataException(
                    "A sampled terrain profile has an invalid structure.");
            for (int index = 0; index < count; index++)
            {
                if (!WorldMapUtilities.IsFinite(profile.DetailHeights[index]) ||
                    Math.Abs(profile.DetailHeights[index]) > 4096 ||
                    profile.Colors[index] < 0 ||
                    profile.Colors[index] > 0xffffff ||
                    profile.MaterialWeights0[index] < 0 ||
                    profile.MaterialWeights0[index] > 0xffffffffL ||
                    profile.MaterialWeights1[index] < 0 ||
                    profile.MaterialWeights1[index] > 0xffffffffL)
                    throw new InvalidDataException(
                        "A sampled terrain profile contains an invalid value.");
            }
        }

        private static void RequireCorner(MapCornerSample corner)
        {
            if (corner == null ||
                !WorldMapUtilities.IsFinite(corner.Elevation) ||
                corner.CliffLevel < -1024 || corner.CliffLevel > 1024)
                throw new InvalidDataException(
                    "A terrain probe corner sample is invalid.");
        }

        private static string RequireDirectory(string root)
        {
            if (String.IsNullOrWhiteSpace(root))
                throw new ArgumentException(
                    "The terrain exchange directory is required.");
            string full = Path.GetFullPath(root);
            if (!Directory.Exists(full))
                throw new DirectoryNotFoundException(
                    "The terrain exchange directory does not exist.");
            return full.TrimEnd(Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
        }

        private static string ResolveOwnedFile(
            string root, string fileName)
        {
            if (String.IsNullOrWhiteSpace(fileName) ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                !String.Equals(fileName, Path.GetFileName(fileName),
                    StringComparison.Ordinal))
                throw new InvalidDataException(
                    "The terrain exchange contains an unsafe file path.");
            string full = Path.GetFullPath(Path.Combine(root, fileName));
            string prefix = root + Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix,
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    "The terrain exchange attempted to leave its directory.");
            if (!File.Exists(full))
                throw new FileNotFoundException(
                    "A committed terrain probe chunk is missing.", full);
            return full;
        }

        private static byte[] ReadBounded(string path, int maximum)
        {
            FileInfo file = new FileInfo(path);
            if (file.Length <= 0 || file.Length > maximum)
                throw new InvalidDataException(
                    "A terrain exchange file has an unsafe size.");
            return File.ReadAllBytes(path);
        }

        // Scrap Mechanic's sm.json writer emits every Lua number as a JSON
        // real (for example 63.0), even when the versioned wire contract
        // requires an integer. JavaScriptSerializer refuses to bind that
        // token directly to Int32/Int64. Normalize only mathematically
        // integral numeric tokens while lexing outside JSON strings; decimal
        // elevations and all string contents remain byte-semantically intact.
        internal static string NormalizeIntegralJsonNumbers(string json)
        {
            if (String.IsNullOrEmpty(json)) return json;
            StringBuilder result = new StringBuilder(json.Length);
            bool inString = false;
            bool escaped = false;
            int index = 0;
            while (index < json.Length)
            {
                char current = json[index];
                if (inString)
                {
                    result.Append(current);
                    if (escaped) escaped = false;
                    else if (current == '\\') escaped = true;
                    else if (current == '"') inString = false;
                    index++;
                    continue;
                }
                if (current == '"')
                {
                    inString = true;
                    result.Append(current);
                    index++;
                    continue;
                }
                if (current == '-' || (current >= '0' && current <= '9'))
                {
                    int start = index;
                    if (json[index] == '-') index++;
                    while (index < json.Length &&
                        json[index] >= '0' && json[index] <= '9') index++;
                    int integerEnd = index;
                    bool zeroFraction = false;
                    if (index + 1 < json.Length && json[index] == '.' &&
                        json[index + 1] == '0')
                    {
                        int fraction = index + 1;
                        while (fraction < json.Length &&
                            json[fraction] == '0') fraction++;
                        if (fraction == json.Length ||
                            (json[fraction] != 'e' && json[fraction] != 'E' &&
                             json[fraction] != '.' &&
                             !(json[fraction] >= '0' && json[fraction] <= '9')))
                        {
                            zeroFraction = true;
                            index = fraction;
                        }
                    }
                    if (zeroFraction)
                        result.Append(json, start, integerEnd - start);
                    else
                    {
                        index = start;
                        while (index < json.Length &&
                            (json[index] == '-' || json[index] == '+' ||
                             json[index] == '.' || json[index] == 'e' ||
                             json[index] == 'E' ||
                             (json[index] >= '0' && json[index] <= '9')))
                        {
                            result.Append(json[index]);
                            index++;
                        }
                    }
                    continue;
                }
                result.Append(current);
                index++;
            }
            return result.ToString();
        }
    }
}
