using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S2): Hex V2: up to 3 activations on later clashes, once per clash, stricter eligibility (a clash with no living enemy unit in the lane spends nothing). Written, NOT run.</summary>
    public class HexSkillV2Tests
    {
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); HealthMultiplier.SetForTests(1f); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); HealthMultiplier.ResetForTests(); }

        private static Card Make(string id, string type = "warrior") => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = 3, attack = 3, health = 3 });

        /// <summary>A Hex-archetype attacker (the real warrior id) with sturdy health, and a sturdy plain defender with a weak attack.</summary>
        private static (LaneState a, LaneState b, BattleCardInstance hex, BattleCardInstance dummy) Board(int skillLevel)
        {
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            var hex = new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: 100, skillLevel: skillLevel); hex.BuffMaxHealth(500);
            var dummy = new BattleCardInstance(Make("dummy_wall"), false, 0, 0); dummy.BuffMaxHealth(5000);
            a.Cards.Add(hex); b.Cards.Add(dummy);
            return (a, b, hex, dummy);
        }

        private static int Dealt(BattleCardInstance target, System.Action clash) { int before = target.CurrentHealth; clash(); return before - target.CurrentHealth; }

        [Test]
        public void Hex_FirstClash_DoesNotActivate()
        {
            var (a, b, hex, dummy) = Board(3);
            Assert.AreEqual(CardTriggerAbility.HexSpark, hex.Ability); Assert.IsTrue(hex.SkillsV2);
            Assert.AreEqual(hex.Attack, Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)), "clash 1: the unit's own attack only");
            Assert.AreEqual(0, hex.SkillV2Budget.Used);
        }

        [TestCase(1, 2)] [TestCase(2, 3)] [TestCase(3, 4)] [TestCase(4, 6)] [TestCase(5, 8)]
        public void Hex_Damage_IsPerActivation_ForEachLevel(int level, int perActivation)
        {
            var (a, b, hex, dummy) = Board(level);
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(hex.Attack + perActivation, Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)), "clash 2: attack plus one activation");
        }

        [Test]
        public void Hex_ActivatesOnThreeDifferentLaterClashes_ThenStops()
        {
            var (a, b, hex, dummy) = Board(3);
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Hex, 3), extraClashes = 0;
            for (int clash = 1; clash <= 8; clash++) { int d = Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)); if (d == hex.Attack + per) extraClashes++; else Assert.AreEqual(hex.Attack, d, "clash " + clash); }
            Assert.AreEqual(3, extraClashes); Assert.AreEqual(3, hex.SkillV2Budget.Used); Assert.AreEqual(0, hex.SkillV2Budget.Remaining);
        }

        [Test]
        public void Hex_TotalPerBattle_EqualsTheTable_WhenAllThreeHit([Values(1, 2, 3, 4, 5)] int level)
        {
            var (a, b, hex, dummy) = Board(level);
            int before = dummy.CurrentHealth; for (int clash = 1; clash <= 10; clash++) LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(10 * hex.Attack + CardSkillsV2.TotalFor(CardSkillsV2.Hex, level), before - dummy.CurrentHealth);
        }

        [Test]
        public void Hex_SkipsAClashWithNoOpposingUnit_WithoutSpendingAnActivation()
        {
            var (a, b, hex, dummy) = Board(3);
            LaneBattleResolver.ResolveLaneClash(a, b);                  // clash 1
            b.Cards.Clear();                                             // clash 2 and 3: nothing opposes the card
            LaneBattleResolver.ResolveLaneClash(a, b); LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(0, hex.SkillV2Budget.Used, "the stricter reading: no opposing unit, no activation");
            b.Cards.Add(dummy);
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Hex, 3);
            Assert.AreEqual(hex.Attack + per, Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)), "the first clash with a target spends the first activation");
            Assert.AreEqual(1, hex.SkillV2Budget.Used);
        }

        [Test]
        public void Hex_OnlyWithTheFlagOn_FlagOffKeepsTheOldFirstClashSpark()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            var caster = new BattleCardInstance(Make("goblin_caster", "strategist"), true, 0, 0); caster.BuffMaxHealth(500);
            var dummy = new BattleCardInstance(Make("dummy_wall"), false, 0, 0); dummy.BuffMaxHealth(5000);
            a.Cards.Add(caster); b.Cards.Add(dummy);
            Assert.IsFalse(caster.SkillsV2); Assert.AreEqual(CardTriggerAbility.HexSpark, caster.Ability);
            Assert.AreEqual(caster.Attack + 1, Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)), "flag off: one damage on the first clash, as before");
        }

        [Test]
        public void Hex_TwoCardsInOneLane_EachHasItsOwnBudget_OncePerClashEach()
        {
            var (a, b, hex, dummy) = Board(3);
            var hex2 = new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: 100, skillLevel: 3); hex2.BuffMaxHealth(500); a.Cards.Add(hex2);
            LaneBattleResolver.ResolveLaneClash(a, b);
            int per = CardSkillsV2.PerActivation(CardSkillsV2.Hex, 3);
            Assert.AreEqual(hex.Attack + hex2.Attack + 2 * per, Dealt(dummy, () => LaneBattleResolver.ResolveLaneClash(a, b)), "clash 2: both cards activate once");
        }

        [Test]
        public void Hex_Simultaneous_BothSidesPlannedFromTheSameSnapshot()
        {
            var a = new LaneState(Lane.Middle); var b = new LaneState(Lane.Middle);
            var ha = new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: 100, skillLevel: 3); ha.BuffMaxHealth(500);
            var hb = new BattleCardInstance(Make("warrior"), false, 0, 0, cardLevel: 100, skillLevel: 3); hb.BuffMaxHealth(500);
            a.Cards.Add(ha); b.Cards.Add(hb);
            LaneBattleResolver.ResolveLaneClash(a, b);
            int da = ha.MaxHealth - ha.CurrentHealth, db = hb.MaxHealth - hb.CurrentHealth;
            LaneBattleResolver.ResolveLaneClash(a, b);
            Assert.AreEqual(ha.MaxHealth - ha.CurrentHealth - da, hb.MaxHealth - hb.CurrentHealth - db, "mirrored units take the same damage in clash 2: no first-mover advantage");
        }

        [Test] public void Hex_TheOneConstant_DecidesTheEligibilityReading() => Assert.IsFalse(CardSkillsV2.HexNoOpposingUnitSpendsActivation);
    }
}
