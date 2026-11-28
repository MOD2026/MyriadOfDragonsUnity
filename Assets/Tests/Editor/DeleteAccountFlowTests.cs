using System;
using System.IO;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-47: DeleteAccountFlow runs on IAccountDeletionGateway (AccountDeletionRequest, Status, Cancel): a request reaches the gateway and shows the server's grace end date, step 4 asks for the status and can cancel inside the grace period, and an offline answer shows the neutral retry line and changes nothing.
    /// Fake gateway. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class DeleteAccountFlowTests
    {
        private FakeAccountDeletionGateway _gw;
        private GameObject _host;
        private DeleteAccountFlow _flow;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
            _gw = new FakeAccountDeletionGateway { Clock = () => new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc) };
            DeleteAccountFlow.GatewayOverride = _gw;
            _host = new GameObject("DeleteFlowHost");
            _flow = DeleteAccountFlow.Show(_host, null);
            _flow.ShowStepForTests(2);
        }

        [TearDown]
        public void TearDown()
        {
            DeleteAccountFlow.GatewayOverride = null;
            GameObject c = GameObject.Find("DeleteAccountCanvas"); if (c != null) UnityEngine.Object.DestroyImmediate(c);
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
        }

        [Test]
        public void ARequest_ReachesTheGateway_AndStep3ShowsTheServersGraceEndDate()
        {
            _flow.RequestForTests();
            Assert.AreEqual("Pending", _gw.State);
            Assert.AreEqual(1, _gw.Requests);
            Assert.AreEqual(3, _flow.StepForTests);
            StringAssert.Contains("2026-11-19", _flow.GraceLineForTests, "20 October plus the 30-day grace");
        }

        [Test]
        public void Step4_AsksForTheStatus_AndCancelWorksInsideTheGracePeriod()
        {
            _flow.RequestForTests();
            _flow.ContinueForTests();
            Assert.AreEqual(4, _flow.StepForTests);
            StringAssert.Contains("2026-11-19", _flow.GraceLineForTests);
            _flow.CancelDeletionForTests();
            Assert.AreEqual("Cancelled", _gw.State);
            Assert.AreEqual(AccountDeletionPresenter.CancelledCopy, _flow.StatusLineForTests);
        }

        [Test]
        public void ACancelAfterTheGracePeriod_IsRefused_WithOneNeutralLine()
        {
            _flow.RequestForTests();
            _flow.ContinueForTests();
            _gw.Clock = () => new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            _flow.CancelDeletionForTests();
            Assert.AreEqual("Pending", _gw.State, "the server refused: nothing changed");
            Assert.AreEqual(AccountServerCopy.Neutral, _flow.StatusLineForTests);
        }

        [Test]
        public void Offline_ShowsTheNeutralRetryLine_AndStaysOnStep2_WithTheSameRequestIdKept()
        {
            _gw.Offline = true;
            _flow.RequestForTests();
            Assert.AreEqual(2, _flow.StepForTests);
            Assert.AreEqual(OfflineRetryState.Line, _flow.StatusLineForTests);
            Assert.AreEqual(0, _gw.Requests);
            string kept = MyriadOfDragons.Realm.RealmRequestIds.Intent("delete-account");
            _gw.Offline = false;
            _flow.RequestForTests();
            Assert.AreEqual(3, _flow.StepForTests, "the retry went through");
            Assert.AreEqual(kept, _gw.RequestId, "the retry carried the id kept from the first try");
        }

        [Test]
        public void CleanV2Copy_StatesTheApprovedThirtyDayGracePolicy()
        {
            StringAssert.Contains("30-day grace period", DeleteAccountFlow.GracePolicyCopy);
            StringAssert.Contains("player rows are purged", DeleteAccountFlow.GracePolicyCopy);
        }

        [Test]
        public void CleanV2Flow_ExposesAllFourStates()
        {
            _flow.ShowStepForTests(1); Assert.AreEqual(1, _flow.StepForTests);
            _flow.ShowStepForTests(2); Assert.AreEqual(2, _flow.StepForTests);
            _flow.ShowStepForTests(3); Assert.AreEqual(3, _flow.StepForTests);
            _flow.ShowStepForTests(4); Assert.AreEqual(4, _flow.StepForTests);
        }
    }
}
