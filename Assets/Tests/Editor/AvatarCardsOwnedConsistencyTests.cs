using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC11-GUI-BIND-001 F2: Avatar "Cards Owned" and Collection "Owned: N" share one source of truth.</summary>
    public class AvatarCardsOwnedConsistencyTests
    {
        private string _scratch;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDCardsOwned_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private static string Digits(string s) => new string(s.Where(char.IsDigit).ToArray());

        [Test]
        public void MigratedProgression_EmptyLegacyList_AvatarMatchesCollection()
        {
            var profile = new PlayerProfile
            {
                collectionSchemaVersion = CollectionSchemaRules.CurrentCollectionSchemaVersion,
                cardCollection = new List<string>(),
                cardProgression = new List<CardProgressionRecord>
                {
                    new CardProgressionRecord { cardId = "test_card_a", copyCount = 1, cardLevel = 1 },
                    new CardProgressionRecord { cardId = "test_card_b", copyCount = 3, cardLevel = 1 },
                    new CardProgressionRecord { cardId = "test_card_c", copyCount = 1, cardLevel = 1 },
                },
            };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            Assert.IsTrue(MyriadOfDragons.Data.SaveManager.SaveData.UsesCollectionV1, "Setup: profile must be V1.");

            var avGo = new GameObject("AvatarHost"); _spawned.Add(avGo);
            var avatar = avGo.AddComponent<AvatarPresenter>();
            avatar.Initialize(null, () => { }, () => { });
            // CR-157: the Avatar no longer prints a "Cards owned" line (the Avatar3DV1 layout replaced it with the collected-card strip). What it still shares with the Collection is the owned set the strip is built from.
            // The relationship that matters: the Avatar's owned set has exactly as many cards as the Collection's OwnedCount.
            int avatarOwned = AvatarAppearance.OwnedCardIds(MyriadOfDragons.Data.SaveManager.SaveData).Count;
            Assert.IsNotNull(avatar.CanvasObjectForTests.transform.Find("Avatar3DLayer/Avatar3DStrip"), "the Avatar builds its collected-card strip from that set");

            var cGo = new GameObject("CollectionHost"); _spawned.Add(cGo);
            var coll = cGo.AddComponent<CollectionPresenter>();
            coll.Initialize(null, () => { });
            Text count = coll.CanvasObjectForTests.GetComponentsInChildren<Text>(true).First(t => t.name == "OwnedCount");

            Assert.AreEqual("3", Digits(count.text), count.text);
            Assert.AreEqual(Digits(count.text), avatarOwned.ToString(), "avatar owned set " + avatarOwned + " vs collection " + count.text);
        }

        [Test]
        public void LegacyList_BeforeMigration_StillCounted()
        {
            var profile = new PlayerProfile { collectionSchemaVersion = 0, cardCollection = new List<string> { "x1", "x2" } };
            Assert.AreEqual(2, CollectionPresenter.CountOwnedCards(profile));
        }
    }
}
