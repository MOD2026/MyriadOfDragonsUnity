using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    public enum HomeBubbleKind { None, Timer, Upgrade }

    /// <summary>CR-475: what bubble a building's name chip carries on the 3D Home. Real state only, from <see cref="EmpireBuildingPlateStates"/>: a running project shows its remaining time, an upgrade the player can start now shows UPGRADE, everything else shows nothing (no invented timers).</summary>
    public static class HomeBuildingBubbles
    {
        public static HomeBubbleKind KindFor(EmpireBuildingPlateState state)
        {
            switch (state)
            {
                case EmpireBuildingPlateState.Construction: return HomeBubbleKind.Timer;
                case EmpireBuildingPlateState.UpgradeAvailable: return HomeBubbleKind.Upgrade;
                default: return HomeBubbleKind.None;
            }
        }

        /// <summary>The bubble text; empty for None. The timer is the live remaining time of this building's own construction slot.</summary>
        public static string TextFor(PlayerProfile profile, EmpireBuildingKind kind, long nowUtcMs, out HomeBubbleKind bubble)
        {
            bubble = KindFor(EmpireBuildingPlateStates.Resolve(profile, kind));
            if (bubble == HomeBubbleKind.Timer) return EmpireConstructionTimer.FormatDuration(EmpireBuildingPlateStates.SecondsRemaining(profile, kind, nowUtcMs));
            return bubble == HomeBubbleKind.Upgrade ? UpgradeLabel(kind) : string.Empty;
        }

        /// <summary>CR-1164 (P1164): "UPGRADE BARRACKS": the bubble names its building; a name that would not fit the 232 px plate (over 18 characters in all) keeps its first word.</summary>
        public static string UpgradeLabel(EmpireBuildingKind kind)
        {
            string name = EmpireBuildingRoster.Get(kind).DisplayName; name = string.IsNullOrEmpty(name) ? kind.ToString() : name;
            string full = "UPGRADE " + name.ToUpperInvariant();
            if (full.Length <= 18) return full;
            int sp = name.IndexOf(' '); return sp > 0 ? "UPGRADE " + name.Substring(0, sp).ToUpperInvariant() : full;
        }
    }
}
