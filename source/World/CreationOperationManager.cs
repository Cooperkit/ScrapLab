using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    public sealed class CreationQuery
    {
        public string Search { get; set; }
        public int WorldId { get; set; }
        public string Classification { get; set; }
        public string ObjectFamily { get; set; }
        public string PhysicalState { get; set; }
        public bool LooseOnly { get; set; }
        public bool ShowProtected { get; set; }
        public long MinBlocks { get; set; }
        public long MaxBlocks { get; set; }
        public long MinParts { get; set; }
        public long MaxParts { get; set; }
        public int MinBodies { get; set; }
        public int MaxBodies { get; set; }
        public int MinJoints { get; set; }
        public int MaxJoints { get; set; }
        public int StorageMode { get; set; }
        public int UnknownMode { get; set; }
        public string ContainsUuid { get; set; }
        public string Sort { get; set; }
    }

    public sealed class CreationCleanupRequest
    {
        public bool UseFiltered { get; set; }
        public List<string> Keys { get; set; }
        public CreationQuery Query { get; set; }
    }

    public sealed class CreationCleanupAcknowledgement
    {
        public bool StorageLoss { get; set; }
        public bool UncertainRisk { get; set; }
    }

    internal sealed class CreationOperationManager : IDisposable
    {
        private readonly object sync = new object();
        private readonly JavaScriptSerializer serializer =
            new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        private ScanOperation scan;
        private CleanupOperation cleanup;
        private readonly Dictionary<string, CreationCleanupPreview> previews =
            new Dictionary<string, CreationCleanupPreview>(
                StringComparer.OrdinalIgnoreCase);
        private bool disposed;

        public CreationScanStartResult BeginScan(string path)
        {
            if (RaidService.IsGameRunning())
                return StartFailure(
                    "Scrap Mechanic is running. Close the game completely before scanning creations.");
            ScanOperation operation;
            lock (sync)
            {
                if (disposed)
                    return StartFailure("The creation scanner is shutting down.");
                if (scan != null && !scan.Terminal)
                    return StartFailure("A creation scan is already running.");
                if (cleanup != null && !cleanup.Terminal)
                    return StartFailure("Creation cleanup is currently running.");
                if (scan != null) scan.Cancellation.Dispose();
                previews.Clear();
                operation = new ScanOperation
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Path = path,
                    State = "queued",
                    Progress = EmptyProgress("Waiting for the scanner thread."),
                    Cancellation = new CancellationTokenSource()
                };
                operation.Worker = new Thread(new ThreadStart(
                    delegate { RunScan(operation); }))
                {
                    IsBackground = true,
                    Name = "ScrapLab Creation Scan"
                };
                scan = operation;
            }
            try
            {
                operation.Worker.Start();
                return new CreationScanStartResult
                {
                    Success = true,
                    Error = String.Empty,
                    OperationId = operation.Id
                };
            }
            catch (Exception exception)
            {
                lock (sync)
                {
                    operation.State = "failed";
                    operation.Terminal = true;
                    operation.Error = exception.Message;
                }
                return StartFailure(
                    "The creation scan could not start: " + exception.Message);
            }
        }

        public CreationScanOperationStatus GetScanStatus(string operationId)
        {
            lock (sync)
            {
                if (scan == null || !Same(scan.Id, operationId))
                    return new CreationScanOperationStatus
                    {
                        Success = false,
                        Error = "The creation scan operation was not found.",
                        OperationId = operationId ?? String.Empty,
                        State = "not_found",
                        Terminal = true,
                        CanCancel = false,
                        Progress = EmptyProgress(String.Empty)
                    };
                return new CreationScanOperationStatus
                {
                    Success = true,
                    Error = scan.Error ?? String.Empty,
                    OperationId = scan.Id,
                    State = scan.State,
                    Terminal = scan.Terminal,
                    CanCancel = !scan.Terminal && scan.State != "cancelling",
                    Progress = Copy(scan.Progress),
                    Result = scan.Terminal && scan.Snapshot != null
                        ? scan.Snapshot.Summary : null
                };
            }
        }

        public bool CancelScan(string operationId)
        {
            lock (sync)
            {
                if (scan == null || scan.Terminal || !Same(scan.Id, operationId))
                    return false;
                scan.State = "cancelling";
                scan.Cancellation.Cancel();
                return true;
            }
        }

        public CreationPageResult GetPage(
            string operationId, string queryJson, int offset, int limit)
        {
            lock (sync)
            {
                CreationScanSnapshot snapshot;
                string error;
                if (!TrySnapshot(operationId, out snapshot, out error))
                    return PageFailure(error);
                CreationQuery query = ParseQuery(queryJson);
                string cacheKey = queryJson ?? String.Empty;
                List<CreationInfo> matching;
                if (!snapshot.QueryCache.TryGetValue(cacheKey, out matching))
                {
                    matching = ApplyQuery(snapshot.Creations, query).ToList();
                    while (snapshot.QueryCacheOrder.Count >= 4)
                    {
                        string expired = snapshot.QueryCacheOrder.Dequeue();
                        snapshot.QueryCache.Remove(expired);
                    }
                    snapshot.QueryCache[cacheKey] = matching;
                    snapshot.QueryCacheOrder.Enqueue(cacheKey);
                }
                int safeOffset = Math.Max(0, offset);
                int safeLimit = Math.Max(1, Math.Min(250, limit));
                return new CreationPageResult
                {
                    Success = true,
                    Error = String.Empty,
                    Total = matching.Count,
                    Offset = safeOffset,
                    Limit = safeLimit,
                    Items = matching.Skip(safeOffset).Take(safeLimit)
                        .Select(ToRow).ToList()
                };
            }
        }

        public CreationInfo GetDetail(string operationId, string creationKey)
        {
            lock (sync)
            {
                CreationScanSnapshot snapshot;
                string error;
                if (!TrySnapshot(operationId, out snapshot, out error))
                    return null;
                CreationInfo value;
                if (!snapshot.ByKey.TryGetValue(
                    creationKey ?? String.Empty, out value))
                    return null;
                foreach (CreationItemInfo item in value.Items)
                {
                    if (!String.IsNullOrEmpty(item.IconDataUrl)) continue;
                    ItemCatalogEntry catalog = ItemCatalog.Find(item.Uuid);
                    item.IconDataUrl = catalog == null
                        ? String.Empty : catalog.IconDataUrl;
                }
                CreationItemInfo representative = value.Items.FirstOrDefault(
                    item => String.Equals(item.Uuid,
                        value.RepresentativeUuid,
                        StringComparison.OrdinalIgnoreCase));
                if (representative != null)
                    value.RepresentativeIconDataUrl = representative.IconDataUrl;
                return value;
            }
        }

        public CreationCleanupPreview BuildPreview(
            string operationId, string requestJson)
        {
            lock (sync)
            {
                CreationScanSnapshot snapshot;
                string error;
                if (!TrySnapshot(operationId, out snapshot, out error))
                    return PreviewFailure(error);
                CreationCleanupRequest request;
                try
                {
                    IDictionary<string, object> value = ParseJsonObject(requestJson);
                    object queryValue;
                    object keysValue;
                    request = new CreationCleanupRequest
                    {
                        UseFiltered = JsonBool(value, "UseFiltered", false),
                        Query = value.TryGetValue("Query", out queryValue)
                            ? ParseQueryObject(queryValue as IDictionary<string, object>)
                            : null,
                        Keys = value.TryGetValue("Keys", out keysValue)
                            ? JsonStringList(keysValue) : new List<string>()
                    };
                }
                catch
                {
                    return PreviewFailure("The cleanup request is invalid.");
                }
                if (request == null) request = new CreationCleanupRequest();
                List<CreationInfo> candidates;
                if (request.UseFiltered)
                    candidates = ApplyQuery(snapshot.Creations,
                        request.Query ?? NewQuery()).ToList();
                else
                {
                    HashSet<string> keys = new HashSet<string>(
                        request.Keys ?? new List<string>(),
                        StringComparer.OrdinalIgnoreCase);
                    candidates = snapshot.Creations.Where(item =>
                        keys.Contains(item.Key)).ToList();
                }
                int excluded = candidates.Count(item =>
                    !item.CanDelete ||
                    (request.UseFiltered && item.IndividualOnly));
                List<CreationInfo> selected = candidates.Where(item =>
                    item.CanDelete &&
                    (!request.UseFiltered || !item.IndividualOnly)).ToList();
                if (selected.Count > 1)
                {
                    int uncertain = selected.RemoveAll(item => item.IndividualOnly);
                    excluded += uncertain;
                }
                if (selected.Count == 0)
                    return PreviewFailure(
                        "No safely removable creations match this cleanup set.");
                CreationCleanupPreview preview = new CreationCleanupPreview
                {
                    Success = true,
                    Error = String.Empty,
                    Token = Guid.NewGuid().ToString("N"),
                    CreationCount = selected.Count,
                    ExcludedCount = excluded,
                    BodyCount = selected.Sum(item => item.BodyCount),
                    JointCount = selected.Sum(item => item.JointCount),
                    BlockCount = selected.Sum(item => item.BlockCount),
                    PartCount = selected.Sum(item =>
                        item.PartCount + item.WedgeCount),
                    NonEmptyContainers = selected.Sum(item =>
                        item.NonEmptyContainers),
                    StoredItemQuantity = selected.Sum(item =>
                        item.StoredItemQuantity),
                    UnknownUuidCreations = selected.Count(item =>
                        item.HasUnknownItems),
                    RequiresStorageAcknowledgement = selected.Any(item =>
                        item.NonEmptyContainers > 0),
                    RequiresUncertainAcknowledgement = selected.Count == 1 &&
                        selected[0].IndividualOnly,
                    CreationKeys = selected.Select(item => item.Key).ToList(),
                    Names = selected.Take(100).Select(item => item.Name).ToList(),
                    Worlds = selected.Select(item => item.WorldName).Distinct(
                        StringComparer.CurrentCultureIgnoreCase).OrderBy(
                            value => value,
                            StringComparer.CurrentCultureIgnoreCase).ToList(),
                    ScanOperationId = operationId,
                    Fingerprint = snapshot.Fingerprint,
                    ExpiresUtc = DateTime.UtcNow.AddMinutes(10)
                };
                previews[preview.Token] = preview;
                PurgePreviews();
                return preview;
            }
        }

        public CreationCleanupStartResult BeginCleanup(
            string token, string acknowledgementJson)
        {
            CleanupOperation operation;
            lock (sync)
            {
                if (disposed)
                    return CleanupStartFailure(
                        "The creation cleaner is shutting down.");
                if (cleanup != null && !cleanup.Terminal)
                    return CleanupStartFailure(
                        "Creation cleanup is already running.");
                CreationCleanupPreview preview;
                if (!previews.TryGetValue(token ?? String.Empty, out preview) ||
                    preview.ExpiresUtc < DateTime.UtcNow)
                    return CleanupStartFailure(
                        "The cleanup review expired. Build it again.");
                CreationScanSnapshot snapshot;
                string error;
                if (!TrySnapshot(preview.ScanOperationId,
                    out snapshot, out error))
                    return CleanupStartFailure(error);
                CreationCleanupAcknowledgement acknowledgement;
                try
                {
                    IDictionary<string, object> value =
                        ParseJsonObject(acknowledgementJson);
                    acknowledgement = new CreationCleanupAcknowledgement
                    {
                        StorageLoss = JsonBool(value, "StorageLoss", false),
                        UncertainRisk = JsonBool(value, "UncertainRisk", false)
                    };
                }
                catch
                {
                    return CleanupStartFailure(
                        "The cleanup acknowledgement is invalid.");
                }
                if (acknowledgement == null)
                    acknowledgement = new CreationCleanupAcknowledgement();
                if (preview.RequiresStorageAcknowledgement &&
                    !acknowledgement.StorageLoss)
                    return CleanupStartFailure(
                        "Stored-item loss must be acknowledged before cleanup.");
                if (preview.RequiresUncertainAcknowledgement &&
                    !acknowledgement.UncertainRisk)
                    return CleanupStartFailure(
                        "The uncertain-creation warning must be acknowledged.");
                List<CreationInfo> selected = new List<CreationInfo>();
                foreach (string key in preview.CreationKeys)
                {
                    CreationInfo creation;
                    if (!snapshot.ByKey.TryGetValue(key, out creation))
                        return CleanupStartFailure(
                            "A reviewed creation is no longer available.");
                    selected.Add(creation);
                }
                previews.Remove(preview.Token);
                if (cleanup != null) cleanup.Cancellation.Dispose();
                operation = new CleanupOperation
                {
                    Id = Guid.NewGuid().ToString("N"),
                    State = "queued",
                    Progress = EmptyProgress("Waiting for the cleanup thread."),
                    Snapshot = snapshot,
                    Selected = selected,
                    Cancellation = new CancellationTokenSource()
                };
                operation.Worker = new Thread(new ThreadStart(
                    delegate { RunCleanup(operation); }))
                {
                    IsBackground = true,
                    Name = "ScrapLab Creation Cleanup"
                };
                cleanup = operation;
            }
            try
            {
                operation.Worker.Start();
                return new CreationCleanupStartResult
                {
                    Success = true,
                    Error = String.Empty,
                    OperationId = operation.Id
                };
            }
            catch (Exception exception)
            {
                lock (sync)
                {
                    operation.Terminal = true;
                    operation.State = "failed";
                    operation.Error = exception.Message;
                }
                return CleanupStartFailure(
                    "Creation cleanup could not start: " + exception.Message);
            }
        }

        public CreationCleanupOperationStatus GetCleanupStatus(
            string operationId)
        {
            lock (sync)
            {
                if (cleanup == null || !Same(cleanup.Id, operationId))
                    return new CreationCleanupOperationStatus
                    {
                        Success = false,
                        Error = "The cleanup operation was not found.",
                        OperationId = operationId ?? String.Empty,
                        State = "not_found",
                        Terminal = true,
                        Progress = EmptyProgress(String.Empty)
                    };
                return new CreationCleanupOperationStatus
                {
                    Success = true,
                    Error = cleanup.Error ?? String.Empty,
                    OperationId = cleanup.Id,
                    State = cleanup.State,
                    Terminal = cleanup.Terminal,
                    Progress = Copy(cleanup.Progress),
                    Result = cleanup.Terminal ? cleanup.Result : null
                };
            }
        }

        public void Dispose()
        {
            ScanOperation scanToStop;
            CleanupOperation cleanupToStop;
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                scanToStop = scan;
                cleanupToStop = cleanup;
                if (scanToStop != null && !scanToStop.Terminal)
                    scanToStop.Cancellation.Cancel();
                if (cleanupToStop != null && !cleanupToStop.Terminal)
                    cleanupToStop.Cancellation.Cancel();
            }
            if (scanToStop != null && scanToStop.Worker != null)
                scanToStop.Worker.Join(2000);
            if (cleanupToStop != null && cleanupToStop.Worker != null)
                cleanupToStop.Worker.Join(2000);
            if (scanToStop != null) scanToStop.Cancellation.Dispose();
            if (cleanupToStop != null) cleanupToStop.Cancellation.Dispose();
        }

        private void RunScan(ScanOperation operation)
        {
            lock (sync) operation.State = "running";
            try
            {
                CreationScanSnapshot snapshot = CreationCleaner.Scan(
                    operation.Path, operation.Cancellation.Token,
                    progress => { lock (sync) operation.Progress = Copy(progress); });
                lock (sync)
                {
                    operation.Snapshot = snapshot;
                    operation.State = "completed";
                    operation.Terminal = true;
                    operation.Progress = Copy(operation.Progress);
                }
            }
            catch (OperationCanceledException)
            {
                lock (sync)
                {
                    operation.State = "cancelled";
                    operation.Terminal = true;
                    operation.Error = "Creation scanning was cancelled.";
                }
            }
            catch (Exception exception)
            {
                lock (sync)
                {
                    operation.State = "failed";
                    operation.Terminal = true;
                    operation.Error = exception.Message;
                }
            }
        }

        private void RunCleanup(CleanupOperation operation)
        {
            lock (sync) operation.State = "running";
            CreationCleanupResult result = CreationCleaner.Cleanup(
                operation.Snapshot, operation.Selected,
                operation.Cancellation.Token,
                progress => { lock (sync) operation.Progress = Copy(progress); });
            lock (sync)
            {
                operation.Result = result;
                operation.Error = result.Error;
                operation.State = result.Success ? "completed" : "failed";
                operation.Terminal = true;
                if (result.Success && scan != null &&
                    scan.Snapshot == operation.Snapshot)
                    scan.Snapshot = null;
            }
        }

        private bool TrySnapshot(
            string operationId, out CreationScanSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = String.Empty;
            if (scan == null || !Same(scan.Id, operationId) ||
                !scan.Terminal || scan.Snapshot == null)
            {
                error = "A completed creation scan is not available.";
                return false;
            }
            snapshot = scan.Snapshot;
            return true;
        }

        private CreationQuery ParseQuery(string json)
        {
            try
            {
                return ParseQueryObject(ParseJsonObject(json));
            }
            catch
            {
                throw new InvalidOperationException(
                    "Creation filters could not be read. Reset the filters and try again.");
            }
        }

        private IDictionary<string, object> ParseJsonObject(string json)
        {
            object value = serializer.DeserializeObject(
                String.IsNullOrWhiteSpace(json) ? "{}" : json);
            IDictionary<string, object> result =
                value as IDictionary<string, object>;
            if (result == null)
                throw new InvalidOperationException("A JSON object is required.");
            return result;
        }

        private static CreationQuery ParseQueryObject(
            IDictionary<string, object> value)
        {
            CreationQuery query = NewQuery();
            if (value == null) return query;
            query.Search = JsonString(value, "Search", String.Empty);
            query.WorldId = JsonInt(value, "WorldId", 0);
            query.Classification = JsonString(value, "Classification", "ALL");
            query.PhysicalState = JsonString(value, "PhysicalState", "ALL");
            query.ObjectFamily = JsonString(value, "ObjectFamily", "ALL");
            query.LooseOnly = JsonBool(value, "LooseOnly", false);
            query.ShowProtected = JsonBool(value, "ShowProtected", false);
            query.MinBlocks = JsonLong(value, "MinBlocks", -1);
            query.MaxBlocks = JsonLong(value, "MaxBlocks", -1);
            query.MinParts = JsonLong(value, "MinParts", -1);
            query.MaxParts = JsonLong(value, "MaxParts", -1);
            query.MinBodies = JsonInt(value, "MinBodies", -1);
            query.MaxBodies = JsonInt(value, "MaxBodies", -1);
            query.MinJoints = JsonInt(value, "MinJoints", -1);
            query.MaxJoints = JsonInt(value, "MaxJoints", -1);
            query.StorageMode = JsonInt(value, "StorageMode", -1);
            query.UnknownMode = JsonInt(value, "UnknownMode", -1);
            query.ContainsUuid = JsonString(value, "ContainsUuid", String.Empty);
            query.Sort = JsonString(value, "Sort", "relevance");
            return query;
        }

        private static string JsonString(
            IDictionary<string, object> value, string key, string fallback)
        {
            object raw;
            if (value == null || !value.TryGetValue(key, out raw) || raw == null)
                return fallback;
            return Convert.ToString(raw, CultureInfo.InvariantCulture) ?? fallback;
        }

        private static int JsonInt(
            IDictionary<string, object> value, string key, int fallback)
        {
            long converted = JsonLong(value, key, fallback);
            if (converted < Int32.MinValue || converted > Int32.MaxValue)
                return fallback;
            return (int)converted;
        }

        private static long JsonLong(
            IDictionary<string, object> value, string key, long fallback)
        {
            object raw;
            if (value == null || !value.TryGetValue(key, out raw) || raw == null)
                return fallback;
            try { return Convert.ToInt64(raw, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static bool JsonBool(
            IDictionary<string, object> value, string key, bool fallback)
        {
            object raw;
            if (value == null || !value.TryGetValue(key, out raw) || raw == null)
                return fallback;
            try { return Convert.ToBoolean(raw, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static List<string> JsonStringList(object value)
        {
            object[] items = value as object[];
            if (items == null) return new List<string>();
            return items.Where(item => item != null).Select(item =>
                Convert.ToString(item, CultureInfo.InvariantCulture))
                .Where(item => !String.IsNullOrWhiteSpace(item)).ToList();
        }

        private static CreationQuery NewQuery()
        {
            return new CreationQuery
            {
                WorldId = 0,
                MinBlocks = -1,
                MaxBlocks = -1,
                MinParts = -1,
                MaxParts = -1,
                MinBodies = -1,
                MaxBodies = -1,
                MinJoints = -1,
                MaxJoints = -1,
                StorageMode = -1,
                UnknownMode = -1,
                Sort = "relevance"
            };
        }

        private static IEnumerable<CreationInfo> ApplyQuery(
            IEnumerable<CreationInfo> source, CreationQuery query)
        {
            if (query == null) query = NewQuery();
            IEnumerable<CreationInfo> result = source;
            if (!query.ShowProtected)
                result = result.Where(item =>
                    item.Classification != "PROTECTED WORLD STRUCTURE");
            if (query.WorldId > 0)
                result = result.Where(item => item.WorldId == query.WorldId);
            if (!String.IsNullOrWhiteSpace(query.Classification) &&
                !String.Equals(query.Classification, "ALL",
                    StringComparison.OrdinalIgnoreCase))
                result = result.Where(item => String.Equals(
                    item.Classification, query.Classification,
                    StringComparison.OrdinalIgnoreCase));
            if (!String.IsNullOrWhiteSpace(query.ObjectFamily) &&
                !String.Equals(query.ObjectFamily, "ALL",
                    StringComparison.OrdinalIgnoreCase))
                result = result.Where(item => String.Equals(
                    item.ObjectFamily, query.ObjectFamily,
                    StringComparison.OrdinalIgnoreCase));
            if (query.LooseOnly)
                result = result.Where(item =>
                    item.Classification == "LOOSE PHYSICAL PART");
            if (String.Equals(query.PhysicalState, "DYNAMIC",
                StringComparison.OrdinalIgnoreCase))
                result = result.Where(item => item.Dynamic && !item.Anchored);
            else if (String.Equals(query.PhysicalState, "ANCHORED",
                StringComparison.OrdinalIgnoreCase))
                result = result.Where(item => item.Anchored);
            if (query.MinBlocks >= 0)
                result = result.Where(item => item.BlockCount >= query.MinBlocks);
            if (query.MaxBlocks >= 0)
                result = result.Where(item => item.BlockCount <= query.MaxBlocks);
            if (query.MinParts >= 0)
                result = result.Where(item =>
                    item.PartCount + item.WedgeCount >= query.MinParts);
            if (query.MaxParts >= 0)
                result = result.Where(item =>
                    item.PartCount + item.WedgeCount <= query.MaxParts);
            if (query.MinBodies >= 0)
                result = result.Where(item => item.BodyCount >= query.MinBodies);
            if (query.MaxBodies >= 0)
                result = result.Where(item => item.BodyCount <= query.MaxBodies);
            if (query.MinJoints >= 0)
                result = result.Where(item => item.JointCount >= query.MinJoints);
            if (query.MaxJoints >= 0)
                result = result.Where(item => item.JointCount <= query.MaxJoints);
            if (query.StorageMode == 1)
                result = result.Where(item => item.HasStorage);
            else if (query.StorageMode == 0)
                result = result.Where(item => !item.HasStorage);
            if (query.UnknownMode == 1)
                result = result.Where(item => item.HasUnknownItems);
            else if (query.UnknownMode == 0)
                result = result.Where(item => !item.HasUnknownItems);
            if (!String.IsNullOrWhiteSpace(query.ContainsUuid))
                result = result.Where(item => item.Items.Any(part =>
                    String.Equals(part.Uuid, query.ContainsUuid,
                        StringComparison.OrdinalIgnoreCase)));
            if (!String.IsNullOrWhiteSpace(query.Search))
            {
                string search = query.Search.Trim();
                if (search.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
                    result = result.Where(item => String.Equals(item.Key, search.Substring(3), StringComparison.Ordinal));
                else
                result = result.Where(item =>
                    Contains(item.Name, search) ||
                    Contains(item.WorldName, search) ||
                    Contains(item.Classification, search) ||
                    Contains(item.ObjectFamily, search) ||
                    Contains(item.EntityKind, search) ||
                    item.Items.Any(part => Contains(part.Name, search) ||
                        Contains(part.Uuid, search)));
            }
            string sort = (query.Sort ?? "relevance").ToLowerInvariant();
            if (sort == "blocks-asc")
                result = result.OrderBy(item => item.BlockCount)
                    .ThenBy(item => item.Name);
            else if (sort == "blocks-desc")
                result = result.OrderByDescending(item => item.BlockCount)
                    .ThenBy(item => item.Name);
            else if (sort == "parts-asc")
                result = result.OrderBy(item => item.PartCount + item.WedgeCount)
                    .ThenBy(item => item.Name);
            else if (sort == "parts-desc")
                result = result.OrderByDescending(item =>
                    item.PartCount + item.WedgeCount).ThenBy(item => item.Name);
            else if (sort == "name")
                result = result.OrderBy(item => item.Name,
                    StringComparer.CurrentCultureIgnoreCase);
            else if (sort == "world")
                result = result.OrderBy(item => item.WorldName,
                    StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.Position == null ? 0 : item.Position.X)
                    .ThenBy(item => item.Position == null ? 0 : item.Position.Y);
            else
                result = result.OrderBy(item =>
                    CreationCleaner.ClassificationRank(item.Classification))
                    .ThenBy(item => item.BlockCount + item.PartCount + item.WedgeCount)
                    .ThenBy(item => item.Name,
                        StringComparer.CurrentCultureIgnoreCase);
            return result;
        }

        private static CreationInfo ToRow(CreationInfo source)
        {
            if (String.IsNullOrEmpty(source.RepresentativeIconDataUrl) &&
                !String.IsNullOrEmpty(source.RepresentativeUuid))
            {
                ItemCatalogEntry catalog = ItemCatalog.Find(
                    source.RepresentativeUuid);
                source.RepresentativeIconDataUrl = catalog == null
                    ? String.Empty : catalog.IconDataUrl;
            }
            return new CreationInfo
            {
                Key = source.Key,
                Name = source.Name,
                Classification = source.Classification,
                Confidence = source.Confidence,
                ProtectionReason = source.ProtectionReason,
                EntityKind = source.EntityKind,
                ObjectFamily = source.ObjectFamily,
                CanDelete = source.CanDelete,
                IndividualOnly = source.IndividualOnly,
                Dynamic = source.Dynamic,
                Anchored = source.Anchored,
                GroundAnchored = source.GroundAnchored,
                HasStorage = source.HasStorage,
                HasUnknownItems = source.HasUnknownItems,
                DependencyClosureComplete = source.DependencyClosureComplete,
                NonEmptyContainers = source.NonEmptyContainers,
                StoredItemQuantity = source.StoredItemQuantity,
                WorldId = source.WorldId,
                WorldName = source.WorldName,
                Position = source.Position,
                BlockCount = source.BlockCount,
                WedgeCount = source.WedgeCount,
                PartCount = source.PartCount,
                BodyCount = source.BodyCount,
                JointCount = source.JointCount,
                ShapeCount = source.ShapeCount,
                RepresentativeUuid = source.RepresentativeUuid,
                RepresentativeIconDataUrl = source.RepresentativeIconDataUrl,
                Items = null,
                SafetyEvidence = null
            };
        }

        private void PurgePreviews()
        {
            string[] expired = previews.Where(pair =>
                pair.Value.ExpiresUtc < DateTime.UtcNow)
                .Select(pair => pair.Key).ToArray();
            foreach (string key in expired) previews.Remove(key);
        }

        private static bool Contains(string value, string search)
        {
            return (value ?? String.Empty).IndexOf(search,
                StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private static bool Same(string left, string right)
        {
            return String.Equals(left, right, StringComparison.Ordinal);
        }

        private static CreationScanProgress EmptyProgress(string message)
        {
            return new CreationScanProgress
            {
                Stage = 0,
                StageCount = 8,
                OverallPercent = 0,
                StageKey = "queued",
                StageLabel = "QUEUED",
                Message = message ?? String.Empty
            };
        }

        private static CreationScanProgress Copy(CreationScanProgress value)
        {
            if (value == null) return EmptyProgress(String.Empty);
            return new CreationScanProgress
            {
                Stage = value.Stage,
                StageCount = value.StageCount,
                OverallPercent = value.OverallPercent,
                StageKey = value.StageKey,
                StageLabel = value.StageLabel,
                Message = value.Message
            };
        }

        private static CreationScanStartResult StartFailure(string error)
        {
            return new CreationScanStartResult
            {
                Success = false,
                Error = error,
                OperationId = String.Empty
            };
        }

        private static CreationCleanupStartResult CleanupStartFailure(
            string error)
        {
            return new CreationCleanupStartResult
            {
                Success = false,
                Error = error,
                OperationId = String.Empty
            };
        }

        private static CreationPageResult PageFailure(string error)
        {
            return new CreationPageResult
            {
                Success = false,
                Error = error,
                Items = new List<CreationInfo>()
            };
        }

        private static CreationCleanupPreview PreviewFailure(string error)
        {
            return new CreationCleanupPreview
            {
                Success = false,
                Error = error,
                CreationKeys = new List<string>(),
                Names = new List<string>(),
                Worlds = new List<string>()
            };
        }

        private sealed class ScanOperation
        {
            internal string Id;
            internal string Path;
            internal string State;
            internal string Error;
            internal bool Terminal;
            internal CreationScanProgress Progress;
            internal CreationScanSnapshot Snapshot;
            internal CancellationTokenSource Cancellation;
            internal Thread Worker;
        }

        private sealed class CleanupOperation
        {
            internal string Id;
            internal string State;
            internal string Error;
            internal bool Terminal;
            internal CreationScanProgress Progress;
            internal CreationScanSnapshot Snapshot;
            internal List<CreationInfo> Selected;
            internal CreationCleanupResult Result;
            internal CancellationTokenSource Cancellation;
            internal Thread Worker;
        }
    }
}
