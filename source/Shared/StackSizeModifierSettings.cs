using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    public sealed class StackSizeModifierSettings
    {
        public int SchemaVersion { get; set; }
        public int GlobalPreset { get; set; }
        public int Blocks { get; set; }
        public int Interactives { get; set; }
        public int Parts { get; set; }
        public int Consumables { get; set; }
    }

    public sealed class StackSizeModifierSettingsResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string Warning { get; set; }
        public StackSizeModifierSettings Settings { get; set; }
    }

    internal static class StackSizeModifierPreferences
    {
        internal const int CurrentSchemaVersion = 1;
        internal const int MinimumMultiplier = 1;
        internal const int MaximumMultiplier = 20;
        private static readonly object Sync = new object();

        public static StackSizeModifierSettingsResult Load()
        {
            lock (Sync)
            {
                string path = GetSettingsPath();
                if (!File.Exists(path))
                    return Success(DefaultSettings(), null);

                try
                {
                    StackSizeModifierSettings settings =
                        new JavaScriptSerializer().Deserialize<StackSizeModifierSettings>(
                            File.ReadAllText(path, Encoding.UTF8));
                    if (!IsValid(settings))
                    {
                        return Success(
                            DefaultSettings(),
                            "Saved stack settings were invalid or from an unsupported version. Safe 1x defaults were loaded.");
                    }
                    return Success(settings, null);
                }
                catch
                {
                    return Success(
                        DefaultSettings(),
                        "Saved stack settings could not be read. Safe 1x defaults were loaded.");
                }
            }
        }

        public static StackSizeModifierSettingsResult Save(
            int globalPreset, int blocks, int interactives,
            int parts, int consumables)
        {
            lock (Sync)
            {
                StackSizeModifierSettings settings =
                    new StackSizeModifierSettings
                    {
                        SchemaVersion = CurrentSchemaVersion,
                        GlobalPreset = globalPreset,
                        Blocks = blocks,
                        Interactives = interactives,
                        Parts = parts,
                        Consumables = consumables
                    };
                if (!IsValid(settings))
                {
                    return new StackSizeModifierSettingsResult
                    {
                        Success = false,
                        Error = "Every stack multiplier must be a whole number from 1x through 20x.",
                        Settings = DefaultSettings()
                    };
                }

                string path = GetSettingsPath();
                string directory = Path.GetDirectoryName(path);
                string temporaryPath = path + ".tmp-" +
                    Guid.NewGuid().ToString("N");
                try
                {
                    Directory.CreateDirectory(directory);
                    File.WriteAllText(
                        temporaryPath,
                        new JavaScriptSerializer().Serialize(settings),
                        new UTF8Encoding(false));
                    if (File.Exists(path))
                        File.Replace(temporaryPath, path, null);
                    else
                        File.Move(temporaryPath, path);
                    return Success(settings, null);
                }
                catch (Exception exception)
                {
                    try
                    {
                        if (File.Exists(temporaryPath))
                            File.Delete(temporaryPath);
                    }
                    catch { }
                    return new StackSizeModifierSettingsResult
                    {
                        Success = false,
                        Error = "Stack settings could not be saved: " +
                            exception.Message,
                        Settings = settings
                    };
                }
            }
        }

        internal static bool IsValid(StackSizeModifierSettings settings)
        {
            return settings != null &&
                settings.SchemaVersion == CurrentSchemaVersion &&
                InRange(settings.GlobalPreset) &&
                InRange(settings.Blocks) &&
                InRange(settings.Interactives) &&
                InRange(settings.Parts) &&
                InRange(settings.Consumables);
        }

        internal static StackSizeModifierSettings DefaultSettings()
        {
            return new StackSizeModifierSettings
            {
                SchemaVersion = CurrentSchemaVersion,
                GlobalPreset = 1,
                Blocks = 1,
                Interactives = 1,
                Parts = 1,
                Consumables = 1
            };
        }

        private static bool InRange(int value)
        {
            return value >= MinimumMultiplier &&
                value <= MaximumMultiplier;
        }

        private static StackSizeModifierSettingsResult Success(
            StackSizeModifierSettings settings, string warning)
        {
            return new StackSizeModifierSettingsResult
            {
                Success = true,
                Warning = warning ?? String.Empty,
                Error = String.Empty,
                Settings = settings
            };
        }

        internal static string GetSettingsPath()
        {
            return ProductPaths.LocalDataPath(
                "stack-size-modifier.json");
        }
    }
}
