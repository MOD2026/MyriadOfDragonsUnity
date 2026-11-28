using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Play Mode teardown for the remaining WH presenters that had the deferred-Destroy gap: Battle Pass,
    /// Mail Inbox, Spell Loadout picker, VIP subscription, Settings and the Empire building detail popup.
    /// Destroy() lands at the end of the frame, so rebuild/close must hide the outgoing canvas at once:
    /// one live canvas after rebuild, none after teardown, no live raycast layer left, idempotent, and a
    /// reopen that makes exactly one. (Bazaar, Chat, Friends carry the identical one-line change; their
    /// default gateways are live CloudCode clients, so they are not driven from here.)
    /// </summary>
    public class WhPopupCanvasLifecyclePlayModeTests
    {
        private sealed class Handle
        {
            public string Name;
            public string CanvasName;
            public Func<GameObject> Canvas;
            public Action Open;
            public Action Teardown;
        }

        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWhPopupLife_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("WhPopupLifeHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null && c.name.EndsWith("Canvas")) UnityEngine.Object.Destroy(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Handle[] Handles()
        {
            var battlePass = _host.AddComponent<BattlePassPresenter>();
            var mail = _host.AddComponent<MailInboxPresenter>();
            var spells = _host.AddComponent<SpellLoadoutPickerPresenter>();
            var vip = _host.AddComponent<VipSubscriptionPresenter>();
            var settings = _host.AddComponent<SettingsPresenter>();
            var building = _host.AddComponent<EmpireBuildingDetailPresenter>();
            return new[]
            {
                new Handle { Name = "BattlePass", CanvasName = BattlePassPresenter.CanvasName, Canvas = () => battlePass.CanvasObjectForTests,
                    Open = () => battlePass.Initialize(null), Teardown = battlePass.TeardownUI },
                new Handle { Name = "MailInbox", CanvasName = MailInboxPresenter.CanvasName, Canvas = () => mail.CanvasObjectForTests,
                    Open = () => mail.Initialize(null), Teardown = mail.TeardownUI },
                new Handle { Name = "SpellLoadoutPicker", CanvasName = SpellLoadoutPickerPresenter.CanvasName, Canvas = () => spells.CanvasObjectForTests,
                    Open = () => spells.Initialize(null), Teardown = spells.TeardownUI },
                new Handle { Name = "VipSubscription", CanvasName = VipSubscriptionPresenter.CanvasName, Canvas = () => vip.CanvasObjectForTests,
                    Open = () => vip.Initialize(null), Teardown = vip.TeardownUI },
                new Handle { Name = "Settings", CanvasName = "SettingsCanvas", Canvas = () => settings.CanvasObjectForTests,
                    Open = () => settings.Initialize(null), Teardown = settings.TeardownUI },
                new Handle { Name = "EmpireBuildingDetail", CanvasName = EmpireBuildingDetailPresenter.CanvasName, Canvas = () => building.CanvasObjectForTests,
                    Open = () => building.Initialize(EmpireBuildingKind.Castle, null), Teardown = building.TeardownUI },
            };
        }

        private static Canvas[] Live(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c => c != null && c.name == name && c.gameObject.activeInHierarchy).ToArray();

        private static int LiveRaycast(string name) =>
            UnityEngine.Object.FindObjectsOfType<Graphic>()
                .Count(g => g != null && g.raycastTarget && g.gameObject.activeInHierarchy && g.canvas != null && g.canvas.rootCanvas.name == name);

        [UnityTest]
        public IEnumerator Rebuild_LeavesExactlyOneLiveCanvas_ThisVeryFrame()
        {
            foreach (Handle h in Handles())
            {
                h.Open();
                GameObject first = h.Canvas();
                Assert.IsNotNull(first, h.Name + ": setup");
                int raycastOne = LiveRaycast(h.CanvasName);

                h.Open();
                Assert.AreEqual(1, Live(h.CanvasName).Length, h.Name + ": one live canvas immediately");
                Assert.IsFalse(first.activeSelf, h.Name + ": the outgoing canvas is hidden at once");
                Assert.AreEqual(raycastOne, LiveRaycast(h.CanvasName), h.Name + ": no second set of raycast targets");

                yield return null;
                Assert.IsTrue(first == null, h.Name + ": destroyed by the next frame");
                Assert.AreEqual(1, Live(h.CanvasName).Length);
                h.Teardown();
            }
        }

        [UnityTest]
        public IEnumerator Teardown_LeavesZeroLiveCanvases_NoStaleBlocker_AndIsIdempotent()
        {
            foreach (Handle h in Handles())
            {
                h.Open();
                h.Teardown();
                Assert.AreEqual(0, Live(h.CanvasName).Length, h.Name + ": zero live canvases the same frame");
                Assert.AreEqual(0, LiveRaycast(h.CanvasName), h.Name + ": no stale raycast blocker");
                Assert.IsNull(h.Canvas(), h.Name + ": no stale canvas reference");

                h.Teardown();
                yield return null;
                Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == h.CanvasName));
            }
        }

        [UnityTest]
        public IEnumerator Reopen_AfterTeardown_CreatesExactlyOneCanvas()
        {
            foreach (Handle h in Handles())
            {
                h.Open();
                h.Teardown();
                h.Open();
                Assert.AreEqual(1, Live(h.CanvasName).Length, h.Name + ": reopen makes exactly one canvas");
                yield return null;
                Assert.AreEqual(1, Live(h.CanvasName).Length);
                h.Teardown();
            }
        }
    }
}
