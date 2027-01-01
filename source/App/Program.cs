using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using ScrapLab.WorldMap;

namespace RaidRescue
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try { if (!AppUpdateService.CheckInstallationAtStartup()) return; }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message + "\r\n\r\nKeep the entire release folder together. If an update was interrupted, run ScrapLab.Updater.exe first.",
                    "ScrapLab installation needs attention", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            RunApplication(args);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RunApplication(string[] args)
        {
            try { ProductPaths.EnsureLegacyDataMigrated(); }
            catch { }
            AppUpdateService.ScheduleCleanup();
            ConfigureBrowserMode();
            GameFonts.TryLoad();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string initialPath = null;
            if (args != null && args.Length > 0)
            {
                try
                {
                    if (File.Exists(args[0]))
                        initialPath = Path.GetFullPath(args[0]);
                }
                catch { }
            }
            Application.Run(new MainForm(initialPath));
        }

        private static void ConfigureBrowserMode()
        {
            try
            {
                string executable = Path.GetFileName(Assembly.GetExecutingAssembly().Location);
                SetBrowserFeature(
                    executable,
                    "FEATURE_BROWSER_EMULATION",
                    11001);
                SetBrowserFeature(
                    executable,
                    "FEATURE_GPU_RENDERING",
                    1);
            }
            catch
            {
                // The interface still works with the default browser mode.
            }
        }

        private static void SetBrowserFeature(
            string executable, string feature, int value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Internet Explorer\Main\FeatureControl\" +
                feature))
            {
                if (key != null)
                    key.SetValue(executable, value, RegistryValueKind.DWord);
            }
        }
    }

    internal static class GameFonts
    {
        private const uint PrivateFont = 0x10;

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceEx(
            string fileName, uint flags, IntPtr reserved);

        public static void TryLoad()
        {
            try
            {
                string install = FindInstall();
                if (String.IsNullOrEmpty(install))
                    return;
                string fonts = Path.Combine(install, "Data", "Gui", "Fonts");
                Load(Path.Combine(fonts, "Shentox_Medium.otf"));
                Load(Path.Combine(fonts, "Shentox_SemiBold.otf"));
                Load(Path.Combine(fonts, "Inter_Medium.otf"));
            }
            catch
            {
                // System font fallbacks keep the interface fully usable.
            }
        }

        private static void Load(string path)
        {
            if (File.Exists(path))
                AddFontResourceEx(path, PrivateFont, IntPtr.Zero);
        }

        private static string FindInstall()
        {
            List<string> candidates = new List<string>();
            AddRegistryInstall(candidates, RegistryView.Registry32);
            AddRegistryInstall(candidates, RegistryView.Registry64);

            string programFilesX86 = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFilesX86);
            string programFiles = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFiles);
            candidates.Add(Path.Combine(
                programFilesX86, "Steam", "steamapps", "common", "Scrap Mechanic"));
            candidates.Add(Path.Combine(
                programFiles, "Steam", "steamapps", "common", "Scrap Mechanic"));

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady)
                    continue;
                candidates.Add(Path.Combine(
                    drive.RootDirectory.FullName,
                    "SteamLibrary", "steamapps", "common", "Scrap Mechanic"));
                candidates.Add(Path.Combine(
                    drive.RootDirectory.FullName,
                    "Steam", "steamapps", "common", "Scrap Mechanic"));
            }

            foreach (string candidate in candidates)
            {
                if (!String.IsNullOrEmpty(candidate) &&
                    File.Exists(Path.Combine(
                        candidate, "Data", "Gui", "Fonts", "Shentox_SemiBold.otf")))
                    return candidate;
            }
            return null;
        }

        private static void AddRegistryInstall(
            List<string> candidates, RegistryView view)
        {
            try
            {
                using (RegistryKey machine = RegistryKey.OpenBaseKey(
                    RegistryHive.LocalMachine, view))
                using (RegistryKey app = machine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 387990"))
                {
                    if (app == null)
                        return;
                    string location = app.GetValue("InstallLocation") as string;
                    if (!String.IsNullOrEmpty(location))
                        candidates.Add(location);
                }
            }
            catch { }
        }
    }

    internal static class TutorialPreferences
    {
        private const string CompletedValue = "TutorialVersion=1";
        private static readonly object Sync = new object();

        public static bool ShouldOfferTutorial()
        {
            lock (Sync)
            {
                try
                {
                    string path = GetSettingsPath();
                    if (!File.Exists(path))
                        return true;
                    return !String.Equals(
                        File.ReadAllText(path).Trim(),
                        CompletedValue,
                        StringComparison.Ordinal);
                }
                catch
                {
                    // If the preference cannot be read, offering help is safer
                    // than silently hiding onboarding from a new user.
                    return true;
                }
            }
        }

        public static void CompleteTutorialPrompt()
        {
            WriteValue(CompletedValue);
        }

        public static void ResetTutorialPrompt()
        {
            WriteValue("TutorialVersion=0");
        }

        private static void WriteValue(string value)
        {
            lock (Sync)
            {
                try
                {
                    string path = GetSettingsPath();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, value);
                }
                catch
                {
                    // The UI remains usable even if Windows blocks preferences.
                }
            }
        }

        private static string GetSettingsPath()
        {
            return ProductPaths.LocalDataPath("preferences.ini");
        }
    }

    internal static class SecretModPreferences
    {
        private const string EnabledValue = "Enabled=1";
        private static readonly object Sync = new object();

        public static bool GetEnabled()
        {
            lock (Sync)
            {
                try
                {
                    string path = GetSettingsPath();
                    return File.Exists(path) &&
                        String.Equals(
                            File.ReadAllText(path).Trim(),
                            EnabledValue,
                            StringComparison.Ordinal);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void SetEnabled(bool enabled)
        {
            lock (Sync)
            {
                try
                {
                    string path = GetSettingsPath();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, enabled ? EnabledValue : "Enabled=0");
                }
                catch
                {
                    // Experimental controls safely default to off if preferences
                    // cannot be written.
                }
            }
        }

        private static string GetSettingsPath()
        {
            return ProductPaths.LocalDataPath("secret-mods.ini");
        }
    }

    internal sealed class MainForm : Form
    {
        private const int WsMaximizeBox = 0x00010000;
        private const int WsThickFrame = 0x00040000;
        private readonly WebBrowser browser;
        private readonly PerformanceScanOperationManager
            performanceScans;
        private readonly CreationOperationManager creationOperations;
        private WorldMapForm worldMapForm;
        private int updateCheckActive;
        private int updateInstallActive;
        private int gamePatchOperationActive;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.Style &= ~WsMaximizeBox;
                parameters.Style &= ~WsThickFrame;
                return parameters;
            }
        }

        public MainForm(string initialPath)
        {
            Text = "ScrapLab - Survival World Toolkit";
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1080, 760);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(9, 14, 28);
            performanceScans =
                new PerformanceScanOperationManager();
            creationOperations = new CreationOperationManager();
            try
            {
                Icon = Icon.ExtractAssociatedIcon(
                    Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                // The embedded executable icon remains available to Windows.
            }

            browser = new WebBrowser
            {
                Dock = DockStyle.Fill,
                AllowWebBrowserDrop = false,
                IsWebBrowserContextMenuEnabled = false,
                WebBrowserShortcutsEnabled = true,
                ScriptErrorsSuppressed = true,
                ObjectForScripting = new BrowserBridge(this)
            };
            Controls.Add(browser);
            if (!String.IsNullOrEmpty(initialPath))
            {
                browser.DocumentCompleted += delegate
                {
                    try
                    {
                        browser.Document.InvokeScript("loadPath", new object[] { initialPath });
                    }
                    catch { }
                };
            }
            browser.DocumentText = UiHtml.Content;
        }

        protected override bool ProcessCmdKey(
            ref Message message, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.F12 &&
                (keyData & Keys.Modifiers) == Keys.None)
            {
                OpenBrowserDeveloperTools();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        private void OpenBrowserDeveloperTools()
        {
            string chooser = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "F12",
                "IEChooser.exe");
            try
            {
                if (!File.Exists(chooser))
                    throw new FileNotFoundException();
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = chooser,
                        UseShellExecute = true
                    });
                ShowDeveloperToolsStatus(
                    "DEVELOPER TOOLS OPENED",
                    "Select the ScrapLab target in IEChooser to inspect " +
                    "the live HTML, CSS, console, and performance data.",
                    "good");
            }
            catch
            {
                ShowDeveloperToolsStatus(
                    "DEVELOPER TOOLS UNAVAILABLE",
                    "Windows IEChooser could not be opened on this system.",
                    "bad");
            }
        }

        private void ShowDeveloperToolsStatus(
            string title, string message, string kind)
        {
            try
            {
                if (browser.Document != null)
                {
                    browser.Document.InvokeScript(
                        "showUpdateToast",
                        new object[] { title, message, kind, 7000 });
                }
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                try
                {
                    object blocked = browser.Document == null
                        ? null
                        : browser.Document.InvokeScript(
                            "blockWindowCloseForStackSizeOptions");
                    if (blocked is bool && (bool)blocked)
                    {
                        e.Cancel = true;
                        return;
                    }
                }
                catch { }
            }
            if (e.CloseReason == CloseReason.UserClosing &&
                (Interlocked.CompareExchange(
                    ref updateInstallActive, 0, 0) != 0 ||
                 Interlocked.CompareExchange(
                    ref gamePatchOperationActive, 0, 0) != 0))
            {
                e.Cancel = true;
                return;
            }
            performanceScans.Dispose();
            creationOperations.Dispose();
            if (worldMapForm != null && !worldMapForm.IsDisposed)
                worldMapForm.Close();
            base.OnFormClosing(e);
        }

        internal bool OpenWorldMap(string selectedSave)
        {
            try
            {
                if (worldMapForm != null && !worldMapForm.IsDisposed)
                {
                    if (worldMapForm.WindowState == FormWindowState.Minimized)
                        worldMapForm.WindowState = FormWindowState.Normal;
                    worldMapForm.Show();
                    worldMapForm.Activate();
                    return true;
                }
                string webRoot = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "WorldMap", "Web");
                worldMapForm = new WorldMapForm(webRoot, selectedSave);
                worldMapForm.ToolHandoff = delegate(WorldMapForm.MapToolHandoff request)
                {
                    if (browser.Document == null) return false;
                    object accepted = browser.Document.InvokeScript("openMapTool", new object[] { WorldMapUtilities.Serialize(request) });
                    bool result = accepted is bool && (bool)accepted;
                    // Owned windows otherwise stay above their owner and conceal
                    // the destination. The map button restores this same session.
                    if (result) { worldMapForm.Hide(); Show(); Activate(); }
                    return result;
                };
                worldMapForm.FormClosed += delegate { worldMapForm = null; };
                worldMapForm.Show(this);
                return true;
            }
            catch
            {
                if (worldMapForm != null)
                {
                    try { worldMapForm.Dispose(); }
                    catch { }
                    worldMapForm = null;
                }
                return false;
            }
        }

        internal PerformanceScanStartResult BeginPerformanceScan(
            string path)
        {
            return performanceScans.Begin(path);
        }

        internal PerformanceScanOperationStatus
            GetPerformanceScanStatus(string operationId)
        {
            return performanceScans.GetStatus(operationId);
        }

        internal bool CancelPerformanceScan(string operationId)
        {
            return performanceScans.Cancel(operationId);
        }

        internal CreationScanStartResult BeginCreationScan(string path)
        {
            return creationOperations.BeginScan(path);
        }

        internal CreationScanOperationStatus GetCreationScanStatus(
            string operationId)
        {
            return creationOperations.GetScanStatus(operationId);
        }

        internal bool CancelCreationScan(string operationId)
        {
            return creationOperations.CancelScan(operationId);
        }

        internal CreationPageResult GetCreationPage(
            string operationId, string queryJson, int offset, int limit)
        {
            return creationOperations.GetPage(
                operationId, queryJson, offset, limit);
        }

        internal CreationInfo GetCreationDetail(
            string operationId, string creationKey)
        {
            return creationOperations.GetDetail(operationId, creationKey);
        }

        internal CreationCleanupPreview BuildCreationCleanupPreview(
            string operationId, string requestJson)
        {
            return creationOperations.BuildPreview(operationId, requestJson);
        }

        internal CreationCleanupStartResult BeginCreationCleanup(
            string previewToken, string acknowledgementJson)
        {
            return creationOperations.BeginCleanup(
                previewToken, acknowledgementJson);
        }

        internal CreationCleanupOperationStatus GetCreationCleanupStatus(
            string operationId)
        {
            return creationOperations.GetCleanupStatus(operationId);
        }

        internal PerformanceCellPage GetPerformanceWorldCells(
            string operationId,
            int worldId,
            int offset,
            int limit)
        {
            return performanceScans.GetWorldCells(
                operationId, worldId, offset, limit);
        }

        internal PerformanceCellSummary GetPerformanceMapCell(string operationId, int worldId, int x, int y)
        { return performanceScans.GetMapCell(operationId, worldId, x, y); }

        internal PerformanceReportExportResult ExportPerformanceReport(
            string operationId)
        {
            PerformanceReportExportPayload payload =
                performanceScans.CreateExport(
                    operationId,
                    AppUpdateService.CurrentVersion,
                    DateTime.UtcNow);
            if (!payload.Success)
            {
                return new PerformanceReportExportResult
                {
                    Error = payload.Error ??
                        "The performance report is not available.",
                    FileName = String.Empty
                };
            }

            using (SaveFileDialog dialog = new SaveFileDialog
            {
                AddExtension = true,
                AutoUpgradeEnabled = true,
                CheckPathExists = true,
                DefaultExt = "json",
                FileName = payload.SuggestedFileName,
                Filter = "JSON report (*.json)|*.json",
                FilterIndex = 1,
                OverwritePrompt = true,
                RestoreDirectory = true,
                Title = "Export Performance Report",
                ValidateNames = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return new PerformanceReportExportResult
                    {
                        Cancelled = true,
                        Error = String.Empty,
                        FileName = String.Empty
                    };
                }
                try
                {
                    File.WriteAllText(
                        dialog.FileName,
                        payload.Json,
                        new UTF8Encoding(false));
                    return new PerformanceReportExportResult
                    {
                        Success = true,
                        Error = String.Empty,
                        FileName = Path.GetFileName(dialog.FileName)
                    };
                }
                catch
                {
                    return new PerformanceReportExportResult
                    {
                        Error = "Windows could not save the report in " +
                            "that location. Choose another folder and " +
                            "try again.",
                        FileName = String.Empty
                    };
                }
            }
        }

        internal bool BeginUpdateCheck(bool manual)
        {
            if (Interlocked.CompareExchange(
                ref updateCheckActive, 1, 0) != 0)
                return false;

            ThreadPool.QueueUserWorkItem(delegate
            {
                AppUpdateResult result = AppUpdateService.CheckForUpdates();
                NotifyUpdateScript(
                    "receiveUpdateCheck", result, manual,
                    delegate
                    {
                        Interlocked.Exchange(ref updateCheckActive, 0);
                    });
            });
            return true;
        }

        internal bool BeginUpdateInstall(
            string latestVersion)
        {
            if (Interlocked.CompareExchange(
                ref updateInstallActive, 1, 0) != 0)
                return false;

            ThreadPool.QueueUserWorkItem(delegate
            {
                AppUpdateResult result =
                    AppUpdateService.PrepareAndLaunchUpdate(
                        latestVersion);
                NotifyUpdateScript(
                    "receiveUpdateInstall", result, false,
                    delegate
                    {
                        Interlocked.Exchange(ref updateInstallActive, 0);
                    });
            });
            return true;
        }

        internal bool BeginGamePatchOperation(
            string action, bool enabled, string mode,
            string requestId)
        {
            mode = mode ?? String.Empty;
            if (!PatchHelperProtocol.IsKnownAction(action) ||
                !PatchHelperProtocol.IsValidMode(action, mode) ||
                !IsValidPatchRequestId(requestId))
                return false;
            if (Interlocked.CompareExchange(
                ref gamePatchOperationActive, 1, 0) != 0)
                return false;

            ThreadPool.QueueUserWorkItem(delegate
            {
                GamePatchResult result = PatchHelperClient.Execute(
                    action, enabled, mode);
                NotifyGamePatchScript(result, requestId);
            });
            return true;
        }

        private static bool IsValidPatchRequestId(string value)
        {
            if (String.IsNullOrEmpty(value) || value.Length > 32)
                return false;
            foreach (char character in value)
            {
                if (character < '0' || character > '9')
                    return false;
            }
            return true;
        }

        private void NotifyGamePatchScript(
            GamePatchResult result, string requestId)
        {
            string json;
            try
            {
                json = new JavaScriptSerializer
                {
                    MaxJsonLength = Int32.MaxValue
                }.Serialize(result);
            }
            catch (Exception exception)
            {
                json = "{\"Success\":false,\"Error\":\"" +
                    EscapeJson(exception.Message) + "\"}";
            }

            try
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    Interlocked.Exchange(
                        ref gamePatchOperationActive, 0);
                    return;
                }
                BeginInvoke((MethodInvoker)delegate
                {
                    try
                    {
                        // Release the native gate before JavaScript receives
                        // the result so a verified dependency sequence may
                        // immediately start its next operation.
                        Interlocked.Exchange(
                            ref gamePatchOperationActive, 0);
                        if (browser.Document != null)
                            browser.Document.InvokeScript(
                                "receiveGamePatchOperation",
                                new object[] { json, requestId });
                    }
                    catch { }
                    finally
                    {
                        Interlocked.Exchange(
                            ref gamePatchOperationActive, 0);
                    }
                });
            }
            catch
            {
                Interlocked.Exchange(ref gamePatchOperationActive, 0);
            }
        }

        private void NotifyUpdateScript(
            string functionName, object result, bool manual,
            MethodInvoker completed)
        {
            string json;
            try
            {
                json = new JavaScriptSerializer
                {
                    MaxJsonLength = Int32.MaxValue
                }.Serialize(result);
            }
            catch (Exception exception)
            {
                json = "{\"Success\":false,\"Error\":\"" +
                    EscapeJson(exception.Message) + "\"}";
            }

            try
            {
                if (IsDisposed || !IsHandleCreated)
                    return;
                BeginInvoke((MethodInvoker)delegate
                {
                    try
                    {
                        if (browser.Document != null)
                            browser.Document.InvokeScript(
                                functionName,
                                new object[] { json, manual });
                    }
                    catch { }
                    finally
                    {
                        if (completed != null)
                            completed();
                    }
                });
            }
            catch
            {
                if (completed != null)
                    completed();
            }
        }

        private static string EscapeJson(string value)
        {
            if (value == null)
                return String.Empty;
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n");
        }
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class BrowserBridge
    {
        private const int WmNcLButtonDown = 0x00A1;
        private const int HtCaption = 0x0002;
        private readonly MainForm owner;
        private readonly JavaScriptSerializer serializer;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(
            IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        internal BrowserBridge(MainForm window)
        {
            owner = window;
            serializer = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        }

        public void BeginDrag()
        {
            try
            {
                ReleaseCapture();
                SendMessage(
                    owner.Handle, WmNcLButtonDown,
                    new IntPtr(HtCaption), IntPtr.Zero);
            }
            catch { }
        }

        public void Minimize()
        {
            try { owner.WindowState = FormWindowState.Minimized; }
            catch { }
        }

        public void CloseWindow()
        {
            try { owner.Close(); }
            catch { }
        }

        public string Discover()
        {
            return Serialize(RaidService.Discover());
        }

        public string Analyze(string path)
        {
            return Serialize(RaidService.AnalyzeRaidsOnly(path));
        }

        public string ScanDroppedItems(string path)
        {
            return Serialize(RaidService.Analyze(path));
        }

        public string BeginPerformanceScan(string path)
        {
            return Serialize(owner.BeginPerformanceScan(path));
        }

        public string GetPerformanceScanStatus(
            string operationId)
        {
            return Serialize(
                owner.GetPerformanceScanStatus(operationId));
        }

        public bool CancelPerformanceScan(string operationId)
        {
            return owner.CancelPerformanceScan(operationId);
        }

        public string BeginCreationScan(string path)
        {
            return Serialize(owner.BeginCreationScan(path));
        }

        public bool OpenWorldMap(string selectedSave)
        {
            return owner.OpenWorldMap(selectedSave ?? String.Empty);
        }

        public string GetCreationScanStatus(string operationId)
        {
            return Serialize(owner.GetCreationScanStatus(operationId));
        }

        public bool CancelCreationScan(string operationId)
        {
            return owner.CancelCreationScan(operationId);
        }

        public string GetCreationPage(
            string operationId, string queryJson, int offset, int limit)
        {
            return Serialize(owner.GetCreationPage(
                operationId, queryJson, offset, limit));
        }

        public string GetCreationDetail(
            string operationId, string creationKey)
        {
            return Serialize(owner.GetCreationDetail(
                operationId, creationKey));
        }

        public string BuildCreationCleanupPreview(
            string operationId, string requestJson)
        {
            return Serialize(owner.BuildCreationCleanupPreview(
                operationId, requestJson));
        }

        public string BeginCreationCleanup(
            string previewToken, string acknowledgementJson)
        {
            return Serialize(owner.BeginCreationCleanup(
                previewToken, acknowledgementJson));
        }

        public string GetCreationCleanupStatus(string operationId)
        {
            return Serialize(owner.GetCreationCleanupStatus(operationId));
        }

        public string GetPerformanceWorldCells(
            string operationId,
            int worldId,
            int offset,
            int limit)
        {
            return Serialize(owner.GetPerformanceWorldCells(
                operationId, worldId, offset, limit));
        }

        public string GetPerformanceMapCell(string operationId, int worldId, int x, int y)
        { return WorldMapUtilities.Serialize(owner.GetPerformanceMapCell(operationId, worldId, x, y)); }
        public bool ValidateMapHandoffSource(string path, string fingerprint)
        { try { return !RaidService.IsGameRunning() && CreationCleaner.Fingerprint(path) == fingerprint; } catch { return false; } }

        public string ExportPerformanceReport(string operationId)
        {
            return Serialize(
                owner.ExportPerformanceReport(operationId));
        }

        public bool CopyText(string value)
        {
            try
            {
                Clipboard.SetText(value ?? String.Empty);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool IsGameRunning()
        {
            return RaidService.IsGameRunning();
        }

        public bool ShouldOfferTutorial()
        {
            return TutorialPreferences.ShouldOfferTutorial();
        }

        public void CompleteTutorialPrompt()
        {
            TutorialPreferences.CompleteTutorialPrompt();
        }

        public void ResetTutorialPrompt()
        {
            TutorialPreferences.ResetTutorialPrompt();
        }

        public bool GetSecretModsEnabled()
        {
            return SecretModPreferences.GetEnabled();
        }

        public void SetSecretModsEnabled(bool enabled)
        {
            SecretModPreferences.SetEnabled(enabled);
        }

        public string GetAppVersion()
        {
            return AppUpdateService.CurrentVersion;
        }

        public string ClearWorldMapCache()
        {
            try { return Serialize(new { Success = true, Count = WorldMapMaintenance.ClearCache() }); }
            catch (Exception ex) { return Serialize(new { Success = false, Error = ex.Message }); }
        }

        public string ExportWorldMapDiagnostics()
        {
            try
            {
                string report = WorldMapMaintenance.Diagnostics();
                using (var dialog = new SaveFileDialog { Title = "Save map diagnostics", Filter = "JSON report (*.json)|*.json", FileName = "ScrapLab-map-diagnostics.json" })
                {
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return Serialize(new { Success = false, Cancelled = true });
                    File.WriteAllText(dialog.FileName, report, new UTF8Encoding(false));
                    return Serialize(new { Success = true });
                }
            }
            catch { return Serialize(new { Success = false, Error = "The diagnostics report could not be saved. Choose another writable folder." }); }
        }

        public bool CheckForUpdates(bool manual)
        {
            return owner.BeginUpdateCheck(manual);
        }

        public bool InstallAppUpdate(
            string latestVersion)
        {
            return owner.BeginUpdateInstall(
                latestVersion);
        }

        public bool BeginGamePatchOperation(
            string action, bool enabled, string mode,
            string requestId)
        {
            return owner.BeginGamePatchOperation(
                action, enabled, mode ?? String.Empty,
                requestId);
        }

        public string ConsumeUpdateStartupStatus()
        {
            return Serialize(AppUpdateService.ConsumeStartupStatus());
        }

        public bool OpenUpdateRelease(string url)
        {
            return AppUpdateService.OpenOfficialRelease(url);
        }

        public string Browse()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose a Scrap Mechanic survival save";
                dialog.Filter = "Scrap Mechanic saves (*.db)|*.db|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                dialog.CheckPathExists = true;
                dialog.Multiselect = false;

                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string saveRoot = Path.Combine(
                    roaming, "Axolot Games", "Scrap Mechanic", "User");
                if (Directory.Exists(saveRoot))
                    dialog.InitialDirectory = saveRoot;

                return dialog.ShowDialog(owner) == DialogResult.OK
                    ? dialog.FileName
                    : String.Empty;
            }
        }

        public string ClearRaids(string path)
        {
            DialogResult answer = MessageBox.Show(
                owner,
                "ScrapLab will first create and verify a timestamped backup beside the save.\r\n\r\n" +
                "It will release the exact growing crops registered to these raids, then remove " +
                "the saved raid-manager state in the same verified transaction.\r\n\r\n" +
                "Inventories, builds, quests, players, and unrelated world data are not edited.\r\n\r\n" +
                "Scrap Mechanic must be completely closed.\r\n\r\nContinue?",
                "Resolve crops and clear every stored raid?",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return Serialize(new RepairResult
                {
                    Success = false,
                    Cancelled = true,
                    Path = path
                });
            }
            return Serialize(RaidService.ClearRaids(path));
        }

        public string RepairOrphanedRaidCrops(
            string path, int expectedCount)
        {
            DialogResult answer = MessageBox.Show(
                owner,
                "ScrapLab found " +
                expectedCount.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) +
                " growing crop(s) still waiting for a raid that is no longer stored.\r\n\r\n" +
                "A timestamped backup will be created and verified first. Only proven orphaned " +
                "crop survival flags will be released; active raid crops and unrelated storage " +
                "will remain unchanged.\r\n\r\n" +
                "Scrap Mechanic must be completely closed.\r\n\r\nContinue?",
                "Repair orphaned raid crops?",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return Serialize(new RepairResult
                {
                    Success = false,
                    Cancelled = true,
                    Path = path
                });
            }
            return Serialize(
                RaidService.RepairOrphanedRaidCrops(path));
        }

        public string ClearDroppedItems(string path, long entityId)
        {
            return Serialize(
                RaidService.ClearDroppedItems(path, entityId));
        }

        public string ClearExpiredDroppedItems(string path)
        {
            return Serialize(
                RaidService.ClearExpiredDroppedItems(path));
        }

        public string InstallRaidHotfix()
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.Hotfix, true, ""));
        }

        public string GetResourceLocatorModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.ResourceLocator));
        }

        public string SetResourceLocatorMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.ResourceLocator, enabled, ""));
        }

        public string GetRevivalBuffModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.RevivalBuffs));
        }

        public string SetRevivalBuffMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.RevivalBuffs, enabled, ""));
        }

        public string GetFullSpeedCarryingModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.FullSpeedCarrying));
        }

        public string SetFullSpeedCarryingMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.FullSpeedCarrying, enabled, ""));
        }

        public string GetBetterEnginesModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.BetterEngines));
        }

        public string SetBetterEnginesMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.BetterEngines, enabled, ""));
        }

        public string GetBetterFreezerBeehiveModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.BetterFreezerBeehive));
        }

        public string SetBetterFreezerBeehiveMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.BetterFreezerBeehive, enabled, ""));
        }

        public string GetBetterPlasmaDrillsModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.BetterPlasmaDrills));
        }

        public string SetBetterPlasmaDrillsMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.BetterPlasmaDrills, enabled, ""));
        }

        public string GetRaidDetectorModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.RaidDetector));
        }

        public string SetRaidDetectorMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.RaidDetector, enabled, ""));
        }

        public string GetWirelessVacuumPipeModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.WirelessVacuumPipe));
        }

        public string SetWirelessVacuumPipeMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.WirelessVacuumPipe, enabled, ""));
        }

        public string GetNetworkStorageChestModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.NetworkStorageChest));
        }

        public string SetNetworkStorageChestMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.NetworkStorageChest, enabled, ""));
        }

        public string GetTreeSaplingsModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.TreeSaplings));
        }

        public string SetTreeSaplingsMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.TreeSaplings, enabled, ""));
        }

        public string GetAerodynamicWingsModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.AerodynamicWings));
        }

        public string SetAerodynamicWingsMod(bool enabled, string mode)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.AerodynamicWings, enabled, mode));
        }

        public string GetPortableProductionModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.PortableProduction));
        }

        public string SetPortableProductionMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.PortableProduction, enabled, ""));
        }

        public string GetBetterCraftingModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.BetterCrafting));
        }

        public string SetBetterCraftingMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.BetterCrafting, enabled, ""));
        }

        public string GetChemicalFertilizerModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.ChemicalFertilizer));
        }

        public string SetChemicalFertilizerMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.ChemicalFertilizer, enabled, ""));
        }

        public string GetDualFluidCannonModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.DualFluidCannon));
        }

        public string SetDualFluidCannonMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.DualFluidCannon, enabled, ""));
        }

        public string GetDeveloperCommandsModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.DeveloperCommands));
        }

        public string SetDeveloperCommandsMod(bool enabled, string mode)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.DeveloperCommands, enabled, mode ?? ""));
        }

        public string SetAllGameplayMods(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.AllGameplayMods, enabled, ""));
        }

        public string GetStackSizeModifierModStatus()
        {
            return Serialize(PatchHelperClient.GetStatus(
                PatchHelperProtocol.StackSizeModifier));
        }

        public string SetStackSizeModifierMod(bool enabled)
        {
            return Serialize(PatchHelperClient.Execute(
                PatchHelperProtocol.StackSizeModifier, enabled, ""));
        }

        public string GetStackSizeModifierOptions()
        {
            return Serialize(StackSizeModifierPreferences.Load());
        }

        public string SaveStackSizeModifierOptions(
            int globalPreset,
            int blocks,
            int interactives,
            int parts,
            int consumables)
        {
            return Serialize(StackSizeModifierPreferences.Save(
                globalPreset,
                blocks,
                interactives,
                parts,
                consumables));
        }

        public void OpenFolder(string path)
        {
            try
            {
                string directory = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                if (!String.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    owner, exception.Message, "Could not open folder",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string Serialize(object value)
        {
            try
            {
                return serializer.Serialize(value);
            }
            catch (Exception exception)
            {
                return "{\"Success\":false,\"Error\":\"" +
                    EscapeJson(exception.Message) + "\"}";
            }
        }

        private static string EscapeJson(string value)
        {
            if (value == null)
                return String.Empty;
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n");
        }
    }
}
