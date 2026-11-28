using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-67: ONE source for the level and plate state a building shows, so the Empire map and the building detail always agree (the owner saw Training Lv 6 on the map and
    /// "Level 1" in the detail). Real builds read the profile; a DEMO build (MOD_DEMO_DATA) shows the dummy levels / states of <see cref="EmpireDemoBuildings"/> in BOTH places.
    /// Display only: no rule, quote or save reads this.
    /// </summary>
    public static class EmpireBuildingDisplay
    {
        public static int LevelOf(PlayerProfile profile, EmpireBuildingKind kind)
        {
#if MOD_DEMO_DATA
            if (EmpireDemoBuildings.TryGet(kind, out EmpireDemoBuildings.Entry demo)) return demo.Level;
#endif
            return EmpireBuildingLevels.HasStoredLevel(kind) ? EmpireBuildingLevels.LevelOf(profile, kind) : 0;
        }

        public static EmpireBuildingPlateState StateOf(PlayerProfile profile, EmpireBuildingKind kind)
        {
#if MOD_DEMO_DATA
            if (EmpireDemoBuildings.TryGet(kind, out EmpireDemoBuildings.Entry demo)) return demo.State;
#endif
            return EmpireBuildingPlateStates.Resolve(profile, kind);
        }

        /// <summary>The "have / need" pair of a cost: the real wallet figure and the quote's cost, and whether the wallet is short.</summary>
        public static string HaveNeed(long have, long need) => $"{WalletFormat.Number((int)System.Math.Min(have, int.MaxValue))}/{WalletFormat.Number((int)System.Math.Min(need, int.MaxValue))}";

        public static bool IsShort(long have, long need) => have < need;
    }
}
