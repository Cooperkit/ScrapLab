using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapForm : Form
    {
        private const int WmNcHitTest = 0x0084;
        private const int WmNcLButtonDown = 0x00A1;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int HtClient = 1;
        private const int HtCaption = 2;
        private const int HtLeft = 10;
        private const int HtRight = 11;
        private const int HtTop = 12;
        private const int HtTopLeft = 13;
        private const int HtTopRight = 14;
        private const int HtBottom = 15;
        private const int HtBottomLeft = 16;
        private const int HtBottomRight = 17;
        private const int ResizeGrip = 8;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinTrackSize;
            public NativePoint MaxTrackSize;
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(
            IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        // The loopback client receives one allowance for its detached map,
        // never the workstation's memory counters. Existing clients and hosts
        // without a reading use the conservative zero value.
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong Physical, AvailablePhysical, CommitLimit, AvailableCommit;
            public ulong Virtual, AvailableVirtual, Extended;
        }

        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        internal static int ReturnDetailClass(ulong totalMiB, ulong freeMiB, ulong commitMiB)
        {
            if (totalMiB < 12288 || freeMiB < 1536 || commitMiB < 3072) return 0;
            if (totalMiB >= 20480)
            {
                if (freeMiB >= 6656 && commitMiB >= 9216) return 3;
                if (freeMiB >= 3456 && commitMiB >= 5632) return 2;
            }
            return 1;
        }

        private static int ReturnDetailAllowance()
        {
            if (!Environment.Is64BitProcess) return 0;
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            try
            {
                return GlobalMemoryStatusEx(ref memory) ?
                    ReturnDetailClass(memory.Physical >> 20, memory.AvailablePhysical >> 20,
                        memory.AvailableCommit >> 20) : 0;
            }
            catch (DllNotFoundException) { return 0; }
            catch (EntryPointNotFoundException) { return 0; }
        }

        private readonly WebView2 webView;
        private bool sessionDisposed;
        private IDisposable cacheLease;
        private bool toolHandoffRunning;
        internal Func<MapToolHandoff, bool> ToolHandoff;
        public sealed class MapToolHandoff
        {
            public string Tool { get; set; }
            public string SnapshotId { get; set; }
            public string CreationKey { get; set; }
            public int WorldId { get; set; }
            public int CellX { get; set; }
            public int CellY { get; set; }
            public string Path { get; set; }
            public string Fingerprint { get; set; }
        }
        private async void BeginToolHandoff(object payload)
        {
            if (toolHandoffRunning || ToolHandoff == null) return;
            toolHandoffRunning = true;
            PostHostMessage("toolStatus", new { Message = "Checking the selected save before opening the audit…" });
            try
            {
                var request = serializer.ConvertToType<MapToolHandoff>(payload);
                if (request == null) throw new InvalidOperationException("Missing map selection.");
                if (request.WorldId == 0) request.WorldId = 1;
                var selected = request.WorldId == 1 ? scans :
                    await Task.Run(() => Worlds().Resolve(request.WorldId));
                var snapshot = selected.GetSnapshot(scanOperationId);
                if (snapshot == null || request.WorldId != snapshot.World.Id || request.SnapshotId != snapshot.SnapshotId ||
                    (request.Tool != "cleaner" && request.Tool != "performance") ||
                    (request.WorldId == 1 ?
                        request.CellX < -72 || request.CellX > 71 || request.CellY < -56 || request.CellY > 55 :
                        request.CellX < snapshot.World.Bounds.XMin || request.CellX > snapshot.World.Bounds.XMax ||
                        request.CellY < snapshot.World.Bounds.YMin || request.CellY > snapshot.World.Bounds.YMax) ||
                    String.IsNullOrEmpty(snapshot.DatabaseFingerprint)) throw new InvalidOperationException("The map selection is not verified. Search or reopen the map again.");
                if (snapshot.LegacyMapOnly)
                    throw new InvalidOperationException("External audit tools require a newer save format.");
                if (request.Tool == "cleaner" && selected.GetDiscovery(scanOperationId).FindCreation(request.CreationKey) == null)
                    throw new InvalidOperationException("That creation is no longer in this map snapshot.");
                if (RaidRescue.RaidService.IsGameRunning()) throw new InvalidOperationException("Close Scrap Mechanic before opening an offline audit.");
                string identity = await Task.Run(() => RaidRescue.CreationCleaner.Fingerprint(savePath));
                if (sessionDisposed || IsDisposed) return;
                if (identity != snapshot.DatabaseFingerprint || selected.GetSnapshot(scanOperationId) != snapshot)
                    throw new InvalidOperationException("The save changed since this map was scanned. Reopen the map before opening an audit.");
                request.Path = savePath; request.Fingerprint = identity;
                bool opened = ToolHandoff(request);
                PostHostMessage("toolStatus", new { Message = opened ? "Opening the selected saved object in ScrapLab." : "ScrapLab could not switch tools. Finish its active operation and keep the same save selected." });
            }
            catch (Exception ex) { PostHostMessage("toolStatus", new { Message = ex.Message }); }
            finally { toolHandoffRunning = false; }
        }

        private readonly Panel fallback;
        private readonly Label fallbackText;
        private readonly Button browserButton;
        private readonly string webRoot;
        private readonly string saveName;
        private readonly string savePath;
        private readonly JavaScriptSerializer serializer;
        private readonly WorldMapOperationManager scans;
        private readonly WorldMapLinkManager mapLink;
        private StartupCatalogs catalogs;
        private CancellationTokenSource opening;
        private string scanOperationId;
        private WorldMapLoopbackServer server;
        private string sessionUrl;
        private DateTime lastBrowserLaunchUtc = DateTime.MinValue;
        private bool mapLinkInstallRunning;

        internal WorldMapForm(string root, string selectedSave)
        {
            webRoot = Path.GetFullPath(root ?? String.Empty);
            savePath = String.IsNullOrWhiteSpace(selectedSave)
                ? String.Empty : Path.GetFullPath(selectedSave);
            saveName = String.IsNullOrWhiteSpace(selectedSave)
                ? "NO SAVE SELECTED"
                : Path.GetFileNameWithoutExtension(selectedSave);
            serializer = WorldMapUtilities.CreateSerializer();
            scans = new WorldMapOperationManager();
            mapLink = new WorldMapLinkManager(
                delegate { return scans.GetSnapshot(scanOperationId); });
            Text = "ScrapLab — Interactive World Map";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1280, 800);
            MinimumSize = new Size(760, 540);
            FormBorderStyle = FormBorderStyle.None;
            MinimizeBox = true;
            MaximizeBox = true;
            BackColor = Color.FromArgb(8, 13, 15);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            webView = new WebView2 { Dock = DockStyle.Fill, Visible = false };
            fallback = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(17, 24, 27)
            };
            fallbackText = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(100, 213, 238),
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "STARTING SCRAPLAB WORLD MAP..."
            };
            browserButton = new Button
            {
                Anchor = AnchorStyles.Bottom,
                Size = new Size(220, 42),
                Text = "OPEN IN BROWSER",
                BackColor = Color.FromArgb(30, 63, 70),
                ForeColor = Color.FromArgb(145, 233, 248),
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Visible = false
            };
            browserButton.Click += delegate { OpenBrowser(); };
            fallback.Controls.Add(fallbackText);
            fallback.Controls.Add(browserButton);
            browserButton.BringToFront();
            Controls.Add(webView);
            Controls.Add(fallback);
            Shown += delegate { BeginInitialize(); };
            FormClosed += delegate { DisposeSession(); };
            Resize += delegate
            {
                PositionFallbackButton();
                PostWindowState();
            };
            KeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.KeyCode == Keys.F12 && webView.CoreWebView2 != null)
                {
                    webView.CoreWebView2.OpenDevToolsWindow();
                    args.Handled = true;
                }
            };
            PositionFallbackButton();
        }

        private sealed class StartupCatalogs
        {
            internal TerrainTileCatalog Tiles;
            internal TerrainMaterialCatalog Materials;
            internal TerrainWaterMaterialCatalog Water;
            internal readonly Dictionary<string, string> Routes =
                new Dictionary<string, string>(StringComparer.Ordinal);

            internal static StartupCatalogs Build(TerrainHeaderPass pass, CancellationToken token)
            {
                string root = RaidRescue.GameInstallLocator.Find();
                var tables = new StartupCatalogs();
                token.ThrowIfCancellationRequested();
                Parallel.Invoke(new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 2 },
                    () => tables.Tiles = new TerrainTileCatalog(root, pass, token),
                    () =>
                    {
                        tables.Materials = new TerrainMaterialCatalog(root);
                        token.ThrowIfCancellationRequested();
                        tables.Water = new TerrainWaterMaterialCatalog(root);
                    });
                token.ThrowIfCancellationRequested();
                foreach (var pair in tables.Tiles.PreviewRoutes) tables.Routes.Add(pair.Key, pair.Value);
                foreach (var pair in tables.Materials.TextureRoutes) tables.Routes.Add(pair.Key, pair.Value);
                foreach (var pair in tables.Water.TextureRoutes) tables.Routes.Add(pair.Key, pair.Value);
                foreach (var pair in WorldMapUnitCatalog.Build(root).IconRoutes)
                    if (!tables.Routes.ContainsKey(pair.Key)) tables.Routes.Add(pair.Key, pair.Value);
                foreach (var pair in WorldMapBeaconCatalog.Build(root).IconRoutes)
                    tables.Routes[pair.Key] = pair.Value;
                return tables;
            }
        }

        // Create the controller on the UI thread while the scanner and
        // route table start. Defer navigation until the server is ready.
        // A failed WebView must still leave a usable Open in Browser path.
        private async Task<Exception> StartWebEngine()
        {
            try
            {
                string data = Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "ScrapLab", "WorldMap", "WebView2");
                Directory.CreateDirectory(data);
                CoreWebView2Environment environment = await
                    CoreWebView2Environment.CreateAsync(null, data);
                if (sessionDisposed || IsDisposed) return null;
                await webView.EnsureCoreWebView2Async(environment);
                return null;
            }
            catch (Exception ex) { return ex; }
        }

        private async void BeginInitialize()
        {
            opening = new CancellationTokenSource();
            try
            {
                if (!Directory.Exists(webRoot))
                    throw new DirectoryNotFoundException(
                        "The bundled World Map interface is missing.");
                cacheLease = WorldMapMaintenance.AcquireLease(false);
                var pass = new TerrainHeaderPass();
                WorldMapScanStartResult start = scans.Begin(savePath, pass);
                if (!start.Success)
                    throw new InvalidOperationException(start.Error);
                scanOperationId = start.OperationId;
                var token = opening.Token;
                var routes = Task.Run(() => StartupCatalogs.Build(pass, token), token);
                var engine = StartWebEngine();
                var tables = await routes;
                if (sessionDisposed || IsDisposed) return;
                catalogs = tables;
                server = new WorldMapLoopbackServer(webRoot, HandleApi,
                    tables.Routes, delegate(string route)
                    {
                        if (route.StartsWith("unit-model/",StringComparison.Ordinal) ||
                            route.StartsWith("unit-motion/",StringComparison.Ordinal) ||
                            route.StartsWith("unit-texture/",StringComparison.Ordinal))
                            return characterCatalog == null ? null : characterCatalog.Prepare(route);
                        return scans.ResolveBasemapFile(scanOperationId, route);
                    });
                server.SnapshotSource = () => scans.GetSnapshot(scanOperationId);
                server.WorldSnapshotSource = WorldSnapshot;
                server.BinarySource = Binary;
                sessionUrl = server.Url + "?save=" +
                    Uri.EscapeDataString(saveName);
                Console.WriteLine("World Map local session: " + sessionUrl);
                browserButton.Visible = true;
                var failure = await engine;
                if (sessionDisposed || IsDisposed) return;
                if (failure != null) throw failure;
                ConfigureWebView();
                fallback.Visible = false;
                webView.Visible = true;
            }
            catch (Exception ex)
            {
                if (sessionDisposed || IsDisposed) return;
                Console.Error.WriteLine("World Map startup failed: " + ex);
                FormBorderStyle = FormBorderStyle.Sizable;
                fallback.Visible = true;
                browserButton.Visible = server != null;
                fallbackText.Text =
                    "WORLD MAP COULD NOT START\r\n\r\n" + ex.Message +
                    (server != null ? "\r\n\r\nUse Open in Browser below, or install or repair Microsoft Edge WebView2 Runtime." :
                    "\r\n\r\nCheck the selected save, installed game and complete ScrapLab bundle, then reopen the map.");
            }
            finally
            {
                opening.Dispose();
                opening = null;
            }
        }

        private void ConfigureWebView()
        {
            CoreWebView2 core = webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsWebMessageEnabled = true;
            core.NavigationStarting += OnNavigationStarting;
            core.NewWindowRequested += delegate(
                object sender, CoreWebView2NewWindowRequestedEventArgs args)
            {
                args.Handled = true;
                OpenBrowser();
            };
            core.WebMessageReceived += OnWebMessage;
            webView.Source = new Uri(sessionUrl);
        }

        private void OnNavigationStarting(object sender,
            CoreWebView2NavigationStartingEventArgs args)
        {
            Uri uri;
            if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out uri) ||
                server == null ||
                !String.Equals(uri.Scheme, "http",
                    StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(uri.Host, "127.0.0.1",
                    StringComparison.OrdinalIgnoreCase) ||
                uri.Port != server.Port ||
                !uri.AbsolutePath.StartsWith("/s/" + server.Token + "/",
                    StringComparison.Ordinal))
                args.Cancel = true;
        }

        private void OnWebMessage(object sender,
            CoreWebView2WebMessageReceivedEventArgs args)
        {
            string raw;
            try { raw = args.TryGetWebMessageAsString(); }
            catch { return; }
            try
            {
                MapHostMessage message =
                    serializer.Deserialize<MapHostMessage>(raw);
                if (message == null) return;
                if (sessionDisposed || server == null || !args.Source.StartsWith(server.Url, StringComparison.Ordinal)) return;
                if (message.Type == "cancelScan") { scans.Cancel(scanOperationId); return; }
                if (message.Type == "openTool") { BeginToolHandoff(message.Payload); return; }
                if (String.Equals(message.Type, "openBrowser",
                    StringComparison.Ordinal))
                    OpenBrowser();
                else if (String.Equals(message.Type, "closeMap",
                    StringComparison.Ordinal))
                    Close();
                else if (String.Equals(message.Type, "windowDrag",
                    StringComparison.Ordinal))
                    BeginWindowDrag();
                else if (String.Equals(message.Type, "windowMinimize",
                    StringComparison.Ordinal))
                    WindowState = FormWindowState.Minimized;
                else if (String.Equals(message.Type, "windowToggleMaximize",
                    StringComparison.Ordinal))
                    ToggleMaximized();
                else if (String.Equals(message.Type, "ready",
                    StringComparison.Ordinal))
                {
                    Text = "ScrapLab — Interactive World Map · Ready";
                    PostWindowState();
                }
                else if (String.Equals(message.Type, "error",
                    StringComparison.Ordinal))
                    Text = "ScrapLab — Interactive World Map · Renderer Error";
                else if (String.Equals(message.Type, "mapLinkInstall",
                    StringComparison.Ordinal))
                    BeginMapLinkInstall();
            }
            catch
            {
                // Unknown or malformed web messages never gain host authority.
            }
        }

        private async void BeginMapLinkInstall()
        {
            if (mapLinkInstallRunning) return;
            mapLinkInstallRunning = true;
            PostHostMessage("mapLinkBusy", new
            {
                State = "APPLYING MAP LINK UPDATE",
                Message = "Windows may request administrator approval."
            });
            WorldMapLinkStatus status;
            try
            {
                status = await Task.Run(() => mapLink.Install(true));
            }
            catch (Exception ex)
            {
                status = new WorldMapLinkStatus
                {
                    Success = false,
                    State = "INSTALL FAILED",
                    Error = ex.Message
                };
            }
            finally { mapLinkInstallRunning = false; }
            PostHostMessage("mapLinkStatus", status);
        }

        private void PostHostMessage(string type, object payload)
        {
            if (IsDisposed || webView.CoreWebView2 == null) return;
            try
            {
                webView.CoreWebView2.PostWebMessageAsString(
                    serializer.Serialize(new { type = type, payload = payload }));
            }
            catch { }
        }

        private void BeginWindowDrag()
        {
            try
            {
                ReleaseCapture();
                SendMessage(Handle, WmNcLButtonDown,
                    new IntPtr(HtCaption), IntPtr.Zero);
            }
            catch { }
        }

        private void ToggleMaximized()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
            }
            else
            {
                MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
                WindowState = FormWindowState.Maximized;
            }
            PostWindowState();
        }

        private void PostWindowState()
        {
            PostHostMessage("windowState", new
            {
                Maximized = WindowState == FormWindowState.Maximized
            });
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmGetMinMaxInfo)
            {
                ApplyWorkingAreaBounds(message.LParam);
                message.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
            if (message.Msg != WmNcHitTest ||
                message.Result.ToInt32() != HtClient ||
                WindowState != FormWindowState.Normal)
                return;
            Point point = PointToClient(Cursor.Position);
            bool left = point.X <= ResizeGrip;
            bool right = point.X >= ClientSize.Width - ResizeGrip;
            bool top = point.Y <= ResizeGrip;
            bool bottom = point.Y >= ClientSize.Height - ResizeGrip;
            if (left && top) message.Result = new IntPtr(HtTopLeft);
            else if (right && top) message.Result = new IntPtr(HtTopRight);
            else if (left && bottom) message.Result = new IntPtr(HtBottomLeft);
            else if (right && bottom) message.Result = new IntPtr(HtBottomRight);
            else if (left) message.Result = new IntPtr(HtLeft);
            else if (right) message.Result = new IntPtr(HtRight);
            else if (top) message.Result = new IntPtr(HtTop);
            else if (bottom) message.Result = new IntPtr(HtBottom);
        }

        private void ApplyWorkingAreaBounds(IntPtr data)
        {
            if (data == IntPtr.Zero) return;
            Screen screen = Screen.FromHandle(Handle);
            Rectangle monitor = screen.Bounds;
            Rectangle working = screen.WorkingArea;
            MinMaxInfo info = (MinMaxInfo)Marshal.PtrToStructure(
                data, typeof(MinMaxInfo));
            info.MaxPosition.X = working.Left - monitor.Left;
            info.MaxPosition.Y = working.Top - monitor.Top;
            info.MaxSize.X = working.Width;
            info.MaxSize.Y = working.Height;
            info.MaxTrackSize.X = working.Width;
            info.MaxTrackSize.Y = working.Height;
            info.MinTrackSize.X = MinimumSize.Width;
            info.MinTrackSize.Y = MinimumSize.Height;
            Marshal.StructureToPtr(info, data, false);
        }

        private void OpenBrowser()
        {
            if (String.IsNullOrWhiteSpace(sessionUrl)) return;
            DateTime now = DateTime.UtcNow;
            if ((now - lastBrowserLaunchUtc).TotalMilliseconds < 3000)
                return;
            lastBrowserLaunchUtc = now;
            try
            {
                Process process = Process.Start(
                    new ProcessStartInfo(sessionUrl)
                    {
                        UseShellExecute = true
                    });
                if (process == null)
                    throw new InvalidOperationException(
                        "Windows did not accept the browser request.");
            }
            catch
            {
                try
                {
                    Process.Start(new ProcessStartInfo(
                        "explorer.exe", sessionUrl)
                    {
                        UseShellExecute = false
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        "Windows could not open the local map page.\r\n\r\n" +
                        sessionUrl + "\r\n\r\n" + ex.Message,
                        "Open World Map in browser",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void PositionFallbackButton()
        {
            browserButton.Left = Math.Max(0,
                (fallback.ClientSize.Width - browserButton.Width) / 2);
            browserButton.Top = Math.Max(0,
                fallback.ClientSize.Height - 76);
        }

        private void DisposeSession()
        {
            if (sessionDisposed) return;
            sessionDisposed = true;
            if (opening != null) opening.Cancel();
            if (worldSession != null) worldSession.Dispose();
            if (characterCatalog != null) characterCatalog.Dispose();
            if (server != null)
            {
                server.Dispose();
                server = null;
            }
            scans.Dispose();
            if (cacheLease != null) { cacheLease.Dispose(); cacheLease = null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeSession();
            base.Dispose(disposing);
        }

        private WorldMapEffectCatalog effectCatalog;
        private WorldMapScanData libraryOwner;
        private const int ManifestCacheCharacters = 2 * 1024 * 1024;
        private readonly object effectSync = new object();
        private WorldMapCharacterCatalog characterCatalog;
        private readonly object characterSync = new object();
        private readonly object worldSync = new object();
        private volatile OfflineWorldSession worldSession;

        private OfflineWorldSession Worlds()
        {
            var session = worldSession;
            if (session != null) return session;
            lock (worldSync)
            {
                if (sessionDisposed) throw new ObjectDisposedException("World Map");
                if (worldSession != null) return worldSession;
                session = new OfflineWorldSession(scans, scanOperationId);
                worldSession = session;
                if (sessionDisposed) { session.Dispose(); throw new ObjectDisposedException("World Map"); }
                return session;
            }
        }

        private MapBaseSnapshot WorldSnapshot(string route)
        {
            var view = Worlds().Parse(ref route);
            return route == "snapshot" ? view.GetSnapshot(scanOperationId) : null;
        }

        private MapWorldAssetChunkPage PlacementPage(WorldMapOperationManager view, string rawQuery)
        {
            Dictionary<string, string> query = ParseQuery(rawQuery);
            HashSet<string> families = new HashSet<string>(
                (Value(query, "families") ?? String.Empty).Split(
                    new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);
            return view.GetWorldAssetChunkPage(
                scanOperationId,
                Number(query, "x", Double.NaN),
                Number(query, "y", Double.NaN),
                Value(query, "detail") ?? "region",
                families,
                (int)Math.Max(0, Math.Min(100000,
                    Number(query, "page", 0))));
        }

        private Tuple<long, Action<Stream>> Binary(string route, string rawQuery)
        {
            var view = route.StartsWith("world/", StringComparison.Ordinal) ? Worlds().Parse(ref route) : scans;
            if (route == "world-assets/chunk.bin")
                return WorldPlacementPage.Encode(PlacementPage(view, rawQuery));
            var data = view.VerifiedData(scanOperationId);
            if (data == null) return null;
            if (route == "color-cubes.bin" && data.Snapshot.World.Id == 1)
            {
                var pixels = Worlds().Colors;
                return Tuple.Create((long)pixels.Length, new Action<Stream>(s => s.Write(pixels, 0, pixels.Length)));
            }
            if (route == "voxel-layer.bin" && data.Voxels != null && data.Voxels.Count > 0)
            {
                var session = Worlds();
                var pixels = session.Materials.Get(session.Registry.Worlds[data.Snapshot.World.Id],
                    (int)Number(ParseQuery(rawQuery), "layer", -1));
                return Tuple.Create((long)pixels.Length, new Action<Stream>(s => s.Write(pixels, 0, pixels.Length)));
            }
            if (route == "voxels.bin" && data.Voxels != null)
                return Tuple.Create((long)data.Voxels.ByteLength, new Action<Stream>(data.Voxels.Write));
            return null;
        }

        private string HandleApi(string route, string rawQuery)
        {
            if (route == "worlds") return WorldMapUtilities.Serialize(Worlds().Describe());
            var view = scans;
            if (route.StartsWith("world/", StringComparison.Ordinal))
            {
                view = Worlds().Parse(ref route);
                if (route == "voxel-materials")
                {
                    var session = Worlds();
                    var data = view.VerifiedData(scanOperationId);
                    if (data == null || data.Voxels == null || data.Voxels.Count == 0) return null;
                    return WorldMapUtilities.Serialize(session.Materials.Describe(session.Registry.Worlds[data.Snapshot.World.Id]));
                }
                if (route == "open")
                    return WorldMapUtilities.Serialize(OfflineWorldSession.DescribeScene(view.VerifiedData(scanOperationId)));
                if (route.StartsWith("map-link/", StringComparison.Ordinal)) return null;
            }
            if (route == "unit-models/manifest")
            {
                lock (characterSync)
                {
                    var snapshot = view.GetSnapshot(scanOperationId);
                    if (snapshot == null || snapshot.Layers == null || !view.GetStatus(scanOperationId, false).AssetIndexReady)
                        return WorldMapUtilities.Serialize(new { Success = false, Error = "The saved unit catalog is not ready." });
                    if (characterCatalog == null)
                    {
                        var next = new WorldMapCharacterCatalog(RaidRescue.GameInstallLocator.Find(), Worlds().UnitUuids);
                        if (sessionDisposed) { next.Dispose(); return null; }
                        characterCatalog = next;
                        if (server != null) server.AddSessionExternalFiles(characterCatalog.Routes);
                    }
                    return WorldMapUtilities.Serialize(characterCatalog.Describe());
                }
            }
            if (String.Equals(route, "map-link/status", StringComparison.Ordinal))
                return WorldMapUtilities.Serialize(mapLink.GetStatus(true));
            if (String.Equals(route, "status", StringComparison.Ordinal))
            {
                var status = view.GetStatus(scanOperationId, false);
                if (status.Success && status.AssetIndexReady)
                    status.ReturnDetail = ReturnDetailAllowance();
                return WorldMapUtilities.Serialize(status);
            }
            if (String.Equals(route, "snapshot", StringComparison.Ordinal))
            {
                MapBaseSnapshot snapshot = view.GetSnapshot(scanOperationId);
                if (snapshot == null)
                    return WorldMapUtilities.Serialize(new
                    {
                        Success = false,
                        Error = "The normalized map snapshot is not ready."
                    });
                return WorldMapSnapshotJson.SerializeSnapshot(snapshot);
            }
            if (String.Equals(route, "terrain/catalog", StringComparison.Ordinal))
            {
                MapBaseSnapshot snapshot = view.GetSnapshot(scanOperationId);
                return WorldMapUtilities.Serialize(catalogs.Tiles.Describe(
                    snapshot == null ? null : snapshot.TerrainCells));
            }
            if (String.Equals(route, "terrain/materials", StringComparison.Ordinal))
                return WorldMapUtilities.Serialize(catalogs.Materials.Describe());
            if (String.Equals(route, "terrain/water-materials",
                StringComparison.Ordinal))
                return WorldMapUtilities.Serialize(
                    catalogs.Water.Describe());
            if (route == "particles/manifest" || route == "particles/cell")
            {
                lock (effectSync)
                {
                    var effects = view.GetEffects(scanOperationId);
                    if (route == "particles/cell")
                    {
                        var query = ParseQuery(rawQuery);
                        return WorldMapUtilities.Serialize(effects.Page(Value(query, "generation"),
                            Value(query, "cell") ?? "", (int)Math.Max(0, Math.Min(1024, Number(query, "page", 0)))));
                    }
                    var data = view == scans ? null : view.VerifiedData(scanOperationId);
                    if (data != null && data.EffectsJson != null) return data.EffectsJson;
                    var owner = scans.VerifiedData(scanOperationId);
                    if (owner != libraryOwner || effectCatalog == null)
                    {
                        effectCatalog = new WorldMapEffectCatalog(RaidRescue.GameInstallLocator.Find());
                        libraryOwner = owner;
                    }
                    var compiler = effectCatalog.ForScene();
                    var json = WorldMapUtilities.Serialize(compiler.Describe(effects));
                    if (server != null) server.AddSessionExternalFiles(compiler.Routes);
                    if (data != null && server != null && json.Length <= ManifestCacheCharacters)
                        data.EffectsJson = json;
                    return json;
                }
            }
            if (String.Equals(route, "world-assets/manifest", StringComparison.Ordinal))
            {
                var data = view == scans ? null : view.VerifiedData(scanOperationId);
                if (data != null && data.AssetsJson != null) return data.AssetsJson;
                List<string> used;
                WorldAssetCatalog worldAssets = view.GetWorldAssetCatalog(
                    scanOperationId, out used);
                if (worldAssets == null)
                    return WorldMapUtilities.Serialize(new { Success = false,
                        Error = "The installed world-asset scene is not ready." });
                if (server != null)
                    server.AddSessionExternalFiles(
                        worldAssets.ResourceRoutesFor(used));
                var json = WorldMapUtilities.Serialize(worldAssets.Describe(used));
                if (data != null && server != null && json.Length <= ManifestCacheCharacters)
                    data.AssetsJson = json;
                return json;
            }
            if (String.Equals(route, "world-assets/chunk-manifest",
                StringComparison.Ordinal))
                return WorldMapUtilities.Serialize(
                    view.GetWorldAssetChunkManifest(scanOperationId));
            if (String.Equals(route, "world-assets/selection", StringComparison.Ordinal))
            {
                Dictionary<string, string> query = ParseQuery(rawQuery);
                return WorldMapUtilities.Serialize(view.GetWorldAssetSelection(
                    scanOperationId, Value(query, "id"),
                    Number(query, "cellX", Double.NaN),
                    Number(query, "cellY", Double.NaN)));
            }
            if (String.Equals(route, "world-assets/chunk",
                StringComparison.Ordinal))
            {
                return WorldMapSnapshotJson.SerializeChunk(PlacementPage(view, rawQuery));
            }
            if (String.Equals(route, "world-assets/viewport", StringComparison.Ordinal))
            {
                Dictionary<string, string> query = ParseQuery(rawQuery);
                double minX = Number(query, "minX", WorldMapCoordinates.WorldMinX);
                double maxX = Number(query, "maxX", WorldMapCoordinates.WorldMaxXExclusive);
                double minY = Number(query, "minY", WorldMapCoordinates.WorldMinY);
                double maxY = Number(query, "maxY", WorldMapCoordinates.WorldMaxYExclusive);
                double focusMinX = Number(query, "focusMinX", Double.NaN);
                double focusMaxX = Number(query, "focusMaxX", Double.NaN);
                double focusMinY = Number(query, "focusMinY", Double.NaN);
                double focusMaxY = Number(query, "focusMaxY", Double.NaN);
                HashSet<string> families = new HashSet<string>(
                    (Value(query, "families") ?? String.Empty).Split(
                        new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                    StringComparer.OrdinalIgnoreCase);
                int maximum = (int)Math.Max(1, Math.Min(75000,
                    Number(query, "maximum", 12000)));
                return WorldMapUtilities.Serialize(view.QueryWorldAssets(
                    scanOperationId, Math.Min(minX, maxX), Math.Max(minX, maxX),
                    Math.Min(minY, maxY), Math.Max(minY, maxY), families,
                    Value(query, "detail") ?? "region", maximum,
                    focusMinX, focusMaxX, focusMinY, focusMaxY));
            }
            if (route == "discovery/search" || route == "discovery/inspect")
            {
                var query = ParseQuery(rawQuery);
                var index = view.GetDiscovery(scanOperationId);
                if (index == null) return WorldMapUtilities.Serialize(new { Success = false, Error = "Search is available when saved-object verification finishes." });
                return WorldMapUtilities.Serialize(route == "discovery/search"
                    ? index.Search(Value(query, "q"), Value(query, "scope"), Number(query, "x", 0), Number(query, "y", 0),
                        (int)Math.Max(0, Math.Min(10000, Number(query, "offset", 0))))
                    : index.Inspect(Value(query, "id")));
            }
            if (String.Equals(route, "detail", StringComparison.Ordinal))
            {
                Dictionary<string, string> query = ParseQuery(rawQuery);
                string id;
                query.TryGetValue("id", out id);
                MapEntityDetail detail = view.GetDetail(scanOperationId, id);
                if (detail == null)
                    return WorldMapUtilities.Serialize(new
                    {
                        Success = false,
                        Error = "The selected map detail was not found."
                    });
                return WorldMapUtilities.Serialize(detail);
            }
            if (String.Equals(route, "viewport", StringComparison.Ordinal))
            {
                Dictionary<string, string> query = ParseQuery(rawQuery);
                double minX = Number(query, "minX", WorldMapCoordinates.WorldMinX);
                double maxX = Number(query, "maxX", WorldMapCoordinates.WorldMaxXExclusive);
                double minY = Number(query, "minY", WorldMapCoordinates.WorldMinY);
                double maxY = Number(query, "maxY", WorldMapCoordinates.WorldMaxYExclusive);
                HashSet<string> layers = new HashSet<string>(
                    (Value(query, "layers") ?? String.Empty)
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                    StringComparer.OrdinalIgnoreCase);
                List<MapEntity> entities = view.QueryViewport(scanOperationId,
                    Math.Min(minX, maxX), Math.Max(minX, maxX),
                    Math.Min(minY, maxY), Math.Max(minY, maxY), layers, 50000);
                return WorldMapUtilities.Serialize(new
                {
                    Success = true,
                    Count = entities.Count,
                    Entities = entities
                });
            }
            return null;
        }

        private static Dictionary<string, string> ParseQuery(string raw)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string field in (raw ?? String.Empty).Split('&'))
            {
                if (String.IsNullOrEmpty(field)) continue;
                int equals = field.IndexOf('=');
                string key = equals >= 0 ? field.Substring(0, equals) : field;
                string value = equals >= 0 ? field.Substring(equals + 1) : String.Empty;
                try
                {
                    key = Uri.UnescapeDataString(key.Replace('+', ' '));
                    value = Uri.UnescapeDataString(value.Replace('+', ' '));
                }
                catch { continue; }
                if (key.Length <= 64 && value.Length <= 4096)
                    result[key] = value;
            }
            return result;
        }

        private static string Value(IDictionary<string, string> values,
            string key)
        {
            string value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        private static double Number(IDictionary<string, string> values,
            string key, double fallback)
        {
            double value;
            string text = Value(values, key);
            return Double.TryParse(text, NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) &&
                WorldMapUtilities.IsFinite(value) ? value : fallback;
        }

        private sealed class MapHostMessage
        {
            public string Type { get; set; }
            public object Payload { get; set; }
        }
    }
}
