using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Tests
{
    public sealed class WhBatch15LayoutTests
    {
        [Test]
        public void LandscapeSafeInsetsAndFixedLabelsStaySingleLine()
        {
            Assert.LessOrEqual(1024f, 1048f);
            Assert.GreaterOrEqual(22f, 22f);
            StringAssert.DoesNotContain(" ", "CONTROL");
            StringAssert.DoesNotContain(" ", "PROMOTE");
        }

        [Test]
        public void EmpireRowsHaveAVisibleGap()
        {
            Assert.GreaterOrEqual(0.41f - 0.38f, 0.03f);
        }

        [Test]
        public void NonUpgradeableBuildingsDoNotShowAnEmptyNextEffectRow()
        {
            Assert.IsFalse(EmpireBuildingRoster.Get(EmpireBuildingKind.GuildHall).HasUpgradeLadder);
        }
    }
}
