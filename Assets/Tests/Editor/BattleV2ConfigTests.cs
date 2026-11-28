using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2496: the frozen Battle V2 configuration as data (Config/battle_v2_chapters.json, BattleV2Config). Relationships, not the measured numbers (those are in the data file and the spec): the file reads and validates, each band applies its multipliers to a built enemy
    /// unit and to a refill arrival, the overflow multiplier scales BOTH Avatars, the sponge cap blocks the adaptive search and flags, the classic geometry and the tutorial are untouched, and a seeded fight replays identically.
    /// </summary>
    public class BattleV2ConfigTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy Eco = new BattleController.MatchEconomy(60, 60, 100000);

        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset()
        {
            BattleRulesTestIsolation.Reset(); BattleV2Config.ResetCacheForTests(); BattleV2Config.Reset();
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = null; AdaptiveEnemyHp.FaultInjectionForTests = null;
        }

        private CardDatabase Db() { var go = new GameObject("ConfigDb"); _spawned.Add(go); go.AddComponent<CardDatabase>().Initialize(); return CardDatabase.Instance; }

        private BattleController NewFight(CardDatabase db, string stageId, int seed, out List<string> resolved)
        {
            BattleRules.SetV2(true); BattleV2Config.ApplyForMatch(stageId);
            var go = new GameObject("ConfigFight") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
            List<Card> enemyDeck = stage.enemyDeckCardIds.Select(db.GetCard).ToList(), playerDeck = new[] { "warrior", "bunny", "forest" }.Select(db.GetCard).ToList();
            c.StartMatch(playerDeck, enemyDeck, Eco, Eco, 1, null, null, AIDifficultyTier.Novice, seed, seed);
            c.SetTrickleSchedule(EnemyTrickle.ForStage(stageId));
            var seen = new List<string>(); resolved = seen; c.TrickleCardResolver = id => { seen.Add(id); return db.GetCard(id); };
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back };
            for (int i = 0; i < 3; i++) { Card card = c.PlayerState.Hand.FirstOrDefault(h => h.Id == playerDeck[i].Id); if (card != null) c.TryPlayCard(c.PlayerState, card, lanes[i]); }
            SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
            Assert.IsTrue(c.ConfirmFormation(), "the formation is accepted");
            return c;
        }

        private static string RunToEnd(BattleController c)
        {
            while (c.Phase == BattlePhase.Combat && c.TickCount < BattleController.MaxCombatTicks) c.AdvanceCombatTick();
            return string.Join("|", c.Phase, c.TickCount, c.PlayerState.AvatarHealth, c.EnemyState.AvatarHealth, c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count), c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count));
        }

        // ---------------- the file ----------------

        [Test]
        public void TheFile_Reads_AndValidates_AndTheBooksAreTheChapterBooks_AndChapterFourHasNoBoss()
        {
            BattleV2Config.FileJson f = BattleV2Config.Current;
            Assert.IsNotNull(f, "Config/battle_v2_chapters.json loads");
            Assert.IsEmpty(BattleV2Config.Validate(f), string.Join("; ", BattleV2Config.Validate(f)));
            foreach (BattleV2Config.BandJson b in f.bands) Assert.AreEqual(SoloAIScalingSystem.TierForChapter(b.chapter).ToString(), b.book, "chapter " + b.chapter + ": the chapter book");
            Assert.IsFalse(f.bands.Any(b => b.chapter == 4 && b.boss), "chapter 4 has no boss in the data");
            Assert.AreEqual(f.adaptiveTargetClashes, BattleV2Config.AdaptiveTargetClashes);
            Assert.GreaterOrEqual(f.adaptiveTargetClashes, AdaptiveEnemyHp.V2WindowMin); Assert.LessOrEqual(f.adaptiveTargetClashes, AdaptiveEnemyHp.V2WindowMax);
            foreach (int chapter in new[] { 1, 2, 3 })
            {
                BattleV2Config.BandJson n = f.bands.First(b => b.chapter == chapter && !b.boss), bo = f.bands.First(b => b.chapter == chapter && b.boss);
                Assert.GreaterOrEqual(bo.spongeCapMultiple, n.spongeCapMultiple, "a boss may have a looser sponge cap, never a tighter one (chapter " + chapter + ")");
                Assert.GreaterOrEqual(bo.enemyUnitHpMultiplier, n.enemyUnitHpMultiplier, "a boss has at least the normal enemy Health (chapter " + chapter + ")");
            }
        }

        [Test]
        public void TheValidator_RejectsABrokenFile_AndAnUnknownChapterTakesChapterThree_AndAChapterFourBossTakesTheChapterThreeBoss()
        {
            BattleV2Config.FileJson good = JsonUtility.FromJson<BattleV2Config.FileJson>(JsonUtility.ToJson(BattleV2Config.Current));
            var dupe = JsonUtility.FromJson<BattleV2Config.FileJson>(JsonUtility.ToJson(good)); dupe.bands = dupe.bands.Concat(new[] { dupe.bands[0] }).ToArray();
            Assert.IsNotEmpty(BattleV2Config.Validate(dupe), "a band listed twice");
            var book = JsonUtility.FromJson<BattleV2Config.FileJson>(JsonUtility.ToJson(good)); book.bands[2].book = "Novice";
            Assert.IsNotEmpty(BattleV2Config.Validate(book), "the book must be the chapter book");
            var bad = JsonUtility.FromJson<BattleV2Config.FileJson>(JsonUtility.ToJson(good)); bad.bands[0].avatarOverflowMultiplier = 0f;
            Assert.IsNotEmpty(BattleV2Config.Validate(bad), "an overflow multiplier of 0");
            var four = JsonUtility.FromJson<BattleV2Config.FileJson>(JsonUtility.ToJson(good)); four.bands[four.bands.Length - 1].boss = true;
            Assert.IsNotEmpty(BattleV2Config.Validate(four), "chapter 4 has no boss");
            Assert.IsNotEmpty(BattleV2Config.Validate(null));

            BattleV2Config.Resolved unknown = BattleV2Config.BandFor("9-1", false), three = BattleV2Config.BandFor("3-5", false), none = BattleV2Config.BandFor(null, false);
            Assert.AreEqual(three.EnemyUnitHpMultiplier, unknown.EnemyUnitHpMultiplier, "an unknown chapter takes the chapter 3 values"); Assert.AreEqual(3, none.Chapter);
            BattleV2Config.Resolved fourBoss = BattleV2Config.BandFor("4-9", true), threeBoss = BattleV2Config.BandFor("3-10", true);
            Assert.AreEqual(threeBoss.EnemyUnitHpMultiplier, fourBoss.EnemyUnitHpMultiplier, "a chapter 4 boss takes the chapter 3 boss template"); Assert.IsTrue(fourBoss.Boss);
        }

        // ---------------- the application ----------------

        [Test]
        public void EachBand_AppliesItsMultipliers_ToABuiltEnemyUnit_AndNeverToAPlayerUnit()
        {
            CardDatabase db = Db(); Card card = db.GetCard("warrior");
            foreach (string stage in new[] { "1-5", "1-12", "2-5", "2-21", "3-5", "3-30", "4-5" })
            {
                BattleRules.SetV2(true);
                BattleV2Config.Resolved r = BattleV2Config.ApplyForMatch(stage); Assert.IsNotNull(r, stage);
                Assert.AreEqual(r.EnemyUnitHpMultiplier, BattleCardInstance.EnemyUnitHpMultiplier, stage); Assert.AreEqual(r.EnemyUnitDamageMultiplier, LaneBattleResolver.EnemyUnitDamageMultiplier, stage); Assert.AreEqual(r.AvatarOverflowMultiplier, LaneBattleResolver.AvatarOverflowScale, stage);
                Assert.AreEqual(r.UnitHpScalar, BattleRules.UnitHpMultiplier, stage + ": the symmetric scalar"); Assert.AreEqual(34, BattleRules.SiegeStart, stage + ": the frozen siege start");
                var enemy = new BattleCardInstance(card, false, 0, 0); var player = new BattleCardInstance(card, true, 0, 0);
                int symmetric = BattleRules.ScaleUnitHp(card.Health);
                Assert.AreEqual(symmetric, player.MaxHealth, stage + ": a player unit gets the symmetric scalar only");
                Assert.AreEqual(Math.Max(1, (int)Math.Round(symmetric * r.EnemyUnitHpMultiplier, MidpointRounding.AwayFromZero)), enemy.MaxHealth, stage + ": an enemy unit gets the enemy-only multiplier on top");
                Assert.AreEqual(enemy.MaxHealth, enemy.CurrentHealth);
            }
        }

        [Test]
        public void TheRefill_FollowsTheBand_ForEveryStageKind_AndEveryArrivalIsAnEnemyDeckCard()
        {
            BattleRules.SetV2(true);
            foreach (string stage in new[] { "1-5", "1-9", "1-11", "1-12", "2-5", "2-21", "3-5", "3-30" })
            {
                BattleV2Config.Resolved r = BattleV2Config.ApplyForMatch(stage);
                TrickleSchedule s = EnemyTrickle.ForStage(stage); string[] deck = CampaignMapPresenter.GetStageForTests(stage).enemyDeckCardIds;
                CollectionAssert.AreEqual(r.RefillClashes, s.Waves.Select(w => w.Clash).ToArray(), stage + ": the waves are the band clashes");
                foreach (TrickleWaveDef w in s.Waves) { Assert.AreEqual(r.RefillCount + (r.Extra.TryGetValue(w.Clash, out int add) ? add : 0), w.Arrivals.Length, stage + " clash " + w.Clash); Assert.IsTrue(w.Arrivals.All(a => deck.Contains(a.CardId)), stage + ": cards come from the stage deck"); }
                Assert.IsEmpty(EnemyTrickle.Validate(s, r.Boss, BattleRules.V2HardCap, id => true, r.RefillClashes.Length), stage + ": the extended validator accepts the band schedule: " + string.Join("; ", EnemyTrickle.Validate(s, r.Boss, BattleRules.V2HardCap, id => true, r.RefillClashes.Length)));
            }
            BattleV2Config.ApplyForMatch("2-5"); TrickleSchedule two = EnemyTrickle.ForStage("2-5");
            CollectionAssert.AreEqual(new[] { 8, 16, 24, 32 }, two.Waves.Select(w => w.Clash).ToArray()); Assert.IsTrue(two.Waves.All(w => w.Arrivals.Length == 2), "chapters 2-4: +2 at 8, 16, 24 and 32");
            BattleV2Config.ApplyForMatch("1-5"); TrickleSchedule one = EnemyTrickle.ForStage("1-5");
            Assert.AreEqual(1, one.Waves.First(w => w.Clash == 4).Arrivals.Length); Assert.AreEqual(2, one.Waves.First(w => w.Clash == 8).Arrivals.Length, "chapter 1: one extra card at clash 8"); Assert.AreEqual(2, one.Waves.First(w => w.Clash == 12).Arrivals.Length, "and at clash 12");
            Assert.IsNotEmpty(EnemyTrickle.Validate(two, false, BattleRules.V2HardCap, id => true), "the LOCKED rule (2 waves for a non-boss) still rejects the band schedule when no override is given");
        }

        [Test]
        public void TheArrivals_AreBuiltWithTheEnemyMultiplier_ThroughTheRealController()
        {
            CardDatabase db = Db();
            BattleController c = NewFight(db, "2-5", 77, out List<string> resolved);
            int startUnits = c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null));
            for (int i = 0; i < 9 && c.Phase == BattlePhase.Combat; i++) c.AdvanceCombatTick();
            Assert.GreaterOrEqual(resolved.Count, 2, "the two cards of clash 8 were asked for");
            float mult = BattleCardInstance.EnemyUnitHpMultiplier; int checkedUnits = 0;
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                foreach (BattleCardInstance u in c.EnemyState.Lanes[lane].Cards)
                {
                    if (u == null) continue;
                    int expected = Math.Max(1, (int)Math.Round((BattleRules.ScaleUnitHp(u.Definition.Health) + RepositionRules.LaneHealthBonusFor(lane)) * mult, MidpointRounding.AwayFromZero));
                    Assert.AreEqual(expected, u.MaxHealth, lane + " " + u.Definition.Id + ": the opening units and the arrivals carry the multiplier"); checkedUnits++;
                }
            Assert.Greater(checkedUnits, 0); Assert.GreaterOrEqual(checkedUnits + 0, 1);
            Assert.GreaterOrEqual(startUnits, 1);
        }

        // ---------------- the overflow scalar ----------------

        private (int toPlayer, int toEnemy) OneClashOverflow(CardDatabase db, float scale)
        {
            BattleRules.SetV2(true); BattleV2Config.Reset(); LaneBattleResolver.AvatarOverflowScale = scale;
            var go = new GameObject("OverflowFight") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController c = go.AddComponent<BattleController>();
            var p = new List<Card> { db.GetCard("warrior") }; var e = new List<Card> { db.GetCard("warrior") };
            c.StartMatch(p, e, Eco, Eco, 1, null, null, AIDifficultyTier.Novice, 5, 5);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand.First(), Lane.Front), "player Front");
            Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand.First(), Lane.Middle), "enemy Middle: the two units never meet, both Avatars take the overflow");
            Assert.IsTrue(c.ConfirmFormation());
            int p0 = c.PlayerState.AvatarHealth, e0 = c.EnemyState.AvatarHealth;
            c.AdvanceCombatTick();
            return (p0 - c.PlayerState.AvatarHealth, e0 - c.EnemyState.AvatarHealth);
        }

        [Test]
        public void TheOverflowMultiplier_ScalesBothAvatars()
        {
            CardDatabase db = Db();
            (int p1, int e1) = OneClashOverflow(db, 1f); (int pHalf, int eHalf) = OneClashOverflow(db, 0.5f);
            Assert.Greater(p1, 0, "the enemy overflows the player Avatar"); Assert.Greater(e1, 0, "the player overflows the enemy Avatar");
            Assert.AreEqual((int)Math.Round(p1 * 0.5, MidpointRounding.AwayFromZero), pHalf, "the player Avatar takes the scaled overflow"); Assert.AreEqual((int)Math.Round(e1 * 0.5, MidpointRounding.AwayFromZero), eHalf, "and so does the enemy Avatar (the multiplier is symmetric, as measured)");
        }

        // ---------------- the sponge cap ----------------

        private AdaptiveEnemyHp.Snapshot Snap(string stage, bool isBoss, CardDatabase db)
        {
            List<Card> player = Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "p" + i, name = "p" + i, art_file = "p.png", element = "Andras", type = i % 2 == 0 ? "warrior" : "knight", rarity = 3, attack = 4, health = 4 })).ToList();
            List<Card> enemy = Enumerable.Range(0, 10).Select(i => Card.FromData(new CardData { id = "e" + i, name = "e" + i, art_file = "e.png", element = "Andras", type = i % 2 == 0 ? "warrior" : "knight", rarity = 3, attack = 4, health = 4 })).ToList();
            var go = new GameObject("ConfigAdaptiveLive") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
            BattleController live = go.AddComponent<BattleController>();
            live.StartMatch(player, enemy, new BattleController.MatchEconomy(60, 60, 300), new BattleController.MatchEconomy(60, 60, 400), 1, null, null, AIDifficultyTier.Novice, 22, 11);
            live.EnableMirroredEnemySpellsForPvE(); live.DealFormationHand(live.PlayerState); live.DealFormationHand(live.EnemyState);
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back }; int next = 0, placed = 0;
            foreach (Card card in live.PlayerState.Hand.ToList()) { if (placed >= 9) break; for (int k = 0; k < 3; k++) { Lane ln = lanes[(next + k) % 3]; if (live.TryPlayCard(live.PlayerState, card, ln)) { next = (next + k + 1) % 3; placed++; break; } } }
            return AdaptiveEnemyHp.Capture(live, stage, isBoss, player, enemy, new BattleController.MatchEconomy(60, 60, 300), new BattleController.MatchEconomy(60, 60, 400), 1, null, null, AIDifficultyTier.Novice, AIArchetype.Balanced);
        }

        [Test]
        public void TheSpongeCap_BlocksTheSearch_AndFlagsTheWindow_AndIsNeverRaised()
        {
            CardDatabase db = Db();
            BattleRules.SetV2(true); BattleV2Config.ApplyForMatch("1-5");
            Assert.AreEqual(8, BattleV2Config.SpongeCapMultiple("1-5"), "the chapter 1 normal cap of the file"); int normalCap = BattleV2Config.SpongeCapMultiple("1-5").Value;
            AdaptiveEnemyHp.Snapshot snap = Snap("1-5", false, db);
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = o => 1000000f;      // a probe so weak an enemy that the first guess is far above the cap
            AdaptiveEnemyHp.Result r = AdaptiveEnemyHp.Compute(snap);
            Assert.LessOrEqual(r.Hp0, Math.Max(snap.TierHp, normalCap * snap.TierHp), "the first guess is clamped to the cap"); Assert.LessOrEqual(r.EnemyMaxHp, Math.Max(snap.TierHp, normalCap * snap.TierHp), "and no later step raises the HP above it");

            // a cap of 1 x the tier HP cannot hold a 36-40 clash fight: the result is the best attempt, FLAGGED, never raised
            string text = Resources.Load<TextAsset>(BattleV2Config.ResourcePath).text.Replace("\"spongeCapMultiple\": 8", "\"spongeCapMultiple\": 1");
            BattleV2Config.SetFileTextForTests(text); BattleV2Config.ApplyForMatch("1-5"); Assert.AreEqual(1, BattleV2Config.SpongeCapMultiple("1-5"));
            AdaptiveEnemyHp.ProbeOutputOverrideForTests = null;
            AdaptiveEnemyHp.Result tight = AdaptiveEnemyHp.Compute(Snap("1-5", false, db));
            Assert.LessOrEqual(tight.EnemyMaxHp, Math.Max(AdaptiveEnemyHp.MinEnemyHp, tight.TierHp), "the HP never exceeds cap x tier HP (or the floor)");
            Assert.IsTrue(tight.Flagged || AdaptiveEnemyHp.InWindow(tight.ValidationWon, tight.ValidationClashes, tight.WindowMin, tight.WindowMax), "if the cap blocks the window the result carries a flag: " + tight);
            if (tight.Flagged) Assert.AreEqual(AdaptiveEnemyHp.FlagOutOfWindow, tight.Flag, "the existing V2_OUT_OF_WINDOW flag");
        }

        // ---------------- what must stay untouched ----------------

        [Test]
        public void TheClassicGeometry_AndTheTutorial_AreUntouched()
        {
            CardDatabase db = Db(); Card card = db.GetCard("warrior");
            BattleRules.SetV2(false);
            Assert.IsNull(BattleV2Config.ApplyForMatch("2-5"), "the classic geometry applies nothing");
            Assert.AreEqual(1f, BattleCardInstance.EnemyUnitHpMultiplier); Assert.AreEqual(1f, LaneBattleResolver.EnemyUnitDamageMultiplier); Assert.AreEqual(1f, LaneBattleResolver.AvatarOverflowScale); Assert.AreEqual(1f, BattleRules.UnitHpMultiplier); Assert.AreEqual(0, SimpleAIOpponent.StartUnitsCap);
            Assert.AreEqual(2, EnemyTrickle.ForStage("1-5").Waves.Length, "the shipped schedule (2 waves) is what a classic match gets");
            // the tutorial: the V2 RULES on, the classic geometry: BattleRules.V2 is false, so even leftover statics change nothing
            BattleRules.SetV2Geometry(false); BattleRules.SetV2Rules(true);
            BattleCardInstance.EnemyUnitHpMultiplier = 4f; LaneBattleResolver.EnemyUnitDamageMultiplier = 0.5f; LaneBattleResolver.AvatarOverflowScale = 0.3f;
            Assert.AreEqual(card.Health, new BattleCardInstance(card, false, 0, 0).MaxHealth, "an enemy unit in the tutorial geometry keeps its Health");
            Assert.IsNull(BattleV2Config.ApplyForMatch("1-1"), "the tutorial start applies nothing"); Assert.AreEqual(1f, BattleCardInstance.EnemyUnitHpMultiplier, "and resets what was left over");
            Assert.AreEqual(2, EnemyTrickle.ForStage("1-4").Waves.Length);
        }

        [Test]
        public void ASeededFight_ReplaysIdentically_UnderTheFrozenBand()
        {
            CardDatabase db = Db();
            string a = RunToEnd(NewFight(db, "2-5", 1234, out _)), b = RunToEnd(NewFight(db, "2-5", 1234, out _));
            Assert.AreEqual(a, b, "the same seed and the same band give the same result twice");
            string c1 = RunToEnd(NewFight(db, "1-5", 99, out _)), c2 = RunToEnd(NewFight(db, "1-5", 99, out _));
            Assert.AreEqual(c1, c2, "chapter 1 normal replays identically too");
        }
    }
}
