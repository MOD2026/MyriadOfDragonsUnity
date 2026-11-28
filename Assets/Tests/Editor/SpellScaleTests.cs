using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (r6 step 2): spell damage, heal and shield on units are multiplied like card Health (x2.5); Attack buffs and Avatar strikes are not; the tutorial enemy Firestorm keeps 4. Written, NOT run.</summary>
    public class SpellScaleTests
    {
        [SetUp] public void SetUp() { HealthMultiplier.SetForTests(2.5f); }
        [TearDown] public void TearDown() { HealthMultiplier.ResetForTests(); }

        private static PlayerBattleState State() => new PlayerBattleState(new List<Card>(), resourceCap: 20, turn1Resource: 20, startingAvatarHealth: 1000);
        private static BattleCardInstance Unit(int attack, int health, int rarity) => new BattleCardInstance(Card.FromData(new CardData { id = "u" + rarity, name = "u", art_file = "u.png", element = "Andras", type = "knight", rarity = rarity, attack = attack, health = health }), true, 0, 0);
        private static AvatarSpell Spell(string id) => AvatarSpell.CreateCatalog().Single(s => s.Id == id);

        [TestCase(SpellEffect.LaneDamage, 4, 10)]
        [TestCase(SpellEffect.LaneHeal, 4, 10)]
        [TestCase(SpellEffect.LaneShield, 5, 13)]
        [TestCase(SpellEffect.CrossLaneDamage, 1, 3)]
        [TestCase(SpellEffect.AllLaneDamage, 2, 5)]
        public void ScaleUnit_DamageHealShield_AreMultiplied_RoundHalfUp(SpellEffect effect, int magnitude, int expected) => Assert.AreEqual(expected, AvatarSpell.ScaleUnit(effect, magnitude));

        [TestCase(SpellEffect.LaneAttackBuff)]
        [TestCase(SpellEffect.AllLaneAttackBuff)]
        [TestCase(SpellEffect.AvatarStrike)]
        [TestCase(SpellEffect.DrawCards)]
        [TestCase(SpellEffect.Silence)]
        public void ScaleUnit_AttackBuffsAndAvatarStrikes_AreUnchanged(SpellEffect effect) => Assert.AreEqual(7, AvatarSpell.ScaleUnit(effect, 7));

        [Test] public void ScaleUnit_FollowsTheMultiplier_NotAHardcodedNumber() { HealthMultiplier.SetForTests(1f); Assert.AreEqual(4, AvatarSpell.ScaleUnit(SpellEffect.LaneDamage, 4)); }

        [Test]
        public void Firestorm_DamagesAUnitByTheScaledAmount()
        {
            AvatarSpell s = Spell("firestorm"); var opp = State(); BattleCardInstance u = Unit(7, 12, 7); int before = u.CurrentHealth; opp.Lanes[Lane.Front].Cards.Add(u);
            s.Cast(State(), opp, Lane.Front);
            Assert.AreEqual(before - HealthMultiplier.Apply(s.Magnitude), u.CurrentHealth);
            Assert.AreEqual(10, s.UnitMagnitude);
        }

        [Test]
        public void Firestorm_IntoAnUndefendedLane_StrikesTheAvatarWithTheUnscaledMagnitude()
        {
            AvatarSpell s = Spell("firestorm"); var opp = State(); int before = opp.AvatarHealth;
            int dealt = s.Cast(State(), opp, Lane.Front);
            Assert.AreEqual(s.Magnitude * LaneBattleResolver.AvatarDamageMultiplier, dealt, "Avatar damage is not multiplied by M");
            Assert.AreEqual(before - dealt, opp.AvatarHealth);
        }

        [Test]
        public void Mend_HealsTheScaledAmount()
        {
            AvatarSpell s = Spell("mend"); var me = State(); BattleCardInstance u = Unit(7, 12, 7); me.Lanes[Lane.Front].Cards.Add(u);
            u.ApplyDamage(u.MaxHealth - 1);
            s.Cast(me, State(), Lane.Front);
            Assert.AreEqual(System.Math.Min(u.MaxHealth, 1 + s.UnitMagnitude), u.CurrentHealth);
        }

        [Test]
        public void AttackBuffSpell_IsNotScaled()
        {
            AvatarSpell s = AvatarSpell.CreateCatalog().First(x => x.Effect == SpellEffect.LaneAttackBuff); var me = State(); BattleCardInstance u = Unit(5, 5, 5); me.Lanes[Lane.Front].Cards.Add(u); int before = u.Attack;
            s.Cast(me, State(), Lane.Front);
            Assert.AreEqual(before + s.Magnitude, u.Attack);
            Assert.AreEqual(s.Magnitude, s.UnitMagnitude);
        }

        [Test]
        public void AvatarStrikeSpell_IsNotScaled()
        {
            AvatarSpell s = AvatarSpell.CreateCatalog().First(x => x.Effect == SpellEffect.AvatarStrike); var opp = State(); int before = opp.AvatarHealth;
            int dealt = s.Cast(State(), opp, Lane.Front);
            Assert.AreEqual(System.Math.Min(s.Magnitude, before), dealt);
        }

        [Test]
        public void TutorialFirestorm_AsUnscaledUnitEffect_KeepsItsAuthoredFour_AndEverythingElse()
        {
            AvatarSpell s = Spell("firestorm"); AvatarSpell t = s.AsUnscaledUnitEffect();
            Assert.IsTrue(t.UnitEffectUnscaled); Assert.AreEqual(4, t.UnitMagnitude); Assert.AreEqual(s.Magnitude, t.Magnitude);
            Assert.AreEqual(s.Id, t.Id); Assert.AreEqual(s.EnergyCost, t.EnergyCost); Assert.AreEqual(s.CooldownTicks, t.CooldownTicks); Assert.AreEqual(s.Effect, t.Effect);
            var opp = State(); BattleCardInstance u = Unit(7, 12, 7); int before = u.CurrentHealth; opp.Lanes[Lane.Front].Cards.Add(u);
            t.Cast(State(), opp, Lane.Front);
            Assert.AreEqual(before - 4, u.CurrentHealth);
        }

        [TestCase("1-1", true)] [TestCase("1-2", true)] [TestCase("1-3", true)] [TestCase("1-4", false)] [TestCase("2-1", false)] [TestCase("", false)] [TestCase(null, false)]
        public void IsUnscaledFirestormStage_OnlyTheThreeTutorialStages(string stage, bool expected) => Assert.AreEqual(expected, BattleController.IsUnscaledFirestormStage(stage));

        [Test]
        public void UseUnscaledEnemyFirestorm_ReplacesOnlyTheEnemyFirestorm()
        {
            var go = new UnityEngine.GameObject("SpellScaleCtl") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            try
            {
                BattleController c = go.AddComponent<BattleController>();
                c.StartMatch(new List<Card> { Unit(3, 3, 3).Definition }, new List<Card> { Unit(3, 3, 3).Definition }, new BattleController.MatchEconomy(20, 20, 300), new BattleController.MatchEconomy(20, 20, 300));
                c.SetEnemySpellbookForTests(new List<AvatarSpell> { Spell("firestorm"), Spell("mend") });
                c.UseUnscaledEnemyFirestorm();
                Assert.IsTrue(c.EnemySpellbook[0].UnitEffectUnscaled); Assert.AreEqual(4, c.EnemySpellbook[0].UnitMagnitude);
                Assert.IsFalse(c.EnemySpellbook[1].UnitEffectUnscaled, "Mend stays multiplied");
                Assert.IsFalse(c.Spellbook.Any(x => x.UnitEffectUnscaled), "the player's spells are never touched");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test] public void EveryCatalogSpell_UnitMagnitudeIsAtLeastItsMagnitude_WhenMultiplierIsAboveOne() { foreach (AvatarSpell s in AvatarSpell.CreateCatalog()) Assert.GreaterOrEqual(s.UnitMagnitude, s.Magnitude, s.Id); }
    }
}
