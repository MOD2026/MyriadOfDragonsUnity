using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Play Mode branch replacement inside a live screen: Destroy() lands at the end of the frame, so until then the
    /// replaced branch (Memory's TileGrid, the Spell picker's EffectColumns, Collection's card tiles) is still live -
    /// counted by layout groups, still raycasting, and returned by Transform.Find ahead of its replacement.
    /// TransientUiDestroy hides and renames it first.
    /// </summary>
    public class WhChildRebuildPlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _databaseHost;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWhChildRebuild_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _databaseHost = new GameObject("CardDatabase_WhChild");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _host = new GameObject("WhChildRebuildHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            if (_databaseHost != null) UnityEngine.Object.Destroy(_databaseHost);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null && c.name.EndsWith("Canvas")) UnityEngine.Object.Destroy(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static int ActiveChildrenNamed(Transform parent, string name) =>
            parent.Cast<Transform>().Count(t => t.name == name && t.gameObject.activeSelf);

        [Test]
        public void Discard_HidesRenamesAndDestroys_InPlayMode()
        {
            var go = new GameObject("Branch");
            TransientUiDestroy.Discard(go);
            Assert.IsFalse(go.activeSelf, "hidden at once");
            Assert.AreEqual("Branch" + TransientUiDestroy.ClosingSuffix, go.name, "renamed out of the way of Find(name)");
            TransientUiDestroy.Discard(null); // no throw
        }

        [UnityTest]
        public IEnumerator Memory_RoundAdvance_LeavesExactlyOneLiveTileGrid_ThisVeryFrame()
        {
            var p = _host.AddComponent<MemoryExpeditionPresenter>();
            p.SetUtcNowForTests(new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc));
            p.Initialize(null);
            Transform canvas = p.CanvasObjectForTests.transform;
            Transform first = canvas.Find("TileGrid");
            Assert.IsNotNull(first);

            // Clear round 1 by matching every pair; the last match rebuilds the grid for round 2.
            MemoryExpeditionState state = SaveManager.SaveData.ToMemoryExpeditionState();
            int[] layout = MemoryExpedition.LayoutFor(state.Seed, state.CurrentRound);
            foreach (int value in layout.Distinct())
            {
                int[] idx = Enumerable.Range(0, layout.Length).Where(i => layout[i] == value).ToArray();
                p.TapTileForTests(idx[0]);
                p.TapTileForTests(idx[1]);
            }

            Assert.IsTrue(first == null || !first.gameObject.activeSelf, "the old grid is hidden at once");
            Assert.AreEqual(1, ActiveChildrenNamed(canvas, "TileGrid"), "exactly one live TileGrid this frame");
            Transform current = canvas.Find("TileGrid");
            Assert.IsNotNull(current);
            Assert.IsTrue(current.gameObject.activeSelf, "Find('TileGrid') returns the replacement, not the closing one");
            Assert.AreEqual(p.TileCountForTests, current.GetComponentsInChildren<Button>(false).Length, "only the new tiles are live");

            yield return null;
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "TileGrid"));
        }

        [UnityTest]
        public IEnumerator SpellLoadout_SelectionRebuild_LeavesExactlyOneLiveEffectColumns_ThisVeryFrame()
        {
            var p = _host.AddComponent<SpellLoadoutPickerPresenter>();
            p.Initialize(null);
            Transform canvas = p.CanvasObjectForTests.transform;
            Transform first = canvas.Find("EffectColumns");
            Assert.IsNotNull(first);

            var pool = SpellLoadoutSelection.ResolveSelectablePool(SaveManager.SaveData);
            Assert.Greater(pool.Count, 0, "setup: a spell to select");
            p.SelectSpellForTests(pool[0].Id);

            Assert.IsTrue(first == null || !first.gameObject.activeSelf, "the old columns are hidden at once");
            Assert.AreEqual(1, ActiveChildrenNamed(canvas, "EffectColumns"));
            Assert.IsTrue(canvas.Find("EffectColumns").gameObject.activeSelf, "Find returns the replacement");

            yield return null;
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "EffectColumns"));
        }

        [UnityTest]
        public IEnumerator Collection_FilterRebuild_LeavesOnlyTheVisibleCardsLive_ThisVeryFrame()
        {
            string[] ids = CardDatabase.Instance.AllCards.Select(c => c.Id).Take(4).ToArray();
            var profile = new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            profile.cardProgression.Clear();
            foreach (string id in ids)
                profile.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = 1, evolutionStep = 0, cardLevel = 1 });
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var p = _host.AddComponent<CollectionPresenter>();
            p.Initialize(onBackToHome: null, onOpenDeckBuilder: null);
            Transform canvas = p.CanvasObjectForTests.transform;
            int Live() => canvas.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("OwnedCard_"));
            Assert.AreEqual(ids.Length, Live(), "setup: every owned card is shown");

            p.SetSearchTextForTests("zzzz-no-such-card");
            Assert.AreEqual(0, p.VisibleCardIdsForTests.Count);
            Assert.AreEqual(0, Live(), "the replaced tiles are hidden this frame, not left live until the deferred Destroy");

            yield return null;
            Assert.AreEqual(0, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("OwnedCard_")));
        }
    }
}
