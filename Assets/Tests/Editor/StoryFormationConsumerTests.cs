using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>FR-owned coverage for the consumer of Home's published Story completion seam.
    /// The Story adapter and Home publisher remain owner code; these tests assert the existing
    /// Battle Formation/first-battle route and its duplicate guard.</summary>
    public class StoryFormationConsumerTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDStoryFormationConsumer_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void StoryCompletion_EntersExistingFormationFirstBattleExactlyOnce()
        {
            GameObject owner = new GameObject("StoryFormationConsumerBootstrap");
            _spawned.Add(owner);
            GameBootstrap bootstrap = owner.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            // Production hides the prebuilt Battle canvas before Home/Story can publish
            // TutorialStoryCompleted. Mirror that entry precondition so the consumer is not
            // rejected by its BattleIsPresented guard before opening Formation.
            bootstrap.SetBattleCanvasVisible(false);

            bootstrap.ConsumeTutorialStoryCompletedForTests();
            bootstrap.ConsumeTutorialStoryCompletedForTests();

            Assert.That(bootstrap.IsTutorialMatch, Is.True);
            Assert.That(bootstrap.FormationInteractiveForTests, Is.True);
            Assert.That(bootstrap.StoryFormationEntryCountForTests, Is.EqualTo(1));
        }
    }
}
