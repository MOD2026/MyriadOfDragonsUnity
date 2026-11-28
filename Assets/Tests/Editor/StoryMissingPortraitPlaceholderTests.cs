using MyriadOfDragons.Story;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Real-player defect (manual pass on the rebuilt Windows player): Stage 1-1's pre-battle Story
    /// showed a flat orange-red rectangle beside the approved Story art. UI/Portraits/OrcScout has no
    /// art in the project, and StoryOverlayPresenter drew a solid-colour "placeholder avatar" for any
    /// speaker whose portrait failed to load. A missing portrait must leave the slot empty, never
    /// draw a developer-placeholder block over shipped art.
    /// </summary>
    public class StoryMissingPortraitPlaceholderTests
    {
        private StoryOverlayPresenter _presenter;

        [TearDown]
        public void TearDown()
        {
            if (_presenter != null) Object.DestroyImmediate(_presenter.gameObject);
            StoryOverlayPresenter.ResetTestHooks();
        }

        [Test]
        public void SpeakerWithNoPortraitArt_DrawsNoPlaceholderBlock()
        {
            Assume.That(Resources.Load<Sprite>("UI/Portraits/OrcScout"), Is.Null,
                "Premise: no OrcScout portrait art exists. If art is authored later this guard stops applying.");

            StoryOverlayPresenter.BackdropBakesCharacterPortraitOverrideForTests = false;   // the runtime-portrait path is what is under test
            StorySequence sequence = StoryDatabase.GetSequence("1-1_pre");
            Assert.IsNotNull(sequence, "Setup: Stage 1-1 has its pre-battle Story.");
            _presenter = StoryOverlayPresenter.CreateForTests(sequence, () => { });

            Transform canvas = _presenter.transform.Find("StoryCanvas");
            Assert.IsNotNull(canvas, "Setup: the Story surface was built.");
            Transform right = canvas.Find("Portrait_Right");
            Assert.IsNotNull(right, "The portrait slot itself still exists.");
            Assert.IsFalse(right.gameObject.activeSelf,
                "A speaker without portrait art must not be drawn as a flat colour block.");
        }

        [Test]
        public void WhenNoBakedCharacterExists_TheAuthoredRuntimePortraitIsStillShown()
        {
            Assume.That(Resources.Load<Sprite>("UI/Portraits/Paladin"), Is.Not.Null,
                "Premise: the Paladin portrait art exists.");
            StoryOverlayPresenter.BackdropBakesCharacterPortraitOverrideForTests = false;   // a backdrop with no painted character

            StorySequence sequence = StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId);
            Assert.IsNotNull(sequence, "Setup: the approved opening Story exists.");
            _presenter = StoryOverlayPresenter.CreateForTests(sequence, () => { });

            Assert.IsFalse(_presenter.BackdropBakesPortraitForTests);
            Transform canvas = _presenter.transform.Find("StoryCanvas");
            bool anyPortraitShown = canvas.Find("Portrait_Left").gameObject.activeSelf
                                    || canvas.Find("Portrait_Right").gameObject.activeSelf;
            Assert.IsTrue(anyPortraitShown, "Authored portrait art is still shown for speakers that have it.");
        }

        [Test]
        public void WhenTheBackdropBakesTheCharacter_NoRuntimePortraitIsDrawnOverIt_OnAnyLine()
        {
            StorySequence sequence = StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId);
            Assert.IsNotNull(sequence, "Setup: the approved opening Story exists.");
            _presenter = StoryOverlayPresenter.CreateForTests(sequence, () => { });

            Assert.IsTrue(_presenter.BackdropBakesPortraitForTests, "The approved backdrop carries Vaelor.");
            Assert.IsNotNull(_presenter.BackdropSpriteForTests);
            Transform canvas = _presenter.transform.Find("StoryCanvas");
            for (int i = 0; i < sequence.lines.Count; i++)
            {
                Assert.IsFalse(canvas.Find("Portrait_Left").gameObject.activeSelf, "Line " + i + ": no left portrait over Vaelor.");
                Assert.IsFalse(canvas.Find("Portrait_Right").gameObject.activeSelf, "Line " + i + ": no second portrait card.");
                Assert.IsFalse(string.IsNullOrEmpty(canvas.Find("DialoguePanel/SpeakerNameText").GetComponent<UnityEngine.UI.Text>().text), "The speaker is still named.");
                Assert.IsFalse(string.IsNullOrEmpty(canvas.Find("DialoguePanel/DialogueContentText").GetComponent<UnityEngine.UI.Text>().text), "and the line still shows.");
                _presenter.AdvanceForTests();
                if (_presenter.IsCompletedForTests) break;
            }
        }

        [Test]
        public void TheRuleIsDrivenByBackdropState_NotByPortraitPosition()
        {
            Assert.IsTrue(StoryOverlayPresenter.BackdropBakesCharacterPortrait(StoryOverlayPresenter.ApprovedBackdropResourcePath, true));
            Assert.IsFalse(StoryOverlayPresenter.BackdropBakesCharacterPortrait(StoryOverlayPresenter.ApprovedBackdropResourcePath, false),
                "A backdrop that failed to load carries no character.");
            Assert.IsFalse(StoryOverlayPresenter.BackdropBakesCharacterPortrait("UI/Other/plain_backdrop", true),
                "Only the approved cinematic backdrop is known to bake the character.");
        }
    }
}
