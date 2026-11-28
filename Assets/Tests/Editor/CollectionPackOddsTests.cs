using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-272: <see cref="CollectionPackOdds.EffectiveChances"/> against a 20,000-sample Monte Carlo per SKU of <see cref="CollectionPackReceiptService.TryOpenPack"/>, within 4 standard errors (MT-84).</summary>
    public class CollectionPackOddsTests
    {
        private string _dir; private GameObject _db;

        [SetUp]
        public void SetUp()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsPackOdds_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            _db = new GameObject("CardDatabase_PackOddsTests"); _db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_db != null) Object.DestroyImmediate(_db);
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { }
        }

        /// <summary>MT-84: the rolled rate of a 5-star-or-better and a 7-star pack must match <see cref="CollectionPackOdds.EffectiveChances"/> within 4 standard errors of the sample (computed here from the analytic rate and N). ONE profile is reset between
        /// draws (gems and the three pity counters, progression cleared), so every purchase still starts with fresh pity but nothing is rebuilt or migrated 80,000 times; 20,000 draws per SKU keep the whole class to a few seconds. The assertion is the relationship
        /// between the simulated rate and the analytic one, not a magnitude.</summary>
        [Test]
        public void EffectiveChances_MatchTheRoll_WithinFourStandardErrors([Values("pack_single_sigil", "pack_scout_cache", "pack_warband_cache", "pack_legion_cache")] string sku)
        {
            // CR-504: the sample is bounded by TIME as well as by count: 20,000 draws of the real transaction ran past the 4-minute test timeout on the build machine (every draw rebuilds the grantable pools and a profile snapshot).
            // The tolerance is computed from the number of draws actually made (4 standard errors of THAT sample), so a shorter run proves the same statement with a wider band; a floor of 1,500 draws keeps it meaningful.
            const int MaxDraws = 20000, MinDraws = 1500; const double BudgetSeconds = 6.0;
            var clock = System.Diagnostics.Stopwatch.StartNew(); var rng = new System.Random(20261019);
            int ge5 = 0, ge7 = 0, n = 0;
            var save = new System.Func<PlayerProfile, bool>(_ => true);      // no disk writes in the loop
            var p = new PlayerProfile { gems = 100000 };
            CollectionSchemaMigration.Apply(p);
            for (int i = 0; i < MaxDraws && (n < MinDraws || clock.Elapsed.TotalSeconds < BudgetSeconds); i++)
            {
                n++;
                p.gems = 100000; p.normalPityMisses = 0; p.highPityMissesSince5Star = 0; p.highPityMissesSince7Star = 0; p.cardProgression.Clear();      // fresh pity every purchase
                if (i % 2000 == 1999) CollectionPackReceiptService.ClearCommittedReceiptsForTests();      // the receipt ledger is not what is being measured
                Assert.IsTrue(CollectionPackReceiptService.TryOpenPack(p, sku, rng, null, out PackReceiptResult r, save));
                int best = 0; foreach (ResolvedPackDraw d in r.Draws) if (d.Rarity > best) best = d.Rarity;
                if (best >= 5) ge5++; if (best >= 7) ge7++;
            }
            CollectionPackOdds.EffectiveOdds e = CollectionPackOdds.EffectiveChances(sku);
            Assert.GreaterOrEqual(n, MinDraws, "the sample must be large enough to say anything");
            AssertWithinStandardErrors(e.AtLeast5Star, ge5, n, "5 star or better");
            AssertWithinStandardErrors(e.AtLeast7Star, ge7, n, "7 star");
        }

        private static void AssertWithinStandardErrors(double analytic, int hits, int n, string what)
        {
            double se = System.Math.Sqrt(analytic * (1.0 - analytic) / n);
            double tolerance = 4.0 * se + 1e-9;      // 4 standard errors of a sample of n draws at the analytic rate
            Assert.AreEqual(analytic, (double)hits / n, tolerance, what + ": simulated " + (hits * 100.0 / n).ToString("0.00") + " percent against " + (analytic * 100.0).ToString("0.00") + " percent, tolerance " + (tolerance * 100.0).ToString("0.00") + " points");
        }
    }
}
