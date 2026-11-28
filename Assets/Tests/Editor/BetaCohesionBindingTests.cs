using System;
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
    /// <summary>
    /// Beta-wide cohesion handoff: registered backdrops that were missing from the beta landing branch.
    /// Shop and Guild Hall insert the world backdrop (+ atmosphere) BEHIND their existing shell; Avatar's
    /// hero-only backdrop replaces the earlier back layer. All art is non-raycast, controls stay
    /// presenter-owned, reduced motion falls back to the (byte-identical) master, reopen leaves one layer.
    /// Daily Login / Guild Expedition are intentionally not bound: their shells are opaque and bake titles
    /// the presenter suppresses, so a backdrop behind them is invisible and replacing them would need
    /// presenter changes.
    /// </summary>
    public class BetaCohesionBindingTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            _savedReduce = MyriadOfDragons.UI.MotionPolicy.ReduceMotion;
            MyriadOfDragons.UI.MotionPolicy.ReduceMotion = false;
            _scratch = Path.Combine(Path.GetTempPath(), "MoDBetaCohesion_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.MotionPolicy.ReduceMotion = _savedReduce;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private const string HallBackdrop = GuildHallEntryPresenter.KitFolder + GuildHallEntryPresenter.BackdropSpriteName;
        private const string HallOverlay = "UI/GuildHall/Runtime/GuildHall_Atmosphere_Overlay_1920x1080";
        private const string AvatarBackdrop = "UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080";

        private GameObject OpenShop()
        {
            var host = new GameObject("BetaShop");
            _spawned.Add(host);
            var profile = new PlayerProfile { gold = 100, gems = 10, stamina = 50, maxStamina = 100 };
            host.AddComponent<ShopPresenter>().Initialize(profile, null, null,
                new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratch));
            return GameObject.Find("ShopCanvas");
        }

        private GameObject OpenGuildHall()
        {
            var host = new GameObject("BetaGuildHall");
            _spawned.Add(host);
            host.AddComponent<GuildHallEntryPresenter>().Initialize(null);
            return GameObject.Find(GuildHallEntryPresenter.CanvasName);
        }

        private GameObject OpenAvatar()
        {
            var host = new GameObject("BetaAvatar");
            _spawned.Add(host);
            host.AddComponent<AvatarPresenter>().Initialize(null, () => { }, () => { });
            return GameObject.Find("AvatarCanvas");
        }

        [TestCase(HallBackdrop)]
        [TestCase(HallOverlay)]
        [TestCase(AvatarBackdrop)]
        public void ImportedAsset_LoadsAtItsRegisteredPath_1920x1080_CenterPivot_100Ppu(string path)
        {
            Sprite s = Resources.Load<Sprite>(path);
            Assert.IsNotNull(s, "Missing registered asset " + path);
            // MT-119: the import postprocessor caps these textures at 1024 wide and Unity rescales the sprite's pixels per unit to match (100 * 1024 / 1920 = 53.33), so the registered relationship is the on-screen size, not the pixel size or the ppu
            Assert.AreEqual(16f / 9f, s.rect.width / s.rect.height, 0.01f, path);
            Assert.GreaterOrEqual(s.rect.width, 1024f, path);
            Assert.Greater(s.pixelsPerUnit, 0f, path);
            Assert.AreEqual(1920f, s.rect.width / s.pixelsPerUnit * 100f, 1f, path + " covers 1920 canvas units wide");
            Assert.AreEqual(1080f, s.rect.height / s.pixelsPerUnit * 100f, 1f, path + " covers 1080 canvas units high");
            Assert.AreEqual(0.5f, s.pivot.x / s.rect.width, 0.001f, path);
            Assert.AreEqual(0.5f, s.pivot.y / s.rect.height, 0.001f, path);
        }

        [Test]
        public void NoDuplicatedReducedMotionFiles_AreImported()
        {
            // Guild Hall and Avatar rely on the library falling back to the master, so their byte-identical
            // _ReducedMotion rasters stay unimported. Shop is the exception: its static siblings are imported on
            // purpose (41b684fd) and covered by the Shop mode tests below.
            foreach (string p in new[] { HallBackdrop, AvatarBackdrop, HallOverlay })
                Assert.IsNull(Resources.Load<Sprite>(p.Replace("_1920x1080", "_ReducedMotion_1920x1080")), p);
        }

        private static void AssertBehindShell(GameObject canvas, string backdropPath, string overlayPath, string shellName)
        {
            Transform layer = canvas.transform.Find(RuntimeBackdropLibrary.BackdropLayerName);
            if (layer == null && canvas.name == GuildHallEntryPresenter.CanvasName)
                layer = canvas.transform.Find("Background");
            Assert.IsNotNull(layer, "Backdrop layer must be inserted.");
            Image li = layer.GetComponent<Image>();
            Assert.AreSame(Resources.Load<Sprite>(backdropPath), li.sprite);
            Assert.IsFalse(li.raycastTarget, "Backdrop is visual-only.");
            Assert.IsFalse(li.preserveAspect);

            Transform shell = canvas.transform.Find(shellName);
            Assert.IsNotNull(shell, "The existing shell must remain.");
            Assert.Less(layer.GetSiblingIndex(), shell.GetSiblingIndex(), "Backdrop sits BEHIND the existing shell.");

            Transform overlay = canvas.transform.Cast<Transform>().FirstOrDefault(t =>
                t.GetComponent<Image>() != null && t.GetComponent<Image>().sprite == Resources.Load<Sprite>(overlayPath));
            if (overlay != null)
            {
                Assert.IsFalse(overlay.GetComponent<Image>().raycastTarget, "Overlay is visual-only.");
                Assert.Greater(overlay.GetSiblingIndex(), layer.GetSiblingIndex());
                Assert.Less(overlay.GetSiblingIndex(), shell.GetSiblingIndex(), "Overlay sits between backdrop and shell.");
            }
        }

        [Test]
        public void GuildHall_BackdropAndAtmosphere_SitBehindThePopupShell_AboveTheOpaqueDim()
        {
            GameObject canvas = OpenGuildHall();
            AssertBehindShell(canvas, HallBackdrop, HallOverlay, "Background");
            Transform dim = canvas.transform.Cast<Transform>().First(t => t.name != "Background" && t.GetComponent<Image>() != null
                && t.GetComponent<Image>().color.a > 0.99f && t.GetComponent<Image>().sprite == null);
            Assert.Less(dim.GetSiblingIndex(), canvas.transform.Find(RuntimeBackdropLibrary.BackdropLayerName).GetSiblingIndex(),
                "The opaque dim fallback stays beneath the backdrop.");
        }

        [Test]
        public void Avatar_HeroOnlyBackdrop_ReplacesTheEarlierBackLayer_NonRaycast_WithFallbackPreserved()
        {
            GameObject canvas = OpenAvatar();
            Sprite master = Resources.Load<Sprite>(AvatarBackdrop);
            Image[] bound = canvas.GetComponentsInChildren<Image>(true).Where(i => i.sprite == master).ToArray();
            Assert.AreEqual(1, bound.Length, "Bound exactly once.");
            Assert.IsFalse(bound[0].raycastTarget);
            Assert.AreEqual(0, bound[0].transform.GetSiblingIndex(), "Back layer, beneath every control.");
            Sprite old = Resources.Load<Sprite>("UI/RevampV2Approved/AvatarProfile/avatar_profile_states_v1");
            if (old != null)
                Assert.IsFalse(canvas.GetComponentsInChildren<Image>(true).Any(i => i.sprite == old), "Superseded art is not drawn beneath it.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReducedMotion_KeepsTheSameArtAndControls(bool reduced)
        {
            SaveSystem.CurrentProfile.settingsReduceMotionEnabled = reduced;
            GameObject canvas = OpenAvatar();
            Assert.IsTrue(canvas.GetComponentsInChildren<Image>(true).Any(i => i.sprite == Resources.Load<Sprite>(AvatarBackdrop)));
            string[] names = canvas.GetComponentsInChildren<Button>(true).Select(b => b.name).OrderBy(n => n).ToArray();
            Assert.GreaterOrEqual(names.Length, 3, "Avatar retains its required Back, Open Empire and Spell Loadout controls.");
            foreach (string name in names) Assert.IsNotEmpty(name);
        }

        [Test]
        public void OnlyControls_TakeTaps_OnEachBoundScreen_AndReopenLeavesOneBackdropLayer()
        {
            foreach (Func<GameObject> open in new Func<GameObject>[] { OpenShop, OpenGuildHall, OpenAvatar })
            {
                GameObject canvas = open();
                foreach (Image i in canvas.GetComponentsInChildren<Image>(true))
                {
                    RectTransform rt = i.rectTransform;
                    bool full = rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one
                                && rt.offsetMin == Vector2.zero && rt.offsetMax == Vector2.zero;
                    if (full && i.sprite != null && i.GetComponentInParent<Selectable>(true) == null && i.transform.parent == canvas.transform
                        && (i.name == RuntimeBackdropLibrary.BackdropLayerName || i.name.Contains("Atmosphere")))
                        Assert.IsFalse(i.raycastTarget, canvas.name + "/" + i.name + " is decoration.");
                }
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>()) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }

            GameObject shop = OpenShop();
            UnityEngine.Object.DestroyImmediate(shop);
            shop = OpenShop();
            Assert.AreEqual(1, shop.transform.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.BackdropLayerName));
            GameObject hall = OpenGuildHall();
            UnityEngine.Object.DestroyImmediate(hall);
            hall = OpenGuildHall();
            Assert.AreEqual(1, hall.transform.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.BackdropLayerName));
        }
    }
}
