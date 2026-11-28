using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-470 guards: the lane legend exists while placing, its numbers come from the rules constants, it fits the board band, and its keys are in every language table. Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class BattleLaneLegendTests
    {
        [Test]
        public void TheBonusTexts_CarryTheNumbersOfTheRulesConstants()
        {
            Assert.AreEqual(BattleController.FrontLaneAttackBonus, BattleLaneLegend.BonusValue(Lane.Front));
            Assert.AreEqual(BattleController.MiddleLaneHealthBonus, BattleLaneLegend.BonusValue(Lane.Middle));
            Assert.AreEqual(BattleController.BackLaneEnergyPerCard, BattleLaneLegend.BonusValue(Lane.Back));
            StringAssert.Contains(BattleController.FrontLaneAttackBonus.ToString(), BattleLaneLegend.BonusText(Lane.Front));
            StringAssert.Contains(BattleController.MiddleLaneHealthBonus.ToString(), BattleLaneLegend.BonusText(Lane.Middle));
            StringAssert.Contains(MyriadOfDragons.UI.BattleV2HudLogic.NumberText(BattleRules.BackLaneResourcePerClash), BattleLaneLegend.BonusText(Lane.Back));      // P2455: the Back lane text carries the Resource per clash
            StringAssert.Contains("ATK", BattleLaneLegend.BonusText(Lane.Front)); StringAssert.Contains("HP", BattleLaneLegend.BonusText(Lane.Middle)); StringAssert.Contains("Resource", BattleLaneLegend.BonusText(Lane.Back));
            StringAssert.StartsWith("Front", BattleLaneLegend.FullText(Lane.Front));
        }

        [Test]
        public void TheThreePlates_FitTheBandBetweenTheBoardAndTheHandTray_WithoutOverlap()
        {
            Rect tray = BattleArenaV3Layout.TrayCell(0);
            float boardBottom = Mathf.Max(BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(2, 0)).yMax, BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(2, 2)).yMax);
            for (int i = 0; i < 3; i++)
            {
                Rect r = BattleLaneLegend.PlateRect(i);
                Assert.GreaterOrEqual(r.yMin, boardBottom, "below the last row of slots");
                Assert.LessOrEqual(r.yMax, tray.yMin, "above the hand tray");
                Assert.IsFalse(r.Overlaps(BattleArenaV3Layout.SpellRail), "clear of the spell rail");
                Assert.GreaterOrEqual(r.xMin, 0f); Assert.LessOrEqual(r.xMax, 1920f, "on the canvas");      // P2489: since CR-536 (8402a25ee) the three plates stand in one centred row UNDER the board (Left 420, 3 x 340 + 2 x 30), no longer on the half of the board (960)
                if (i > 0) Assert.IsFalse(r.Overlaps(BattleLaneLegend.PlateRect(i - 1)));
            }
            Assert.AreEqual(960f, (BattleLaneLegend.PlateRect(0).xMin + BattleLaneLegend.PlateRect(2).xMax) * 0.5f, 1f, "the row of three plates is centred on the canvas, under the board");
        }

        [Test]
        public void TheLegend_HasThreeLabelsAtTheTextFloor_AndStartsHidden()
        {
            var canvas = new GameObject("c", typeof(RectTransform));
            try
            {
                GameObject root = BattleLaneLegend.Build(canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                Assert.IsFalse(root.activeSelf, "hidden until the placing screen shows it");
                Text[] texts = root.GetComponentsInChildren<Text>(true);
                Assert.AreEqual(3, texts.Length);
                foreach (Text t in texts) { Assert.GreaterOrEqual(t.fontSize, BattleLaneLegend.MinFitPx, "never below the fit floor"); Assert.LessOrEqual(t.fontSize, 20, "FR: 20 px captions (2c0449da2)"); }      // P2489: the captions are capped at 20 px since 2c0449da2; the 22 floor was the CR-470 value
                foreach (Lane lane in BattleLaneLegend.Lanes) Assert.IsNotNull(root.transform.Find("LaneLegend_" + lane), lane.ToString());
                Assert.AreEqual(3, root.GetComponentsInChildren<Text>(true).Count(t => t.text.Contains(BattleLaneLegend.BonusText(Lane.Front)) || t.text.Contains(BattleLaneLegend.BonusText(Lane.Middle)) || t.text.Contains(BattleLaneLegend.BonusText(Lane.Back))));
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void TheArt_Exists_AndEveryLanguageTable_HasTheSevenKeys()
        {
            Assert.IsNotNull(Resources.Load<Sprite>(BattleLaneLegend.PlateResource));
            foreach (Lane lane in BattleLaneLegend.Lanes) Assert.IsNotNull(Resources.Load<Sprite>(BattleLaneLegend.PlaqueResource(lane)), lane.ToString());
            string[] keys = { "front", "middle", "back", "bonus_atk", "bonus_hp", "bonus_energy", "per_clash" };
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Resources/Localization"), "*.json"))
            {
                string text = File.ReadAllText(file);
                foreach (string k in keys) StringAssert.Contains("\"battlelanelegend." + k + "\"", text, Path.GetFileName(file));
            }
        }
    }
}
