using NUnit.Framework;
using MyriadOfDragons.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Tests
{
    public sealed class CardWinXpOverlayViewTests
    {
        [Test]
        public void Result_ProjectsAggregateXpAndLevels()
        {
            var rows = CardWinXpOverlayView.FromResult(new CardWinXpResult(false, true, false, CardXpResult.Applied, 40, 2, 1));
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("battleresult.card_xp", rows[0].LocalizationKey);
            Assert.AreEqual(40, rows[0].Xp);
            Assert.AreEqual("battleresult.card_level_up", rows[1].LocalizationKey);
            Assert.AreEqual(1, rows[1].N);
        }

        [Test]
        public void Entries_ProjectSkillAndCardRowsWithoutEmptyRows()
        {
            var rows = CardWinXpOverlayView.FromEntries(new[] { new CardWinXpOverlayEntry("card_a", "HexSparkDamage", 20, 1, true, true) });
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual("battleresult.skill_unlocked", rows[2].LocalizationKey);
            Assert.AreEqual("HexSparkDamage", rows[3].Skill);
        }

        [Test]
        public void NullEntries_ReturnEmptyRows()
        {
            Assert.AreEqual(0, CardWinXpOverlayView.FromEntries(null).Count);
        }
    }
}
