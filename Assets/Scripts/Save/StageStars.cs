using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>CR-251: what a campaign victory is judged on. <c>MatchResult</c> (frozen) carries victory, ticks and Avatar HP; it does NOT carry clashes lost or cards lost, so the presenter counts those per clash
    /// (see GameBootstrap.ShowClashEffects) and passes them here.</summary>
    public readonly struct StageStarInput
    {
        public readonly bool Victory; public readonly int PlayerHealth, PlayerMaxHealth, TicksTaken, ClashesLost, CardsLost;
        /// <summary>P2588: the stage's chapter (1-based) and boss flag, read by the Battle V2 rule only. Defaults (0, false) read as a normal chapter-2-or-later stage.</summary>
        public readonly int Chapter; public readonly bool IsBoss;
        public StageStarInput(bool victory, int playerHealth, int playerMaxHealth, int ticksTaken, int clashesLost, int cardsLost, int chapter = 0, bool isBoss = false)
        { Victory = victory; PlayerHealth = playerHealth; PlayerMaxHealth = playerMaxHealth; TicksTaken = ticksTaken; ClashesLost = clashesLost; CardsLost = cardsLost; Chapter = chapter; IsBoss = isBoss; }
    }

    /// <summary>The locked star rule (register, 2026-10-18): 1 = win; 2 = win, Avatar HP at least 50 percent, at most 4 clashes lost; 3 = win, HP at least 75 percent, at most 2 clashes lost, at most 2 cards lost,
    /// finished by clash 10 of 12. Plain code: no clock, no save.</summary>
    public static class StageStars
    {
        // "Clash lost" (counted by GameBootstrap.ShowClashEffects, CR-254): a lane's trade on one tick where THIS side's loss is the larger, where a side's loss is
        // (its defeated cards x 1000) + (its Avatar overflow damage). Cards lost = this side's defeated cards, summed over every tick of the match.
        /// <summary>P2588: one row of the Battle V2 star table. A limit of -1 means "no limit" for that condition. 1 star = any win; no tick condition.</summary>
        public readonly struct V2Tier
        {
            public readonly float Hp3; public readonly int Clashes3, Cards3; public readonly float Hp2; public readonly int Clashes2;
            public V2Tier(float hp3, int clashes3, int cards3, float hp2, int clashes2) { Hp3 = hp3; Clashes3 = clashes3; Cards3 = cards3; Hp2 = hp2; Clashes2 = clashes2; }
        }

        /// <summary>The ONLY place the V2 thresholds live: a tuning change edits this table, not the rule.</summary>
        public static readonly V2Tier NormalChapter1 = new V2Tier(0.60f, 10, 4, 0.30f, 26);
        public static readonly V2Tier NormalLater = new V2Tier(0.90f, 3, 4, 0.30f, 26);
        public static readonly V2Tier BossChapter1 = new V2Tier(0.40f, -1, -1, 0.30f, -1);
        public static readonly V2Tier BossLater = new V2Tier(0.70f, 8, 4, 0.30f, 28);

        public static V2Tier TierFor(int chapter, bool isBoss) => isBoss ? (chapter == 1 ? BossChapter1 : BossLater) : (chapter == 1 ? NormalChapter1 : NormalLater);

        private static bool Within(int value, int limit) => limit < 0 || value <= limit;

        public static int EvaluateV2(StageStarInput r)
        {
            if (!r.Victory) return 0;
            float hp = r.PlayerMaxHealth > 0 ? (float)r.PlayerHealth / r.PlayerMaxHealth : 0f;
            V2Tier t = TierFor(r.Chapter, r.IsBoss);
            if (hp >= t.Hp3 && Within(r.ClashesLost, t.Clashes3) && Within(r.CardsLost, t.Cards3)) return 3;
            if (hp >= t.Hp2 && Within(r.ClashesLost, t.Clashes2)) return 2;
            return 1;
        }

        public static int Evaluate(StageStarInput r)
        {
            if (!r.Victory) return 0;
            if (MyriadOfDragons.Battle.BattleRules.V2) return EvaluateV2(r);
            float hp = r.PlayerMaxHealth > 0 ? (float)r.PlayerHealth / r.PlayerMaxHealth : 0f;
            if (hp >= 0.75f && r.ClashesLost <= 2 && r.CardsLost <= 2 && r.TicksTaken <= 10) return 3;
            if (hp >= 0.50f && r.ClashesLost <= 4) return 2;
            return 1;
        }
    }

    /// <summary>bestStars per stage, in its own file (PlayerProfile is frozen). Only ever raised: max(previous, new). No reward is attached to improving stars.</summary>
    public static class StageStarsStore
    {
        [Serializable] private class Row { public string id; public int stars; }
        [Serializable] private class FileData { public List<Row> rows = new List<Row>(); }

        private static string PathFile => ActiveSlotPaths.FileIn("stage_stars.json");

        private static FileData Load()
        {
            try { if (File.Exists(PathFile)) { var d = JsonUtility.FromJson<FileData>(File.ReadAllText(PathFile)); if (d != null && d.rows != null) return d; } }
            catch (Exception) { }
            return new FileData();
        }

        public static int Best(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return 0;
            foreach (Row r in Load().rows) if (r.id == stageId) return r.stars;
            return 0;
        }

        /// <summary>CR-519: the stars a screen DISPLAYS: the stored best, but never fewer than 1 for a stage that is cleared (a clear before stars were recorded, or a stored 0, still earned its first star). The stored data and <see cref="Record"/> are unchanged.</summary>
        public static int DisplayBest(string stageId, bool cleared)
        {
            int best = Best(stageId);
            return cleared && best < 1 ? 1 : best;
        }

        /// <summary>Records a result and returns the stored best (max of old and new).</summary>
        public static int Record(string stageId, int stars)
        {
            if (string.IsNullOrEmpty(stageId) || stars <= 0) return Best(stageId);
            FileData d = Load();
            Row hit = d.rows.Find(x => x.id == stageId);
            if (hit == null) d.rows.Add(new Row { id = stageId, stars = stars });
            else if (stars > hit.stars) hit.stars = stars;
            try { Directory.CreateDirectory(ActiveSlotPaths.ActiveSlotDirectory()); File.WriteAllText(PathFile, JsonUtility.ToJson(d)); } catch (Exception) { }
            return Best(stageId);
        }
    }
}
