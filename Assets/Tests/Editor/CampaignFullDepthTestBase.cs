using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.Tests
{
    public abstract class CampaignFullDepthTestBase
    {
        [SetUp]
        public void EnableFullCampaignForTest()
        {
            // CR-1988 (P2151): the SHIPPED configuration, not the editor defaults: Config/release_flags.json through ReleaseFlags.Parse (adaptive_enemy_hp, card_skills and the rest as the beta ships them), with only the campaign cap lifted so every chapter can be launched. Restored in TearDown.
            TextAsset shipped = Resources.Load<TextAsset>("Config/release_flags");
            ReleaseFlags.Snapshot flags = shipped != null ? ReleaseFlags.Parse(shipped.text) : ReleaseFlags.Defaults(false);
            flags.max_chapter = 18;
            ReleaseFlags.SetSnapshotForTests(flags);
            FormationSessionIsolation.Reset();      // CR-1988 (P2114): the Chapter*FullDepth tests play full matches through the game path: no saved Deck-builder lineup may pre-place a squad
        }

        [TearDown]
        public void RestoreClosedTestCampaignCap() { ReleaseFlags.SetSnapshotForTests(null); FormationSessionIsolation.Reset(); }

    }
}
