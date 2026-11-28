using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-216: the plain rules of the audio service (not run: owner order, captures only).</summary>
    public class AudioServiceRulesTests
    {
        [TestCase("Btn_Back", "UI_Back")]
        [TestCase("Btn_Toggle", "UI_Toggle")]
        [TestCase("Btn_MailClaim", "UI_Claim")]
        [TestCase("Btn_Buy", "UI_Purchase")]
        [TestCase("Btn_Donate", "UI_Confirm")]
        [TestCase("Tile_3", "UI_Click")]
        public void SoundFor_PicksTheMatchingSound(string name, string expected) => Assert.AreEqual(expected, AudioService.SoundFor(name));

        [Test]
        public void ThemeTargets_HomeOutsideBattle_BattleInside()
        {
            Assert.AreEqual((0.7f, 0f), AudioService.ThemeTargets(false, 0.7f));
            Assert.AreEqual((0f, 0.7f), AudioService.ThemeTargets(true, 0.7f));
        }

        [Test]
        public void OwnerApprovedUiGapClips_AreAllPresent()
        {
            foreach (string clipName in AudioService.ApprovedUiGapClips)
                Assert.IsNotNull(Resources.Load<AudioClip>(AudioService.ClipRoot + clipName), clipName + " must load from Resources/Audio/UI.");
        }
    }
}
