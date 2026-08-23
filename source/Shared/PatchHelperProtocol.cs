using System;

namespace RaidRescue
{
    internal sealed class PatchHelperRequest
    {
        public int ProtocolVersion { get; set; }
        public string Action { get; set; }
        public bool Enabled { get; set; }
        public string Mode { get; set; }
        public CustomStackSizeSettings StackSettings { get; set; }
    }

    internal static class PatchHelperProtocol
    {
        internal const int Version = 2;
        internal const string HelperFileName = "ScrapLab.PatchHelper.exe";
        internal const string ElevatedSwitch = "--elevated-session";
        internal const string StatusSwitch = "--status";

        internal const string Hotfix = "hotfix";
        internal const string ResourceLocator = "resource-locator";
        internal const string RevivalBuffs = "revival-buffs";
        internal const string FullSpeedCarrying = "full-speed-carrying";
        internal const string BetterEngines = "better-engines";
        internal const string BetterFreezerBeehive = "better-freezer-beehive";
        internal const string BetterPlasmaDrills = "better-plasma-drills";
        internal const string RaidDetector = "raid-detector";
        internal const string WirelessVacuumPipe = "wireless-vacuum-pipe";
        internal const string NetworkStorageChest = "network-storage-chest";
        internal const string TreeSaplings = "tree-saplings";
        internal const string ChemicalFertilizer = "chemical-fertilizer";
        internal const string DualFluidCannon = "dual-fluid-cannon";
        internal const string DeveloperCommands = "developer-commands";
        internal const string CustomStackSizes = "custom-stack-sizes";
        internal const string AllGameplayMods = "all-gameplay-mods";

        internal static bool IsKnownAction(string action)
        {
            return String.Equals(action, Hotfix, StringComparison.Ordinal) ||
                String.Equals(action, ResourceLocator, StringComparison.Ordinal) ||
                String.Equals(action, RevivalBuffs, StringComparison.Ordinal) ||
                String.Equals(action, FullSpeedCarrying, StringComparison.Ordinal) ||
                String.Equals(action, BetterEngines, StringComparison.Ordinal) ||
                String.Equals(action, BetterFreezerBeehive, StringComparison.Ordinal) ||
                String.Equals(action, BetterPlasmaDrills, StringComparison.Ordinal) ||
                String.Equals(action, RaidDetector, StringComparison.Ordinal) ||
                String.Equals(action, WirelessVacuumPipe, StringComparison.Ordinal) ||
                String.Equals(action, NetworkStorageChest, StringComparison.Ordinal) ||
                String.Equals(action, TreeSaplings, StringComparison.Ordinal) ||
                String.Equals(action, ChemicalFertilizer, StringComparison.Ordinal) ||
                String.Equals(action, DualFluidCannon, StringComparison.Ordinal) ||
                String.Equals(action, DeveloperCommands, StringComparison.Ordinal) ||
                String.Equals(action, CustomStackSizes, StringComparison.Ordinal) ||
                String.Equals(action, AllGameplayMods, StringComparison.Ordinal);
        }

        internal static bool IsStatusAction(string action)
        {
            return IsKnownAction(action) &&
                !String.Equals(action, Hotfix, StringComparison.Ordinal) &&
                !String.Equals(action, AllGameplayMods, StringComparison.Ordinal);
        }

        internal static bool IsValidMode(string action, string mode)
        {
            if (!String.Equals(
                action, DeveloperCommands, StringComparison.Ordinal))
                return String.IsNullOrEmpty(mode);
            return String.Equals(mode, "host", StringComparison.Ordinal) ||
                String.Equals(mode, "everyone", StringComparison.Ordinal);
        }

        internal static bool IsValidStackSettings(
            string action, bool enabled, CustomStackSizeSettings settings)
        {
            if (!String.Equals(
                action, CustomStackSizes, StringComparison.Ordinal))
                return settings == null;
            if (!enabled && settings == null)
                return true;
            if (settings == null ||
                !IsMultiplier(settings.GlobalMultiplier) ||
                !IsMultiplier(settings.BlockMultiplier) ||
                !IsMultiplier(settings.InteractiveMultiplier) ||
                !IsMultiplier(settings.PartMultiplier) ||
                !IsMultiplier(settings.ConsumableMultiplier))
                return false;
            return settings.SeparateCategories ||
                settings.BlockMultiplier == settings.GlobalMultiplier &&
                settings.InteractiveMultiplier == settings.GlobalMultiplier &&
                settings.PartMultiplier == settings.GlobalMultiplier &&
                settings.ConsumableMultiplier == settings.GlobalMultiplier;
        }

        private static bool IsMultiplier(int value)
        {
            return value >= 1 && value <= 20;
        }
    }
}
