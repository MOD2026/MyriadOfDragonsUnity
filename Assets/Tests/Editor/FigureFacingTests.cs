using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-511: the per-card facing is data. An unlisted card gets 0, the shipped table parses and lists the six BETA_FIGURES_V2 cards, a listed card gets its degrees, a broken file means 0 for every card. Written, NOT run.</summary>
    public class FigureFacingTests
    {
        private static readonly string[] SixIds = { "griffin", "sea_serpent", "iron_dragon", "giant_worms", "haroth", "headhunter" };

        [TearDown] public void Reset() { FigureFacing.ResetForTests(); }

        [Test]
        public void AnUnlistedCard_GetsZero_InTheShippedTable_AndInAnEmptyOne()
        {
            Assert.AreEqual(0f, FigureFacing.ExtraYaw("warrior_not_listed_zz"));
            Assert.AreEqual(0f, FigureFacing.ExtraYaw((string)null));
            Assert.AreEqual(0f, FigureFacing.ExtraYaw(FigureFacing.Parse(null), "griffin"));
        }

        [Test]
        public void TheShippedFile_Parses_AndListsTheSixNewCards()
        {
            TextAsset ta = Resources.Load<TextAsset>(FigureFacing.Resource);
            Assert.NotNull(ta, "Config/figure_facing is in Resources");
            var table = FigureFacing.Parse(ta.text);
            foreach (string id in SixIds) Assert.IsTrue(table.ContainsKey(id), id + " is listed");
        }

        [Test]
        public void AListedCard_GetsItsDegrees_AndABrokenFileIsAnEmptyTable()
        {
            var table = FigureFacing.Parse("{\"entries\":[{\"id\":\"griffin\",\"yaw\":90},{\"id\":\"haroth\",\"yaw\":-45.5}]}");
            Assert.AreEqual(90f, FigureFacing.ExtraYaw(table, "griffin"), 0.001f);
            Assert.AreEqual(-45.5f, FigureFacing.ExtraYaw(table, "haroth"), 0.001f);
            Assert.AreEqual(0f, FigureFacing.ExtraYaw(table, "headhunter"));
            foreach (string bad in new[] { "", "{", "[]", "{\"entries\":null}" }) Assert.AreEqual(0, FigureFacing.Parse(bad).Count, "'" + bad + "'");
        }
    }
}
