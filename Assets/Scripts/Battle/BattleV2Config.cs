using System;
using System.Collections.Generic;
using MyriadOfDragons.AI;
using MyriadOfDragons.Cards;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// P2496 (CC14 / BS P2494, docs/BATTLE_V2_FROZEN_CONFIG_2026-11-25.md): the FROZEN Battle V2 numeric configuration as DATA (Config/battle_v2_chapters.json). Per chapter and band (normal / boss): the enemy book, the symmetric unit scalars, the ENEMY-ONLY
    /// unit Health and damage multipliers, the Avatar overflow multiplier, the opening-board cap and the refill schedule of the enemy, and the sponge cap of the adaptive Avatar-HP search. It applies ONLY under the V2 geometry (BattleRules.V2): the tutorial, the classic
    /// geometry and every match that never calls <see cref="ApplyForMatch"/> keep their present behaviour (every static below is neutral by default and each use site also checks BattleRules.V2).
    /// The numbers are the cells VS measured (P2459 / P2473 / P2486 / P2488 / P2492 / P2493 hooks); the data file is the single place to read or change them.
    /// </summary>
    public static class BattleV2Config
    {
        public const string ResourcePath = "Config/battle_v2_chapters";

        [Serializable] public sealed class ExtraJson { public int clash; public int add; }
        [Serializable] public sealed class RefillJson { public int count; public bool cardOffsetAfterStart; public ExtraJson[] extra = new ExtraJson[0]; }
        [Serializable] public sealed class StageRuleJson { public int upToStage; public float enemyUnitDamageMultiplier; public int startUnits; public int[] refillClashes = new int[0]; }
        [Serializable]
        public sealed class BandJson
        {
            public int chapter; public bool boss; public string book;
            public float unitHpScalar = 1f, unitDamageScalar = 1f, enemyUnitHpMultiplier = 1f, enemyUnitDamageMultiplier = 1f, avatarOverflowMultiplier = 1f;
            public int spongeCapMultiple;
            public RefillJson refill = new RefillJson();
            public StageRuleJson[] stages = new StageRuleJson[0];
        }
        [Serializable]
        public sealed class FileJson
        {
            public int version; public int siegeStart; public float[] siegeRamp = new float[0]; public int adaptiveTargetClashes;
            public BandJson[] bands = new BandJson[0];
        }

        /// <summary>One band resolved for one stage (the stage rule applied over the band).</summary>
        public sealed class Resolved
        {
            public int Chapter; public bool Boss; public string Book;
            public float UnitHpScalar, UnitDamageScalar, EnemyUnitHpMultiplier, EnemyUnitDamageMultiplier, AvatarOverflowMultiplier;
            public int SpongeCapMultiple, StartUnits, RefillCount; public int[] RefillClashes; public bool CardOffsetAfterStart; public Dictionary<int, int> Extra;
        }

        private static FileJson _file; private static bool _loaded;
        /// <summary>The band resolved by the last <see cref="ApplyForMatch"/> (null when none applies); for tests and the HUD.</summary>
        public static Resolved Active { get; private set; }

        // ---------------- reading ----------------

        public static FileJson Current
        {
            get
            {
                if (_loaded) return _file;
                _loaded = true;
                try { TextAsset t = Resources.Load<TextAsset>(ResourcePath); _file = t == null ? null : JsonUtility.FromJson<FileJson>(t.text); } catch (Exception) { _file = null; }
                return _file;
            }
        }

        public static void SetFileTextForTests(string json)
        {
            _loaded = true;
            try { _file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileJson>(json); } catch (Exception) { _file = null; }
        }
        public static void ResetCacheForTests() { _file = null; _loaded = false; }

        /// <summary>The adaptive dry-run target (clashes) of the file, 38 by the freeze; null when the file is missing.</summary>
        public static int? AdaptiveTargetClashes { get { FileJson f = Current; return f != null && f.adaptiveTargetClashes > 0 ? f.adaptiveTargetClashes : (int?)null; } }

        // ---------------- validation ----------------

        /// <summary>The problems of a file (empty = valid): known chapters 1-4, each band once, the book equal to the chapter book, positive multipliers, an overflow in 0..1.5, refill clashes strictly increasing inside the cap, at most 3 arrivals a wave, a sponge cap 1..50.</summary>
        public static IReadOnlyList<string> Validate(FileJson f)
        {
            var p = new List<string>();
            if (f == null) { p.Add("the file is missing or unreadable"); return p; }
            if (f.siegeStart < 1 || f.siegeStart > BattleRules.V2HardCap) p.Add("siegeStart " + f.siegeStart + " is outside 1.." + BattleRules.V2HardCap);
            float prevRamp = 0f;
            if (f.siegeRamp == null || f.siegeRamp.Length == 0) p.Add("siegeRamp is empty");
            else foreach (float r in f.siegeRamp) { if (r < 0f || r > 1f || r < prevRamp) p.Add("siegeRamp must be non-decreasing in 0..1"); prevRamp = r; }
            if (f.adaptiveTargetClashes < AdaptiveEnemyHp.V2WindowMin || f.adaptiveTargetClashes > AdaptiveEnemyHp.V2WindowMax) p.Add("adaptiveTargetClashes " + f.adaptiveTargetClashes + " is outside the window " + AdaptiveEnemyHp.V2WindowMin + ".." + AdaptiveEnemyHp.V2WindowMax);
            if (f.bands == null || f.bands.Length == 0) { p.Add("no bands"); return p; }
            var seen = new HashSet<string>();
            foreach (BandJson b in f.bands)
            {
                if (b == null) { p.Add("a band is missing"); continue; }
                string label = "chapter " + b.chapter + (b.boss ? " boss" : " normal");
                if (b.chapter < 1 || b.chapter > 4) p.Add(label + ": unknown chapter");
                if (!seen.Add(b.chapter + (b.boss ? "b" : "n"))) p.Add(label + ": listed twice");
                if (b.chapter == 4 && b.boss) p.Add(label + ": chapter 4 has no boss");
                AIDifficultyTier expected = SoloAIScalingSystem.TierForChapter(Math.Max(1, Math.Min(4, b.chapter)));
                if (!Enum.TryParse(b.book, out AIDifficultyTier book) || book != expected) p.Add(label + ": the book must be " + expected + " (the chapter book), not " + b.book);
                foreach ((string name, float v) in new[] { ("unitHpScalar", b.unitHpScalar), ("unitDamageScalar", b.unitDamageScalar), ("enemyUnitHpMultiplier", b.enemyUnitHpMultiplier), ("enemyUnitDamageMultiplier", b.enemyUnitDamageMultiplier) })
                    if (v <= 0f || v > 10f) p.Add(label + ": " + name + " " + v + " is outside (0, 10]");
                if (b.avatarOverflowMultiplier <= 0f || b.avatarOverflowMultiplier > 1.5f) p.Add(label + ": avatarOverflowMultiplier " + b.avatarOverflowMultiplier + " is outside (0, 1.5]");
                if (b.spongeCapMultiple < 1 || b.spongeCapMultiple > 50) p.Add(label + ": spongeCapMultiple " + b.spongeCapMultiple + " is outside 1..50");
                if (b.refill != null && b.refill.count < 0) p.Add(label + ": a negative refill count");
                int lastUpTo = 0;
                if (b.stages == null || b.stages.Length == 0) p.Add(label + ": no stage rule (one rule with upToStage 99 is the minimum)");
                else foreach (StageRuleJson s in b.stages)
                {
                    if (s == null) { p.Add(label + ": a stage rule is missing"); continue; }
                    if (s.upToStage <= lastUpTo) p.Add(label + ": stage rules must have increasing upToStage (" + s.upToStage + " after " + lastUpTo + ")");
                    lastUpTo = Math.Max(lastUpTo, s.upToStage);
                    if (s.enemyUnitDamageMultiplier < 0f || s.enemyUnitDamageMultiplier > 10f) p.Add(label + ": a stage damage multiplier outside 0..10");
                    if (s.startUnits < 0 || s.startUnits > 9) p.Add(label + ": startUnits " + s.startUnits + " is outside 0..9");
                    int last = 0; int perWaveMax = (b.refill != null ? b.refill.count : 0);
                    if (s.refillClashes != null)
                        foreach (int c in s.refillClashes)
                        {
                            if (c <= last) p.Add(label + ": refill clash " + c + " is not after " + last);
                            if (c < 1 || c > BattleRules.V2HardCap) p.Add(label + ": refill clash " + c + " is outside 1.." + BattleRules.V2HardCap);
                            last = Math.Max(last, c);
                            int n = perWaveMax + ExtraAt(b.refill, c);
                            if (n < 1 || n > EnemyTrickle.MaxArrivalsPerWave) p.Add(label + ": " + n + " arrivals at clash " + c + " (1.." + EnemyTrickle.MaxArrivalsPerWave + ")");
                        }
                }
                if (lastUpTo < 99) p.Add(label + ": the last stage rule must reach upToStage 99 (every stage of the chapter)");
            }
            return p;
        }

        private static int ExtraAt(RefillJson r, int clash)
        {
            int n = 0; if (r != null && r.extra != null) foreach (ExtraJson e in r.extra) if (e != null && e.clash == clash) n += e.add;
            return n;
        }

        // ---------------- lookup ----------------

        public static int StageNumber(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return 0;
            int dash = stageId.IndexOf('-');
            return dash >= 0 && int.TryParse(stageId.Substring(dash + 1), out int n) ? n : 0;
        }

        public static bool IsBossStage(string stageId)
        {
            MyriadOfDragons.UI.CampaignStageData st = string.IsNullOrEmpty(stageId) ? null : MyriadOfDragons.UI.CampaignMapPresenter.GetStageForTests(stageId);
            return st != null && st.isBoss;
        }

        /// <summary>The band of a stage: its chapter (1-4) and kind; an unknown chapter (or no stage) takes the chapter 3 values; a chapter 4 boss takes the chapter 3 boss values (chapter 4 has none). Null when the file is missing.</summary>
        public static Resolved BandFor(string stageId, bool? isBoss = null)
        {
            FileJson f = Current; if (f == null || f.bands == null) return null;
            int chapter = SoloAIScalingSystem.ChapterOfStage(stageId);
            bool boss = isBoss ?? IsBossStage(stageId);
            if (chapter < 1 || chapter > 4) chapter = 3;
            BandJson b = Find(f, chapter, boss);
            if (b == null && boss) b = Find(f, 3, true);
            if (b == null) b = Find(f, chapter, false) ?? Find(f, 3, false);
            if (b == null) return null;
            int n = StageNumber(stageId);
            StageRuleJson rule = null;
            if (b.stages != null) foreach (StageRuleJson s in b.stages) if (s != null && s.upToStage >= n) { rule = s; break; }
            var r = new Resolved
            {
                Chapter = b.chapter, Boss = b.boss, Book = b.book, UnitHpScalar = b.unitHpScalar, UnitDamageScalar = b.unitDamageScalar, EnemyUnitHpMultiplier = b.enemyUnitHpMultiplier,
                EnemyUnitDamageMultiplier = rule != null && rule.enemyUnitDamageMultiplier > 0f ? rule.enemyUnitDamageMultiplier : b.enemyUnitDamageMultiplier, AvatarOverflowMultiplier = b.avatarOverflowMultiplier,
                SpongeCapMultiple = StageCapOverride(stageId) ?? b.spongeCapMultiple, StartUnits = rule != null ? rule.startUnits : 0, RefillCount = b.refill != null ? b.refill.count : 0,
                RefillClashes = rule != null && rule.refillClashes != null ? (int[])rule.refillClashes.Clone() : new int[0], CardOffsetAfterStart = b.refill != null && b.refill.cardOffsetAfterStart, Extra = new Dictionary<int, int>()
            };
            if (b.refill != null && b.refill.extra != null) foreach (ExtraJson e in b.refill.extra) if (e != null) r.Extra[e.clash] = (r.Extra.TryGetValue(e.clash, out int have) ? have : 0) + e.add;
            return r;
        }

        /// <summary>P2639: the per-stage sponge cap multiple of a beta_stage_data row (a positive spongeCapMultiple); null = the row has none = the band-wide value stays.</summary>
        private static int? StageCapOverride(string stageId)
        {
            BetaStageRow row = string.IsNullOrEmpty(stageId) ? null : BetaStageData.Stage(stageId);
            return row != null && row.spongeCapMultiple > 0 ? row.spongeCapMultiple : (int?)null;
        }

        private static BandJson Find(FileJson f, int chapter, bool boss)
        {
            foreach (BandJson b in f.bands) if (b != null && b.chapter == chapter && b.boss == boss) return b;
            return null;
        }

        /// <summary>The sponge cap (a multiple of the tier Avatar HP) of a stage under V2; null when the file or the band is missing (the adaptive search then keeps its shipped ceiling).</summary>
        public static int? SpongeCapMultiple(string stageId) => BattleRules.V2 && Active != null ? Active.SpongeCapMultiple : (int?)null;      // only for a match whose band was applied (ApplyForMatch): a bare dry run in a test keeps the shipped ceiling

        // ---------------- applying ----------------

        /// <summary>Neutral values everywhere: what the classic geometry, the tutorial and PvP see.</summary>
        public static void Reset()
        {
            Active = null;
            BattleCardInstance.EnemyUnitHpMultiplier = 1f;
            LaneBattleResolver.EnemyUnitDamageMultiplier = 1f; LaneBattleResolver.AvatarOverflowScale = 1f;
            MyriadOfDragons.AI.SimpleAIOpponent.StartUnitsCap = 0;
            BattleRules.SetV2Scalars(1f, 1f);
        }

        /// <summary>Applies the band of <paramref name="stageId"/> for the match about to start: only under the V2 geometry (BattleRules.V2); otherwise everything is reset to neutral. Call AFTER BattleRules.SetV2 and BEFORE the match is built and before the adaptive dry run, so the dry run and the live fight share these statics.</summary>
        public static Resolved ApplyForMatch(string stageId, bool? isBoss = null)
        {
            Reset();
            if (!BattleRules.V2) return null;
            FileJson f = Current; Resolved r = BandFor(stageId, isBoss);
            if (f == null || r == null) return null;
            BattleRules.SetV2Scalars(r.UnitHpScalar, r.UnitDamageScalar);
            BattleRules.SetV2SiegeStart(f.siegeStart); BattleRules.SetV2SiegeRampSteps(f.siegeRamp);
            BattleCardInstance.EnemyUnitHpMultiplier = r.EnemyUnitHpMultiplier;
            LaneBattleResolver.EnemyUnitDamageMultiplier = r.EnemyUnitDamageMultiplier; LaneBattleResolver.AvatarOverflowScale = r.AvatarOverflowMultiplier;
            MyriadOfDragons.AI.SimpleAIOpponent.StartUnitsCap = r.StartUnits;
            Active = r;
            return r;
        }

        // ---------------- the refill schedule ----------------

        /// <summary>The V2 refill schedule of a stage: the band's clashes with <c>count</c> cards each (plus the extras), taken from the stage's own enemy deck in authored order and cycling (after the opening units in chapter 1), replacing the shipped waves; a boss second wave is kept. Returns the shipped schedule when no band applies, the stage has no deck or the band has no refill.</summary>
        public static TrickleSchedule TransformSchedule(string stageId, TrickleSchedule shipped)
        {
            if (!BattleRules.V2 || Active == null) return shipped;      // only for a match whose band was applied
            Resolved r = BandFor(stageId);
            if (r == null || r.RefillClashes.Length == 0 || r.RefillCount + MaxExtra(r) <= 0) return shipped;
            MyriadOfDragons.UI.CampaignStageData st = string.IsNullOrEmpty(stageId) ? null : MyriadOfDragons.UI.CampaignMapPresenter.GetStageForTests(stageId);
            string[] deck = st != null && st.enemyDeckCardIds != null && st.enemyDeckCardIds.Length > 0 ? st.enemyDeckCardIds : null;
            if (deck == null) return shipped;
            int offset = r.CardOffsetAfterStart ? r.StartUnits : 0, k = 0;
            var waves = new List<TrickleWaveDef>();
            foreach (int clash in r.RefillClashes)
            {
                int n = r.RefillCount + (r.Extra.TryGetValue(clash, out int add) ? add : 0);
                var arr = new List<TrickleArrivalDef>();
                for (int i = 0; i < n; i++) { arr.Add(new TrickleArrivalDef { CardId = deck[(offset + k) % deck.Length] }); k++; }
                waves.Add(new TrickleWaveDef { Clash = clash, Arrivals = arr.ToArray() });
            }
            return new TrickleSchedule { StageId = stageId, Waves = waves.ToArray(), Second = shipped != null ? shipped.Second : null };
        }

        private static int MaxExtra(Resolved r) { int m = 0; foreach (int v in r.Extra.Values) m = Math.Max(m, v); return m; }
    }
}
