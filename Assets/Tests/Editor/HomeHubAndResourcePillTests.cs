using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class HomeHubAndResourcePillTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHubPill_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (string n in new[] { "QuestsEventsHub", "CollectionHub", "ShopCanvas" })
            { GameObject g = GameObject.Find(n); if (g != null) Object.DestroyImmediate(g); }
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private HomePagePresenter NewHome()
        {
            _host = new GameObject("HubPillHome");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            return home;
        }

        [Test]
        public void QuestsRailItem_OpensDailyLoginDirectly_AndThereIsNoHubAnyMore()
        {
            // CR-157 (MS-30 / D60): the Quests/Events hub launcher was removed; the QUESTS rail item opens Daily Login + Quests itself.
            HomePagePresenter home = NewHome();
            Button quests = home.HomeCanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == "HomeRail_Quests");
            Assert.IsNotNull(quests, "the QUESTS rail item is a real button");
            quests.onClick.Invoke();
            Assert.IsNull(GameObject.Find("QuestsEventsHub"), "no hub launcher");
            Assert.IsNotNull(GameObject.Find("DailyLoginQuestsCanvas"), "the rail item opens the real Daily Login screen.");
        }

        /// <summary>The baked Home HUD has four value slots plus a "+": Gold, Gems, Stamina (slots 1-3) and Materials (slot 4). Slots
        /// 1-3 are real hit regions that open the Shop; the Materials slot is displayed only and owns no hit region.</summary>
        [Test]
        public void HomeHudSlots_OneToThree_OpenTheShop_MaterialsSlotHasNoHitRegion()
        {
            foreach (string slot in new[] { "HudPill_Gold", "HudPill_Gems", "HudPill_Stamina" })
            {
                HomePagePresenter home = NewHome();
                GameObject canvas = home.HomeCanvasObjectForTests;
                Button b = canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == slot);
                Assert.IsNotNull(b, slot + " has a hit region.");
                Assert.IsTrue(b.interactable, slot);
                Assert.IsTrue(b.targetGraphic != null && b.targetGraphic.raycastTarget, slot + " owns the tap (raycastable).");

                b.onClick.Invoke();
                Assert.IsNotNull(GameObject.Find("ShopCanvas"), slot + " opens the real Shop.");

                CampaignMapPresenter.CleanupStaleMetagameCanvases();
                GameObject shop = GameObject.Find("ShopCanvas");
                if (shop != null) Object.DestroyImmediate(shop);
                Object.DestroyImmediate(_host);
                _host = null;
            }

            HomePagePresenter fresh = NewHome();
            GameObject c = fresh.HomeCanvasObjectForTests;
            Assert.IsNull(c.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == "HudPill_Materials"),
                "Materials is displayed only: slot 4 has no hit region.");
            Text medals = c.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "HudValue_Materials");
            Assert.IsNotNull(medals, "The Materials value is drawn in the 4th baked slot.");
            Assert.IsFalse(medals.raycastTarget, "...as decoration, never an input owner.");
        }

        [Test]
        public void HomeHudValues_AreBoundIntoTheExistingSlots_ThroughTheSharedFormat()
        {
            SaveManager.Load();
            SaveManager.SaveData.gold = 10520; SaveManager.SaveData.gems = 48;
            SaveManager.SaveData.stamina = 59; SaveManager.SaveData.maxStamina = 100;
            HomePagePresenter home = NewHome();
            Transform c = home.HomeCanvasObjectForTests.transform;
            Assert.AreEqual(WalletFormat.Number(10520), c.GetComponentsInChildren<Text>(true).First(t => t.name == "HudValue_Gold").text);
            Assert.AreEqual(WalletFormat.Number(48), c.GetComponentsInChildren<Text>(true).First(t => t.name == "HudValue_Gems").text);
            Assert.AreEqual(WalletFormat.Stamina(59, 100), c.GetComponentsInChildren<Text>(true).First(t => t.name == "HudValue_Stamina").text);
        }

        /// <summary>The baked Stamina slot is about 92 px wide. A 3-digit/3-digit value ("100/100") must stay on one line inside that slot at
        /// or above the 22 px floor, and the slot must not extend past its own pill (so it can never spill onto a neighbour's hit region).</summary>
        [Test]
        public void HomeStaminaValue_ThreeByThreeDigits_StaysOneLineInItsSlot_AndInsideItsPill()
        {
            SaveManager.Load();
            SaveManager.SaveData.stamina = 100; SaveManager.SaveData.maxStamina = 100;
            HomePagePresenter home = NewHome();
            Transform topHud = home.HomeCanvasObjectForTests.transform.Find("TopHud");
            Text value = topHud.Find("HudValue_Stamina").GetComponent<Text>();
            RectTransform pill = (RectTransform)topHud.Find("HudPill_Stamina");

            Assert.AreEqual("100/100", value.text);
            Assert.AreEqual(HorizontalWrapMode.Overflow, value.horizontalOverflow, "never wraps");
            Assert.GreaterOrEqual(value.fontSize, HomeArtBoundLayout.HudValueFontFloor, "stays at or above the readable floor");
            // The slot is placed from the art rect (anchors), so measure it in 1920 reference pixels rather than the EditMode canvas size.
            float slotRefWidth = HomeArtBoundLayout.StaminaText.width * 1920f / HomeArtBoundLayout.SrcW;
            Assert.LessOrEqual(value.preferredWidth, slotRefWidth + 0.5f, "fits its slot on one line");

            RectTransform slot = (RectTransform)value.transform;
            Assert.GreaterOrEqual(slot.anchorMin.x, pill.anchorMin.x - 0.0005f, "slot starts inside its pill");
            Assert.LessOrEqual(slot.anchorMax.x, pill.anchorMax.x + 0.0005f, "slot ends inside its pill (no spill onto the next hit region)");
        }
    }
}
