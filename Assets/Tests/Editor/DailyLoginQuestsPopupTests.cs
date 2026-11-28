using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-69 item 1: Daily Login and Quests as a popup over the dimmed Home. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class DailyLoginQuestsPopupTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private bool _prior;

        [SetUp]
        public void SetUp()
        {
            _prior = DailyLoginQuestsPresenter.PopupLayout;
            DailyLoginQuestsPresenter.PopupLayout = true;
            _dir = Path.Combine(Path.GetTempPath(), "MoDQuestsPopup_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            DailyLoginQuestsPresenter.PopupLayout = _prior;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private DailyLoginQuestsPresenter Open(System.Action onBack = null, System.Action onGo = null)
        {
            var go = new GameObject("QuestsPopupHost");
            _spawned.Add(go);
            var p = go.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBack ?? (() => { }), null, null, onGo);
            return p;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
        }

        private static Button TopButtonAt(Transform canvas, Vector2 point)
        {
            Graphic top = null;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.raycastTarget || !g.gameObject.activeInHierarchy || g.color.a <= 0.001f) continue;
                if (WorldRect(g.rectTransform).Contains(point)) top = g;
            }
            return top != null ? top.GetComponentInParent<Button>() : null;
        }

        [Test]
        public void ItIsAPopup_OverADim_WithTheHeaderAndTheDayChipsInOneRow()
        {
            DailyLoginQuestsPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.IsTrue(p.IsPopupForTests);
            Assert.IsTrue(canvas.Find("Dim").GetComponent<Image>().raycastTarget);
            Assert.IsNotNull(canvas.Find("Popup"));
            Assert.IsNotNull(canvas.Find("DailyLoginHeader/Title"));
            float y = float.NaN, lastX = float.NaN;
            for (int i = 0; i < 7; i++)
            {
                var chip = (RectTransform)canvas.Find("LoginDay_" + i);
                Assert.IsNotNull(chip, "day " + i);
                if (float.IsNaN(y)) y = chip.anchoredPosition.y; else Assert.AreEqual(y, chip.anchoredPosition.y, 0.01f, "one row");
                if (!float.IsNaN(lastX)) Assert.AreEqual(12f, chip.anchoredPosition.x - lastX - chip.sizeDelta.x, 0.01f, "a 12 px gap");
                lastX = chip.anchoredPosition.x;
            }
        }

        [Test]
        public void ThereAreThreeQuestRows_EachWithTextProgressRewardsAndGoOrClaim()
        {
            DailyLoginQuestsPresenter p = Open(onGo: () => { });
            Transform canvas = p.CanvasObjectForTests.transform;
            for (int i = 0; i < 3; i++)
            {
                Assert.IsNotNull(canvas.Find("QuestIcon_" + i), "icon " + i);
                Assert.IsNotNull(canvas.Find("QuestTitle_" + i), "text " + i);
                Assert.IsNotNull(canvas.Find("QuestBar_" + i), "progress bar " + i);
                Assert.IsNotNull(canvas.Find("RewardGold_" + i), "reward chips " + i);
                bool shown = canvas.Find("Btn_QuestGo_" + i).gameObject.activeSelf || canvas.Find("Btn_QuestClaim_" + i).gameObject.activeSelf || canvas.Find("QuestClaimed_" + i).gameObject.activeSelf;
                Assert.IsTrue(shown, "row " + i + " shows GO, CLAIM or CLAIMED");
            }
        }

        [Test]
        public void TheAvatarCameo_IsBottomLeft_280Wide_ClearOfThePopup_AndBreathes()
        {
            DailyLoginQuestsPresenter p = Open();
            Image cameo = p.AvatarCameoForTests;
            Assert.IsNotNull(cameo);
            RectTransform rt = cameo.rectTransform;
            Assert.AreEqual(280f, rt.sizeDelta.x, 0.01f);
            Assert.Less(rt.anchoredPosition.x + rt.sizeDelta.x, DailyLoginQuestsPresenter.PopX, "beside the popup, not over its rows");
            Assert.Greater(-rt.anchoredPosition.y + rt.sizeDelta.y, 900f, "at the bottom");
            Assert.IsFalse(cameo.raycastTarget);
            if (cameo.sprite != null) Assert.IsNotNull(cameo.GetComponent<FigureMotionRig>(), "the figure breathes through FigureMotionRig");
        }

        [Test]
        public void EveryButton_IsTheTopmostThingAtItsCentre()
        {
            DailyLoginQuestsPresenter p = Open(onGo: () => { });
            Transform canvas = p.CanvasObjectForTests.transform;
            int n = 0;
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
            {
                if (!b.interactable) continue;
                Rect r = WorldRect((RectTransform)b.transform);
                if (r.width < 1f) continue;
                Assert.AreSame(b, TopButtonAt(canvas, r.center), b.name + " is covered");
                n++;
            }
            Assert.GreaterOrEqual(n, 8, "Back, seven day chips and the quest buttons");
        }

        [Test]
        public void TextIsAtLeast22_AndStaysInsideThePopup()
        {
            DailyLoginQuestsPresenter p = Open(onGo: () => { });
            Transform canvas = p.CanvasObjectForTests.transform;
            Rect popup = WorldRect((RectTransform)canvas.Find("Popup"));
            foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                Rect r = WorldRect(t.rectTransform);
                Assert.GreaterOrEqual(r.xMin, popup.xMin - 1f, t.name);
                Assert.LessOrEqual(r.xMax, popup.xMax + 1f, t.name);
                Assert.GreaterOrEqual(r.yMin, popup.yMin - 1f, t.name);
                Assert.LessOrEqual(r.yMax, popup.yMax + 1f, t.name);
                Assert.GreaterOrEqual(t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize, 22, t.name);
            }
        }

        [Test]
        public void PressingTodaysChip_ClaimsTheLogin()
        {
            DailyLoginQuestsPresenter p = Open();
            PlayerProfile profile = SaveManager.SaveData;
            System.DateTime utc = ServerClock.UtcNow;
            Assert.IsFalse(DailyLoginQuestsService.IsLoginClaimedToday(profile, utc));
            int tier = DailyLoginQuestsService.CurrentLoginTier(profile);
            p.CanvasObjectForTests.transform.Find("LoginDay_" + tier).GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(DailyLoginQuestsService.IsLoginClaimedToday(SaveManager.SaveData, utc));
        }

        [Test]
        public void Back_ClosesThePopup_AndTellsHome()
        {
            int back = 0;
            DailyLoginQuestsPresenter p = Open(() => back++);
            p.CanvasObjectForTests.transform.Find("DailyLoginHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, back);
            Assert.IsNull(p.CanvasObjectForTests);
        }
    }
}
