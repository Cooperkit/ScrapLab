using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapLoopbackServer : IDisposable
    {
        private const int MaximumHeaderBytes = 16 * 1024;
        internal const int MaximumClients = 32;
        private readonly HashSet<TcpClient> clients = new HashSet<TcpClient>();
        private readonly int boundPort;
        private readonly string webRoot;
        private readonly Dictionary<string, string> files;
        private readonly string token;
        private readonly TcpListener listener;
        private readonly Thread acceptThread;
        private readonly Func<string, string, string> apiHandler;
        private readonly Func<string, string> dynamicFileResolver;
        private volatile bool stopping;
        internal Func<MapBaseSnapshot> SnapshotSource { get; set; }
        internal Func<string, MapBaseSnapshot> WorldSnapshotSource { get; set; }
        internal Func<string, string, Tuple<long, Action<Stream>>> BinarySource { get; set; }

        internal WorldMapLoopbackServer(string root,
            Func<string, string, string> dynamicApi = null,
            IDictionary<string, string> externalFiles = null,
            Func<string, string> derivedFileResolver = null)
        {
            if (String.IsNullOrWhiteSpace(root))
                throw new ArgumentException("A map web root is required.");
            webRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(webRoot))
                throw new DirectoryNotFoundException(
                    "The map web root is missing.");
            files = BuildAllowlist(webRoot);
            AddExternalFiles(files, externalFiles);
            apiHandler = dynamicApi;
            dynamicFileResolver = derivedFileResolver;
            RequireRoute("index.html");
            RequireRoute("styles.css");
            RequireRoute("host.js");
            RequireRoute("app.js");
            RequireRoute("view.js");
            RequireRoute("camera.js");
            RequireRoute("session.js");
            RequireRoute("discovery.js");
            RequireRoute("terrain.js");
            RequireRoute("water.js");
            RequireRoute("particles.js");
            RequireRoute("voxel-data.js");
            RequireRoute("placement-page.js");
            RequireRoute("voxel-worker.js");
            RequireRoute("voxel-material.js");
            RequireRoute("voxel-surface.js");
            RequireRoute("indoor.js");
            RequireRoute("world-switcher.js");
            RequireRoute("placement-rays.js");
            RequireRoute("tga-source.js");
            RequireRoute("unit-surfaces.js");
            RequireRoute("unit-idle-data.js");
            RequireRoute("unit-idles.js");
            RequireRoute("unit-portrait.js");
            RequireRoute("wedge-frame.js");
            RequireRoute("voxel-survey.js");
            RequireRoute("surface-lights.js");
            RequireRoute("atmosphere.js");
            RequireRoute("scene-lighting.js");
            RequireRoute("scene-film.js");
            RequireRoute("sun-depth.js");
            RequireRoute("effect-surface.js");
            RequireRoute("asset-flow.js");
            RequireRoute("particle-path.js");
            RequireRoute("particle-spawn.js");
            RequireRoute("particle-contact.js");
            RequireRoute("water-occlusion.js");
            RequireRoute("terrain-elevation.js");
            RequireRoute("room-lights.js");
            RequireRoute("arena-track.js");
            RequireRoute("voxel-water.js");
            RequireRoute("world-recall.js");
            RequireRoute("block-section.js");
            RequireRoute("particle-bloom.js");
            RequireRoute("particle-data.js");
            RequireRoute("effect-data.js");
            RequireRoute("effect-mesh.js");
            RequireRoute("world-effects.js");
            RequireRoute("scene-capture.js");
            RequireRoute("assets.js");
            RequireRoute("asset-decode.js");
            RequireRoute("asset-decode-worker.js");
            RequireRoute("ogre-mesh.js");
            RequireRoute("asset-batching.js");
            RequireRoute("asset-render-batching.js");
            RequireRoute("decals.js");
            RequireRoute("decal-projection-data.js");
            RequireRoute("decal-projection-pool.js");
            RequireRoute("decal-projection-worker.js");
            RequireRoute("decal-group-coalescing.js");
            RequireRoute("texture-readiness.js");
            RequireRoute("drops.js");
            RequireRoute("units.js");
            RequireRoute("unit-models.js");
            RequireRoute("character-data.js");
            RequireRoute("markers.js");
            RequireRoute("raids.js");
            RequireRoute("fixture.json");
            RequireRoute("vendor/three.module.min.js");
            RequireRoute("vendor/three.core.min.js");
            token = NewToken();
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(16);
            boundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            acceptThread = new Thread(AcceptLoop)
            {
                IsBackground = true,
                Name = "ScrapLab World Map loopback"
            };
            acceptThread.Start();
        }

        internal int Port
        {
            get
            {
                return boundPort;
            }
        }

        internal string Token { get { return token; } }
        internal int ActiveClients { get { lock (clients) return clients.Count; } }

        internal string Url
        {
            get
            {
                return "http://127.0.0.1:" + Port.ToString() +
                    "/s/" + token + "/index.html";
            }
        }

        internal IPAddress BoundAddress
        {
            get
            {
                return ((IPEndPoint)listener.LocalEndpoint).Address;
            }
        }

        internal void AddSessionExternalFiles(
            IDictionary<string, string> externalFiles)
        {
            lock (files) AddExternalFiles(files, externalFiles);
        }

        public void Dispose()
        {
            stopping = true;
            try { listener.Stop(); }
            catch { }
            lock (clients)
                foreach (TcpClient client in clients) try { client.Close(); } catch { }
            if (Thread.CurrentThread != acceptThread)
                acceptThread.Join(1500);
        }

        private void AcceptLoop()
        {
            while (!stopping)
            {
                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient();
                    lock (clients)
                    {
                        if (stopping || clients.Count >= MaximumClients)
                        { client.Close(); continue; }
                        clients.Add(client);
                    }
                    TcpClient accepted = client;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try { using (accepted) if (!stopping) Handle(accepted); }
                        finally { lock (clients) clients.Remove(accepted); }
                    });
                }
                catch (SocketException)
                {
                    if (!stopping && client != null) client.Close();
                }
                catch (ObjectDisposedException) { }
            }
        }

        private void Handle(TcpClient client)
        {
            try
            {
                IPEndPoint remote = client.Client.RemoteEndPoint as IPEndPoint;
                if (remote == null || !IPAddress.IsLoopback(remote.Address))
                    return;
                client.ReceiveTimeout = 3000;
                client.SendTimeout = 3000;
                using (NetworkStream stream = client.GetStream())
                {
                    string header = ReadHeader(stream);
                    if (String.IsNullOrEmpty(header)) return;
                    string[] lines = header.Split(new[] { "\r\n" },
                        StringSplitOptions.None);
                    string[] request = lines[0].Split(' ');
                    if (request.Length != 3 ||
                        (request[2] != "HTTP/1.0" && request[2] != "HTTP/1.1"))
                    {
                        WriteStatus(stream, 400, "Bad Request", false);
                        return;
                    }
                    string method = request[0];
                    bool head = String.Equals(method, "HEAD",
                        StringComparison.Ordinal);
                    string authority = "127.0.0.1:" + Port.ToString();
                    string origin = HeaderValue(lines, "Origin");
                    if (lines.Count(line => line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) != 1 ||
                        lines.Count(line => line.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase)) > 1 ||
                        HeaderValue(lines, "Host") != authority ||
                        (!String.IsNullOrEmpty(origin) && origin != "http://" + authority))
                    {
                        WriteStatus(stream, 403, "Forbidden", head);
                        return;
                    }
                    if (!head && !String.Equals(method, "GET",
                        StringComparison.Ordinal))
                    {
                        WriteStatus(stream, 405, "Method Not Allowed", false,
                            "Allow: GET, HEAD\r\n");
                        return;
                    }
                    if (HasRequestBody(lines))
                    {
                        WriteStatus(stream, 413, "Payload Not Allowed", head);
                        return;
                    }

                    string rawTarget = request[1];
                    int queryIndex = rawTarget.IndexOf('?');
                    string rawQuery = queryIndex >= 0
                        ? rawTarget.Substring(queryIndex + 1) : String.Empty;
                    string rawPath = queryIndex >= 0
                        ? rawTarget.Substring(0, queryIndex) : rawTarget;
                    string path;
                    try { path = Uri.UnescapeDataString(rawPath); }
                    catch
                    {
                        WriteStatus(stream, 400, "Bad Request", head);
                        return;
                    }
                    if (path.IndexOf('\0') >= 0 ||
                        path.Contains("\\") || path.Contains("..") ||
                        path.Contains(":"))
                    {
                        WriteStatus(stream, 400, "Bad Request", head);
                        return;
                    }
                    string prefix = "/s/" + token + "/";
                    if (!path.StartsWith(prefix,
                        StringComparison.Ordinal))
                    {
                        WriteStatus(stream, 403, "Forbidden", head);
                        return;
                    }
                    string route = path.Substring(prefix.Length);
                    if (route.Length == 0) route = "index.html";
                    if (route.StartsWith("api/", StringComparison.Ordinal))
                    {
                        if (apiHandler == null)
                        {
                            WriteStatus(stream, 404, "Not Found", head);
                            return;
                        }
                        if (BinarySource != null && (route == "api/world-assets/chunk.bin" ||
                            (route.StartsWith("api/world/", StringComparison.Ordinal) &&
                            route.EndsWith(".bin", StringComparison.Ordinal))))
                        {
                            Tuple<long, Action<Stream>> binary = null;
                            try { binary = BinarySource(route.Substring(4), rawQuery); }
                            catch (Exception) { WriteStatus(stream, 409, "Conflict", head); return; }
                            if (binary == null) { WriteStatus(stream, 404, "Not Found", head); return; }
                            WriteHeaders(stream, 200, "OK", "application/octet-stream", binary.Item1, "", "no-store");
                            if (!head)
                            {
                                var output = new BufferedStream(stream, 131072);
                                binary.Item2(output);
                                output.Flush();
                            }
                            return;
                        }
                        if (rawQuery == "pages=1" && ((route == "api/snapshot" && SnapshotSource != null) ||
                            (WorldSnapshotSource != null && route.StartsWith("api/world/", StringComparison.Ordinal) &&
                            route.EndsWith("/snapshot", StringComparison.Ordinal))))
                        {
                            // Keep the same generation for every page. Requests
                            // still pass all host, session, verb and body checks.
                            MapBaseSnapshot snapshot;
                            try { snapshot = route == "api/snapshot" ? SnapshotSource() :
                                WorldSnapshotSource(route.Substring(4)); }
                            catch (Exception) { WriteStatus(stream, 409, "Conflict", head); return; }
                            if (snapshot != null)
                            {
                                WriteHeaders(stream, 200, "OK",
                                    "application/x-ndjson; charset=utf-8", -1, "", "no-store");
                                if (!head) WorldMapSnapshotJson.WriteSnapshotPages(stream, snapshot);
                                return;
                            }
                        }
                        string json;
                        try { json = apiHandler(route.Substring(4), rawQuery); }
                        catch (Exception exception)
                        {
                            json = "{\"Success\":false,\"Error\":" +
                                QuoteJson(exception.Message) + "}";
                        }
                        if (json == null)
                        {
                            WriteStatus(stream, 404, "Not Found", head);
                            return;
                        }
                        byte[] apiContent = Encoding.UTF8.GetBytes(json);
                        WriteResponse(stream, 200, "OK",
                            "application/json; charset=utf-8", apiContent, head);
                        return;
                    }
                    string file;
                    lock (files) files.TryGetValue(route, out file);
                    if (String.IsNullOrWhiteSpace(file) &&
                        (IsDerivedBasemapRoute(route) || IsCharacterPoseRoute(route)) &&
                        dynamicFileResolver != null)
                    {
                        try { file = dynamicFileResolver(route); }
                        catch { file = null; }
                    }
                    if (String.IsNullOrWhiteSpace(file) || !File.Exists(file))
                    {
                        WriteStatus(stream, 404, "Not Found", head);
                        return;
                    }
                    string rangeHeader = HeaderValue(lines, "Range");
                    if (!String.IsNullOrWhiteSpace(rangeHeader))
                    {
                        long start, end;
                        FileInfo info = new FileInfo(file);
                        if (!TryParseRange(rangeHeader, info.Length,
                            out start, out end))
                        {
                            WriteStatus(stream, 416,
                                "Range Not Satisfiable", head,
                                "Content-Range: bytes */" +
                                info.Length.ToString() + "\r\n");
                            return;
                        }
                        WriteFile(stream, file, start, end - start + 1, 206, "Partial Content",
                            Mime(route), head,
                            "Accept-Ranges: bytes\r\nContent-Range: bytes " +
                            start.ToString() + "-" + end.ToString() + "/" +
                            info.Length.ToString() + "\r\n", "private, max-age=3600, immutable");
                        return;
                    }
                    WriteFile(stream, file, 0, new FileInfo(file).Length, 200, "OK", Mime(route),
                        head, "Accept-Ranges: bytes\r\n", (route.StartsWith("terrain/",
                            StringComparison.Ordinal) || route.StartsWith(
                                "terrain-material/", StringComparison.Ordinal) ||
                            route.StartsWith("terrain-derived/", StringComparison.Ordinal))
                            || route.StartsWith("world-asset/", StringComparison.Ordinal)
                            || route.StartsWith("world-effect/", StringComparison.Ordinal)
                            ? "private, max-age=3600, immutable" : "no-store");
                }
            }
            catch
            {
                // A malformed or disconnected browser request must never
                // crash the ScrapLab host process.
            }
        }

        private static string ReadHeader(NetworkStream stream)
        {
            MemoryStream buffer = new MemoryStream();
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            int matched = 0;
            while (buffer.Length < MaximumHeaderBytes && elapsed.ElapsedMilliseconds < 5000)
            {
                int value = stream.ReadByte();
                if (value < 0) return String.Empty;
                buffer.WriteByte((byte)value);
                if ((matched == 0 && value == '\r') ||
                    (matched == 1 && value == '\n') ||
                    (matched == 2 && value == '\r') ||
                    (matched == 3 && value == '\n'))
                {
                    matched++;
                    if (matched == 4)
                        return Encoding.ASCII.GetString(buffer.ToArray());
                }
                else
                {
                    matched = value == '\r' ? 1 : 0;
                }
            }
            throw new InvalidDataException("The HTTP header is too large.");
        }

        private static bool HasRequestBody(string[] lines)
        {
            if (lines.Any(line => line.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase))) return true;
            foreach (string line in lines)
            {
                if (!line.StartsWith("Content-Length:",
                    StringComparison.OrdinalIgnoreCase)) continue;
                long length;
                string value = line.Substring(line.IndexOf(':') + 1).Trim();
                if (!Int64.TryParse(value, out length) || length != 0)
                    return true;
            }
            return false;
        }

        private static string HeaderValue(string[] lines, string name)
        {
            string prefix = name + ":";
            foreach (string line in lines)
                if (line.StartsWith(prefix,
                    StringComparison.OrdinalIgnoreCase))
                    return line.Substring(prefix.Length).Trim();
            return String.Empty;
        }

        internal static bool TryParseRange(string value, long length,
            out long start, out long end)
        {
            start = end = 0;
            if (length <= 0 || String.IsNullOrWhiteSpace(value) ||
                !value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase) ||
                value.IndexOf(',') >= 0) return false;
            string[] parts = value.Substring(6).Split('-');
            if (parts.Length != 2 || String.IsNullOrWhiteSpace(parts[0]) ||
                String.IsNullOrWhiteSpace(parts[1]) ||
                !Int64.TryParse(parts[0], out start) ||
                !Int64.TryParse(parts[1], out end) || start < 0 ||
                end < start || end >= length || end - start + 1 >
                    2L * 1024L * 1024L) return false;
            return true;
        }

        private void WriteFile(NetworkStream output, string path, long start, long length,
            int status, string reason, string mime, bool head,
            string extraHeaders, string cacheControl)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.Read, 65536,
                FileOptions.SequentialScan))
            {
                WriteHeaders(output, status, reason, mime, length, extraHeaders, cacheControl);
                if (head) return;
                byte[] buffer = new byte[65536];
                stream.Position = start;
                long remaining = length;
                while (remaining > 0 && !stopping)
                {
                    int count = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (count <= 0)
                        throw new EndOfStreamException(
                            "The requested terrain range was truncated.");
                    output.Write(buffer, 0, count);
                    remaining -= count;
                }
            }
        }

        private static void WriteStatus(NetworkStream stream, int status,
            string reason, bool head, string extraHeaders = "")
        {
            byte[] body = Encoding.UTF8.GetBytes(
                status.ToString() + " " + reason + "\n");
            WriteResponse(stream, status, reason, "text/plain; charset=utf-8",
                body, head, extraHeaders);
        }

        private static void WriteResponse(NetworkStream stream, int status,
            string reason, string mime, byte[] body, bool head,
            string extraHeaders = "", string cacheControl = "no-store")
        {
            WriteHeaders(stream, status, reason, mime, body.Length, extraHeaders, cacheControl);
            if (!head) stream.Write(body, 0, body.Length);
        }

        private static void WriteHeaders(NetworkStream stream, int status,
            string reason, string mime, long length, string extraHeaders, string cacheControl)
        {
            string headers = "HTTP/1.1 " + status.ToString() + " " + reason +
                "\r\nContent-Type: " + mime +
                (length < 0 ? "" : "\r\nContent-Length: " + length.ToString()) +
                "\r\nConnection: close" +
                "\r\nCache-Control: " + cacheControl +
                "\r\nX-Content-Type-Options: nosniff" +
                "\r\nReferrer-Policy: no-referrer" +
                "\r\nContent-Security-Policy: default-src 'self'; " +
                "script-src 'self'; style-src 'self'; img-src 'self' data:; " +
                "connect-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'" +
                "\r\n" + extraHeaders + "\r\n";
            byte[] prefix = Encoding.ASCII.GetBytes(headers);
            stream.Write(prefix, 0, prefix.Length);
        }

        private static Dictionary<string, string> BuildAllowlist(string root)
        {
            string[] allowed =
            {
                "index.html",
                "styles.css",
                "host.js",
                "app.js",
                "view.js",
                "camera.js",
                "session.js",
                "discovery.js",
                "fixture.json",
                "terrain.js",
                "water.js",
                "particles.js",
                "voxel-data.js",
                "placement-page.js",
                "voxel-worker.js",
                "voxel-material.js",
                "voxel-surface.js",
                "indoor.js",
                "world-switcher.js",
                "placement-rays.js",
                "tga-source.js",
                "unit-surfaces.js",
                "unit-idle-data.js",
                "unit-idles.js",
                "unit-portrait.js",
                "wedge-frame.js",
                "voxel-survey.js",
                "surface-lights.js",
                "atmosphere.js",
                "scene-lighting.js",
                "scene-film.js",
                "sun-depth.js",
                "effect-surface.js",
                "asset-flow.js",
                "particle-path.js",
                "particle-spawn.js",
                "particle-contact.js",
                "water-occlusion.js",
                "terrain-elevation.js",
                "room-lights.js",
                "arena-track.js",
                "voxel-water.js",
                "world-recall.js",
                "block-section.js",
                "particle-bloom.js",
                "particle-data.js",
                "effect-data.js",
                "effect-mesh.js",
                "world-effects.js",
                "scene-capture.js",
                "assets.js",
                "asset-decode.js",
                "asset-decode-worker.js",
                "ogre-mesh.js",
                "asset-batching.js",
                "asset-render-batching.js",
                "decals.js",
                "decal-projection-data.js", "decal-projection-pool.js", "decal-projection-worker.js",
                "decal-group-coalescing.js",
                "texture-readiness.js",
                "drops.js",
                "units.js",
                "unit-models.js",
                "character-data.js",
                "markers.js",
                "raids.js",
                "vendor/three.module.min.js",
                "vendor/three.core.min.js"
                ,"vendor/loaders/FBXLoader.js"
                ,"vendor/loaders/ColladaLoader.js"
                ,"vendor/loaders/collada/ColladaParser.js"
                ,"vendor/loaders/collada/ColladaComposer.js"
                ,"vendor/loaders/TGALoader.js"
                ,"vendor/curves/NURBSCurve.js"
                ,"vendor/curves/NURBSUtils.js"
                ,"vendor/libs/fflate.module.js"
            };
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string route in allowed)
            {
                string file = Path.GetFullPath(Path.Combine(
                    root, route.Replace('/', Path.DirectorySeparatorChar)));
                string prefix = root + Path.DirectorySeparatorChar;
                if (!file.StartsWith(prefix,
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(
                        "The map allowlist escaped its web root.");
                if (File.Exists(file)) result[route] = file;
            }
            return result;
        }

        private static void AddExternalFiles(Dictionary<string, string> target,
            IDictionary<string, string> externalFiles)
        {
            if (externalFiles == null) return;
            foreach (KeyValuePair<string, string> pair in externalFiles)
            {
                string route = pair.Key ?? String.Empty;
                bool tilePreview = IsTilePreviewRoute(route);
                bool terrainMaterial = IsTerrainMaterialRoute(route);
                bool waterMaterial = IsWaterMaterialRoute(route);
                bool worldAsset = IsWorldAssetRoute(route);
                bool unitIcon = IsUnitIconRoute(route);
                bool particleTexture = System.Text.RegularExpressions.Regex.IsMatch(route, @"\Aparticle-textures/[0-9a-f]{24}\.tga\z");
                bool characterTexture = System.Text.RegularExpressions.Regex.IsMatch(route, @"\Aunit-texture/[0-9a-f]{24}\.(tga|png)\z");
                bool worldEffect = System.Text.RegularExpressions.Regex.IsMatch(route, @"\Aworld-effect/[0-9a-f]{24}\.(fbx|mesh|tga|png|exr)\z");
                bool beaconIcon = System.Text.RegularExpressions.Regex.IsMatch(route, @"\Abeacon-icon/[0-9a-f]{16}\.png\z");
                if ((!tilePreview && !terrainMaterial && !waterMaterial &&
                    !worldAsset && !unitIcon && !beaconIcon && !particleTexture && !worldEffect && !characterTexture) ||
                    String.IsNullOrWhiteSpace(pair.Value))
                    continue;
                string file;
                try { file = Path.GetFullPath(pair.Value); }
                catch { continue; }
                string extension = Path.GetExtension(file).ToLowerInvariant();
                string requiredExtension = tilePreview || unitIcon || beaconIcon ? ".png" :
                    terrainMaterial || waterMaterial ? ".tga" :
                    Path.GetExtension(route).ToLowerInvariant();
                FileInfo info = new FileInfo(file);
                if (!info.Exists || info.Length <= 0 ||
                    (worldAsset && info.Length > 128L * 1024L * 1024L) ||
                    (particleTexture && info.Length > 64L * 1024L * 1024L) ||
                    (worldEffect && info.Length > 32L * 1024L * 1024L) ||
                    (worldEffect && extension == ".exr" && !IsLaserVolume(file)) ||
                    (characterTexture && info.Length > 32L * 1024L * 1024L) ||
                    !String.Equals(extension, requiredExtension,
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!target.ContainsKey(route)) target.Add(route, file);
            }
        }

        // Deliberately narrow. The browser only knows the installed single
        // channel, raw scanline layout of this one 64-cubed noise image.
        internal static bool IsLaserVolume(string file)
        {
            if (String.IsNullOrEmpty(file) || !file.Replace('\\', '/').EndsWith(
                "/Survival/Textures/3dgrunge/t_3dgrunge_noise01.exr", StringComparison.OrdinalIgnoreCase)) return false;
            var info = new FileInfo(file);
            return info.Exists && info.Length == 1050901;
        }

        private static bool IsTilePreviewRoute(string route)
        {
            if (!route.StartsWith("terrain/", StringComparison.Ordinal) ||
                !route.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return false;
            string name = route.Substring(8, route.Length - 12);
            Guid uuid;
            return Guid.TryParse(name, out uuid);
        }

        private static bool IsTerrainMaterialRoute(string route)
        {
            if (!route.StartsWith("terrain-material/", StringComparison.Ordinal) ||
                !route.EndsWith(".tga", StringComparison.OrdinalIgnoreCase))
                return false;
            string name = route.Substring("terrain-material/".Length,
                route.Length - "terrain-material/".Length - ".tga".Length);
            string[] parts = name.Split('-');
            int index;
            return parts.Length == 2 && Int32.TryParse(parts[0], out index) &&
                index >= 0 && index <= 8 &&
                (parts[1] == "dif" || parts[1] == "nor" ||
                    parts[1] == "asg") &&
                String.Equals(route, "terrain-material/" + index.ToString() +
                    "-" + parts[1] + ".tga", StringComparison.Ordinal);
        }

        private static bool IsWaterMaterialRoute(string route)
        {
            string[] allowed =
            {
                "water-material/water-color.tga",
                "water-material/water-low-normal.tga",
                "water-material/water-high-normal.tga",
                "water-material/water-caustics.tga",
                "water-material/chemical-normal.tga",
                "water-material/chemical-caustics.tga",
                "water-material/oil-normal.tga",
                "water-material/oil-caustics.tga",
                "water-material/underwater-flow.tga",
                "water-material/underwater-color.tga",
                "water-material/underwater-caustics.tga"
            };
            return allowed.Contains(route, StringComparer.Ordinal);
        }

        private static bool IsCharacterPoseRoute(string route)
        { return System.Text.RegularExpressions.Regex.IsMatch(route, @"\A(unit-(?:model|motion)/[0-9a-f]{32}\.bin|unit-texture/[0-9a-f]{24}\.tga)\z"); }

        private static bool IsDerivedBasemapRoute(string route)
        {
            const string closePrefix = "terrain-derived/close-";
            const string closeSuffix = ".bin";
            if (route.StartsWith(closePrefix, StringComparison.Ordinal) &&
                route.EndsWith(closeSuffix,
                    StringComparison.OrdinalIgnoreCase))
            {
                string closeHash = route.Substring(closePrefix.Length,
                    route.Length - closePrefix.Length - closeSuffix.Length);
                return closeHash.Length == 12 && closeHash.All(value =>
                    value >= '0' && value <= '9' ||
                    value >= 'a' && value <= 'f') &&
                    String.Equals(route, closePrefix + closeHash + closeSuffix,
                        StringComparison.Ordinal);
            }
            const string prefix = "terrain-derived/basemap-";
            const string suffix = ".png";
            if (!route.StartsWith(prefix, StringComparison.Ordinal) ||
                !route.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return false;
            string name = route.Substring(prefix.Length,
                route.Length - prefix.Length - suffix.Length);
            string[] parts = name.Split('-');
            string hash = parts[0];
            if (hash.Length != 12) return false;
            foreach (char value in hash)
                if (!((value >= '0' && value <= '9') ||
                    (value >= 'a' && value <= 'f'))) return false;
            if (parts.Length == 1) return true;
            int column, row;
            return parts.Length == 3 && Int32.TryParse(parts[1], out column) &&
                Int32.TryParse(parts[2], out row) && column >= 0 && column < 64 &&
                row >= 0 && row < 64 && String.Equals(name, hash + "-" +
                column.ToString() + "-" + row.ToString(),
                StringComparison.Ordinal);
        }

        private static bool IsWorldAssetRoute(string route)
        {
            if (!route.StartsWith("world-asset/", StringComparison.Ordinal))
                return false;
            string[] parts = route.Split('/');
            if (parts.Length != 3 || parts[1].Length != 16) return false;
            foreach (char value in parts[1])
                if (!((value >= '0' && value <= '9') ||
                    (value >= 'a' && value <= 'f'))) return false;
            string extension = Path.GetExtension(parts[2]).ToLowerInvariant();
            string stem = Path.GetFileNameWithoutExtension(parts[2]);
            if (stem == "model")
                return extension == ".fbx" || extension == ".dae" || extension == ".mesh";
            if (stem == "pose0")
                return extension == ".fbx" || extension == ".mesh";
            if (stem == "wedge-border-diffuse" || stem == "wedge-border-asg" ||
                stem == "wedge-border-normal")
                return extension == ".tga" || extension == ".png";
            string texturePrefix = stem.StartsWith("flow-mask", StringComparison.Ordinal) ? "flow-mask" :
                stem.StartsWith("flow", StringComparison.Ordinal) ? "flow" : stem.StartsWith("detail-normal",
                StringComparison.Ordinal) ? "detail-normal" : stem.StartsWith("diffuse",
                StringComparison.Ordinal) ? "diffuse" : stem.StartsWith("normal",
                StringComparison.Ordinal) ? "normal" : stem.StartsWith("asg",
                StringComparison.Ordinal) ? "asg" : String.Empty;
            string suffix = texturePrefix.Length == 0 ? String.Empty :
                stem.Substring(texturePrefix.Length);
            bool textureStem = texturePrefix.Length > 0 &&
                (suffix.Length == 0 || suffix.All(Char.IsDigit));
            return textureStem && (extension == ".tga" || extension == ".png");
        }

        private static bool IsUnitIconRoute(string route)
        {
            const string prefix = "unit-icon/";
            if (!route.StartsWith(prefix, StringComparison.Ordinal) ||
                !route.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return false;
            string name = route.Substring(prefix.Length,
                route.Length - prefix.Length - 4);
            if (name.Length == 0 || name.Length > 64 || name.Contains("/"))
                return false;
            foreach (char value in name)
                if (!Char.IsLetterOrDigit(value) && value != '_' && value != '-')
                    return false;
            return String.Equals(route, prefix + name + ".png",
                StringComparison.Ordinal);
        }

        private void RequireRoute(string route)
        {
            if (!files.ContainsKey(route))
                throw new FileNotFoundException(
                    "A required map web resource is missing: " + route);
        }

        private static string Mime(string route)
        {
            string extension = Path.GetExtension(route).ToLowerInvariant();
            if (extension == ".html") return "text/html; charset=utf-8";
            if (extension == ".css") return "text/css; charset=utf-8";
            if (extension == ".js") return "text/javascript; charset=utf-8";
            if (extension == ".json")
                return "application/json; charset=utf-8";
            if (extension == ".png") return "image/png";
            if (extension == ".tga") return "image/x-tga";
            if (extension == ".fbx") return "application/octet-stream";
            return "application/octet-stream";
        }

        private static string NewToken()
        {
            byte[] bytes = new byte[32];
            using (RandomNumberGenerator random =
                RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            return WorldMapUtilities.ToHex(bytes);
        }

        private static string QuoteJson(string value)
        {
            if (value == null) return "null";
            StringBuilder text = new StringBuilder(value.Length + 2);
            text.Append('"');
            foreach (char character in value)
            {
                switch (character)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\t': text.Append("\\t"); break;
                    default:
                        if (character < 32)
                            text.Append("\\u").Append(((int)character).ToString("x4"));
                        else text.Append(character);
                        break;
                }
            }
            return text.Append('"').ToString();
        }
    }
}
