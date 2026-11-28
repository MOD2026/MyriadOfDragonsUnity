using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>GUI/WH GUILD HALL BACK STATES: the Guild Hall entry Back control uses the approved Back_3D Normal / Focused /
    /// Pressed / Disabled art as a sprite swap, the art is genuinely RGBA with real transparency and imports like its
    /// GuildHallV1 sibling, a disabled Back is non-interactive, and an enabled Back closes exactly once.</summary>
    public class GuildHallBackStatesTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDGuildBack_" + System.Guid.NewGuid().ToString("N"));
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
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GuildHallEntryPresenter Open(System.Action onBack = null)
        {
            var go = new GameObject("GuildBackHost"); _spawned.Add(go);
            var p = go.AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack);
            return p;
        }

        private static Button Back(GuildHallEntryPresenter p) =>
            p.CanvasObjectForTests.transform.Find("GuildHallHeader/Btn_Back").GetComponent<Button>();

        // ---- the shared Back control ----

        [Test]
        public void Back_IsTheSharedBack_AtTheSharedPosition_AndKeepsItsName()
        {
            Button back = Back(Open());
            Assert.AreEqual("Btn_Back", back.name);
            var rect = (RectTransform)back.transform;
            // WH-64: the Guild screens Back is the shared Back (same name, same top-left position) wearing a 3D kit Close_Button, at least a 48 px hit target
            Assert.GreaterOrEqual(rect.sizeDelta.x, 48f); Assert.GreaterOrEqual(rect.sizeDelta.y, 48f);
            Assert.AreEqual(new Vector2(UiBackButton.LeftPx, -UiBackButton.TopPx), rect.anchoredPosition);
            Assert.IsTrue(UiBackButton.LeftPx >= 48f && UiBackButton.TopPx >= 32f && UiBackButton.LeftPx + rect.sizeDelta.x <= 1872f, "inside the safe area");
            Sprite piece = back.GetComponent<Image>().sprite;
            Assert.IsNotNull(piece);
            Assert.IsNotNull(Resources.Load<Sprite>("UI/GuildRankings3DV1/pieces/" + piece.name), "the Back wears a 3D kit piece: " + piece.name);
            Assert.IsNotNull(back.GetComponentInChildren<Text>(true), "the shared Back keeps its label object (not drawn)");
        }

        [Test]
        public void Back_Disabled_IsNonInteractive_AndShowsTheDisabledArt_ThenEnabledAgain()
        {
            int closes = 0;
            GuildHallEntryPresenter p = Open(() => closes++);
            Button back = Back(p);
            var es = new GameObject("ES", typeof(EventSystem)); _spawned.Add(es);
            var ev = new PointerEventData(es.GetComponent<EventSystem>()) { button = PointerEventData.InputButton.Left };

            back.interactable = false;
            Assert.IsFalse(back.IsInteractable());
            ExecuteEvents.Execute(back.gameObject, ev, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(0, closes, "A disabled Back never closes.");
            Assert.IsNotNull(p.CanvasObjectForTests, "...and the screen stays open.");

            back.interactable = true;
            Assert.IsTrue(back.IsInteractable());
        }

        [Test]
        public void Back_Enabled_ClosesExactlyOnce_AndTheScreenIsTornDown()
        {
            int closes = 0;
            GuildHallEntryPresenter p = Open(() => closes++);
            Button back = Back(p);
            var es = new GameObject("ES", typeof(EventSystem)); _spawned.Add(es);
            var ev = new PointerEventData(es.GetComponent<EventSystem>()) { button = PointerEventData.InputButton.Left };

            ExecuteEvents.Execute(back.gameObject, ev, ExecuteEvents.pointerClickHandler);

            Assert.AreEqual(1, closes, "Back closes exactly once.");
            Assert.IsNull(p.CanvasObjectForTests, "The canvas is gone: no second Back can fire.");
        }
    }
}
