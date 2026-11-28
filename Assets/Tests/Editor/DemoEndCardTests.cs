using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-781 (P781): the demo end card's rules: the link placeholder hides a button, the card shows once, only in the demo build, and only when a button would be drawn.</summary>
    public class DemoEndCardTests
    {
        [Test]
        public void IsUsable_RejectsThePlaceholder_Empty_AndNonWebAddresses()
        {
            Assert.IsFalse(DemoLinks.IsUsable("[OWNER]")); Assert.IsFalse(DemoLinks.IsUsable("[owner]")); Assert.IsFalse(DemoLinks.IsUsable("")); Assert.IsFalse(DemoLinks.IsUsable(null));
            Assert.IsFalse(DemoLinks.IsUsable("discord.gg/abc")); Assert.IsTrue(DemoLinks.IsUsable("https://discord.gg/abc")); Assert.IsTrue(DemoLinks.IsUsable(" http://example.com "));
        }

        [Test]
        public void Parse_DefaultsToThePlaceholder()
        {
            var d = DemoLinks.Parse("{\"discord\":\"https://d.example\"}");
            Assert.AreEqual("https://d.example", d.discord); Assert.AreEqual(DemoLinks.Placeholder, d.kickstarter);
            Assert.AreEqual(DemoLinks.Placeholder, DemoLinks.Parse("not json").discord);
        }

        [Test]
        public void ButtonCount_CountsFeedbackAndUsableLinks()
        {
            var none = new DemoLinks.Data();
            Assert.AreEqual(1, DemoEndCard.ButtonCount(false, none)); Assert.AreEqual(2, DemoEndCard.ButtonCount(true, none));      // CR-804: PLAY SHOWCASE is always drawn
            Assert.AreEqual(4, DemoEndCard.ButtonCount(true, new DemoLinks.Data { discord = "https://a.example", kickstarter = "https://b.example" }));
        }

        [Test]
        public void SandboxFlagWithoutTheDemoDefine_IsNotAWindowsDemo_AndStillPromptsForConsent()
        {
            Assert.IsFalse(DemoBuild.WindowsDemoFor(false, true));      // closed-test sandbox flag on, no MOD_DEMO_DATA
            Assert.IsTrue(DemoBuild.WindowsDemoFor(true, false));
            Assert.IsTrue(StartupFlowRules.ShowConsentPrompt(false, DemoBuild.WindowsDemoFor(false, true), true));      // the Android closed-test build: the Privacy Choices modal is shown
            Assert.IsFalse(StartupFlowRules.ShowConsentPrompt(false, DemoBuild.WindowsDemoFor(true, true), true));      // the Windows demo: skipped
            Assert.IsFalse(StartupFlowRules.ShowConsentPrompt(true, false, true));      // the review build: skipped
            Assert.IsFalse(StartupFlowRules.ShowConsentPrompt(false, false, false));      // a choice already saved: not asked again
            Assert.IsTrue(StartupFlowRules.WelcomeAllowedByBuild(false, DemoBuild.WindowsDemoFor(false, true)));
            Assert.IsFalse(StartupFlowRules.WelcomeAllowedByBuild(false, true));
        }

        [Test]
        public void ShouldShow_OnceInTheDemoBuildWithAtLeastOneButton()
        {
            Assert.IsTrue(DemoEndCard.ShouldShow(true, false, 1));
            Assert.IsFalse(DemoEndCard.ShouldShow(false, false, 3)); Assert.IsFalse(DemoEndCard.ShouldShow(true, true, 3)); Assert.IsFalse(DemoEndCard.ShouldShow(true, false, 0));
        }
    }
}
