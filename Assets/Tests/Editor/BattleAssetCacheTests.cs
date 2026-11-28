using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class BattleAssetCacheTests
    {
        [Test]
        public void APath_IsLoadedOnce_EvenWhenItDoesNotExist()
        {
            BattleAssetCache.ResetForTests();
            int calls = 0; System.Func<string, Sprite> load = p => { calls++; return null; };
            for (int i = 0; i < 50; i++) BattleAssetCache.Get("UI/VFX/Missing", load);
            Assert.AreEqual(1, calls, "fifty effects asked for the same path: one load");
            BattleAssetCache.Get("UI/VFX/Other", load); Assert.AreEqual(2, calls);
            Assert.AreEqual(2, BattleAssetCache.LoadCount);
            Assert.IsNull(BattleAssetCache.Get("", load)); Assert.AreEqual(2, calls, "an empty path never loads");
            BattleAssetCache.ResetForTests();
        }
    }
}
