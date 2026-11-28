using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// UI_BETA Avatar_SpellLoadout_Revised_Assets Spell Loadout binding: finished world backdrop +
    /// three school images (Sprite mode 1, 100 PPU, pivot 0.5/0.5). Art is non-raycast; only
    /// presenter-owned controls take taps. The rejected wireframe state overlays are not bound - the
    /// presenter exposes no Loading/Empty/Locked/Error surface, only a status line. The reduced-motion
    /// rasters are byte-identical and this screen has no motion, so one static sprite serves both.
    /// </summary>
    public class SpellLoadoutArtBindingTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDSpellArt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private SpellLoadoutPickerPresenter Open(System.Action onBack = null)
        {
            var go = new GameObject("SpellArtHost");
            _spawned.Add(go);
            var p = go.AddComponent<SpellLoadoutPickerPresenter>();
            p.Initialize(onBack);
            return p;
        }

        private static Sprite Revised(string name) => Resources.Load<Sprite>(SpellLoadoutUiLibrary.RevisedResourceRoot + name);

        [TestCase(SpellLoadoutUiLibrary.RevisedBackdropName)]
        [TestCase(SpellLoadoutUiLibrary.RevisedSchoolPnevmasName)]
        [TestCase(SpellLoadoutUiLibrary.RevisedSchoolKtiniName)]
        [TestCase(SpellLoadoutUiLibrary.RevisedSchoolAndrasName)]
        public void RevisedAsset_LoadsFromItsResourcesPath_WithCenterPivot(string name)
        {
            Sprite s = Revised(name);
            Assert.IsNotNull(s, "Approved asset missing at " + SpellLoadoutUiLibrary.RevisedResourceRoot + name);
            Assert.AreEqual(100f, s.pixelsPerUnit, 0.01f, "Importer contract: 100 PPU.");
            Assert.AreEqual(0.5f, s.pivot.x / s.rect.width, 0.001f);
            Assert.AreEqual(0.5f, s.pivot.y / s.rect.height, 0.001f);
        }

        [Test]
        public void Backdrop_IsTheRevisedFinishedArt_FullBleed_AndNonRaycast()
        {
            SpellLoadoutPickerPresenter p = Open();
            Image bg = p.CanvasObjectForTests.transform.Find("Background").GetComponent<Image>();
            Assert.AreSame(SpellLoadoutUiLibrary.LoadShell(), bg.sprite);
            Assert.AreEqual(16f / 9f, bg.sprite.rect.width / bg.sprite.rect.height, 0.01f, "CR-159: the Spell Library backdrop is a full-bleed 16:9 piece (the kit file is 1672x941)");
            Assert.IsFalse(bg.raycastTarget);
            Assert.IsFalse(p.CanvasObjectForTests.transform.Find("BackgroundBacking").GetComponent<Image>().raycastTarget);
        }

        [Test]
        public void SchoolSprites_AreTheRevisedFinishedArt()
        {
            Assert.AreSame(Revised(SpellLoadoutUiLibrary.RevisedSchoolPnevmasName), SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Pnevmas));
            Assert.AreSame(Revised(SpellLoadoutUiLibrary.RevisedSchoolKtiniName), SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Ktini));
            Assert.AreSame(Revised(SpellLoadoutUiLibrary.RevisedSchoolAndrasName), SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Andras));
        }

        [Test]
        public void SchoolIcons_UseOnlyTheApprovedSchoolSprites_AndAreNonRaycast()
        {
            SpellLoadoutPickerPresenter p = Open();
            var approved = new HashSet<Sprite>
            {
                SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Pnevmas),
                SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Ktini),
                SpellLoadoutUiLibrary.LoadSchool(SpellSchool.Andras),
            };
            Image[] icons = p.CanvasObjectForTests.GetComponentsInChildren<Image>(true).Where(i => i.name == "SchoolIcon").ToArray();
            foreach (Image icon in icons)
            {
                if (icon.sprite != null) Assert.IsTrue(approved.Contains(icon.sprite), "Unapproved sprite on a school icon.");
                Assert.IsFalse(icon.raycastTarget, "School art is non-raycast.");
                Assert.IsTrue(icon.preserveAspect, "Portrait-aspect school art must never be stretched.");
            }
        }

        [Test]
        public void OnlyControls_TakeTaps_AndAllArtIsNonRaycast()
        {
            SpellLoadoutPickerPresenter p = Open();
            Graphic[] stray = p.CanvasObjectForTests.GetComponentsInChildren<Graphic>(true)
                .Where(g => g.raycastTarget && g.GetComponentInParent<Selectable>(true) == null).ToArray();
            Assert.AreEqual(0, stray.Length, "Decoration must not take taps: " + string.Join(", ", stray.Select(g => g.name)));
        }

        [Test]
        public void ConfirmAndBack_KeepTheirControls_AndTeardownLeavesNoCanvas()
        {
            bool back = false;
            SpellLoadoutPickerPresenter p = Open(() => back = true);
            Button[] buttons = p.CanvasObjectForTests.GetComponentsInChildren<Button>(true);
            Assert.IsNotNull(buttons.FirstOrDefault(b => b.name == "Btn_ConfirmLoadout"));
            buttons.First(b => b.name == "Btn_Back").onClick.Invoke();
            Assert.IsTrue(back, "Back keeps its callback.");
            Assert.IsNull(GameObject.Find(SpellLoadoutPickerPresenter.CanvasName), "No canvas survives Back.");

            Open(); Open();
            Assert.AreEqual(1, Object.FindObjectsOfType<Canvas>().Count(c => c.name == SpellLoadoutPickerPresenter.CanvasName),
                "Reopening never stacks a second shell.");
        }

        [Test]
        public void V1Art_RemainsTheFallback_WhenTheRevisedAssetIsMissing()
        {
            Sprite v1Shell = SpellLoadoutUiLibrary.Load(SpellLoadoutUiLibrary.ScreenShellName);
            Sprite v1School = SpellLoadoutUiLibrary.Load(SpellLoadoutUiLibrary.SchoolKtiniName);
            Assert.IsNotNull(v1Shell, "Setup: the V1 shell must still ship.");
            Assert.IsNotNull(v1School, "Setup: the V1 school art must still ship.");
            Assert.AreSame(v1Shell, SpellLoadoutUiLibrary.LoadRevisedOrV1("does_not_exist", SpellLoadoutUiLibrary.ScreenShellName));
            Assert.AreSame(v1School, SpellLoadoutUiLibrary.LoadRevisedOrV1("does_not_exist", SpellLoadoutUiLibrary.SchoolKtiniName));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReducedMotion_KeepsTheSameStaticArt_AndTheSameControls(bool reduced)
        {
            // The screen has no travel/glow to strip and the supplied static rasters are byte-identical
            // to the masters, so the setting must not change which art is bound or which controls exist.
            SaveSystem.CurrentProfile.settingsReduceMotionEnabled = reduced;
            SpellLoadoutPickerPresenter p = Open();
            Image bg = p.CanvasObjectForTests.transform.Find("Background").GetComponent<Image>();
            Assert.AreSame(SpellLoadoutUiLibrary.LoadShell(), bg.sprite);
            Assert.IsFalse(bg.raycastTarget);
            Button[] buttons = p.CanvasObjectForTests.GetComponentsInChildren<Button>(true);
            Assert.IsNotNull(buttons.FirstOrDefault(b => b.name == "Btn_Back"));
            Assert.IsNotNull(buttons.FirstOrDefault(b => b.name == "Btn_ConfirmLoadout"));
        }

        [Test]
        public void LayerOrder_BackingThenBackdrop_BeneathEveryControlAndLabel()
        {
            SpellLoadoutPickerPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            int backing = canvas.Find("BackgroundBacking").GetSiblingIndex();
            int backdrop = canvas.Find("Background").GetSiblingIndex();
            Assert.Less(backing, backdrop, "The opaque backing sits beneath the backdrop art.");
            foreach (Transform child in canvas)
            {
                if (child.name == "BackgroundBacking" || child.name == "Background") continue;
                Assert.Greater(child.GetSiblingIndex(), backdrop, child.name + " must draw above the backdrop art.");
            }
        }

        [Test]
        public void Reopen_LeavesOneCanvas_WithTheArtBoundOnce()
        {
            SpellLoadoutPickerPresenter p = Open();
            p.Initialize(null);
            p.Initialize(null);
            Sprite backdrop = SpellLoadoutUiLibrary.LoadShell();
            Assert.AreEqual(1, Object.FindObjectsOfType<Canvas>().Count(c => c.name == SpellLoadoutPickerPresenter.CanvasName));
            Assert.AreEqual(1, p.CanvasObjectForTests.GetComponentsInChildren<Image>(true).Count(i => i.sprite == backdrop),
                "The backdrop art is bound exactly once.");
        }

        [Test]
        public void RuntimeTitleStatusAndEffectHeaders_StayRuntimeOwned_OneEach_BecauseTheShellBakesNoText()
        {
            // The approved world backdrop and school art are guide-free finished art with no baked copy
            // (handoff: "no copy ... baked"), so the runtime title, status line and per-effect headers are
            // the only ones on screen and must not be removed or duplicated.
            SpellLoadoutPickerPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Text[] all = canvas.GetComponentsInChildren<Text>(true);
            Assert.AreEqual(1, all.Count(t => t.name == "Title"), "Exactly one runtime title.");
            Assert.AreEqual(1, all.Count(t => t.name == "StatusLine"), "Exactly one runtime status line.");
            Assert.Greater(all.Count(t => t.name == "EffectHeader"), 0, "Per-effect headers remain runtime text.");
            StringAssert.Contains("Spell Loadout", all.First(t => t.name == "Title").text);
            Assert.IsNotEmpty(all.First(t => t.name == "StatusLine").text, "Status copy is still driven by the presenter.");
            foreach (Text t in all.Where(t => t.name == "Title" || t.name == "StatusLine" || t.name == "EffectHeader"))
                Assert.IsFalse(t.raycastTarget, t.name + " is decoration for input purposes.");
        }
    }
}
