using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>The four Empire building-detail states that have a state atmosphere overlay
    /// (Empire_Building_Detail_State_Assets_2026-09-23).</summary>
    public enum EmpireDetailAtmosphere
    {
        Upgrade,
        MaterialsCost,
        Construction,
        Collect,
    }

    /// <summary>
    /// Pure rules for the four Empire building-detail state atmosphere overlays: which art a state
    /// uses in each motion mode and where it lives. No UnityEngine behaviour beyond Sprite/path
    /// values, so it is EditMode-testable. Mirrors <see cref="MyriadOfDragons.Battle.BattleArtSet"/>'s
    /// own state-atmosphere path/resolve pattern. The art is decorative and non-raycast; the
    /// runtime binds it as a visual sibling only - it owns no cost, duration, queue, or reward data.
    /// </summary>
    public static class EmpireStateArtSet
    {
        private const string StatesFolder = "UI/Empire/States/";

        /// <summary>Resources path (no extension) of a state's overlay: the documented
        /// Empire_&lt;State&gt;_Atmosphere_Overlay, and its "_ReducedMotion_Static" sibling.</summary>
        public static string AtmospherePath(EmpireDetailAtmosphere state, bool reduceMotion) =>
            StatesFolder + $"Empire_{state}_Atmosphere_Overlay" + (reduceMotion ? "_ReducedMotion_Static" : string.Empty);

        /// <summary>Resolves a sprite for the current motion mode, degrading to the other variant
        /// (same state, same art) if the preferred one is missing; null only when neither exists,
        /// in which case the caller simply shows no layer. `load` is injected so tests can force a
        /// missing asset.</summary>
        public static Sprite ResolveAtmosphereSprite(EmpireDetailAtmosphere state, bool reduceMotion, Func<string, Sprite> load) =>
            load(AtmospherePath(state, reduceMotion)) ?? load(AtmospherePath(state, !reduceMotion));
    }
}
