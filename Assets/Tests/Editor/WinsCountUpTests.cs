using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-374: the result screen's wins count rises with the bar over 1.5 s.</summary>
    public class WinsCountUpTests
    {
        [Test]
        public void TheCount_StartsAtTheOldValue_RisesMonotonically_AndEndsAtTheNew()
        {
            Assert.AreEqual(1.5f, WinsCountUp.Seconds, 0.0001f);
            Assert.AreEqual(2, WinsCountUp.ValueAt(2, 5, 0f));
            int last = 2;
            for (float t = 0f; t <= 1.0001f; t += 0.05f) { int v = WinsCountUp.ValueAt(2, 5, t); Assert.GreaterOrEqual(v, last); Assert.LessOrEqual(v, 5); last = v; }
            Assert.AreEqual(5, WinsCountUp.ValueAt(2, 5, 1f));
            Assert.AreEqual(5, WinsCountUp.ValueAt(2, 5, 3f), "past the end stays at the final value");
        }

        [Test]
        public void TheLevelUpPopup_CarriesTheCelebration_FromTheExistingRewardFxSheets()
        {
            var parent = new UnityEngine.GameObject("LevelUpHost", typeof(UnityEngine.RectTransform));
            try
            {
                UnityEngine.GameObject popup = LevelProgress.ShowLevelUp(parent.transform, 5, null);
                Assert.IsNotNull(popup, "the popup is built");
                bool sheetsExist = UnityEngine.Resources.Load<UnityEngine.Texture2D>(RewardFxPlan.RingBlue) != null;
                if (sheetsExist) Assert.IsNotNull(popup.transform.Find("RewardFxPlayer"), "the burst / ring layers play over the level ring");
                Assert.IsNotNull(popup.transform.Find("ContinueButton"), "and the way on is still there");
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }
    }
}
