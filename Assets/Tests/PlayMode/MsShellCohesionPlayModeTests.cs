using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// Real EventSystem raycasts over the registered-backdrop shells of Daily Login and Guild Expedition: art and shell
    /// never take a tap, the Back control is the top hit at its own centre and fires its callback once, and reopen leaves
    /// exactly one live canvas. Additive to CohesionBackdropBindingPlayModeTests; never edits the presenters.
    /// </summary>
    public sealed class MsShellCohesionPlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _eventSystem;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDMsShellPm_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (EventSystem.current == null) _eventSystem = new GameObject("MsShellEventSystem", typeof(EventSystem));
            _host = new GameObject("MsShellPmHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static List<RaycastResult> Hits(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            return hits;
        }

        private static Vector2 CenterOf(Transform t) => RectTransformUtility.WorldToScreenPoint(null, t.position);

        private IEnumerator Settle()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DailyLogin_ArtNeverOwnsATap_BackIsTheTopHit_AndFiresOnce()
        {
            int back = 0;
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(() => back++);
            yield return Settle();
            GameObject canvas = p.CanvasObjectForTests;

            Transform backBtn = canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").transform;
            List<RaycastResult> onBack = Hits(CenterOf(backBtn));
            Assert.IsTrue(onBack.Count > 0 && onBack[0].gameObject.GetComponentInParent<Button>()?.transform == backBtn, "Back is the top hit at its centre.");

            // A point over open backdrop (right of the header, between panels) hits no decorative layer.
            foreach (RaycastResult r in Hits(new Vector2(Screen.width * 0.5f, Screen.height * 0.99f)))
                Assert.IsNotNull(r.gameObject.GetComponentInParent<Selectable>(), "Only controls may be hit; got " + r.gameObject.name);

            var data = new PointerEventData(EventSystem.current) { position = CenterOf(backBtn) };
            ExecuteEvents.ExecuteHierarchy(onBack[0].gameObject, data, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(1, back, "Back fires exactly once.");
            yield return null;
            Assert.AreEqual(0, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.name == DailyLoginQuestsPresenter.CanvasName), "The screen is torn down.");
        }

        [UnityTest]
        public IEnumerator GuildExpedition_ArtNeverOwnsATap_BackIsTheTopHit()
        {
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(null);
            yield return p.WaitForOpenTransitionForTests();
            yield return Settle();
            GameObject canvas = p.CanvasObjectForTests;

            Transform backBtn = canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").transform;
            List<RaycastResult> onBack = Hits(CenterOf(backBtn));
            Assert.IsTrue(onBack.Count > 0 && onBack[0].gameObject.GetComponentInParent<Button>()?.transform == backBtn, "Back is the top hit at its centre.");

            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true).Where(g => g.GetComponentInParent<Selectable>() == null))
                Assert.IsFalse(g.raycastTarget, g.name + " is decorative and must not raycast.");
        }

        [UnityTest]
        public IEnumerator Reopen_InBothMotionModes_LeavesOneLiveCanvasEach()
        {
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                // Opening one metagame screen closes the other by design, so each is reopened on its own.
                var d = _host.AddComponent<DailyLoginQuestsPresenter>();
                d.Initialize(null); d.Initialize(null);
                yield return Settle();
                Assert.AreEqual(1, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.name == DailyLoginQuestsPresenter.CanvasName), "Daily Login, reduced=" + reduced);
                d.TeardownUI();
                var g = _host.AddComponent<GuildExpeditionPresenter>();
                g.Initialize(null); g.Initialize(null);
                yield return Settle();
                Assert.AreEqual(1, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.name == GuildExpeditionPresenter.CanvasName), "Guild Expedition, reduced=" + reduced);
                g.TeardownUI();
                Object.Destroy(d); Object.Destroy(g);
                yield return null;
            }
        }
    }
}
