using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P2030): spell description text from templates. The expected texts are for the SHIPPED magnitudes at M = 2.5 (unit damage, heal and shield x2.5 half up; Attack buffs, Avatar strikes, draws and silence unscaled). Written, NOT run.</summary>
    public class SpellDescriptionTests
    {
        [SetUp] public void SetUp() { HealthMultiplier.SetForTests(2.5f); }
        [TearDown] public void TearDown() { HealthMultiplier.ResetForTests(); }

        private static readonly (string id, string effect, int magnitude, int secondary, string text)[] Expected =
        {
            ("firestorm", "LaneDamage", 4, 0, "Deal 10 damage to every enemy unit in a lane."),
            ("mend", "LaneHeal", 4, 0, "Restore 10 Health to every friendly unit in a lane."),
            ("war_cry", "LaneAttackBuff", 2, 0, "Permanently grant +2 Attack to a friendly lane."),
            ("divine_bolt", "AvatarStrike", 100, 0, "Strike the enemy Avatar directly for 100."),
            ("cinder_lash", "LaneDamage", 2, 0, "Deal 5 damage to every enemy unit in a lane."),
            ("ember_wave", "LaneDamage", 3, 0, "Deal 8 damage to every enemy unit in a lane."),
            ("fault_line", "LaneDamage", 5, 0, "Deal 13 damage to every enemy unit in a lane."),
            ("vital_spark", "LaneHeal", 2, 0, "Restore 5 Health to every friendly unit in a lane."),
            ("renewal", "LaneHeal", 6, 0, "Restore 15 Health to every friendly unit in a lane."),
            ("rallying_gale", "LaneAttackBuff", 1, 0, "Permanently grant +1 Attack to a friendly lane."),
            ("banner_of_ashes", "LaneAttackBuff", 3, 0, "Permanently grant +3 Attack to a friendly lane."),
            ("sun_lance", "AvatarStrike", 75, 0, "Strike the enemy Avatar directly for 75."),
            ("stone_judgment", "AvatarStrike", 120, 0, "Strike the enemy Avatar directly for 120."),
            ("tempest_brand", "LaneDamage", 3, 0, "Deal 8 damage to every enemy unit in a lane."),
            ("magma_rend", "LaneDamage", 6, 0, "Deal 15 damage to every enemy unit in a lane."),
            ("blood_price", "AvatarStrike", 90, 0, "Strike the enemy Avatar directly for 90."),
            ("grave_mend", "LaneHeal", 9, 0, "Restore 23 Health to every friendly unit in a lane."),
            ("celestial_verdict", "AvatarStrike", 150, 0, "Strike the enemy Avatar directly for 150."),
            ("aegis_return", "LaneHeal", 7, 0, "Restore 18 Health to every friendly unit in a lane."),
            ("ember_guard", "LaneShield", 5, 0, "Grant a Shield absorbing 13 damage to every friendly unit in a lane."),
            ("earthward", "LaneShield", 7, 0, "Grant a Shield absorbing 18 damage to every friendly unit in a lane."),
            ("stonewall", "LaneShield", 8, 0, "Grant a Shield absorbing 20 damage to every friendly unit in a lane."),
            ("veil_of_zeus", "LaneShield", 10, 0, "Grant a Shield absorbing 25 damage to every friendly unit in a lane."),
            ("cleansing_root", "Cleanse", 0, 0, "Remove the Vulnerability mark from every friendly unit in a lane."),
            ("gale_break", "Dispel", 0, 0, "Remove Shield from every enemy unit in a lane."),
            ("infernal_mark", "Vulnerability", 0, 0, "Mark every enemy unit in a lane: their next hit taken deals +1 damage."),
            ("thunder_decree", "AllLaneAttackBuff", 1, 0, "Permanently grant +1 Attack to every friendly lane."),
            ("ashfall", "CrossLaneDamage", 4, 1, "Deal 10 damage to every enemy unit in a lane, and 3 to each adjacent lane."),
            ("stormchain", "CrossLaneDamage", 3, 2, "Deal 8 damage to every enemy unit in a lane, and 5 to each adjacent lane."),
            ("scorched_sky", "AllLaneDamage", 3, 0, "Deal 8 damage to every enemy unit, independently, in all three enemy lanes."),
            ("leyline_draw", "DrawCards", 2, 0, "Draw 2 cards."),
            ("oracle_sight", "DrawCards", 2, 0, "Draw 2 cards."),
            ("windstep", "Reposition", 0, 0, "Move one friendly unit to an adjacent lane."),
            ("seismic_swap", "Reposition", 0, 0, "Exchange two friendly units' lanes."),
            ("volcanic_prison", "Silence", 1, 0, "Silence one enemy unit's triggered ability for 1 clash."),
            ("titan_seal", "Silence", 2, 0, "Silence one enemy unit's triggered ability for 2 clashes.")
        };

        [Test] public void TheTable_CoversAll36CatalogSpells() { Assert.AreEqual(36, Expected.Length); CollectionAssert.AreEquivalent(AvatarSpell.CreateCatalog().Select(x => x.Id).ToArray(), Expected.Select(e => e.id).ToArray()); }

        [Test]
        public void EverySpell_FilledEnglishText_EqualsTheExpectedText_ForTheShippedMagnitudes()
        {
            foreach (var e in Expected)
            {
                AvatarSpell s = AvatarSpell.CreateCatalog().Single(x => x.Id == e.id);
                Assert.AreEqual(e.effect, s.Effect.ToString(), e.id); Assert.AreEqual(e.magnitude, s.Magnitude, e.id); Assert.AreEqual(e.secondary, s.SecondaryMagnitude, e.id);
                Assert.AreEqual(e.text, s.FilledEnglishDescription, e.id);
                StringAssert.DoesNotContain("{value", s.FilledEnglishDescription, e.id + ": no placeholder is left");
            }
        }

        [Test]
        public void EverySpell_EnglishTemplate_HasNoHardcodedMagnitude_OnlyPlaceholders()
        {
            foreach (AvatarSpell s in AvatarSpell.CreateCatalog())
            {
                bool takesValue = s.Effect != SpellEffect.Reposition && s.Effect != SpellEffect.Cleanse && s.Effect != SpellEffect.Dispel && s.Effect != SpellEffect.Vulnerability;
                if (takesValue) StringAssert.Contains("{value}", s.EnglishDescription, s.Id);
                if (s.Effect == SpellEffect.CrossLaneDamage) StringAssert.Contains("{value2}", s.EnglishDescription, s.Id);
            }
        }

        [Test]
        public void AChangedMultiplier_ChangesTheText_ForScaledSpellsOnly()
        {
            AvatarSpell fire = AvatarSpell.CreateCatalog().Single(x => x.Id == "firestorm"), strike = AvatarSpell.CreateCatalog().Single(x => x.Id == "divine_bolt"), buff = AvatarSpell.CreateCatalog().Single(x => x.Id == "war_cry");
            string fire25 = fire.FilledEnglishDescription, strike25 = strike.FilledEnglishDescription, buff25 = buff.FilledEnglishDescription;
            HealthMultiplier.SetForTests(2f);
            Assert.AreNotEqual(fire25, fire.FilledEnglishDescription); StringAssert.Contains("Deal 8 damage", fire.FilledEnglishDescription);
            Assert.AreEqual(strike25, strike.FilledEnglishDescription, "an Avatar strike is not scaled"); Assert.AreEqual(buff25, buff.FilledEnglishDescription, "an Attack buff is not scaled");
        }

        [Test]
        public void TheTutorialEnemyFirestorm_ShowsItsOwnFour()
        {
            AvatarSpell t = AvatarSpell.CreateCatalog().Single(x => x.Id == "firestorm").AsUnscaledUnitEffect();
            StringAssert.Contains("Deal 4 damage", t.FilledEnglishDescription);
        }

        [Test]
        public void FillTemplate_Pure_ReplacesValue2BeforeValue_AndToleratesNullAndNoPlaceholders()
        {
            Assert.AreEqual("Deal 10 damage, and 3 to each adjacent lane.", AvatarSpell.FillTemplate("Deal {value} damage, and {value2} to each adjacent lane.", 10, 3));
            Assert.AreEqual("plain", AvatarSpell.FillTemplate("plain", 1, 2)); Assert.AreEqual(string.Empty, AvatarSpell.FillTemplate(null, 1, 2));
            Assert.AreEqual("7 and 7", AvatarSpell.FillTemplate("{value} and {value}", 7, 0));
        }
    }
}
