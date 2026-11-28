using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-360: a Battle that cannot start shows a message with a BACK button that returns Home; it is never a blank sky.</summary>
    public class BattleStartGuardTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true)) if (c != null && c.name == "BattleStartFailureCanvas") Object.DestroyImmediate(c.gameObject);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("BattleGuardBootstrap"); _spawned.Add(go);
            var b = go.AddComponent<GameBootstrap>(); b.Initialize(); return b;
        }

        [Test]
        public void StartFailure_ShowsAMessageAndBackReturnsHome()
        {
            GameBootstrap b = Spawn();
            int homeCalls = 0; b.OnReturnToCityRequested += () => homeCalls++;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Battle\] WARN showing the start-failure screen"));
            b.ShowBattleStartFailure("test");
            Assert.IsTrue(b.StartFailureShownForTests, "the failure screen must be on screen");
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"\[Battle\] BACK from the start-failure screen"));
            b.BackFromStartFailure();
            Assert.AreEqual(1, homeCalls, "BACK must hand control to Home exactly once");
            Assert.IsFalse(b.StartFailureShownForTests);
        }

        [Test]
        public void ShowingTheFailureTwice_KeepsOneScreen()
        {
            GameBootstrap b = Spawn();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"showing the start-failure screen"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"showing the start-failure screen"));
            b.ShowBattleStartFailure("a"); b.ShowBattleStartFailure("b");
            int n = 0; foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true)) if (c.name == "BattleStartFailureCanvas") n++;
            Assert.AreEqual(1, n);
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"BACK from the start-failure"));
            b.BackFromStartFailure();
        }
    }
}
