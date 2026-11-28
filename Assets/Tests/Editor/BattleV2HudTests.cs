using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2428 (AD-80, AD-81, BS P2409): the Battle V2 HUD. Relationships only: the continuous timeline (40 clashes, five window markers, the ember overtime region from 26, the late marker at 34, the siege pressure from the ramp), the counters and the two
    /// time lines, the window state, the spell figures (cooldown in seconds, no Energy), the Resource label and the Back lane captions, the speed lock, the DONE ring, the string keys, and that the classic HUD is unchanged when V2 is off.
    /// </summary>
    public class BattleV2HudTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [SetUp] public void SetUp() { Reset(); }
        [TearDown] public void TearDown() { Reset(); foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go); _spawned.Clear(); }
        private static void Reset() { BattleRulesTestIsolation.Reset(); BattleRules.SetV2(false); BattleRules.SetAdaptiveLength(false); BattleRules.SetV2Scalars(1f, 1f); BattleRules.SetBackLaneResourcePerClash(BattleRules.V2BackLaneResourcePerClashDefault); BattleSpeed.Set(BattleSpeed.Normal); }

        private static AvatarSpell Spell(string id) => AvatarSpell.CreateCatalog().First(s => s.Id == id);

        // ---------------- timeline ----------------

        [Test]
        public void TheTimelineGeometry_IsFortyClashes_FiveWindowMarkers_OvertimeFromTwentySix_LateMarkerAtThirtyFour()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(1f, BattleV2HudLogic.Position(BattleRules.HardCap), 0.0001f); Assert.AreEqual(0f, BattleV2HudLogic.Position(0));
            CollectionAssert.AreEqual(new[] { 4, 12, 20, 28, 36 }, BattleV2HudLogic.WindowClashes);
            Assert.AreEqual(26f / 40f, BattleV2HudLogic.OvertimeStartPosition, 0.0001f); Assert.AreEqual(34f / 40f, BattleV2HudLogic.LateOvertimePosition, 0.0001f);
            Assert.Less(BattleV2HudLogic.OvertimeStartPosition, BattleV2HudLogic.LateOvertimePosition);
            for (int i = 1; i < BattleV2HudLogic.WindowClashes.Length; i++) Assert.Greater(BattleV2HudLogic.Position(BattleV2HudLogic.WindowClashes[i]), BattleV2HudLogic.Position(BattleV2HudLogic.WindowClashes[i - 1]), "markers ascend along the bar");
            Assert.IsFalse(BattleV2HudLogic.IsMarkerReached(12, 11)); Assert.IsTrue(BattleV2HudLogic.IsMarkerReached(12, 12)); Assert.IsTrue(BattleV2HudLogic.IsMarkerReached(12, 30));
            Assert.IsFalse(BattleV2HudLogic.InOvertime(25)); Assert.IsTrue(BattleV2HudLogic.InOvertime(26));
        }

        [Test]
        public void TheSiegePressure_IsNothingBeforeTwentySix_ThenReadsTheRamp_AndNeverFalls()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(0f, BattleV2HudLogic.SiegePressure(10)); Assert.AreEqual(0f, BattleV2HudLogic.SiegePressure(25));
            Assert.AreEqual(BattleRules.SiegeRamp(26), BattleV2HudLogic.SiegePressure(26), 0.0001f);
            Assert.AreEqual(1f, BattleV2HudLogic.SiegePressure(40), 0.0001f);
            float previous = 0f; for (int c = 26; c <= 40; c++) { float p = BattleV2HudLogic.SiegePressure(c); Assert.GreaterOrEqual(p, previous); previous = p; }
        }

        [Test]
        public void TheTimelineWidget_BuildsOneContinuousBar_WithFiveMarkers_AndLightsThemAsTheyAreReached()
        {
            BattleRules.SetV2(true);
            var host = new GameObject("V2TimelineHost", typeof(RectTransform)); _spawned.Add(host);
            BattleV2Timeline timeline = BattleV2Timeline.Build(host.transform, BodyFont.Regular());
            Assert.AreEqual(5, timeline.MarkerCount);
            var clock = new BattleV2Clock();
            timeline.Refresh(0, false, clock);
            Assert.AreEqual(0f, timeline.FillAmountForTests, 0.0001f); Assert.AreEqual("CLASH 0/40", timeline.CounterTextForTests); Assert.IsFalse(timeline.BannerVisibleForTests);
            timeline.Refresh(4, true, clock);
            Assert.AreEqual(0.1f, timeline.FillAmountForTests, 0.0001f); Assert.AreEqual("CLASH 4/40", timeline.CounterTextForTests);
            Assert.IsTrue(timeline.BannerVisibleForTests); Assert.AreEqual("REINFORCEMENT AVAILABLE", timeline.BannerTextForTests, "the window opens: the banner shows");
            Assert.Greater(timeline.MarkersForTests[0].rectTransform.localScale.x, 1f, "the open window's marker is highlighted");
            Assert.AreEqual(1f, timeline.MarkersForTests[1].rectTransform.localScale.x, "the marker not reached is not");
            timeline.Refresh(5, false, clock);
            Assert.IsFalse(timeline.BannerVisibleForTests, "no banner when no window is open");
            Assert.AreNotEqual(timeline.MarkersForTests[0].color, timeline.MarkersForTests[4].color, "reached markers are lit, upcoming ones dim");
            float quiet = timeline.OvertimeAlphaForTests; timeline.Refresh(26, false, clock);
            Assert.Greater(timeline.OvertimeAlphaForTests, quiet, "the ember region deepens once overtime begins");
            Assert.LessOrEqual(timeline.OvertimeAlphaForTests, 0.5f, "restrained: never a full-screen red");
            timeline.Refresh(20, false, clock); Assert.AreEqual(0f, timeline.SiegeFillForTests, 0.0001f);
            timeline.Refresh(34, false, clock); Assert.AreEqual(BattleRules.SiegeRamp(34), timeline.SiegeFillForTests, 0.0001f);
            timeline.Refresh(40, false, clock); Assert.AreEqual(1f, timeline.FillAmountForTests, 0.0001f);
            timeline.SetVisible(false); Assert.IsFalse(timeline.Root.activeSelf);
        }

        // ---------------- counter and clock ----------------

        [Test]
        public void TheCounterAndTheTwoTimeLines_ReadTheClashesAndTheHolds_WithoutADenominator()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual("CLASH 7/40", BattleV2HudLogic.ClashText(7)); Assert.AreEqual("CLASH 40/40", BattleV2HudLogic.ClashText(99));
            Assert.AreEqual("00:00", BattleV2HudLogic.FormatMmSs(0)); Assert.AreEqual("00:59", BattleV2HudLogic.FormatMmSs(59.9f)); Assert.AreEqual("03:05", BattleV2HudLogic.FormatMmSs(185f));
            Assert.AreEqual(10 * BattleRules.V2ClashSeconds, BattleV2HudLogic.CombatSeconds(10), 0.0001f);
            Assert.AreEqual("Combat 00:45", BattleV2HudLogic.CombatTimeText(10), "10 clashes at 4.5 s");
            var clock = new BattleV2Clock(); Assert.AreEqual("Player holds +00:00", clock.HoldText());
            clock.AddHold(8.4f); clock.AddHold(-3f); clock.AddHold(2f);
            Assert.AreEqual(10.4f, clock.HoldSeconds, 0.0001f); Assert.AreEqual("Player holds +00:10", clock.HoldText());
            Assert.AreEqual("Combat 00:45", clock.CombatText(10), "combat time ignores the holds");
            foreach (string text in new[] { BattleV2HudLogic.CombatTimeText(40), clock.HoldText(), BattleV2HudLogic.ClashText(40) }) StringAssert.DoesNotContain("/03:00", text, "no '/03:00' denominator (a combat time of 03:00 after 40 clashes at 4.5 s is correct)");
            clock.Reset(); Assert.AreEqual(0f, clock.HoldSeconds);
        }

        [Test]
        public void TheClassicClashCounter_IsUnchanged_AndTheTutorialCounterIsNotTheV2One()
        {
            StringAssert.AreEqualIgnoringCase("Clash 3/12", GameBootstrap.HudClashText(3).Replace("{maxTicks}", "12").Replace("Clash 3/" + BattleController.MaxCombatTicks, "Clash 3/12"));
            Assert.AreNotEqual(BattleV2HudLogic.ClashText(3), GameBootstrap.HudClashText(3), "the classic text is its own");
        }

        // ---------------- resource and lane captions ----------------

        [Test]
        public void TheResourceLabel_ReadsCurrentOverCapacity_AndTheBackLaneCaptionsComeFromTheRule()
        {
            Assert.AreEqual("RESOURCE 5 / 20", BattleV2HudLogic.ResourceText(5, 20)); Assert.AreEqual("RESOURCE 0 / 20", BattleV2HudLogic.ResourceText(-3, 20));
            StringAssert.DoesNotContain("ENERGY", BattleV2HudLogic.ResourceText(5, 20).ToUpperInvariant());
            Assert.AreEqual("While a Back card lives, gain +1 Resource each clash.", BattleV2HudLogic.BackLaneRuleText());
            Assert.AreEqual("+1 Resource per clash", BattleV2HudLogic.BackLaneCaption());
            try { BattleRules.SetBackLaneResourcePerClash(0.5f); Assert.AreEqual("+0.5 Resource per clash", BattleV2HudLogic.BackLaneCaption(), "the number is read from the rule"); Assert.AreEqual("While a Back card lives, gain +0.5 Resource each clash.", BattleV2HudLogic.BackLaneRuleText()); }
            finally { BattleRules.SetBackLaneResourcePerClash(BattleRules.V2BackLaneResourcePerClashDefault); }
            Assert.AreEqual("+1 ATK", BattleLaneLegend.BonusText(Lane.Front), "Front and Middle captions keep their place"); Assert.AreEqual("+1 HP", BattleLaneLegend.BonusText(Lane.Middle));
            StringAssert.Contains("Resource", BattleLaneLegend.BonusText(Lane.Back), "P2455: no Energy wording anywhere; the Back lane pays Resource"); StringAssert.DoesNotContain("Energy", BattleLaneLegend.BonusText(Lane.Back));
            BattleRules.SetV2(true);
            Assert.AreEqual("+1 Resource per clash", BattleLaneLegend.BonusText(Lane.Back)); Assert.AreEqual("+1 Resource per clash", BattleFormationV3Layout.LaneBonus(Lane.Back));
            BattleRules.SetV2(false);
            StringAssert.Contains("Resource", BattleFormationV3Layout.LaneBonus(Lane.Back)); StringAssert.DoesNotContain("Energy", BattleFormationV3Layout.LaneBonus(Lane.Back));
        }

        // ---------------- spells ----------------

        [Test]
        public void TheSpellFigures_AreCooldownSeconds_NeverEnergy_AndTheTooltipSaysSo()
        {
            BattleRules.SetV2(true);
            Assert.AreEqual(45, BattleV2HudLogic.CooldownSeconds(10), "10 clashes = 45 seconds"); Assert.AreEqual(0, BattleV2HudLogic.CooldownSeconds(0));
            AvatarSpell firestorm = Spell("firestorm");
            Assert.AreEqual(SpellCooldowns.Table["firestorm"], BattleV2HudLogic.TotalClashes(firestorm));
            string ready = BattleV2HudLogic.SpellTooltip(firestorm, "Burn a lane.", "Target: an enemy lane");
            StringAssert.Contains("Cooldown: 45 seconds", ready); StringAssert.EndsWith("Ready", ready); StringAssert.DoesNotContain("Energy", ready); StringAssert.StartsWith(firestorm.Name, ready);
            firestorm.PutOnCooldown();
            Assert.AreEqual(SpellCooldowns.Table["firestorm"], firestorm.CooldownRemaining);
            Assert.AreEqual(1f, BattleV2HudLogic.CooldownFill(firestorm), 0.0001f, "just cast: a full ring"); Assert.AreEqual("45s", BattleV2HudLogic.RemainingSecondsText(firestorm));
            StringAssert.EndsWith("Cooling Down", BattleV2HudLogic.SpellTooltip(firestorm, "Burn a lane.", "Target: an enemy lane"));
            for (int i = 0; i < 5; i++) firestorm.TickCooldown();
            Assert.AreEqual(0.5f, BattleV2HudLogic.CooldownFill(firestorm), 0.0001f); Assert.AreEqual("23s", BattleV2HudLogic.RemainingSecondsText(firestorm), "5 clashes left = 22.5 s, shown rounded up");
            for (int i = 0; i < 5; i++) firestorm.TickCooldown();
            Assert.AreEqual(0f, BattleV2HudLogic.CooldownFill(firestorm)); Assert.AreEqual(string.Empty, BattleV2HudLogic.RemainingSecondsText(firestorm));
            string reason = GameBootstrap.V2RejectText(firestorm, SpellAffordability.SpellCastRejectReason.OnCooldown, 0);
            Assert.IsFalse(reason.Contains("tick"), "the V2 reject text is in seconds");
        }

        // ---------------- speed ----------------

        [Test]
        public void TheSpeedControl_ShowsX1ActiveAndX2Locked_UntilTheFirstCompletedBattle_NotAsPaid()
        {
            Assert.IsTrue(BattleV2HudLogic.SpeedX2Locked(false)); Assert.IsFalse(BattleV2HudLogic.SpeedX2Locked(true));
            string locked = BattleV2HudLogic.SpeedLabel(1, true);
            StringAssert.Contains("x1", locked); StringAssert.Contains("LOCKED", locked); StringAssert.Contains("x2", locked);
            foreach (string text in new[] { locked, BattleV2HudLogic.SpeedLockedTip() }) { StringAssert.DoesNotContain("Gem", text); StringAssert.DoesNotContain("VIP", text); StringAssert.DoesNotContain("$", text); }
            Assert.AreEqual("SPEED x2", BattleV2HudLogic.SpeedLabel(2, false)); Assert.AreEqual("SPEED x1", BattleV2HudLogic.SpeedLabel(1, false));
        }

        // ---------------- the DONE ring ----------------

        [Test]
        public void TheDoneRing_DrainsAndFadesOverTheTenSecondTimeout()
        {
            Assert.AreEqual(1f, BattleV2HudLogic.DoneRingFill(0f, 10f)); Assert.AreEqual(0.5f, BattleV2HudLogic.DoneRingFill(5f, 10f), 0.0001f); Assert.AreEqual(0f, BattleV2HudLogic.DoneRingFill(12f, 10f)); Assert.AreEqual(0f, BattleV2HudLogic.DoneRingFill(1f, 0f));
            Assert.Greater(BattleV2HudLogic.DoneRingAlpha(0f, 10f), BattleV2HudLogic.DoneRingAlpha(5f, 10f)); Assert.Greater(BattleV2HudLogic.DoneRingAlpha(5f, 10f), BattleV2HudLogic.DoneRingAlpha(10f, 10f));
            Assert.Greater(BattleV2HudLogic.DoneRingAlpha(10f, 10f), 0f, "the ring fades, it does not vanish before the hold ends");
            Assert.AreEqual(10f, ReinforcementHold.SafetyTimeoutSeconds, "the 10 s safety timeout the ring shows");
        }

        // ---------------- the bootstrap: classic unchanged, V2 wired ----------------

        private GameBootstrap Bootstrap(string name)
        {
            var go = new GameObject(name); _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>(); bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate)) _spawned.Add(candidate);
            return bootstrap;
        }

        private static void StartCombat(GameBootstrap bootstrap)
        {
            BattleController c = bootstrap.Battle;
            Card card = Card.FromData(new CardData { id = "v2_hud_card", name = "V2 HUD Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
            var economy = new BattleController.MatchEconomy(20, 20, 100000);
            c.StartMatch(new List<Card> { card }, new List<Card> { card }, economy, economy, equippedSpellIds: new[] { "firestorm" });
            c.DealFormationHand(c.PlayerState); c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand.First(), Lane.Front)); Assert.IsTrue(c.ConfirmFormation());
        }

        [Test]
        public void TheClassicHud_IsUntouched_WhenV2IsOff_NoV2WidgetIsBuilt()
        {
            GameBootstrap bootstrap = Bootstrap("V2Hud_ClassicBootstrap");
            StartCombat(bootstrap); bootstrap.RefreshAllForTests();
            Assert.IsFalse(bootstrap.V2HudForTests); Assert.IsNull(bootstrap.V2TimelineForTests, "no V2 timeline outside Battle V2");
        }

        [Test]
        public void UnderV2_TheBootstrapBuildsTheTimeline_TheResourceLabel_AndNoEnergyCostDots()
        {
            GameBootstrap bootstrap = Bootstrap("V2Hud_V2Bootstrap");
            BattleRules.SetV2(true);
            StartCombat(bootstrap); bootstrap.Battle.AdvanceCombatTick(); bootstrap.RefreshAllForTests();
            Assert.IsTrue(bootstrap.V2HudForTests); Assert.IsNotNull(bootstrap.V2TimelineForTests, "the V2 timeline is built");
            Assert.AreEqual(5, bootstrap.V2TimelineForTests.MarkerCount); Assert.AreEqual("CLASH 1/40", bootstrap.V2TimelineForTests.CounterTextForTests);
            Assert.IsNotNull(bootstrap.V2ResourceLabelForTests); StringAssert.StartsWith("RESOURCE ", bootstrap.V2ResourceLabelForTests.text); StringAssert.DoesNotContain("Energy", bootstrap.V2ResourceLabelForTests.text);
            for (int pip = 0; pip < 5; pip++) if (bootstrap.ArenaViewForTests.SpellPips[0, pip] != null) Assert.IsFalse(bootstrap.ArenaViewForTests.SpellPips[0, pip].enabled, "no Energy cost dot");
            Assert.IsNotNull(bootstrap.V2SpellLockOverlaysForTests[0], "the global-lock overlay exists, apart from the cooldown ring");
            Assert.IsTrue(bootstrap.Battle.TryCastSpell(0, Lane.Front, out _)); bootstrap.RefreshAllForTests();
            Assert.IsTrue(bootstrap.ArenaViewForTests.SpellSweep[0].enabled, "the cooldown ring is up after the cast"); Assert.AreEqual(1f, bootstrap.ArenaViewForTests.SpellSweep[0].fillAmount, 0.0001f);
            Assert.AreEqual("45s", bootstrap.ArenaViewForTests.SpellLabels[0].text, "the seconds left");
        }

        // ---------------- fonts and keys ----------------

        [Test]
        public void GameBootstrap_HasNoBuiltInFontReferenceLeft()
        {
            string source = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/GameBootstrap.cs"));
            StringAssert.DoesNotContain("GetBuiltinResource<Font>", source);
            StringAssert.DoesNotContain("LegacyRuntime.ttf", source);
        }

        [Test]
        public void TheNewKeys_AreInEnJson_WithEnglishDefaults_AndNoKeyIsDuplicated()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Localization/en.json"));
            var file = JsonUtility.FromJson<KeyFile>(json);
            Assert.IsNotNull(file); var keys = file.entries.Select(e => e.k).ToList();
            Assert.AreEqual(keys.Count, keys.Distinct().Count(), "no duplicate key");
            foreach (string key in new[] { "battle.v2.clash", "battle.v2.combat_time", "battle.v2.player_holds", "battle.v2.reinforcement_available", "battle.v2.resource", "battle.v2.cooldown_seconds", "battle.v2.cooling_down", "battle.v2.ready", "battle.v2.back_rule", "battle.v2.back_caption", "battle.v2.speed_locked", "battle.v2.speed_locked_tip" })
                CollectionAssert.Contains(keys, key);
        }

        [System.Serializable] private class KeyEntry { public string k; public string v; }
        [System.Serializable] private class KeyFile { public KeyEntry[] entries; }
    }
}
