using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class LegendarySkillDamageTests
    {
        [Test]
        public void DisplayedDamage_EqualsAppliedDamage()
        {
            Assert.AreEqual(7, LegendarySkillDamage.DisplayedDamage(7));
        }
    }
}
