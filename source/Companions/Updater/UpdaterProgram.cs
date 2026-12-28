using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace RaidRescue
{
    internal static class UpdaterProgram
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string root = null;
            bool parentExited = false, installed = false;
            string version = "";
            try
            {
                string self = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
                if (args.Length == 0)
                {
                    root = Path.GetDirectoryName(self);
                    if (Path.GetFileName(root) == "worker") return 2;
                    if (!Directory.Exists(BundleUpdate.Stage(root)))
                    {
                        MessageBox.Show("No interrupted update needs recovery. Open ScrapLab.exe to use the app.", "ScrapLab Updater");
                        return 0;
                    }
                    using (Mutex gate = BundleUpdate.Gate(root))
                    {
                        if (!BundleUpdate.Enter(gate, 0)) throw new IOException("Another update is already running.");
                        try { BundleUpdate.LaunchWorker(root, "--recover", Process.GetCurrentProcess().Id, ""); }
                        finally { gate.ReleaseMutex(); }
                    }
                    return 0;
                }
                if (args.Length != 5 || (args[0] != "--apply-bundle" && args[0] != "--recover")) return 2;
                root = Path.GetFullPath(args[2]); version = args[3];
                string worker = Path.Combine(BundleUpdate.Stage(root), "worker", "ScrapLab.Updater.exe");
                if (!BundleUpdate.Equal(self, worker)) throw new InvalidDataException("The updater must run from this installation's staging folder.");
                BundleUpdate.NoLinks(self);
                int parent;
                if (!Int32.TryParse(args[1], out parent) || parent <= 0 || parent == Process.GetCurrentProcess().Id)
                    throw new InvalidDataException("The updater received an invalid parent process.");
                WaitForParent(parent, root);
                parentExited = true;
                using (Mutex gate = BundleUpdate.Gate(root))
                {
                    if (!BundleUpdate.Enter(gate, 5000)) throw new IOException("Another update is already running.");
                    try
                    {
                        if (args[0] == "--recover")
                        {
                            string state = BundleUpdate.State(root);
                            if (state == "committed")
                            {
                                version = BundleUpdate.VerifyDirectory(root, null, null).Version;
                                installed = true;
                            }
                            else
                            {
                                BundleUpdate.Recover(root);
                                if (state == "prepared" || state == "")
                                    BundleUpdate.AtomicText(Path.Combine(BundleUpdate.Stage(root), "state"), "rolled-back");
                            }
                        }
                        else
                        {
                            if (!BundleUpdate.IsHash(args[4]) || !BundleUpdate.Equal(args[4], BundleUpdate.Hash(BundleUpdate.Under(Path.Combine(BundleUpdate.Stage(root), "payload"), BundleUpdate.ManifestName))))
                                throw new InvalidDataException("The verified bundle inventory changed before installation.");
                            BundleUpdate.Install(root, version); installed = true;
                        }
                        WriteStatus(root, installed, version, installed ? "" : "An interrupted update was recovered. The previous bundle is ready.");
                    }
                    catch (Exception failure)
                    {
                        string message; bool recovered = false;
                        try
                        {
                            BundleUpdate.Recover(root);
                            if (BundleUpdate.State(root) == "prepared")
                                BundleUpdate.AtomicText(Path.Combine(BundleUpdate.Stage(root), "state"), "rolled-back");
                            recovered = true;
                            message = "The update was not installed. The previous bundle was preserved or restored. " + failure.Message;
                        }
                        catch (Exception recovery)
                        {
                            message = "Update recovery is incomplete. Close all ScrapLab windows and run ScrapLab.Updater.exe again. Keep the .ScrapLab.Update backup folder. " + recovery.Message;
                        }
                        WriteStatus(root, false, version, message);
                        if (!recovered) { MessageBox.Show(message, "ScrapLab update needs recovery", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
                        installed = false;
                    }
                    finally { gate.ReleaseMutex(); }
                }
                StartMain(root);
                return installed ? 0 : 1;
            }
            catch (Exception ex)
            {
                string message = "ScrapLab could not finish the update. " + ex.Message;
                if (parentExited) message += " Run ScrapLab.Updater.exe to recover, or extract the full release ZIP.";
                MessageBox.Show(message, "ScrapLab Updater", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void WaitForParent(int id, string root)
        {
            try
            {
                using (Process parent = Process.GetProcessById(id))
                {
                    string file = Path.GetFullPath(parent.MainModule.FileName);
                    if (!BundleUpdate.Equal(file, Path.Combine(root, "ScrapLab.exe")) &&
                        !BundleUpdate.Equal(file, Path.Combine(root, "ScrapLab.Updater.exe")))
                        throw new InvalidDataException("The updater rejected an unexpected parent program.");
                    if (!parent.WaitForExit(60000)) throw new TimeoutException("ScrapLab did not close in time. Close all its windows and try again.");
                }
            }
            catch (ArgumentException) { /* Parent has already exited. */ }
        }

        private static void StartMain(string root)
        {
            Process process = Process.Start(new ProcessStartInfo {
                FileName = Path.Combine(root, "ScrapLab.exe"), WorkingDirectory = root,
                UseShellExecute = true, WindowStyle = ProcessWindowStyle.Normal
            });
            if (process == null) throw new IOException("Windows could not reopen ScrapLab.");
            process.Dispose();
        }

        private static void WriteStatus(string root, bool success, string version, string error)
        {
            try
            {
                BundleUpdate.AtomicText(Path.Combine(BundleUpdate.Stage(root), "result.json"),
                    BundleUpdate.Json().Serialize(new UpdateStatus { Success = success, Version = version, Error = error }));
            }
            catch { /* A toast is not part of the durable installation commit. */ }
        }
    }
}
