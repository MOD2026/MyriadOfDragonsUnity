using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;

public sealed class ClosedTestCopyAndLanguageTests
{
    [TearDown] public void ResetFlags() { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }
    [Test] public void FirstRunLanguageUsesDeviceOnlyWhenNoSavedChoice()
    {
        Assert.AreEqual("ms", StringTable.ResolveFirstRunLanguage(null, "ms", true, true));
        Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage(null, "ms", false, false));
        Assert.AreEqual("zh-Hans", StringTable.ResolveFirstRunLanguage("", "zh-CN", false, false));
        Assert.AreEqual("fr", StringTable.ResolveFirstRunLanguage("fr", "ms", true, true));
    }

    [Test] public void ClosedTestBuildingEffectsHideFlaggedFeatures()
    {
        Assert.IsTrue(EmpireBuildingDefinition.ClosedTestEffect(EmpireBuildingKind.Gate, "world map", false, false));
        Assert.IsTrue(EmpireBuildingDefinition.ClosedTestEffect(EmpireBuildingKind.GuildHall, "guild", false, false));
        Assert.IsFalse(EmpireBuildingDefinition.ClosedTestEffect(EmpireBuildingKind.Storage, "Fully functional", false, false));
    }

    [Test] public void Phase1FunctionUsesFallbackThroughTheRealTable()
    {
        StringTable.SetLanguage("en");
        var off = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false);
        off.world_map = false; off.social_network = false;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(off);
        Assert.AreEqual("Coming in a later update", EmpireBuildingRoster.Get(EmpireBuildingKind.Gate).Phase1Function);
        Assert.AreEqual("Coming in a later update", EmpireBuildingRoster.Get(EmpireBuildingKind.GuildHall).Phase1Function);
        var socialOnly = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false);
        socialOnly.social_network = true; socialOnly.world_map = false;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(socialOnly);
        Assert.AreEqual("Coming in a later update", EmpireBuildingRoster.Get(EmpireBuildingKind.Gate).Phase1Function);
        Assert.AreEqual("Guild entry point", EmpireBuildingRoster.Get(EmpireBuildingKind.GuildHall).Phase1Function);
        var worldFlagOnly = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false);
        worldFlagOnly.world_map = true;
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(worldFlagOnly);
        Assert.AreEqual("Coming in a later update", EmpireBuildingRoster.Get(EmpireBuildingKind.Gate).Phase1Function);
        Assert.AreEqual("Coming in a later update", EmpireBuildingRoster.Get(EmpireBuildingKind.GuildHall).Phase1Function);
        var on = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true);
        MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(on);
        Assert.AreEqual("Supports world-map defence and protected loot", EmpireBuildingRoster.Get(EmpireBuildingKind.Gate).Phase1Function);
    }
}
