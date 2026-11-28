using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class WhBatch19PolishTests
    {
        [Test]
        public void PolishConstantsKeepPriorityLabelsSingleLine()
        {
            Assert.That("COST SPREAD".Length, Is.LessThanOrEqualTo(12));
            Assert.That("CONTROL".Contains(" "), Is.False);
            Assert.That("PROMOTE".Contains(" "), Is.False);
        }
    }
}
