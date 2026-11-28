using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class GuildHallShellTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsGuildHallShell_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void OpenValues_RefuseWhileUnset()
        {
            StringAssert.Contains("OPEN", GuildHallEntryOpenValues.StatusNote.ToUpperInvariant());
            Assert.AreEqual("[runtime]", GuildHallEntryOpenValues.RuntimePlaceholder);
        }

        [Test]
        public void Presenter_BuildsArtShell_AndActionsRefuse()
        {
            var go = new GameObject("GuildHallHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(onBack: null);

            GameObject canvas = presenter.CanvasObjectForTests;
            Assert.NotNull(canvas);

            Assert.IsTrue(GuildHallUiLibrary.HasGuildHallV1Pack);
            Assert.AreEqual(GuildHallEntryPresenter.BackdropSpriteName,
                canvas.transform.Find("Background")?.GetComponent<Image>()?.sprite?.name, "the approved clean Guild Landing hall");
            Assert.IsNull(canvas.transform.Find("EntryPanel/FlatStatus"), "one purpose line only: no flat-entry caption");
            Assert.IsNull(canvas.transform.Find("EntryPanel/Availability"), "one purpose line only: no identity/contribution block");
            Assert.AreEqual(GuildHallEntryOpenValues.PlayerStatus,
                canvas.transform.Find("EntryPanel/PortraitStatus")?.GetComponent<Text>()?.text);
            Assert.AreEqual("GUILD EXPEDITION",
                canvas.transform.Find("EntryPanel/Btn_EntryAction/Text")?.GetComponent<Text>()?.text);
        }

        [Test]
        public void Empire_GuildHallChip_OpensFlatEntryPopup()
        {
            var go = new GameObject("EmpireGuildHallReach");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            // 0926513d (N7, 2026-10-07): only the Frontier chip stays on the Empire screen; the Guild Hall chip is gone and the entry is opened from the Guild Hall building / nav
            Assert.IsNull(empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/VariantStrip/Chip_GuildHall"), "The retired Guild Hall chip must not come back as a second entry.");
            empire.OpenGuildHallEntryForTests();

            Assert.NotNull(go.GetComponent<GuildHallEntryPresenter>());
            Assert.NotNull(GameObject.Find(GuildHallEntryPresenter.CanvasName));
            Assert.IsTrue(GuildHallUiLibrary.HasGuildHallV1Pack);
        }

    }
}
