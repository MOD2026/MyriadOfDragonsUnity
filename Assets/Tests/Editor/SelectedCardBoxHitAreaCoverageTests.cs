using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-SELECTEDCARD-HIT-TEST-005. CR-BETA-COVERAGE-MATRIX-AUDIT-004 identified SelectedCardBox
    /// (GameBootstrap.cs:3866, the "Selected Card / Place In" collapsible status box in the hand
    /// dock) as having no dedicated test anywhere, despite being a real tappable control with its
    /// own Button/Image wiring. Uses only existing public seams - HandDockRectForTests,
    /// HandCardPressedForTests, TryExpandSelectedCardForTests, CollapseSelectedCardForTests,
    /// SelectedCardExpandedForTests, SelectedCardExpandOverlayActiveForTests - no reflection, no
    /// GameBootstrap.cs change.
    /// </summary>
    public class SelectedCardBoxHitAreaCoverageTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSelectedCardBox_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate))
                        _spawned.Add(candidate);
                }
            }
            return bootstrap;
        }

        /// <summary>Same pattern as GameBootstrapStateCoverageTests.SaveValidDeckForNormalMatch.</summary>
        private static void SaveValidDeckForNormalMatch()
        {
            var databaseGo = new GameObject("SelectedCardBox_CardDatabase");
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance;

            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;

            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize)
                .ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a full-size deck.");

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the production save path must persist the confirmed deck.");
            SaveSystem.ResetCurrentProfileForTests();

            Object.DestroyImmediate(databaseGo);
        }

        private static Transform SelectedCardBox(GameBootstrap bootstrap)
        {
            RectTransform handDock = bootstrap.HandDockRectForTests;
            Assert.IsNotNull(handDock, "Setup: the hand dock must exist to locate SelectedCardBox.");
            // SelectedCardBox lives in the bottom-centre control band (HandDockRight) at Full, not inside the tray strip.
            Transform box = handDock.Find("SelectedCardBox") ?? bootstrap.BattlePresentationRootForTests.Find("HandDockRight/SelectedCardBox");
            Assert.IsNotNull(box, "STATE UNREACHED: SelectedCardBox was not found under the hand dock.");
            return box;
        }

        [Test]
        public void SelectedCardBox_IsAPassiveLine_NoButton_NoRaycast()
        {
            // D43: until the selected-card display is built, the box is not interactive (its tap used to toggle an overlay the headroom check always blocked).
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("SelectedCardBox_Passive");
            Transform box = SelectedCardBox(bootstrap);

            Assert.IsNull(box.GetComponent<Selectable>(), "SelectedCardBox is no longer a control.");
            foreach (Graphic g in box.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(g.raycastTarget, g.name + " under SelectedCardBox must not take input.");
            var rect = (RectTransform)box;
            Assert.Greater(rect.rect.width, 0f, "The line keeps its footprint.");
            Assert.Greater(rect.rect.height, 0f);
        }

        [Test]
        public void SelectedCardBox_ExpansionSeam_DoesNotMutateCardPlacement()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("SelectedCardBox_NoMutation");
            BattleController controller = bootstrap.Battle;

            Card card = controller.PlayerState.Hand[0];
            bootstrap.HandCardPressedForTests(card);
            int handCountBefore = controller.PlayerState.Hand.Count;
            var laneCountsBefore = System.Enum.GetValues(typeof(Lane)).Cast<Lane>()
                .ToDictionary(lane => lane, lane => controller.PlayerState.Lanes[lane].Cards.Count);

            bootstrap.TryExpandSelectedCardForTests();
            bootstrap.CollapseSelectedCardForTests();

            Assert.AreEqual(handCountBefore, controller.PlayerState.Hand.Count, "The status line never removes a card from the hand.");
            foreach (Lane lane in System.Enum.GetValues(typeof(Lane)))
                Assert.AreEqual(laneCountsBefore[lane], controller.PlayerState.Lanes[lane].Cards.Count, $"The status line never places a card into {lane}.");
        }
    }
}
