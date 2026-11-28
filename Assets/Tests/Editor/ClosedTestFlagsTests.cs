using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-424 / CR-427: with the shipped closed-test flags (every network module off), the network features have no entry point.</summary>
    public class ClosedTestFlagsTests
    {
        static ReleaseFlags.Snapshot Shipped()
        {
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset);
            return ReleaseFlags.Parse(asset.text);
        }

        [TearDown]
        public void TearDown() { ReleaseFlags.SetOverrideForTests(null); }

        [Test]
        public void TheShippedFlags_TurnEveryNetworkModuleOff()
        {
            ReleaseFlags.SetSnapshotForTests(Shipped());
            foreach (ReleaseFlags.Module m in System.Enum.GetValues(typeof(ReleaseFlags.Module)))
                Assert.IsFalse(ReleaseFlags.ModuleEnabled(m), m + " has no entry point in the closed test");
            Assert.IsFalse(ReleaseFlags.SocialAndNetworkEnabled);
            Assert.IsFalse(ReleaseFlags.StoreIapAvailable);
        }

        [Test]
        public void GuildOff_TheGuildGateIsClosed_EvenWithTheMasterOn()
        {
            var s = ReleaseFlags.Defaults(true); s.guild = false;
            ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Guild));
            Assert.IsTrue(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Mail));
        }

        [Test]
        public void CloudSave_HasNoRow_WhenTheAccountModuleIsOff()
        {
            ReleaseFlags.SetSnapshotForTests(Shipped());
            Assert.IsFalse(CloudSaveServices.Available);
        }
    }
}
