using System.Collections.Generic;

namespace MyriadOfDragons.Battle
{
    public enum LastStandSide { None, Player, Enemy }
    public enum PresentationTarget { OpponentUnit, Avatar }

    /// <summary>Pure presentation decisions for FR-1799. It never computes combat damage or changes outcomes.</summary>
    public static class BattleLastStandPresentation
    {
        public static LastStandSide SideFor(bool playerHasLivingUnits, bool enemyHasLivingUnits, bool enabled)
        {
            if (!enabled) return LastStandSide.None;
            if (!playerHasLivingUnits && enemyHasLivingUnits) return LastStandSide.Player;
            if (playerHasLivingUnits && !enemyHasLivingUnits) return LastStandSide.Enemy;
            return LastStandSide.None;
        }

        public static PresentationTarget TargetFor(bool opponentHasLivingUnit, bool enabled)
        {
            return enabled && !opponentHasLivingUnit ? PresentationTarget.Avatar : PresentationTarget.OpponentUnit;
        }

        public static float AvatarScale(float elapsedSeconds, bool reducedMotion, bool enabled)
        {
            if (!enabled) return 1f;
            if (reducedMotion) return 1.3f;
            float t = elapsedSeconds <= 0f ? 0f : elapsedSeconds >= 0.4f ? 1f : elapsedSeconds / 0.4f;
            t = t * t * (3f - 2f * t);
            return 1f + 0.3f * t;
        }

        public static bool HasDistinctSlots(IList<int> slots)
        {
            if (slots == null) return true;
            for (int i = 0; i < slots.Count; i++)
                for (int j = i + 1; j < slots.Count; j++)
                    if (slots[i] == slots[j]) return false;
            return true;
        }
    }
}
