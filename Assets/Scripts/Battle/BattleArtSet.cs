using System;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>The nine Battle states that have a state atmosphere overlay
    /// (UI Beta Runtime_GapFill_0920, "State coverage").</summary>
    public enum BattleAtmosphere
    {
        Formation,
        Placement,
        StartTransition,
        AutoClash,
        SpellTargeting,
        SpellImpact,
        Victory,
        Defeat,
        ReturnToEmpire,
    }

    /// <summary>
    /// Pure rules for the finished Battle backdrop and the nine state atmosphere overlays: which art
    /// a state uses in each motion mode, where it lives, and which state the match is in. No
    /// UnityEngine behaviour and no combat access beyond values the caller passes in, so it is
    /// EditMode-testable and cannot influence targeting or damage. The art is decorative and
    /// non-raycast; the runtime binds it as visual siblings only.
    /// </summary>
    public static class BattleArtSet
    {
        private const string RuntimeFolder = "UI/Battle/Runtime/";
        private const string StatesFolder = "UI/Battle/States/";

        public const string BackdropName = "Battle_Foundation_Finished_Backdrop_1920x1080";
        public const string BackdropReducedMotionName = "Battle_Foundation_Finished_Backdrop_1920x1080_ReducedMotion";

        public static string BackdropPath(bool reduceMotion) =>
            RuntimeFolder + BackdropName;      // CR-293: the reduced file was byte-identical, one file serves both settings

        /// <summary>Resources path (no extension) of a state's overlay: the documented
        /// Battle_&lt;State&gt;_Atmosphere_Overlay, and its "_ReducedMotion_Static" sibling.</summary>
        public static string AtmospherePath(BattleAtmosphere state, bool reduceMotion) =>
            StatesFolder + $"Battle_{state}_Atmosphere_Overlay" + (reduceMotion ? "_ReducedMotion_Static" : string.Empty);

        /// <summary>Picks the state from values the caller reads off the match. Priority: leaving to
        /// Empire, then a resolved match's outcome, then (in Combat) an armed spell, a cast this
        /// tick, the first-tick start transition, else the automatic clash; in Formation, a
        /// placement once any player unit is on the board, else the empty formation.</summary>
        public static BattleAtmosphere ResolveAtmosphere(BattlePhase phase, bool playerWon, int playerUnitsPlaced,
            int tickCount, bool spellArmed, bool playerCastThisTick, bool returningToEmpire)
        {
            if (returningToEmpire) return BattleAtmosphere.ReturnToEmpire;

            switch (phase)
            {
                case BattlePhase.Resolved:
                    return playerWon ? BattleAtmosphere.Victory : BattleAtmosphere.Defeat;
                case BattlePhase.Combat:
                    if (spellArmed) return BattleAtmosphere.SpellTargeting;
                    if (playerCastThisTick) return BattleAtmosphere.SpellImpact;
                    return tickCount <= 0 ? BattleAtmosphere.StartTransition : BattleAtmosphere.AutoClash;
                default:
                    return playerUnitsPlaced > 0 ? BattleAtmosphere.Placement : BattleAtmosphere.Formation;
            }
        }

        /// <summary>Resolves a sprite for the current motion mode, degrading to the other variant
        /// (same state, same art) if the preferred one is missing; null only when neither exists,
        /// in which case the caller simply shows no layer. `load` is injected so tests can force a
        /// missing asset.</summary>
        public static Sprite ResolveBackdrop(bool reduceMotion, Func<string, Sprite> load) =>
            load(BackdropPath(reduceMotion)) ?? load(BackdropPath(!reduceMotion));

        public static Sprite ResolveAtmosphereSprite(BattleAtmosphere state, bool reduceMotion, Func<string, Sprite> load) =>
            load(AtmospherePath(state, reduceMotion)) ?? load(AtmospherePath(state, !reduceMotion));
    }
}
