using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-139 (BS-56 + AD-39): the honest line for an idle construction slot. When a slot is free and no eligible project exists, the Empire says so; a disabled upgrade is never shown as an available action.
    /// "Eligible" = a building whose next upgrade exists in this build and is not already under construction (startable now, or short of Gold / Materials / a requirement). A building at its maximum, a building
    /// already building, and a building whose upgrades arrive in a later update (<see cref="EmpireUpgradeBlock.NotYetAvailable"/>) are not eligible. Plain logic over the real quotes.
    /// </summary>
    public static class EmpireFreeSlotLine
    {
        public const string Text = "Slot free. Nothing to build right now.";

        public static bool IsEligible(EmpireUpgradeBlock block) =>
            block == EmpireUpgradeBlock.None || block == EmpireUpgradeBlock.NeedGold || block == EmpireUpgradeBlock.NeedMaterials
            || block == EmpireUpgradeBlock.CastlePrerequisite || block == EmpireUpgradeBlock.RequirementNotMet;

        /// <summary>True when a slot is free and no building has an eligible upgrade.</summary>
        public static bool Applies(PlayerProfile profile)
        {
            if (profile == null) return false;
            if (EmpireConstructionSlots.FreeSlotIndex(EmpireConstructionSlots.OfProfile(profile)) < 0) return false;
            foreach (EmpireBuildingDefinition def in EmpireBuildingRoster.Buildings)
            {
                if (!def.HasUpgradeLadder) continue;
                if (IsEligible(EmpireUpgradeQuote.For(profile, def.Kind).Block)) return false;
            }
            return true;
        }

        /// <summary>The line to show, or null.</summary>
        public static string For(PlayerProfile profile) => Applies(profile) ? Text : null;
    }
}
