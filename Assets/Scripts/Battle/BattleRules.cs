using UnityEngine;
namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// CR-1650 (P1650 stage A): the battle LENGTH rules as real, separate constants with two profiles. Classic (today, flag adaptive_enemy_hp OFF): hard cap 12 clashes, overtime x1.5 from 7, late overtime x2 from 10, exposed-Avatar siege from 7.
    /// Adaptive (flag ON, VS spec 2026-11-17 section 0): hard cap 28, overtime x1.5 AND the siege from clash 18, late overtime x2 from clash 24. The siege start is its own constant now (it used to be an alias of the overtime start).
    /// <see cref="AdaptiveLength"/> is a static: the live match sets it from the release flag when it starts, the adaptive dry runs set it and restore it (try / finally). Anything that flips it MUST restore it.
    /// </summary>
    public static class BattleRules
    {
        public const int ClassicHardCap = 12, ClassicOvertimeStart = 7, ClassicLateOvertimeStart = 10, ClassicSiegeStart = 7;
        public const int AdaptiveHardCap = 28, AdaptiveOvertimeStart = 18, AdaptiveLateOvertimeStart = 24, AdaptiveSiegeStart = 18;

        // P2410 (BS P2406-P2409, AD-80): the Battle V2 profile for normal and campaign battles: 40 clashes, overtime x1.5 and the siege from clash 26, late overtime x2 from clash 34. The siege damage RAMPS: it is
        // V2SiegeRampStartFraction of its full value at the siege start and reaches the full value at the hard cap (ASSUMED linear shape: VS tunes the three named constants). Reinforcement windows at 4, 12, 20, 28, 36.
        public const int V2HardCap = 40, V2OvertimeStart = 26, V2LateOvertimeStart = 34, V2SiegeStart = 26;
        // TEST-ONLY settable statics of the V2 profile (VS measures with them; the DEFAULTS are the constants above and change nothing): the overtime start, the late-overtime start, the siege start and a siege-ramp STEP TABLE.
        // Whatever sets them MUST restore them (ResetV2ProfileStatics restores all four).
        private static int _v2OvertimeStart = V2OvertimeStart, _v2LateOvertimeStart = V2LateOvertimeStart, _v2SiegeStart = V2SiegeStart;
        private static float[] _v2SiegeRampSteps;      // null = the linear ramp; else step i is the share of full siege damage at clash (siege start + i); past the table the last step holds
        public static void SetV2OvertimeStart(int clash) { _v2OvertimeStart = clash >= 1 ? clash : V2OvertimeStart; }
        public static void SetV2LateOvertimeStart(int clash) { _v2LateOvertimeStart = clash >= 1 ? clash : V2LateOvertimeStart; }
        public static void SetV2SiegeStart(int clash) { _v2SiegeStart = clash >= 1 ? clash : V2SiegeStart; }
        /// <summary>The ramp as a step table: fractions (0-1) from the siege start clash on, one per clash. null or empty = the default linear ramp.</summary>
        public static void SetV2SiegeRampSteps(float[] steps) { _v2SiegeRampSteps = steps == null || steps.Length == 0 ? null : (float[])steps.Clone(); }
        public static void ResetV2ProfileStatics() { _v2OvertimeStart = V2OvertimeStart; _v2LateOvertimeStart = V2LateOvertimeStart; _v2SiegeStart = V2SiegeStart; _v2SiegeRampSteps = null; }

        public const float V2SiegeRampStartFractionDefault = 0.25f;      // the default share of full siege damage at the siege start clash
        private static float _v2SiegeRampStartFraction = V2SiegeRampStartFractionDefault;
        /// <summary>P2424: the share of full siege damage at the siege start clash. Settable so VS can sweep it (25% against 10%): SetV2SiegeRampStartFraction, and the caller MUST restore it (the default is V2SiegeRampStartFractionDefault).</summary>
        public static float V2SiegeRampStartFraction => _v2SiegeRampStartFraction;
        public static void SetV2SiegeRampStartFraction(float fraction) { _v2SiegeRampStartFraction = fraction >= 0f && fraction <= 1f ? fraction : V2SiegeRampStartFractionDefault; }
        public const int V2SiegeRampFullClash = V2HardCap;      // the clash at which the siege does its full damage
        // P2411 (BS P2399-P2409): V2 spells are cooldown-only (SpellCooldowns): no Energy, one cast per side per clash, the first cast after clash 1, ONE Avatar strike per side per battle, and a side's strikes together
        // take at most V2StrikeCapPercent of the TARGET Avatar's maximum HP (200 -> 150, 360 -> 270, 2000 -> 1500).
        // P2413 (BS P2399-P2409): under V2 a side with at least one living Back-lane card gains this much Resource at the end of each clash (a TOTAL per side, not per Back card). The default; VS sweeps 0.5 / 1.0 / 1.5 through SetBackLaneResourcePerClash.
        public const float V2BackLaneResourcePerClashDefault = 1.0f;
        private static float _backLaneResourcePerClash = V2BackLaneResourcePerClashDefault;
        public static float BackLaneResourcePerClash => _backLaneResourcePerClash;
        public static void SetBackLaneResourcePerClash(float perClash) { _backLaneResourcePerClash = perClash >= 0f ? perClash : V2BackLaneResourcePerClashDefault; }

        // P2422 (BS P2419): the Perfect skill under V2 grants a fixed Resource per valid trigger, at most a per-side-per-battle total, never above the Resource cap.
        public const int V2PerfectResourcePerTrigger = 2, V2PerfectResourcePerSidePerBattle = 2;

        public const int V2FirstCastClash = 1, V2MaxStrikesPerSide = 1, V2StrikeCapPercent = 75;
        public const float ClassicClashSeconds = 2.2f, V2ClashSeconds = 4.5f;      // the clash pace (the speed button scales either)
        public static readonly int[] ClassicReinforcementTicks = { 4, 8 };
        public static readonly int[] V2ReinforcementTicks = { 4, 12, 20, 28, 36 };

        private static bool _adaptive, _v2, _v2Rules;
        private static float _v2UnitHpMultiplier = 1f, _v2UnitDamageMultiplier = 1f;

        /// <summary>True while the Battle V2 profile is in force (set at match start from the battle_v2 flag, never for the tutorial). The adaptive-length profile, when set, takes precedence (its dry runs) and is never set for a V2 match.</summary>
        public static bool V2 => _v2 && !_adaptive;
        public static void SetV2(bool on) { _v2 = on; _v2Rules = on; }      // the main game: V2 geometry AND V2 rules

        // P2433 (BS P2430): the V2 switch is split. GEOMETRY (cap 40, overtime / siege, windows 4 / 12 / 20 / 28 / 36, 4.5 s clashes, the siege ramp, the unit scalars) is the main game only: BattleRules.V2.
        // RULES (cooldown-only spells with the cooldown table and the global lock, one Avatar strike per side with the 75% cap, Back-lane Resource, Perfect +2, no Energy) apply to the main game AND the tutorial: BattleRules.V2Rules.
        // The tutorial keeps the classic geometry (cap 12, 2.2 s, windows 4 and 8) with the V2 rules on.
        public static void SetV2Geometry(bool on) { _v2 = on; }
        public static void SetV2Rules(bool on) { _v2Rules = on; }
        public static bool V2Rules => _v2Rules;

        /// <summary>The reinforcement windows of the profile in force (clash numbers). The tutorial and the classic profile keep 4 and 8.</summary>
        public static int[] ReinforcementTicks => V2 ? V2ReinforcementTicks : ClassicReinforcementTicks;
        public static float ClashSeconds => V2 ? V2ClashSeconds : ClassicClashSeconds;

        /// <summary>Ruleset scalars (default 1.0, no behaviour change): unit HP and unit damage multipliers applied ONLY inside the V2 battle engine (not to card data, not to the tutorial; the 1-12 display scale is unchanged). VS sweeps them (2.0 / 2.5 and 0.70 / 0.85).
        /// Anything that sets them MUST restore them.</summary>
        public static float UnitHpMultiplier => V2 ? _v2UnitHpMultiplier : 1f;
        public static float UnitDamageMultiplier => V2 ? _v2UnitDamageMultiplier : 1f;
        public static void SetV2Scalars(float unitHpMultiplier, float unitDamageMultiplier) { _v2UnitHpMultiplier = unitHpMultiplier > 0f ? unitHpMultiplier : 1f; _v2UnitDamageMultiplier = unitDamageMultiplier > 0f ? unitDamageMultiplier : 1f; }

        /// <summary>floor(value * multiplier + 0.5), never below 1 for a positive value; the value itself when the multiplier is 1 (so the default changes nothing).</summary>
        public static int ScaleUnitValue(int value, float multiplier)
        {
            if (value <= 0 || multiplier == 1f) return value;
            int scaled = (int)System.Math.Floor((double)value * multiplier + 0.5);
            return scaled < 1 ? 1 : scaled;
        }
        public static int ScaleUnitHp(int hp) => ScaleUnitValue(hp, UnitHpMultiplier);
        public static int ScaleUnitDamage(int attack) => ScaleUnitValue(attack, UnitDamageMultiplier);

        /// <summary>The share (0-1) of the full siege damage in force on a clash: 1 outside V2; in V2 linear from V2SiegeRampStartFraction at the siege start to 1 at V2SiegeRampFullClash.</summary>
        public static float SiegeRamp(int tick)
        {
            if (!V2) return 1f;
            if (_v2SiegeRampSteps != null) return Mathf.Clamp01(_v2SiegeRampSteps[Mathf.Clamp(tick - _v2SiegeStart, 0, _v2SiegeRampSteps.Length - 1)]);
            if (tick <= _v2SiegeStart) return V2SiegeRampStartFraction;
            if (tick >= V2SiegeRampFullClash) return 1f;
            return V2SiegeRampStartFraction + (1f - V2SiegeRampStartFraction) * (tick - _v2SiegeStart) / (float)(V2SiegeRampFullClash - _v2SiegeStart);
        }

        /// <summary>True while the adaptive-length profile is in force.</summary>
        public static bool AdaptiveLength => _adaptive;

        /// <summary>Switches the profile. The Runtime attestation check (BattleAttestationVerifier) reads BattleController.MaxCombatTicks, so it follows at once; the separate Pure verifier assembly cannot be referenced from here and is switched by its host with PureBattleAttestationVerifier.UseAdaptiveCap.</summary>
        public static void SetAdaptiveLength(bool on) { _adaptive = on; }

        public static int HardCap => V2 ? V2HardCap : _adaptive ? AdaptiveHardCap : ClassicHardCap;
        public static int OvertimeStart => V2 ? _v2OvertimeStart : _adaptive ? AdaptiveOvertimeStart : ClassicOvertimeStart;
        public static int LateOvertimeStart => V2 ? _v2LateOvertimeStart : _adaptive ? AdaptiveLateOvertimeStart : ClassicLateOvertimeStart;
        public static int SiegeStart => V2 ? _v2SiegeStart : _adaptive ? AdaptiveSiegeStart : ClassicSiegeStart;

        /// <summary>The tick the resolver is handed for a clash: with the adaptive profile, when NEITHER side has a living unit the overtime start tick at least, so the siege and the overtime multiplier begin at once (VS spec section 7, the empty-board ramp). Classic: unchanged.</summary>
        public static int ResolverTick(int tick, bool neitherSideHasLivingUnits) => _adaptive && neitherSideHasLivingUnits ? System.Math.Max(tick, OvertimeStart) : tick;
    }
}
