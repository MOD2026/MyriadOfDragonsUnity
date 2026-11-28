using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Runtime_Reexport_0920 binding for the six metagame-owned surfaces: art binds, layers are
    /// non-raycast and ordered, reduced motion selects the static path, nothing is duplicated.</summary>
    public class RuntimeBackdropLibraryTests
    {
        private static readonly string[][] Surfaces =
        {
            new[] { "EmpireExpedition", "EmpireExpedition" },
            new[] { "MemoryExpedition", "MemoryExpedition" },
            new[] { "SoloCircuit", "SoloCircuit" },
            new[] { "TacticalPuzzle", "TacticalPuzzle" },
            new[] { "PermitWeekKey", "PermitWeekKey" },
        };

        [Test]
        public void EverySurface_MasterAndOverlayLoad_AtLandscape1920x1080()
        {
            foreach (string[] s in Surfaces)
            {
                Sprite master = Resources.Load<Sprite>(RuntimeBackdropLibrary.MasterPath(s[0], s[1]));
                Sprite overlay = Resources.Load<Sprite>(RuntimeBackdropLibrary.OverlayPath(s[0], s[1]));
                Assert.IsNotNull(master, s[1] + " master");
                if (RuntimeBackdropLibrary.BindAtmosphereOverlay && s[0] != "MemoryExpedition") Assert.IsNotNull(overlay, s[1] + " overlay");
                // the Android import override caps these at 1024, so assert the 16:9 relationship, not the source pixel size
                Assert.AreEqual(16f / 9f, (float)master.texture.width / master.texture.height, 0.01f, s[1] + " master aspect");
            }
        }

        [Test]
        public void ReducedMotion_PrefersStaticPath_ThenFallsBackToMaster()
        {
            string[] normal = RuntimeBackdropLibrary.ResolveBackdropPaths("SoloCircuit", "SoloCircuit", false);
            string[] reduced = RuntimeBackdropLibrary.ResolveBackdropPaths("SoloCircuit", "SoloCircuit", true);
            Assert.AreEqual(1, normal.Length);
            Assert.AreEqual(2, reduced.Length);
            // "_ReducedMotion" sits before the trailing "_1920x1080", matching every packaged reduced-motion
            // filename ("<Surface>_Finished_Backdrop_ReducedMotion_1920x1080") - not appended after it.
            Assert.AreEqual("UI/SoloCircuit/Runtime/SoloCircuit_Finished_Backdrop_ReducedMotion_1920x1080", reduced[0]);
            Assert.AreEqual(normal[0], reduced[1]);
        }

        /// <summary>
        /// Regression: a plain suffix append ("..._1920x1080_ReducedMotion") never matches any packaged reduced-motion
        /// file and was masked only because every prior surface's RM raster was byte-identical to its master (the
        /// fallback path loaded the same pixels either way). Daily Login's own art happens to be identical too, but the
        /// path construction itself must be correct so a future surface with a genuinely different RM asset is found.
        /// </summary>
        [Test]
        public void ReducedMotionPath_InsertsBeforeTheResolutionSuffix_ForBothTheDefaultAndExplicitNameForms()
        {
            Assert.AreEqual("UI/DailyLoginQuests/Runtime/DailyLogin_Finished_Backdrop_ReducedMotion_1920x1080",
                RuntimeBackdropLibrary.ReducedMotionPath("DailyLoginQuests", "DailyLogin"));

            bool reduceBefore = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                Sprite s = RuntimeBackdropLibrary.LoadBackdrop("DailyLoginQuests", "DailyLogin", "DailyLogin_Finished_Backdrop_1920x1080");
                Assert.IsNotNull(s, "the reduced-motion path (or its master fallback) must resolve to a real sprite");
            }
            finally { MotionPolicy.ReduceMotion = reduceBefore; }
        }

        [Test]
        public void OpaqueBind_SetsArt_PlacesNonRaycastOverlayDirectlyAbove()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                Image bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bg.transform.SetParent(root.transform, false);
                var control = new GameObject("Btn", typeof(RectTransform), typeof(Image));
                control.transform.SetParent(root.transform, false);

                Assert.IsTrue(RuntimeBackdropLibrary.TryBindOpaqueBackground(bg, "TacticalPuzzle", "TacticalPuzzle"));
                Assert.IsNull(root.transform.Find(RuntimeBackdropLibrary.AtmosphereLayerName), "no grey atmosphere stacked on the finished art");
                Assert.IsFalse(bg.raycastTarget);
                Assert.IsNotNull(bg.sprite);
                Assert.Less(bg.transform.GetSiblingIndex(), control.transform.GetSiblingIndex(), "controls stay above art");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void InsertBehind_PutsBackdropUnderFrame_WithoutReplacingIt()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                Image frame = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                frame.transform.SetParent(root.transform, false);
                Sprite before = frame.sprite;

                Assert.IsTrue(RuntimeBackdropLibrary.TryInsertBehind(root.transform, frame.transform, "MemoryExpedition", "MemoryExpedition"));
                Transform back = root.transform.Find(RuntimeBackdropLibrary.BackdropLayerName);
                Assert.IsNull(root.transform.Find(RuntimeBackdropLibrary.AtmosphereLayerName), "no grey atmosphere between backdrop and frame");
                Assert.Less(back.GetSiblingIndex(), frame.transform.GetSiblingIndex(), "backdrop behind the frame");
                Assert.AreEqual(before, frame.sprite, "existing shell art untouched");
                Assert.IsFalse(back.GetComponent<Image>().raycastTarget);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void MissingArt_LeavesExistingBackgroundUntouched()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                Image bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bg.transform.SetParent(root.transform, false);
                Assert.IsFalse(RuntimeBackdropLibrary.TryBindOpaqueBackground(bg, "NoSuchFolder", "NoSuchSurface"));
                Assert.IsNull(root.transform.Find(RuntimeBackdropLibrary.AtmosphereLayerName));
                Assert.IsFalse(RuntimeBackdropLibrary.TryBindOpaqueBackground(null, "SoloCircuit", "SoloCircuit"));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
