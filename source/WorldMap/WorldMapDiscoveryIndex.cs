using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScrapLab.WorldMap
{
    public sealed class MapSearchHit
    {
        public string Group { get; set; }
        public MapEntity Entity { get; set; }
        public MapWorldAssetPlacement Placement { get; set; }
        public string ParentId { get; set; }
    }
    internal sealed class WorldMapDiscoveryIndex
    {
        private sealed class Entry
        {
            internal string Title, Group;
            internal MapEntity Entity;
            internal MapWorldAssetPlacement Placement;
            internal MapWorldAssetTemplatePlacement Template;
            internal List<MapTerrainCell> Cells;
        }
        // Compare with the original stable OrderBy chain, including ordinal
        // cell keys at distance ties. Most rejected matches need no key string.
        private struct Candidate : IComparable<Candidate>
        {
            internal Entry Entry;
            internal MapTerrainCell Cell;
            internal int Rank, Ordinal;
            internal double Distance;
            private string Key
            {
                get
                {
                    if (Cell != null) return Cell.X + ":" + Cell.Y + ":" + Entry.Template.SourceId;
                    return Entry.Entity == null ? Entry.Placement.StableId : Entry.Entity.StableId;
                }
            }

            public int CompareTo(Candidate other)
            {
                int order = Rank.CompareTo(other.Rank);
                if (order == 0) order = Distance.CompareTo(other.Distance);
                if (order == 0)
                {
                    order = Cell != null && Object.ReferenceEquals(Cell, other.Cell)
                        ? StringComparer.Ordinal.Compare(Entry.Template.SourceId ?? "", other.Entry.Template.SourceId ?? "")
                        : StringComparer.Ordinal.Compare(Key, other.Key);
                }
                return order == 0 ? Ordinal.CompareTo(other.Ordinal) : order;
            }
        }

        // Keep only the best prefix through the end of the requested page.
        // A max-heap makes its worst member the admission threshold. Count
        // every match for Total and HasMore, including entries outside the heap.
        private sealed class SearchPage
        {
            private readonly Candidate[] heap;
            private int count;
            internal int Total { get; private set; }

            internal SearchPage(int limit) { heap = new Candidate[limit]; }

            internal void Add(Entry entry, MapTerrainCell cell, int rank, double distance)
            {
                int ordinal = Total++;
                // Most matching placements are farther away than the last
                // retained row. Skip those before preparing any key or record.
                if (count == heap.Length && (rank > heap[0].Rank ||
                    (rank == heap[0].Rank && distance > heap[0].Distance))) return;
                var value = new Candidate { Entry = entry, Cell = cell, Rank = rank, Distance = distance, Ordinal = ordinal };
                if (count < heap.Length)
                {
                    int i = count++;
                    while (i > 0)
                    {
                        int parent = (i - 1) / 2;
                        if (heap[parent].CompareTo(value) >= 0) break;
                        heap[i] = heap[parent];
                        i = parent;
                    }
                    heap[i] = value;
                    return;
                }
                if (value.CompareTo(heap[0]) >= 0) return;
                int next = 0;
                while (next * 2 + 1 < count)
                {
                    int child = next * 2 + 1;
                    if (child + 1 < count && heap[child + 1].CompareTo(heap[child]) > 0) child++;
                    if (value.CompareTo(heap[child]) >= 0) break;
                    heap[next] = heap[child];
                    next = child;
                }
                heap[next] = value;
            }

            internal IEnumerable<Candidate> Sorted()
            {
                Array.Sort(heap, 0, count);
                return heap.Take(count);
            }
        }
        private readonly WorldMapScanData data;
        private sealed class SearchData
        {
            internal readonly List<Entry> Entries = new List<Entry>();
            internal readonly Dictionary<char, Dictionary<string, List<int>>> Words = new Dictionary<char, Dictionary<string, List<int>>>();
            internal readonly Dictionary<string, List<int>> Groups = Scopes.ToDictionary(x => x, x => new List<int>(), StringComparer.Ordinal);
            internal Func<MapTerrainCell, MapWorldAssetTemplatePlacement, MapWorldAssetPlacement> Resolve;
        }
        private readonly Lazy<SearchData> search;
        private readonly Dictionary<string, MapEntity> entities;
        private readonly Dictionary<string, MapWorldAssetPlacement> placements;
        private static readonly Regex Tokens = new Regex(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
        internal long BuildMilliseconds { get; private set; }

        internal WorldMapDiscoveryIndex(WorldMapScanData source)
        {
            var watch = Stopwatch.StartNew(); data = source;
            entities = data.Snapshot.Layers.SelectMany(x => x.Entities).ToDictionary(x => x.StableId, StringComparer.Ordinal);
            placements = data.AssetScene.PersistentCells.Values.SelectMany(x => x).ToDictionary(x => x.StableId, StringComparer.Ordinal);
            // Selection and Cleaner operations only need ID lookups. Concurrent
            // searches publish one immutable text index for this snapshot.
            search = new Lazy<SearchData>(BuildSearch);
            watch.Stop(); BuildMilliseconds = watch.ElapsedMilliseconds;
        }

        private SearchData BuildSearch()
        {
            var watch = Stopwatch.StartNew();
            var result = new SearchData { Resolve = WorldAssetSceneBuilder.DiscoveryResolver(data.Snapshot) };
            var builder = new WordBuilder(result);
            foreach (var entity in entities.Values)
            {
                // Summary centres represent cells, not selectable resource
                // instances. The placements below supply their actual objects.
                if (entity.Subtype == "CELL SUMMARY") continue;
                MapEntityDetail detail;
                data.Details.TryGetValue(entity.StableId, out detail);
                builder.Add(new Entry { Entity = entity, Group = Group(entity.Layer), Title = entity.Name },
                    null, entity.Uuid, entity.StableId, detail);
            }
            foreach (var placement in placements.Values)
                builder.Add(new Entry { Placement = placement, Group = Group(placement.Family), Title = placement.Name },
                    placement.ContextName, placement.Uuid, placement.StableId, null);
            var cells = data.Snapshot.TerrainCells.GroupBy(data.AssetScene.TemplateKey)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            foreach (var template in data.AssetScene.Templates.Values)
            {
                List<MapTerrainCell> owners; if (!cells.TryGetValue(template.Key, out owners)) continue;
                foreach (var local in template.Placements)
                {
                    if (WorldAssetSceneBuilder.IsAuthoredBlueprint(local.SourceKind)) continue;
                    builder.Add(new Entry { Template = local, Cells = owners, Group = Group(local.Family), Title = local.Name },
                        local.ContextName, local.Uuid, null, null);
                }
            }
            watch.Stop(); BuildMilliseconds += watch.ElapsedMilliseconds;
            return result;
        }

        // Share the posting lists for repeated labels, part UUIDs and context
        // names during construction. The temporary field cache never contains
        // a unique save ID and is dropped as soon as the index is published.
        private sealed class WordBuilder
        {
            private sealed class Field
            {
                internal string Lower;
                internal List<int>[] Postings;
                internal bool? Tree;
            }

            private readonly SearchData index;
            private readonly Dictionary<string, Field> fields = new Dictionary<string, Field>(StringComparer.Ordinal);

            internal WordBuilder(SearchData destination) { index = destination; }

            private static void Append(List<int> list, int id)
            {
                if (list.Count == 0 || list[list.Count - 1] != id) list.Add(id);
            }

            private void Tokenize(string lower, int id, List<List<int>> reused)
            {
                // Match the same UTF-16 letter and number boundaries as Tokens.
                for (int i = 0; i < lower.Length;)
                {
                    if (!TokenChar(lower[i])) { i++; continue; }
                    int start = i++;
                    while (i < lower.Length && TokenChar(lower[i])) i++;
                    string token = lower.Substring(start, i - start);
                    List<int> ids;
                    Dictionary<string, List<int>> bucket;
                    if (!index.Words.TryGetValue(token[0], out bucket))
                        index.Words[token[0]] = bucket = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                    if (!bucket.TryGetValue(token, out ids)) bucket[token] = ids = new List<int>();
                    Append(ids, id);
                    if (reused != null) reused.Add(ids);
                }
            }

            private Field Include(string value, int id)
            {
                Field field;
                if (fields.TryGetValue(value, out field))
                {
                    foreach (var posting in field.Postings) Append(posting, id);
                    return field;
                }
                var tokens = new List<List<int>>();
                string lower = value.ToLowerInvariant();
                Tokenize(lower, id, tokens);
                field = new Field { Lower = lower, Postings = tokens.ToArray() };
                fields.Add(value, field);
                return field;
            }

            internal void Add(Entry entry, string context, string uuid, string stableId, MapEntityDetail detail)
            {
                int id = index.Entries.Count;
                var title = Include(entry.Title ?? "", id);
                if (entry.Group == "Plants")
                {
                    if (!title.Tree.HasValue)
                        title.Tree = Regex.IsMatch(entry.Title ?? "", @"\b(tree|birch|spruce|pine|leafy)\w*", RegexOptions.IgnoreCase);
                    if (title.Tree.Value) entry.Group = "Trees";
                }
                if (entry.Placement != null && entry.Placement.SourceKind.StartsWith("CREATION_", StringComparison.Ordinal))
                    entry.Group = "Parts";
                entry.Title = title.Lower;
                index.Entries.Add(entry);
                if (!String.IsNullOrEmpty(context)) Include(context, id);
                if (!String.IsNullOrEmpty(uuid)) Include(uuid, id);
                if (!String.IsNullOrEmpty(stableId)) Tokenize(stableId.ToLowerInvariant(), id, null);
                if (entry.Entity != null && !String.IsNullOrEmpty(entry.Entity.Subtype)) Include(entry.Entity.Subtype, id);
                if (detail != null)
                {
                    if (detail.Composition != null)
                    {
                        foreach (var item in detail.Composition)
                        {
                            if (!String.IsNullOrEmpty(item.Name)) Include(item.Name, id);
                            if (!String.IsNullOrEmpty(item.Uuid)) Include(item.Uuid, id);
                        }
                    }
                    if (detail.Fields != null) foreach (var pair in detail.Fields)
                        if (pair.Key == "Tile") Include(Regex.Replace(pair.Value ?? "", @"([a-z])([A-Z])", "$1 $2"), id);
                }
                Include(entry.Group, id);
                index.Groups[entry.Group].Add(id);
                if (entry.Group == "Landmarks" || entry.Group == "Beacons") index.Groups["All"].Add(id);
                if (ScopeMatches("Resources", entry)) index.Groups["Resources"].Add(id);
            }
        }

        private static bool TokenChar(char c)
        {
            return c <= 127 ? (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                : Char.IsLetter(c) || Char.IsNumber(c);
        }
        // A word can be present in many fields and several matching prefixes.
        // Keep the insertion order of the first term and intersect in place.
        private sealed class Matches
        {
            private readonly uint[] seen;
            internal readonly List<int> Rows = new List<int>();
            private bool intersect;

            internal Matches(int entries) { seen = new uint[(entries + 31) / 32]; }

            internal void Add(int id)
            {
                uint bit = 1u << (id & 31);
                int slot = id >> 5;
                if ((seen[slot] & bit) != 0) return;
                seen[slot] |= bit;
                if (!intersect) Rows.Add(id);
            }

            internal void Finish()
            {
                if (intersect)
                {
                    int count = 0;
                    for (int i = 0; i < Rows.Count; i++)
                    {
                        int id = Rows[i];
                        if ((seen[id >> 5] & (1u << (id & 31))) != 0) Rows[count++] = id;
                    }
                    Rows.RemoveRange(count, Rows.Count - count);
                }
                intersect = true;
                Array.Clear(seen, 0, seen.Length);
            }
        }

        internal object Search(string query, string scope, double x, double y, int offset)
        {
            string q = (query ?? "").Trim().ToLowerInvariant();
            if (q.Length > 160 || !WorldMapUtilities.IsFinite(x) || !WorldMapUtilities.IsFinite(y))
                return new { Success = false, Error = "Search input is invalid." };
            var text = search.Value;
            var entries = text.Entries;
            var words = text.Words;
            var watch = Stopwatch.StartNew();
            if (!text.Groups.ContainsKey(scope ?? "")) scope = "All";
            var terms = Tokens.Matches(q).Cast<Match>().Select(m => m.Value).Distinct().Take(12).ToArray();
            var matches = terms.Length == 0 ? null : new Matches(entries.Count);
            foreach (string term in terms)
            {
                string singular = term.Length > 3 && term.EndsWith("s", StringComparison.Ordinal) && !term.EndsWith("ss", StringComparison.Ordinal)
                    ? term.Substring(0, term.Length - 1) : term;
                Dictionary<string, List<int>> bucket;
                if (words.TryGetValue(term[0], out bucket))
                {
                    foreach (var pair in bucket)
                    {
                        if (!pair.Key.StartsWith(term, StringComparison.Ordinal) && pair.Key != singular) continue;
                        foreach (int id in pair.Value) matches.Add(id);
                    }
                }
                matches.Finish();
                if (matches.Rows.Count == 0) break;
            }
            var selected = matches == null ? text.Groups[scope] : matches.Rows;
            int skip = Math.Max(0, Math.Min(10000, offset));
            var candidates = new SearchPage(skip + 24);
            foreach (int id in selected)
            {
                var e = entries[id];
                if (matches != null && !ScopeMatches(scope, e)) continue;
                int score = q.Length == 0 || e.Title == q ? 0 : e.Title.StartsWith(q, StringComparison.Ordinal) ? 1 : 2;
                // Priority has four values. Score always sorts first.
                int rank = score * 4 + Priority(e.Group);
                if (e.Cells != null)
                {
                    foreach (var cell in e.Cells)
                        candidates.Add(e, cell, rank, Distance(cell.X * 64 + 32, cell.Y * 64 + 32, x, y));
                }
                else
                {
                    var p = e.Entity == null ? e.Placement.Position : e.Entity.Position;
                    candidates.Add(e, null, rank, Distance(p.X, p.Y, x, y));
                }
            }
            var ordered = candidates.Sorted();
            var page = ordered.Skip(skip).Take(24).Select(c => new MapSearchHit { Group = c.Entry.Group, Entity = c.Entry.Entity,
                Placement = c.Cell == null ? c.Entry.Placement : text.Resolve(c.Cell, c.Entry.Template),
                ParentId = WorldMapDiscoveryRecords.Parent(c.Entry.Placement == null ? null : c.Entry.Placement.StableId) }).ToList();
            watch.Stop();
            return new { Success = true, SnapshotId = data.Snapshot.SnapshotId, Generation = data.Generation,
                Total = candidates.Total, Offset = skip, HasMore = skip + page.Count < candidates.Total && skip < 10000,
                Results = page, QueryMilliseconds = watch.ElapsedMilliseconds, IndexMilliseconds = BuildMilliseconds };
        }
        internal object Inspect(string id)
        {
            if (String.IsNullOrEmpty(id) || id.Length > 512) return new { Success = false, Error = "Invalid selection." };
            MapEntityDetail detail; data.Details.TryGetValue(id, out detail);
            string parentId = WorldMapDiscoveryRecords.Parent(id); MapEntity parent = null;
            if (parentId != null) entities.TryGetValue(parentId, out parent);
            var related = new List<MapSearchHit>();
            if (detail != null) foreach (string key in (detail.RelatedStableIds ?? new List<string>()).Where(x => !String.IsNullOrEmpty(x)).Distinct().Take(26))
            {
                MapEntity e; MapWorldAssetPlacement p;
                if (entities.TryGetValue(key, out e)) related.Add(new MapSearchHit { Group = Group(e.Layer), Entity = e });
                else if (placements.TryGetValue(key, out p)) related.Add(new MapSearchHit { Group = Group(p.Family), Placement = p });
            }
            MapEntity entity; entities.TryGetValue(id, out entity);
            return new { Success = true, SnapshotId = data.Snapshot.SnapshotId, Generation = data.Generation, Detail = detail, Parent = parent,
                Related = related, LegacyMapOnly = data.Snapshot.LegacyMapOnly,
                CleanerKey = data.Snapshot.LegacyMapOnly ? null : entity != null && (entity.Layer == "creations" || entity.Layer == "loose") ? id : parent == null ? null : parent.StableId };
        }
        internal MapEntity FindCreation(string id)
        { MapEntity e; return entities.TryGetValue(id ?? "", out e) && (e.Layer == "creations" || e.Layer == "loose") ? e : null; }
        internal static readonly string[] Scopes = { "All", "Landmarks", "Beacons", "Creations", "Parts", "Resources", "Trees", "Rocks", "Plants", "Units", "Drops", "Raids", "Portals", "Scenery" };
        private static bool ScopeMatches(string scope, Entry e)
        { return scope == "All" || scope == e.Group || scope == "Resources" && (e.Group == "Trees" || e.Group == "Rocks" || e.Group == "Plants"); }
        private static string Group(string layer)
        { switch (layer) { case "landmarks": return "Landmarks"; case "beacons": return "Beacons"; case "creations": return "Creations"; case "loose": return "Parts"; case "vegetation": return "Plants"; case "rocks": return "Rocks"; case "robots": return "Units"; case "drops": return "Drops"; case "raids": return "Raids"; case "portals": return "Portals"; default: return "Scenery"; } }
        private static int Priority(string group)
        { return group == "Landmarks" || group == "Beacons" ? 0 : group == "Creations" ? 1 : group == "Scenery" ? 3 : 2; }
        private static double Distance(double px, double py, double x, double y)
        { return (px - x) * (px - x) + (py - y) * (py - y); }
    }
}
