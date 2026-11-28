using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>One Campaign stage row of the beta data (Config/beta_stage_data.json): its board template, flags and the target number of clashes (final table v10, version A).</summary>
    [Serializable] public class BetaStageRow { public string stageId; public string bandTemplate; public bool isMajor, isBoss, wave2; public int targetClashes; /** CR-1988 (P2136): the enemy skill level of the stage: 0 = no enemy skills, 1 to 3 = that level, -1 (the value of a row that does not carry the field) = the old behaviour, the chapter. */ public int enemySkillLevel = -1; /** P2639: optional per-stage sponge cap multiple (a multiple of the tier Avatar HP); 0 = the row does not carry it = the band-wide value of battle_v2_chapters.json. */ public int spongeCapMultiple; }

    /// <summary>One deterministic tutorial encounter. The enemy Avatar HP is CONFIG (the 40/48/56 values are proposals until VS verifies them under HP x2.5), never code.</summary>
    [Serializable] public class BetaTutorialEncounter { public string stageId; public int enemyAvatarHp; public int seed; public int expectedClashesMin, expectedClashesMax; public int enemyCardAttackPercent, enemyCardHealthPercent; public int enemyCardHealth; public int playerCardHealthPercent; public string[] playerDeployed; public string reserve; public string[] enemyDeck; }

    [Serializable] public class BetaStageDataFile { public BetaStageRow[] stages; public BetaTutorialEncounter[] tutorial; }

    /// <summary>
    /// CR-1988 (r6 step 5): reads Config/beta_stage_data.json (63 stage rows, 3 tutorial encounters). Pure parse and lookup; a missing or malformed file gives empty data, never throws. Nothing here changes a card stat or a campaign reward.
    /// </summary>
    public static class BetaStageData
    {
        public const int ExpectedStageCount = 63;
        public static readonly string[] Templates = { "ch1_c", "ch2", "ch3_c" };
        private static BetaStageDataFile _file; private static bool _loaded;

        public static BetaStageDataFile Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new BetaStageDataFile { stages = new BetaStageRow[0], tutorial = new BetaTutorialEncounter[0] };
            try
            {
                BetaStageDataFile f = JsonUtility.FromJson<BetaStageDataFile>(json);
                if (f == null) f = new BetaStageDataFile();
                if (f.stages == null) f.stages = new BetaStageRow[0];
                if (f.tutorial == null) f.tutorial = new BetaTutorialEncounter[0];
                MarkAbsentEnemySkillLevels(json, f);
                return f;
            }
            catch (Exception) { return new BetaStageDataFile { stages = new BetaStageRow[0], tutorial = new BetaTutorialEncounter[0] }; }
        }

        /// <summary>
        /// CR-1988 (P2136): JsonUtility cannot tell a missing field from an explicit 0, and a field initializer is not guaranteed for elements of an array. So a stage row whose JSON text does NOT contain the key "enemySkillLevel" is marked -1 here (= the old behaviour, the chapter);
        /// a row that carries the key, even with 0, keeps its value.
        /// </summary>
        private static void MarkAbsentEnemySkillLevels(string json, BetaStageDataFile f)
        {
            const string rowKey = "\"stageId\"";
            var starts = new List<int>(); int at = 0;
            while ((at = json.IndexOf(rowKey, at, StringComparison.Ordinal)) >= 0) { starts.Add(at); at += rowKey.Length; }
            for (int i = 0; i < f.stages.Length && i < starts.Count; i++)
            {
                int end = i + 1 < starts.Count ? starts[i + 1] : json.Length;
                if (f.stages[i] != null && json.IndexOf("\"enemySkillLevel\"", starts[i], end - starts[i], StringComparison.Ordinal) < 0) f.stages[i].enemySkillLevel = -1;
            }
        }

        public static BetaStageDataFile Current
        {
            get
            {
                if (_loaded) return _file;
                TextAsset t = Resources.Load<TextAsset>("Config/beta_stage_data");
                _file = Parse(t == null ? null : t.text); _loaded = true;
                return _file;
            }
        }

        public static void SetForTests(string json) { _file = Parse(json); _loaded = true; }
        public static void ResetForTests() { _file = null; _loaded = false; }

        /// <summary>
        /// CR-1988 (P2136): the enemy skill level of a Campaign stage: the file's value (0 = no enemy skills); a row without the field, an unlisted stage or no stage give the old behaviour: the chapter of the stage clamped to 1 to 3 (1 without a stage).
        /// </summary>
        public static int EnemySkillLevelFor(string stageId)
        {
            BetaStageRow r = string.IsNullOrEmpty(stageId) ? null : Stage(stageId);
            if (r != null && r.enemySkillLevel >= 0) return r.enemySkillLevel;
            return string.IsNullOrEmpty(stageId) ? 1 : Mathf.Clamp(MyriadOfDragons.AI.SoloAIScalingSystem.ChapterOfStage(stageId), 1, 3);
        }

        public static BetaStageRow Stage(string stageId) { foreach (BetaStageRow r in Current.stages) if (r != null && r.stageId == stageId) return r; return null; }
        /// <summary>The stage whose tutorial encounter carries a reserve card (the reinforcement lesson): only 1-3.</summary>
        public const string ReserveStage = "1-3";

        /// <summary>
        /// CR-1988 (P2028): the pure plan of one tutorial encounter built from the file: the enemy deck, the three deployed player cards, the optional reserve (null in 1-1 and 1-2), the fixed enemy Avatar HP and the integer seed.
        /// Returns null when the stage is not listed or a card id does not resolve. Nothing here reads a flag or a scene.
        /// </summary>
        public static TutorialEncounterPlan BuildTutorialPlan(string stageId, Func<string, MyriadOfDragons.Cards.Card> resolve)
        {
            BetaTutorialEncounter e = Tutorial(stageId);
            if (e == null || resolve == null || e.playerDeployed == null || e.enemyDeck == null) return null;
            var deployed = new List<MyriadOfDragons.Cards.Card>(); var enemy = new List<MyriadOfDragons.Cards.Card>();
            foreach (string id in e.playerDeployed) { var c = resolve(id); if (c == null) return null; deployed.Add(c); }
            foreach (string id in e.enemyDeck) { var c = resolve(id); if (c == null) return null; enemy.Add(c); }
            MyriadOfDragons.Cards.Card reserve = null;
            if (!string.IsNullOrEmpty(e.reserve)) { reserve = resolve(e.reserve); if (reserve == null) return null; }
            return new TutorialEncounterPlan(e.stageId, enemy, deployed, reserve, e.enemyAvatarHp, e.seed, e.expectedClashesMin, e.expectedClashesMax, e.enemyCardAttackPercent, e.enemyCardHealthPercent, e.enemyCardHealth, e.playerCardHealthPercent);
        }

        public static BetaTutorialEncounter Tutorial(string stageId) { foreach (BetaTutorialEncounter e in Current.tutorial) if (e != null && e.stageId == stageId) return e; return null; }

        /// <summary>The target number of clashes of a stage, or 0 when the stage is not listed.</summary>
        public static int TargetClashes(string stageId) { BetaStageRow r = Stage(stageId); return r == null ? 0 : r.targetClashes; }

        /// <summary>Problems of a data file (empty = valid): 63 unique rows in the three chapters, known templates, bosses and majors where the spec says, wave2 only on a boss, positive targets, tutorial encounters with a positive HP, three deployed cards and a reserve.</summary>
        public static IReadOnlyList<string> Validate(BetaStageDataFile f, Func<string, bool> cardExists)
        {
            var p = new List<string>();
            if (f == null || f.stages == null) { p.Add("no stage data"); return p; }
            if (f.stages.Length != ExpectedStageCount) p.Add("stage rows: " + f.stages.Length + ", expected " + ExpectedStageCount);
            var seen = new HashSet<string>(); int[] perChapter = new int[4];
            foreach (BetaStageRow r in f.stages)
            {
                if (r == null || string.IsNullOrEmpty(r.stageId)) { p.Add("a stage row has no id"); continue; }
                if (!seen.Add(r.stageId)) p.Add("duplicate stage " + r.stageId);
                string[] parts = r.stageId.Split('-'); int ch;
                if (parts.Length != 2 || !int.TryParse(parts[0], out ch) || ch < 1 || ch > 3) p.Add("bad stage id " + r.stageId); else perChapter[ch]++;
                if (Array.IndexOf(Templates, r.bandTemplate) < 0) p.Add(r.stageId + ": unknown template " + r.bandTemplate);
                if (r.targetClashes < 1) p.Add(r.stageId + ": target clashes " + r.targetClashes);
                if (r.wave2 && !r.isBoss) p.Add(r.stageId + ": wave2 on a non-boss stage");
                if (r.enemySkillLevel > 5) p.Add(r.stageId + ": enemy skill level " + r.enemySkillLevel + " (0 to 5)");
                bool bossId = r.stageId == "1-12" || r.stageId == "2-21" || r.stageId == "3-30";
                if (r.isBoss != bossId) p.Add(r.stageId + ": isBoss " + r.isBoss + " does not match the spec");
                bool majorId = r.stageId == "1-10" || r.stageId == "2-10" || r.stageId == "2-20" || r.stageId == "3-10" || r.stageId == "3-20";
                if (r.isMajor != majorId) p.Add(r.stageId + ": isMajor " + r.isMajor + " does not match the spec");
            }
            if (perChapter[1] != 12 || perChapter[2] != 21 || perChapter[3] != 30) p.Add("rows per chapter " + perChapter[1] + "/" + perChapter[2] + "/" + perChapter[3] + ", expected 12/21/30");
            if (f.tutorial == null || f.tutorial.Length != 3) p.Add("tutorial encounters: " + (f.tutorial == null ? 0 : f.tutorial.Length) + ", expected 3");
            else
                foreach (BetaTutorialEncounter e in f.tutorial)
                {
                    if (e == null) { p.Add("a tutorial encounter is missing"); continue; }
                    if (e.enemyAvatarHp < 1) p.Add(e.stageId + ": enemy Avatar HP " + e.enemyAvatarHp);
                    if (e.seed <= 0) p.Add(e.stageId + ": the seed must be a positive integer");
                    if (e.expectedClashesMin < 1 || e.expectedClashesMax < e.expectedClashesMin) p.Add(e.stageId + ": expected clashes " + e.expectedClashesMin + "-" + e.expectedClashesMax);
                    if (e.playerDeployed == null || e.playerDeployed.Length != 3) p.Add(e.stageId + ": the player deploys three cards");
                    if (e.stageId == ReserveStage ? string.IsNullOrEmpty(e.reserve) : !string.IsNullOrEmpty(e.reserve)) p.Add(e.stageId + (e.stageId == ReserveStage ? ": the reinforcement lesson needs its reserve card" : ": only " + ReserveStage + " has a reserve card"));
                    if (e.enemyDeck == null || e.enemyDeck.Length == 0) p.Add(e.stageId + ": no enemy deck");
                    if (cardExists != null)
                    {
                        var ids = new List<string>(); if (e.playerDeployed != null) ids.AddRange(e.playerDeployed); if (e.enemyDeck != null) ids.AddRange(e.enemyDeck); if (!string.IsNullOrEmpty(e.reserve)) ids.Add(e.reserve);      // CR-1988: a reserve only where authored
                        foreach (string id in ids) if (!cardExists(id)) p.Add(e.stageId + ": unknown card " + id);
                    }
                }
            return p;
        }
    }

    /// <summary>The pure plan of one tutorial encounter (CR-1988, P2028).</summary>
    public sealed class TutorialEncounterPlan
    {
        public readonly string StageId; public readonly IReadOnlyList<MyriadOfDragons.Cards.Card> EnemyDeck, PlayerDeployed; public readonly MyriadOfDragons.Cards.Card Reserve;
        public readonly int EnemyAvatarHp, Seed, ExpectedClashesMin, ExpectedClashesMax;
        public TutorialEncounterPlan(string stageId, IReadOnlyList<MyriadOfDragons.Cards.Card> enemyDeck, IReadOnlyList<MyriadOfDragons.Cards.Card> deployed, MyriadOfDragons.Cards.Card reserve, int hp, int seed, int min, int max, int enemyCardAttackPercent = 0, int enemyCardHealthPercent = 0, int enemyCardHealth = 0, int playerCardHealthPercent = 0)
        { StageId = stageId; EnemyDeck = enemyDeck; PlayerDeployed = deployed; Reserve = reserve; EnemyAvatarHp = hp; Seed = seed; ExpectedClashesMin = min; ExpectedClashesMax = max; EnemyCardAttackPercent = enemyCardAttackPercent > 0 ? enemyCardAttackPercent : 100; EnemyCardHealthPercent = enemyCardHealthPercent > 0 ? enemyCardHealthPercent : 100; EnemyCardHealth = enemyCardHealth > 0 ? enemyCardHealth : 0; PlayerCardHealthPercent = playerCardHealthPercent > 0 ? playerCardHealthPercent : 100; }
        /// <summary>Authored per-encounter scaling of the ENEMY cards fielded in this tutorial stage, in percent of their card data (100 = as authored). The card data itself is shared with the main game and is never touched: the percent is applied to the enemy's deployed units only.</summary>
        public readonly int EnemyCardAttackPercent = 100, EnemyCardHealthPercent = 100;
        /// <summary>P2461 (BS P2458): an ABSOLUTE Health for each enemy unit (0 = none; it wins over the percent), and the TEMPORARY tutorial protection of the player's PRE-PLACED starter squad in percent of its Health (100 = none). Both are applied to the BattleCardInstance of this tutorial battle only: never to Card data, the Collection, the Deck or a save.</summary>
        public readonly int EnemyCardHealth, PlayerCardHealthPercent = 100;
        /// <summary>True when the stage gives the starter squad temporary protection (the TUTORIAL AID badge shows only then).</summary>
        public bool HasPlayerAssist => PlayerCardHealthPercent > 100;
        /// <summary>P2461: scales the Health of the player units standing on the board NOW (call right after the authored squad is placed; a reserve still in the hand is never scaled). A no-op at 100.</summary>
        public void ApplyPlayerCardScaling(BattleController c)
        {
            if (c == null || PlayerCardHealthPercent == 100) return;
            foreach (LaneState lane in c.PlayerState.Lanes.Values)
                foreach (BattleCardInstance unit in lane.Cards) if (unit != null) unit.ScaleStatsPercent(100, PlayerCardHealthPercent);
        }
        /// <summary>Applies the authored enemy card percentages to the enemy units on the board (call once, after the enemy has deployed and before the formation is confirmed). A no-op at 100 / 100.</summary>
        public void ApplyEnemyCardScaling(BattleController c)
        {
            if (c == null || (EnemyCardAttackPercent == 100 && EnemyCardHealthPercent == 100 && EnemyCardHealth <= 0)) return;
            foreach (LaneState lane in c.EnemyState.Lanes.Values)
                foreach (BattleCardInstance unit in lane.Cards)
                {
                    if (unit == null) continue;
                    unit.ScaleStatsPercent(EnemyCardAttackPercent, EnemyCardHealthPercent);
                    if (EnemyCardHealth > 0) unit.SetHealthAbsolute(EnemyCardHealth);      // P2461: the absolute figure wins
                }
        }
        /// <summary>The same encounter with another seed (every authored field kept: the enemy and player scaling included). For the robustness runs.</summary>
        public TutorialEncounterPlan WithSeed(int seed) => new TutorialEncounterPlan(StageId, EnemyDeck, PlayerDeployed, Reserve, EnemyAvatarHp, seed, ExpectedClashesMin, ExpectedClashesMax, EnemyCardAttackPercent, EnemyCardHealthPercent, EnemyCardHealth, PlayerCardHealthPercent);
        /// <summary>The player's whole deck for the match: the three deployed cards, then the reserve when there is one.</summary>
        public List<MyriadOfDragons.Cards.Card> PlayerDeck() { var l = new List<MyriadOfDragons.Cards.Card>(PlayerDeployed); if (Reserve != null) l.Add(Reserve); return l; }
    }
}
