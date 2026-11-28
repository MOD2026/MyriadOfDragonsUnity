using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Cards;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// CR-1650 (P1650 stage B): adaptive enemy Avatar HP, from VS's spec docs/ADAPTIVE_ENEMY_HP_SPEC_2026-11-17.md. A plain, synchronous service: no coroutines, no UI. From a frozen <see cref="Snapshot"/> (taken once when Battle is pressed, formation placed) it runs ONE probe
    /// (measures the deck's damage per clash against a 100000 HP enemy), sets a first-guess HP, runs ONE full calibration battle, corrects once (factor clamped 0.5 to 2.0) and returns the HP and a diagnostic record. Any trouble returns the fallback HP with the reason.
    /// The dry runs use a temporary <see cref="BattleController"/> (never the live one) and the player's REAL placements. The statics a dry run touches (siege enabled and fraction, the pinned shuffle seed, the adaptive length profile) are saved and restored in a finally block.
    /// Behind the release flag adaptive_enemy_hp (default off): nothing here runs when the flag is off.
    /// </summary>
    public static class AdaptiveEnemyHp
    {
        /// <summary>Bump when the battle rules change, so a stale stored result is never reused.</summary>
        public const int RulesVersion = 1;

        public const float MinFactor = 0.5f, MaxFactor = 2f;
        /// <summary>CR-1988 (P2075): when the player LOSES the calibration battle the first guess hp0 was already too strong for this player, so the real enemy is EASIER: round(hp0 x this), never above the old fallback and never below the tier floor.</summary>
        public const float LostRunFactor = 0.5f;
        /// <summary>CR-1988 (P2098): the CAP of the lost-run rule: the enemy is never above round(this x the stage tier HP) (the tier HP is the same value for every chapter: the player starting HP x the stage tier ratio, 170 on chapter 1), so a lost dry run on a very strong first guess cannot give a wall.</summary>
        public const float LostRunCapFactor = 1.5f;
        /// <summary>CR-1988 (P2105): when the probe measured NO Avatar damage in its clashes (the player could not empty an enemy lane), the output is taken as this small positive number so the first guess is the floor and the real calibration battle decides. The old 3x/5x fallback is not for a probe that merely measured nothing.</summary>
        public const float NoDamageProbeOutput = 1f;
        public const int CeilMultiplier = 30, ProbeEnemyHp = 100000, ProbeClashes = 8, MinEnemyHp = 50;
        public const int StrikeCapPerSide = 2;      // the dry-run caster's cap on Avatar Strike casts (an assumption of this port; the harness policy takes it as a knob)

        // ---------------- targets and stars (spec section 3) ----------------

        public const string TargetsResource = "Config/stage_target_ticks";
        [Serializable] private sealed class TargetRow { public string stageId; public int target; }
        [Serializable] private sealed class TargetFile { public int chapterFallback = 19; public TargetRow[] stages = new TargetRow[0]; }
        private static Dictionary<string, int> _targets; private static int _chapterFallback = 19;

        /// <summary>The same table as the data file, in code (docs/ADAPTIVE_HP_STAGE_TARGETS_2026-11-17.md): used when the file is missing or unreadable, so the step never crashes.</summary>
        public static int HardCodedTarget(string stageId)
        {
            int chapter = SoloAIScalingSystem.ChapterOfStage(stageId);
            int n = 0; int dash = stageId == null ? -1 : stageId.IndexOf('-'); if (dash > 0) int.TryParse(stageId.Substring(dash + 1), out n);
            if (chapter == 1) return n == 12 ? 20 : n <= 1 ? 8 : n == 2 ? 9 : n <= 7 ? 10 : n <= 10 ? 11 : 12;
            if (chapter == 2) return n == 21 ? 20 : n <= 7 ? 14 : n <= 15 ? 15 : 16;
            if (chapter == 3) return n == 30 ? 24 : n <= 9 ? 18 : n <= 21 ? 19 : 20;
            return 19;
        }

        private static void EnsureTargets()
        {
            if (_targets != null) return;
            _targets = new Dictionary<string, int>();
            try
            {
                TextAsset ta = Resources.Load<TextAsset>(TargetsResource);
                TargetFile f = ta != null ? JsonUtility.FromJson<TargetFile>(ta.text) : null;
                if (f == null) return;
                if (f.chapterFallback > 0) _chapterFallback = f.chapterFallback;
                if (f.stages != null) foreach (TargetRow r in f.stages) if (r != null && !string.IsNullOrEmpty(r.stageId) && r.target > 0) _targets[r.stageId] = r.target;
            }
            catch (Exception) { _targets.Clear(); }
        }

        /// <summary>The target clashes of a stage: the data file, then the hard-coded table. Chapters above 3 use the chapter fallback.</summary>
        public static int TargetTicks(string stageId, bool isBoss)
        {
            EnsureTargets();
            if (stageId != null && _targets.TryGetValue(stageId, out int t)) return Mathf.Min(t, BattleRules.AdaptiveHardCap);
            return Mathf.Min(SoloAIScalingSystem.ChapterOfStage(stageId) > 3 ? _chapterFallback : HardCodedTarget(stageId), BattleRules.AdaptiveHardCap);
        }

        /// <summary>3 stars at target + 1 clashes or fewer, 2 at target + 3 or fewer (both thresholds clamped to the cap, 28), otherwise 1; a loss is 0.</summary>
        public static int Stars(bool won, int clashes, int targetTicks)
        {
            int cap = BattleRules.AdaptiveHardCap;
            return !won ? 0 : clashes <= Mathf.Min(targetTicks + 1, cap) ? 3 : clashes <= Mathf.Min(targetTicks + 3, cap) ? 2 : 1;
        }

        // ---------------- snapshot ----------------

        public sealed class Snapshot
        {
            public readonly string StageId;
            public readonly int TargetTicks, TierHp, FallbackHp, ShuffleSeed, MatchRngSeed, AvatarLevel, Version;
            public readonly bool IsBoss;
            public readonly IReadOnlyList<Card> PlayerDeck, EnemyDeck;
            public readonly IReadOnlyList<BattleController.Placement> PlayerPlacements;
            public readonly BattleController.MatchEconomy PlayerEconomy, EnemyEconomy;
            public readonly IReadOnlyCollection<string> UnlockedStageIds;
            public readonly IReadOnlyList<string> EquippedSpellIds;
            public readonly AIDifficultyTier? EnemyTier;
            public readonly AIArchetype Archetype;
            /// <summary>CR-1911: the pinned shuffle seed (PlayerBattleState.ShuffleSeedOverride) that was in force when the LIVE match shuffled its decks (null in production). A pinned seed wins over the explicit match seed and shuffles BOTH decks, so the dry run must run under the same pin or its hand differs from the live one.</summary>
            public readonly int? PinnedShuffleSeed;
            /// <summary>CR-1988 (r6, D1 = A): the stage id of the enemy trickle schedule of the LIVE match (empty = none). The dry run installs the same schedule, so it plays the same arrivals; frozen at lock-in with the rest of the snapshot.</summary>
            public readonly string TrickleStageId;
            public readonly Func<string, (int cardLevel, int skillLevel)> PlayerCardLevels; public readonly int EnemySkillLevel;      // CR-1700: the dry run fields the same card levels as the live match

            public Snapshot(string stageId, bool isBoss, int targetTicks, int tierHp, int fallbackHp, IEnumerable<Card> playerDeck, IEnumerable<Card> enemyDeck, int shuffleSeed, int matchRngSeed,
                IEnumerable<BattleController.Placement> playerPlacements, BattleController.MatchEconomy playerEconomy, BattleController.MatchEconomy enemyEconomy, int avatarLevel,
                IReadOnlyCollection<string> unlockedStageIds, IReadOnlyList<string> equippedSpellIds, AIDifficultyTier? enemyTier, AIArchetype archetype,
                Func<string, (int cardLevel, int skillLevel)> playerCardLevels = null, int enemySkillLevel = 0, int? pinnedShuffleSeed = null, string trickleStageId = null)
            {
                PinnedShuffleSeed = pinnedShuffleSeed; TrickleStageId = trickleStageId ?? string.Empty;
                PlayerCardLevels = playerCardLevels; EnemySkillLevel = enemySkillLevel;
                StageId = stageId; IsBoss = isBoss; TargetTicks = targetTicks; TierHp = tierHp; FallbackHp = fallbackHp; ShuffleSeed = shuffleSeed; MatchRngSeed = matchRngSeed; AvatarLevel = avatarLevel; Version = RulesVersion;
                PlayerDeck = (playerDeck ?? Enumerable.Empty<Card>()).ToList().AsReadOnly();
                EnemyDeck = (enemyDeck ?? Enumerable.Empty<Card>()).ToList().AsReadOnly();
                PlayerPlacements = (playerPlacements ?? Enumerable.Empty<BattleController.Placement>()).Where(p => p.Player).ToList().AsReadOnly();
                PlayerEconomy = playerEconomy; EnemyEconomy = enemyEconomy;
                UnlockedStageIds = unlockedStageIds; EquippedSpellIds = equippedSpellIds == null ? null : equippedSpellIds.ToList().AsReadOnly();
                EnemyTier = enemyTier; Archetype = archetype;
            }

            /// <summary>The same snapshot with another target (tests, and a stage retune), everything else identical.</summary>
            public Snapshot WithTarget(int targetTicks) => new Snapshot(StageId, IsBoss, targetTicks, TierHp, FallbackHp, PlayerDeck, EnemyDeck, ShuffleSeed, MatchRngSeed, PlayerPlacements, PlayerEconomy, EnemyEconomy,
                AvatarLevel, UnlockedStageIds, EquippedSpellIds, EnemyTier, Archetype, PlayerCardLevels, EnemySkillLevel, PinnedShuffleSeed, TrickleStageId);
        }

        /// <summary>Takes the frozen snapshot from the live match at the moment Battle is pressed (formation placed, before the enemy deploys). The decks are the lists the match was started with.</summary>
        public static Snapshot Capture(BattleController live, string stageId, bool isBoss, IEnumerable<Card> playerDeck, IEnumerable<Card> enemyDeck, BattleController.MatchEconomy playerEconomy,
            BattleController.MatchEconomy enemyEconomy, int avatarLevel, IReadOnlyCollection<string> unlockedStageIds, IReadOnlyList<string> equippedSpellIds, AIDifficultyTier? enemyTier, AIArchetype archetype)
        {
            int tierHp = SoloAIScalingSystem.TierHpForStage(playerEconomy.StartingAvatarHealth, stageId);
            int chapter = SoloAIScalingSystem.ChapterOfStage(stageId);
            int fallback = Mathf.Max(1, Mathf.RoundToInt(tierHp * (chapter <= 1 ? 3f : 5f)));
            return new Snapshot(stageId, isBoss, TargetTicks(stageId, isBoss), tierHp, fallback, playerDeck, enemyDeck, live.MatchShuffleSeed, live.MatchRngSeed, live.FormationPlacements,
                playerEconomy, enemyEconomy, avatarLevel, unlockedStageIds, equippedSpellIds, enemyTier, archetype, live.PlayerCardLevels, live.EnemySkillLevel, PlayerBattleState.ShuffleSeedOverride, live.TrickleSchedule != null ? live.TrickleSchedule.StageId : string.Empty);      // CR-1911: the pin of the live match, so the dry run draws the same hand
        }

        // ---------------- result ----------------

        public sealed class Result
        {
            public int EnemyMaxHp;
            public bool UsedFallback;
            public string Reason = "";          // why the fallback was used; empty otherwise
            public string Path = "";            // "adaptive" or "fallback"
            public float Output;                // damage to the enemy Avatar per clash, from the probe
            public int Hp0, CalibrationClashes, ProbeClashes, TierHp, FallbackHp, TargetTicks;
            public float Factor = 1f;
            public bool CalibrationHitCap, CalibrationStalled;
            /// <summary>CR-1988 (P2105): the probe saw no Avatar damage; the first guess was the floor.</summary>
            public bool ProbeMeasuredNoDamage;
            // ---- P2420 (Battle V2): the clash WINDOW the stage targets and what the dry run and the live fight did against it. A result outside the window is FLAGGED, never silently corrected.
            public bool V2; public int WindowMin, WindowMax, Iterations, ValidationClashes; public bool ValidationWon;
            /// <summary>The dry run could not land the fight inside the window (or could not run at all): the HP below is the best attempt (or the stage fallback) and this is the flag to read. Empty = fine.</summary>
            public string Flag = "";
            public bool Flagged => !string.IsNullOrEmpty(Flag);
            /// <summary>What the LIVE fight did (RecordLiveOutcome): its clashes, whether the player won, and whether that is outside the window.</summary>
            public int LiveClashes = -1; public bool LiveWon, LiveOutOfWindow;
            public override string ToString() => "path=" + Path + " hp=" + EnemyMaxHp + " tierHp=" + TierHp + " fallbackHp=" + FallbackHp + " target=" + TargetTicks + " output=" + Output.ToString("0.00") + " hp0=" + Hp0 +
                " calibClashes=" + CalibrationClashes + " factor=" + Factor.ToString("0.00") + (CalibrationHitCap ? " hitCap" : "") + (CalibrationStalled ? " stalled" : "") + (UsedFallback ? " reason=" + Reason : "")
                + (V2 ? " v2window=" + WindowMin + "-" + WindowMax + " iterations=" + Iterations + " validation=" + ValidationClashes + (ValidationWon ? "W" : "L") : "") + (Flagged ? " FLAG=" + Flag : "");
        }

        /// <summary>Test hook: invoked with "probe" and "calibration" just before each dry battle; a throw there exercises the exception fallback and the statics restore. Never set in production.</summary>
        public static Action<string> FaultInjectionForTests;
        /// <summary>CR-1988 (P2137): test seam only: called with the dry-run controller when a dry battle ends (null in production), so a test can read the enemy units the dry run really fielded (their skills).</summary>
        public static Action<BattleController> DryRunFinishedForTests;
        /// <summary>CR-1988 (P2078): test seam only: replaces the probe output so the "output &lt;= 0" branch can be driven (zero and negative); null in production.</summary>
        public static Func<float, float> ProbeOutputOverrideForTests;

        // ---------------- the algorithm ----------------

        // ---------------- Battle V2 (P2420, BS P2406-P2409): the dry run targets a CLASH WINDOW ----------------

        public const int V2TutorialWindowMin = 5, V2TutorialWindowMax = 7, V2WindowMin = 36, V2WindowMax = 40, V2ProbeClashes = 12, V2MaxIterations = 6;
        public const string FlagOutOfWindow = "V2_OUT_OF_WINDOW", FlagDryRunFailed = "V2_DRY_RUN_FAILED", FlagLiveOutOfWindow = "V2_LIVE_OUT_OF_WINDOW";

        /// <summary>True for the tutorial stages 1-1 to 1-3: they keep their authored data (not adaptive), and their window is 5-7 clashes.</summary>
        public static bool IsTutorialStage(string stageId) => stageId == "1-1" || stageId == "1-2" || stageId == "1-3";

        /// <summary>The clash window of a stage under V2: tutorial 5-7, every normal and boss stage 36-40.</summary>
        public static (int Min, int Max) V2Window(string stageId, bool isBoss) => IsTutorialStage(stageId) ? (V2TutorialWindowMin, V2TutorialWindowMax) : (V2WindowMin, V2WindowMax);

        public static bool InWindow(bool won, int clashes, int min, int max) => won && clashes >= min && clashes <= max;

        /// <summary>The live fight ended: record what it did against the window. Out of the window it is FLAGGED (and logged); the enemy HP is never raised again after the fact.</summary>
        public static bool RecordLiveOutcome(Result r, int clashes, bool won)
        {
            if (r == null || !r.V2) return true;
            r.LiveClashes = clashes; r.LiveWon = won; r.LiveOutOfWindow = !InWindow(won, clashes, r.WindowMin, r.WindowMax);
            if (r.LiveOutOfWindow)
            {
                if (r.Flag.IndexOf(FlagLiveOutOfWindow, StringComparison.Ordinal) < 0) r.Flag = string.IsNullOrEmpty(r.Flag) ? FlagLiveOutOfWindow : r.Flag + "," + FlagLiveOutOfWindow;
                Debug.LogWarning("[Adaptive] V2 live fight outside its window " + r.WindowMin + "-" + r.WindowMax + ": clashes=" + clashes + " won=" + won + " (flagged, hp not changed)");
            }
            return !r.LiveOutOfWindow;
        }

        /// <summary>The V2 algorithm: (a) the probe under the V2 rules measures the player's damage per clash with the player's REAL formation and policy, (b) a first-guess HP lands the fight in the middle of the window, (c) up to V2MaxIterations full fights
        /// under the V2 profile (cap 40) correct it, (d) the last fight IS the validation with the chosen HP, (e) a result still outside the window is FLAGGED with the best attempt; a probe that cannot run is a flagged fallback, never a silent one.</summary>
        private static Result ComputeV2(Snapshot s)
        {
            (int min, int max) = V2Window(s.StageId, s.IsBoss);
            int target = BattleV2Config.AdaptiveTargetClashes ?? (min + max) / 2;      // P2496: the frozen aim (38) from the data file; the window stays 36-40
            var r = new Result { V2 = true, WindowMin = min, WindowMax = max, TierHp = s.TierHp, FallbackHp = s.FallbackHp, TargetTicks = target };
            bool siegeOn = LaneBattleResolver.ExposedAvatarSiegeEnabled; float siegeFraction = LaneBattleResolver.ExposedAvatarSiegeFraction; int? shuffleOverride = PlayerBattleState.ShuffleSeedOverride;
            try
            {
                PlayerBattleState.ShuffleSeedOverride = s.PinnedShuffleSeed;
                LaneBattleResolver.ExposedAvatarSiegeFraction = 0f; LaneBattleResolver.ExposedAvatarSiegeEnabled = false;
                FaultInjectionForTests?.Invoke("probe");
                DryOutcome probe = Run(s, ProbeEnemyHp, V2ProbeClashes);
                LaneBattleResolver.ExposedAvatarSiegeEnabled = siegeOn; LaneBattleResolver.ExposedAvatarSiegeFraction = siegeFraction;
                r.ProbeClashes = probe.Clashes;
                if (!probe.Started) return FlagFallback(r, "probe did not start: " + probe.Note);
                if (probe.PlayerUnits == 0 || probe.EnemyUnits == 0) return FlagFallback(r, "no unit deployed on a side");
                r.Output = probe.Clashes > 0 ? (ProbeEnemyHp - probe.EnemyHpEnd) / (float)probe.Clashes : 0f;
                if (ProbeOutputOverrideForTests != null) r.Output = ProbeOutputOverrideForTests(r.Output);
                if (r.Output <= 0f) { r.ProbeMeasuredNoDamage = true; r.Reason = "probe measured no Avatar damage: first guess at the floor"; r.Output = NoDamageProbeOutput; }

                int sponge = BattleV2Config.SpongeCapMultiple(s.StageId) ?? CeilMultiplier;      // P2496: the sponge cap (a multiple of the tier HP): the search never picks a higher enemy Avatar HP; when it blocks the window the best attempt keeps the V2_OUT_OF_WINDOW flag
                int floor = Mathf.Max(MinEnemyHp, s.TierHp), ceil = Mathf.Max(floor, sponge * s.TierHp);
                float mid = target;
                int hp = Mathf.Clamp(Mathf.RoundToInt(mid * r.Output), floor, ceil); r.Hp0 = hp;
                int bestHp = hp; float bestDistance = float.MaxValue; DryOutcome best = default; bool bestKnown = false;
                for (int iteration = 1; iteration <= V2MaxIterations; iteration++)
                {
                    FaultInjectionForTests?.Invoke("calibration");
                    DryOutcome cal = Run(s, hp, BattleRules.HardCap);      // the V2 profile (cap 40), not the 28-clash adaptive one
                    r.Iterations = iteration;
                    if (!cal.Started) return FlagFallback(r, "calibration did not start: " + cal.Note);
                    bool won = cal.Ended && cal.PlayerWon; int clashes = Mathf.Max(1, cal.Clashes);
                    float gap = clashes < min ? min - clashes : clashes > max ? clashes - max : 0f;
                    float distance = won ? gap : 1000f + gap;
                    if (distance < bestDistance) { bestDistance = distance; bestHp = hp; best = cal; bestKnown = true; }
                    if (InWindow(won, clashes, min, max)) break;
                    int next;
                    if (!won) next = Mathf.Max(floor, Mathf.RoundToInt(hp * LostRunFactor));      // the player lost: the enemy was too strong: weaker, and run it again
                    else { r.Factor = Mathf.Clamp(mid / clashes, MinFactor, MaxFactor); next = Mathf.Clamp(Mathf.RoundToInt(hp * r.Factor), floor, ceil); }
                    if (next == hp) break;      // clamped: nothing left to try
                    hp = next;
                }
                r.EnemyMaxHp = bestHp; r.Path = "adaptive";
                if (bestKnown) { r.ValidationClashes = best.Clashes; r.ValidationWon = best.Ended && best.PlayerWon; r.CalibrationClashes = Mathf.Max(1, best.Clashes); r.CalibrationHitCap = best.Clashes >= BattleRules.HardCap; r.CalibrationStalled = best.MaxQuietRun >= 3; }
                if (!InWindow(r.ValidationWon, r.ValidationClashes, min, max))
                {
                    r.Flag = FlagOutOfWindow; r.Reason = "best attempt: clashes=" + r.ValidationClashes + " won=" + r.ValidationWon + " hp=" + bestHp + " (window " + min + "-" + max + ")";
                    Debug.LogWarning("[Adaptive] V2 stage " + s.StageId + " could not be landed inside " + min + "-" + max + " clashes: " + r.Reason);
                }
                return r;
            }
            catch (Exception e) { return FlagFallback(r, "exception: " + e.GetType().Name + " " + e.Message); }
            finally { LaneBattleResolver.ExposedAvatarSiegeEnabled = siegeOn; LaneBattleResolver.ExposedAvatarSiegeFraction = siegeFraction; PlayerBattleState.ShuffleSeedOverride = shuffleOverride; }
        }

        /// <summary>Battle V2: when the dry run cannot run, the stage fallback HP is used but the result is FLAGGED (never a silent fallback), and no 28-clash profile is involved.</summary>
        private static Result FlagFallback(Result r, string reason)
        {
            Result f = Fallback(r, reason); f.Flag = FlagDryRunFailed; Debug.LogWarning("[Adaptive] V2 dry run failed (" + reason + "): fallback hp " + f.EnemyMaxHp + ", flagged");
            return f;
        }

        public static Result Compute(Snapshot s)
        {
            if (s != null && BattleRules.V2 && s.PlayerDeck.Count > 0 && s.EnemyDeck.Count > 0) return ComputeV2(s);
            var r = new Result { TierHp = s != null ? s.TierHp : 0, FallbackHp = s != null ? s.FallbackHp : 0, TargetTicks = s != null ? s.TargetTicks : 0 };
            if (s == null) return Fallback(r, "no snapshot", 1);
            if (s.PlayerDeck.Count == 0) return Fallback(r, "player deck empty");
            if (s.EnemyDeck.Count == 0) return Fallback(r, "enemy deck empty");

            // save the statics a dry run touches; restored in finally, also when it throws
            bool siegeOn = LaneBattleResolver.ExposedAvatarSiegeEnabled; float siegeFraction = LaneBattleResolver.ExposedAvatarSiegeFraction;
            int? shuffleOverride = PlayerBattleState.ShuffleSeedOverride; bool adaptive = BattleRules.AdaptiveLength;
            try
            {
                BattleRules.SetAdaptiveLength(true);
                PlayerBattleState.ShuffleSeedOverride = s.PinnedShuffleSeed;      // CR-1911: the SAME shuffle rule as the live match: its pin if it had one (a pin beats the stored seed and shuffles both decks), otherwise the stored seeds. Clearing the pin made a pinned live match (every seeded test) draw a different hand, and the real placements could not be replayed

                // step 1: the probe (huge enemy HP, siege off, 8 clashes)
                LaneBattleResolver.ExposedAvatarSiegeFraction = 0f; LaneBattleResolver.ExposedAvatarSiegeEnabled = false;
                FaultInjectionForTests?.Invoke("probe");
                DryOutcome probe = Run(s, ProbeEnemyHp, ProbeClashes);
                LaneBattleResolver.ExposedAvatarSiegeEnabled = siegeOn; LaneBattleResolver.ExposedAvatarSiegeFraction = siegeFraction;
                r.ProbeClashes = probe.Clashes;
                if (!probe.Started) return Fallback(r, "probe did not start: " + probe.Note);
                if (probe.PlayerUnits == 0 || probe.EnemyUnits == 0) return Fallback(r, "no unit deployed on a side");
                if (probe.Clashes < 3 && probe.Ended) return Fallback(r, "probe ended before clash 3");
                r.Output = probe.Clashes > 0 ? (ProbeEnemyHp - probe.EnemyHpEnd) / (float)probe.Clashes : 0f;
                if (ProbeOutputOverrideForTests != null) r.Output = ProbeOutputOverrideForTests(r.Output);
                if (r.Output <= 0f)
                {
                    // CR-1988 (P2105): zero damage in >= 3 clashes is a MEASUREMENT (the enemy was too strong to open a lane in the probe), not a failure of the probe: it must not fall back to the generic 3x / 5x HP (510 on 1-4, harder than any computed value). The first guess becomes the floor and the calibration battle (won: correction; lost: the lost-run rule) decides.
                    r.ProbeMeasuredNoDamage = true; r.Reason = "probe measured no Avatar damage (clashes=" + probe.Clashes + ", ended=" + probe.Ended + ", playerUnits=" + probe.PlayerUnits + ", enemyUnits=" + probe.EnemyUnits + "): first guess at the floor";
                    r.Output = NoDamageProbeOutput;
                }

                // step 2: first guess
                int floor = Mathf.Max(MinEnemyHp, s.TierHp), ceil = Mathf.Max(floor, CeilMultiplier * s.TierHp);
                r.Hp0 = Mathf.Clamp(Mathf.RoundToInt(s.TargetTicks * r.Output), floor, ceil);

                // step 3: one calibration battle, full rules
                FaultInjectionForTests?.Invoke("calibration");
                DryOutcome cal = Run(s, r.Hp0, BattleRules.AdaptiveHardCap);
                if (!cal.Started) return Fallback(r, "calibration did not start: " + cal.Note);
                if (cal.Ended && !cal.PlayerWon)
                {
                    // CR-1988 (P2075): a lost dry run no longer jumps to the generic 3x / 5x fallback (which was harder than the computed value): hp0 was too strong, so the enemy is min(fallback, max(tier floor, round(hp0 x LostRunFactor)))
                    Result lost = Fallback(r, "player lost the calibration battle: easier enemy (hp0 x " + LostRunFactor + ")");
                    lost.EnemyMaxHp = Mathf.Max(floor, Mathf.Min(s.FallbackHp, Mathf.Min(Mathf.RoundToInt(r.Hp0 * LostRunFactor), Mathf.RoundToInt(LostRunCapFactor * s.TierHp))));      // CR-1988 (P2098): the three upper bounds first, the floor LAST so the result is never below it
                    return lost;
                }
                r.CalibrationClashes = Mathf.Max(1, cal.Clashes);
                r.CalibrationHitCap = cal.Clashes >= BattleRules.AdaptiveHardCap; r.CalibrationStalled = cal.MaxQuietRun >= 3;

                // step 4: one correction
                r.Factor = Mathf.Clamp(s.TargetTicks / (float)r.CalibrationClashes, MinFactor, MaxFactor);
                r.EnemyMaxHp = Mathf.Clamp(Mathf.RoundToInt(r.Hp0 * r.Factor), floor, ceil);
                r.Path = "adaptive";
                return r;
            }
            catch (Exception e)
            {
                return Fallback(r, "exception: " + e.GetType().Name + " " + e.Message);
            }
            finally
            {
                LaneBattleResolver.ExposedAvatarSiegeEnabled = siegeOn; LaneBattleResolver.ExposedAvatarSiegeFraction = siegeFraction;
                PlayerBattleState.ShuffleSeedOverride = shuffleOverride; BattleRules.SetAdaptiveLength(adaptive);
            }
        }

        private static Result Fallback(Result r, string reason, int hpIfNoSnapshot = 0)
        {
            r.UsedFallback = true; r.Reason = reason; r.Path = "fallback"; r.EnemyMaxHp = r.FallbackHp > 0 ? r.FallbackHp : hpIfNoSnapshot;
            return r;
        }

        /// <summary>Plays one full battle (cap 28, adaptive length rules, the same dry-run policies) with the given enemy HP and returns who won and how many clashes it lasted. For measuring (the length-near-target test) and tools; the statics are restored.</summary>
        public static (bool Won, int Clashes, bool Started) PlayFull(Snapshot s, int enemyHp)
        {
            bool adaptive = BattleRules.AdaptiveLength; int? pinned = PlayerBattleState.ShuffleSeedOverride; bool v2 = BattleRules.V2;
            try
            {
                if (!v2) BattleRules.SetAdaptiveLength(true);
                PlayerBattleState.ShuffleSeedOverride = s.PinnedShuffleSeed;      // CR-1911. P2420: under V2 the V2 profile (cap 40) stays in force
                DryOutcome o = Run(s, enemyHp, v2 ? BattleRules.HardCap : BattleRules.AdaptiveHardCap);
                return (o.PlayerWon, o.Clashes, o.Started);
            }
            finally { PlayerBattleState.ShuffleSeedOverride = pinned; BattleRules.SetAdaptiveLength(adaptive); }
        }

        // ---------------- one dry battle ----------------

        private struct DryOutcome { public bool Started, Ended, PlayerWon; public int Clashes, EnemyHpEnd, PlayerUnits, EnemyUnits, MaxQuietRun; public string Note; }

        private static DryOutcome Run(Snapshot s, int enemyHp, int maxClashes)
        {
            var o = new DryOutcome { Note = "" };
            var go = new GameObject("AdaptiveEnemyHpDryRun") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                BattleController c = go.AddComponent<BattleController>();
                bool ended = false, won = false;
                c.OnMatchEnded += w => { ended = true; won = w; };
                var enemyEconomy = new BattleController.MatchEconomy(s.EnemyEconomy.ResourceCap, s.EnemyEconomy.Turn1Resource, enemyHp);
                c.StartMatch(s.PlayerDeck.ToList(), s.EnemyDeck.ToList(), s.PlayerEconomy, enemyEconomy, s.AvatarLevel, s.UnlockedStageIds, s.EquippedSpellIds, s.EnemyTier, s.MatchRngSeed, s.ShuffleSeed);
                c.EnableMirroredEnemySpellsForPvE();
                c.SetTrickleSchedule(EnemyTrickle.ForStage(s.TrickleStageId));      // CR-1988: the dry run plays the same arrivals as the live match
                if (BattleController.IsUnscaledFirestormStage(s.StageId)) c.UseUnscaledEnemyFirestorm();      // CR-1988: the dry run plays the same tutorial Firestorm as the live match
                c.PlayerCardLevels = s.PlayerCardLevels; c.EnemySkillLevel = s.EnemySkillLevel;      // CR-1700
                c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);

                // the player's REAL placements, in the order they were made
                foreach (BattleController.Placement p in s.PlayerPlacements)
                {
                    Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == p.CardId);
                    if (card == null || !c.TryPlayCard(c.PlayerState, card, p.Lane)) { o.Note = "placement of " + p.CardId + " could not be replayed"; return o; }
                }
                SimpleAIOpponent.TakeTurn(c, s.Archetype);
                if (!c.ConfirmFormation()) { o.Note = "formation not accepted"; return o; }
                o.Started = true;
                o.PlayerUnits = c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count); o.EnemyUnits = c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count);

                int strikes = 0, quiet = 0, lastSig = Signature(c);
                while (!ended && c.Phase == BattlePhase.Combat && c.TickCount < maxClashes)
                {
                    c.AdvanceCombatTick();
                    int sig = Signature(c);
                    if (sig == lastSig) { quiet++; o.MaxQuietRun = Math.Max(o.MaxQuietRun, quiet); } else quiet = 0;
                    lastSig = sig;
                    if (ended || c.Phase != BattlePhase.Combat) break;
                    ApplyPlayerPolicy(c, ref strikes);
                }
                o.Ended = ended || c.Phase == BattlePhase.Resolved; o.PlayerWon = won; o.Clashes = c.TickCount; o.EnemyHpEnd = c.EnemyState.AvatarHealth;
                DryRunFinishedForTests?.Invoke(c);
                return o;
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>CR-1830: the dry-run player's turn between two clashes: reinforce at the windows (clashes 4 and 8) and cast the best ready spell (the HumanLike policy). Public so a test can play a REAL match with the very policy the HP was calibrated on (the spec's residual risk is a player who plays differently).</summary>
        public static void ApplyPlayerPolicy(BattleController c, ref int strikesCast)
        {
            if (c == null || c.Phase != BattlePhase.Combat) return;
            if (c.IsReinforcementWindowOpen) Reinforce(c);
            if (SelectHumanLike(c, strikesCast, out int spell, out Lane lane) && c.TryCastSpell(spell, lane, out _) && c.Spellbook[spell].Effect == SpellEffect.AvatarStrike) strikesCast++;
        }

        /// <summary>A cheap fingerprint of the board and both Avatars: unchanged across a clash = a quiet clash (the stall measure).</summary>
        private static int Signature(BattleController c)
        {
            unchecked
            {
                int h = c.PlayerState.AvatarHealth * 31 + c.EnemyState.AvatarHealth;
                foreach (PlayerBattleState side in new[] { c.PlayerState, c.EnemyState })
                    foreach (LaneState l in side.Lanes.Values) foreach (BattleCardInstance u in l.Cards) h = h * 17 + (u.IsAlive ? u.CurrentHealth + 1 : 0);
                return h;
            }
        }

        /// <summary>Clashes 4 and 8: the strongest affordable card (Attack + Health) into the first lane with room.</summary>
        private static void Reinforce(BattleController c)
        {
            Card best = null;
            foreach (Card card in c.PlayerState.Hand)
                if (card.ResourceCost <= c.PlayerState.Resource && (best == null || card.Attack + card.Health > best.Attack + best.Health)) best = card;
            if (best == null) return;
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                if (c.PlayerState.Lanes[lane].HasRoomFor(best)) { c.TryDeployReinforcement(best, lane); return; }
        }

        // ---------------- the dry-run caster: the harness HumanLike policy (BattleRedesignPolicies.SelectHumanLike), ported ----------------

        private static bool SelectHumanLike(BattleController c, int strikesCast, out int spellIndex, out Lane lane)
        {
            spellIndex = -1; lane = Lane.Front; double best = 0;
            List<AvatarSpell> book = c.Spellbook;
            for (int i = 0; i < book.Count; i++)
            {
                AvatarSpell spell = book[i];
                if (!spell.IsOffCooldown || (!BattleRules.V2Rules && spell.EnergyCost > c.Energy)) continue;      // P2411: no Energy under Battle V2
                if (BattleRules.V2Rules && spell.Effect == SpellEffect.AvatarStrike && c.PlayerState.AvatarStrikesCast >= BattleRules.V2MaxStrikesPerSide) continue;
                foreach (Lane target in new[] { Lane.Front, Lane.Middle, Lane.Back })
                {
                    double score = Score(spell, target, c.TickCount, c.PlayerState, c.EnemyState, strikesCast);
                    if (score > best + 1e-9) { best = score; spellIndex = i; lane = target; }
                }
            }
            return spellIndex >= 0;
        }

        private static double Score(AvatarSpell spell, Lane target, int completedClashes, PlayerBattleState self, PlayerBattleState other, int strikesCast)
        {
            switch (spell.Effect)
            {
                case SpellEffect.AvatarStrike:
                    if (target != Lane.Front) return 0;
                    if (completedClashes < BattleController.MinimumCombatTickForAvatarStrike || strikesCast >= StrikeCapPerSide) return 0;
                    return spell.Magnitude / (double)LaneBattleResolver.AvatarDamageMultiplier + (spell.Magnitude >= other.AvatarHealth ? 100 : 0);
                case SpellEffect.LaneDamage:
                    return DamageScore(other, target, spell.UnitMagnitude);
                case SpellEffect.CrossLaneDamage:
                {
                    double total = DamageScore(other, target, spell.UnitMagnitude);
                    foreach (Lane adjacent in RepositionRules.AdjacentLanes(target)) total += DamageScore(other, adjacent, spell.UnitSecondaryMagnitude);
                    return total;
                }
                case SpellEffect.AllLaneDamage:
                    return target != Lane.Front ? 0 : other.Lanes.Keys.Sum(l => DamageScore(other, l, spell.UnitMagnitude));
                case SpellEffect.LaneHeal:
                    return self.Lanes[target].Cards.Where(u => u.IsAlive).Sum(u => Math.Min(spell.UnitMagnitude, Math.Max(0, u.MaxHealth - u.CurrentHealth)));
                case SpellEffect.LaneShield:
                {
                    int units = self.Lanes[target].Cards.Count(u => u.IsAlive);
                    int incoming = other.Lanes[target].Cards.Where(u => u.IsAlive).Sum(u => u.Attack);
                    return units > 0 && incoming > 0 ? Math.Min(spell.UnitMagnitude, incoming) * 0.5 * units : 0;
                }
                case SpellEffect.LaneAttackBuff:
                    return spell.Magnitude * self.Lanes[target].Cards.Count(u => u.IsAlive) * 0.6;
                case SpellEffect.AllLaneAttackBuff:
                    return target != Lane.Front ? 0 : spell.Magnitude * self.Lanes.Values.Sum(l => l.Cards.Count(u => u.IsAlive)) * 0.6;
                default:
                    return 0;      // draw, reposition, silence, cleanse, dispel, vulnerability: never chosen (as in the harness)
            }
        }

        private static double DamageScore(PlayerBattleState defender, Lane lane, int magnitude)
        {
            List<BattleCardInstance> units = defender.Lanes[lane].Cards.Where(u => u.IsAlive).ToList();
            if (units.Count == 0) return magnitude;
            double score = 0;
            foreach (BattleCardInstance u in units)
            {
                int dealt = Math.Min(Math.Max(0, magnitude - u.Shield), u.CurrentHealth);      // the harness also subtracts a per-card ward; not modelled here
                score += dealt;
                if (dealt >= u.CurrentHealth) score += u.Attack + 1;
            }
            return score;
        }
    }
}
