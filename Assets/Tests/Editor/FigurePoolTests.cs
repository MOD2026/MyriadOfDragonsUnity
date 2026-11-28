using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-491: the figure pool, the live cap and the residency rule. Plain logic; not compiled or run here.</summary>
    public class FigurePoolTests
    {
        private static int _n;
        private static string Make() => "inst" + (++_n);

        [Test]
        public void AReleasedInstance_IsReused_NotCreatedAgain()
        {
            var pool = new InstancePool<string>(18);
            string a = pool.Acquire("warrior", Make);
            Assert.IsTrue(pool.Release("warrior", a));
            string b = pool.Acquire("warrior", Make);
            Assert.AreSame(a, b); Assert.AreEqual(1, pool.Created);
        }

        [Test]
        public void ManyClashes_NeverCreateMoreThanTheCap()
        {
            var pool = new InstancePool<string>(); var ids = new[] { "warrior", "archer", "medusa" };
            for (int clash = 0; clash < 50; clash++)
            {
                var held = new List<KeyValuePair<string, string>>();
                for (int u = 0; u < 12; u++) { string id = ids[u % 3]; string g = pool.Acquire(id, Make); Assert.IsNotNull(g); held.Add(new KeyValuePair<string, string>(id, g)); }
                foreach (var kv in held) pool.Release(kv.Key, kv.Value);
            }
            Assert.LessOrEqual(pool.Created, 12 + 3, "after the first clash everything is reused (at most one per key above the unit count)");
            Assert.AreEqual(0, pool.LiveCount);
        }

        [Test]
        public void TheLiveCap_IsEighteen_AndAnotherFigureIsRefusedUntilOneIsReleased()
        {
            var pool = new InstancePool<string>();
            Assert.AreEqual(18, pool.LiveCap); Assert.AreEqual(18, BattleFigurePolicy.HighCap);
            var held = new List<string>(); for (int i = 0; i < 18; i++) held.Add(pool.Acquire("k" + i % 4, Make));
            Assert.IsTrue(held.All(h => h != null)); Assert.AreEqual(18, pool.LiveCount);
            Assert.IsNull(pool.Acquire("k0", Make), "the 19th is refused: that unit keeps its 2D standee");
            pool.Release("k0", held[0]);
            Assert.IsNotNull(pool.Acquire("k0", Make));
        }

        [Test]
        public void ReleasingTwice_OrAnUnknownInstance_IsIgnored()
        {
            var pool = new InstancePool<string>(); string a = pool.Acquire("x", Make);
            Assert.IsTrue(pool.Release("x", a)); Assert.IsFalse(pool.Release("x", a)); Assert.IsFalse(pool.Release("x", "stranger")); Assert.IsFalse(pool.Release("", a));
            Assert.AreEqual(1, pool.IdleCount);
        }

        [Test]
        public void Trim_DropsOnlyIdleInstancesOfCardsNotInTheNextBattle()
        {
            var pool = new InstancePool<string>();
            string w = pool.Acquire("warrior", Make), m = pool.Acquire("medusa", Make), inUse = pool.Acquire("lich", Make);
            pool.Release("warrior", w); pool.Release("medusa", m);
            var destroyed = new List<string>();
            int n = pool.Trim(k => k == "warrior", destroyed.Add);
            Assert.AreEqual(1, n); CollectionAssert.AreEqual(new[] { m }, destroyed);
            Assert.AreEqual(1, pool.LiveCount, "an instance in use is never touched"); Assert.AreEqual(1, pool.IdleCount);
            Assert.IsNotNull(inUse);
        }

        [Test]
        public void TheResidencyRule_UnloadsEveryLoadedCardNotKept_AndTheDeckIdsAreDistinct()
        {
            CollectionAssert.AreEquivalent(new[] { "lich", "medusa" }, FigureResidency.ToUnload(new[] { "warrior", "lich", "medusa" }, new HashSet<string> { "warrior" }));
            Assert.AreEqual(3, FigureResidency.ToUnload(new[] { "a", "b", "c" }, null).Count, "no keep set: everything goes");
            Assert.AreEqual(0, FigureResidency.ToUnload(null, null).Count);
            CollectionAssert.AreEqual(new[] { "warrior", "archer" }, FigureResidency.IdsFor(new[] { "warrior", "archer", "warrior", "", null }));
        }
    }
}
