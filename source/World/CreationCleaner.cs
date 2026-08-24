using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace RaidRescue
{
    public sealed class CreationScanProgress
    {
        public int Stage { get; set; }
        public int StageCount { get; set; }
        public int OverallPercent { get; set; }
        public string StageKey { get; set; }
        public string StageLabel { get; set; }
        public string Message { get; set; }
    }

    public sealed class CreationScanStartResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
    }

    public sealed class CreationScanOperationStatus
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
        public string State { get; set; }
        public bool Terminal { get; set; }
        public bool CanCancel { get; set; }
        public CreationScanProgress Progress { get; set; }
        public CreationScanSummary Result { get; set; }
    }

    public sealed class CreationScanSummary
    {
        public string Path { get; set; }
        public string SaveName { get; set; }
        public string Fingerprint { get; set; }
        public long SaveVersion { get; set; }
        public string DatabaseStatus { get; set; }
        public int TotalCreations { get; set; }
        public int LikelyCreations { get; set; }
        public int LooseParts { get; set; }
        public int AnchoredCreations { get; set; }
        public int UncertainCreations { get; set; }
        public int ProtectedCreations { get; set; }
        public int TotalBodies { get; set; }
        public int TotalShapeRecords { get; set; }
        public int TotalJoints { get; set; }
        public long TotalBlocks { get; set; }
        public long TotalParts { get; set; }
        public int WorldCount { get; set; }
        public List<CreationWorldInfo> Worlds { get; set; }
    }

    public sealed class CreationWorldInfo
    {
        public int WorldId { get; set; }
        public string Name { get; set; }
        public int CreationCount { get; set; }
    }

    public sealed class CreationItemInfo
    {
        public string Uuid { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string IconDataUrl { get; set; }
        public long Quantity { get; set; }
        public string Kind { get; set; }
        public bool InventoryVisible { get; set; }
        public bool Unknown { get; set; }
        public int ValueScore { get; set; }
        public string ValueTier { get; set; }
    }

    public sealed class CreationInfo
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Classification { get; set; }
        public string Confidence { get; set; }
        public string ProtectionReason { get; set; }
        public bool CanDelete { get; set; }
        public bool IndividualOnly { get; set; }
        public bool Dynamic { get; set; }
        public bool Anchored { get; set; }
        public bool GroundAnchored { get; set; }
        public bool HasStorage { get; set; }
        public bool HasUnknownItems { get; set; }
        public bool DependencyClosureComplete { get; set; }
        public int NonEmptyContainers { get; set; }
        public int OccupiedStorageSlots { get; set; }
        public long StoredItemQuantity { get; set; }
        public int WorldId { get; set; }
        public string WorldName { get; set; }
        public PositionInfo Position { get; set; }
        public long BlockCount { get; set; }
        public long WedgeCount { get; set; }
        public long PartCount { get; set; }
        public int BodyCount { get; set; }
        public int JointCount { get; set; }
        public int ControllerCount { get; set; }
        public int ShapeCount { get; set; }
        public string RepresentativeUuid { get; set; }
        public string RepresentativeIconDataUrl { get; set; }
        public List<string> SafetyEvidence { get; set; }
        public List<CreationItemInfo> Items { get; set; }

        internal List<long> BodyIds;
        internal List<long> ShapeIds;
        internal List<long> JointIds;
        internal List<long> ControllerIds;
        internal List<long> ContainerIds;
        internal List<long> ShapeGroupIds;
    }

    public sealed class CreationPageResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public int Total { get; set; }
        public int Offset { get; set; }
        public int Limit { get; set; }
        public List<CreationInfo> Items { get; set; }
    }

    public sealed class CreationCleanupPreview
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string Token { get; set; }
        public int CreationCount { get; set; }
        public int ExcludedCount { get; set; }
        public int BodyCount { get; set; }
        public int JointCount { get; set; }
        public long BlockCount { get; set; }
        public long PartCount { get; set; }
        public int NonEmptyContainers { get; set; }
        public long StoredItemQuantity { get; set; }
        public int UnknownUuidCreations { get; set; }
        public bool RequiresStorageAcknowledgement { get; set; }
        public bool RequiresUncertainAcknowledgement { get; set; }
        public List<string> CreationKeys { get; set; }
        public List<string> Names { get; set; }
        public List<string> Worlds { get; set; }

        internal string ScanOperationId;
        internal string Fingerprint;
        internal DateTime ExpiresUtc;
    }

    public sealed class CreationCleanupStartResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
    }

    public sealed class CreationCleanupResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string BackupPath { get; set; }
        public string DatabaseStatus { get; set; }
        public int CreationsRemoved { get; set; }
        public int BodiesRemoved { get; set; }
        public int ShapesRemoved { get; set; }
        public int JointsRemoved { get; set; }
        public long BlocksRemoved { get; set; }
        public long PartsRemoved { get; set; }
    }

    public sealed class CreationCleanupOperationStatus
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
        public string State { get; set; }
        public bool Terminal { get; set; }
        public CreationScanProgress Progress { get; set; }
        public CreationCleanupResult Result { get; set; }
    }

    internal sealed class CreationScanSnapshot
    {
        internal string Path;
        internal string Fingerprint;
        internal CreationScanSummary Summary;
        internal List<CreationInfo> Creations;
        internal Dictionary<string, CreationInfo> ByKey;
    }

    internal static class CreationCleaner
    {
        private const byte ShapeBlock = 0x1f;
        private const byte ShapePart = 0x20;
        private const byte ShapeWedge = 0x28;

        private sealed class BodyRecord
        {
            internal long Id;
            internal int WorldId;
            internal bool Dynamic;
            internal PositionInfo Position;
            internal List<long> Shapes = new List<long>();
        }

        private sealed class ShapeRecord
        {
            internal long Id;
            internal long BodyId;
            internal byte Type;
            internal string Uuid;
            internal long Quantity;
        }

        private sealed class JointRecord
        {
            internal long Id;
            internal long ShapeA;
            internal long ShapeB;
        }

        private sealed class ControllerRecord
        {
            internal long Id;
            internal long HostId;
            internal int HostType;
            internal byte[] Data;
        }

        private sealed class ContainerRecord
        {
            internal long Id;
            internal bool Valid;
            internal int OccupiedSlots;
            internal long Quantity;
        }

        private sealed class ShapeVisibility
        {
            internal readonly HashSet<string> Known = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            internal readonly HashSet<string> Inventory = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
        }

        private sealed class UnionFind
        {
            private readonly Dictionary<long, long> parent;
            private readonly Dictionary<long, byte> rank;

            internal UnionFind(IEnumerable<long> values)
            {
                parent = new Dictionary<long, long>();
                rank = new Dictionary<long, byte>();
                foreach (long value in values)
                {
                    parent[value] = value;
                    rank[value] = 0;
                }
            }

            internal long Find(long value)
            {
                long root;
                if (!parent.TryGetValue(value, out root))
                    return value;
                while (root != parent[root])
                    root = parent[root];
                long cursor = value;
                while (parent[cursor] != root)
                {
                    long next = parent[cursor];
                    parent[cursor] = root;
                    cursor = next;
                }
                return root;
            }

            internal void Union(long left, long right)
            {
                if (!parent.ContainsKey(left) || !parent.ContainsKey(right))
                    return;
                long a = Find(left);
                long b = Find(right);
                if (a == b)
                    return;
                byte ar = rank[a];
                byte br = rank[b];
                if (ar < br) parent[a] = b;
                else if (ar > br) parent[b] = a;
                else { parent[b] = a; rank[a] = (byte)(ar + 1); }
            }
        }

        internal static CreationScanSnapshot Scan(
            string path,
            CancellationToken cancellation,
            Action<CreationScanProgress> report)
        {
            ValidatePath(path);
            if (RaidService.IsGameRunning())
                throw new InvalidOperationException(
                    "Scrap Mechanic is running. Close the game completely before scanning creations.");
            Report(report, 1, 7, 3, "schema", "VERIFYING SAVE",
                "Checking the database and creating a stable fingerprint.");
            cancellation.ThrowIfCancellationRequested();
            string fingerprint = Fingerprint(path);
            Dictionary<long, BodyRecord> bodies =
                new Dictionary<long, BodyRecord>();
            Dictionary<long, ShapeRecord> shapes =
                new Dictionary<long, ShapeRecord>();
            HashSet<long> bodyBounds = new HashSet<long>();
            List<JointRecord> joints = new List<JointRecord>();
            List<ControllerRecord> controllers =
                new List<ControllerRecord>();
            Dictionary<long, ContainerRecord> containers =
                new Dictionary<long, ContainerRecord>();
            Dictionary<long, List<long>> shapeGroups =
                new Dictionary<long, List<long>>();
            Dictionary<int, string> worldNames;
            long saveVersion;
            long gameTick;
            string databaseStatus;

            using (SqliteDatabase database =
                SqliteDatabase.OpenReadOnly(path))
            {
                databaseStatus = database.QuickCheck();
                if (!String.Equals(databaseStatus, "ok",
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(
                        "SQLite reported database damage. Creation scanning stopped.");
                database.ReadGameInfo(out saveVersion, out gameTick);
                RequireSchema(database);
                worldNames = WorldStorage.ReadWorldNames(database);

                Report(report, 2, 7, 14, "bodies", "READING PHYSICAL BODIES",
                    "Decoding worlds, positions, and physical state.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id,worldId,data FROM RigidBody ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        byte[] data = statement.GetBlob(2);
                        long id = statement.GetInt64(0);
                        bodies[id] = new BodyRecord
                        {
                            Id = id,
                            WorldId = checked((int)statement.GetInt64(1)),
                            Dynamic = data.Length >= 80,
                            Position = ReadBodyPosition(data)
                        };
                    }
                }
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id FROM RigidBodyBounds ORDER BY id"))
                {
                    while (statement.Read())
                        bodyBounds.Add(statement.GetInt64(0));
                }

                Report(report, 3, 7, 31, "shapes", "DECODING BUILD ITEMS",
                    "Counting compressed blocks, wedges, and placed parts.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id,bodyId,data FROM ChildShape ORDER BY id"))
                {
                    int seen = 0;
                    while (statement.Read())
                    {
                        if ((seen++ & 2047) == 0)
                            cancellation.ThrowIfCancellationRequested();
                        byte[] data = statement.GetBlob(2);
                        if (data.Length < 27)
                            continue;
                        long id = statement.GetInt64(0);
                        long bodyId = statement.GetInt64(1);
                        byte type = data.Length > 1 ? data[1] : (byte)0;
                        ShapeRecord shape = new ShapeRecord
                        {
                            Id = id,
                            BodyId = bodyId,
                            Type = type,
                            Uuid = ReadUuid(data, 11),
                            Quantity = ShapeQuantity(type, data)
                        };
                        shapes[id] = shape;
                        BodyRecord body;
                        if (bodies.TryGetValue(bodyId, out body))
                            body.Shapes.Add(id);
                    }
                }

                Report(report, 4, 7, 51, "joints", "GROUPING CREATIONS",
                    "Joining bodies connected through bearings, pistons, and joints.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare(
                        "SELECT id,childShapeIdA,childShapeIdB FROM Joint ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        joints.Add(new JointRecord
                        {
                            Id = statement.GetInt64(0),
                            ShapeA = statement.GetInt64(1),
                            ShapeB = statement.GetInt64(2)
                        });
                    }
                }

                Report(report, 5, 7, 63, "dependencies", "CHECKING DEPENDENCIES",
                    "Mapping controllers, inventories, and shape groups.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare(
                        "SELECT id,hostId,hostType,data FROM Controller ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        controllers.Add(new ControllerRecord
                        {
                            Id = statement.GetInt64(0),
                            HostId = statement.GetInt64(1),
                            HostType = checked((int)statement.GetInt64(2)),
                            Data = statement.GetBlob(3)
                        });
                    }
                }
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id,data FROM Container ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        byte[] data = statement.GetBlob(1);
                        ContainerRecord record = ReadContainer(
                            statement.GetInt64(0), data);
                        containers[record.Id] = record;
                    }
                }
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id,csId FROM ShapeGroup ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        long shapeId = statement.GetInt64(1);
                        List<long> ids;
                        if (!shapeGroups.TryGetValue(shapeId, out ids))
                        {
                            ids = new List<long>();
                            shapeGroups[shapeId] = ids;
                        }
                        ids.Add(statement.GetInt64(0));
                    }
                }
            }

            if (!String.Equals(fingerprint, Fingerprint(path),
                StringComparison.OrdinalIgnoreCase))
                throw new IOException(
                    "The save changed while creations were being scanned. Run the scan again.");

            Report(report, 6, 7, 74, "classify", "CLASSIFYING RESULTS",
                "Separating player candidates, loose parts, and protected structures.");
            ShapeVisibility shapeVisibility = LoadShapeVisibility(cancellation);
            UnionFind union = new UnionFind(bodies.Keys);
            HashSet<long> groundBodies = new HashSet<long>();
            foreach (JointRecord joint in joints)
            {
                ShapeRecord left;
                if (!shapes.TryGetValue(joint.ShapeA, out left))
                    continue;
                if (joint.ShapeB == -1)
                {
                    groundBodies.Add(left.BodyId);
                    continue;
                }
                ShapeRecord right;
                if (shapes.TryGetValue(joint.ShapeB, out right))
                    union.Union(left.BodyId, right.BodyId);
            }

            Dictionary<long, CreationInfo> grouped =
                new Dictionary<long, CreationInfo>();
            foreach (BodyRecord body in bodies.Values)
            {
                long root = union.Find(body.Id);
                CreationInfo creation;
                if (!grouped.TryGetValue(root, out creation))
                {
                    creation = NewCreation(body, worldNames);
                    grouped[root] = creation;
                }
                creation.BodyIds.Add(body.Id);
                creation.BodyCount++;
                creation.Dynamic = creation.Dynamic || body.Dynamic;
                creation.Anchored = creation.Anchored ||
                    !body.Dynamic || groundBodies.Contains(body.Id);
                creation.GroundAnchored = creation.GroundAnchored ||
                    groundBodies.Contains(body.Id);
            }

            Dictionary<long, CreationInfo> creationByBody =
                new Dictionary<long, CreationInfo>();
            foreach (CreationInfo creation in grouped.Values)
            {
                foreach (long bodyId in creation.BodyIds)
                {
                    creationByBody[bodyId] = creation;
                    if (!bodyBounds.Contains(bodyId))
                        creation.DependencyClosureComplete = false;
                }
            }

            Dictionary<CreationInfo, Dictionary<string, CreationItemInfo>> itemMaps =
                new Dictionary<CreationInfo, Dictionary<string, CreationItemInfo>>();
            foreach (ShapeRecord shape in shapes.Values)
            {
                CreationInfo creation;
                if (!creationByBody.TryGetValue(shape.BodyId, out creation))
                    continue;
                creation.ShapeIds.Add(shape.Id);
                creation.ShapeCount++;
                if (shape.Type == ShapeBlock) creation.BlockCount += shape.Quantity;
                else if (shape.Type == ShapeWedge) creation.WedgeCount += shape.Quantity;
                else creation.PartCount += Math.Max(1, shape.Quantity);

                Dictionary<string, CreationItemInfo> map;
                if (!itemMaps.TryGetValue(creation, out map))
                {
                    map = new Dictionary<string, CreationItemInfo>(
                        StringComparer.OrdinalIgnoreCase);
                    itemMaps[creation] = map;
                }
                CreationItemInfo item;
                if (!map.TryGetValue(shape.Uuid, out item))
                {
                    ItemCatalogEntry catalog = ItemCatalog.FindMetadata(shape.Uuid);
                    bool unknown = !shapeVisibility.Known.Contains(shape.Uuid) ||
                        catalog == null ||
                        String.Equals(catalog.Name, "Unknown item",
                            StringComparison.OrdinalIgnoreCase);
                    item = new CreationItemInfo
                    {
                        Uuid = shape.Uuid,
                        Name = unknown ? "Unknown shape" : catalog.Name,
                        Description = catalog == null ? String.Empty : catalog.Description,
                        IconDataUrl = catalog == null ? String.Empty : catalog.IconDataUrl,
                        Quantity = 0,
                        Kind = shape.Type == ShapeBlock ? "BLOCK" :
                            (shape.Type == ShapeWedge ? "WEDGE" : "PART"),
                        InventoryVisible = shapeVisibility.Inventory.Contains(shape.Uuid),
                        Unknown = unknown,
                        ValueScore = catalog == null ? 0 : catalog.RecoveryValue,
                        ValueTier = catalog == null ? "UNKNOWN" : catalog.RecoveryTier
                    };
                    map[shape.Uuid] = item;
                }
                item.Quantity += Math.Max(1, shape.Quantity);
            }

            foreach (JointRecord joint in joints)
            {
                ShapeRecord left;
                CreationInfo creation;
                if (shapes.TryGetValue(joint.ShapeA, out left) &&
                    creationByBody.TryGetValue(left.BodyId, out creation))
                {
                    creation.JointCount++;
                    creation.JointIds.Add(joint.Id);
                    if (joint.ShapeB != -1 && !shapes.ContainsKey(joint.ShapeB))
                        creation.DependencyClosureComplete = false;
                }
            }

            Dictionary<long, List<ControllerRecord>> controllerByCreationRoot =
                new Dictionary<long, List<ControllerRecord>>();
            foreach (ControllerRecord controller in controllers)
            {
                CreationInfo creation = null;
                ShapeRecord hostShape;
                if (controller.HostType == 1 &&
                    shapes.TryGetValue(controller.HostId, out hostShape))
                    creationByBody.TryGetValue(hostShape.BodyId, out creation);
                else if (controller.HostType == 2)
                    creationByBody.TryGetValue(controller.HostId, out creation);
                if (creation == null)
                    continue;
                creation.ControllerIds.Add(controller.Id);
                creation.ControllerCount++;
                foreach (long containerId in FindContainerReferences(
                    controller.Data, containers))
                {
                    if (!creation.ContainerIds.Contains(containerId))
                        creation.ContainerIds.Add(containerId);
                }
            }

            foreach (CreationInfo creation in grouped.Values)
            {
                foreach (long shapeId in creation.ShapeIds)
                {
                    List<long> ids;
                    if (shapeGroups.TryGetValue(shapeId, out ids))
                        creation.ShapeGroupIds.AddRange(ids);
                }
                foreach (long containerId in creation.ContainerIds)
                {
                    ContainerRecord container;
                    if (!containers.TryGetValue(containerId, out container))
                        continue;
                    creation.HasStorage = true;
                    if (!container.Valid)
                    {
                        creation.DependencyClosureComplete = false;
                        continue;
                    }
                    if (container.OccupiedSlots > 0)
                    {
                        creation.NonEmptyContainers++;
                        creation.OccupiedStorageSlots += container.OccupiedSlots;
                        creation.StoredItemQuantity += container.Quantity;
                    }
                }
                Dictionary<string, CreationItemInfo> map;
                creation.Items = itemMaps.TryGetValue(creation, out map)
                    ? map.Values.OrderByDescending(item => item.ValueScore)
                        .ThenByDescending(item => item.Quantity)
                        .ThenBy(item => item.Name,
                            StringComparer.CurrentCultureIgnoreCase).ToList()
                    : new List<CreationItemInfo>();
                Classify(creation);
                if (!creation.DependencyClosureComplete)
                {
                    creation.Classification = "PROTECTED WORLD STRUCTURE";
                    creation.Confidence = "DEPENDENCY BLOCKED";
                    creation.CanDelete = false;
                    creation.IndividualOnly = false;
                    creation.ProtectionReason =
                        "A linked inventory record could not be decoded safely.";
                    creation.SafetyEvidence.Add(creation.ProtectionReason);
                }
                NameCreation(creation);
                creation.Key = CreationKey(
                    fingerprint, creation.WorldId, creation.BodyIds);
            }

            List<CreationInfo> creations = grouped.Values.ToList();
            creations.Sort(DefaultCreationComparison);
            Dictionary<string, CreationInfo> byKey = creations.ToDictionary(
                item => item.Key, item => item,
                StringComparer.OrdinalIgnoreCase);
            CreationScanSummary summary = BuildSummary(
                path, fingerprint, saveVersion, databaseStatus,
                creations, worldNames);
            Report(report, 7, 7, 100, "complete", "CREATION INDEX READY",
                creations.Count.ToString(CultureInfo.InvariantCulture) +
                " physical creation groups indexed safely.");
            return new CreationScanSnapshot
            {
                Path = Path.GetFullPath(path),
                Fingerprint = fingerprint,
                Summary = summary,
                Creations = creations,
                ByKey = byKey
            };
        }

        internal static CreationCleanupResult Cleanup(
            CreationScanSnapshot snapshot,
            IList<CreationInfo> selected,
            CancellationToken cancellation,
            Action<CreationScanProgress> report)
        {
            CreationCleanupResult result = new CreationCleanupResult();
            string backup = String.Empty;
            bool committed = false;
            try
            {
                Report(report, 1, 6, 5, "verify", "VERIFYING CLEANUP SET",
                    "Rechecking the save fingerprint and dependency closure.");
                if (RaidService.IsGameRunning())
                    throw new InvalidOperationException(
                        "Scrap Mechanic is running. Close the game completely before cleanup.");
                if (!String.Equals(snapshot.Fingerprint,
                    Fingerprint(snapshot.Path),
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "The save changed after scanning. Rescan creations before cleanup.");
                if (selected == null || selected.Count == 0)
                    throw new InvalidOperationException(
                        "No creations were selected for cleanup.");
                if (selected.Count > 1 && selected.Any(item => item.IndividualOnly))
                    throw new InvalidOperationException(
                        "Uncertain creations can only be removed one at a time.");
                if (selected.Any(item => !item.CanDelete))
                    throw new InvalidOperationException(
                        "The cleanup set contains a protected creation.");
                cancellation.ThrowIfCancellationRequested();

                Report(report, 2, 6, 18, "backup", "CREATING VERIFIED BACKUP",
                    "Copying the original database before any write begins.");
                backup = BackupPath(snapshot.Path);
                File.Copy(snapshot.Path, backup, false);
                if (!String.Equals(ComputeSha256(snapshot.Path),
                    ComputeSha256(backup), StringComparison.OrdinalIgnoreCase))
                    throw new IOException(
                        "The database backup failed checksum verification.");
                using (SqliteDatabase check = SqliteDatabase.OpenReadOnly(backup))
                {
                    if (!String.Equals(check.QuickCheck(), "ok",
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "The database backup failed its integrity check.");
                }

                List<long> bodyIds = selected.SelectMany(item => item.BodyIds)
                    .Distinct().OrderBy(value => value).ToList();
                List<long> shapeIds = selected.SelectMany(item => item.ShapeIds)
                    .Distinct().OrderBy(value => value).ToList();
                List<long> jointIds = selected.SelectMany(item => item.JointIds)
                    .Distinct().OrderBy(value => value).ToList();
                List<long> controllerIds = selected.SelectMany(item => item.ControllerIds)
                    .Distinct().OrderBy(value => value).ToList();
                List<long> containerIds = selected.SelectMany(item => item.ContainerIds)
                    .Distinct().OrderBy(value => value).ToList();
                List<long> shapeGroupIds = selected.SelectMany(item => item.ShapeGroupIds)
                    .Distinct().OrderBy(value => value).ToList();

                Report(report, 3, 6, 36, "preflight", "PREFLIGHTING REFERENCES",
                    "Confirming every selected body and shape still matches the scan.");
                using (SqliteDatabase database =
                    SqliteDatabase.OpenReadWrite(snapshot.Path, false))
                {
                    database.Execute("BEGIN IMMEDIATE");
                    try
                    {
                        cancellation.ThrowIfCancellationRequested();
                        RequireExactCount(database, "RigidBody", "id",
                            bodyIds, bodyIds.Count);
                        RequireExactCount(database, "ChildShape", "id",
                            shapeIds, shapeIds.Count);
                        RequireExactCount(database, "RigidBodyBounds", "id",
                            bodyIds, bodyIds.Count);
                        RequireExactCount(database, "Joint", "id",
                            jointIds, jointIds.Count);
                        RequireExactCount(database, "Controller", "id",
                            controllerIds, controllerIds.Count);
                        RequireExactCount(database, "Container", "id",
                            containerIds, containerIds.Count);
                        RequireExactCount(database, "ShapeGroup", "id",
                            shapeGroupIds, shapeGroupIds.Count);

                        Report(report, 4, 6, 55, "delete", "REMOVING DEPENDENCIES",
                            "Deleting joints, controller state, inventories, and groups.");
                        string shapesSql = JoinIds(shapeIds);
                        string bodiesSql = JoinIds(bodyIds);
                        if (shapeGroupIds.Count > 0)
                            database.Execute("DELETE FROM ShapeGroup WHERE id IN (" +
                                JoinIds(shapeGroupIds) + ")");
                        if (containerIds.Count > 0)
                            database.Execute("DELETE FROM Container WHERE id IN (" +
                                JoinIds(containerIds) + ")");
                        if (controllerIds.Count > 0)
                            database.Execute("DELETE FROM Controller WHERE id IN (" +
                                JoinIds(controllerIds) + ")");
                        if (jointIds.Count > 0)
                            database.Execute("DELETE FROM Joint WHERE id IN (" +
                                JoinIds(jointIds) + ")");
                        database.Execute("DELETE FROM ChildShape WHERE id IN (" +
                            shapesSql + ")");
                        database.Execute("DELETE FROM RigidBodyBounds WHERE id IN (" +
                            bodiesSql + ")");
                        database.Execute("DELETE FROM RigidBody WHERE id IN (" +
                            bodiesSql + ")");

                        Report(report, 5, 6, 78, "integrity", "VERIFYING DATABASE",
                            "Checking integrity and proving that no selected records remain.");
                        if (!String.Equals(database.QuickCheck(), "ok",
                            StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException(
                                "SQLite integrity verification failed after cleanup.");
                        RequireExactCount(database, "RigidBody", "id", bodyIds, 0);
                        RequireExactCount(database, "ChildShape", "id", shapeIds, 0);
                        RequireExactCount(database, "RigidBodyBounds", "id", bodyIds, 0);
                        RequireExactCount(database, "Joint", "id", jointIds, 0);
                        RequireExactCount(database, "Controller", "id", controllerIds, 0);
                        RequireExactCount(database, "Container", "id", containerIds, 0);
                        RequireExactCount(database, "ShapeGroup", "id", shapeGroupIds, 0);
                        long orphanShapes = Scalar(database,
                            "SELECT COUNT(*) FROM ChildShape cs LEFT JOIN RigidBody rb " +
                            "ON rb.id=cs.bodyId WHERE rb.id IS NULL");
                        long orphanJoints = Scalar(database,
                            "SELECT COUNT(*) FROM Joint j LEFT JOIN ChildShape a " +
                            "ON a.id=j.childShapeIdA LEFT JOIN ChildShape b " +
                            "ON b.id=j.childShapeIdB WHERE a.id IS NULL OR " +
                            "(j.childShapeIdB<>-1 AND b.id IS NULL)");
                        if (orphanShapes != 0 || orphanJoints != 0)
                            throw new InvalidDataException(
                                "Cleanup would leave orphaned creation records.");
                        database.Execute("COMMIT");
                        committed = true;
                    }
                    catch
                    {
                        try { database.Execute("ROLLBACK"); }
                        catch { }
                        throw;
                    }
                }

                Report(report, 6, 6, 94, "final", "FINAL VERIFICATION",
                    "Reopening the save and checking the completed cleanup.");
                using (SqliteDatabase check =
                    SqliteDatabase.OpenReadOnly(snapshot.Path))
                {
                    result.DatabaseStatus = check.QuickCheck();
                    if (!String.Equals(result.DatabaseStatus, "ok",
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "The saved database failed final verification.");
                }
                result.Success = true;
                result.BackupPath = backup;
                result.CreationsRemoved = selected.Count;
                result.BodiesRemoved = bodyIds.Count;
                result.ShapesRemoved = shapeIds.Count;
                result.JointsRemoved = selected.Sum(item => item.JointCount);
                result.BlocksRemoved = selected.Sum(item => item.BlockCount);
                result.PartsRemoved = selected.Sum(item =>
                    item.PartCount + item.WedgeCount);
                Report(report, 6, 6, 100, "complete", "CLEANUP VERIFIED",
                    result.CreationsRemoved.ToString(CultureInfo.InvariantCulture) +
                    " creation(s) removed. The backup is ready if needed.");
                return result;
            }
            catch (Exception exception)
            {
                if (committed && !String.IsNullOrEmpty(backup) &&
                    File.Exists(backup))
                {
                    try { File.Copy(backup, snapshot.Path, true); }
                    catch (Exception restoreException)
                    {
                        result.Error = exception.Message +
                            " Backup restoration also failed: " +
                            restoreException.Message;
                        result.BackupPath = backup;
                        return result;
                    }
                }
                result.Error = exception.Message;
                result.BackupPath = backup;
                return result;
            }
        }

        internal static string Fingerprint(string path)
        {
            FileInfo file = new FileInfo(path);
            long version = 0;
            try
            {
                using (SqliteDatabase database = SqliteDatabase.OpenReadOnly(path))
                {
                    long tick;
                    database.ReadGameInfo(out version, out tick);
                }
            }
            catch { }
            return file.Length.ToString(CultureInfo.InvariantCulture) + ":" +
                file.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + ":" +
                version.ToString(CultureInfo.InvariantCulture) + ":" +
                ComputeSha256(path);
        }

        private static void RequireSchema(SqliteDatabase database)
        {
            string[] tables =
            {
                "RigidBody", "ChildShape", "Joint", "RigidBodyBounds",
                "Controller", "Container", "ShapeGroup"
            };
            foreach (string table in tables)
            {
                if (Scalar(database,
                    "SELECT COUNT(*) FROM sqlite_master WHERE " +
                    "(type='table' OR type='view') AND name='" + table + "'") == 0)
                    throw new InvalidDataException(
                        "The selected save is missing the " + table + " table.");
            }
        }

        private static CreationInfo NewCreation(
            BodyRecord body, IDictionary<int, string> worldNames)
        {
            return new CreationInfo
            {
                WorldId = body.WorldId,
                WorldName = WorldStorage.ResolveName(worldNames, body.WorldId),
                Position = body.Position,
                DependencyClosureComplete = true,
                SafetyEvidence = new List<string>(),
                Items = new List<CreationItemInfo>(),
                BodyIds = new List<long>(),
                ShapeIds = new List<long>(),
                JointIds = new List<long>(),
                ControllerIds = new List<long>(),
                ContainerIds = new List<long>(),
                ShapeGroupIds = new List<long>()
            };
        }

        private static void Classify(CreationInfo creation)
        {
            int visible = creation.Items.Count(item => item.InventoryVisible);
            int internalOnly = creation.Items.Count - visible;
            creation.HasUnknownItems = creation.Items.Any(item => item.Unknown);
            bool systemWorld = ContainsAny(creation.WorldName,
                "warehouse", "dungeon", "tutorial", "final boss",
                "mining hub", "drill site", "drillbot", "scrapyard",
                "station", "hideout");
            bool extreme = creation.ShapeCount >= 10000 ||
                creation.BlockCount >= 1000000;
            if (extreme || systemWorld ||
                (visible == 0 && internalOnly > 0 && !creation.HasUnknownItems))
            {
                creation.Classification = "PROTECTED WORLD STRUCTURE";
                creation.Confidence = "CONFIRMED SYSTEM";
                creation.ProtectionReason = extreme
                    ? "System-scale body exceeds safe player-creation limits."
                    : systemWorld
                        ? "Generated system-world structure is permanently view-only."
                        : "Every decoded shape is an internal, non-inventory game object.";
                creation.CanDelete = false;
                creation.SafetyEvidence.Add(creation.ProtectionReason);
            }
            else if (creation.BodyCount == 1 && creation.ShapeCount == 1 &&
                creation.Dynamic && visible == 1 && !creation.HasUnknownItems)
            {
                creation.Classification = "LOOSE PHYSICAL PART";
                creation.Confidence = "HIGH";
                creation.CanDelete = true;
                creation.SafetyEvidence.Add(
                    "One dynamic body containing one inventory-visible shape.");
            }
            else if (visible > 0 && internalOnly == 0 &&
                !creation.HasUnknownItems &&
                (creation.Dynamic || creation.GroundAnchored))
            {
                creation.Classification = creation.GroundAnchored
                    ? "ANCHORED CONSTRUCTION" : "LIKELY PLAYER CREATION";
                creation.Confidence = creation.GroundAnchored ? "MEDIUM" : "HIGH";
                creation.CanDelete = true;
                creation.SafetyEvidence.Add(
                    creation.GroundAnchored
                        ? "Inventory-visible shapes are joined to the world by an explicit anchor joint."
                        : "Every decoded shape is inventory-visible on a dynamic creation.");
            }
            else
            {
                creation.Classification = "UNCERTAIN";
                creation.Confidence = "REVIEW REQUIRED";
                creation.CanDelete = !systemWorld && !extreme;
                creation.IndividualOnly = creation.CanDelete;
                creation.ProtectionReason = creation.CanDelete
                    ? (!creation.Dynamic && !creation.GroundAnchored &&
                        visible > 0 && internalOnly == 0 &&
                        !creation.HasUnknownItems
                            ? "Static bodies can be player builds or generated scenery; individual review is required."
                            : "Mixed or incomplete ownership evidence; individual review required.")
                    : "System-world evidence is not safe enough for offline deletion.";
                creation.SafetyEvidence.Add(creation.ProtectionReason);
            }

            if (creation.HasUnknownItems)
                creation.SafetyEvidence.Add(
                    "One or more UUIDs do not have a local inventory description.");
            if (creation.NonEmptyContainers > 0)
                creation.SafetyEvidence.Add(
                    "Non-empty storage will be deleted with this creation.");
        }

        private static void NameCreation(CreationInfo creation)
        {
            CreationItemInfo representative = creation.Items
                .OrderByDescending(item => DistinctiveScore(item.Name))
                .ThenByDescending(item => item.ValueScore)
                .ThenByDescending(item => item.Quantity).FirstOrDefault();
            if (representative == null)
            {
                creation.Name = "Unknown Physical Creation";
                return;
            }
            creation.RepresentativeUuid = representative.Uuid;
            creation.RepresentativeIconDataUrl = representative.IconDataUrl;
            if (creation.Classification == "LOOSE PHYSICAL PART")
                creation.Name = "Loose " + representative.Name;
            else
            {
                long secondary = creation.BlockCount > 0
                    ? creation.BlockCount : creation.PartCount + creation.WedgeCount;
                string unit = creation.BlockCount > 0 ? "Block" : "Part";
                creation.Name = representative.Name + " + " +
                    secondary.ToString("N0", CultureInfo.InvariantCulture) + " " +
                    unit + (secondary == 1 ? String.Empty : "s");
            }
        }

        private static int DistinctiveScore(string name)
        {
            if (String.IsNullOrEmpty(name)) return 0;
            string lower = name.ToLowerInvariant();
            string[] important =
            {
                "seat", "chest", "engine", "controller", "drill",
                "wheel", "thruster", "craftbot", "container", "sensor"
            };
            for (int i = 0; i < important.Length; i++)
                if (lower.Contains(important[i])) return 100 - i;
            if (lower.Contains("block") || lower.Contains("wood") ||
                lower.Contains("metal") || lower.Contains("concrete"))
                return 5;
            return 30;
        }

        private static CreationScanSummary BuildSummary(
            string path, string fingerprint, long saveVersion,
            string status, IList<CreationInfo> creations,
            IDictionary<int, string> worldNames)
        {
            List<CreationWorldInfo> worlds = creations.GroupBy(item => item.WorldId)
                .OrderBy(group => group.Key)
                .Select(group => new CreationWorldInfo
                {
                    WorldId = group.Key,
                    Name = WorldStorage.ResolveName(worldNames, group.Key),
                    CreationCount = group.Count()
                }).ToList();
            return new CreationScanSummary
            {
                Path = Path.GetFullPath(path),
                SaveName = Path.GetFileName(path),
                Fingerprint = fingerprint,
                SaveVersion = saveVersion,
                DatabaseStatus = status,
                TotalCreations = creations.Count,
                LikelyCreations = creations.Count(item =>
                    item.Classification == "LIKELY PLAYER CREATION"),
                LooseParts = creations.Count(item =>
                    item.Classification == "LOOSE PHYSICAL PART"),
                AnchoredCreations = creations.Count(item =>
                    item.Classification == "ANCHORED CONSTRUCTION"),
                UncertainCreations = creations.Count(item =>
                    item.Classification == "UNCERTAIN"),
                ProtectedCreations = creations.Count(item =>
                    item.Classification == "PROTECTED WORLD STRUCTURE" ||
                    !item.CanDelete),
                TotalBodies = creations.Sum(item => item.BodyCount),
                TotalShapeRecords = creations.Sum(item => item.ShapeCount),
                TotalJoints = creations.Sum(item => item.JointCount),
                TotalBlocks = creations.Sum(item => item.BlockCount),
                TotalParts = creations.Sum(item => item.PartCount + item.WedgeCount),
                WorldCount = worlds.Count,
                Worlds = worlds
            };
        }

        private static ContainerRecord ReadContainer(long id, byte[] data)
        {
            ContainerRecord result = new ContainerRecord { Id = id };
            if (data == null || data.Length < 13)
                return result;
            int slots = ReadBigUInt16(data, 7);
            if (slots < 0 || slots > 512 || 11L + slots * 22L > data.Length)
                return result;
            result.Valid = true;
            for (int index = 0; index < slots; index++)
            {
                int offset = 11 + index * 22;
                bool occupied = false;
                for (int b = 0; b < 16; b++)
                    occupied = occupied || data[offset + b] != 0;
                if (!occupied)
                    continue;
                result.OccupiedSlots++;
                // A slot is UUID (16), flags (4), then quantity (2).  The
                // empty-slot flags are commonly FFFFFFFF and must never be
                // interpreted as an item count.
                long quantity = ReadBigUInt16(data, offset + 20);
                result.Quantity += Math.Max(1, quantity);
            }
            return result;
        }

        private static IEnumerable<long> FindContainerReferences(
            byte[] data, IDictionary<long, ContainerRecord> containers)
        {
            // Container-backed interactables store their Container row id in the
            // final four-byte field: a big-endian ushort followed by two zero
            // bytes.  Searching arbitrary tail bytes produces false ownership
            // matches because controller colors, counters, and host ids can also
            // equal a live Container id.
            if (data == null || data.Length < 4 || containers.Count == 0 ||
                data[data.Length - 2] != 0 || data[data.Length - 1] != 0)
                return Enumerable.Empty<long>();
            long value = ReadBigUInt16(data, data.Length - 4);
            if (value <= 0 || !containers.ContainsKey(value))
                return Enumerable.Empty<long>();
            return new[] { value };
        }

        private static ShapeVisibility LoadShapeVisibility(
            CancellationToken cancellation)
        {
            ShapeVisibility result = new ShapeVisibility();
            string game = GameInstallLocator.Find();
            if (String.IsNullOrEmpty(game))
                return result;
            string[] paths =
            {
                Path.Combine(game, "Data", "Objects", "Database", "ShapeSets"),
                Path.Combine(game, "Survival", "Objects", "Database", "ShapeSets")
            };
            Regex uuid = new Regex(
                "\\\"uuid\\\"\\s*:\\s*\\\"([0-9a-fA-F-]{36})\\\"",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            Regex inventory = new Regex(
                "\\\"showInInventory\\\"\\s*:\\s*(true|false)",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            foreach (string directory in paths)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Directory.Exists(directory)) continue;
                foreach (string path in Directory.GetFiles(
                    directory, "*.shapeset", SearchOption.AllDirectories))
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        ReadShapeVisibility(
                            File.ReadAllText(path, Encoding.UTF8),
                            uuid, inventory, result);
                    }
                    catch
                    {
                        // Safety-first: shapes from an unreadable definition are
                        // unknown, so they cannot enter multi-select cleanup.
                    }
                }
            }
            return result;
        }

        private static void ReadShapeVisibility(
            string text, Regex uuidPattern, Regex inventoryPattern,
            ShapeVisibility result)
        {
            if (String.IsNullOrEmpty(text)) return;
            foreach (Match uuidMatch in uuidPattern.Matches(text))
            {
                int start;
                int end;
                if (!FindContainingJsonObject(
                    text, uuidMatch.Index, out start, out end))
                    continue;
                string record = text.Substring(start, end - start + 1);
                MatchCollection recordUuids = uuidPattern.Matches(record);
                if (recordUuids.Count != 1)
                    continue;
                string uuid = recordUuids[0].Groups[1].Value.ToLowerInvariant();
                result.Known.Add(uuid);
                Match visible = inventoryPattern.Match(record);
                // Scrap Mechanic's shape-set default is inventory-visible.
                // Internal/native shapes opt out explicitly with false.
                if (!visible.Success || !String.Equals(
                    visible.Groups[1].Value, "false",
                    StringComparison.OrdinalIgnoreCase))
                    result.Inventory.Add(uuid);
            }
        }

        private static bool FindContainingJsonObject(
            string text, int position, out int start, out int end)
        {
            start = -1;
            end = -1;
            bool quoted = false;
            bool escaped = false;
            Stack<int> objects = new Stack<int>();
            for (int index = 0; index < text.Length; index++)
            {
                char value = text[index];
                if (quoted)
                {
                    if (escaped) escaped = false;
                    else if (value == '\\') escaped = true;
                    else if (value == '"') quoted = false;
                    continue;
                }
                if (value == '"')
                {
                    quoted = true;
                    continue;
                }
                if (value == '{')
                {
                    objects.Push(index);
                }
                else if (value == '}')
                {
                    if (objects.Count == 0) return false;
                    int candidate = objects.Pop();
                    if (candidate <= position && position <= index)
                    {
                        start = candidate;
                        end = index;
                        return true;
                    }
                }
                if (index > position && objects.Count == 0)
                    break;
            }
            return false;
        }

        private static PositionInfo ReadBodyPosition(byte[] data)
        {
            if (data == null || data.Length < 55)
                return new PositionInfo();
            return new PositionInfo
            {
                X = ReadBigFloat(data, 43),
                Y = ReadBigFloat(data, 47),
                Z = ReadBigFloat(data, 51)
            };
        }

        private static float ReadBigFloat(byte[] data, int offset)
        {
            if (offset < 0 || offset + 4 > data.Length) return 0;
            byte[] value = new byte[4];
            value[0] = data[offset + 3];
            value[1] = data[offset + 2];
            value[2] = data[offset + 1];
            value[3] = data[offset];
            return BitConverter.ToSingle(value, 0);
        }

        private static string ReadUuid(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 16 > data.Length)
                return String.Empty;
            StringBuilder hex = new StringBuilder(32);
            for (int i = 15; i >= 0; i--)
                hex.Append(data[offset + i].ToString("x2",
                    CultureInfo.InvariantCulture));
            string value = hex.ToString();
            return value.Substring(0, 8) + "-" + value.Substring(8, 4) + "-" +
                value.Substring(12, 4) + "-" + value.Substring(16, 4) + "-" +
                value.Substring(20, 12);
        }

        private static long ShapeQuantity(byte type, byte[] data)
        {
            if (type != ShapeBlock && type != ShapeWedge)
                return 1;
            if (data == null || data.Length <= 46)
                return 1;
            long x = Math.Max(1, (int)data[46]);
            long y = Math.Max(1, (int)data[44]);
            long z = Math.Max(1, (int)data[42]);
            return checked(x * y * z);
        }

        private static string CreationKey(
            string fingerprint, int worldId, IList<long> bodyIds)
        {
            string value = fingerprint + "|" + worldId.ToString(
                CultureInfo.InvariantCulture) + "|" +
                String.Join(",", bodyIds.OrderBy(id => id).Select(
                    id => id.ToString(CultureInfo.InvariantCulture)).ToArray());
            using (SHA256 algorithm = SHA256.Create())
                return BitConverter.ToString(
                    algorithm.ComputeHash(Encoding.UTF8.GetBytes(value)))
                    .Replace("-", String.Empty).Substring(0, 24).ToLowerInvariant();
        }

        private static int DefaultCreationComparison(
            CreationInfo left, CreationInfo right)
        {
            int leftRank = ClassificationRank(left.Classification);
            int rightRank = ClassificationRank(right.Classification);
            int compared = leftRank.CompareTo(rightRank);
            if (compared != 0) return compared;
            compared = (left.BlockCount + left.PartCount + left.WedgeCount)
                .CompareTo(right.BlockCount + right.PartCount + right.WedgeCount);
            if (compared != 0) return compared;
            return StringComparer.CurrentCultureIgnoreCase.Compare(
                left.Name, right.Name);
        }

        internal static int ClassificationRank(string value)
        {
            if (value == "LOOSE PHYSICAL PART") return 0;
            if (value == "LIKELY PLAYER CREATION") return 1;
            if (value == "ANCHORED CONSTRUCTION") return 2;
            if (value == "UNCERTAIN") return 3;
            return 4;
        }

        private static bool ContainsAny(string value, params string[] tokens)
        {
            string lower = (value ?? String.Empty).ToLowerInvariant();
            return tokens.Any(token => lower.Contains(token));
        }

        private static int ReadBigUInt16(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 2 > data.Length) return 0;
            return (data[offset] << 8) | data[offset + 1];
        }

        private static long ReadBigUInt32(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 4 > data.Length) return 0;
            return ((long)data[offset] << 24) |
                ((long)data[offset + 1] << 16) |
                ((long)data[offset + 2] << 8) | data[offset + 3];
        }

        private static void Report(
            Action<CreationScanProgress> report, int stage, int stageCount,
            int percent, string key, string label, string message)
        {
            if (report == null) return;
            report(new CreationScanProgress
            {
                Stage = stage,
                StageCount = stageCount,
                OverallPercent = percent,
                StageKey = key,
                StageLabel = label,
                Message = message
            });
        }

        private static string ComputeSha256(string path)
        {
            using (FileStream stream = File.Open(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(stream))
                    .Replace("-", String.Empty);
        }

        private static string BackupPath(string path)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            string name = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            string stamp = DateTime.Now.ToString(
                "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            return Path.Combine(directory, name +
                ".scraplab-creation-backup-" + stamp + extension);
        }

        private static string JoinIds(IEnumerable<long> values)
        {
            return String.Join(",", values.Select(value =>
                value.ToString(CultureInfo.InvariantCulture)).ToArray());
        }

        private static void RequireExactCount(
            SqliteDatabase database, string table, string column,
            IList<long> ids, long expected)
        {
            if (ids.Count == 0)
            {
                if (expected != 0) throw new InvalidDataException();
                return;
            }
            long actual = Scalar(database, "SELECT COUNT(*) FROM " + table +
                " WHERE " + column + " IN (" + JoinIds(ids) + ")");
            if (actual != expected)
                throw new InvalidOperationException(
                    "Creation records changed after scanning. No cleanup was committed.");
        }

        private static long Scalar(SqliteDatabase database, string sql)
        {
            using (SqliteDatabase.SqliteStatement statement = database.Prepare(sql))
            {
                if (!statement.Read()) return 0;
                return statement.GetInt64(0);
            }
        }

        private static void ValidatePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Choose a Scrap Mechanic survival save first.");
            string full = Path.GetFullPath(path);
            if (!File.Exists(full))
                throw new FileNotFoundException(
                    "The selected save file does not exist.", full);
            if (new FileInfo(full).Length < 100)
                throw new InvalidDataException(
                    "The selected file is too small to be a survival save.");
        }
    }
}
