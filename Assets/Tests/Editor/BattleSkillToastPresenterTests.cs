using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class BattleSkillToastPresenterTests
    {
        [Test]
        public void Build_UsesArchetypeKeyAndValues()
        {
            string result = BattleSkillToastPresenter.Build("HexSparkDamage", 3, 2, (key, fallback) => key + " {value} {uses}");
            Assert.AreEqual("battle.skill.hex_spark_damage.toast 3 2", result);
        }

        [Test]
        public void Build_UnknownUsesAddsRemainingCount()
        {
            string result = BattleSkillToastPresenter.Build("AshRebirth", 1, 4, (key, fallback) => fallback);
            StringAssert.Contains("Uses remaining: 4", result);
        }
    }
}
