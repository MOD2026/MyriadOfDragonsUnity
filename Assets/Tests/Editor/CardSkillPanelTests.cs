using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

// CC14 rewrite: the adapter now calls CardProgressionService (which reads SaveManager.SaveData, not an injected profile),
// so the earlier tests that built a private PlayerProfile no longer apply. Upgrade, training and win-XP rules are covered by
// CardSkillUpgradeRulesTests, CardXpSourceRulesTests and CardProgressionServiceTests; this class checks the panel seam.
public sealed class CardSkillPanelTests
{
    [TearDown] public void ResetFlags() { ReleaseFlags.SetSnapshotForTests(null); }

    [Test] public void FlagOff_UpgradeAndTrainReportDisabledAndChangeNothing()
    {
        ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { card_skills = false });
        CardSkillPanelAdapter a = new CardSkillPanelAdapter(null);
        Assert.IsTrue(a.UpgradeSkill("goblin_caster").Disabled);
        Assert.IsFalse(a.UpgradeSkill("goblin_caster").Applied);
        Assert.IsTrue(a.TrainCard("goblin_caster").Disabled);
        Assert.IsFalse(a.TrainCard("goblin_caster").Applied);
    }

    [Test] public void GetView_ForAnUnknownCard_DoesNotThrow()
    {
        ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { card_skills = true });
        Assert.DoesNotThrow(() => new CardSkillPanelAdapter(null).GetView("no_such_card"));
    }
}
