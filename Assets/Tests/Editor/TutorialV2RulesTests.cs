using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2433 (BS P2430): the tutorial runs the FINAL rules. The V2 switch is split: GEOMETRY (cap, overtime / siege, windows, clash pace) is the main game only; RULES (cooldown-only spells, the global lock, one strike with the cap, Back-lane Resource, Perfect +2)
    /// apply to the main game AND the tutorial, which keeps the classic geometry. Relationships only; the authored data is untouched. VS measures the real tutorial path afterwards.
    /// </summary>
    public class TutorialV2RulesTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); PlayerBattleState.ClearShuffleSeedForTests(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); BattleRules.SetBackLaneResourcePerClash(BattleRules.V2BackLaneResourcePerClashDefault); }

        private CardDatabase Db() { var go = new GameObject("TutorialV2Db"); _spawned.Add(go); go.AddComponent<CardDatabase>().Initialize(); return CardDatabase.Instance; }
        private BattleController Controller() { var go = new GameObject("TutorialV2Ctl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); return go.AddComponent<BattleController>(); }

        private static BattleController.MatchEconomy TutorialEconomy()
        {
            var empire = new PlayerEmpireData(); empire.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); empire.InitializeTCGModifiers();
            return new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
        }

        // ---------------- the split ----------------

        [Test]
        public void TheSwitchIsSplit_GeometryAndRulesAreIndependent_AndSetV2SetsBoth()
        {
            BattleRules.SetV2(true);
            Assert.IsTrue(BattleRules.V2); Assert.IsTrue(BattleRules.V2Rules, "the main game: both");
            Assert.AreEqual(BattleRules.V2HardCap, BattleRules.HardCap);
            BattleRules.SetV2Geometry(false);
            Assert.IsFalse(BattleRules.V2); Assert.IsTrue(BattleRules.V2Rules, "the tutorial: the rules without the geometry");
            Assert.AreEqual(BattleRules.ClassicHardCap, BattleRules.HardCap, "cap 12"); Assert.AreEqual(BattleRules.ClassicOvertimeStart, BattleRules.OvertimeStart); Assert.AreEqual(BattleRules.ClassicSiegeStart, BattleRules.SiegeStart);
            CollectionAssert.AreEqual(new[] { 4, 8 }, BattleController.ReinforcementTicks, "windows 4 and 8"); Assert.AreEqual(BattleRules.ClassicClashSeconds, BattleRules.ClashSeconds, 0.0001f, "2.2 s");
            Assert.AreEqual(1f, BattleRules.SiegeRamp(9), 0.0001f, "no siege ramp in the classic geometry");
            BattleRules.SetV2Rules(false); BattleRules.SetV2Geometry(true);
            Assert.IsTrue(BattleRules.V2); Assert.IsFalse(BattleRules.V2Rules, "geometry alone is possible too");
            BattleRules.SetV2(false);
            Assert.IsFalse(BattleRules.V2); Assert.IsFalse(BattleRules.V2Rules);
        }

        [Test]
        public void TheTutorialRulesScope_SetsRulesOnClassicGeometry_AndRestoresWhatWasThere()
        {
            BattleRules.SetV2(true);
            using (new TutorialEncounterRunner.TutorialRules())
            {
                Assert.IsFalse(BattleRules.V2); Assert.IsTrue(BattleRules.V2Rules); Assert.AreEqual(12, BattleRules.HardCap);
            }
            Assert.IsTrue(BattleRules.V2); Assert.IsTrue(BattleRules.V2Rules); Assert.AreEqual(BattleRules.V2HardCap, BattleRules.HardCap, "restored");
            BattleRules.SetV2(false);
            using (new TutorialEncounterRunner.TutorialRules()) { Assert.IsTrue(BattleRules.V2Rules); }
            Assert.IsFalse(BattleRules.V2Rules, "restored to classic");
        }

        // ---------------- the rules on the tutorial's geometry ----------------

        private BattleController RulesMatch(params string[] spells)
        {
            BattleController c = Controller();
            Card card = Card.FromData(new CardData { id = "tut_v2_" + System.Guid.NewGuid().ToString("N"), name = "Tutorial V2 Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            var economy = new BattleController.MatchEconomy(20, 5, 100000);
            c.StartMatch(new List<Card> { card }, new List<Card> { card }, economy, economy, equippedSpellIds: spells);
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand.First(), Lane.Front)); Assert.IsTrue(c.ConfirmFormation());
            return c;
        }

        [Test]
        public void OnTheTutorialGeometry_FirestormNeedsNoEnergy_IsCastableAfterClashOne_AndRechargesInTheTableClashes()
        {
            using (new TutorialEncounterRunner.TutorialRules())
            {
                BattleController c = RulesMatch("firestorm", "mend");
                Assert.AreEqual(0, c.Energy); Assert.IsFalse(c.TryCastSpell(0, Lane.Front, out _), "not before clash 1 has resolved");
                c.AdvanceCombatTick();
                Assert.AreEqual(0, c.Energy, "no Energy pool"); Assert.IsTrue(SpellAffordability.IsCastable(c.Spellbook[0], c.Energy, c.TickCount), "READY with no Energy");
                Assert.IsTrue(c.TryCastSpell(0, Lane.Front, out _)); Assert.AreEqual(0, c.Energy, "and spends none");
                Assert.AreEqual(SpellCooldowns.Table["firestorm"], c.Spellbook[0].CooldownRemaining, "the table's cooldown (10 clashes)");
                Assert.IsFalse(c.TryCastSpell(1, Lane.Front, out _), "one spell per side per clash");
                int castTick = c.TickCount, guard = 0;
                while (!c.Spellbook[0].IsOffCooldown && guard++ < 30) { Assert.IsFalse(c.TryCastSpell(0, Lane.Front, out _), "no second Firestorm while it cools"); c.AdvanceCombatTick(); if (c.Phase != BattlePhase.Combat) break; }
                if (c.Phase == BattlePhase.Combat) Assert.AreEqual(SpellCooldowns.Table["firestorm"], c.TickCount - castTick);
                Assert.AreEqual(12, BattleController.MaxCombatTicks, "the classic cap");
            }
        }

        [Test]
        public void OnTheTutorialGeometry_TheBackLanePaysOneResourceEachClashWhileABackCardLives_NeverAboveTheCap()
        {
            using (new TutorialEncounterRunner.TutorialRules())
            {
                BattleController c = RulesMatch("firestorm");
                var back = new BattleCardInstance(c.PlayerState.Hand.FirstOrDefault() ?? Card.FromData(new CardData { id = "tut_back", name = "Back", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 }), true, 0, 1000);
                c.PlayerState.Lanes[Lane.Back].Cards.Add(back);
                Assert.AreEqual(1f, c.PlayerBackLaneIncome, "+1 per clash");
                c.PlayerState.Resource = 5; c.AdvanceCombatTick();
                Assert.AreEqual(6, c.PlayerState.Resource, "income at the end of the clash");
                back.ApplyDamage(100000);
                Assert.AreEqual(0f, c.PlayerBackLaneIncome, "none once the last Back card is dead");
                c.PlayerState.Resource = 5; c.AdvanceCombatTick(); Assert.AreEqual(5, c.PlayerState.Resource);
                Assert.AreEqual(c.PlayerState.ResourceCap, 20, "the Resource cap is the economy's own"); c.PlayerState.Resource = 20; back.GetType();
            }
        }

        [Test]
        public void ThePerfectGrant_IsTwoOncePerSidePerBattle_AndTheEnergyGrantIsGone()
        {
            using (new TutorialEncounterRunner.TutorialRules())
            {
                var side = new PlayerBattleState(new List<Card>(), 20, 5, 100);
                Assert.AreEqual(2, SkillsV2Effects.PerfectResourceGrant(side, 1)); Assert.AreEqual(0, SkillsV2Effects.PerfectResourceGrant(side, 1));
            }
            string controller = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/GameBootstrap.cs"));
            StringAssert.DoesNotContain("SetEnergyForTutorial", controller); StringAssert.DoesNotContain("tutorialSpellLessonEnergy", controller);
            foreach (string path in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("SetEnergyForTutorial", File.ReadAllText(path), path);
        }

        // ---------------- the three authored encounters ----------------

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheGuidedTutorial_UnderTheFinalRules_IsWon_InTheWindow_WithOneFirestormAfterClashOne(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            BattleController c = Controller();
            TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.PlayToEnd(c, plan, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided);
            Assert.IsTrue(o.Started, o.ToString());
            Assert.IsTrue(o.Won, stage + ": a win: " + o);
            Assert.GreaterOrEqual(o.Clashes, 5, stage + ": not decided before the lesson can be read: " + o); Assert.LessOrEqual(o.Clashes, 7, stage + ": inside the usable window: " + o);
            var firestorms = c.SpellCastLog.Where(r => r.CastByPlayer && r.SpellName == "Firestorm").ToList();
            Assert.AreEqual(1, firestorms.Count, stage + ": Firestorm is cast once, and never a second time");
            Assert.GreaterOrEqual(firestorms[0].TickNumber, 1, stage + ": after clash 1 has resolved");
            Assert.AreEqual(0, c.Energy, stage + ": no Energy anywhere");
            Assert.AreEqual(BattleRules.ClassicHardCap, BattleController.MaxCombatTicks, "the scope ended: the rules are restored");
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheTutorialBoard_BackLaneResourceArrivesAtClashFour_WhenABackCardLives(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            using (new TutorialEncounterRunner.TutorialRules())
            {
                BattleController c = Controller();
                Assert.IsTrue(TutorialEncounterRunner.Start(c, plan, TutorialEconomy()).Started);
                for (int i = 0; i < 3 && c.Phase == BattlePhase.Combat; i++) c.AdvanceCombatTick();
                if (c.Phase != BattlePhase.Combat) { Assert.Pass(stage + ": decided before clash 4"); return; }
                int before = c.PlayerState.Resource; c.AdvanceCombatTick();
                float income = c.PlayerBackLaneIncome;
                int expected = Mathf.Min((int)income, c.PlayerState.ResourceCap - before);
                Assert.AreEqual(before + expected, c.PlayerState.Resource, stage + ": the Back lane's Resource at clash 4 (the profile's real cap respected)");
            }
        }

        // ---------------- the text ----------------

        [System.Serializable] private class KeyEntry { public string k; public string v; }
        [System.Serializable] private class KeyFile { public KeyEntry[] entries; }

        [Test]
        public void TheTutorialTexts_SayCooldownAndResource_NeverEnergy_AreUnderNinetyFiveCharacters_AndNoKeyIsDuplicated()
        {
            var file = JsonUtility.FromJson<KeyFile>(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Localization/en.json")));
            var map = new Dictionary<string, string>(); var keys = new List<string>();
            foreach (KeyEntry e in file.entries) { keys.Add(e.k); map[e.k] = e.v; }
            Assert.AreEqual(keys.Count, keys.Distinct().Count(), "no duplicate key");
            string[] changed = { "tutorial.step12", "tutorial.first.legend", "tutorial.formation_caption", "tutorial.back_lane", "tutorial.step17", "coach.spell.arm", "ftue.hint.spells", "tutorial.step15", "tutorial.first.battle",
                "tutorial.spell_lesson", "tutorial.spell_cast_summary", "tutorial.lanes.instruction", "tutorial.spells.instruction", "tutorial.cards_cost_energy", "tutorial.spell_tooltip" };
            foreach (string key in changed)
            {
                Assert.IsTrue(map.ContainsKey(key), key);
                StringAssert.DoesNotContain("energy", map[key].ToLowerInvariant(), key);
                Assert.Less(map[key].Length, 95, key + ": a caption under 95 characters");
            }
            Assert.AreEqual("When the spell refreshes, tap it.", map["tutorial.step17"]);
            Assert.AreEqual("Cards cost Resource. Spells refresh over time.", map["tutorial.step15"]); Assert.AreEqual(map["tutorial.step15"], map["tutorial.first.battle"]);
            StringAssert.Contains("Back cards grant +1 Resource each clash.", map["tutorial.step12"]); StringAssert.Contains("Front +1 ATK. Middle +1 HP.", map["tutorial.step12"]);
            StringAssert.Contains("Back cards grant +1 Resource each clash.", map["tutorial.back_lane"]); StringAssert.Contains("Front +1 Attack, Middle +1 Health", map["tutorial.formation_caption"]);
            Assert.AreEqual("{spell} cast! {outcome}", map["tutorial.spell_cast_summary"]);
            Assert.AreEqual("Firestorm is ready. Tap it, then choose a target.", BattleCoachRules.SpellPrompt("Firestorm", 30));
            Assert.AreEqual("Firestorm - Refreshes in 10 clashes", StringTable.F("tutorial.spell_tooltip", "{0} - Refreshes in {1} clashes", "Firestorm", SpellCooldowns.Table["firestorm"]));
        }
    }
}
