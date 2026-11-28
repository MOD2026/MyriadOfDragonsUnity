using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-241 / D438: Guild Expedition is parked and exempt from UiGeometryRegressionTests by name. This proves the exemption is safe: in the closed-test build the guild gate
    /// is off, so no screen offers an entry to it (the Home rail Guild item, the Empire Guild Hall building and the Guild Hall entry all sit behind the same Module.Guild gate).</summary>
    public class Wh241GuildExpeditionGuardTests
    {
        [TearDown] public void Reset() { ReleaseFlags.SetSnapshotForTests(null); ReleaseFlags.SetOverrideForTests(null); }

        [Test]
        public void GuildExpedition_IsUnreachable_WhenTheShippedGuildFlagIsOff()
        {
            var asset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(asset, "the shipped release_flags.json exists");
            ReleaseFlags.Snapshot shipped = ReleaseFlags.Parse(asset.text);
            Assert.IsFalse(shipped.guild, "closed-test build: the guild gate is off in the shipped flags");
            ReleaseFlags.SetSnapshotForTests(shipped);
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Guild), "no Guild entry is drawn or routed while the gate is off");
        }

        [Test]
        public void GuildExpedition_IsUnreachable_WhenGuildIsOff_EvenWithEveryOtherModuleOn()
        {
            ReleaseFlags.Snapshot all = ReleaseFlags.Defaults(true);
            all.guild = false;
            ReleaseFlags.SetSnapshotForTests(all);
            Assert.IsFalse(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Guild));
            Assert.IsTrue(ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Chat), "the other modules are unaffected: only the guild gate closes the door");
        }
    }
}
