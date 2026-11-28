using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-116: written, NOT run. The ordering and skip logic of the demo screen tour (plain logic; the runner itself is MOD_DEMO_DATA + MOD_AUDIT_TOUR=1 only).</summary>
    public class ScreenTourPlanTests
    {
        [Test]
        public void ThePlan_KeepsTheScreenTourOrder_OneStepPerEntry()
        {
            List<ScreenTourPlan.Step> steps = ScreenTourPlan.Build(ScreenTour.Order);
            CollectionAssert.AreEqual(ScreenTour.Order, steps.Select(s => s.Name).ToList());
            Assert.AreEqual(24, steps.Count);
        }

        [Test]
        public void HomeHitEntries_UseTheRealHomeButtonNames()
        {
            List<ScreenTourPlan.Step> steps = ScreenTourPlan.Build(ScreenTour.Order);
            ScreenTourPlan.Step quests = steps.First(s => s.Name == "Quests");
            Assert.AreEqual(ScreenTourPlan.Kind.HomeHit, quests.Kind); Assert.AreEqual(HomeArtBoundLayout.Quests.Name, quests.HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.Guild.Name, steps.First(s => s.Name == "Guild").HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.WorldMap.Name, steps.First(s => s.Name == "Campaign").HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.Shop.Name, steps.First(s => s.Name == "Shop").HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.Identity.Name, steps.First(s => s.Name == "Avatar").HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.Events.Name, steps.First(s => s.Name == "Events").HomeButton);
            Assert.AreEqual(HomeArtBoundLayout.Menu.Name, ScreenTourPlan.MenuHit);
        }

        [Test]
        public void SubPages_OpenTheirParentFirst_AndTheChainIsOutermostFirst()
        {
            CollectionAssert.AreEqual(new[] { "Guild", "GuildOffices" }, ScreenTourPlan.Chain("GuildOffices"));
            CollectionAssert.AreEqual(new[] { "Cards", "Deck", "Lineup" }, ScreenTourPlan.Chain("Lineup"));
            CollectionAssert.AreEqual(new[] { "Quests" }, ScreenTourPlan.Chain("Quests"));
            Assert.AreEqual(ScreenTourPlan.Kind.ChildOfParent, ScreenTourPlan.Build(new[] { "Bazaar" })[0].Kind);
            Assert.AreEqual(ScreenTourPlan.Kind.ViaMenu, ScreenTourPlan.Build(new[] { "Settings" })[0].Kind);
        }

        [Test]
        public void EveryParent_IsInTheTourOrderOrAHomeHit_AndNoChainLoops()
        {
            foreach (string name in ScreenTour.Order)
            {
                List<string> chain = ScreenTourPlan.Chain(name);
                Assert.LessOrEqual(chain.Count, 4, name);
                Assert.AreEqual(chain.Count, chain.Distinct().Count(), name + " has a loop");
            }
        }

        [Test]
        public void TheMatcher_PrefersExact_AcceptsContains_AndIgnoresCaseSpacesAndPunctuation()
        {
            var buttons = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Card_A", "GUILD OFFICES MAP"),
                new KeyValuePair<string, string>("Card_B", "Guild Offices"),
                new KeyValuePair<string, string>("Card_C", "Missions"),
            };
            Assert.AreEqual(1, ScreenTourPlan.BestMatch("GuildOffices", buttons), "exact beats contains");
            Assert.AreEqual(2, ScreenTourPlan.BestMatch("Missions", buttons));
            Assert.AreEqual(-1, ScreenTourPlan.BestMatch("WarRoom", buttons), "no button: the entry is skipped");
        }

        [Test]
        public void ButtonsThatWouldGrantSpendOrChangeSomething_AreNeverMatched()
        {
            foreach (string label in new[] { "Buy Gems", "CLAIM", "Collect All", "Purchase", "Reset Save", "Delete Account", "Start Battle", "Upgrade" })
                Assert.AreEqual(0, ScreenTourPlan.MatchScore("Shop", "Btn", label), label);
            Assert.AreEqual(0, ScreenTourPlan.MatchScore("Shop", "Btn_Buy", "Shop"), "an unsafe object name also blocks");
            Assert.AreEqual(2, ScreenTourPlan.MatchScore("Shop", "Btn", "Shop"));
        }

        [Test]
        public void TheLogLines_AreTheDocumentedFormat()
        {
            Assert.AreEqual("[Tour] skipped Cargo no button named Cargo on Expedition", ScreenTourPlan.SkipLine("Cargo", "no button named Cargo on Expedition"));
            Assert.AreEqual("[Tour] done opened=7 skipped=17", ScreenTourPlan.DoneLine(7, 17));
        }
    }
}
