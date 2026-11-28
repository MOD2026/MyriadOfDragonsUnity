using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Cloud Save sync rules against a fake cloud and in-memory files. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class CloudSaveServiceTests
    {
        private const string P1 = "{\"level\":5,\"gold\":900,\"unlockedStageIds\":[\"1-1\",\"2-3\"]}";
        private const string P2 = "{\"level\":9,\"gold\":2400,\"unlockedStageIds\":[\"1-1\",\"3-1\"]}";
        private MemoryCloudSaveFiles _files;
        private FakeCloudSave _cloud;
        private MemoryCloudSyncStore _store;
        private DateTime _now;
        private CloudSaveService _svc;

        [SetUp]
        public void SetUp()
        {
            _files = new MemoryCloudSaveFiles(); _cloud = new FakeCloudSave(); _store = new MemoryCloudSyncStore();
            _now = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
            _svc = new CloudSaveService(_files, _cloud, _store, () => _now);
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        private SyncOutcome Sync(SyncReason r = SyncReason.Manual) => Run(_svc.SyncAsync(r));

        [Test]
        public void FirstSync_WithProgressAndEmptyCloud_Uploads_AndRecordsTheTime()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Assert.AreEqual(SyncOutcome.Uploaded, Sync());
            Assert.IsNotNull(_cloud.Stored);
            Assert.AreEqual(1, _cloud.Stored.counter);
            Assert.IsNotNull(_svc.LastSyncedUtc);
            Assert.IsFalse(_svc.Dirty);
        }

        [Test]
        public void PristineDevice_WithNothingInTheCloud_UploadsNothing()
        {
            Assert.AreEqual(SyncOutcome.NothingToSync, Sync());
            Assert.AreEqual(0, _cloud.PutCount);
        }

        [Test]
        public void UnchangedSinceTheLastSync_IsInSync_AndWritesNothing()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            int puts = _cloud.PutCount;
            Assert.AreEqual(SyncOutcome.InSync, Sync());
            Assert.AreEqual(puts, _cloud.PutCount);
        }

        [Test]
        public void LocalChange_Uploads_AndTheCounterOnlyGoesUp()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            long first = _cloud.Stored.counter;
            _files.Files[CloudSaveService.ProfileFile] = P2;
            Assert.AreEqual(SyncOutcome.Uploaded, Sync());
            Assert.Greater(_cloud.Stored.counter, first);
        }

        [Test]
        public void CloudOnlyChange_IsDownloaded_AfterKeepingACopyOfTheLocalFiles()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            // another device uploads newer progress on top of the version this device last synced
            _cloud.Stored = new CloudSnapshot { counter = _cloud.Stored.counter + 1, hash = CloudSaveService.ComputeHash(new Dictionary<string, string> { { CloudSaveService.ProfileFile, P2 } }), files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = P2 } } };
            bool applied = false; _svc.Applied += () => applied = true;
            Assert.AreEqual(SyncOutcome.Downloaded, Sync());
            Assert.AreEqual(P2, _files.Files[CloudSaveService.ProfileFile]);
            Assert.IsTrue(applied);
            Assert.AreEqual(1, _files.Backups.Count);
            Assert.AreEqual(P1, _files.Backups[0][CloudSaveService.ProfileFile]);
        }

        [Test]
        public void NewPristineDevice_AfterSignIn_RestoresWithoutAskingForAConflict()
        {
            _cloud.Stored = new CloudSnapshot { counter = 4, hash = "h", files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = P2 } } };
            RestoreOffer offer = Run(_svc.CheckRestoreAsync());
            Assert.IsTrue(offer.ThisDeviceIsPristine);
            Assert.AreEqual(9, offer.Cloud.level);
            Assert.AreEqual("Chapter 3", offer.Cloud.chapter);
            Assert.AreEqual(SyncOutcome.Downloaded, Run(_svc.LoadCloudAsync()));
            Assert.AreEqual(P2, _files.Files[CloudSaveService.ProfileFile]);
        }

        [Test]
        public void BothSidesChanged_IsAConflict_AndNothingIsOverwrittenUntilTheChoice()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            _files.Files[CloudSaveService.ProfileFile] = "{\"level\":6,\"gold\":950,\"unlockedStageIds\":[\"1-1\",\"2-3\"]}";      // this device moves on
            _cloud.Stored = new CloudSnapshot { counter = _cloud.Stored.counter + 1, hash = "other-device", files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = P2 } } };      // so does the cloud
            Assert.AreEqual(SyncOutcome.Conflict, Sync());
            Assert.IsTrue(_svc.HasConflict);
            SyncConflict c = _svc.GetConflict();
            Assert.AreEqual(6, c.ThisDevice.level);
            Assert.AreEqual(9, c.Cloud.level);
            Assert.AreEqual(SyncOutcome.Conflict, Sync(), "stays a conflict until the player chooses");
            Assert.AreEqual(1, _cloud.PutCount, "no upload while the choice is open");
        }

        [Test]
        public void Conflict_UseCloud_ReplacesLocal_AndKeepsACopy()
        {
            MakeConflict();
            Assert.AreEqual(SyncOutcome.Downloaded, Run(_svc.ResolveAsync(ConflictChoice.UseCloud)));
            Assert.AreEqual(P2, _files.Files[CloudSaveService.ProfileFile]);
            Assert.AreEqual(1, _files.Backups.Count);
            Assert.IsFalse(_svc.HasConflict);
        }

        [Test]
        public void Conflict_UseThisDevice_OverwritesTheCloud_WithAHigherCounter()
        {
            MakeConflict();
            long cloudCounter = _cloud.Stored.counter;
            Assert.AreEqual(SyncOutcome.Uploaded, Run(_svc.ResolveAsync(ConflictChoice.UseThisDevice)));
            Assert.Greater(_cloud.Stored.counter, cloudCounter);
            Assert.AreEqual("{\"level\":6,\"gold\":950,\"unlockedStageIds\":[\"1-1\",\"2-3\"]}", _cloud.Stored.files[0].content);
        }

        private void MakeConflict()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            _files.Files[CloudSaveService.ProfileFile] = "{\"level\":6,\"gold\":950,\"unlockedStageIds\":[\"1-1\",\"2-3\"]}";
            _cloud.Stored = new CloudSnapshot { counter = _cloud.Stored.counter + 1, hash = "other-device", files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = P2 } } };
            Sync();
        }

        [Test]
        public void Tick_IsThrottledToOnceEveryTwoMinutes_ButPauseAndManualAreNot()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Assert.AreEqual(SyncOutcome.Uploaded, Sync(SyncReason.Tick));
            _files.Files[CloudSaveService.ProfileFile] = P2;
            _now = _now.AddSeconds(CloudSaveService.MinUploadSeconds - 1);
            int gets = _cloud.GetCount;
            Assert.AreEqual(SyncOutcome.Throttled, Sync(SyncReason.Tick));
            Assert.AreEqual(gets, _cloud.GetCount, "a throttled tick never touches the network");
            Assert.AreEqual(SyncOutcome.Uploaded, Sync(SyncReason.Pause), "app pause syncs at once");
            _files.Files[CloudSaveService.ProfileFile] = P1;
            _now = _now.AddSeconds(CloudSaveService.MinUploadSeconds + 1);
            Assert.AreEqual(SyncOutcome.Uploaded, Sync(SyncReason.Tick));
        }

        [Test]
        public void Offline_KeepsTheChangeQueued_AndUploadsWhenBack()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            _cloud.NextStatus = CloudStatus.Offline;
            Assert.AreEqual(SyncOutcome.Offline, Sync());
            Assert.IsTrue(_svc.Dirty);
            Assert.IsNull(_cloud.Stored);
            _cloud.NextStatus = CloudStatus.Ok;
            Assert.AreEqual(SyncOutcome.Uploaded, Sync());
            Assert.IsFalse(_svc.Dirty);
        }

        [Test]
        public void OverTheSizeLimit_IsRefusedBeforeAnyNetworkCall()
        {
            _files.Files[CloudSaveService.ProfileFile] = new string('x', CloudSaveService.MaxSnapshotBytes + 1);
            Assert.AreEqual(SyncOutcome.TooLarge, Sync());
            Assert.AreEqual(0, _cloud.GetCount);
        }

        [Test]
        public void TheHash_ChangesWithContent_AndNotWithInsertionOrder()
        {
            var a = new Dictionary<string, string> { { "a.json", "1" }, { "b.json", "2" } };
            var b = new Dictionary<string, string> { { "b.json", "2" }, { "a.json", "1" } };
            Assert.AreEqual(CloudSaveService.ComputeHash(a), CloudSaveService.ComputeHash(b));
            b["a.json"] = "3";
            Assert.AreNotEqual(CloudSaveService.ComputeHash(a), CloudSaveService.ComputeHash(b));
        }

        [Test]
        public void Sanitizer_ResetsGemsVipAndRelics_ButKeepsGoldAndProgress()
        {
            var p = new MyriadOfDragons.Save.PlayerProfile { level = 7, gold = 5000, gems = 999999, dragonRelics = 77, guildContribution = 410, vipPlanId = "monthly", vipExpiresUtcTicks = 123456, vipClaimsConsumed = 3 };
            var d = new MyriadOfDragons.Save.PlayerProfile();
            var stripped = UnityEngine.JsonUtility.FromJson<MyriadOfDragons.Save.PlayerProfile>(CloudSaveSanitizer.Strip(MyriadOfDragons.Save.SaveSystem.Serialize(p)));
            Assert.AreEqual(d.gems, stripped.gems);
            Assert.AreEqual(d.dragonRelics, stripped.dragonRelics);
            Assert.AreEqual(d.guildContribution, stripped.guildContribution, "the guild server owns it");
            Assert.AreEqual(d.vipPlanId, stripped.vipPlanId);
            Assert.AreEqual(d.vipExpiresUtcTicks, stripped.vipExpiresUtcTicks);
            Assert.AreEqual(d.vipClaimsConsumed, stripped.vipClaimsConsumed);
            Assert.AreEqual(7, stripped.level);
            Assert.AreEqual(5000, stripped.gold, "soft currency stays, a restore must not reset Gold");
        }

        [Test]
        public void ADownloadedProfile_KeepsThisDevicesGems_NotTheSnapshotsValue()
        {
            var mine = new MyriadOfDragons.Save.PlayerProfile { gems = 150, dragonRelics = 2, guildContribution = 33, vipPlanId = "weekly" };
            var forged = new MyriadOfDragons.Save.PlayerProfile { level = 30, gems = 9999999, dragonRelics = 5000, guildContribution = 99999, vipPlanId = "monthly" };
            CloudSaveSanitizer.CopyGuarded(mine, forged);
            Assert.AreEqual(150, forged.gems);
            Assert.AreEqual(2, forged.dragonRelics);
            Assert.AreEqual(33, forged.guildContribution, "a download keeps this device's Guild Contribution");
            Assert.AreEqual("weekly", forged.vipPlanId);
            Assert.AreEqual(30, forged.level, "progress still comes from the cloud");
        }

        [Test]
        public void Strip_OfUnreadableJson_ReturnsItUnchanged()
        {
            Assert.AreEqual("not json", CloudSaveSanitizer.Strip("not json"));
        }

        [Test]
        public void RestoreOffer_IsMarkedSame_WhenTheCloudHoldsWhatTheDeviceHas_AndNotWhenItDiffers()
        {
            _files.Files[CloudSaveService.ProfileFile] = P1;
            Sync();
            Assert.IsTrue(Run(_svc.CheckRestoreAsync()).SameAsDevice);
            _cloud.Stored = new CloudSnapshot { counter = _cloud.Stored.counter + 1, hash = "other", files = new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = P2 } } };
            Assert.IsFalse(Run(_svc.CheckRestoreAsync()).SameAsDevice);
        }

        [Test]
        public void ReturningPlayer_ShowsLoadMyProgress_OnlyWhenAnActionIsGiven()
        {
            var host = new UnityEngine.GameObject("ReturningHost");
            try
            {
                var without = MyriadOfDragons.UI.LoginReturningPresenter.Show(host, "Arden", () => { }, () => { });
                Assert.IsNull(without.CanvasObjectForTests.transform.Find("Btn_LoadProgress"));
                UnityEngine.Object.DestroyImmediate(without.CanvasObjectForTests);
                var with = MyriadOfDragons.UI.LoginReturningPresenter.Show(host, "Arden", () => { }, () => { }, () => { });
                Assert.IsNotNull(with.CanvasObjectForTests.transform.Find("Btn_LoadProgress"));
                UnityEngine.Object.DestroyImmediate(with.CanvasObjectForTests);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        private sealed class ScreenHolder { public readonly MyriadOfDragons.Save.PlayerProfile Held; public ScreenHolder(MyriadOfDragons.Save.PlayerProfile p) { Held = p; } }

        [Test]
        public void ARealDownload_IsVisibleToEveryScreenHoldingTheOldProfileReference()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsCloudApply_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(dir);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            try
            {
                MyriadOfDragons.Save.PlayerProfile live = MyriadOfDragons.Save.SaveSystem.CurrentProfile;
                live.level = 1; live.gold = 10; live.gems = 150; live.guildContribution = 7;
                MyriadOfDragons.Save.SaveSystem.Save(live);
                var home = new ScreenHolder(live);      // two screens that grabbed the profile earlier
                var shop = new ScreenHolder(live);
                var cloud = new MyriadOfDragons.Save.PlayerProfile { level = 9, gold = 777, gems = 99999, guildContribution = 55555 };
                var files = new LocalCloudSaveFiles();
                files.Apply(new List<CloudFile> { new CloudFile { name = CloudSaveService.ProfileFile, content = MyriadOfDragons.Save.SaveSystem.Serialize(cloud) } });
                Assert.AreSame(live, MyriadOfDragons.Save.SaveSystem.CurrentProfile, "the live object is kept");
                Assert.AreEqual(9, home.Held.level);
                Assert.AreEqual(777, shop.Held.gold);
                Assert.AreEqual(150, home.Held.gems, "Gems stay as this device has them");
                Assert.AreEqual(7, shop.Held.guildContribution, "so does Guild Contribution");
            }
            finally
            {
                MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
                MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ConsentAndPurchaseLedger_AreNeverInTheSyncedSet()
        {
            CollectionAssert.DoesNotContain(CloudSaveService.SyncedFiles, "consent.json");
            CollectionAssert.DoesNotContain(CloudSaveService.SyncedFiles, "purchase_ledger.json");
        }
    }
}
