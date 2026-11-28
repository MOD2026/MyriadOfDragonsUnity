using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class SkillOverlayPresenterTests
    {
        [Test]
        public void SkillActivationSelectsOverlayAndRingWithoutUnityObjects()
        {
            SkillOverlayPresenter.Config config = new SkillOverlayPresenter.Config
            {
                skills = new[] { new SkillOverlayPresenter.SkillEntry { key = "AshRebirth", overlay = "overlay", ring = "ring" }, },
                lastStandFrame = "last", reinforcementBadge = "badge", ashPips = "pips"
            };
            SkillOverlayDecision view = SkillOverlayPresenter.Decide(config, new SkillActivationEvent { Archetype = "AshRebirth", LastStand = true, ReinforcementReady = true, AshPips = 2 });
            Assert.AreEqual("overlay", view.OverlayPath); Assert.AreEqual("ring", view.RingPath); Assert.IsTrue(view.ShowLastStandFrame); Assert.IsTrue(view.ShowReinforcementBadge); Assert.AreEqual(2, view.AshPipCount);
        }

        [Test]
        public void UnknownSkillFailsClosedAndPipsDoNotGoNegative()
        {
            SkillOverlayDecision view = SkillOverlayPresenter.Decide(new SkillOverlayPresenter.Config { skills = new SkillOverlayPresenter.SkillEntry[0] }, new SkillActivationEvent { Archetype = "unknown", AshPips = -1 });
            Assert.IsEmpty(view.OverlayPath); Assert.IsEmpty(view.RingPath); Assert.AreEqual(0, view.AshPipCount); Assert.IsFalse(view.ShowLastStandFrame); Assert.IsFalse(view.ShowReinforcementBadge);
        }
    }
}
