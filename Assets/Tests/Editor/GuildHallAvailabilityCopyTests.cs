using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Guild Hall content well carries only player-facing text: identity and contribution - not the
    /// developer note about OPEN routes, social eligibility and the "live gateway" it used to show, and not a third
    /// copy of the approved state line (GuildHallEntryOpenValues.PlayerStatus), which lives in the header and the
    /// portrait well.</summary>
    public class GuildHallAvailabilityCopyTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDGuildAvail_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("GuildAvailHost");
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void GuildHall_HasOnePurposeLine_AndOnePrimaryAction()
        {
            var p = _host.AddComponent<GuildHallEntryPresenter>();
            p.Initialize(null);
            Transform canvas = p.CanvasObjectForTests.transform;

            int copies = p.CanvasObjectForTests.GetComponentsInChildren<Text>(true)
                .Count(t => t.text.Contains(GuildHallEntryOpenValues.PlayerStatus));
            Assert.AreEqual(1, copies, "the approved state line appears once");
            Assert.AreEqual(GuildHallEntryOpenValues.PlayerStatus, p.StatusTextForTests);
            Assert.AreEqual(GuildHallEntryOpenValues.PlayerStatus, p.PortraitStatusForTests.text);
            Assert.IsNull(canvas.Find("EntryPanel/Availability"));
            Assert.IsNull(canvas.Find("EntryPanel/FlatStatus"));
            Assert.IsNull(canvas.Find("EntryPanel/BuildingName"));
            Assert.AreEqual("GUILD EXPEDITION", canvas.Find("EntryPanel/Btn_EntryAction").GetComponentInChildren<Text>().text);
            foreach (string devPhrase in new[] { "stay OPEN", "eligibility", "social guild", "gateway", "Find/Create/Enter", "aren't live" })
                foreach (Text t in p.CanvasObjectForTests.GetComponentsInChildren<Text>(true))
                    StringAssert.DoesNotContain(devPhrase, t.text, "developer wording must not reach the player: " + devPhrase);
        }
    }
}
