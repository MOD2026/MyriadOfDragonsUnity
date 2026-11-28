using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.Realm;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-31 job 3: the release flags are read through ReleaseFlags; a review build defaults all ON, a real build all OFF; a real build with every gate false is a coherent offline game (every gateway answers a neutral failure, nothing throws, nothing is granted).
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ReleaseFlagsTests
    {
        [TearDown] public void Reset() { ReleaseFlags.SetOverrideForTests(null); }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void TheDefaults_AreAllOnForAReviewBuild_AndAllOffForARealBuild()
        {
            ReleaseFlags.Snapshot review = ReleaseFlags.Defaults(true), real = ReleaseFlags.Defaults(false);
            foreach (ReleaseFlags.Module m in System.Enum.GetValues(typeof(ReleaseFlags.Module))) { Assert.IsTrue(review.Gate(m), m.ToString()); Assert.IsFalse(real.Gate(m), m.ToString()); }
            Assert.IsTrue(review.social_network && review.store_iap);
            Assert.IsFalse(real.social_network || real.store_iap);
        }

        [Test]
        public void TheJson_IsParsed_AMissingFileIsAllOff_AndAModuleNeedsTheMasterSwitch()
        {
            Assert.IsFalse(ReleaseFlags.Parse(null).Gate(ReleaseFlags.Module.Realm));
            Assert.IsFalse(ReleaseFlags.Parse("not json").social_network);
            var s = ReleaseFlags.Parse("{\"social_network\":true,\"realm\":true}");
            Assert.IsTrue(s.Gate(ReleaseFlags.Module.Realm));
            Assert.IsFalse(s.Gate(ReleaseFlags.Module.Wallet), "an absent key is false");
            Assert.IsFalse(ReleaseFlags.Parse("{\"realm\":true}").Gate(ReleaseFlags.Module.Realm), "no master switch, no module");
        }

        [Test]
        public void TheShippedJson_HasBetaDefaults_EveryGateCommented_AndTheKillSwitchesWork()
        {
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset, "Assets/Resources/Config/release_flags.json exists");
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(asset.text);
            // CR-1825: the shipped state is the closed-test SANDBOX (WH-311 f31ae14c3): the sandbox switch is on and the local-gateway modules are on; IAP, Wallet, Account and Telemetry stay off
            Assert.IsTrue(s.closed_test_sandbox, "WH-311: the closed-test sandbox is on in the shipped JSON");
            Assert.IsTrue(s.social_network, "the master switch is on");
            Assert.IsTrue(s.realm && s.mail && s.guild && s.chat && s.friends && s.safety && s.daily_login && s.world_map, "the sandbox modules (local gateways) are on");
            Assert.IsTrue(s.adaptive_enemy_hp && s.battle_last_stand_visual && s.research_sandbox && s.card_skills && s.building_ladders_v2 && s.guild_research_sandbox, "D4 shipped feature flags are on");
            Assert.AreEqual(1, s.beta_xp_multiplier, "beta XP multiplier stays at its shipped default");
            Assert.IsFalse(s.sandbox_emergency_off, "the sandbox emergency kill switch stays off");
            Assert.IsFalse(s.wallet || s.store_iap || s.account || s.telemetry, "IAP, Wallet, Account and Telemetry stay OFF in the closed test");
            foreach (string key in new[] { "realm", "wallet", "store_iap", "account", "mail", "guild", "chat", "friends", "safety", "daily_login", "world_map", "telemetry" })
                StringAssert.Contains("\"_" + key + "\"", asset.text, key + " has its one-line comment");
            foreach (ReleaseFlags.Module m in System.Enum.GetValues(typeof(ReleaseFlags.Module)))
            {
                var off = ReleaseFlags.Parse(asset.text); off.social_network = false; off.closed_test_sandbox = false;
                Assert.IsFalse(off.Gate(m), m + ": the master switch with the sandbox switch off turns every module off");
            }
            var emergency = ReleaseFlags.Parse(asset.text); emergency.sandbox_emergency_off = true;
            Assert.IsFalse(emergency.Gate(ReleaseFlags.Module.Guild), "emergency off wins");
            var masterOff = ReleaseFlags.Parse(asset.text); masterOff.social_network = false;
            Assert.IsFalse(masterOff.Gate(ReleaseFlags.Module.Guild), "master off wins");
            var sandboxOff = ReleaseFlags.Parse(asset.text); sandboxOff.closed_test_sandbox = false;
            Assert.IsTrue(sandboxOff.Gate(ReleaseFlags.Module.Guild), "live module remains enabled");
            var moduleOff = ReleaseFlags.Parse(asset.text); moduleOff.guild = false;
            Assert.IsFalse(moduleOff.Gate(ReleaseFlags.Module.Guild), "module flag remains a kill switch");
            var noSandbox = ReleaseFlags.Parse(asset.text); noSandbox.closed_test_sandbox = false;      // without the sandbox switch every module follows its own flag
            Assert.IsTrue(noSandbox.Gate(ReleaseFlags.Module.Guild)); Assert.IsFalse(noSandbox.Gate(ReleaseFlags.Module.Wallet));
        }

        [Test]
        public void ARealBuildWithEveryGateOff_IsACoherentOfflineGame()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(false));
            Assert.IsFalse(ReleaseFlags.SocialAndNetworkEnabled);
            Assert.IsFalse(ReleaseFlags.StoreIapAvailable);
            Assert.AreEqual(RealmCode.Unavailable, Run(RealmCloudCode.CallAsync("MailClaim", new System.Collections.Generic.Dictionary<string, object>())).Code);
            Assert.IsNull(Run(new UnityGuildGateway().GetMyGuildAsync()), "no guild read");
            Assert.AreEqual(GrantOutcome.Offline, Run(GrantFlow.ClaimHotspotAsync(new UnityGrantGateway(), new MyriadOfDragons.Save.PlayerProfile(), "c", new MemoryDonationReceiptStore())).outcome);
            Assert.IsNull(Run(new UnityGrantGateway().ListUnackedAsync()), "no recovery list, no exception");
            Assert.AreEqual(WalletStatus.Unavailable, Run(new UnityWalletGateway().FetchAsync()).Status);
        }

        [Test]
        public void AModuleCanBeDark_WhileTheOthersAreOn()
        {
            var s = ReleaseFlags.Defaults(true); s.wallet = false;
            ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsTrue(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Realm));
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Wallet));
            Assert.IsFalse(ReleaseFlags.StoreIapAvailable, "no Wallet gate, no real purchases");
        }
    }
}
