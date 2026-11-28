using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The six packaged "Atmosphere_Overlay" rasters are byte-identical - one flat grey studio gradient with
    /// a hard horizon band at y=720 - so drawing one over a finished backdrop (Solo, Empire Expedition,
    /// Permit, Memory, Tactical, Startup) washed the scene grey and cut a visible seam across it. The fix is
    /// in RuntimeBackdropLibrary: the overlay is not bound. These tests pin that on every real presenter,
    /// plus the approved backdrop, layer order, raycast ownership, reduced motion and reopen.
    /// </summary>
    public class AtmosphereOverlayDefectTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDAtmos_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            TacticalPuzzleLibrary.SetPuzzlesForTests(new TacticalPuzzleDefinition[0]);      // the Circuit asks the library whether a puzzle exists: keep it from loading the real set against a test card database
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            TacticalPuzzleLibrary.ClearPuzzlesForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private T Host<T>() where T : Component
        {
            var go = new GameObject(typeof(T).Name + "Host");
            _spawned.Add(go);
            return go.AddComponent<T>();
        }

        private sealed class Surface
        {
            public string Name;
            public string Folder;
            public string Art;
            /// <summary>Resources path of the owner-approved backdrop this surface binds instead of its Runtime master, when one
            /// is bound (WH-81.2 3532b04c1: the Command Circuit 3D screen binds FO_Backdrop_Clean and dropped the legacy SoloCircuit packaged layer). Null = the Runtime master.</summary>
            public string ApprovedPath;
            /// <summary>CR-157: surfaces rebuilt on the Expedition kit (WH-29) bind that kit's backdrop (ExpeditionKit.Backdrop), not the Runtime master. It is resolved at call time because the kit picks its still or animated variant from Reduced Motion.</summary>
            public Func<Sprite> Kit;
        }

        private static Sprite Master(Surface s) =>
            s.Kit != null ? s.Kit() : Resources.Load<Sprite>(s.ApprovedPath ?? RuntimeBackdropLibrary.MasterPath(s.Folder, s.Art));

        private static readonly Surface[] Surfaces =
        {
            new Surface { Name = "Solo Circuit", Folder = "SoloCircuit", Art = "SoloCircuit", ApprovedPath = "UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_Normal_1920x1080" },
            new Surface { Name = "Empire Expedition", Folder = "EmpireExpedition", Art = "EmpireExpedition", Kit = () => ExpeditionKit.Backdrop(ExpeditionKit.EmpireBackdrop) },
            new Surface { Name = "Permit Week Key", Folder = "PermitWeekKey", Art = "PermitWeekKey" },
            new Surface { Name = "Memory Expedition", Folder = "MemoryExpedition", Art = "MemoryExpedition", Kit = () => ExpeditionKit.Backdrop(ExpeditionKit.MemoryBackdrop) },
            new Surface { Name = "Tactical Puzzle", Folder = "TacticalPuzzle", Art = "TacticalPuzzle", ApprovedPath = TacticalPuzzlePresenter.PickerBackdropResourcePath },      // WH-190: the War Room picker binds its own backdrop
        };

        private GameObject Open(string name)
        {
            switch (name)
            {
                case "Solo Circuit":
                {
                    var p = Host<SoloCircuitPresenter>();
                    p.Initialize(new PlayerProfile(), new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc), null);
                    return p.CanvasObjectForTests;
                }
                case "Empire Expedition":
                {
                    var p = Host<EmpireExpeditionPresenter>();
                    p.Initialize(onBack: null);
                    return p.CanvasObjectForTests;
                }
                case "Permit Week Key":
                {
                    var p = Host<PermitWeekKeyPresenter>();
                    p.Initialize(null, new StubPermitGateway());
                    return p.CanvasObjectForTests;
                }
                case "Memory Expedition":
                {
                    var p = Host<MemoryExpeditionPresenter>();
                    p.SetUtcNowForTests(new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc));
                    p.Initialize(null);
                    return p.CanvasObjectForTests;
                }
                case "Tactical Puzzle":
                {
                    var p = Host<TacticalPuzzlePresenter>();
                    p.Initialize(new TacticalPuzzleDefinition[0]);
                    return p.CanvasObjectForTests;
                }
            }
            throw new ArgumentException(name);
        }

        private static bool IsFullStretch(RectTransform r) => r.anchorMin == Vector2.zero && r.anchorMax == Vector2.one;

        private static Image ApprovedBackdrop(Transform canvas, Surface s)
        {
            Sprite master = Master(s);
            return canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.sprite == master);
        }

        [Test]
        public void PackagedOverlays_AreOneSharedGreyGradient_SoTheyAreNotBound()
        {
            // 2d636526a removed proven-duplicate overlay files and WH-81.2 moved the Circuit to its own backdrop: whatever packaged overlays remain must still be one shared grey gradient
            string[] hashes = Surfaces.Where(x => x.ApprovedPath == null).Select(s =>
            {
                string path = Path.Combine(Application.dataPath, "Resources", RuntimeBackdropLibrary.OverlayPath(s.Folder, s.Art) + ".png");
                if (!File.Exists(path)) return null;
                using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
            }).Where(h => h != null).Distinct().ToArray();

            Assert.LessOrEqual(hashes.Length, 1, "all remaining overlays are byte-identical, i.e. not per-surface atmosphere");
            Assert.IsFalse(RuntimeBackdropLibrary.BindAtmosphereOverlay,
                "if the overlays become genuinely per-surface, flip BindAtmosphereOverlay and update these tests deliberately");
        }

        [Test]
        public void EverySurface_ShowsItsApprovedBackdropOnce_WithNoAtmosphereLayer_NonRaycast_FullScreen()
        {
            foreach (Surface s in Surfaces)
            {
                GameObject canvas = Open(s.Name);
                Assert.IsNotNull(canvas, s.Name);
                Assert.AreEqual(0, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName),
                    s.Name + ": no grey atmosphere layer");

                Sprite master = Master(s);
                Assert.IsNotNull(master, s.Name + ": the approved backdrop is imported");
                Image[] backdrops = canvas.GetComponentsInChildren<Image>(true).Where(i => i.sprite == master).ToArray();
                Assert.AreEqual(1, backdrops.Length, s.Name + ": the approved backdrop is bound exactly once");
                Assert.IsFalse(backdrops[0].raycastTarget, s.Name + ": backdrop art never takes taps");
                Assert.IsTrue(IsFullStretch(backdrops[0].rectTransform), s.Name + ": backdrop covers the whole canvas");

                Sprite overlay = Resources.Load<Sprite>(RuntimeBackdropLibrary.OverlayPath(s.Folder, s.Art));
                // 2d636526a / WH-81.2 removed several packaged overlay files; when one still exists it must not be on screen
                if (overlay != null) Assert.AreEqual(0, canvas.GetComponentsInChildren<Image>(true).Count(i => i.sprite == overlay), s.Name + ": overlay sprite is not on screen");
            }
        }

        [Test]
        public void EverySurface_KeepsTheBackdropBelowItsControls()
        {
            foreach (Surface s in Surfaces)
            {
                GameObject canvas = Open(s.Name);
                Image backdrop = ApprovedBackdrop(canvas.transform, s);
                Assert.IsNotNull(backdrop, s.Name);

                // The backdrop's own top-level branch must precede every top-level branch that holds a Button.
                Transform backdropBranch = backdrop.transform;
                while (backdropBranch.parent != canvas.transform) backdropBranch = backdropBranch.parent;
                foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
                {
                    Transform branch = b.transform;
                    while (branch.parent != canvas.transform) branch = branch.parent;
                    if (branch == backdropBranch) continue;
                    Assert.Less(backdropBranch.GetSiblingIndex(), branch.GetSiblingIndex(), s.Name + ": backdrop below control " + b.name);
                }
            }
        }

        [Test]
        public void ReducedMotion_StillBindsTheApprovedStaticBackdrop_AndNoOverlay()
        {
            MotionPolicy.ReduceMotion = true;
            foreach (Surface s in Surfaces)
            {
                GameObject canvas = Open(s.Name);
                Assert.IsNotNull(ApprovedBackdrop(canvas.transform, s), s.Name + ": reduced motion keeps the approved backdrop");
                Assert.AreEqual(0, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName));
            }
        }

        [Test]
        public void Reopen_KeepsOneBackdrop_AndStillNoAtmosphere()
        {
            var solo = Host<SoloCircuitPresenter>();
            var now = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc);
            solo.Initialize(new PlayerProfile(), now, null);
            solo.Initialize(new PlayerProfile(), now, null);
            AssertOneBackdropNoAtmosphere(solo.CanvasObjectForTests, Surfaces[0]);

            var expedition = Host<EmpireExpeditionPresenter>();
            expedition.Initialize(onBack: null);
            expedition.Initialize(onBack: null);
            AssertOneBackdropNoAtmosphere(expedition.CanvasObjectForTests, Surfaces[1]);

            var permit = Host<PermitWeekKeyPresenter>();
            permit.Initialize(null, new StubPermitGateway());
            permit.Initialize(null, new StubPermitGateway());
            AssertOneBackdropNoAtmosphere(permit.CanvasObjectForTests, Surfaces[2]);

            var memory = Host<MemoryExpeditionPresenter>();
            memory.SetUtcNowForTests(now);
            memory.Initialize(null);
            memory.Initialize(null);
            AssertOneBackdropNoAtmosphere(memory.CanvasObjectForTests, Surfaces[3]);
        }

        private static void AssertOneBackdropNoAtmosphere(GameObject canvas, Surface s)
        {
            Sprite master = Master(s);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Image>(true).Count(i => i.sprite == master), s.Name + ": one backdrop after reopen");
            Assert.AreEqual(0, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName), s.Name);
        }

        [Test]
        public void Solo_KeepsItsPopupBlocker_AsTheOnlyFullScreenRaycastLayer()
        {
            GameObject canvas = Open("Solo Circuit");
            string[] fullScreenRaycast = canvas.transform.Cast<Transform>().Select(t => t.GetComponent<Image>())
                .Where(i => i != null && i.raycastTarget && IsFullStretch(i.rectTransform)).Select(i => i.name).ToArray();
            CollectionAssert.AreEqual(new[] { SoloCircuitPresenter.PopupBlockerName }, fullScreenRaycast);
        }

        [Test]
        public void Memory_UsesTheSharedLibraryInsert_SoItsFrameStaysAboveASingleBackdrop()
        {
            GameObject canvas = Open("Memory Expedition");
            // CR-157: Memory is on the Expedition kit now (WH-29): its backdrop layer is "ExpeditionBackdrop"; the shared library insert is only the fallback when the kit art is missing.
            Transform back = canvas.transform.Find("ExpeditionBackdrop") ?? canvas.transform.Find(RuntimeBackdropLibrary.BackdropLayerName);
            Transform frame = canvas.transform.Find("Background");
            Assert.IsNotNull(back);
            Assert.Less(back.GetSiblingIndex(), frame.GetSiblingIndex());
            Assert.IsFalse(back.GetComponent<Image>().raycastTarget);
        }

        private sealed class StubPermitGateway : IPermitWeekKeyGateway
        {
            public Task<PermitStatusResult> GetStatusAsync(string activityId, CancellationToken cancellationToken) =>
                Task.FromResult(new PermitStatusResult { currentWeekKey = "W0" });

            public Task<PermitClaimResult> ClaimWeeklyAsync(string activityId, CancellationToken cancellationToken) =>
                Task.FromResult(new PermitClaimResult { success = true, weekKey = "W0" });
        }
    }
}
