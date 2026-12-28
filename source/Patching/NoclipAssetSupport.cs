using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace RaidRescue
{
    internal static class NoclipAssetSupport
    {
        internal static readonly string ToolsRelativePath = Path.Combine(
            "Survival", "Tools", "ToolSets", "tools.json");
        internal static readonly string ModuleRelativePath = Path.Combine(
            "Survival", "Scripts", "ScrapLab", "Noclip.lua");
        internal static readonly string InputToolRelativePath = Path.Combine(
            "Survival", "Scripts", "ScrapLab", "NoclipInputTool.lua");

        private const string ToolUuid =
            "79f8b9c7-7738-4cf8-94ee-8aeb5cc45d3d";
        private const string LegacyV4ModuleHash =
            "FF5D42E9070BC1D9272E395E0EC9F7EFCF9B30D565687DDA7631DF61EEAEED37";
        private const string LegacyV5ModuleHash =
            "770484BCB555F17748E98E2F3EF85D1D987F3987466C8245ED7FDD86621A7E00";
        private const string LegacyV6ModuleHash =
            "AA1E06A6FF92A1AC773230C5CB094318F4C33DC7D19059467A5B0DCBCF27B9AC";
        private const string LegacyV7ModuleHash =
            "D51C93B16B77A4F927B97FA0A65BD86976EA15438E9564E4AE984CCBC66E9C13";
        private const string LegacyV8ModuleHash =
            "62C62AF79249BCC58E87C731BD6CB3FC4151EA88ED3E597E082F7D9600C4C16B";
        private const string LegacyV9ModuleHash =
            "8B18510AD2B8F429B0CEADA379DCFBCE31FA4F6617CB6B326921D2DE35F2F040";
        private const string LegacyV10ModuleHash =
            "B721C4D5AE941860DA62C86E013C4DECE098AF6BF49F205854277B32FFDD89A9";
        private const string LegacyV11ModuleHash =
            "8E7B8BC5876AF5B4C900DF9BD50E597706F16F8D8E4BDDFFEE912206BAE7115A";
        private const string LegacyInputToolHash =
            "92B9D5559244E5DF68A690EFC7B6D5BA0BC3266410BA253ABA1BDBD3979D9795";
        private const string CleanTail =
            "\n\t\t}\n\t]\n}\n//[ 1, 0, 0, 0, 0, -1, 0, 1, 0] points to right down";
        private static readonly string InstalledEntry =
            String.Join("\n", new[]
            {
                "\t\t{",
                "\t\t\t\"autoTool\" : true,",
                "\t\t\t\"previewRenderable\" : \"$GAME_DATA/Character/Char_Tools/char_lift_preview.rend\",",
                "\t\t\t\"previewRotation\" : [ 1, 0, 0, 0, 0, -1, 0, 1, 0 ],",
                "\t\t\t\"script\" :",
                "\t\t\t{",
                "\t\t\t\t\"class\" : \"ScrapLabNoclipInputTool\",",
                "\t\t\t\t\"file\" : \"$SURVIVAL_DATA/Scripts/ScrapLab/NoclipInputTool.lua\"",
                "\t\t\t},",
                "\t\t\t\"showInInventory\" : false,",
                "\t\t\t\"uuid\" : \"" + ToolUuid + "\"",
                "\t\t}"
            });
        private static readonly string InstalledTail =
            "\n\t\t},\n" + InstalledEntry + "\n" + String.Join("\n", new[]
            {
                "\t]",
                "}",
                "//[ 1, 0, 0, 0, 0, -1, 0, 1, 0] points to right down"
            });

        internal static bool IsInstalled(string gamePath, out string reason)
        {
            try
            {
                AssetState state = ReadState(gamePath);
                if (!state.ToolsInstalled)
                {
                    reason = state.ToolsClean
                        ? "ScrapLab's hidden noclip input tool is not registered."
                        : "tools.json contains a partial or conflicting ScrapLab input-tool entry.";
                    return false;
                }
                if (!state.ModuleExact)
                {
                    reason = state.ModuleOwned
                        ? "A verified older flight controller is installed and ready to upgrade."
                        : "Scripts/ScrapLab/Noclip.lua is missing or edited.";
                    return false;
                }
                if (!state.InputToolExact)
                {
                    reason = state.InputToolOwned
                        ? "A verified older flight input tool is installed and ready to upgrade."
                        : "Scripts/ScrapLab/NoclipInputTool.lua is missing or edited.";
                    return false;
                }
                reason = "ScrapLab's isolated noclip modules and hidden input tool are verified.";
                return true;
            }
            catch (Exception exception)
            {
                reason = exception.Message;
                return false;
            }
        }

        internal static bool CanApply(string gamePath, out string reason)
        {
            try
            {
                AssetState state = ReadState(gamePath);
                if (!state.ToolsClean && !state.ToolsInstalled)
                {
                    reason = "tools.json contains a partial or conflicting ScrapLab input-tool entry.";
                    return false;
                }
                if ((state.ModuleExists && !state.ModuleOwned) ||
                    (state.InputToolExists && !state.InputToolOwned))
                {
                    reason = "Scripts/ScrapLab contains an unknown or edited noclip module.";
                    return false;
                }
                reason = "ScrapLab's isolated noclip assets can be installed safely.";
                return true;
            }
            catch (Exception exception)
            {
                reason = exception.Message;
                return false;
            }
        }

        internal static bool HasVerifiedOlderInstallation(
            string gamePath, out string reason)
        {
            try
            {
                AssetState state = ReadState(gamePath);
                bool older = state.ToolsInstalled &&
                    state.ModuleOwned && state.InputToolOwned &&
                    (!state.ModuleExact || !state.InputToolExact);
                reason = older
                    ? "Developer Commands has a verified older controller. The command-only update is ready."
                    : "Developer Commands do not have a complete verified older asset set.";
                return older;
            }
            catch (Exception exception)
            {
                reason = exception.Message;
                return false;
            }
        }

        internal static NoclipAssetTransaction Prepare(
            string gamePath, string backupRoot, bool enabled)
        {
            AssetState state = ReadState(gamePath);
            if (!state.ToolsClean && !state.ToolsInstalled)
                throw new InvalidDataException(
                    "tools.json contains a partial, duplicated, or edited ScrapLab noclip input-tool entry " +
                    "(clean=" + state.ToolsClean + ", installed=" + state.ToolsInstalled + ").");
            if (state.ModuleExists && !state.ModuleOwned)
                throw new InvalidDataException(
                    "Scripts/ScrapLab/Noclip.lua already exists with unknown contents.");
            if (state.InputToolExists && !state.InputToolOwned)
                throw new InvalidDataException(
                    "Scripts/ScrapLab/NoclipInputTool.lua already exists with unknown contents.");

            return new NoclipAssetTransaction(
                gamePath, backupRoot, enabled, state,
                GetResource("RaidRescue.ScrapLabNoclip.lua"),
                GetResource("RaidRescue.ScrapLabNoclipInputTool.lua"));
        }

        private static AssetState ReadState(string gamePath)
        {
            string toolsPath = Path.Combine(gamePath, ToolsRelativePath);
            if (!File.Exists(toolsPath))
                throw new FileNotFoundException("Survival tools.json was not found.", toolsPath);

            byte[] toolsBytes = File.ReadAllBytes(toolsPath);
            TextFile tools = TextFile.Read(toolsBytes, "tools.json");
            int cleanCount = Count(tools.Normalized, CleanTail);
            int installedCount = Count(tools.Normalized, InstalledEntry);
            bool marker = tools.Normalized.IndexOf(
                ToolUuid, StringComparison.OrdinalIgnoreCase) >= 0 ||
                tools.Normalized.IndexOf(
                    "ScrapLabNoclipInputTool", StringComparison.Ordinal) >= 0;

            byte[] module = GetResource("RaidRescue.ScrapLabNoclip.lua");
            byte[] input = GetResource("RaidRescue.ScrapLabNoclipInputTool.lua");
            string modulePath = Path.Combine(gamePath, ModuleRelativePath);
            string inputPath = Path.Combine(gamePath, InputToolRelativePath);
            bool moduleExists = File.Exists(modulePath);
            bool inputExists = File.Exists(inputPath);
            byte[] moduleBytes = moduleExists
                ? File.ReadAllBytes(modulePath) : null;
            byte[] inputBytes = inputExists
                ? File.ReadAllBytes(inputPath) : null;
            bool moduleExact = moduleExists && BytesEqual(moduleBytes, module);
            bool inputExact = inputExists && BytesEqual(inputBytes, input);

            return new AssetState
            {
                ToolsPath = toolsPath,
                ToolsBytes = toolsBytes,
                ToolsDocument = tools,
                ToolsClean = cleanCount == 1 && installedCount == 0 && !marker,
                ToolsInstalled = installedCount == 1 && Count(tools.Normalized, InstalledTail) == 1 &&
                    Count(tools.Normalized, "ScrapLabNoclipInputTool") == 1 &&
                    tools.Normalized.IndexOf(ToolUuid, StringComparison.OrdinalIgnoreCase) ==
                    tools.Normalized.LastIndexOf(ToolUuid, StringComparison.OrdinalIgnoreCase),
                ModulePath = modulePath,
                ModuleExists = moduleExists,
                ModuleBytes = moduleBytes,
                ModuleExact = moduleExact,
                ModuleOwned = moduleExact ||
                    (moduleExists &&
                        (HashEquals(moduleBytes, LegacyV4ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV5ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV6ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV7ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV8ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV9ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV10ModuleHash) ||
                         HashEquals(moduleBytes, LegacyV11ModuleHash))),
                InputToolPath = inputPath,
                InputToolExists = inputExists,
                InputToolBytes = inputBytes,
                InputToolExact = inputExact,
                InputToolOwned = inputExact ||
                    (inputExists && HashEquals(inputBytes, LegacyInputToolHash))
            };
        }

        private static byte[] GetResource(string name)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null)
                    throw new InvalidOperationException(
                        "The embedded ScrapLab noclip module is missing: " + name);
                using (MemoryStream output = new MemoryStream())
                {
                    stream.CopyTo(output);
                    return output.ToArray();
                }
            }
        }

        private static int Count(string text, string value)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }
            return count;
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;
            int difference = 0;
            for (int index = 0; index < left.Length; index++)
                difference |= left[index] ^ right[index];
            return difference == 0;
        }

        private static bool HashEquals(byte[] bytes, string expected)
        {
            if (bytes == null) return false;
            using (SHA256 sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(
                    sha.ComputeHash(bytes)).Replace("-", "");
                return String.Equals(
                    actual, expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal sealed class AssetState
        {
            internal string ToolsPath;
            internal byte[] ToolsBytes;
            internal TextFile ToolsDocument;
            internal bool ToolsClean;
            internal bool ToolsInstalled;
            internal string ModulePath;
            internal bool ModuleExists;
            internal byte[] ModuleBytes;
            internal bool ModuleExact;
            internal bool ModuleOwned;
            internal string InputToolPath;
            internal bool InputToolExists;
            internal byte[] InputToolBytes;
            internal bool InputToolExact;
            internal bool InputToolOwned;
        }

        internal sealed class TextFile
        {
            internal bool Bom;
            internal string Newline;
            internal string Normalized;

            internal static TextFile Read(byte[] bytes, string name)
            {
                bool bom = bytes.Length >= 3 && bytes[0] == 0xef &&
                    bytes[1] == 0xbb && bytes[2] == 0xbf;
                string text = new UTF8Encoding(false, true).GetString(
                    bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
                int crlf = Count(text, "\r\n");
                int loneLf = 0;
                for (int index = 0; index < text.Length; index++)
                    if (text[index] == '\n' && (index == 0 || text[index - 1] != '\r')) loneLf++;
                if (crlf > 0 && loneLf > 0)
                    throw new InvalidDataException(name + " uses mixed newline styles.");
                return new TextFile
                {
                    Bom = bom,
                    Newline = crlf > 0 ? "\r\n" : "\n",
                    Normalized = text.Replace("\r\n", "\n").Replace("\r", "\n")
                };
            }

            internal byte[] Render(string normalized)
            {
                string text = Newline == "\n"
                    ? normalized
                    : normalized.Replace("\n", Newline);
                byte[] payload = new UTF8Encoding(false).GetBytes(text);
                if (!Bom) return payload;
                byte[] output = new byte[payload.Length + 3];
                output[0] = 0xef; output[1] = 0xbb; output[2] = 0xbf;
                Buffer.BlockCopy(payload, 0, output, 3, payload.Length);
                return output;
            }
        }

        internal sealed class NoclipAssetTransaction
        {
            private readonly string backupRoot;
            private readonly bool enabled;
            private readonly AssetState before;
            private readonly byte[] module;
            private readonly byte[] inputTool;
            private readonly Stack<Action> undo = new Stack<Action>();

            internal int FilesChanged { get; private set; }
            internal string BackupPath { get; private set; }

            internal NoclipAssetTransaction(
                string gamePath, string backupRoot, bool enabled,
                AssetState before, byte[] module, byte[] inputTool)
            {
                this.backupRoot = backupRoot;
                this.enabled = enabled;
                this.before = before;
                this.module = module;
                this.inputTool = inputTool;
            }

            internal void Apply()
            {
                string normalized = before.ToolsDocument.Normalized;
                string transformed = normalized;
                if (enabled && before.ToolsClean)
                    transformed = ReplaceUnique(normalized, CleanTail, InstalledTail);
                else if (!enabled && before.ToolsInstalled)
                    transformed = ReplaceUnique(normalized, InstalledTail, CleanTail);

                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                BackupPath = Path.Combine(
                    backupRoot, (enabled ? "Install-" : "Remove-") +
                    "DeveloperCommandsAssets-" + stamp);
                Directory.CreateDirectory(BackupPath);
                WriteVerifiedBackup(
                    Path.Combine(BackupPath, "tools.json"), before.ToolsBytes);
                if (before.ModuleExists)
                    WriteVerifiedBackup(
                        Path.Combine(BackupPath, "Noclip.lua"), before.ModuleBytes);
                if (before.InputToolExists)
                    WriteVerifiedBackup(
                        Path.Combine(BackupPath, "NoclipInputTool.lua"), before.InputToolBytes);

                if (!String.Equals(transformed, normalized, StringComparison.Ordinal))
                    Change(before.ToolsPath, before.ToolsBytes,
                        before.ToolsDocument.Render(transformed), "noclip-toolset");
                Change(before.ModulePath, before.ModuleBytes,
                    enabled ? module : null, "noclip-module");
                Change(before.InputToolPath, before.InputToolBytes,
                    enabled ? inputTool : null, "noclip-input-tool");
                if (!enabled)
                {
                    string folder = Path.GetDirectoryName(before.ModulePath);
                    if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
                        Directory.Delete(folder, false);
                }
            }

            // The command installer rolls back both the controller and game
            // script on failure. Record each change before publishing it so a
            // fault between replacement and verification is recoverable.
            private void Change(string path, byte[] original, byte[] desired, string label)
            {
                if ((original == null && desired == null) || BytesEqual(original, desired)) return;
                if (!Matches(path, original))
                    throw new IOException(Path.GetFileName(path) + " changed during command installation.");
                undo.Push(delegate
                {
                    if (Matches(path, original)) return;
                    if (!Matches(path, desired))
                        throw new IOException(Path.GetFileName(path) + " was changed by another program.");
                    Publish(path, original, desired != null, "noclip-assets-rollback");
                });
                Publish(path, desired, original != null, label);
                FilesChanged++;
            }

            internal void Rollback()
            {
                Exception failure = null;
                while (undo.Count > 0)
                {
                    try { undo.Pop()(); }
                    catch (Exception ex) { if (failure == null) failure = ex; }
                }
                if (failure != null)
                    throw new IOException(failure.Message + " Backup: " + BackupPath, failure);
            }

            private static bool Matches(string path, byte[] bytes)
            {
                return bytes == null ? !File.Exists(path)
                    : File.Exists(path) && BytesEqual(File.ReadAllBytes(path), bytes);
            }

            private static void Publish(string path, byte[] bytes, bool replace, string label)
            {
                if (bytes == null) File.Delete(path);
                else if (replace) AdaptivePatchSupport.ReplaceFile(path, bytes, label);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllBytes(temporary, bytes);
                        File.Move(temporary, path);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
                if (!Matches(path, bytes))
                    throw new IOException(label + " failed checksum verification.");
            }

            private static void WriteVerifiedBackup(string path, byte[] bytes)
            {
                File.WriteAllBytes(path, bytes);
                if (!BytesEqual(File.ReadAllBytes(path), bytes))
                    throw new IOException(
                        "The noclip asset backup failed checksum verification: " +
                        Path.GetFileName(path));
            }

            private static string ReplaceUnique(
                string text, string oldText, string newText)
            {
                int first = text.IndexOf(oldText, StringComparison.Ordinal);
                if (first < 0 || text.IndexOf(
                    oldText, first + oldText.Length,
                    StringComparison.Ordinal) >= 0)
                    throw new InvalidDataException(
                        "The protected tools.json tail was not found exactly once.");
                return text.Substring(0, first) + newText +
                    text.Substring(first + oldText.Length);
            }
        }
    }
}
