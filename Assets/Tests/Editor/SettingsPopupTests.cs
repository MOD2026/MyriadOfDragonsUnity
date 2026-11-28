using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-69 item 1: Settings as a two-column popup. Six sections on the left, the selected section as a plain list on the right, a 4-column language grid, a Chat language row, Malay hidden until it is ready.
    /// The click proof is geometric: the top-most raycast graphic at every button's centre must lead to that button, which is what the smoke route's hit test checks in the player. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class SettingsPopupTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDSettingsPopup_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            StringTable.Clear();
            TextAsset shippedFlagsAsset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(shippedFlagsAsset, "the shipped release_flags.json is required for the picker tests");
            ReleaseFlags.Snapshot shippedFlags = ReleaseFlags.Parse(shippedFlagsAsset.text);
            shippedFlags.ms_ready = true;
            ReleaseFlags.SetSnapshotForTests(shippedFlags);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            ReleaseFlags.SetSnapshotForTests(null);
            StringTable.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private SettingsPresenter Open()
        {
            var go = new GameObject("SettingsPopupHost");
            _spawned.Add(go);
            var p = go.AddComponent<SettingsPresenter>();
            p.Initialize(onBackToHome: null);
            return p;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
        }

        /// <summary>The Button a click at the world point would reach: the last (top-most) active raycast graphic under the point, then the nearest Button up its parents.</summary>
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
        public void ItHasSixSections_AndOnlyTheSelectedOneIsDrawn()
        {
            SettingsPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.AreEqual(6, p.SectionCountForTests);
            for (int i = 0; i < 6; i++) Assert.IsNotNull(canvas.Find("SettingsSectionNav/Nav_" + i), "rail row " + i);
            string[][] owners = { new[] { "AudioRow" }, new[] { "ReducedMotionRow" }, new[] { "NotificationsRow", "HapticsRow" }, new[] { "LanguageRow" }, new[] { "LogoutRow" }, new[] { "HelpRow", "AboutRow" } };
            string[] all = owners.SelectMany(o => o).ToArray();
            for (int i = 0; i < 6; i++)
            {
                p.SelectSectionForTests(i);
                foreach (string row in all)
                    Assert.AreEqual(owners[i].Contains(row), canvas.Find("SettingsBody/" + row).gameObject.activeSelf, "section " + i + ", row " + row);
            }
        }

        [Test]
        public void TheRailAndTheList_AreInsideThePopup_AndNothingLeavesIt()
        {
            SettingsPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Rect popup = WorldRect((RectTransform)canvas.Find("SettingsBody/Popup"));
            for (int i = 0; i < 6; i++)
            {
                p.SelectSectionForTests(i);
                foreach (Graphic g in canvas.Find("SettingsBody").GetComponentsInChildren<Graphic>(false))
                {
                    if (g.name == "Dim" || g.name == "Popup" || g.name == "SettingsBody") continue;      // MT-87: the body root is the full-screen holder, not content
                    Rect r = WorldRect(g.rectTransform);
                    if (r.width < 1f) continue;
                    Assert.GreaterOrEqual(r.xMin, popup.xMin - 1f, "section " + i + ": " + g.name);
                    Assert.LessOrEqual(r.xMax, popup.xMax + 1f, "section " + i + ": " + g.name);
                    Assert.GreaterOrEqual(r.yMin, popup.yMin - 1f, "section " + i + ": " + g.name);
                    Assert.LessOrEqual(r.yMax, popup.yMax + 1f, "section " + i + ": " + g.name);
                }
            }
        }

        [Test]
        public void TheDim_TakesTheTaps_SoNothingUnderThePopupIsPressed()
        {
            SettingsPresenter p = Open();
            Image dim = p.CanvasObjectForTests.transform.Find("SettingsBody/Dim").GetComponent<Image>();
            Assert.IsTrue(dim.raycastTarget);
            Assert.Greater(dim.color.a, 0.3f, "a dimmed scene, not a clear cover");
        }

        [Test]
        public void EveryButton_OfEverySection_IsTheTopmostThingAtItsCentre()
        {
            SettingsPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            int checkedButtons = 0;
            for (int s = 0; s < 6; s++)
            {
                p.SelectSectionForTests(s);
                foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
                {
                    if (!b.interactable) continue;
                    Rect r = WorldRect((RectTransform)b.transform);
                    if (r.width < 1f) continue;      // a zero-size hidden hook is not a control
                    Button hit = TopButtonAt(canvas, r.center);
                    Assert.AreSame(b, hit, "section " + s + ": " + b.name + " is covered by " + (hit != null ? hit.name : "something with no click"));
                    checkedButtons++;
                }
            }
            Assert.Greater(checkedButtons, 15, "the rail, the chips, the toggles and the links were all checked");
        }

        [Test]
        public void TheLanguageGrid_HasFourColumns_AndEveryChipIsClickable()
        {
            SettingsPresenter p = Open();
            p.SelectSectionForTests(3);
            Transform lang = p.CanvasObjectForTests.transform.Find("SettingsBody/LanguageRow");
            string[][] choices = StringTable.Choices;
            Assert.GreaterOrEqual(choices.Length, 1, "The closed-test picker must expose at least one offered language.");
            var xs = new HashSet<int>();
            var ys = new HashSet<int>();
            for (int i = 0; i < choices.Length; i++)
            {
                Transform chip = lang.Find("Btn_Language_" + i);
                Assert.IsNotNull(chip, "chip " + i);
                Assert.IsTrue(chip.GetComponent<Image>().raycastTarget, "chip " + i + " takes the click");
                Assert.IsNotNull(chip.GetComponent<Button>(), "chip " + i);
                var rt = (RectTransform)chip;
                xs.Add(Mathf.RoundToInt(rt.anchoredPosition.x)); ys.Add(Mathf.RoundToInt(rt.anchoredPosition.y));
                Assert.GreaterOrEqual(rt.sizeDelta.y, 50f);
            }
            Assert.GreaterOrEqual(xs.Count, 1, "language chips need at least one column");
            Assert.LessOrEqual(xs.Count, 4, "language chips must stay within the four-column layout");
            Assert.AreEqual((choices.Length + 3) / 4, ys.Count, "four chips to a row, however many languages are offered");      // MT-109
        }

        [Test]
        public void ClickingAChip_ChoosesThatLanguage()
        {
            SettingsPresenter p = Open();
            p.SelectSectionForTests(3);
            Transform lang = p.CanvasObjectForTests.transform.Find("SettingsBody/LanguageRow");
            // Pick an offered language that is NOT already current, so the click has to change something.
            int target = System.Array.FindIndex(StringTable.Choices, c => c[0] != StringTable.Current);
            if (target < 0) Assert.Ignore("Only one language is offered in this configuration; nothing to switch to.");
            string code = StringTable.Choices[target][0];
            lang.Find("Btn_Language_" + target).GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(code, StringTable.Current);
            Assert.AreEqual(code, MyriadOfDragons.Data.SaveManager.SaveData.preferredLanguageCode);
        }

        [Test]
        public void EveryLanguageThePickerOffers_IsSavedAsChosen_NotAsEnglish()
        {
            SettingsPresenter p = Open();
            p.SelectSectionForTests(3);
            PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            foreach (string[] choice in StringTable.Choices)
            {
                p.SelectLanguageForTests(choice[0]);
                Assert.AreEqual(choice[0], profile.preferredLanguageCode, choice[0] + " must be stored as itself (es-419 and ms used to fall back to en)");
            }
        }

        [Test]
        public void TheMalayChip_IsNotThereWhileMalayIsNotReady_AndTheGridHasOneChipPerOfferedLanguage()
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text);
            s.ms_ready = false;
            ReleaseFlags.SetSnapshotForTests(s);
            SettingsPresenter p = Open();
            p.SelectSectionForTests(3);
            Transform lang = p.CanvasObjectForTests.transform.Find("SettingsBody/LanguageRow");
            int chips = lang.Cast<Transform>().Count(t => t.name.StartsWith("Btn_Language_"));
            Assert.AreEqual(StringTable.Choices.Length, chips, "one chip per offered language, and Malay is not one of them");      // MT-108: the grid grows with the offered list
            Assert.IsFalse(lang.GetComponentsInChildren<Text>(true).Any(t => t.text == "Bahasa Melayu"));
        }

        [Test]
        public void TheChatLanguageRow_Exists_AndCyclesThroughTheOfferedLanguages()
        {
            PlayerPrefs.DeleteKey("mod.chat.language");
            ReleaseFlags.Snapshot withChat = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text);      // MT-143: the row exists only while Chat is on (the shipped closed-test flags have it off)
            withChat.ms_ready = true; withChat.social_network = true; withChat.chat = true;
            ReleaseFlags.SetSnapshotForTests(withChat);
            SettingsPresenter p = Open();
            p.SelectSectionForTests(3);
            Transform lang = p.CanvasObjectForTests.transform.Find("SettingsBody/LanguageRow");
            Assert.IsNotNull(lang.Find("ChatLanguageCaption"));
            Button chat = lang.Find("Btn_ChatLanguage").GetComponent<Button>();
            Assert.AreEqual(string.Empty, ChatLanguagePref.Code, "starts as the game language");
            chat.onClick.Invoke();
            Assert.AreEqual(StringTable.Choices[0][0], ChatLanguagePref.Code);
            for (int i = 0; i < StringTable.Choices.Length + 1; i++) chat.onClick.Invoke();      // MT-87: the cycle is Same-as-game plus each offered language, so a full turn is one more than the language count
            Assert.AreEqual(StringTable.Choices[0][0], ChatLanguagePref.Code, "a full turn comes back to the same language");
            PlayerPrefs.DeleteKey("mod.chat.language");
        }

        [Test]
        public void BackIsAtTheTopLeftOfTheSafeArea_AndAboveEverythingElse()
        {
            // MT-87: every screen's Back (UiBackButton) sits at the safe-area origin, top left; Settings follows that, so the old "popup top right" is retired.
            SettingsPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Button back = canvas.Find("SettingsHeader/Btn_Back").GetComponent<Button>();
            Rect popup = WorldRect((RectTransform)canvas.Find("SettingsBody/Popup"));
            Rect r = WorldRect((RectTransform)back.transform);
            Assert.Less(r.center.x, popup.center.x, "left half");
            Assert.Greater(r.center.y, popup.center.y, "top half");
            Assert.AreSame(back, TopButtonAt(canvas, r.center));
        }
    }
}
