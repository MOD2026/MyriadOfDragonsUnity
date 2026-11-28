using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2377: Memory Expedition and Vein Relay use local CLOSED TEST DATA routes in the closed sandbox. A review build can show either with the preview flag. The Activities hub follows the two flags, and no click path reaches an explicitly disabled screen.
    /// Also MT-58: a successful or replayed call never shows the generic failure line. Compile-checked only; NOT RUN.</summary>
    public class BetaMiniGameScopeTests
    {
        private GameObject _host;

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetSnapshotForTests(null);
            ReleaseFlags.SetOverrideForTests(null);
            ReviewBuild.SetOverrideForTests(null);
            if (_host != null) Object.DestroyImmediate(_host);
        }

        private static ReleaseFlags.Snapshot Shipped()
        {
            var asset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            return ReleaseFlags.Parse(asset.text);
        }

        /// <summary>The shipped flags with both mini-games switched off, the case most tests here exercise.</summary>
        private static ReleaseFlags.Snapshot FlagsOff()
        {
            ReleaseFlags.Snapshot s = Shipped();
            s.memory_expedition = false;
            s.vein_relay = false;
            return s;
        }

        [Test]
        public void TheShippedFlags_HaveMemoryExpeditionOn_AndVeinRelayOn_WithComments()
        {
            ReleaseFlags.Snapshot s = Shipped();
            Assert.IsTrue(s.memory_expedition, "Memory Expedition is the local closed-test sandbox game");
            // P2377: the closed-test sandbox has a local session and idempotent receipt claim route.
            Assert.IsTrue(s.vein_relay, "the closed-test sandbox ships Vein Relay ON locally");
            Assert.IsFalse(s.preview);
            string text = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text;
            StringAssert.Contains("\"_memory_expedition\"", text);
            StringAssert.Contains("\"_vein_relay\"", text);
            StringAssert.Contains("\"_preview\"", text);
        }

        [Test]
        public void TheShippedVeinRelayFlag_DecidesItsTile()
        {
            ReleaseFlags.Snapshot shipped = Shipped();
            ReleaseFlags.SetSnapshotForTests(shipped);
            Assert.AreEqual(shipped.vein_relay, ReleaseFlags.VeinRelayVisible, "the tile follows the shipped flag (a review build also needs the preview flag)");
            Assert.IsTrue(ReleaseFlags.MemoryExpeditionVisible);
        }

        [Test]
        public void WithTheFlagsOff_NeitherIsVisible_EvenInAReviewBuildWithoutPreview()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOff());
            Assert.IsFalse(ReleaseFlags.MemoryExpeditionVisible);
            Assert.IsFalse(ReleaseFlags.VeinRelayVisible);
            ReviewBuild.SetOverrideForTests(true);
            Assert.IsFalse(ReleaseFlags.MemoryExpeditionVisible, "the explicit off snapshot hides Memory Expedition");
            Assert.IsFalse(ReleaseFlags.VeinRelayVisible);
        }

        [Test]
        public void PreviewShowsThem_OnlyInAReviewBuild()
        {
            ReleaseFlags.Snapshot s = FlagsOff();
            s.preview = true;
            ReleaseFlags.SetSnapshotForTests(s);
            ReviewBuild.SetOverrideForTests(false);
            Assert.IsFalse(ReleaseFlags.MemoryExpeditionVisible, "a store build ignores preview");
            ReviewBuild.SetOverrideForTests(true);
            Assert.IsTrue(ReleaseFlags.MemoryExpeditionVisible);
            Assert.IsTrue(ReleaseFlags.VeinRelayVisible);
        }

        [Test]
        public void TheEnabledFlag_ShowsThem_AndTheEditorDefaultsKeepThemSoOlderTestsStillOpenThem()
        {
            ReleaseFlags.Snapshot s = FlagsOff();
            s.memory_expedition = true;
            ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsTrue(ReleaseFlags.MemoryExpeditionVisible);
            Assert.IsFalse(ReleaseFlags.VeinRelayVisible, "each flag decides its own tile: turning one on does not turn the other on");
            Assert.IsTrue(ReleaseFlags.Defaults(true).memory_expedition && ReleaseFlags.Defaults(true).vein_relay);
        }

        [Test]
        public void TheActivitiesHub_ListsExactlyTheBetaTiles_WithTheFlagsOff()
        {
            ReleaseFlags.Snapshot flags = FlagsOff();
            ReleaseFlags.SetSnapshotForTests(flags);
            _host = new GameObject("HubHost");
            var home = _host.AddComponent<HomePagePresenter>();
            string[] labels = home.ActivitiesHubLabelsForTests();
            string memory = StringTable.T("homepagepresenter.memory_expedition", "MEMORY EXPEDITION");
            string vein = StringTable.T("homepagepresenter.vein_relay", "VEIN RELAY");
            CollectionAssert.DoesNotContain(labels, memory);
            CollectionAssert.DoesNotContain(labels, vein);
            CollectionAssert.Contains(labels, StringTable.T("homepagepresenter.command_circuit", "COMMAND CIRCUIT"));
            // MT-198: Missions & Cargo is one list behind the social/network master switch (HomePagePresenter.BuildActivitiesHubItems), which is OFF in the closed test, so the tile follows that flag
            string missions = StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO");
            if (ReleaseFlags.SocialAndNetworkEnabled) CollectionAssert.Contains(labels, missions); else CollectionAssert.DoesNotContain(labels, missions);
            // P2600: Cargo is a listed beta tile of its own, shown exactly when the Missions tile is (same gate)
            string cargo = StringTable.T("vanguard.cargo", "CARGO");
            Assert.AreEqual(System.Array.IndexOf(labels, missions) >= 0, System.Array.IndexOf(labels, cargo) >= 0, "the CARGO tile follows the Missions tile");
            flags.memory_expedition = true;
            flags.vein_relay = true;
            ReleaseFlags.SetSnapshotForTests(flags);
            string[] on = home.ActivitiesHubLabelsForTests();
            Assert.AreEqual(labels.Length + 1, on.Length, "turning the flags on brings the Vein Relay tile back; Memory Expedition has no hub tile in the beta (owner decision B)");
            CollectionAssert.Contains(on, vein);
            CollectionAssert.DoesNotContain(on, memory);
        }

        [Test]
        public void NoClickPath_ReachesAHiddenScreen()
        {
            ReleaseFlags.SetSnapshotForTests(FlagsOff());
            _host = new GameObject("RouteHost");
            bool backCalled = false;
            Cc10FrontierPresenter shell = FrontierSectionLauncher.OpenVeinRelay(_host, () => backCalled = true);
            Assert.IsNull(shell, "the Frontier section launcher refuses Vein Relay");
            Assert.IsTrue(backCalled, "Back is called so the caller is never stranded");
            Assert.IsNull(_host.GetComponent<Cc10FrontierPresenter>());
            var home = _host.AddComponent<HomePagePresenter>();
            home.OpenMemoryExpeditionForTests();
            Assert.IsNull(_host.GetComponent<MemoryExpeditionPresenter>(), "the explicit off snapshot hides Memory Expedition");
        }

        [Test]
        public void AStatusLine_NamesAFailureOnly()
        {
            Assert.AreEqual(string.Empty, Cc10FrontierPresenter.FailureLine(Cc10Outcome.Applied, Cc10Copy.Generic));
            Assert.AreEqual(string.Empty, Cc10FrontierPresenter.FailureLine(Cc10Outcome.Replayed, Cc10Copy.Generic), "the server already had it: nothing failed");
            Assert.AreEqual(string.Empty, Cc10FrontierPresenter.FailureLine(Cc10Outcome.InFlight, Cc10Copy.Generic));
            Assert.AreEqual(Cc10Copy.Generic, Cc10FrontierPresenter.FailureLine(Cc10Outcome.Failed, Cc10Copy.Generic));
            Assert.AreEqual(string.Empty, Cc10FrontierPresenter.FailureLine(Cc10Outcome.Rejected, null));
        }
    }
}
