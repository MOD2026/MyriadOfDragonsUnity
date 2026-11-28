using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2351 (BS P2350): a TAP arms the spell and the spell tooltip (name, one-line effect, Energy cost, cooldown state, valid target) stays up until the cast or the disarm. Hold-to-inspect (SpellIconPointerHandler) still shows
    /// the same tooltip and neither arms nor casts. The real spell row and real pointer events are used for the tap; the hold is driven through the handler's own OnHoldStart / OnHoldEnd (EditMode cannot run its 0.35 s timer).
    /// </summary>
    public class SpellTooltipArmedTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSpellTooltip_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject spawned in _spawned) { if (spawned != null) Object.DestroyImmediate(spawned); }
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, recursive: true);
        }

        private GameBootstrap InCombatWithSpells(params string[] spellIds)
        {
            var host = new GameObject("SpellTooltipBoot");
            _spawned.Add(host);
            GameBootstrap bootstrap = host.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string rootName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == rootName && !_spawned.Contains(candidate)) _spawned.Add(candidate);
            BattleController controller = bootstrap.Battle;
            Card card = Card.FromData(new CardData { id = "spell_tooltip_card", name = "Spell Tooltip Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            var economy = new BattleController.MatchEconomy(resourceCap: 20, turn1Resource: 20, startingAvatarHealth: 100000);
            controller.StartMatch(new List<Card> { card }, new List<Card> { card }, economy, economy, equippedSpellIds: spellIds);
            controller.DealFormationHand(controller.PlayerState);
            controller.DealFormationHand(controller.EnemyState);
            Assert.IsTrue(controller.TryPlayCard(controller.PlayerState, controller.PlayerState.Hand.First(), Lane.Front), "Setup: a legal placement.");
            Assert.IsTrue(controller.ConfirmFormation(), "Setup: the formation locks.");
            controller.SetEnergyForTests(100);
            bootstrap.RefreshAllForTests();
            return bootstrap;
        }

        private static void Tap(Button row)
        {
            ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerUpHandler);
        }

        [Test]
        public void ATap_ArmsTheSpell_AndItsTooltipStaysUp_UntilTheCancel()
        {
            GameBootstrap bootstrap = InCombatWithSpells("firestorm", "mend");
            AvatarSpell tapped = bootstrap.Battle.Spellbook[0];
            Assert.IsFalse(bootstrap.SpellTooltipVisibleForTests, "nothing is shown before the tap");

            Tap(bootstrap.SpellRowButtonForTests(0));

            Assert.AreEqual(0, bootstrap.CampaignGuidanceArmedSpellIndex, "the tap armed the spell");
            Assert.IsTrue(bootstrap.SpellTooltipVisibleForTests, "the armed spell's tooltip is up");
            StringAssert.Contains(tapped.Name, bootstrap.SpellTooltipTextForTests);
            StringAssert.Contains(tapped.EnergyCost.ToString(), bootstrap.SpellTooltipTextForTests, "the Energy cost");
            StringAssert.Contains("Ready", bootstrap.SpellTooltipTextForTests, "the cooldown state");
            StringAssert.Contains("Target:", bootstrap.SpellTooltipTextForTests, "the valid target");

            bootstrap.CancelSpellTargetingForTests();
            Assert.IsFalse(bootstrap.SpellTooltipVisibleForTests, "the disarm closes it");
        }

        [Test]
        public void TheCast_ClosesTheTooltip()
        {
            GameBootstrap bootstrap = InCombatWithSpells("firestorm", "mend");
            Tap(bootstrap.SpellRowButtonForTests(0));
            Assert.IsTrue(bootstrap.SpellTooltipVisibleForTests);

            bootstrap.SpellTargetLanePressedForTests(Lane.Middle);

            Assert.IsFalse(bootstrap.SpellTooltipVisibleForTests, "the cast closes it");
        }

        [Test]
        public void HoldToInspect_ShowsTheSameTooltip_ButNeitherArmsNorCasts_AndClosesAtTheEndOfTheHold()
        {
            GameBootstrap bootstrap = InCombatWithSpells("firestorm", "mend");
            SpellIconPointerHandler handler = bootstrap.SpellRowButtonForTests(1).GetComponent<SpellIconPointerHandler>();
            int castsBefore = bootstrap.Battle.SpellCastLog.Count;

            handler.OnHoldStart.Invoke();
            Assert.IsTrue(bootstrap.SpellTooltipVisibleForTests, "the hold shows the tooltip");
            StringAssert.Contains(bootstrap.Battle.Spellbook[1].Name, bootstrap.SpellTooltipTextForTests);
            Assert.AreEqual(-1, bootstrap.CampaignGuidanceArmedSpellIndex, "the hold did not arm");

            handler.OnHoldEnd.Invoke();
            Assert.IsFalse(bootstrap.SpellTooltipVisibleForTests, "no spell is armed: the end of the hold closes it");
            Assert.AreEqual(-1, bootstrap.CampaignGuidanceArmedSpellIndex);
            Assert.AreEqual(castsBefore, bootstrap.Battle.SpellCastLog.Count, "the hold did not cast");
        }

        [Test]
        public void HoldingAnotherSpell_WhileOneIsArmed_RestoresTheArmedTooltipAtTheEnd()
        {
            GameBootstrap bootstrap = InCombatWithSpells("firestorm", "mend");
            Tap(bootstrap.SpellRowButtonForTests(0));
            SpellIconPointerHandler other = bootstrap.SpellRowButtonForTests(1).GetComponent<SpellIconPointerHandler>();

            other.OnHoldStart.Invoke();
            StringAssert.Contains(bootstrap.Battle.Spellbook[1].Name, bootstrap.SpellTooltipTextForTests);
            other.OnHoldEnd.Invoke();

            Assert.IsTrue(bootstrap.SpellTooltipVisibleForTests, "the armed spell keeps its tooltip");
            StringAssert.Contains(bootstrap.Battle.Spellbook[0].Name, bootstrap.SpellTooltipTextForTests);
            Assert.AreEqual(0, bootstrap.CampaignGuidanceArmedSpellIndex);
        }
    }
}
