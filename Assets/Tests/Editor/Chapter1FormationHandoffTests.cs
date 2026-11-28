using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public class Chapter1FormationHandoffTests
    {
        [Test]
        public void FormationHandoff_UsesOneExactEightSecondOptionalClipReference()
        {
            Assert.AreEqual(8f, GameBootstrap.FormationHandoffDurationSeconds);
            Assert.AreEqual("Cinematics/Chapter1/Opening/Chapter1FormationHandoff",
                GameBootstrap.FormationHandoffVideoResourcePath);
        }

        [Test]
        public void FormationHandoff_SkipCompletesTheSameSequenceImmediately()
        {
            var sequence = new CinematicSequence(CinematicKind.Opening,
                GameBootstrap.FormationHandoffDurationSeconds);
            sequence.Skip();

            Assert.IsTrue(sequence.IsComplete);
            Assert.IsTrue(sequence.IsSkipped);
            sequence.Advance(8f);
            Assert.AreEqual(8f, sequence.DurationSeconds);
        }
    }
}
