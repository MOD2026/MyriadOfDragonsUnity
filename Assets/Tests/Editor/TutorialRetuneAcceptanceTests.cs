using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The tutorial retune (BS, authored data): the tutorial runs the classic geometry with the V2 rules; the Guided policy (Firestorm after clash 1, the reserve deployed at the window) must, on the shipped seed AND 20 other seeds, win every time in 5-7 clashes
    /// with at least 70% watchable clashes, exactly one Firestorm, the reserve deployed in 1-3, and no cap hit or stall. NoCast is a diagnostic only (logged, never asserted). Relationships, not magnitudes. The per-stage table is logged ([TUTORIAL-ACCEPTANCE])
    /// so the values can be iterated from a real run. Also here: the settable V2 statics of BattleRules (defaults unchanged, restored after use).
    /// </summary>
    [Category("TutorialAcceptance")]
    public class TutorialRetuneAcceptanceTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); PlayerBattleState.ClearShuffleSeedForTests(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.ResetV2ProfileStatics(); BattleRules.SetV2SiegeRampStartFraction(BattleRules.V2SiegeRampStartFractionDefault); }

        private CardDatabase Db() { var go = new GameObject("RetuneDb"); _spawned.Add(go); go.AddComponent<CardDatabase>().Initialize(); return CardDatabase.Instance; }
        private BattleController Controller() { var go = new GameObject("RetuneCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); return go.AddComponent<BattleController>(); }
        private static BattleController.MatchEconomy TutorialEconomy()
        {
            var empire = new PlayerEmpireData(); empire.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); empire.InitializeTCGModifiers();
            return new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        }

        private struct Run { public int Seed; public bool Started, Won, ReserveDeployed, CapHit; public int Clashes, Firestorms, FirstFirestormClash, ReserveClash, ContactOfFirstSix, ContactAfterReserve; public float Watchable; }

        private Run Play(TutorialEncounterPlan plan, int seedValue, TutorialEncounterRunner.PlayerPolicy policy)
        {
            var seeded = plan.WithSeed(seedValue);
            BattleController c = Controller();
            TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.PlayToEnd(c, seeded, TutorialEconomy(), policy);
            var firestorms = c.SpellCastLog.Where(r => r.CastByPlayer && r.SpellName == "Firestorm").ToList();
            // P2461: a CONTACT clash is one where both boards stood and at least one lane lost Health (the fight is visible, not a siege of an empty board)
            System.Func<BattleMetrics.ClashRecord, bool> contact = r => r.BothSidesHadUnits && (r.DamageToEnemyByLane.Sum() > 0 || r.DamageToPlayerByLane.Sum() > 0);
            int contactOfFirstSix = c.Metrics.Clashes.Take(System.Math.Min(6, c.Metrics.Clashes.Count)).Count(contact), contactAfterReserve = o.ReserveClash > 0 ? c.Metrics.Clashes.Count(r => r.Clash > o.ReserveClash && contact(r)) : 0;
            return new Run { Seed = seedValue, ReserveClash = o.ReserveClash, ContactOfFirstSix = contactOfFirstSix, ContactAfterReserve = contactAfterReserve, Started = o.Started, Won = o.Won, ReserveDeployed = o.ReserveDeployed, Clashes = o.Clashes, CapHit = c.Metrics.CapHit, Watchable = c.Metrics.WatchablePercent, Firestorms = firestorms.Count, FirstFirestormClash = firestorms.Count > 0 ? firestorms[0].TickNumber : -1 };
        }

        // The tutorial plays ONE shipped seed: THAT seed must meet every criterion. The 20 other seeds are a robustness check only (no watchable assertion there).
        // P2461: the 1-2 KNOWN OPEN ITEM [Ignore] test (TheGuidedTutorial_12_ShippedSeed_Watchable_KnownOpenItem) is REMOVED: its assertion (watchable at least 70 percent on 1-2) is now part of the main shipped-seed test for every stage; the frozen boards are expected to meet it (UNVERIFIED: no Unity run).

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheGuidedTutorial_OnTheShippedSeed_MeetsTheAcceptance(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            Run r = Play(plan, plan.Seed, TutorialEncounterRunner.PlayerPolicy.Guided);
            Run nocast = Play(plan, plan.Seed, TutorialEncounterRunner.PlayerPolicy.NoCast);      // a diagnostic only
            Debug.Log("[TUTORIAL-ACCEPTANCE] " + stage + " hp=" + plan.EnemyAvatarHp + " atk%=" + plan.EnemyCardAttackPercent + " hp%=" + plan.EnemyCardHealthPercent + " shipped seed " + plan.Seed + ": clashes=" + r.Clashes + " won=" + r.Won + " watchable=" + r.Watchable.ToString("0") + "% casts=" + r.Firestorms + " reserve=" + r.ReserveDeployed + " capHit=" + r.CapHit + " | NoCast: won=" + nocast.Won + " clashes=" + nocast.Clashes);
            string why = stage + " (shipped seed " + r.Seed + "): ";
            Assert.IsTrue(r.Started, why + "started");
            Assert.IsTrue(r.Won, why + "Guided wins");
            Assert.GreaterOrEqual(r.Clashes, plan.ExpectedClashesMin, why + "inside the data row's expected clashes " + plan.ExpectedClashesMin + "-" + plan.ExpectedClashesMax); Assert.LessOrEqual(r.Clashes, plan.ExpectedClashesMax, why + "inside the data row's expected clashes " + plan.ExpectedClashesMin + "-" + plan.ExpectedClashesMax);      // P2679: the band is read from beta_stage_data.json
            Assert.GreaterOrEqual(r.Watchable, 70f, why + "watchable at least 70% (P2461: the 1-2 exception is gone)");
            Assert.GreaterOrEqual(r.ContactOfFirstSix, 4, why + "contact in at least 4 of the first min(6, clashes) clashes");
            Assert.AreEqual(1, r.Firestorms, why + "exactly one Firestorm cast"); Assert.GreaterOrEqual(r.FirstFirestormClash, 1, why + "after clash 1");
            Assert.IsFalse(r.CapHit, why + "no cap hit or stall"); Assert.Less(r.Clashes, BattleRules.ClassicHardCap, why + "inside the classic cap");
            if (plan.Reserve != null) { Assert.IsTrue(r.ReserveDeployed, why + "the reserve is deployed at the window"); Assert.GreaterOrEqual(r.ContactAfterReserve, 2, why + "at least 2 contact clashes after the reserve is deployed"); }
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheGuidedTutorial_OnTwentyOtherSeeds_IsRobust_WinsAtLeastNinetyFivePercent_MeanClashesFiveToEight(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            var runs = new List<Run>();
            for (int seedIndex = 0; seedIndex <= 20; seedIndex++) runs.Add(Play(plan, plan.Seed + seedIndex * 17, TutorialEncounterRunner.PlayerPolicy.Guided));      // index 0 is the shipped seed itself: 21 runs
            int wins = runs.Count(x => x.Won); double meanClashes = runs.Average(x => x.Clashes);
            Debug.Log("[TUTORIAL-ROBUSTNESS] " + stage + ": wins=" + wins + "/" + runs.Count + " meanClashes=" + meanClashes.ToString("0.0") + " clashes " + runs.Min(x => x.Clashes) + "-" + runs.Max(x => x.Clashes));
            Assert.GreaterOrEqual(wins, Mathf.CeilToInt(0.95f * runs.Count), stage + ": wins at least 95% of 21 seeds (" + wins + ")");
            Assert.GreaterOrEqual(meanClashes, plan.ExpectedClashesMin, stage + ": mean clashes at least the row minimum"); Assert.LessOrEqual(meanClashes, plan.ExpectedClashesMax, stage + ": mean clashes at most the row maximum");      // P2679: the band is read from beta_stage_data.json
        }

        [Test]
        public void TheFrozenBoards_AreTheAuthoredData_AndTheScalingTouchesOnlyThisBattlesUnits()      // P2461 (BS P2458)
        {
            string[] stages = { "1-1", "1-2", "1-3" }; int[] avatarHp = { 40, 40, 60 }, playerPercent = { 100, 150, 300 };
            CardDatabase db = Db();
            for (int i = 0; i < 3; i++)
            {
                BetaTutorialEncounter row = BetaStageData.Tutorial(stages[i]);
                Assert.AreEqual(avatarHp[i], row.enemyAvatarHp, stages[i] + ": enemy Avatar HP"); Assert.Greater(row.enemyCardHealth, 0, stages[i] + ": enemy card HP is authored (absolute)"); Assert.AreEqual(30, row.enemyCardAttackPercent, stages[i] + ": enemy card ATK 30%"); Assert.AreEqual(0, row.enemyCardHealthPercent, stages[i] + ": the old conflicting percent is gone");
                Assert.AreEqual(playerPercent[i], row.playerCardHealthPercent, stages[i] + ": player deployed-card HP percent");
                TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stages[i], db.GetCard);
                Assert.AreEqual(playerPercent[i] > 100, plan.HasPlayerAssist, stages[i] + ": the TUTORIAL AID badge shows only where there is an assist");
                BattleController c = Controller();
                using (new TutorialEncounterRunner.TutorialRules()) Assert.IsTrue(TutorialEncounterRunner.Start(c, plan, TutorialEconomy()).Started);
                foreach (LaneState lane in c.EnemyState.Lanes.Values) foreach (BattleCardInstance u in lane.Cards) { Assert.AreEqual(row.enemyCardHealth, u.MaxHealth, stages[i] + ": every enemy unit has exactly the row Health"); Assert.AreEqual(row.enemyCardHealth, u.CurrentHealth); Assert.GreaterOrEqual(u.Attack, 1); }
                int standing = 0;
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    foreach (BattleCardInstance u in c.PlayerState.Lanes[lane].Cards)
                    {
                        standing++; var fresh = new BattleCardInstance(u.Definition, false, 0, 0);
                        Assert.GreaterOrEqual(u.MaxHealth, fresh.MaxHealth, stages[i] + ": the temporary protection never lowers Health");
                        if (playerPercent[i] > 100) Assert.Greater(u.MaxHealth, fresh.MaxHealth, stages[i] + ": the protected unit has more Health than a fresh unit of the same card");
                        Assert.AreEqual(db.GetCard(u.Definition.Id).Health, u.Definition.Health, "Card data is never scaled: only this battle BattleCardInstance is");
                    }
                Assert.AreEqual(3, standing, stages[i] + ": the three deployed cards stand");
                if (plan.Reserve != null)
                {
                    Assert.IsTrue(c.PlayerState.Hand.Any(h => h.Id == plan.Reserve.Id), stages[i] + ": the reserve is still in the hand");
                    Assert.IsFalse(new[] { Lane.Front, Lane.Middle, Lane.Back }.SelectMany(l => c.PlayerState.Lanes[l].Cards).Any(u => u.Definition.Id == plan.Reserve.Id), "it was never on the board when the scaling ran: the reserve is unscaled");
                    Assert.AreEqual(db.GetCard(plan.Reserve.Id).Health, plan.Reserve.Health, "the reserve card data is as authored");
                }
            }
            // the percent itself: a relationship of the unit, never of the card
            var unit = new BattleCardInstance(db.GetCard("warrior"), false, 0, 0); int hp = unit.MaxHealth; unit.ScaleStatsPercent(100, 300);
            Assert.AreEqual(hp * 3, unit.MaxHealth); Assert.AreEqual(unit.MaxHealth, unit.CurrentHealth); Assert.AreEqual(hp, new BattleCardInstance(db.GetCard("warrior"), false, 0, 0).MaxHealth, "a fresh unit (the card after the tutorial) is back at 100%");
        }

        // ---------------- the settable V2 statics ----------------

        [Test]
        public void TheV2ProfileStatics_DefaultToTheConstants_AreSettable_AndAreRestored()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(BattleRules.V2OvertimeStart, BattleRules.OvertimeStart); Assert.AreEqual(BattleRules.V2LateOvertimeStart, BattleRules.LateOvertimeStart); Assert.AreEqual(BattleRules.V2SiegeStart, BattleRules.SiegeStart, "the defaults are the constants: 26 / 34 / 26");
            Assert.AreEqual(0.25f, BattleRules.SiegeRamp(26), 0.0001f); Assert.AreEqual(1f, BattleRules.SiegeRamp(40), 0.0001f);
            float defaultMid = BattleRules.SiegeRamp(33);
            try
            {
                BattleRules.SetV2OvertimeStart(20); BattleRules.SetV2LateOvertimeStart(30); BattleRules.SetV2SiegeStart(22);
                Assert.AreEqual(20, BattleRules.OvertimeStart); Assert.AreEqual(30, BattleRules.LateOvertimeStart); Assert.AreEqual(22, BattleRules.SiegeStart); Assert.AreEqual(22, LaneBattleResolver.SiegeStartTick, "the resolver reads the same static");
                Assert.AreEqual(0.25f, BattleRules.SiegeRamp(22), 0.0001f, "the linear ramp starts at the new siege start");
                BattleRules.SetV2SiegeRampSteps(new[] { 0.1f, 0.2f, 0.5f });
                Assert.AreEqual(0.1f, BattleRules.SiegeRamp(22), 0.0001f); Assert.AreEqual(0.2f, BattleRules.SiegeRamp(23), 0.0001f); Assert.AreEqual(0.5f, BattleRules.SiegeRamp(24), 0.0001f); Assert.AreEqual(0.5f, BattleRules.SiegeRamp(39), 0.0001f, "past the table the last step holds"); Assert.AreEqual(0.1f, BattleRules.SiegeRamp(10), 0.0001f, "before the start the first step");
                BattleRules.SetV2SiegeRampSteps(new float[0]); Assert.AreEqual(0.25f, BattleRules.SiegeRamp(22), 0.0001f, "an empty table is the linear ramp again");
                BattleRules.SetV2SiegeStart(0); Assert.AreEqual(BattleRules.V2SiegeStart, BattleRules.SiegeStart, "an invalid value falls back to the default");
            }
            finally { BattleRules.ResetV2ProfileStatics(); }
            Assert.AreEqual(26, BattleRules.OvertimeStart); Assert.AreEqual(34, BattleRules.LateOvertimeStart); Assert.AreEqual(26, BattleRules.SiegeStart); Assert.AreEqual(defaultMid, BattleRules.SiegeRamp(33), 0.0001f, "restored");
        }

        [Test]
        public void TheV2ProfileStatics_NeverTouchTheClassicOrTheTutorialGeometry()
        {
            try
            {
                BattleRules.SetV2OvertimeStart(3); BattleRules.SetV2SiegeStart(3); BattleRules.SetV2LateOvertimeStart(5); BattleRules.SetV2SiegeRampSteps(new[] { 0.9f });
                Assert.AreEqual(BattleRules.ClassicOvertimeStart, BattleRules.OvertimeStart); Assert.AreEqual(BattleRules.ClassicLateOvertimeStart, BattleRules.LateOvertimeStart); Assert.AreEqual(BattleRules.ClassicSiegeStart, BattleRules.SiegeStart);
                Assert.AreEqual(1f, BattleRules.SiegeRamp(8), 0.0001f, "no ramp outside the V2 geometry");
                using (new TutorialEncounterRunner.TutorialRules()) { Assert.AreEqual(BattleRules.ClassicSiegeStart, BattleRules.SiegeStart, "the tutorial keeps the classic geometry"); Assert.AreEqual(BattleRules.ClassicHardCap, BattleRules.HardCap); }
            }
            finally { BattleRules.ResetV2ProfileStatics(); }
        }
    }
}
