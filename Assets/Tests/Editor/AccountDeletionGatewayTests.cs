using System;
using System.Collections.Generic;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Account deletion with a grace period and cancel through IAccountDeletionGateway. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class AccountDeletionGatewayTests
    {
        private FakeAccountDeletionGateway _server;
        private DateTime _now;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
            _server = new FakeAccountDeletionGateway { Clock = () => _now };
            PlayerPrefs.DeleteKey(AccountDeletionPresenter.PrefRequestId);
            PlayerPrefs.DeleteKey(AccountDeletionPresenter.PrefGraceEndMs);
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            PlayerPrefs.DeleteKey(AccountDeletionPresenter.PrefRequestId);
            PlayerPrefs.DeleteKey(AccountDeletionPresenter.PrefGraceEndMs);
        }

        private static T Run<T>(System.Threading.Tasks.Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void ARequest_IsPending_WithAThirtyDayGrace_AndTheDateIsShown()
        {
            AccountServerResult r = Run(_server.RequestDeletionAsync("r1", 0));
            Assert.IsTrue(AccountServerCopy.IsPending(r));
            AccountServerResult status = Run(_server.GetDeletionStatusAsync("r1"));
            Assert.AreEqual(new DateTimeOffset(_now.AddDays(30)).ToUnixTimeMilliseconds(), status.graceEndsUtcMs, "the status carries the server's grace end");
            long end = AccountDeletionPresenter.GraceEndMs(status, 0);
            Assert.AreEqual(status.graceEndsUtcMs, end);
            StringAssert.Contains("2026-11-18", AccountDeletionPresenter.GraceDateCopy(end));
        }

        [Test]
        public void TheServersGraceDate_WinsOverRequestTimePlusThirtyDays()
        {
            long server = new DateTimeOffset(new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
            var answer = new AccountServerResult { success = true, serverUtcMs = 1L, graceEndsUtcMs = server };
            Assert.AreEqual(server, AccountDeletionPresenter.GraceEndMs(answer, 5L));
            StringAssert.Contains("2026-12-25", AccountDeletionPresenter.GraceDateCopy(AccountDeletionPresenter.GraceEndMs(answer, 5L)));
        }

        [Test]
        public void WithNoServerTime_TheDeviceClockAtTheRequestStandsIn()
        {
            long device = new DateTimeOffset(_now).ToUnixTimeMilliseconds();
            Assert.AreEqual(device + 30L * 86400000L, AccountDeletionPresenter.GraceEndMs(new AccountServerResult { success = true }, device));
            Assert.AreEqual(string.Empty, AccountDeletionPresenter.GraceDateCopy(0));
        }

        [Test]
        public void ARetryWithTheSameRequestId_ReplaysInsteadOfRequestingTwice()
        {
            Run(_server.RequestDeletionAsync("r1", 0));
            AccountServerResult again = Run(_server.RequestDeletionAsync("r1", 0));
            Assert.IsTrue(AccountServerCopy.IsPending(again));
            Assert.AreEqual(1, _server.Requests);
        }

        [Test]
        public void Cancel_WorksInsideTheGrace_AndIsRefusedAfterIt()
        {
            Run(_server.RequestDeletionAsync("r1", 0));
            _now = _now.AddDays(29);
            Assert.IsTrue(AccountServerCopy.IsAccepted(Run(_server.CancelDeletionAsync("r1"))));
            Assert.AreEqual("Cancelled", _server.State);

            var late = new FakeAccountDeletionGateway { Clock = () => _now };
            Run(late.RequestDeletionAsync("r2", 0));
            _now = _now.AddDays(31);
            Assert.IsFalse(AccountServerCopy.IsAccepted(Run(late.CancelDeletionAsync("r2"))));
            Assert.AreEqual("Pending", late.State);
        }

        [Test]
        public void CancelWithNothingPending_OrOffline_IsNotAccepted()
        {
            Assert.IsFalse(AccountServerCopy.IsAccepted(Run(_server.CancelDeletionAsync("r1"))));
            Run(_server.RequestDeletionAsync("r1", 0));
            _server.Offline = true;
            Assert.IsFalse(AccountServerCopy.IsAccepted(Run(_server.CancelDeletionAsync("r1"))));
            Assert.AreEqual("Pending", _server.State);
        }

        [Test]
        public void ThePendingScreen_ShowsTheGraceDate_AndCancelClearsTheLocalRequestOnlyAfterTheServerSaidYes()
        {
            Run(_server.RequestDeletionAsync("r1", 0));
            PlayerPrefs.SetString(AccountDeletionPresenter.PrefRequestId, "r1");
            PlayerPrefs.SetString(AccountDeletionPresenter.PrefGraceEndMs, AccountDeletionPresenter.GraceEndMs(Run(_server.GetDeletionStatusAsync("r1")), 0).ToString());
            _host = new GameObject("DeleteHost");
            var p = AccountDeletionPresenter.Show(_host, _server, new UnavailableProviderTokenSource(), new List<AccountProvider>(), null);
            Transform cancel = p.CanvasObjectForTests.transform.Find("Btn_CancelDeletion");
            Assert.IsNotNull(cancel, "the pending view offers CANCEL DELETION");
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("GraceDate"));
            _server.Offline = true;
            cancel.GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(PlayerPrefs.HasKey(AccountDeletionPresenter.PrefRequestId), "a failed cancel changes nothing");
            _server.Offline = false;
            p.CanvasObjectForTests.transform.Find("Btn_CancelDeletion").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(PlayerPrefs.HasKey(AccountDeletionPresenter.PrefRequestId));
            Assert.AreEqual("Cancelled", _server.State);
        }
    }
}
