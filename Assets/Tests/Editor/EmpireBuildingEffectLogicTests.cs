using System;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

public sealed class EmpireBuildingEffectLogicTests
{
    [Test] public void QuarryClaimVisibilityRequiresFlagAndQuarry()
    {
        Assert.IsFalse(EmpireBuildingEffectLogic.IsQuarryClaimVisible(EmpireBuildingKind.Quarry, false));
        Assert.IsFalse(EmpireBuildingEffectLogic.IsQuarryClaimVisible(EmpireBuildingKind.Storage, true));
        Assert.IsTrue(EmpireBuildingEffectLogic.IsQuarryClaimEnabled(EmpireBuildingKind.Quarry, true, false));
        Assert.IsFalse(EmpireBuildingEffectLogic.IsQuarryClaimEnabled(EmpireBuildingKind.Quarry, true, true));
    }

    [Test] public void StorageEffectUsesLevelCapAndBalance()
    {
        ReleaseFlags.SetBuildingLaddersV2ForTests(true); BuildingEffects.ResetForTests();
        PlayerProfile p = new PlayerProfile { constructionMaterials = 1234, storageLevel = 5 };
        string line = EmpireBuildingEffectLogic.CurrentEffect(EmpireBuildingKind.Storage, p);
        Assert.IsTrue(line.Contains(EmpireBuildingEffectLogic.Num(1234))); Assert.IsTrue(line.Contains(EmpireBuildingEffectLogic.Num(BuildingEffects.StorageMaterialsCap(5))));
        ReleaseFlags.SetBuildingLaddersV2ForTests(null); BuildingEffects.ResetForTests();
    }
}
