using System.IO;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-278 (compile-only): stage stars and medals live in the active slot, so two accounts keep separate ones.</summary>
    public class ActiveSlotPathsTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsSlotPaths_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private static bool Ok(AccountActivationStatus s) => s == AccountActivationStatus.Activated || s == AccountActivationStatus.ActivatedFresh;

        [Test]
        public void TwoAccountSlots_KeepSeparateStars()
        {
            Assert.IsTrue(Ok(AccountSaveSlots.ActivateForAccount("account-a", "test").Status));
            StageStarsStore.Record("1-1", 3);
            Assert.AreEqual(3, StageStarsStore.Best("1-1"));
            Assert.IsTrue(Ok(AccountSaveSlots.ActivateForAccount("account-b", "test").Status));
            Assert.AreEqual(0, StageStarsStore.Best("1-1"), "account B must not see account A's stars");
            Assert.AreNotEqual(Path.Combine(_dir, "stage_stars.json"), ActiveSlotPaths.FileIn("stage_stars.json"));
            AccountSaveSlots.ActivateForAccount("account-a", "test");
            Assert.AreEqual(3, StageStarsStore.Best("1-1"));
        }
    }
}
