using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>COMPLIANCE capture: consent (main, manage), deletion steps, data export steps and Legal and About, built by the real presenters at 1920x1080 into artifacts/mock_compliance_*_&lt;tag&gt;/.
    /// A CAPTURE RUN, not a test run (owner 2026-10-11). NOT RUN by the author until CC13 approves the single run.</summary>
    public partial class MockProofCapture
    {
        private sealed class OfflineGateway : IAccountServerGateway
        {
            public Task<AccountServerResult> RequestDeletionAsync(string id, long v) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> GetDeletionStatusAsync(string id) => Task.FromResult(AccountServerResult.Offline());
            public Task<AccountServerResult> RequestExportAsync(string id) => Task.FromResult(AccountServerResult.Offline());
        }

        [Test]
        public void CaptureComplianceScreens()
        {
            PlayerPrefs.DeleteKey(AccountDeletionPresenter.PrefRequestId);
            var consent = ConsentPresenter.Show(Host("MockConsent"), () => { }, false, "DE");
            Capture("compliance_consent", consent.CanvasObjectForTests);
            Object.DestroyImmediate(consent.CanvasObjectForTests);

            var manage = ConsentPresenter.Show(Host("MockConsentManage"), () => { }, true, "DE");
            Capture("compliance_consent_manage", manage.CanvasObjectForTests);
            Object.DestroyImmediate(manage.CanvasObjectForTests);
            var manageOn = ConsentPresenter.Show(Host("MockConsentManageOn"), () => { }, true, "US");      // a region where both choices default On
            Capture("compliance_consent_manage_on", manageOn.CanvasObjectForTests);
            Object.DestroyImmediate(manageOn.CanvasObjectForTests);

            var del = AccountDeletionPresenter.Show(Host("MockDelete"), new OfflineGateway(), new UnavailableProviderTokenSource(), new List<AccountProvider> { AccountProvider.Google }, null, false);
            for (int step = 1; step <= 6; step++)
            {
                del.ShowStepForTests(step);
                Capture("compliance_delete" + step, del.CanvasObjectForTests);
            }
            Object.DestroyImmediate(del.CanvasObjectForTests);

            var exp = DataExportPresenter.Show(Host("MockExport"), new OfflineGateway(), null);
            for (int step = 1; step <= 4; step++)
            {
                exp.ShowStepForTests(step);
                Capture("compliance_export" + step, exp.CanvasObjectForTests);
            }
            Object.DestroyImmediate(exp.CanvasObjectForTests);

            var legal = LegalAboutPresenter.Show(Host("MockLegal"), null);
            Capture("compliance_legal", legal.CanvasObjectForTests);
            Object.DestroyImmediate(legal.CanvasObjectForTests);
        }

        [Test]
        public void CaptureCloudSaveScreens()
        {
            const string local = "{\"level\":6,\"gold\":950,\"unlockedStageIds\":[\"1-1\",\"2-3\"]}";
            const string remote = "{\"level\":9,\"gold\":2400,\"unlockedStageIds\":[\"1-1\",\"3-1\"]}";
            var files = new MemoryCloudSaveFiles(); files.Files[CloudSaveService.ProfileFile] = "{\"level\":5,\"gold\":900,\"unlockedStageIds\":[\"1-1\"]}";
            var cloud = new FakeCloudSave();
            var now = new System.DateTime(2026, 10, 19, 12, 0, 0, System.DateTimeKind.Utc);
            var svc = new CloudSaveService(files, cloud, new MemoryCloudSyncStore(), () => now);
            svc.SyncAsync(SyncReason.Manual).GetAwaiter().GetResult();      // synced once
            files.Files[CloudSaveService.ProfileFile] = local;               // this device moves on
            cloud.Stored = new CloudSnapshot { counter = cloud.Stored.counter + 1, hash = "other", savedUtcTicks = now.AddHours(-3).Ticks, files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = remote } } };
            svc.SyncAsync(SyncReason.Manual).GetAwaiter().GetResult();      // conflict

            var status = CloudSavePresenter.Show(Host("MockCloudStatus"), svc, null);
            Capture("cloudsave_status", status.CanvasObjectForTests);
            Object.DestroyImmediate(status.CanvasObjectForTests);

            var conflict = CloudSaveConflictPresenter.Show(Host("MockCloudConflict"), svc, null);
            Capture("cloudsave_conflict", conflict.CanvasObjectForTests);
            Object.DestroyImmediate(conflict.CanvasObjectForTests);

            var offer = new RestoreOffer { Cloud = new SaveSummary { level = 9, gold = 2400, chapter = "Chapter 3", lastPlayedUtcTicks = now.AddHours(-3).Ticks }, ThisDeviceIsPristine = true };
            var restore = CloudSaveRestorePresenter.Show(Host("MockCloudRestore"), svc, offer, null);
            Capture("cloudsave_restore", restore.CanvasObjectForTests);
            Object.DestroyImmediate(restore.CanvasObjectForTests);
        }
    }
}
