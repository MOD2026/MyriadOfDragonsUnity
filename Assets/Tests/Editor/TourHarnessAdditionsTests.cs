using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2304): the tour-only additions. The -force-tier parse, the new -mod-tour-only names, and the rule for the reinforcement-window frame. Plain logic: no Unity run is needed for the parse.
    /// </summary>
    public sealed class TourHarnessAdditionsTests
    {
        [Test]
        public void ForceTier_ParsesTheThreeTiers_AndTheLegacySpellings()
        {
            Assert.AreEqual("lite", DeviceTiers.ParseForceTierArg(new[] { "game.exe", "-force-tier", "lite" }));
            Assert.AreEqual("mid", DeviceTiers.ParseForceTierArg(new[] { "-force-tier", "mid" }));
            Assert.AreEqual("high", DeviceTiers.ParseForceTierArg(new[] { "-mod-tour", "dir", "-force-tier", "HIGH" }), "the value is case-insensitive and may follow other options");
            Assert.AreEqual("medium", DeviceTiers.ParseForceTierArg(new[] { "-FORCE-TIER", " Medium " }), "the option name is case-insensitive and the value is trimmed");
            Assert.AreEqual("low", DeviceTiers.ParseForceTierArg(new[] { "-force-tier", "low" }));
        }

        [Test]
        public void ForceTier_IgnoresAbsentMissingAndUnknownValues()
        {
            Assert.IsNull(DeviceTiers.ParseForceTierArg(null));
            Assert.IsNull(DeviceTiers.ParseForceTierArg(new string[0]));
            Assert.IsNull(DeviceTiers.ParseForceTierArg(new[] { "-mod-tour", "dir" }), "no option");
            Assert.IsNull(DeviceTiers.ParseForceTierArg(new[] { "-force-tier" }), "no value after it");
            Assert.IsNull(DeviceTiers.ParseForceTierArg(new[] { "-force-tier", "ultra" }), "an unknown tier name changes nothing");
            Assert.IsNull(DeviceTiers.ParseForceTierArg(new[] { "-force-tier", "" }));
        }

        [Test]
        public void TheNewTargets_AreKnownToModTourOnly_AndTheStagePopupIsAScreenTarget()
        {
            Assert.Contains(ModTour.StagePopupTarget, ModTour.Targets, "the stage popup is visited in the tour");
            Assert.Less(System.Array.IndexOf(ModTour.Targets, "WorldMap"), System.Array.IndexOf(ModTour.Targets, ModTour.StagePopupTarget), "after the campaign map it opens from");
            foreach (string accepted in new[] { "StagePopup", "stagepopup", "BattleReinforce", "Battle", "CircuitBattle", "Home", "Cards" }) Assert.IsTrue(ModTour.IsKnownTarget(accepted), accepted);
            Assert.IsFalse(ModTour.IsKnownTarget("StagePopUpp")); Assert.IsFalse(ModTour.IsKnownTarget(""));
            var onlySet = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "StagePopup", "Typo", "BattleReinforce" };
            CollectionAssert.AreEqual(new[] { "Typo" }, ModTour.UnknownTargets(onlySet));
            Assert.AreEqual(0, ModTour.UnknownTargets(null).Count);
        }

        [Test]
        public void TheOnlyOption_CarriesTheNewNames_ThroughTheRealParse()
        {
            bool parsed = ModTour.TryParse(new[] { "-mod-tour", "out", "-mod-tour-only", "StagePopup, BattleReinforce", "-mod-tour-hold", "2" }, out string parsedDir, out float parsedHold, out HashSet<string> parsedOnly);
            Assert.IsTrue(parsed); Assert.AreEqual("out", parsedDir); Assert.AreEqual(2f, parsedHold, 1e-4f);
            Assert.IsTrue(parsedOnly.Contains("StagePopup")); Assert.IsTrue(parsedOnly.Contains("BattleReinforce"), "names are trimmed");
        }

        [Test]
        public void TheReinforceFrame_IsTakenOnceAtClash4Or8_WhenTheWindowIsOpen()
        {
            Assert.IsTrue(ModTour.WantReinforceShot(false, true, 4)); Assert.IsTrue(ModTour.WantReinforceShot(false, true, 8));
            Assert.IsFalse(ModTour.WantReinforceShot(false, false, 4), "window closed");
            Assert.IsFalse(ModTour.WantReinforceShot(false, true, 5), "not a window clash");
            Assert.IsFalse(ModTour.WantReinforceShot(true, true, 4), "already taken");
            Assert.AreEqual("98g_Battle_ReinforceOpen_Clash4", ModTour.ReinforceShotStem(4)); Assert.AreEqual("98g_Battle_ReinforceOpen_Clash8", ModTour.ReinforceShotStem(8));
            Assert.AreEqual("98g_Battle_ReinforceOpen_Clash0", ModTour.ReinforceShotStem(-3), "a negative clash is clamped");
        }
    }
}
