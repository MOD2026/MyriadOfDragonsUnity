using System;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-492: every building kind that has a baked model resolves to one, at any level; a kind or tier that is not baked falls back (nearest baked tier, or null = the existing billboard). Relationships only. Written, NOT run.</summary>
    public class HomeModelCatalogTests
    {
        private static readonly int[] Levels = { 1, 5, 10, 15, 20, 30, 40 };
        private static Func<string, bool> Baked => n => BakedHomeModels.BakedNames.Contains(n);

        [Test]
        public void EveryTieredOrCastleKindWithABakedModel_ResolvesToABakedName_AtEveryLevel()
        {
            foreach (string kind in HomeModelCatalog.TieredKinds.Concat(new[] { "Castle" }))
            {
                bool any = BakedHomeModels.BakedNames.Any(n => n.StartsWith(kind + "_"));
                foreach (int lv in Levels)
                {
                    string got = HomeModelCatalog.BakedNameFor(kind, lv, Baked);
                    if (any) { Assert.NotNull(got, kind + " L" + lv); Assert.IsTrue(BakedHomeModels.BakedNames.Contains(got), kind + " L" + lv + " -> " + got); Assert.IsTrue(got.StartsWith(kind + "_")); }
                    else Assert.IsNull(got, kind);
                }
            }
        }

        [Test]
        public void NewBuildings_AndTheNewCastleAndBarracksTiers_AreInTheBakedSet()
        {
            foreach (string kind in HomeModelCatalog.ExtraKinds) Assert.NotNull(HomeModelCatalog.BakedNameFor(kind, 1, Baked), kind);
            foreach (string n in new[] { "Castle_S4", "Barracks_T3" }) Assert.Contains(n, BakedHomeModels.BakedNames);
            foreach (string p in HomeModelCatalog.PropNames) Assert.Contains(p, BakedHomeModels.BakedNames);
            Assert.IsFalse(BakedHomeModels.BakedNames.Contains("MarketStall"), "dropped");
        }

        [Test]
        public void AMissingModel_FallsToTheNearestBakedOne_OrNullForTheBillboard()
        {
            Func<string, bool> only = n => n == "Barracks_T1" || n == "Castle_S1";
            Assert.AreEqual("Barracks_T1", HomeModelCatalog.BakedNameFor("Barracks", 25, only), "tier 3 missing: the lower baked tier");
            Assert.AreEqual("Castle_S1", HomeModelCatalog.BakedNameFor("Castle", 40, only));
            Assert.AreEqual("Barracks_T1", HomeModelCatalog.BakedNameFor("Barracks", 1, n => n == "Barracks_T1" || n == "Barracks_T3"));
            Assert.AreEqual("Barracks_T3", HomeModelCatalog.BakedNameFor("Barracks", 1, n => n == "Barracks_T3"), "nothing lower: the nearest higher one, never null");
            Assert.IsNull(HomeModelCatalog.BakedNameFor("Academy", 1, only), "no Academy model: null keeps the existing billboard");
            Assert.IsNull(HomeModelCatalog.BakedNameFor("Market", 1, Baked), "a kind with no 3D model at all");
            Assert.IsNull(HomeModelCatalog.BakedNameFor("Castle", 1, n => false));
            Assert.IsNull(HomeModelCatalog.BakedNameFor(null, 1, Baked));
        }

        [Test]
        public void HigherLevels_NeverPickALowerTierThanLowerLevels()
        {
            foreach (string kind in new[] { "Barracks" })
            {
                int prev = 0;
                foreach (int lv in Levels) { string n = HomeModelCatalog.BakedNameFor(kind, lv, Baked); int t = int.Parse(n.Substring(n.LastIndexOf("_T") + 2)); Assert.GreaterOrEqual(t, prev); prev = t; }
            }
        }

        [Test]
        public void CanonicalNames_NewTieredBuildingsAreCleanModels_PropsKeepTheirName()
        {
            foreach (string n in new[] { "Academy_T1", "Storage_T1", "TrainingGrounds_T1", "Quarry_T1", "Barracks_T3" })
            {
                Assert.IsTrue(EmpireWorldPilot.IsCleanModel(BakedHomeModels.CanonicalName(n)), n);
                Assert.IsTrue(BakedHomeModels.CanonicalName(n).StartsWith(n.Substring(0, n.IndexOf("_T"))));
            }
            foreach (string p in HomeModelCatalog.PropNames) Assert.AreEqual(p, BakedHomeModels.CanonicalName(p));
            Assert.AreEqual("Castle_S4_hero", BakedHomeModels.CanonicalName("Castle_S4"));
        }
    }
}
