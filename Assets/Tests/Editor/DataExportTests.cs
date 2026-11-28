using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-43 step 2: Download my data. A ready export is saved as a JSON file and can be copied; an offline answer shows the neutral retry line (no banned wording) and TRY AGAIN, and the second try works once the gateway is back.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class DataExportTests
    {
        private sealed class ExportGateway : IAccountServerGateway
        {
            public bool Online;
            public string Json = "{\"profile\":{\"level\":7},\"purchases\":[]}";
            public Task<AccountServerResult> RequestDeletionAsync(string requestId, long v) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> GetDeletionStatusAsync(string requestId) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> RequestExportAsync(string requestId)
                => Task.FromResult(Online ? new AccountServerResult { success = true, state = "Ready", exportRequestId = "EX-1234", exportJson = Json } : AccountServerResult.Offline());
        }

        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsExport_" + Guid.NewGuid().ToString("N"));
            DataExportFiles.OverrideDirectoryForTests(_dir);
            _host = new GameObject("ExportHost");
        }

        [TearDown]
        public void TearDown()
        {
            DataExportFiles.OverrideDirectoryForTests(null);
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            GameObject c = GameObject.Find(DataExportPresenter.CanvasName); if (c != null) UnityEngine.Object.DestroyImmediate(c);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = Deep(c, name); if (f != null) return f; }
            return null;
        }

        private static void Press(string button) => Deep(GameObject.Find(DataExportPresenter.CanvasName).transform, button).GetComponent<Button>().onClick.Invoke();
        private static string Text(string label) => Deep(GameObject.Find(DataExportPresenter.CanvasName).transform, label).GetComponent<Text>().text;

        [Test]
        public void AReadyExport_IsSavedAsJson_AndCanBeCopied()
        {
            var gw = new ExportGateway { Online = true };
            DataExportPresenter.Show(_host, gw, null);
            Press("Btn_Request");
            string path = Path.Combine(_dir, "my_data_EX-1234.json");
            Assert.IsTrue(File.Exists(path), "the export is saved");
            StringAssert.Contains("\"level\":7", File.ReadAllText(path));
            StringAssert.Contains("my_data_EX-1234.json", Text("Saved"));
            Press("Btn_Copy");
            Assert.AreEqual(gw.Json, GUIUtility.systemCopyBuffer);
        }

        [Test]
        public void Offline_ShowsTheNeutralRetryLine_AndTryAgainWorksOnceBack()
        {
            var gw = new ExportGateway { Online = false };
            DataExportPresenter.Show(_host, gw, null);
            Press("Btn_Request");
            Assert.AreEqual(OfflineRetryState.Line, Text("Result"));
            Assert.IsTrue(OfflineRetryState.IsClean(Text("Result")), "no banned wording");
            Assert.IsFalse(Directory.Exists(_dir) && Directory.GetFiles(_dir).Length > 0, "nothing saved while offline");
            gw.Online = true;
            Press("Btn_Retry");
            Press("Btn_Request");
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "my_data_EX-1234.json")));
        }

        [Test]
        public void AnEmptyAnswer_SavesNothing_AndTheFileNameIsSanitised()
        {
            Assert.IsNull(DataExportFiles.Save("  ", "EX-1"));
            string p = DataExportFiles.Save("{}", "../../evil name");
            Assert.IsNotNull(p);
            Assert.AreEqual(_dir, Path.GetDirectoryName(p), "no path traversal");
            StringAssert.DoesNotContain("..", Path.GetFileName(p));
        }

        [Test]
        public void TheExportFunctionName_IsTheAccountModulesUntilBeListsTheRoute()
        {
            Assert.AreEqual("RequestAccountDataExport", UnityAccountServerGateway.ExportFunction);
        }
    
        // ---------- MT-47: the BE-70 reply shapes ----------

        private const string Full = "{\"accountId\":\"player-a\",\"profile\":{},\"walletLedger\":[],\"mail\":[],\"safetyReportsAuthored\":[],\"guildMemberships\":[]}";

        [Test]
        public void TheFinishedExport_IsMappedFromAllSixSections_AndKeptAsItCame()
        {
            Assert.IsTrue(AccountExportMapper.LooksLikeExport(Full));
            AccountServerResult r = AccountExportMapper.Map(Full, "export-1");
            Assert.IsTrue(r.success);
            Assert.AreEqual("Ready", r.state);
            Assert.AreEqual("export-1", r.exportRequestId);
            Assert.AreEqual(Full, r.exportJson);
            CollectionAssert.AreEqual(new[] { "accountId", "profile", "walletLedger", "mail", "safetyReportsAuthored", "guildMemberships" }, AccountExportMapper.Sections);
        }

        [Test]
        public void AnExportMissingASection_IsNotTreatedAsFinished()
        {
            string partial = "{\"accountId\":\"player-a\",\"profile\":{},\"mail\":[]}";
            Assert.IsFalse(AccountExportMapper.LooksLikeExport(partial));
        }

        [Test]
        public void TheJobAnswer_PendingStaysPending_AndAnEmptyReplyIsOffline()
        {
            AccountServerResult pending = AccountExportMapper.Map("{\"success\":true,\"state\":\"Pending\"}", "export-1");
            Assert.IsTrue(AccountServerCopy.IsAccepted(pending));
            Assert.IsTrue(AccountServerCopy.IsPending(pending));
            Assert.AreEqual("export-1", pending.exportRequestId);
            AccountServerResult none = AccountExportMapper.Map("", "export-1");
            Assert.IsFalse(none.success);
            Assert.AreEqual("OFFLINE", none.errorCode);
        }

        private sealed class JobGateway : IAccountServerGateway
        {
            public int Calls;
            public readonly System.Collections.Generic.List<string> Ids = new System.Collections.Generic.List<string>();
            public bool Ready;
            public Task<AccountServerResult> RequestDeletionAsync(string requestId, long v) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> GetDeletionStatusAsync(string requestId) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> RequestExportAsync(string requestId)
            {
                Calls++; Ids.Add(requestId);
                return Task.FromResult(Ready ? AccountExportMapper.Map(Full, requestId) : AccountExportMapper.Map("{\"success\":true,\"state\":\"Pending\"}", requestId));
            }
        }

        [Test]
        public void APendingJob_ShowsAProgressLineAndCheckAgain_WithTheSameRequestId_ThenSaves()
        {
            var gw = new JobGateway();
            DataExportPresenter.Show(_host, gw, null);
            Press("Btn_Request");
            Assert.AreEqual(DataExportPresenter.PendingCopy, Text("Result"));
            Assert.IsTrue(OfflineRetryState.IsClean(Text("Result")), "no banned wording");
            Assert.IsFalse(Directory.Exists(_dir) && Directory.GetFiles(_dir).Length > 0, "nothing saved yet");
            gw.Ready = true;
            Press("Btn_Retry");      // CHECK AGAIN
            Assert.AreEqual(2, gw.Calls);
            Assert.AreEqual(gw.Ids[0], gw.Ids[1], "the same job is asked about again");
            Assert.AreEqual(1, Directory.GetFiles(_dir).Length, "the finished export is saved");
        }
    }
}
