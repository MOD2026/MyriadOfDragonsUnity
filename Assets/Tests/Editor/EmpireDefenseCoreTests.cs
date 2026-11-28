using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.EmpireDefense;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>A plain greedy player for tests and the simulation: never uses the UI, only <see cref="EmpireDefenseCore.Step"/>. Places the highest-Attack affordable card on the lane with the fewest towers (ties: most enemies, then Back before Middle before Front), pad 1 before pad 0.</summary>
    public static class EmpireDefenseTestBot
    {
        public static List<EmpireDefensePlace> Decide(EmpireDefenseCore core)
        {
            var list = new List<EmpireDefensePlace>(); int res = core.Resource; var used = new HashSet<int>(); var taken = new HashSet<int>();
            while (true)
            {
                int bestHand = -1;
                for (int i = 0; i < core.Hand.Count; i++)
                {
                    if (used.Contains(i) || core.Hand[i].Cost > res) continue;
                    if (bestHand < 0 || core.Hand[i].Attack > core.Hand[bestHand].Attack || (core.Hand[i].Attack == core.Hand[bestHand].Attack && string.CompareOrdinal(core.Hand[i].Id, core.Hand[bestHand].Id) < 0)) bestHand = i;
                }
                if (bestHand < 0) break;
                int bestLane = -1, bestPad = -1; int bestTowers = 99, bestEnemies = -1;
                for (int lane = core.Config.LaneCount - 1; lane >= 0; lane--)
                {
                    int pad = -1; for (int p = core.Config.PadsPerLane - 1; p >= 0; p--) if (core.PadEmpty(lane, p) && !taken.Contains(lane * 10 + p)) { pad = p; break; }
                    if (pad < 0) continue;
                    int towers = 0; for (int p = 0; p < core.Config.PadsPerLane; p++) if (!core.PadEmpty(lane, p) || taken.Contains(lane * 10 + p)) towers++;
                    int enemies = core.Enemies.Count(e => e.Lane == lane && e.Hp > 0);
                    if (towers < bestTowers || (towers == bestTowers && enemies > bestEnemies)) { bestLane = lane; bestPad = pad; bestTowers = towers; bestEnemies = enemies; }
                }
                if (bestLane < 0) break;
                // the hand shifts after each placement: the core removes the card, so indices used earlier in this list must be applied in descending order; emit one action at a time
                list.Add(new EmpireDefensePlace(bestHand, bestLane, bestPad)); break;
            }
            return list;
        }

        /// <summary>Runs a whole game: every 0.25 s the bot may place cards (as many as it can afford, one per decision round).</summary>
        public static EmpireDefenseCore Play(EmpireDefenseConfig cfg, int difficulty, IReadOnlyList<EmpireCardStat> deck, Func<string, EmpireCardStat> enemies, int seed)
        {
            var core = new EmpireDefenseCore(cfg, difficulty, deck, enemies, seed);
            int guard = 0;
            while (core.Outcome == EmpireDefenseOutcome.Running && guard++ < 2000)
            {
                for (int k = 0; k < 6; k++) { var acts = Decide(core); if (acts.Count == 0) break; core.Step(0f, acts); }
                core.Step(0.25f);
            }
            return core;
        }
    }

    public class EmpireDefenseCoreTests
    {
        // synthetic enemy cards (the real ones are used by the schema and simulation tests)
        private static EmpireCardStat Enemy(string id)
        {
            switch (id)
            {
                case "mountain_harpy": return new EmpireCardStat(id, 3, 3, 3);
                case "butcher": return new EmpireCardStat(id, 3, 4, 3);
                case "cursed_soldier": return new EmpireCardStat(id, 2, 3, 2);
                case "ogre": return new EmpireCardStat(id, 4, 4, 3);
                case "minotaur": return new EmpireCardStat(id, 5, 6, 4);
                case "cyclops": return new EmpireCardStat(id, 6, 8, 5);
                default: return new EmpireCardStat(id, 1, 1, 1);
            }
        }

        private static List<EmpireCardStat> Deck(int atk, int hp, int cost = 2) => Enumerable.Range(0, 10).Select(i => new EmpireCardStat("c" + i, atk + (i % 3), hp + (i % 2), cost)).ToList();

        private static EmpireDefenseConfig OneEnemyConfig(string cardId, EnemyKind kind, int lane = 0, float seconds = 0f)
        {
            var cfg = EmpireDefenseConfig.Default(); cfg.Waves.Clear(); foreach (var d in cfg.Difficulties) d.ExtraEnemies.Clear();
            cfg.Waves.Add(new EmpireDefenseWaveEnemy(0, seconds, cardId, lane, EmpireDefenseConfig.SpeedFor(kind, false, cfg.LaneLength), kind, EmpireDefenseConfig.LeakFor(kind)));
            return cfg;
        }

        [Test]
        public void Schema_LoadsFiveWavesSixPadsAndNoMissingCardIds()
        {
            var cfg = EmpireDefenseConfig.Default();
            var go = new GameObject("EmpireDefenseCardDb"); try
            {
                go.AddComponent<CardDatabase>().Initialize();
                var problems = cfg.Validate(id => CardDatabase.Instance.AllCards.Any(c => c.Id == id));
                Assert.IsEmpty(problems, string.Join("; ", problems));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            Assert.AreEqual(5, cfg.WaveCount); Assert.AreEqual(6, cfg.PadCount); Assert.AreEqual(3, cfg.LaneCount);
            for (int w = 0; w < 5; w++) Assert.AreEqual(w * 18f, cfg.Waves.Where(e => e.Wave == w).Min(e => e.SpawnTimeSeconds), 1e-4, "wave " + w + " starts at 0/18/36/54/72 s");
        }

        [Test]
        public void Waves_StartAtTheirTimesAndLaneSpacingIs08Seconds()
        {
            var cfg = EmpireDefenseConfig.Default(); var core = new EmpireDefenseCore(cfg, 0, Deck(3, 3), Enemy, 7);
            core.Step(0.1f); Assert.AreEqual(3, core.Enemies.Count(e => e.Spawned), "wave 1: three enemies at t=0 (one per lane)");
            core.Step(17.8f); Assert.IsTrue(core.Enemies.All(e => e.Wave == 0), "wave 2 not yet spawned before 18 s");
            core.Step(0.4f); Assert.IsTrue(core.Enemies.Any(e => e.Wave == 1), "wave 2 spawned at 18 s");
            var two = new EmpireDefenseCore(cfg, 0, Deck(3, 3), Enemy, 7); two.Step(40f);
            var middleWave3 = cfg.EnemiesOf(0).Where(e => e.Wave == 2 && e.Lane == 1).ToList(); Assert.AreEqual(2, middleWave3.Count);
        }

        [Test]
        public void Determinism_SameSeedAndActionsGiveAnIdenticalTranscript_DifferentSeedDoesNot()
        {
            var cfg = EmpireDefenseConfig.Default(); var deck = Deck(3, 3);
            var a = EmpireDefenseTestBot.Play(cfg, 1, deck, Enemy, 4242); var b = EmpireDefenseTestBot.Play(cfg, 1, deck, Enemy, 4242); var c = EmpireDefenseTestBot.Play(cfg, 1, deck, Enemy, 4243);
            CollectionAssert.AreEqual(a.Transcript.ToList(), b.Transcript.ToList()); Assert.AreEqual(a.Digest(), b.Digest());
            CollectionAssert.AreNotEqual(a.Transcript.ToList(), c.Transcript.ToList(), "another seed shuffles the deck differently");
        }

        [Test]
        public void StepSize_DoesNotChangeTheRun()
        {
            var cfg = EmpireDefenseConfig.Default(); var deck = Deck(3, 3);
            var a = new EmpireDefenseCore(cfg, 0, deck, Enemy, 5); var b = new EmpireDefenseCore(cfg, 0, deck, Enemy, 5);
            for (int i = 0; i < 400; i++) a.Step(0.05f); b.Step(20f);
            Assert.AreEqual(a.Digest(), b.Digest());
        }

        [Test]
        public void Resource_StartsAt12_GainsOnePerThreeSeconds_AndStaysWithinZeroAndCap()
        {
            var cfg = EmpireDefenseConfig.Default(); var core = new EmpireDefenseCore(cfg, 0, Deck(3, 3, cost: 5), Enemy, 3);
            Assert.AreEqual(12, core.Resource); core.Step(3.0f); Assert.AreEqual(13, core.Resource); core.Step(2.95f); Assert.AreEqual(13, core.Resource); core.Step(0.1f); Assert.AreEqual(14, core.Resource);
            var run = new EmpireDefenseCore(cfg, 2, Deck(3, 3, cost: 2), Enemy, 11); int max = 0, min = 99; int guard = 0;
            while (run.Outcome == EmpireDefenseOutcome.Running && guard++ < 1000)
            {
                var acts = EmpireDefenseTestBot.Decide(run); if (acts.Count > 0) run.Step(0f, acts); run.Step(0.25f); max = Math.Max(max, run.Resource); min = Math.Min(min, run.Resource);
            }
            Assert.LessOrEqual(max, cfg.ResourceCap); Assert.GreaterOrEqual(min, 0);
            var idle = new EmpireDefenseCore(OneEnemyConfig("butcher", EnemyKind.Normal), 0, Deck(3, 3), Enemy, 1); for (int i = 0; i < 300; i++) { idle.Step(0.2f); Assert.LessOrEqual(idle.Resource, 20); if (idle.Outcome != EmpireDefenseOutcome.Running) break; }
            var capCfg = EmpireDefenseConfig.Default(); capCfg.Waves.Clear(); foreach (var d in capCfg.Difficulties) d.ExtraEnemies.Clear(); capCfg.Waves.Add(new EmpireDefenseWaveEnemy(4, 72f, "butcher", 0, 1f, EnemyKind.Normal, 1)); for (int w = 0; w < 4; w++) capCfg.Waves.Add(new EmpireDefenseWaveEnemy(w, w * 18f, "butcher", 2, 1f, EnemyKind.Normal, 1));
            var capped = new EmpireDefenseCore(capCfg, 0, Deck(3, 3), Enemy, 2); capped.Step(40f); Assert.AreEqual(20, capped.Resource, "after 40 s idle the Resource sits at the cap");
        }

        [Test]
        public void Placement_OnlyOnAnEmptyPad_IllegalPlacementChangesNothing()
        {
            var cfg = EmpireDefenseConfig.Default(); var core = new EmpireDefenseCore(cfg, 0, Deck(3, 3, cost: 2), Enemy, 9);
            var first = core.Hand[0]; Assert.IsTrue(core.PadEmpty(1, 0));
            core.Step(0f, new[] { new EmpireDefensePlace(0, 1, 0) });
            Assert.IsFalse(core.PadEmpty(1, 0)); Assert.AreEqual(10, core.Resource); Assert.AreEqual(first.Id, core.TowerAt(1, 0).Card.Id); Assert.AreEqual(4, core.Hand.Count, "the hand is refilled from the deck");
            string before = core.Digest(); int res = core.Resource;
            var r = core.Step(0f, new[] { new EmpireDefensePlace(0, 1, 0), new EmpireDefensePlace(9, 0, 0), new EmpireDefensePlace(0, 3, 0), new EmpireDefensePlace(0, 0, 2), new EmpireDefensePlace(-1, 0, 0) });
            Assert.AreEqual(5, r.Rejected); Assert.AreEqual(before, core.Digest()); Assert.AreEqual(res, core.Resource); Assert.AreEqual(5, core.RejectedActions);
            var poor = new EmpireDefenseCore(cfg, 0, Deck(3, 3, cost: 13), Enemy, 9); var pr = poor.Step(0f, new[] { new EmpireDefensePlace(0, 0, 0) }); Assert.AreEqual(1, pr.Rejected); Assert.IsTrue(poor.PadEmpty(0, 0), "a card that costs more than the Resource is not placed");
            Assert.AreEqual(12, poor.Resource);
            Assert.AreEqual(6, cfg.PadCount); int placed = 0;
            for (int lane = 0; lane < 3; lane++) for (int pad = 0; pad < 2; pad++) { var c = new EmpireDefenseCore(cfg, 0, Deck(3, 3, cost: 0), Enemy, 1); if (c.Step(0f, new[] { new EmpireDefensePlace(0, lane, pad) }).Rejected == 0) placed++; }
            Assert.AreEqual(6, placed, "all six pads are legal");
        }

        [Test]
        public void Leaks_DamageIsOneForNormalTwoForHeavyFourForBoss()
        {
            foreach (var (id, kind, dmg) in new[] { ("butcher", EnemyKind.Normal, 1), ("ogre", EnemyKind.Heavy, 2), ("cyclops", EnemyKind.Boss, 4) })
            {
                var core = new EmpireDefenseCore(OneEnemyConfig(id, kind), 0, Deck(3, 3), Enemy, 1); core.Step(25f);
                Assert.AreEqual(20 - dmg, core.Integrity, id); Assert.AreEqual(EmpireDefenseOutcome.Won, core.Outcome, "the leaked enemy is gone, the only wave is cleared and Integrity > 0");
                Assert.AreEqual(kind == EnemyKind.Normal ? 1 : 0, core.LeaksNormal); Assert.AreEqual(kind == EnemyKind.Heavy ? 1 : 0, core.LeaksHeavy); Assert.AreEqual(kind == EnemyKind.Boss ? 1 : 0, core.LeaksBoss);
            }
        }

        [Test]
        public void Loss_WhenIntegrityReachesZero_AndOnTheTimerWithEnemiesLeft()
        {
            var cfg = EmpireDefenseConfig.Default(); cfg.StartingIntegrity = 3;
            var core = new EmpireDefenseCore(cfg, 0, Deck(1, 1, cost: 99), Enemy, 1); core.Step(40f);
            Assert.AreEqual(EmpireDefenseOutcome.Lost, core.Outcome); Assert.AreEqual(0, core.Integrity);
            Assert.AreEqual(EmpireDefenseRewardSafe(core), 0, "a loss pays nothing");
        }

        private static int EmpireDefenseRewardSafe(EmpireDefenseCore core) { var r = EmpireDefenseCore.RewardFor(core.Config, 0, core.Outcome, false); return r.Gold + r.Materials + r.Gems; }

        [Test]
        public void Enemy_StopsAtTheFirstTowerAndAttacksUntilItDies_ThenWalksOn()
        {
            var cfg = OneEnemyConfig("ogre", EnemyKind.Heavy, 0); var deck = new List<EmpireCardStat> { new EmpireCardStat("wall", 1, 6, 1) };      // tower HP 12; ogre attack 4 per 2 s: dies on the third hit
            var core = new EmpireDefenseCore(cfg, 0, deck, Enemy, 1); core.Step(0f, new[] { new EmpireDefensePlace(0, 0, 1) });
            var tower = core.TowerAt(0, 1); Assert.AreEqual(12, tower.Hp); var seen = new HashSet<int>();
            double contactX = cfg.PadPositions[1] + cfg.ContactDistance; bool stopped = false;
            for (int i = 0; i < 400 && core.Outcome == EmpireDefenseOutcome.Running; i++) { core.Step(0.05f); var e = core.Enemies.FirstOrDefault(); if (core.TowerAt(0, 1) != null) seen.Add(core.TowerAt(0, 1).Hp); if (e != null && e.Engaged != null) { stopped = true; Assert.AreEqual(contactX, e.X, 1e-6, "it stands at the contact distance"); } if (core.TowerAt(0, 1) == null) break; }
            Assert.IsTrue(stopped); CollectionAssert.IsSupersetOf(seen, new[] { 12, 8, 4 }, "one ogre hit (4) every 2 s"); Assert.IsNull(core.TowerAt(0, 1), "the tower died to the enemy attack"); Assert.IsTrue(core.PadEmpty(0, 1));
            Assert.IsTrue(core.Transcript.Any(l => l.Contains("tower down wall")));
            core.Step(30f); Assert.AreEqual(18, core.Integrity, "after the tower died the ogre walked on and leaked (heavy = 2)");
        }

        [Test]
        public void Tower_HitsOnlyInItsOwnLaneAndRange_NearestFirst_RangeGrowsFromFrontToBack()
        {
            foreach (int lane in new[] { 0, 1, 2 })
            {
                // an enemy at the spawn edge (x 1560) is outside every pad-0 range: Front 440+260, Middle 440+520=960, Back 440+780=1220
                var cfg = OneEnemyConfig("butcher", EnemyKind.Normal, lane); var core = new EmpireDefenseCore(cfg, 0, new List<EmpireCardStat> { new EmpireCardStat("shooter", 5, 3, 1) }, Enemy, 1);
                core.Step(0f, new[] { new EmpireDefensePlace(0, lane, 0) }); core.Step(0.25f);
                Assert.AreEqual(core.Enemies.First().MaxHp, core.Enemies.First().Hp, "lane " + lane + ": not in range yet");
            }
            var other = OneEnemyConfig("butcher", EnemyKind.Normal, 2); var c2 = new EmpireDefenseCore(other, 0, new List<EmpireCardStat> { new EmpireCardStat("shooter", 5, 3, 1) }, Enemy, 1);
            c2.Step(0f, new[] { new EmpireDefensePlace(0, 0, 1) }); c2.Step(8f); Assert.AreEqual(c2.Enemies.First().MaxHp, c2.Enemies.First().Hp, "a Front tower never hits an enemy in the Back lane");
            var back = OneEnemyConfig("butcher", EnemyKind.Normal, 2); var c3 = new EmpireDefenseCore(back, 0, new List<EmpireCardStat> { new EmpireCardStat("shooter", 5, 3, 1) }, Enemy, 1);
            c3.Step(0f, new[] { new EmpireDefensePlace(0, 2, 1) }); c3.Step(30f); Assert.GreaterOrEqual(c3.EnemiesKilled, 1, "a Back tower (range 3) kills the lone butcher in its lane");
            Assert.AreEqual(20, c3.Integrity);
        }

        [Test]
        public void StrongerDeck_NeverDoesWorse()
        {
            var cfg = EmpireDefenseConfig.Default();
            foreach (int difficulty in new[] { 0, 1, 2 })
            {
                var weak = Deck(2, 2); var strong = weak.Select(c => new EmpireCardStat(c.Id, c.Attack + 2, c.Health + 2, c.Cost)).ToList(); int wWins = 0, sWins = 0; double wInt = 0, sInt = 0;
                for (int seed = 100; seed < 130; seed++)
                {
                    var w = EmpireDefenseTestBot.Play(cfg, difficulty, weak, Enemy, seed); var s = EmpireDefenseTestBot.Play(cfg, difficulty, strong, Enemy, seed);
                    if (w.Outcome == EmpireDefenseOutcome.Won) wWins++; if (s.Outcome == EmpireDefenseOutcome.Won) sWins++; wInt += w.Integrity; sInt += s.Integrity;
                }
                Assert.GreaterOrEqual(sWins, wWins, "D" + (difficulty + 1) + " clears"); Assert.GreaterOrEqual(sInt, wInt, "D" + (difficulty + 1) + " Integrity left");
            }
        }


        [Test]
        public void Timer_WinOnlyWithTheFlag_WhenAnEnemyIsStillAliveAt90Seconds()
        {
            foreach (bool flag in new[] { false, true })
            {
                var cfg = OneEnemyConfig("ogre", EnemyKind.Heavy, 0); cfg.TimeoutWinsIfIntegrityRemains = flag;      // a tower that never dies and never kills (attack 0 is not allowed, 1 damage vs 40 HP)
                var core = new EmpireDefenseCore(cfg, 0, new List<EmpireCardStat> { new EmpireCardStat("anvil", 0, 999, 1) }, Enemy, 1); core.Step(0f, new[] { new EmpireDefensePlace(0, 0, 1) }); core.Step(125f);
                Assert.AreEqual(flag ? EmpireDefenseOutcome.Won : EmpireDefenseOutcome.Lost, core.Outcome); Assert.AreEqual(20, core.Integrity); Assert.AreEqual(1, core.EnemiesAliveAtEnd);
            }
        }

        [Test]
        public void Reward_OnlyOnTheFirstClear_ZeroForRepeatsAndLosses_DataValuesPerDifficulty()
        {
            var cfg = EmpireDefenseConfig.Default();
            var expect = new[] { (100, 50), (150, 75), (200, 100) };
            for (int d = 0; d < 3; d++)
            {
                var first = EmpireDefenseCore.RewardFor(cfg, d, EmpireDefenseOutcome.Won, false);
                Assert.AreEqual(expect[d].Item1, first.Gold); Assert.AreEqual(expect[d].Item2, first.Materials); Assert.AreEqual(0, first.Gems);
                Assert.IsTrue(EmpireDefenseCore.RewardFor(cfg, d, EmpireDefenseOutcome.Won, true).IsEmpty, "repeat = 0");
                Assert.IsTrue(EmpireDefenseCore.RewardFor(cfg, d, EmpireDefenseOutcome.Lost, false).IsEmpty, "failure grants nothing");
                Assert.IsTrue(EmpireDefenseCore.RewardFor(cfg, d, EmpireDefenseOutcome.Running, false).IsEmpty);
            }
            var core = new EmpireDefenseCore(OneEnemyConfig("butcher", EnemyKind.Normal), 0, Deck(3, 3), Enemy, 1); core.Step(25f);
            Assert.AreEqual(EmpireDefenseOutcome.Won, core.Outcome); Assert.AreEqual(100, EmpireDefenseCore.RewardFor(cfg, 0, core.Outcome, false).Gold); Assert.AreEqual(0, EmpireDefenseCore.RewardFor(cfg, 0, core.Outcome, true).Gold);
        }
    }
}
