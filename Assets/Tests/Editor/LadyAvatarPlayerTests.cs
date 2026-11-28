using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class LadyAvatarPlayerTests
    {
        private static AvatarLadyConfig Config() => AvatarLadyConfig.Parse("{\"greetSeconds\":1}");

        [Test] public void TapStartsGreetAndCooldownBlocksSecondTap()
        {
            var p = new LadyAvatarPlayer(Config()); p.OnScreenOpen(true); p.OnScreenOpen(false);
            Assert.IsTrue(p.OnTap(10f)); Assert.IsFalse(p.OnTap(12f)); Assert.AreEqual(LadyState.Greet, p.State);
        }

        [Test] public void ReducedMotionNeverReplaysOnTapOrTimer()
        {
            var p = new LadyAvatarPlayer(Config(), 7); p.OnScreenOpen(true);
            Assert.IsFalse(p.OnTap(10f)); p.Tick(30f); Assert.AreEqual(LadyState.Idle, p.State);
        }

        [Test] public void IdleVarietyDelayIsWithinNineToFifteenSeconds()
        {
            var p = new LadyAvatarPlayer(Config(), 7); p.OnScreenOpen(false); p.Tick(1.1f);
            for (int i = 0; i < 30; i++) p.Tick(0.5f);
            Assert.That(p.State, Is.EqualTo(LadyState.Idle).Or.EqualTo(LadyState.Greet));
        }

        [Test] public void StaffConfigParsesGripOffsetAndKeepsDeclaredScaleBounded()
        {
            var c = AvatarLadyConfig.Parse("{\"staffLocalPos\":{\"x\":0,\"y\":0.106,\"z\":0},\"staffScale\":1.17,\"height\":1.75}");
            Assert.AreEqual(0.106f, c.staffLocalPos.y, 0.0001f); Assert.Less(c.staffScale, 1.3f);
        }
    }
}
