using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Avatar story-well copy: only the four approved strings, driven by Loading / Ready / Unavailable,
    /// with the Reduced Motion note appended and nothing else added to the screen.</summary>
    public class AvatarStoryCopyTests
    {
        private GameObject _host;
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            _savedReduce = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            _dir = Path.Combine(Path.GetTempPath(), "MoDAvatarCopy_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            MotionPolicy.ReduceMotion = _savedReduce;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private AvatarPresenter Open()
        {
            _host = new GameObject("AvatarCopyHost");
            var p = _host.AddComponent<AvatarPresenter>();
            p.Initialize(onBackToHome: null, onOpenEmpire: () => { }, onOpenSpellLoadout: () => { });
            return p;
        }

        [Test]
        public void ApprovedStrings_AreExactlyTheHandoffCopy()
        {
            Assert.AreEqual(string.Empty, AvatarStoryCopy.Summary, "CR-89 A1: the lore line had no source on this screen, so the story summary is empty by design (nothing is invented)");
            Assert.AreEqual("Loading story…", AvatarStoryCopy.Loading);
            Assert.AreEqual("The story didn't load. Tap to try again.", AvatarStoryCopy.Unavailable);
            Assert.AreEqual("Reduced Motion: static story presentation.", AvatarStoryCopy.ReducedMotion);
        }

        [Test]
        public void Loading_Ready_Unavailable_ShowTheirApprovedLine_AndNothingElse()
        {
            AvatarPresenter p = Open();
            Assert.AreEqual(AvatarStoryState.Ready, p.StoryStateForTests, "Supplied art is bound -> ready.");
            Assert.AreEqual(AvatarStoryCopy.Summary, p.StoryCopyTextForTests);

            p.SetStoryState(AvatarStoryState.Loading);
            Assert.AreEqual(AvatarStoryCopy.Loading, p.StoryCopyTextForTests);
            p.SetStoryState(AvatarStoryState.Unavailable);
            Assert.AreEqual(AvatarStoryCopy.Unavailable, p.StoryCopyTextForTests);
        }

        [Test]
        public void ReducedMotion_AppendsTheStaticNote_ForEveryState_SameGeometry()
        {
            SaveSystem.CurrentProfile.settingsReduceMotionEnabled = true; // Initialize re-applies Motion Policy from the profile
            AvatarPresenter p = Open();
            foreach (AvatarStoryState state in new[] { AvatarStoryState.Loading, AvatarStoryState.Ready, AvatarStoryState.Unavailable })
            {
                p.SetStoryState(state);
                StringAssert.EndsWith(AvatarStoryCopy.ReducedMotion, p.StoryCopyTextForTests, state.ToString());
            }
            MotionPolicy.ReduceMotion = false;
            p.SetStoryState(AvatarStoryState.Ready);
            Assert.AreEqual(AvatarStoryCopy.Summary, p.StoryCopyTextForTests, "Normal motion shows no static note.");
        }

        [Test]
        public void CopyIsDecorativeText_NoNewControls_PortraitStaysSeparateFromRuntimeValues()
        {
            AvatarPresenter p = Open();
            Transform canvas = p.CanvasObjectForTests.transform;
            Transform well = canvas.Find("AvatarBody/" + AvatarPresenter.StoryWellName);
            Text copy = well.Find(AvatarPresenter.StoryCopyName).GetComponent<Text>();
            Assert.IsFalse(copy.raycastTarget);
            Assert.AreEqual(0, well.GetComponentsInChildren<Selectable>(true).Length, "No navigation added.");
            // CR-157: the Avatar now has the Avatar3DV1 controls too. The contract is "no unknown controls": every button is on this named list (the strip slots are named per card).
            string[] named = { "Btn_Back", "Btn_LevelInfo", "Btn_SpellLoadout", AvatarPresenter.CloseName, AvatarPresenter.StoryPillName, AvatarPresenter.SummaryPillName, "AvatarTab_INFO", "AvatarTab_SPELLS", "AvatarTab_DECK", "AvatarTab_BONUSES" };
            foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
                Assert.IsTrue(named.Contains(b.name) || b.name.StartsWith("StripSlot_"), "an unnamed control was added to the Avatar: " + b.name);
            Assert.IsFalse(p.StoryPillInteractableForTests, "there is no story text and no story route: the pill is shown dimmed and does nothing");            // The runtime Avatar values live outside the well.
            Assert.IsFalse(well.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("Level") || t.text.Contains("Cap")));
            Assert.NotNull(canvas.Find("AvatarBody/AvatarName"));
        }
    }
}
