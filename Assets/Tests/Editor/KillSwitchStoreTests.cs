using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P2004): the kill-switch cache and fetch processing (atomic last-good cache, never overwritten by anything invalid), the activation timing and the log lines. A fake transport; no network. Written, NOT run.</summary>
    public class KillSwitchStoreTests
    {
        private string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "MyriadKillSwitch_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); KillSwitch.OverrideDirectoryForTests(_dir); }
        [TearDown] public void TearDown() { KillSwitch.ResetForTests(); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private const string Rel = "release";
        private static string Doc(int gen, string flags = "\"chat\":false", string env = "release") => "{\"schema_version\":1,\"environment\":\"" + env + "\",\"generation\":" + gen + ",\"published_at_utc\":\"2026-11-18T12:00:00Z\",\"flags\":{" + flags + "}}";
        private static KillSwitch.TransportResult Ok(string body, string etag = null) => new KillSwitch.TransportResult(200, body, etag);
        private string Cache() => File.Exists(KillSwitch.CachePath) ? File.ReadAllText(KillSwitch.CachePath) : null;

        // ----- accept and persist -----

        [Test]
        public void Process_AValidNewDocument_IsAccepted_AndWrittenAtomically_NoTemporaryFileLeft()
        {
            Assert.AreEqual(KillSwitch.Outcome.Accepted, KillSwitch.Process(Ok(Doc(2), "\"v1\""), Rel));
            Assert.AreEqual(Doc(2), Cache()); Assert.IsFalse(File.Exists(KillSwitch.CachePath + ".tmp"));
            KillSwitch.Cached c = KillSwitch.ReadCache(Rel); Assert.AreEqual(2, c.Generation); Assert.AreEqual("\"v1\"", c.ETag);
        }

        [Test] public void Process_ANewerGeneration_ReplacesTheCache() { KillSwitch.Process(Ok(Doc(2)), Rel); Assert.AreEqual(KillSwitch.Outcome.Accepted, KillSwitch.Process(Ok(Doc(3, "\"chat\":false,\"mail\":false")), Rel)); Assert.AreEqual(3, KillSwitch.ReadCache(Rel).Generation); Assert.AreEqual(2, KillSwitch.ReadCache(Rel).Doc.Flags.Count); }

        [Test] public void WriteAtomic_ReplacesAnExistingFile_AndKeepsNoTemporaryFile() { Assert.IsTrue(KillSwitch.WriteAtomic(KillSwitch.CachePath, "a")); Assert.IsTrue(KillSwitch.WriteAtomic(KillSwitch.CachePath, "bb")); Assert.AreEqual("bb", Cache()); Assert.IsFalse(File.Exists(KillSwitch.CachePath + ".tmp")); }

        // ----- never overwrite a good cache -----

        private void AssertGoodCacheKept(KillSwitch.TransportResult r, KillSwitch.Outcome expected)
        {
            KillSwitch.Process(Ok(Doc(5)), Rel); string before = Cache();
            Assert.AreEqual(expected, KillSwitch.Process(r, Rel)); Assert.AreEqual(before, Cache(), "the last-good cache is untouched");
        }

        [Test] public void Process_AMalformedBody_KeepsTheGoodCache() => AssertGoodCacheKept(Ok("{oops"), KillSwitch.Outcome.RejectedInvalid);
        [Test] public void Process_AnEnvironmentMismatch_KeepsTheGoodCache() => AssertGoodCacheKept(Ok(Doc(9, env: "staging")), KillSwitch.Outcome.RejectedInvalid);
        [Test] public void Process_AnUnknownKey_KeepsTheGoodCache() => AssertGoodCacheKept(Ok(Doc(9, "\"battle_motion_v2\":false")), KillSwitch.Outcome.RejectedInvalid);
        [Test] public void Process_ANonRestrictiveValue_KeepsTheGoodCache() => AssertGoodCacheKept(Ok(Doc(9, "\"chat\":true")), KillSwitch.Outcome.RejectedInvalid);
        [Test] public void Process_ARollback_KeepsTheGoodCache() => AssertGoodCacheKept(Ok(Doc(4, "\"mail\":false")), KillSwitch.Outcome.RejectedOlder);
        [Test] public void Process_ASameGenerationWithDifferentBytes_KeepsTheGoodCache() => AssertGoodCacheKept(Ok(Doc(5, "\"mail\":false")), KillSwitch.Outcome.RejectedReusedGeneration);
        [Test] public void Process_TheSameBytesAgain_IsUnchanged() => AssertGoodCacheKept(Ok(Doc(5)), KillSwitch.Outcome.Unchanged);
        [Test] public void Process_A304_KeepsTheGoodCache() => AssertGoodCacheKept(new KillSwitch.TransportResult(304, null, null), KillSwitch.Outcome.NotModified);
        [Test] public void Process_ATimeoutOrConnectionError_KeepsTheGoodCache() => AssertGoodCacheKept(KillSwitch.TransportResult.Failed, KillSwitch.Outcome.TransportFailed);
        [Test] public void Process_ANon200Status_KeepsTheGoodCache() { AssertGoodCacheKept(new KillSwitch.TransportResult(404, "not found", null), KillSwitch.Outcome.TransportFailed); }
        [Test] public void Process_A500_KeepsTheGoodCache() => AssertGoodCacheKept(new KillSwitch.TransportResult(500, Doc(9), null), KillSwitch.Outcome.TransportFailed);

        [Test] public void Process_WithNoCache_AFailedFetchCreatesNothing() { Assert.AreEqual(KillSwitch.Outcome.TransportFailed, KillSwitch.Process(KillSwitch.TransportResult.Failed, Rel)); Assert.IsFalse(File.Exists(KillSwitch.CachePath)); Assert.IsNull(KillSwitch.ReadCache(Rel)); }

        // ----- reading the cache -----

        [Test] public void ReadCache_ACorruptFile_IsIgnored_AndANewValidDocumentIsStillAccepted() { File.WriteAllText(KillSwitch.CachePath, "garbage"); Assert.IsNull(KillSwitch.ReadCache(Rel)); Assert.AreEqual(KillSwitch.Outcome.Accepted, KillSwitch.Process(Ok(Doc(1)), Rel)); }
        [Test] public void ReadCache_AFileForTheOtherChannel_IsNotTrusted() { File.WriteAllText(KillSwitch.CachePath, Doc(7, env: "staging")); Assert.IsNull(KillSwitch.ReadCache(Rel)); Assert.IsNotNull(KillSwitch.ReadCache("staging")); }
        [Test] public void ReadCache_NeverExpires_AnOldPublishDateStillApplies_OfflineLaunchKeepsTheRestrictions() { File.WriteAllText(KillSwitch.CachePath, "{\"schema_version\":1,\"environment\":\"release\",\"generation\":1,\"published_at_utc\":\"2020-01-01T00:00:00Z\",\"flags\":{\"chat\":false}}"); Assert.IsNotNull(KillSwitch.ReadCache(Rel)); }

        // ----- the active overlay: applied at the next launch or a safe return, never mid-battle -----

        private static string StagingDoc(int gen, string flags) => Doc(gen, flags, env: KillSwitch.Channel);

        [Test]
        public void ActiveDocument_IsLoadedOnce_ANewlyAcceptedDocumentOnlyAppliesAfterReloadActive()
        {
            KillSwitch.Process(Ok(StagingDoc(1, "\"chat\":false")), KillSwitch.Channel);
            Assert.IsTrue(KillSwitchCore.Restricts(KillSwitch.ActiveDocument, "chat"));
            KillSwitch.Process(Ok(StagingDoc(2, "\"chat\":false,\"mail\":false")), KillSwitch.Channel);
            Assert.IsFalse(KillSwitchCore.Restricts(KillSwitch.ActiveDocument, "mail"), "an active session is never changed by a fetch");
            KillSwitch.ReloadActive();
            Assert.IsTrue(KillSwitchCore.Restricts(KillSwitch.ActiveDocument, "mail"), "the next safe return to Home applies it");
            Assert.AreEqual("remote", KillSwitch.ActiveSource, "fetched in this session");
        }

        [Test] public void ActiveDocument_WithNoCache_IsNull_TheBundledFlagsStand() { Assert.IsNull(KillSwitch.ActiveDocument); Assert.AreEqual("bundled", KillSwitch.ActiveSource); }
        [Test] public void ActiveDocument_FromAPreviousLaunchCache_ReportsTheCacheSource() { File.WriteAllText(KillSwitch.CachePath, StagingDoc(3, "\"chat\":false")); KillSwitch.OverrideDirectoryForTests(_dir); Assert.IsNotNull(KillSwitch.ActiveDocument); Assert.AreEqual("cache", KillSwitch.ActiveSource); }
        [Test] public void ApplyActive_IsANoOpInTheEditor_ALeftoverCacheNeverChangesATest() { File.WriteAllText(KillSwitch.CachePath, StagingDoc(3, "\"chat\":false")); var s = new ReleaseFlags.Snapshot { chat = true }; Assert.AreSame(s, KillSwitch.ApplyActive(s)); Assert.IsTrue(s.chat); }
        [Test] public void RemoteRestricts_IsFalseInTheEditorAndInADevelopmentBuild_SoLocalOverridesStillWorkThere() { File.WriteAllText(KillSwitch.CachePath, StagingDoc(3, "\"adaptive_enemy_hp\":false")); Assert.IsFalse(KillSwitch.RemoteRestricts("adaptive_enemy_hp")); }

        // ----- log lines -----

        [Test]
        public void FlagLogLines_OneLinePerKey_WithTheSource()
        {
            KillSwitchCore.TryParse(Doc(2, "\"chat\":false,\"beta_xp_multiplier\":1"), Rel, out var d, out _);
            var bundled = new ReleaseFlags.Snapshot { chat = true, mail = true, beta_xp_multiplier = 10 };
            var lines = KillSwitch.FlagLogLines(KillSwitchCore.Apply(bundled, d), d, "cache");
            Assert.AreEqual(15, lines.Count);
            CollectionAssert.Contains(lines, "[FLAG] chat=false source=cache"); CollectionAssert.Contains(lines, "[FLAG] mail=true source=bundled"); CollectionAssert.Contains(lines, "[FLAG] beta_xp_multiplier=1 source=cache");
            Assert.IsTrue(KillSwitch.FlagLogLines(bundled, null, "bundled").All(l => l.EndsWith("source=bundled")));
            Assert.IsTrue(KillSwitch.FlagLogLines(KillSwitchCore.Apply(bundled, d), d, "remote").Contains("[FLAG] chat=false source=remote"));
        }

        // ----- the fetch flow with a fake transport -----

        private sealed class FakeTransport : KillSwitch.ITransport
        {
            public KillSwitch.TransportResult Result; public string SeenUrl, SeenEtag; public int SeenTimeout;
            public IEnumerator Fetch(string url, string etag, int timeoutSeconds, Action<KillSwitch.TransportResult> done) { SeenUrl = url; SeenEtag = etag; SeenTimeout = timeoutSeconds; done(Result); yield break; }
        }

        /// <summary>Drives the coroutine the way Unity does: a yielded IEnumerator is a nested coroutine that runs to its end before the parent continues (CR-1988 P2124: the old plain MoveNext loop never ran the transport).</summary>
        private static KillSwitch.Outcome Run(FakeTransport t)
        {
            KillSwitch.Outcome o = KillSwitch.Outcome.TransportFailed; var stack = new System.Collections.Generic.Stack<IEnumerator>(); stack.Push(KillSwitch.FetchOnce(t, x => o = x));
            while (stack.Count > 0) { IEnumerator top = stack.Peek(); if (!top.MoveNext()) { stack.Pop(); continue; } if (top.Current is IEnumerator nested) stack.Push(nested); }
            return o;
        }

        [Test]
        public void FetchOnce_UsesTheChannelUrl_TheFourSecondTimeout_AndSendsTheCachedEtag()
        {
            var t = new FakeTransport { Result = Ok(StagingDoc(1, "\"chat\":false"), "\"e1\"") };
            Assert.AreEqual(KillSwitch.Outcome.Accepted, Run(t)); Assert.AreEqual(KillSwitchCore.UrlFor(KillSwitch.Channel), t.SeenUrl, "the transport really ran"); Assert.AreEqual(4, t.SeenTimeout); Assert.IsNull(t.SeenEtag, "nothing cached yet");
            t.Result = new KillSwitch.TransportResult(304, null, null);
            Assert.AreEqual(KillSwitch.Outcome.NotModified, Run(t)); Assert.AreEqual("\"e1\"", t.SeenEtag, "If-None-Match carries the cached ETag");
        }

        [Test] public void FetchOnce_AFailedFetch_ChangesNothing_AndCanNeverTurnAModuleOn() { var t = new FakeTransport { Result = KillSwitch.TransportResult.Failed }; Assert.AreEqual(KillSwitch.Outcome.TransportFailed, Run(t)); Assert.IsFalse(File.Exists(KillSwitch.CachePath)); }
        [Test] public void StartBackgroundFetch_IsANoOpInTheEditor_NoCoroutineNoNetwork_AndNullSafe() { KillSwitch.StartBackgroundFetch(null); Assert.IsFalse(File.Exists(KillSwitch.CachePath)); }
    }
}
