using MyriadOfDragons.Empire;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-74: the Empire player wording of docs/UI_COPY_D112_2026-10-13.md INCLUDING its "CC12 review corrections" (the corrections override the table). Plain strings, testable.</summary>
    public static class EmpireCopyD112
    {
        /// <summary>"Avatar Lv {level} - {hp} HP - {cap} Resource" (values from PlayerEmpireData).</summary>
        public static string Header(int level, int hp, int cap) => $"Avatar Lv {System.Math.Max(1, level)}"; // CR-92: HP and Resource belong to the Avatar screen

        public static string MapLabel(string building, int level) => level > 0 ? $"{building} Lv {level}" : building;

        /// <summary>The short badge word (an icon sits beside it); never glued to the building name. Empty for states without a badge.</summary>
        public static string BadgeWord(EmpireBuildingPlateState state, string time)
        {
            switch (state)
            {
                case EmpireBuildingPlateState.ReadyToCollect: return "COLLECT";
                case EmpireBuildingPlateState.Construction: return string.IsNullOrEmpty(time) ? "UPGRADING" : "UPGRADING " + time;
                case EmpireBuildingPlateState.MaxLevel: return "MAX";
                default: return string.Empty;
            }
        }

        /// <summary>CR-79: the only buildings whose level is read by any rule (MOS 11.1: empty levels are prohibited; the rest are BS-23 design work).</summary>
        public static bool HasRealEffect(EmpireBuildingKind kind) =>
            kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate;

        public const string NoEffectYet = "Raises this building's level. It has no other effect yet.";

        /// <summary>Current effect sentence: only what the code really does. Castle: Resource cap and starting HP. Barracks: deck slots. Gate: campaign chapters. Every other building's level is read by nothing.</summary>
        public static string CurrentEffect(EmpireBuildingKind kind)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Castle: return "More Resource cap and HP.";      // CR-622: short enough for the two-line effect plate
                case EmpireBuildingKind.Barracks: return "Adds deck slots.";
                case EmpireBuildingKind.Gate: return "Opens more chapters.";
                case EmpireBuildingKind.GuildHall: return null;
                default: return NoEffectYet;
            }
        }

        /// <summary>The Next-effect row needs authoritative next-level data (the upgrade rules); the other buildings have none, so the row is hidden.</summary>
        public static bool HasNextEffectData(EmpireBuildingKind kind) => HasRealEffect(kind);

        public static string ShortGold(long have, long need) => $"You have {have:N0}, you need {need:N0}.";
        public static string ShortMaterials(long have, long need) => $"You have {have:N0}, you need {need:N0}.";
    }
}
