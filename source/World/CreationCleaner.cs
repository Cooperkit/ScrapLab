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
        public int SalvageObjects { get; set; }
        public int EnvironmentObjects { get; set; }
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
        public string EntityKind { get; set; }
        public string ObjectFamily { get; set; }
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
        public QuaternionInfo Rotation { get; set; }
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
        internal List<long> HarvestableIds;
        // Keep the authoritative Harvestable table cell so downstream map
        // audits can prove that decoded payload coordinates land in the same
        // cell (or an immediately adjacent cell for boundary-spanning props).
        internal int HarvestableCellX;
        internal int HarvestableCellY;
        internal string HarvestableColor;
        // World Map-only exact geometry. These fields never enter cleanup
        // requests or the public cleaner page contract.
        internal PositionInfo PhysicalBoundsMinimum;
        internal PositionInfo PhysicalBoundsMaximum;
        internal int PhysicalGeometryShapeCount;
        internal int PhysicalGeometryOmittedCount;
        internal int NonVisualShapeCount;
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
        internal List<PhysicalCreationBodyRecord> PhysicalBodies;
        internal List<PhysicalCreationShapeRecord> PhysicalShapes;
        internal List<PhysicalCreationJointRecord> PhysicalJoints;
        internal int PhysicalGeometryInvalidBodyCount;
        internal int PhysicalGeometryInvalidShapeCount;
        internal readonly Dictionary<string, List<CreationInfo>> QueryCache =
            new Dictionary<string, List<CreationInfo>>(StringComparer.Ordinal);
        internal readonly Queue<string> QueryCacheOrder = new Queue<string>();
    }

    internal static class CreationCleaner
    {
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

        private sealed class ShapeDefinition
        {
            internal string Uuid;
            internal string Name;
            internal string Source;
            internal string Family;
            internal bool InventoryVisible;
            internal bool Protected;
            internal bool Salvage;
        }

        private sealed class HarvestableDefinition
        {
            internal string Uuid;
            internal string Name;
            internal string Source;
            internal string Family;
            internal bool Protected;
            internal bool Scripted;
        }

        private sealed class DefinitionCatalog
        {
            internal readonly Dictionary<string, ShapeDefinition> Shapes =
                new Dictionary<string, ShapeDefinition>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, HarvestableDefinition> Harvestables =
                new Dictionary<string, HarvestableDefinition>(StringComparer.OrdinalIgnoreCase);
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
            return Scan(path, cancellation, report, false);
        }

        internal static CreationScanSnapshot Scan(
            string path,
            CancellationToken cancellation,
            Action<CreationScanProgress> report,
            bool includePhysicalGeometry)
        {
            return ScanWorldRecords(path, cancellation, report, includePhysicalGeometry, 0, null);
        }

        // A map projection is never a cleanup candidate. Keep the cleaner on
        // the complete database. Scope only the read-only map scans and reuse
        // their immutable installed definitions within one verified session.
        internal sealed class MapReader
        {
            private DefinitionCatalog catalog;

            internal CreationScanSnapshot Read(string path, int world, CancellationToken token,
                Action<CreationScanProgress> report = null)
            {
                if (world < 1 || world > 65533) throw new ArgumentOutOfRangeException("world");
                return ScanWorldRecords(path, token, report, true, world,
                    delegate { return catalog ?? (catalog = LoadDefinitions(token)); });
            }
        }

        private static CreationScanSnapshot ScanWorldRecords(string path, CancellationToken cancellation,
            Action<CreationScanProgress> report, bool includePhysicalGeometry, int selectedWorld,
            Func<DefinitionCatalog> definitionsForMap)
        {
            ValidatePath(path);
            if (RaidService.IsGameRunning())
                throw new InvalidOperationException(
                    "Scrap Mechanic is running. Close the game completely before scanning creations.");
            Report(report, 1, 8, 3, "schema", "VERIFYING SAVE",
                "Checking the database and creating a stable fingerprint.");
            cancellation.ThrowIfCancellationRequested();
            string fingerprint = Fingerprint(path);
            Dictionary<long, PhysicalCreationBodyRecord> bodies =
                new Dictionary<long, PhysicalCreationBodyRecord>();
            Dictionary<long, PhysicalCreationShapeRecord> shapes =
                new Dictionary<long, PhysicalCreationShapeRecord>();
            HashSet<long> bodyBounds = new HashSet<long>();
            List<JointRecord> joints = new List<JointRecord>();
            List<PhysicalCreationJointRecord> physicalJoints = new List<PhysicalCreationJointRecord>();
            List<ControllerRecord> controllers =
                new List<ControllerRecord>();
            Dictionary<long, ContainerRecord> containers =
                new Dictionary<long, ContainerRecord>();
            Dictionary<long, List<long>> shapeGroups =
                new Dictionary<long, List<long>>();
            List<HarvestableRecord> harvestables =
                new List<HarvestableRecord>();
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
                // Format 26 predates ShapeGroup. Only a scoped map
                // projection can operate without the cleaner's dependency table.
                bool legacyMap = selectedWorld > 0 && definitionsForMap != null &&
                    saveVersion == 26 && database.HasColumn("ScriptData", "channel") &&
                    !database.HasColumn("ScriptData", "key");
                RequireSchema(database, legacyMap);
                worldNames = WorldStorage.ReadWorldNames(database);

                Report(report, 2, 8, 14, "bodies", "READING PHYSICAL BODIES",
                    "Decoding worlds, positions, and physical state.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare(selectedWorld > 0 ?
                        "SELECT id,worldId,data FROM RigidBody WHERE worldId = ?1 ORDER BY id" :
                        "SELECT id,worldId,data FROM RigidBody ORDER BY id"))
                {
                    if (selectedWorld > 0) statement.BindInt64(1, selectedWorld);
                    while (statement.Read())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        byte[] data = statement.GetBlob(2);
                        long id = statement.GetInt64(0);
                        bool dynamic;
                        PositionInfo position;
                        QuaternionInfo rotation;
                        string transformError;
                        bool transformValid =
                            PhysicalCreationTransforms.TryDecodeBody(data,
                                out dynamic, out position, out rotation,
                                out transformError);
                        bodies[id] = new PhysicalCreationBodyRecord
                        {
                            Id = id,
                            WorldId = checked((int)statement.GetInt64(1)),
                            Dynamic = dynamic,
                            Position = position,
                            Rotation = rotation,
                            TransformValid = transformValid,
                            TransformError = transformError
                        };
                    }
                }
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare("SELECT id FROM RigidBodyBounds ORDER BY id"))
                {
                    while (statement.Read())
                        bodyBounds.Add(statement.GetInt64(0));
                }

                Report(report, 3, 8, 31, "shapes", "DECODING BUILD ITEMS",
                    "Counting compressed blocks, wedges, and placed parts.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare(selectedWorld > 0 ?
                        "SELECT id,bodyId,data FROM ChildShape WHERE bodyId IN (SELECT id FROM RigidBody WHERE worldId = ?1) ORDER BY id" :
                        "SELECT id,bodyId,data FROM ChildShape ORDER BY id"))
                {
                    if (selectedWorld > 0) statement.BindInt64(1, selectedWorld);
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
                        PhysicalCreationShapeRecord shape =
                            PhysicalCreationTransforms.DecodeShape(
                                id, bodyId, data);
                        shapes[id] = shape;
                        PhysicalCreationBodyRecord body;
                        if (bodies.TryGetValue(bodyId, out body))
                            body.Shapes.Add(id);
                    }
                }

                Report(report, 4, 8, 51, "joints", "GROUPING CREATIONS",
                    "Joining bodies connected through bearings, pistons, and joints.");
                using (SqliteDatabase.SqliteStatement statement =
                    database.Prepare(
                        "SELECT id,childShapeIdA,childShapeIdB,data FROM Joint ORDER BY id"))
                {
                    while (statement.Read())
                    {
                        if (includePhysicalGeometry)
                            physicalJoints.Add(PhysicalCreationTransforms.DecodeJoint(
                                statement.GetInt64(0), statement.GetInt64(1),
                                statement.GetInt64(2), statement.GetBlob(3)));
                        joints.Add(new JointRecord
                        {
                            Id = statement.GetInt64(0),
                            ShapeA = statement.GetInt64(1),
                            ShapeB = statement.GetInt64(2)
                        });
                    }
                }

                Report(report, 5, 8, 63, "dependencies", "CHECKING DEPENDENCIES",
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
                if (!legacyMap)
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
                using (SqliteDatabase.SqliteStatement statement = database.Prepare(
                    selectedWorld > 0 ?
                    "SELECT id,worldId,x,y,size,data FROM Harvestable WHERE worldId = ?1 ORDER BY id" :
                    "SELECT id,worldId,x,y,size,data FROM Harvestable ORDER BY id"))
                {
                    if (selectedWorld > 0) statement.BindInt64(1, selectedWorld);
                    int seen = 0;
                    while (statement.Read())
                    {
                        if ((seen++ & 2047) == 0)
                            cancellation.ThrowIfCancellationRequested();
                        harvestables.Add(new HarvestableRecord
                        {
                            Id = statement.GetInt64(0),
                            WorldId = checked((int)statement.GetInt64(1)),
                            CellX = checked((int)statement.GetInt64(2)),
                            CellY = checked((int)statement.GetInt64(3)),
                            Size = checked((int)statement.GetInt64(4)),
                            Data = statement.GetBlob(5)
                        });
                    }
                }
            }

            if (!String.Equals(fingerprint, Fingerprint(path),
                StringComparison.OrdinalIgnoreCase))
                throw new IOException(
                    "The save changed while creations were being scanned. Run the scan again.");

            Report(report, 6, 8, 74, "classify", "CLASSIFYING RESULTS",
                "Separating player candidates, loose parts, and protected structures.");
            DefinitionCatalog definitions = definitionsForMap == null ? LoadDefinitions(cancellation) : definitionsForMap();
            UnionFind union = new UnionFind(bodies.Keys);
            HashSet<long> groundBodies = new HashSet<long>();
            foreach (JointRecord joint in joints)
            {
                PhysicalCreationShapeRecord left;
                if (!shapes.TryGetValue(joint.ShapeA, out left))
                    continue;
                if (joint.ShapeB == -1)
                {
                    groundBodies.Add(left.BodyId);
                    continue;
                }
                PhysicalCreationShapeRecord right;
                if (shapes.TryGetValue(joint.ShapeB, out right))
                    union.Union(left.BodyId, right.BodyId);
            }

            Dictionary<long, CreationInfo> grouped =
                new Dictionary<long, CreationInfo>();
            foreach (PhysicalCreationBodyRecord body in bodies.Values)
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
            foreach (PhysicalCreationShapeRecord shape in shapes.Values)
            {
                CreationInfo creation;
                if (!creationByBody.TryGetValue(shape.BodyId, out creation))
                    continue;
                creation.ShapeIds.Add(shape.Id);
                creation.ShapeCount++;
                if (shape.Type == PhysicalCreationTransforms.ShapeBlock)
                    creation.BlockCount += shape.Quantity;
                else if (shape.Type == PhysicalCreationTransforms.ShapeWedge)
                    creation.WedgeCount += shape.Quantity;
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
                    ShapeDefinition shapeDefinition;
                    definitions.Shapes.TryGetValue(shape.Uuid, out shapeDefinition);
                    bool unknown = shapeDefinition == null;
                    item = new CreationItemInfo
                    {
                        Uuid = shape.Uuid,
                        Name = FriendlyShapeName(shape.Uuid, shapeDefinition,
                            catalog == null ? null : catalog.Name),
                        Description = catalog == null ? String.Empty : catalog.Description,
                        IconDataUrl = catalog == null ? String.Empty : catalog.IconDataUrl,
                        Quantity = 0,
                        Kind = shape.Type == PhysicalCreationTransforms.ShapeBlock
                            ? "BLOCK" : (shape.Type ==
                                PhysicalCreationTransforms.ShapeWedge
                                    ? "WEDGE" : "PART"),
                        InventoryVisible = shapeDefinition != null &&
                            shapeDefinition.InventoryVisible,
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
                PhysicalCreationShapeRecord left;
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
            Dictionary<long, JointRecord> jointById = joints.ToDictionary(
                item => item.Id, item => item);
            foreach (ControllerRecord controller in controllers)
            {
                CreationInfo creation = null;
                PhysicalCreationShapeRecord hostShape;
                if (controller.HostType == 1 &&
                    shapes.TryGetValue(controller.HostId, out hostShape))
                    creationByBody.TryGetValue(hostShape.BodyId, out creation);
                else if (controller.HostType == 2)
                {
                    JointRecord hostJoint;
                    if (jointById.TryGetValue(controller.HostId, out hostJoint) &&
                        shapes.TryGetValue(hostJoint.ShapeA, out hostShape))
                    {
                        creationByBody.TryGetValue(hostShape.BodyId, out creation);
                        if (creation != null && hostJoint.ShapeB != -1)
                        {
                            PhysicalCreationShapeRecord secondShape;
                            CreationInfo secondCreation;
                            if (!shapes.TryGetValue(hostJoint.ShapeB, out secondShape) ||
                                !creationByBody.TryGetValue(secondShape.BodyId,
                                    out secondCreation) ||
                                !Object.ReferenceEquals(creation, secondCreation))
                                creation.DependencyClosureComplete = false;
                        }
                    }
                }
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
                Classify(creation, definitions);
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
                foreach (long bodyId in creation.BodyIds)
                {
                    PhysicalCreationBodyRecord physicalBody;
                    if (bodies.TryGetValue(bodyId, out physicalBody))
                        physicalBody.CreationKey = creation.Key;
                }
            }

            List<CreationInfo> creations = grouped.Values.ToList();
            Report(report, 7, 8, 85, "environment", "INDEXING ENVIRONMENT",
                "Cataloging trees, rocks, props, debris, and protected world systems.");
            foreach (HarvestableRecord harvestable in harvestables)
            {
                cancellation.ThrowIfCancellationRequested();
                CreationInfo environment = CreateHarvestableInfo(
                    harvestable, fingerprint, worldNames, definitions);
                if (environment != null)
                    creations.Add(environment);
            }
            creations.Sort(DefaultCreationComparison);
            Dictionary<string, CreationInfo> byKey = creations.ToDictionary(
                item => item.Key, item => item,
                StringComparer.OrdinalIgnoreCase);
            CreationScanSummary summary = BuildSummary(
                path, fingerprint, saveVersion, databaseStatus,
                creations, worldNames);
            Report(report, 8, 8, 100, "complete", "WORLD OBJECT INDEX READY",
                creations.Count.ToString(CultureInfo.InvariantCulture) +
                " creation and environment records indexed safely.");
            List<PhysicalCreationBodyRecord> physicalBodies =
                includePhysicalGeometry
                    ? bodies.Values.Where(item => selectedWorld > 0 || item.WorldId == 1).ToList()
                    : new List<PhysicalCreationBodyRecord>();
            HashSet<long> physicalBodyIds = new HashSet<long>(
                physicalBodies.Select(item => item.Id));
            List<PhysicalCreationShapeRecord> physicalShapes =
                includePhysicalGeometry
                    ? shapes.Values.Where(item =>
                        physicalBodyIds.Contains(item.BodyId)).ToList()
                    : new List<PhysicalCreationShapeRecord>();
            return new CreationScanSnapshot
            {
                Path = Path.GetFullPath(path),
                Fingerprint = fingerprint,
                Summary = summary,
                Creations = creations,
                ByKey = byKey,
                PhysicalBodies = physicalBodies,
                PhysicalShapes = physicalShapes,
                PhysicalJoints = selectedWorld == 0 ? physicalJoints : physicalJoints.Where(j =>
                    shapes.ContainsKey(j.ShapeA) || shapes.ContainsKey(j.ShapeB)).ToList(),
                PhysicalGeometryInvalidBodyCount = physicalBodies.Count(
                    item => !item.TransformValid),
                PhysicalGeometryInvalidShapeCount = physicalShapes.Count(
                    item => !item.TransformValid)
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
                        long orphanControllers = Scalar(database,
                            "SELECT COUNT(*) FROM Controller c " +
                            "LEFT JOIN ChildShape s ON c.hostType=1 AND s.id=c.hostId " +
                            "LEFT JOIN Joint j ON c.hostType=2 AND j.id=c.hostId " +
                            "WHERE (c.hostType=1 AND s.id IS NULL) OR " +
                            "(c.hostType=2 AND j.id IS NULL)");
                        if (orphanShapes != 0 || orphanJoints != 0 ||
                            orphanControllers != 0)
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

        private static void RequireSchema(SqliteDatabase database, bool legacyMap)
        {
            string[] tables =
            {
                "RigidBody", "ChildShape", "Joint", "RigidBodyBounds",
                "Controller", "Container", "ShapeGroup", "Harvestable"
            };
            foreach (string table in tables)
            {
                if (legacyMap && table == "ShapeGroup") continue;
                if (Scalar(database,
                    "SELECT COUNT(*) FROM sqlite_master WHERE " +
                    "(type='table' OR type='view') AND name='" + table + "'") == 0)
                    throw new InvalidDataException(
                        "The selected save is missing the " + table + " table.");
            }
        }

        private static CreationInfo NewCreation(
            PhysicalCreationBodyRecord body,
            IDictionary<int, string> worldNames)
        {
            return new CreationInfo
            {
                EntityKind = "PHYSICAL CREATION",
                ObjectFamily = "CREATIONS",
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
                ShapeGroupIds = new List<long>(),
                HarvestableIds = new List<long>()
            };
        }

        private static void Classify(
            CreationInfo creation, DefinitionCatalog definitions)
        {
            int visible = creation.Items.Count(item => item.InventoryVisible);
            int internalOnly = creation.Items.Count - visible;
            creation.HasUnknownItems = creation.Items.Any(item => item.Unknown);
            List<ShapeDefinition> metadata = creation.Items.Select(item =>
            {
                ShapeDefinition definition;
                definitions.Shapes.TryGetValue(item.Uuid, out definition);
                return definition;
            }).Where(item => item != null).ToList();
            bool explicitSystem = metadata.Any(item => item.Protected);
            bool salvage = metadata.Count > 0 && metadata.All(item => item.Salvage);
            bool systemWorld = ContainsAny(creation.WorldName,
                "warehouse", "dungeon", "tutorial", "final boss",
                "mining hub", "drill site", "drillbot", "scrapyard",
                "station", "hideout");
            bool extreme = creation.ShapeCount >= 10000 ||
                creation.BlockCount >= 1000000;
            if (salvage || extreme || systemWorld || explicitSystem ||
                (visible == 0 && internalOnly > 0 && !creation.HasUnknownItems))
            {
                if (salvage && !extreme && !systemWorld && !explicitSystem)
                {
                    creation.ObjectFamily = "SALVAGE & DEBRIS";
                    creation.Classification = "LOOSE SALVAGE & DEBRIS";
                    creation.Confidence = "REGISTERED REMAINS";
                    creation.CanDelete = creation.DependencyClosureComplete;
                    creation.SafetyEvidence.Add(
                        "Every internal shape belongs to a registered physical salvage family.");
                }
                else
                {
                    creation.ObjectFamily = "PROTECTED SYSTEMS";
                    creation.Classification = "PROTECTED WORLD STRUCTURE";
                    creation.Confidence = "CONFIRMED SYSTEM";
                    creation.ProtectionReason = extreme
                    ? "System-scale body exceeds safe player-creation limits."
                    : systemWorld
                        ? "Generated system-world structure is permanently view-only."
                        : explicitSystem
                            ? "Registered progression or generated-system shapes are permanently view-only."
                        : "Every decoded shape is an internal, non-inventory game object.";
                    creation.CanDelete = false;
                    creation.SafetyEvidence.Add(creation.ProtectionReason);
                }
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

            if (creation.Classification == "LOOSE PHYSICAL PART")
                creation.ObjectFamily = "SALVAGE & DEBRIS";

            if (creation.HasUnknownItems)
                creation.SafetyEvidence.Add(
                    "One or more UUIDs do not have a local inventory description.");
            if (creation.NonEmptyContainers > 0)
                creation.SafetyEvidence.Add(
                    "Non-empty storage will be deleted with this creation.");
        }

        private static CreationInfo CreateHarvestableInfo(
            HarvestableRecord record, string fingerprint,
            IDictionary<int, string> worldNames, DefinitionCatalog definitions)
        {
            if (record == null || record.Data == null || record.Data.Length < 52)
                return null;
            string uuid = ReadUuid(record.Data, 20);
            HarvestableDefinition definition;
            definitions.Harvestables.TryGetValue(uuid, out definition);
            bool protectedObject = definition == null || definition.Protected;
            string name = definition == null
                ? "Unknown Environment Object " + uuid.Substring(0, 8)
                : definition.Name;
            CreationItemInfo item = new CreationItemInfo
            {
                Uuid = uuid,
                Name = name,
                Description = definition == null ? String.Empty :
                    "Registered in " + definition.Source + ".",
                IconDataUrl = String.Empty,
                Quantity = 1,
                Kind = "HARVESTABLE",
                InventoryVisible = false,
                Unknown = definition == null,
                ValueScore = 0,
                ValueTier = "WORLD OBJECT"
            };
            CreationInfo creation = new CreationInfo
            {
                Key = ObjectKey(fingerprint, "harvestable", record.WorldId, record.Id),
                Name = name,
                EntityKind = "HARVESTABLE",
                ObjectFamily = definition == null ? "ENVIRONMENT" : definition.Family,
                Classification = protectedObject
                    ? "PROTECTED WORLD STRUCTURE" : "ENVIRONMENT OBJECT",
                Confidence = protectedObject
                    ? (definition == null ? "UNKNOWN REGISTRY" : "CONFIRMED SYSTEM")
                    : "REGISTERED ENVIRONMENT",
                ProtectionReason = protectedObject
                    ? (definition == null
                        ? "The harvestable UUID is not present in the installed registry."
                        : "This harvestable belongs to a progression or system family.")
                    : "Environment deletion is locked until the object's script-storage closure is proven.",
                CanDelete = false,
                IndividualOnly = false,
                Dynamic = false,
                Anchored = true,
                GroundAnchored = true,
                HasStorage = false,
                HasUnknownItems = definition == null,
                DependencyClosureComplete = false,
                WorldId = record.WorldId,
                WorldName = WorldStorage.ResolveName(worldNames, record.WorldId),
                Position = new PositionInfo
                {
                    // Scrap Mechanic serializes the horizontal payload as
                    // world Y followed by world X. Offsets 40/44 therefore
                    // cannot be copied into X/Y in their byte order.
                    X = ReadBigFloat(record.Data, 44),
                    Y = ReadBigFloat(record.Data, 40),
                    Z = ReadBigFloat(record.Data, 36)
                },
                Rotation = ReadHarvestableRotation(record.Data),
                HarvestableColor = ReadHarvestableColor(record.Data),
                ShapeCount = 1,
                RepresentativeUuid = uuid,
                SafetyEvidence = new List<string>(),
                Items = new List<CreationItemInfo> { item },
                BodyIds = new List<long>(),
                ShapeIds = new List<long>(),
                JointIds = new List<long>(),
                ControllerIds = new List<long>(),
                ContainerIds = new List<long>(),
                ShapeGroupIds = new List<long>(),
                HarvestableIds = new List<long> { record.Id },
                HarvestableCellX = record.CellX,
                HarvestableCellY = record.CellY
            };
            creation.SafetyEvidence.Add(creation.ProtectionReason);
            if (definition != null && definition.Scripted)
                creation.SafetyEvidence.Add(
                    "This object has a game script and may own state outside its Harvestable row.");
            else if (!protectedObject)
                creation.SafetyEvidence.Add(
                    "The object is visible for auditing but remains read-only in this safety revision.");
            return creation;
        }

        internal static string ReadHarvestableColor(byte[] data)
        {
            // Known harvestable payload: transform through byte 63, a four-byte
            // state field, then RGBA. Unlike ChildShape paint this is RGB, not BGR.
            // Alpha belongs to the saved color; it must not fade the whole tree.
            if (data == null || data.Length < 72 || data[0] != 5)
                return String.Empty;
            return "#" + data[68].ToString("x2", CultureInfo.InvariantCulture) +
                data[69].ToString("x2", CultureInfo.InvariantCulture) +
                data[70].ToString("x2", CultureInfo.InvariantCulture);
        }

        internal static QuaternionInfo ReadHarvestableRotation(byte[] data)
        {
            if (data == null || data.Length < 64)
                return new QuaternionInfo { W = 1 };
            // Static harvestables serialize W,Z,Y,X, just as their position
            // is stored Z,Y,X. Upright Y-up models often have X==W and Y==Z,
            // hiding a reversed read until an object has authored pitch/roll.
            double w = ReadBigFloat(data, 48), z = ReadBigFloat(data, 52),
                y = ReadBigFloat(data, 56), x = ReadBigFloat(data, 60);
            double length = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (Double.IsNaN(length) || Double.IsInfinity(length) ||
                length < 0.000001 || length > 1.01)
                return new QuaternionInfo { W = 1 };
            return new QuaternionInfo
            {
                X = x / length, Y = y / length,
                Z = z / length, W = w / length
            };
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
            if (creation.Classification == "LOOSE PHYSICAL PART" ||
                creation.Classification == "LOOSE SALVAGE & DEBRIS")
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
                    item.Classification == "PROTECTED WORLD STRUCTURE"),
                SalvageObjects = creations.Count(item =>
                    item.ObjectFamily == "SALVAGE & DEBRIS"),
                EnvironmentObjects = creations.Count(item =>
                    item.EntityKind == "HARVESTABLE" &&
                    item.Classification != "PROTECTED WORLD STRUCTURE"),
                TotalBodies = creations.Sum(item => item.BodyCount),
                TotalShapeRecords = creations.Where(item =>
                    item.EntityKind != "HARVESTABLE").Sum(item => item.ShapeCount),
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

        private static DefinitionCatalog LoadDefinitions(
            CancellationToken cancellation)
        {
            DefinitionCatalog result = new DefinitionCatalog();
            string game = GameInstallLocator.Find();
            if (String.IsNullOrEmpty(game)) return result;
            Regex uuidPattern = new Regex(
                "\\\"uuid\\\"\\s*:\\s*\\\"([0-9a-fA-F-]{36})\\\"",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            Regex inventoryPattern = new Regex(
                "\\\"showInInventory\\\"\\s*:\\s*(true|false)",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            string[] shapeRoots =
            {
                Path.Combine(game, "Data", "Objects", "Database", "ShapeSets"),
                Path.Combine(game, "Survival", "Objects", "Database", "ShapeSets")
            };
            foreach (string root in shapeRoots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string path in Directory.GetFiles(
                    root, "*.shapeset", SearchOption.AllDirectories))
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        ReadShapeDefinitions(File.ReadAllText(path, Encoding.UTF8),
                            path, uuidPattern, inventoryPattern, result);
                    }
                    catch { }
                }
            }
            string harvestableRoot = Path.Combine(game, "Survival", "Harvestables");
            if (Directory.Exists(harvestableRoot))
            {
                foreach (string path in Directory.GetFiles(harvestableRoot,
                    "*.harvestableset", SearchOption.AllDirectories))
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        ReadHarvestableDefinitions(
                            File.ReadAllText(path, Encoding.UTF8), path,
                            uuidPattern, result);
                    }
                    catch { }
                }
            }
            return result;
        }

        private static void ReadShapeDefinitions(
            string text, string path, Regex uuidPattern, Regex inventoryPattern,
            DefinitionCatalog result)
        {
            if (String.IsNullOrEmpty(text)) return;
            string source = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (Match uuidMatch in uuidPattern.Matches(text))
            {
                int start;
                int end;
                if (!FindContainingJsonObject(text, uuidMatch.Index, out start, out end))
                    continue;
                string record = text.Substring(start, end - start + 1);
                if (uuidPattern.Matches(record).Count != 1) continue;
                string uuid = uuidMatch.Groups[1].Value.ToLowerInvariant();
                Match visible = inventoryPattern.Match(record);
                bool inventory = !visible.Success || !String.Equals(
                    visible.Groups[1].Value, "false",
                    StringComparison.OrdinalIgnoreCase);
                ShapeDefinition definition = new ShapeDefinition
                {
                    Uuid = uuid,
                    Source = source,
                    InventoryVisible = inventory,
                    Salvage = IsSalvageShape(source, uuid),
                    Protected = IsProtectedShape(source, record),
                    Family = IsSalvageShape(source, uuid)
                        ? "SALVAGE & DEBRIS" : "CREATIONS"
                };
                definition.Name = FriendlyShapeName(uuid, definition, null);
                ShapeDefinition existing;
                if (!result.Shapes.TryGetValue(uuid, out existing) ||
                    (existing.InventoryVisible && !inventory))
                    result.Shapes[uuid] = definition;
            }
        }

        private static void ReadHarvestableDefinitions(
            string text, string path, Regex uuidPattern, DefinitionCatalog result)
        {
            if (String.IsNullOrEmpty(text)) return;
            string source = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (Match uuidMatch in uuidPattern.Matches(text))
            {
                int start;
                int end;
                if (!FindContainingJsonObject(text, uuidMatch.Index, out start, out end))
                    continue;
                string record = text.Substring(start, end - start + 1);
                if (uuidPattern.Matches(record).Count != 1) continue;
                string uuid = uuidMatch.Groups[1].Value.ToLowerInvariant();
                HarvestableDefinition definition = new HarvestableDefinition
                {
                    Uuid = uuid,
                    Source = source,
                    Family = HarvestableFamily(source, record),
                    Protected = IsProtectedHarvestable(source, record),
                    Scripted = record.IndexOf("\\\"script\\\"",
                        StringComparison.OrdinalIgnoreCase) >= 0,
                    Name = HarvestableName(source, record, uuid)
                };
                result.Harvestables[uuid] = definition;
            }
        }

        private static bool IsSalvageShape(string source, string uuid)
        {
            return ContainsAny(source, "harvests_shared", "harvests_trees",
                "harvests_stones", "voxelmaterialchunk", "robotparts",
                "harvests_nonepart", "artifact") ||
                String.Equals(uuid, "5cb39ea5-554d-4c40-9d9a-6b2dd59de953",
                    StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsProtectedShape(string source, string record)
        {
            string evidence = source + " " + record;
            return ContainsAny(evidence, "warehouse", "elevator", "vault",
                "hideout", "quest", "portal", "minidungeon", "mininghub",
                "mining_hub", "builderguide", "powerstation", "power_station",
                "destructable_tape", "spaceship_survivalobject",
                "survivalobject_lights");
        }

        private static string FriendlyShapeName(
            string uuid, ShapeDefinition definition, string catalogName)
        {
            if (String.Equals(uuid, "5cb39ea5-554d-4c40-9d9a-6b2dd59de953",
                StringComparison.OrdinalIgnoreCase)) return "Scrap Metal / Haybot Spine";
            string source = definition == null ? String.Empty : definition.Source;
            if (source.Contains("harvests_trees")) return "Broken Tree Part";
            if (source.Contains("harvests_stones")) return "Broken Stone Part";
            if (source.Contains("harvests_shared") &&
                !String.IsNullOrWhiteSpace(catalogName)) return catalogName;
            if (source.Contains("harvests_shared")) return "Resource Core";
            if (source.Contains("voxelmaterialchunk")) return "Voxel Material Chunk";
            if (source.Contains("robotparts")) return "Robot Debris";
            if (source.Contains("artifact")) return "Fossil / Artifact Debris";
            if (!String.IsNullOrWhiteSpace(catalogName) &&
                !String.Equals(catalogName, "Unknown item",
                    StringComparison.OrdinalIgnoreCase)) return catalogName;
            return definition == null ? "Unknown Shape" : PrettyToken(source);
        }

        private static string HarvestableFamily(string source, string record)
        {
            if (IsProtectedHarvestable(source, record)) return "PROTECTED SYSTEMS";
            if (ContainsAny(source, "trees", "burntforest")) return "TREES";
            if (ContainsAny(source, "stones", "crystal", "sparkstone", "gaspotato"))
                return "ROCKS & MINERALS";
            if (source.Contains("farmables")) return "FARMABLES";
            if (ContainsAny(source, "fences", "fillers", "breakable"))
                return "PROPS & DEBRIS";
            if (source.Contains("loot")) return "LOOT CONTAINERS";
            if (source.Contains("plantables")) return "PLANTED OBJECTS";
            return "ENVIRONMENT";
        }

        private static bool IsProtectedHarvestable(string source, string record)
        {
            string evidence = source + " " + record;
            return ContainsAny(evidence, "survivalobjects", "minidungeon", "traps",
                "questitems", "builderquest", "storage", "warehouse", "elevator",
                "vault", "hideout", "portal", "powerstation", "mininghub");
        }

        private static string HarvestableName(
            string source, string record, string uuid)
        {
            Match path = Regex.Match(record,
                "(?:rend|file|mesh|name)\\\"?\\s*:\\s*\\\"[^\\\"]*/([^/\\\"]+)\\\"",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (path.Success)
            {
                string token = Path.GetFileNameWithoutExtension(path.Groups[1].Value);
                token = Regex.Replace(token, "^(hvs|obj|harvestable)[_-]+", String.Empty,
                    RegexOptions.IgnoreCase);
                if (!String.IsNullOrWhiteSpace(token)) return PrettyToken(token);
            }
            return PrettyToken(source) + " " + uuid.Substring(0, 8);
        }

        private static string PrettyToken(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return "World Object";
            string text = Regex.Replace(value, "[_-]+", " ");
            text = Regex.Replace(text, "([a-z])([A-Z])", "$1 $2");
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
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

        private static string ObjectKey(
            string fingerprint, string kind, int worldId, long id)
        {
            string value = fingerprint + "|" + kind + "|" +
                worldId.ToString(CultureInfo.InvariantCulture) + "|" +
                id.ToString(CultureInfo.InvariantCulture);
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
            if (value == "LOOSE SALVAGE & DEBRIS") return 0;
            if (value == "LIKELY PLAYER CREATION") return 1;
            if (value == "ANCHORED CONSTRUCTION") return 2;
            if (value == "ENVIRONMENT OBJECT") return 3;
            if (value == "UNCERTAIN") return 4;
            return 5;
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
