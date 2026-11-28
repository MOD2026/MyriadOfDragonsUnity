using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1707: FigureModelId.Resolve prefers "&lt;cardId&gt;_v3" for any card. Pure function tests. Written, NOT run.</summary>
    public class FigureModelV3Tests
    {
        private static System.Func<string, bool> Has(params string[] ids) => id => System.Array.IndexOf(ids, id) >= 0;

        [Test] public void V3_IsPreferredOverPremiumAndBase_ForAnyCard() => Assert.AreEqual("owl_keeper_v3", FigureModelId.Resolve("owl_keeper", 3, Has("owl_keeper", "owl_keeper_premium", "owl_keeper_v3")));
        [Test] public void V3_IsUsedAtEveryEvolutionStep() { foreach (int step in new[] { 0, 1, 2, 3, 5 }) Assert.AreEqual("ladyinlake_v3", FigureModelId.Resolve("ladyinlake", step, Has("ladyinlake_v3")), "step " + step); }
        [Test] public void V3_DragonRiderAndIronDragon_StillResolveToTheirV3() { Assert.AreEqual("dragon_rider_v3", FigureModelId.Resolve("dragon_rider", 0, Has("dragon_rider", "dragon_rider_v3"))); Assert.AreEqual("iron_dragon_v3", FigureModelId.Resolve("iron_dragon", 0, Has("iron_dragon", "iron_dragon_v3"))); }
        [Test] public void MissingV3_FallsBackToPremiumThenBase() { Assert.AreEqual("cleric_premium", FigureModelId.Resolve("cleric", 3, Has("cleric", "cleric_premium"))); Assert.AreEqual("cleric", FigureModelId.Resolve("cleric", 3, Has("cleric"))); Assert.AreEqual("cleric", FigureModelId.Resolve("cleric", 0, Has("cleric", "cleric_premium"))); Assert.IsNull(FigureModelId.Resolve("cleric", 0, Has())); }
        [Test] public void V3_OfAnotherCard_IsNotUsed() => Assert.AreEqual("cleric", FigureModelId.Resolve("cleric", 0, Has("cleric", "owl_keeper_v3")));
        [Test] public void NullAndEmptyInputs_ResolveToNull() { Assert.IsNull(FigureModelId.Resolve(null, 0, Has("x_v3"))); Assert.IsNull(FigureModelId.Resolve("", 0, Has("_v3"))); Assert.IsNull(FigureModelId.Resolve("cleric", 0, null)); }
    }
}
