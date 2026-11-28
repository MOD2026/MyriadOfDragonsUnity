using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Avatar story-art well: one decorative, non-raycast portrait well on the left; the runtime-owned
    /// information column and controls stay on the right; Back stays the single navigation owner.</summary>
    public class AvatarStoryWellLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            _savedReduce = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDAvatarStory_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            MotionPolicy.ReduceMotion = _savedReduce;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Transform Open()
        {
            var go = new GameObject("AvatarStoryHost");
            _spawned.Add(go);
            var p = go.AddComponent<AvatarPresenter>();
            p.Initialize(onBackToHome: null, onOpenEmpire: () => { }, onOpenSpellLoadout: () => { });
            RectTransform canvasRect = p.CanvasObjectForTests.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in p.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return p.CanvasObjectForTests.transform;
        }

        /// <summary>Rect as fractions of the canvas (0..1, y up), independent of the EditMode screen size.</summary>
        private static Rect Frac(Transform canvas, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var cc = new Vector3[4];
            ((RectTransform)canvas).GetWorldCorners(cc);
            float w = cc[2].x - cc[0].x, h = cc[2].y - cc[0].y;
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            return Rect.MinMaxRect((x0 - cc[0].x) / w, (y0 - cc[0].y) / h, (x1 - cc[0].x) / w, (y1 - cc[0].y) / h);
        }

        private static readonly Rect SafeFrac = Rect.MinMaxRect(48f / 1920f, 1f - 1048f / 1080f, 1872f / 1920f, 1f - 32f / 1080f);

        [Test]
        public void ExactlyOneStoryWell_HoldsExactlyOnePortrait_BoundToTheSuppliedArt()
        {
            Transform canvas = Open();
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == AvatarPresenter.StoryWellName));
            Transform well = canvas.Find("AvatarBody/" + AvatarPresenter.StoryWellName);
            Assert.NotNull(well, "The well lives under the Avatar body, no new room or route.");
            Assert.AreEqual(1, well.GetComponentsInChildren<Transform>(true).Count(t => t.name == AvatarPresenter.StoryPortraitName));

            // CR-19 (D48): the portrait is the art of the player's highest-rarity owned card (or the card back), cropped (not stretched) inside the circular portal mask.
            Transform mask = well.Find(AvatarPresenter.StoryPortraitName);
            Assert.NotNull(mask.GetComponent<Mask>(), "The portrait sits inside a circular mask over the portal opening.");
            Image art = mask.Find("Bust").GetComponent<Image>();
            Assert.IsNotNull(art.sprite, "A featured card's art or the card back is shown.");
            Assert.IsTrue(art.preserveAspect, "Aspect ratio is preserved.");
            if (art.sprite.name.EndsWith("_portal_crop")) Assert.AreEqual(art.sprite.rect.width, art.sprite.rect.height, 0.5f, "The crop is square: no stretch into the circle.");
            StringAssert.DoesNotContain("Sovereign", art.sprite.name, "The Sovereign (an NPC) is not the Avatar picture.");
        }

        [Test]
        public void StoryArt_IsDecorativeOnly_NonRaycast_NoTextNoButtons()
        {
            Transform canvas = Open();
            Transform well = canvas.Find("AvatarBody/" + AvatarPresenter.StoryWellName);
            foreach (Graphic g in well.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(g.raycastTarget, g.name + " must not intercept input.");
            Assert.AreEqual(0, well.GetComponentsInChildren<Selectable>(true).Length, "No control lives in the art well.");
            Text[] texts = well.GetComponentsInChildren<Text>(true);
            Assert.AreEqual(1, texts.Length, "Only the approved story-copy line lives in the well.");
            Assert.AreEqual(AvatarPresenter.StoryCopyName, texts[0].name);
            Rect art = Frac(canvas, (RectTransform)well.Find(AvatarPresenter.StoryPortraitName));
            Rect copy = Frac(canvas, texts[0].rectTransform);
            Assert.GreaterOrEqual(art.yMin, copy.yMax - 0.0005f, "Copy sits below the art - no text over the portrait.");
            Assert.AreEqual(0, well.GetComponentsInChildren<InteractionStateController>(true).Length, "Static art: no motion loop to reduce.");
        }

        [Test]
        public void Well_IsLeftOfTheInformationColumn_NoOverlap_AllInsideTheSafeArea()
        {
            Transform canvas = Open();
            Rect well = Frac(canvas, (RectTransform)canvas.Find("AvatarBody/" + AvatarPresenter.StoryWellName));
            Assert.GreaterOrEqual(well.xMin, SafeFrac.xMin - 0.0005f);
            Assert.GreaterOrEqual(well.yMin, SafeFrac.yMin - 0.0005f);
            Assert.LessOrEqual(well.xMax, SafeFrac.xMax + 0.0005f);
            Assert.LessOrEqual(well.yMax, SafeFrac.yMax + 0.0005f);

            // The OVERVIEW panel lanes sit right of the portal well; the name and level sit on the kit nameplate that overlays the well's lower part
            // (reference composition), so they are only required to stay inside the safe area.
            foreach (string lane in new[] { "CombatStats", "Btn_OpenEmpire", "Btn_SpellLoadout" })
            {
                Transform t = canvas.Find("AvatarBody/" + lane);
                if (t == null) continue; // a lane only exists when its data/callback does
                Rect r = Frac(canvas, (RectTransform)t);
                Assert.GreaterOrEqual(r.xMin, well.xMax - 0.0005f, lane + " is right of the story well - no overlap.");
                Assert.LessOrEqual(r.xMax, SafeFrac.xMax + 0.0005f, lane + " stays inside the safe area.");
                Assert.GreaterOrEqual(r.yMin, SafeFrac.yMin - 0.0005f, lane + " stays inside the safe area (bottom).");
            }
            foreach (string lane in new[] { "AvatarName", "AvatarLevel" })
            {
                Transform t = canvas.Find("AvatarBody/" + lane);
                Assert.NotNull(t, lane + " is still present.");
                Rect r = Frac(canvas, (RectTransform)t);
                Assert.GreaterOrEqual(r.xMin, SafeFrac.xMin - 0.0005f, lane + " stays inside the safe area.");
                Assert.LessOrEqual(r.xMax, SafeFrac.xMax + 0.0005f, lane + " stays inside the safe area.");
            }
            Assert.NotNull(canvas.Find("AvatarBody/AvatarName"), "Runtime-owned identity is still present.");
        }

        [Test]
        public void Back_IsStillTheSingleNavigationOwner_AndEveryControlMeetsMinimumSize()
        {
            Transform canvas = Open();
            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            Assert.AreEqual(1, buttons.Count(b => b.name == "Btn_Back"), "Exactly one Back.");
            foreach (Button b in buttons)
            {
                Rect r = ((RectTransform)b.transform).rect;
                Assert.GreaterOrEqual(r.width, 56f, b.name + " width");
                Assert.GreaterOrEqual(r.height, 56f, b.name + " height");
            }
        }

        [Test]
        public void ReducedMotion_KeepsIdenticalGeometry_AndStaticPresentation()
        {
            MotionPolicy.ReduceMotion = false;
            Transform normal = Open();
            Rect a = Frac(normal, (RectTransform)normal.Find("AvatarBody/" + AvatarPresenter.StoryWellName));
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            MotionPolicy.ReduceMotion = true;
            Transform reduced = Open();
            Rect b = Frac(reduced, (RectTransform)reduced.Find("AvatarBody/" + AvatarPresenter.StoryWellName));
            Assert.AreEqual(a.xMin, b.xMin, 0.0005f);
            Assert.AreEqual(a.xMax, b.xMax, 0.0005f);
            Assert.AreEqual(a.yMin, b.yMin, 0.0005f);
            Assert.AreEqual(a.yMax, b.yMax, 0.0005f);
            Assert.AreEqual(0, reduced.Find("AvatarBody/" + AvatarPresenter.StoryWellName).GetComponentsInChildren<Animator>(true).Length);
        }
    }
}
