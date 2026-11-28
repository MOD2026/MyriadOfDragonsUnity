using NUnit.Framework;
using MyriadOfDragons.UI;

public sealed class RewardEffectLogicTests
{
    [Test] public void RarityBandsAreOrdered() { Assert.AreEqual(RewardRevealEffect.RarityRing, RewardEffectLogic.EffectForRarity(2)); Assert.AreEqual(RewardRevealEffect.FullCelebration, RewardEffectLogic.EffectForRarity(7)); }
    [Test] public void CountUpEndsAtAuthoritativeValue() { Assert.AreEqual(20f, RewardEffectLogic.CountUp(10, 20, 0.5f), 0.001f); }
    [Test] public void FlyingSpritesStayWithinBudget() { Assert.AreEqual(10, RewardEffectLogic.FlyingSpriteCount(100)); }
}
