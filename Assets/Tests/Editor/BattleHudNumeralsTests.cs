using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-187: written, NOT run (owner order 2026-10-06). The Battle HUD keeps exactly two persistent numerals: "Clash n/12" beside the timeline and "Reinforcements n" on the right rail.</summary>
    public class BattleHudNumeralsTests
    {
        [Test]
        public void TheTwoLabels_ReadAsSpecified()
        {
            Assert.AreEqual("Clash 3/12", BattleCombatHud.ClashText(3, 12));
            Assert.AreEqual("Clash 12/12", BattleCombatHud.ClashText(15, 12), "the counter never exceeds the cap");
            Assert.AreEqual("Reinforcements 3", BattleCombatHud.ReinforcementText(3));
            Assert.AreEqual("Reinforcements 0", BattleCombatHud.ReinforcementText(-1));
        }

        [Test]
        public void TheClashLabel_SitsCentredUnderTheTimeline_NotOnTheEnergyBar()      // CR-301: under the centre diamond
        {
            Rect l = BattleCombatHud.ClashLabelRect;
            Assert.AreEqual(BattleArenaV3Layout.TimelineBar.center.x, l.center.x, 1f, "centred under the strip");
            Assert.GreaterOrEqual(l.yMin, BattleArenaV3Layout.TimelineBar.center.y, "below the orbs' centre line");
            Assert.IsFalse(l.Overlaps(BattleCombatHud.EnergyBar));
            Assert.IsFalse(l.Overlaps(BattleArenaV3Layout.EnemyPlate));
        }

        [Test]
        public void TheReinforcementLabel_SitsJustAboveTheReserveStrip_ClearOfTheGrid()
        {
            // CR-522: the reserve is a strip in the bottom band; its label stands right above it (it used to stand under the right column, which is gone)
            Rect l = BattleCombatHud.ReinforcementLabelRect;
            Assert.GreaterOrEqual(l.yMin, BattleArenaV3Layout.HandPanel.yMax, "directly below the strip, no overlap (the enemy energy orb stands above it)"); Assert.LessOrEqual(l.yMin, BattleArenaV3Layout.HandPanel.yMax + 20f); Assert.IsFalse(l.Overlaps(BattleArenaV3Layout.HandPanel));
            Assert.IsTrue(Rect.MinMaxRect(48f, 32f, 1872f, 1048f).Contains(l.min) && Rect.MinMaxRect(48f, 32f, 1872f, 1048f).Contains(l.max), "inside the safe area");
            Assert.IsFalse(l.Overlaps(BattleArenaV3Layout.EnemyPlate));
            Assert.IsFalse(l.Overlaps(BattleArenaV3Layout.RedGridPiece));
        }

        [Test]
        public void TheOtherHudValues_AreGaugesNotText()
        {
            var view = typeof(BattleArenaV3View);
            Assert.IsNotNull(view.GetField("AtkGauge"), "lane ATK is a gauge");
            Assert.IsNotNull(view.GetField("OvfGauge"), "lane OVF is a gauge");
            Assert.IsNotNull(view.GetField("SpellPips"), "spell cost is pips");
        }
    }
}
