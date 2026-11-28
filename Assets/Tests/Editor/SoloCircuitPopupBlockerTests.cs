using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Solo Circuit final visual layer: the approved backdrop and atmosphere are decorative and never
    /// take taps; the popup's interaction blocker is a separate invisible raycast layer that sits
    /// behind everything, lives only while the popup is open, and is released on Close.
    /// </summary>
    public class SoloCircuitPopupBlockerTests
    {
        private static readonly DateTime Now = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc);
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSoloBlocker_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private SoloCircuitPresenter Open(Action onBack = null)
        {
            var go = new GameObject("SoloBlockerHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<SoloCircuitPresenter>();
            presenter.Initialize(new PlayerProfile(), Now, onBack);
            return presenter;
        }

        private static bool IsFullStretch(RectTransform r) =>
            r.anchorMin == Vector2.zero && r.anchorMax == Vector2.one;

        [Test]
        public void Blocker_IsInvisible_FullScreen_RaycastOnly_AndTheFirstLayer()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Transform blocker = canvas.Find(SoloCircuitPresenter.PopupBlockerName);
            Assert.IsNotNull(blocker);
            Image image = blocker.GetComponent<Image>();
            Assert.IsTrue(image.raycastTarget);
            Assert.AreEqual(0f, image.color.a, 0.0001f, "the blocker draws nothing");
            Assert.IsNull(image.sprite, "the blocker carries no art");
            Assert.IsTrue(IsFullStretch(blocker.GetComponent<RectTransform>()));
            Assert.AreEqual(0, blocker.GetSiblingIndex(), "behind the art and every control");
        }

        [Test]
        public void DecorativeArt_IsNonRaycast_AndBoundOnce_WithNoDuplicateTreatment()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Image backdrop = canvas.Find("Background").GetComponent<Image>();
            Assert.IsFalse(backdrop.raycastTarget);
            // 51a3925b: the approved FeatureCircuit backdrop replaced the SoloCircuit Runtime master on this screen.
            Sprite approved = Resources.Load<Sprite>("UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_Normal_1920x1080");
            Assert.IsNotNull(approved, "The approved FeatureCircuit backdrop is imported.");
            Assert.AreSame(approved, backdrop.sprite);

            Transform[] atmospheres = canvas.Cast<Transform>().Where(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName).ToArray();
            Assert.AreEqual(0, atmospheres.Length, "no grey studio-gradient atmosphere layer over the approved backdrop");

            // One full-screen sprite backdrop (the approved master) - no second backdrop or character
            // treatment stacked behind or beside it.
            Image[] fullScreenArt = canvas.Cast<Transform>()
                .Select(t => t.GetComponent<Image>())
                .Where(i => i != null && i.sprite != null && IsFullStretch(i.rectTransform)
                            && i.name != RuntimeBackdropLibrary.AtmosphereLayerName)
                .ToArray();
            Assert.AreEqual(1, fullScreenArt.Length, "one backdrop only");
        }

        [Test]
        public void OnlyTheBlocker_IsAFullScreenRaycastLayer_AndControlsSitAboveIt()
        {
            SoloCircuitPresenter presenter = Open();
            Transform canvas = presenter.CanvasObjectForTests.transform;
            Image[] fullScreenRaycast = canvas.Cast<Transform>()
                .Select(t => t.GetComponent<Image>())
                .Where(i => i != null && i.raycastTarget && IsFullStretch(i.rectTransform))
                .ToArray();
            Assert.AreEqual(1, fullScreenRaycast.Length);
            Assert.AreEqual(SoloCircuitPresenter.PopupBlockerName, fullScreenRaycast[0].name);

            int blockerIndex = canvas.Find(SoloCircuitPresenter.PopupBlockerName).GetSiblingIndex();
            Assert.Greater(canvas.Find("SoloCircuitHeader").GetSiblingIndex(), blockerIndex);
            Assert.Greater(canvas.Find("TrialList").GetSiblingIndex(), blockerIndex);
            Assert.IsTrue(canvas.Find("SoloCircuitHeader/Btn_Back").GetComponent<Button>().interactable);
        }

        [Test]
        public void Close_ReleasesTheBlocker_RunsBackOnce_AndLeavesNoCanvas()
        {
            int backCalls = 0;
            SoloCircuitPresenter presenter = Open(() => backCalls++);
            Assert.IsTrue(presenter.PopupBlockerActiveForTests);

            presenter.PressBackForTests();
            Assert.IsFalse(presenter.PopupBlockerActiveForTests, "released the moment the popup closes");
            Assert.AreEqual(1, backCalls);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == SoloCircuitPresenter.CanvasName));
        }

        [Test]
        public void Rebuild_AndReopen_NeverDuplicateTheBlockerOrTheArt()
        {
            SoloCircuitPresenter presenter = Open();
            presenter.Initialize(new PlayerProfile(), Now, null);
            presenter.PressTrialForTests(SoloCircuitTrial.Collection); // rebuild path
            presenter.Initialize(new PlayerProfile(), Now, null);

            Transform canvas = presenter.CanvasObjectForTests.transform;
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == SoloCircuitPresenter.CanvasName));
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == SoloCircuitPresenter.PopupBlockerName));
            Assert.AreEqual(0, canvas.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName));
            Assert.IsTrue(presenter.PopupBlockerActiveForTests);
        }

        [Test]
        public void Reopen_AfterClose_GetsAFreshLiveBlocker()
        {
            SoloCircuitPresenter presenter = Open();
            presenter.PressBackForTests();
            Assert.IsFalse(presenter.PopupBlockerActiveForTests);

            presenter.Initialize(new PlayerProfile(), Now, null);
            Assert.IsTrue(presenter.PopupBlockerActiveForTests);
        }
    }
}
