using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Battle;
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
    /// Play Mode teardown for Permit Week Key, Memory Expedition, Empire Expedition and Tactical Puzzle:
    /// Destroy() is deferred to the end of the frame, so a rebuild/teardown must hide the outgoing canvas
    /// immediately - one live canvas after rebuild, none after teardown, no live raycast layer left behind,
    /// idempotent teardown, no stale UI references, and a reopen that makes exactly one canvas.
    /// </summary>
    public class WhPresenterCanvasLifecyclePlayModeTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWhCanvasLife_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("WhCanvasLifeHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            foreach (string n in new[] { PermitWeekKeyPresenter.CanvasName, MemoryExpeditionPresenter.CanvasName,
                         EmpireExpeditionPresenter.CanvasName, TacticalPuzzlePresenter.CanvasName })
            {
                GameObject leftover = GameObject.Find(n);
                if (leftover != null) UnityEngine.Object.Destroy(leftover);
            }
            TacticalPuzzleLibrary.ClearPuzzlesForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Canvas[] Live(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c => c != null && c.name == name && c.gameObject.activeInHierarchy).ToArray();

        private static int LiveRaycast(string name) =>
            UnityEngine.Object.FindObjectsOfType<Graphic>()
                .Count(g => g != null && g.raycastTarget && g.gameObject.activeInHierarchy && g.canvas != null && g.canvas.rootCanvas.name == name);

        /// <summary>Uniform handle over the four presenters.</summary>
        private sealed class Handle
        {
            public string CanvasName;
            public Func<GameObject> Canvas;
            public Action Open;
            public Action Teardown;
            public Func<bool> HoldsRefs;
            public Func<Action, bool> OpenWithBack; // returns true if a Back button was pressed
        }

        private Handle Permit()
        {
            var p = _host.AddComponent<PermitWeekKeyPresenter>();
            return new Handle
            {
                CanvasName = PermitWeekKeyPresenter.CanvasName,
                Canvas = () => p.CanvasObjectForTests,
                Open = () => p.Initialize(null, new Stub()),
                Teardown = p.TeardownUI,
                HoldsRefs = () => p.HoldsScreenReferencesForTests,
                OpenWithBack = cb => { p.Initialize(cb, new Stub()); PressBack(p.CanvasObjectForTests); return true; },
            };
        }

        private Handle Memory()
        {
            var p = _host.AddComponent<MemoryExpeditionPresenter>();
            p.SetUtcNowForTests(new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc));
            return new Handle
            {
                CanvasName = MemoryExpeditionPresenter.CanvasName,
                Canvas = () => p.CanvasObjectForTests,
                Open = () => p.Initialize(null),
                Teardown = p.TeardownUI,
                HoldsRefs = () => p.HoldsScreenReferencesForTests,
                OpenWithBack = cb => { p.Initialize(cb); PressBack(p.CanvasObjectForTests); return true; },
            };
        }

        private Handle EmpireExpedition()
        {
            var p = _host.AddComponent<EmpireExpeditionPresenter>();
            return new Handle
            {
                CanvasName = EmpireExpeditionPresenter.CanvasName,
                Canvas = () => p.CanvasObjectForTests,
                Open = () => p.Initialize(onBack: null),
                Teardown = p.TeardownUI,
                HoldsRefs = () => p.HoldsScreenReferencesForTests,
                OpenWithBack = null,
            };
        }

        private Handle Tactical()
        {
            var p = _host.AddComponent<TacticalPuzzlePresenter>();
            return new Handle
            {
                CanvasName = TacticalPuzzlePresenter.CanvasName,
                Canvas = () => p.CanvasObjectForTests,
                Open = () => p.Initialize(new TacticalPuzzleDefinition[0]),
                Teardown = p.TeardownUI,
                HoldsRefs = () => p.HoldsScreenReferencesForTests,
                OpenWithBack = null,
            };
        }

        private static void PressBack(GameObject canvas) =>
            canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();

        [UnityTest]
        public IEnumerator Rebuild_LeavesExactlyOneLiveCanvas_ThisVeryFrame_OnEveryPresenter()
        {
            foreach (Handle h in new[] { Permit(), Memory(), EmpireExpedition(), Tactical() })
            {
                h.Open();
                GameObject first = h.Canvas();
                int raycastOne = LiveRaycast(h.CanvasName);
                Assert.Greater(raycastOne, 0, h.CanvasName + ": setup - the screen has live controls");

                h.Open(); // rebuild
                Assert.AreEqual(1, Live(h.CanvasName).Length, h.CanvasName + ": one live canvas immediately");
                Assert.AreNotSame(first, h.Canvas());
                Assert.IsFalse(first.activeSelf, h.CanvasName + ": the outgoing canvas is hidden at once");
                Assert.AreEqual(raycastOne, LiveRaycast(h.CanvasName), h.CanvasName + ": no second set of raycast targets");

                yield return null;
                Assert.IsTrue(first == null, h.CanvasName + ": destroyed by the next frame");
                Assert.AreEqual(1, Live(h.CanvasName).Length);
                h.Teardown();
            }
        }

        [UnityTest]
        public IEnumerator Teardown_LeavesZeroLiveCanvases_NoStaleBlocker_NoStaleRefs_AndIsIdempotent()
        {
            foreach (Handle h in new[] { Permit(), Memory(), EmpireExpedition(), Tactical() })
            {
                h.Open();
                Assert.IsTrue(h.HoldsRefs(), h.CanvasName + ": setup");

                h.Teardown();
                Assert.AreEqual(0, Live(h.CanvasName).Length, h.CanvasName + ": zero live canvases the same frame");
                Assert.AreEqual(0, LiveRaycast(h.CanvasName), h.CanvasName + ": no stale raycast blocker");
                Assert.IsFalse(h.HoldsRefs(), h.CanvasName + ": no stale UI references");

                h.Teardown();
                yield return null;
                Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == h.CanvasName));
                Assert.AreEqual(0, LiveRaycast(h.CanvasName));
            }
        }

        [UnityTest]
        public IEnumerator Reopen_AfterTeardown_CreatesExactlyOneCanvas()
        {
            foreach (Handle h in new[] { Permit(), Memory(), EmpireExpedition(), Tactical() })
            {
                h.Open();
                h.Teardown();
                h.Open();
                Assert.AreEqual(1, Live(h.CanvasName).Length, h.CanvasName + ": reopen makes exactly one canvas");
                yield return null;
                Assert.AreEqual(1, Live(h.CanvasName).Length);
                h.Teardown();
            }
        }

        [UnityTest]
        public IEnumerator Back_OnPermitAndMemory_FiresOnce_AndTheCallerSeesNoLiveCanvas()
        {
            foreach (Handle h in new[] { Permit(), Memory() })
            {
                int calls = 0;
                bool liveInside = true;
                h.OpenWithBack(() => { calls++; liveInside = Live(h.CanvasName).Length > 0; });
                Assert.AreEqual(1, calls, h.CanvasName + ": Back fires exactly once");
                Assert.IsFalse(liveInside, h.CanvasName + ": the caller sees the screen underneath, not a still-live canvas");
                yield return null;
                Assert.AreEqual(0, Live(h.CanvasName).Length);
            }
        }

        private sealed class Stub : IPermitWeekKeyGateway
        {
            public Task<PermitStatusResult> GetStatusAsync(string a, CancellationToken c) =>
                Task.FromResult(new PermitStatusResult { currentWeekKey = "W0" });

            public Task<PermitClaimResult> ClaimWeeklyAsync(string a, CancellationToken c) =>
                Task.FromResult(new PermitClaimResult { success = true, weekKey = "W0" });
        }
    }
}
