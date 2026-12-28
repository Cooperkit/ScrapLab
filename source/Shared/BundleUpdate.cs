using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    internal sealed class BundleFile
    {
        public string Path { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
    }

    internal sealed class BundleManifest
    {
        public int Schema { get; set; }
        public string Version { get; set; }
        public List<BundleFile> Files { get; set; }
    }

    internal sealed class BundleChange
    {
        public string Path { get; set; }
        public string Before { get; set; }
        public string After { get; set; }
    }

    internal sealed class BundleJournal
    {
        public int Schema { get; set; }
        public string Version { get; set; }
        public List<BundleChange> Changes { get; set; }
    }

    internal sealed class UpdateStatus
    {
        public bool Success { get; set; }
        public string Version { get; set; }
        public string Error { get; set; }
    }

    // This code is shared by the app and the dependency-free updater. Never use
    // manifest/journal paths without checking this fixed installation boundary.
    internal static class BundleUpdate
    {
        internal const string ManifestName = "ScrapLab.bundle.json";
        internal const string StageName = ".ScrapLab.Update";
        internal const long MaximumBytes = 256L * 1024 * 1024;
        internal static readonly string[] RequiredFiles = {
            "ScrapLab.exe", "ScrapLab.PatchHelper.exe", "ScrapLab.Updater.exe",
            "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll",
            "WebView2Loader.dll", "WEBVIEW2-LICENSE.txt", "WEBVIEW2-NOTICE.txt",
            "README.txt", "WorldMap/Web/index.html", "WorldMap/Web/styles.css",
            "WorldMap/Web/host.js", "WorldMap/Web/app.js", "WorldMap/Web/view.js", "WorldMap/Web/camera.js",
            "WorldMap/Web/session.js", "WorldMap/Web/discovery.js",
            "WorldMap/Web/terrain.js", "WorldMap/Web/water.js", "WorldMap/Web/assets.js",
            "WorldMap/Web/asset-decode.js", "WorldMap/Web/asset-decode-worker.js",
            "WorldMap/Web/ogre-mesh.js",
            "WorldMap/Web/asset-batching.js", "WorldMap/Web/asset-render-batching.js",
            "WorldMap/Web/decals.js",
            "WorldMap/Web/decal-projection-data.js", "WorldMap/Web/decal-projection-pool.js", "WorldMap/Web/decal-projection-worker.js",
            "WorldMap/Web/decal-group-coalescing.js",
            "WorldMap/Web/texture-readiness.js",
            "WorldMap/Web/drops.js", "WorldMap/Web/units.js", "WorldMap/Web/markers.js",
            "WorldMap/Web/raids.js", "WorldMap/Web/fixture.json",
            "WorldMap/Web/vendor/three.module.min.js", "WorldMap/Web/vendor/three.core.min.js",
            "WorldMap/Web/vendor/THREE-LICENSE.txt", "WorldMap/Web/vendor/loaders/FBXLoader.js",
            "WorldMap/Web/vendor/loaders/ColladaLoader.js", "WorldMap/Web/vendor/loaders/TGALoader.js",
            "WorldMap/Web/vendor/loaders/collada/ColladaParser.js",
            "WorldMap/Web/vendor/loaders/collada/ColladaComposer.js",
            "WorldMap/Web/vendor/curves/NURBSCurve.js", "WorldMap/Web/vendor/curves/NURBSUtils.js",
            "WorldMap/Web/vendor/libs/fflate.module.js"
        };

        internal static JavaScriptSerializer Json()
        { return new JavaScriptSerializer { MaxJsonLength = 1024 * 1024, RecursionLimit = 12 }; }

        internal static bool IsHash(string value)
        { return value != null && value.Length == 64 && value.All(Uri.IsHexDigit); }

        internal static string Hash(string path)
        {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }

        internal static bool Equal(string a, string b)
        { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        internal static bool ManagedPath(string path)
        {
            if (String.IsNullOrEmpty(path) || path.Length > 180 || path.Contains('\\') ||
                path.Split('/').Any(p => p.Length == 0 || p == "." || p == ".." ||
                    p.EndsWith(".") || p.EndsWith(" ") ||
                    System.Text.RegularExpressions.Regex.IsMatch(p, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                    p.Any(c => !(Char.IsLetterOrDigit(c) && c < 128) && c != '.' && c != '-' && c != '_')))
                return false;
            if (Equal(path, ManifestName) || RequiredFiles.Any(p => Equal(p, path))) return true;
            // Future web modules may be added, but never executables or arbitrary
            // user-data paths. Unknown files in the installation are not inventoried.
            return path.StartsWith("WorldMap/Web/", StringComparison.Ordinal) &&
                new[] { ".js", ".html", ".css", ".json", ".txt" }.Contains(Path.GetExtension(path));
        }

        internal static string Under(string root, string relative)
        {
            if (!ManagedPath(relative)) throw new InvalidDataException("An update contains an unsafe file path.");
            string full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            string boundary = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            if (!full.StartsWith(boundary, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("An update escaped its installation folder.");
            NoLinks(full);
            return full;
        }

        internal static void NoLinks(string path)
        {
            for (string part = Path.GetFullPath(path); !String.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
                if ((File.Exists(part) || Directory.Exists(part)) &&
                    (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Updates cannot use linked files or folders.");
        }

        internal static BundleManifest ReadManifest(string directory, string expected, bool requireCurrentFiles)
        {
            string path = Under(directory, ManifestName);
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
                throw new InvalidDataException("The complete bundle manifest is missing or invalid. Extract the full release ZIP.");
            BundleManifest m = Json().Deserialize<BundleManifest>(File.ReadAllText(path));
            Version parsed;
            if (m == null || m.Schema != 1 || !Version.TryParse(m.Version, out parsed) ||
                (expected != null && !Equal(m.Version, expected)) ||
                m.Files == null || m.Files.Count == 0 || m.Files.Count > 512)
                throw new InvalidDataException("The bundle manifest has an unsupported format or version.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (BundleFile f in m.Files)
            {
                if (f == null || !ManagedPath(f.Path) || Equal(f.Path, ManifestName) ||
                    !names.Add(f.Path) || !IsHash(f.Sha256) || f.Size <= 0 || f.Size > 64L * 1024 * 1024)
                    throw new InvalidDataException("The bundle file inventory is invalid.");
                total += f.Size;
            }
            if (total > MaximumBytes || (requireCurrentFiles && RequiredFiles.Any(p => !names.Contains(p))))
                throw new InvalidDataException("The release bundle is incomplete or exceeds its size limit.");
            return m;
        }

        internal static BundleManifest VerifyDirectory(string directory, string expected, string trustedExe)
        {
            BundleManifest m = ReadManifest(directory, expected, true);
            foreach (BundleFile f in m.Files)
            {
                string path = Under(directory, f.Path);
                if (!File.Exists(path) || new FileInfo(path).Length != f.Size || !Equal(Hash(path), f.Sha256))
                    throw new InvalidDataException("A bundle file is missing or damaged: " + f.Path + ". Extract the full release ZIP.");
            }
            string[] products = { "ScrapLab Survival World Toolkit", "ScrapLab Patch Helper for Scrap Mechanic", "ScrapLab Updater for Scrap Mechanic" };
            for (int i = 0; i < 3; i++)
            {
                string exe = Under(directory, RequiredFiles[i]);
                var info = FileVersionInfo.GetVersionInfo(exe);
                Version actual;
                if (!Version.TryParse(info.FileVersion, out actual) || actual.ToString(3) != m.Version ||
                    actual.Revision != 0 || info.ProductName != products[i])
                    throw new InvalidDataException("A program identity does not match the bundle: " + RequiredFiles[i]);
                if (trustedExe != null) CompanionSecurity.RequireMatchingSignerWhenSigned(trustedExe, exe);
            }
            return m;
        }

        internal static BundleManifest Extract(string zip, string destination, string digest, string version, string trustedExe)
        {
            NoLinks(zip); NoLinks(destination);
            if (!IsHash(digest) || new FileInfo(zip).Length > MaximumBytes || !Equal(Hash(zip), digest))
                throw new InvalidDataException("The release ZIP does not match GitHub's SHA-256 digest.");
            if (Directory.Exists(destination)) throw new IOException("The staging payload already exists.");
            Directory.CreateDirectory(destination);
            using (var archive = ZipFile.OpenRead(zip))
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long total = 0;
                if (archive.Entries.Count > 600) throw new InvalidDataException("The release ZIP has too many entries.");
                foreach (var entry in archive.Entries)
                {
                    // The build emits slash-separated names. Never normalize an
                    // attacker-controlled name into an accepted different name.
                    if (entry.FullName.EndsWith("/"))
                    {
                        if (entry.Length != 0 || !(entry.FullName == "WorldMap/" ||
                            ManagedPath(entry.FullName + "placeholder.js")))
                            throw new InvalidDataException("The ZIP contains an unexpected directory.");
                        continue;
                    }
                    string target = Under(destination, entry.FullName);
                    if (!names.Add(entry.FullName) || entry.Length <= 0 || entry.Length > 64L * 1024 * 1024 ||
                        (total += entry.Length) > MaximumBytes)
                        throw new InvalidDataException("The ZIP contains duplicate or oversized files.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (var input = entry.Open())
                    using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        CopyBounded(input, output, entry.Length);
                }
                BundleManifest m = VerifyDirectory(destination, version, trustedExe);
                if (names.Count != m.Files.Count + 1 || m.Files.Any(f => !names.Contains(f.Path)))
                    throw new InvalidDataException("The ZIP contains files outside its verified inventory.");
                return m;
            }
        }

        internal static void CopyBounded(Stream input, Stream output, long expected)
        {
            byte[] buffer = new byte[65536]; long copied = 0; int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                copied += count;
                if (copied > expected || copied > MaximumBytes) throw new InvalidDataException("An update exceeded its declared size.");
                output.Write(buffer, 0, count);
            }
            if (copied != expected) throw new InvalidDataException("The update download is incomplete.");
        }

        internal static string Stage(string root)
        { string path = Path.Combine(Path.GetFullPath(root), StageName); NoLinks(path); return path; }

        internal static Mutex Gate(string root)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\', '/').ToUpperInvariant());
            using (var sha = SHA256.Create())
                return new Mutex(false, @"Local\ScrapLab.Bundle." + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""));
        }

        internal static void LaunchWorker(string root, string action, int parent, string version)
        {
            string source = Under(root, "ScrapLab.Updater.exe");
            string worker = Path.Combine(Stage(root), "worker", "ScrapLab.Updater.exe");
            NoLinks(worker);
            if (FileVersionInfo.GetVersionInfo(source).ProductName != "ScrapLab Updater for Scrap Mechanic")
                throw new InvalidDataException("The update companion has an unexpected identity.");
            CompanionSecurity.RequireMatchingSignerWhenSigned(System.Reflection.Assembly.GetExecutingAssembly().Location, source);
            CopyVerified(source, worker, Hash(source));
            Process process = Process.Start(new ProcessStartInfo {
                FileName = worker, WorkingDirectory = root, UseShellExecute = false,
                CreateNoWindow = true, Arguments = action + " " + parent + " \"" + root.TrimEnd('\\') + "\" \"" + version + "\" \"" +
                    (action == "--apply-bundle" ? Hash(Under(Path.Combine(Stage(root), "payload"), ManifestName)) : "") + "\""
            });
            if (process == null) throw new IOException("Windows could not start the update companion.");
            process.Dispose();
        }

        internal static bool Enter(Mutex gate, int milliseconds)
        { try { return gate.WaitOne(milliseconds); } catch (AbandonedMutexException) { return true; } }

        internal static string State(string root)
        {
            string path = Path.Combine(Stage(root), "state"); NoLinks(path);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        internal static void AtomicText(string path, string text)
        {
            NoLinks(path); NoLinks(path + ".writing");
            using (var file = new FileStream(path + ".writing", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text); file.Write(bytes, 0, bytes.Length); file.Flush(true);
            }
            AtomicReplace(path + ".writing", path);
        }

        internal static void AtomicReplace(string source, string target)
        {
            NoLinks(source); NoLinks(target);
            if (File.Exists(target)) AtomicFileReplacement.ReplaceExisting(source, target, NoLinks);
            else File.Move(source, target);
            // No delete/move fallback: losing power between those operations
            // could leave the main EXE absent and unable to trigger recovery.
        }

        internal static void CopyVerified(string source, string target, string hash)
        {
            NoLinks(source); NoLinks(target);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
            { input.CopyTo(output); output.Flush(true); }
            if (!Equal(Hash(target), hash)) throw new InvalidDataException("An update backup or staged copy failed verification.");
        }

        internal static void Install(string root, string version, Action<string, int> checkpoint = null)
        {
            string stage = Stage(root), payload = Path.Combine(stage, "payload"), backup = Path.Combine(stage, "backup");
            string trusted = Under(root, "ScrapLab.exe");
            BundleManifest next = VerifyDirectory(payload, version, trusted);
            if (State(root) != "prepared") throw new IOException("An earlier update needs recovery first.");
            var files = next.Files.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.OrdinalIgnoreCase);
            files.Add(ManifestName, Hash(Under(payload, ManifestName)));
            if (File.Exists(Under(root, ManifestName)))
            {
                foreach (var old in ReadManifest(root, null, false).Files)
                    if (!files.ContainsKey(old.Path))
                    {
                        string target = Under(root, old.Path);
                        if (File.Exists(target) && !Equal(Hash(target), old.Sha256))
                            throw new IOException("An obsolete app file was modified: " + old.Path + ". Keep a copy and reinstall the complete ZIP.");
                        files.Add(old.Path, null);
                    }
            }
            var journal = new BundleJournal { Schema = 1, Version = version, Changes = new List<BundleChange>() };
            // Keep the main entry point in place until every dependency is ready.
            foreach (var pair in files.OrderBy(f => Equal(f.Key, "ScrapLab.exe") ? 2 : Equal(f.Key, ManifestName) ? 1 : 0).ThenBy(f => f.Key, StringComparer.Ordinal))
            {
                string target = Under(root, pair.Key);
                if (Directory.Exists(target)) throw new IOException("An app file is blocked by a folder: " + pair.Key);
                string before = File.Exists(target) ? Hash(target) : null;
                if (before != null)
                {
                    if ((File.GetAttributes(target) & FileAttributes.ReadOnly) != 0)
                        throw new IOException("The app folder contains read-only files. Move the complete app to a writable folder.");
                    // Probe replacement locks before any installation writes.
                    using (File.Open(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                    CopyVerified(target, Under(backup, pair.Key), before);
                }
                journal.Changes.Add(new BundleChange { Path = pair.Key, Before = before, After = pair.Value });
            }
            AtomicText(Path.Combine(stage, "journal.json"), Json().Serialize(journal));
            AtomicText(Path.Combine(stage, "state"), "applying");
            if (checkpoint != null) checkpoint("journal", 0);
            int index = 0;
            foreach (var change in journal.Changes)
            {
                string target = Under(root, change.Path);
                if (change.After == null) { if (File.Exists(target)) File.Delete(target); }
                else
                {
                    string candidate = Path.Combine(stage, "next.tmp");
                    CopyVerified(Under(payload, change.Path), candidate, change.After);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    AtomicReplace(candidate, target);
                    if (!Equal(Hash(target), change.After)) throw new InvalidDataException("An installed file failed verification.");
                }
                if (checkpoint != null) checkpoint("file", ++index);
            }
            VerifyDirectory(root, version, null);
            if (checkpoint != null) checkpoint("verified", index);
            AtomicText(Path.Combine(stage, "state"), "committed");
            if (checkpoint != null) checkpoint("committed", index);
        }

        internal static void Recover(string root, Action<string, int> checkpoint = null)
        {
            string stage = Stage(root), state = State(root);
            if (state != "" && state != "prepared" && state != "committed" && state != "rolled-back" && state != "applying" && state != "rolling-back")
                throw new InvalidDataException("The recovery state is invalid. Keep the backup folder and reinstall the full ZIP.");
            if (state != "applying" && state != "rolling-back") return;
            string journalPath = Path.Combine(stage, "journal.json"); NoLinks(journalPath);
            if (!File.Exists(journalPath) || new FileInfo(journalPath).Length > 1024 * 1024)
                throw new InvalidDataException("The update recovery journal is missing or damaged. Keep the backup folder and reinstall the complete ZIP.");
            BundleJournal j = Json().Deserialize<BundleJournal>(File.ReadAllText(journalPath));
            if (j == null || j.Schema != 1 || j.Changes == null || j.Changes.Count == 0 || j.Changes.Count > 1025)
                throw new InvalidDataException("The update recovery journal is invalid.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in j.Changes)
            {
                if (c == null || !ManagedPath(c.Path) || !names.Add(c.Path) ||
                    (c.Before != null && !IsHash(c.Before)) || (c.After != null && !IsHash(c.After)))
                    throw new InvalidDataException("The recovery file inventory is invalid.");
                Under(root, c.Path);
                if (c.Before != null && !Equal(Hash(Under(Path.Combine(stage, "backup"), c.Path)), c.Before))
                    throw new InvalidDataException("An update backup is damaged. Recovery files have been retained.");
            }
            AtomicText(Path.Combine(stage, "state"), "rolling-back");
            int index = 0;
            foreach (var c in j.Changes.AsEnumerable().Reverse())
            {
                string target = Under(root, c.Path);
                if (c.Before == null)
                {
                    if (File.Exists(target))
                    {
                        if (!Equal(Hash(target), c.After)) throw new IOException("A newly installed file changed before recovery: " + c.Path);
                        File.Delete(target);
                    }
                }
                else if (!File.Exists(target) || !Equal(Hash(target), c.Before))
                {
                    string candidate = Path.Combine(stage, "restore.tmp");
                    CopyVerified(Under(Path.Combine(stage, "backup"), c.Path), candidate, c.Before);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)); AtomicReplace(candidate, target);
                    if (!Equal(Hash(target), c.Before)) throw new InvalidDataException("A restored file failed verification.");
                }
                if (checkpoint != null) checkpoint("restore", ++index);
            }
            AtomicText(Path.Combine(stage, "state"), "rolled-back");
        }

        internal static void Cleanup(string root)
        {
            string stage = Stage(root);
            if (!Directory.Exists(stage)) return;
            string state = State(root);
            if (state != "committed" && state != "rolled-back" && state != "prepared" && state != "")
                throw new IOException("An interrupted update must be recovered before cleanup.");
            // Walk without following junctions; validate the whole tree first.
            CheckTree(stage);
            Directory.Delete(stage, true);
        }

        private static void CheckTree(string directory)
        {
            NoLinks(directory);
            foreach (string f in Directory.GetFiles(directory)) NoLinks(f);
            foreach (string d in Directory.GetDirectories(directory)) CheckTree(d);
        }
    }
}
