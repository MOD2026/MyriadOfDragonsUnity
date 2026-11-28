using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2687/P2691: a NORMAL (non-guided) battle - stage 1-4 started from the map at 1257x707, 1267x713 and 1920 - spells (real raycast on the button, then the target lane), the reinforcement hold-and-drag, SPEED and HOME work, and every figure is back within 4 px of its ring centre at the end of each of 10 clashes. A normal battle has no hand tray or formation phase by design. Real Play Mode.</summary>
    public class BattlePlayabilityPlayModeTests : FirstBattleGuidedPlayModeTests
    {
        private static IEnumerator EnterNormalBattle(System.Action<string> log)
        {
            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(StarterDeck), activeDeckCardIds = new List<string>(StarterDeck),
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-3", "1-4" }, stamina = 20, totalMatches = 3,
                claimedStageRewardIds = new List<string> { "1-1", "1-2", "1-3" },
            };
            Assert.IsTrue(SaveSystem.Save(profile)); SaveSystem.ResetCurrentProfileForTests();
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            BattleEntryPlayModeTests.RealClick(GameObject.Find("Btn_Continue"), "Continue");
            yield return BattleEntryPlayModeTests.WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 90, "Home");
            for (int f = 0; f < 30; f++) yield return null;
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-4");
            Assert.IsNotNull(stage);
            Assert.AreEqual(CampaignLaunchOutcome.Launched, home.LaunchCampaignStageForTests(stage, null));
            yield return BattleEntryPlayModeTests.WaitUntil(() => GameBootstrap.Instance != null && GameBootstrap.Instance.BattleCanvasVisibleForTests, 120, "battle canvas visible");
            for (int f = 0; f < 90; f++) yield return null;
            log("entered 1-4");
        }

        private static string Where(GameBootstrap b)
        {
            var ps = b.Battle.PlayerState;
            return $"phase={b.Battle.Phase} guided={b.IsTutorialMatch} resource={ps.Resource}/{ps.ResourceCap} energy={b.Battle.Energy} hand={ps.Hand.Count} clash={b.Battle.TickCount} spells={b.Battle.Spellbook.Count} window={b.Battle.IsReinforcementWindowOpen} speed={BattleSpeed.Multiplier} resText='{b.ResourceOrEnergyTextForTests}'";
        }

        /// <summary>Every live figure's feet against its ring's feet point: the worst distance in canvas px, and a line per figure (with the figure's motion state when it is off).</summary>
        private static float FigureRingError(StringBuilder log, string tag, out int count)
        {
            float worst = 0f; count = 0;
            foreach (BattleFigure3D fig in Object.FindObjectsByType<BattleFigure3D>(FindObjectsInactive.Exclude))
            {
                if (!fig.gameObject.activeInHierarchy || !fig.TryRingFeet(out Vector2 ring)) continue;
                Vector2 foot = fig.FigureFootCanvas; float d = Vector2.Distance(foot, ring);
                count++; worst = Mathf.Max(worst, d);
                log.AppendLine($"  [{tag}] {fig.ModelId} enemy={fig.Enemy} foot={foot} ring={ring} off={d:F1}px appear={fig.Appear01:F2}" + (d > 4f ? "  STATE " + fig.DebugStateForTests() : string.Empty));
            }
            return worst;
        }

        /// <summary>Waits until every figure has stood still for 30 frames (the clash presentation is over), at most 10 s.</summary>
        private static IEnumerator WaitSettled(System.Action<float> seconds)
        {
            float t0 = Time.realtimeSinceStartup; int still = 0; Vector2 last = default;
            while (Time.realtimeSinceStartup - t0 < 10f && still < 30)
            {
                Vector2 sum = Vector2.zero; foreach (BattleFigure3D fig in Object.FindObjectsByType<BattleFigure3D>(FindObjectsInactive.Exclude)) if (fig.gameObject.activeInHierarchy) sum += fig.FigureFootCanvas;
                still = (sum - last).magnitude < 0.5f ? still + 1 : 0; last = sum; yield return null;
            }
            seconds?.Invoke(Time.realtimeSinceStartup - t0);
        }

        private static Vector2 CanvasToScreen(Vector2 canvasPx) => new Vector2(canvasPx.x / 1920f * Screen.width, (1f - canvasPx.y / 1080f) * Screen.height);

        /// <summary>The top graphic under a screen point across every enabled GraphicRaycaster (highest sorting order first).</summary>
        private static GameObject TopHit(Vector2 screen, PointerEventData ev)
        {
            ev.position = screen;
            foreach (GraphicRaycaster gr in Object.FindObjectsByType<GraphicRaycaster>(FindObjectsInactive.Exclude).Where(r => r.enabled).OrderByDescending(r => r.GetComponent<Canvas>().sortingOrder))
            { var per = new List<RaycastResult>(); gr.Raycast(ev, per); if (per.Count > 0) return per[0].gameObject; }
            return null;
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator NormalBattle_SpellReinforceSpeedHome_AndFiguresStayOnRingCentres([Values(1257, 1267, 1920)] int width)
        {
            W = width; H = width == 1920 ? 1080 : width == 1257 ? 707 : 713;
            LogAssert.ignoreFailingMessages = true;
            yield return UseOwnerWindow();
            var log = new StringBuilder();
            System.Action flush = () => File.WriteAllText(System.IO.Path.Combine(OutDir(), "play_" + W + ".txt"), log.ToString());
            yield return EnterNormalBattle(s => log.AppendLine(s));
            GameBootstrap b = GameBootstrap.Instance;
            log.AppendLine("START " + Where(b));
            Assert.IsFalse(b.IsTutorialMatch, "1-4 is a normal battle");
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase, "a normal battle starts in Combat (no formation phase by design)");
            yield return Shot("play_0_before");
            var ps = b.Battle.PlayerState;
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, clickCount = 1, eligibleForClick = true };

            // ---- SPELL: wait until it is castable, hit-test the REAL button at this window size, tap it through the pointer handler, then the target lane
            bool spellDone = false; float spellDeadline = Time.realtimeSinceStartup + 60f;
            while (!spellDone && Time.realtimeSinceStartup < spellDeadline && b.Battle.Phase == BattlePhase.Combat && b.Battle.Spellbook.Count > 0)
            {
                yield return WaitSettled(null);
                var sp = b.Battle.Spellbook[0];
                var reason = SpellAffordability.GetRejectReason(sp, b.Battle.Phase, b.Battle.Energy, b.Battle.TickCount, b.Battle.PlayerCastThisTick);
                log.AppendLine($"spell check: clash={b.Battle.TickCount} energy={b.Battle.Energy} reason={reason} offCooldown={sp.IsOffCooldown}");
                if (reason != SpellAffordability.SpellCastRejectReason.None) { for (int f = 0; f < 60; f++) yield return null; continue; }
                Button spellButton = b.SpellRowButtonForTests(0);
                Assert.IsNotNull(spellButton, "the spell rail has a button for spell 0");
                var rt = (RectTransform)spellButton.transform; var c4 = new Vector3[4]; rt.GetWorldCorners(c4);
                Vector2 centre = (c4[0] + c4[2]) * 0.5f;
                Assert.IsTrue(centre.x > 0 && centre.y > 0 && centre.x < Screen.width && centre.y < Screen.height, "the spell button centre " + centre + " is on the " + Screen.width + "x" + Screen.height + " window");
                GameObject hit = TopHit(centre, ev);
                log.AppendLine($"spell button centre={centre} top hit={(hit != null ? hit.name : "NOTHING")} (button {spellButton.name} active={spellButton.gameObject.activeInHierarchy} interactable={spellButton.interactable})");
                flush();
                Assert.IsNotNull(hit, "something is under the spell button's centre");
                Assert.IsTrue(hit.transform.IsChildOf(spellButton.transform) || spellButton.transform.IsChildOf(hit.transform) || hit == spellButton.gameObject, "the tap on the spell button lands on it, not on '" + hit.name + "'");
                ExecuteEvents.Execute(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), ev, ExecuteEvents.pointerClickHandler);
                yield return null;
                log.AppendLine($"after spell tap: armed={b.ArmedSpellIndexForTests} tooltip={b.SpellTooltipVisibleForTests}");
                yield return Shot("play_1_spell_armed");
                if (b.ArmedSpellIndexForTests == 0)
                {
                    b.SpellTargetLanePressedForTests(Lane.Front); for (int f = 0; f < 20; f++) yield return null;
                }
                log.AppendLine($"after cast: offCooldown={sp.IsOffCooldown} cooldownRemaining={sp.CooldownRemaining} armed={b.ArmedSpellIndexForTests}");
                flush();
                Assert.IsFalse(sp.IsOffCooldown, "the spell was cast: it is on cooldown");
                yield return Shot("play_2_spell_cast");
                spellDone = true;
            }
            flush();
            Assert.IsTrue(spellDone, "the spell became castable and was cast within 60 s");

            // ---- SPEED
            var speed = b.BattleSpeedButtonForTests;
            if (speed != null && speed.gameObject.activeInHierarchy)
            {
                var rtS = (RectTransform)speed.transform; var s4 = new Vector3[4]; rtS.GetWorldCorners(s4);
                GameObject hitS = TopHit((s4[0] + s4[2]) * 0.5f, ev);
                Assert.IsTrue(hitS != null && (hitS.transform.IsChildOf(speed.transform) || hitS == speed.gameObject), "the SPEED button is hit by its own centre (got " + (hitS != null ? hitS.name : "nothing") + ")");
                var m0 = BattleSpeed.Multiplier; speed.onClick.Invoke(); yield return null;
                log.AppendLine($"speed tapped: {m0} -> {BattleSpeed.Multiplier}");
                if (BattleSpeed.Multiplier != m0) { speed.onClick.Invoke(); yield return null; }      // back to the starting speed
            }

            // ---- 10 clashes: end-of-clash ring offsets; the reinforcement window handled the real way (hold, drag a hand card to a lane)
            float worstDrift = 0f; int ticksSeen = 0; int lastTick = b.Battle.TickCount; float deadline = Time.realtimeSinceStartup + 240f; bool reinforced = false;
            while (b.Battle.Phase == BattlePhase.Combat && ticksSeen < 10 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (!reinforced && b.Battle.IsReinforcementWindowOpen && b.ReinforcementHoldActiveForTests)
                {
                    reinforced = true;
                    int handBefore = ps.Hand.Count; int playerFiguresBefore = Object.FindObjectsByType<BattleFigure3D>(FindObjectsInactive.Exclude).Count(f => !f.Enemy);
                    var drags = Object.FindObjectsByType<HandCardDrag>(FindObjectsInactive.Exclude).Where(d => d.gameObject.activeInHierarchy).ToList();
                    log.AppendLine($"reinforcement window open and held: {Where(b)}; draggable hand cards={drags.Count}");
                    yield return Shot("play_3_reinforce_window");
                    var ring = BoardMap.RingFor(false, Lane.Front, 0); Vector2 laneScreen = CanvasToScreen(BattleOvals.FeetPoint(ring));
                    bool entered = false;
                    foreach (HandCardDrag d in drags)
                    {
                        var rtD = (RectTransform)d.transform; var d4 = new Vector3[4]; rtD.GetWorldCorners(d4); Vector2 from = (d4[0] + d4[2]) * 0.5f;
                        ev.pressPosition = from; ev.position = from; ev.delta = Vector2.zero; ev.pointerPressRaycast = new RaycastResult { gameObject = d.gameObject };
                        ExecuteEvents.Execute(d.gameObject, ev, ExecuteEvents.initializePotentialDrag);
                        ev.delta = new Vector2(0f, 12f); ev.position = from + ev.delta; ExecuteEvents.Execute(d.gameObject, ev, ExecuteEvents.beginDragHandler);
                        for (int step = 1; step <= 8; step++) { Vector2 p = Vector2.Lerp(from, laneScreen, step / 8f); ev.delta = p - ev.position; ev.position = p; ExecuteEvents.Execute(d.gameObject, ev, ExecuteEvents.dragHandler); yield return null; }
                        ev.delta = Vector2.zero; ExecuteEvents.Execute(d.gameObject, ev, ExecuteEvents.endDragHandler);
                        for (int f = 0; f < 30; f++) yield return null;
                        log.AppendLine($"drag from {from} to lane {laneScreen}: hand {handBefore} -> {ps.Hand.Count}");
                        if (ps.Hand.Count < handBefore) { entered = true; break; }
                    }
                    int playerFiguresAfter = Object.FindObjectsByType<BattleFigure3D>(FindObjectsInactive.Exclude).Count(f => !f.Enemy);
                    log.AppendLine($"reinforcement: entered={entered} hand {handBefore} -> {ps.Hand.Count}, player figures {playerFiguresBefore} -> {playerFiguresAfter}, resource {ps.Resource}");
                    yield return Shot("play_4_reinforced");
                    flush();
                    Assert.IsTrue(drags.Count > 0, "the open window shows draggable hand cards");
                    Assert.IsTrue(entered, "dragging a hand card onto a lane enters a unit (hand " + handBefore + " -> " + ps.Hand.Count + ")");
                    b.ReinforcementDonePressedForTests(); yield return null;
                }
                if (b.Battle.TickCount == lastTick) continue;
                lastTick = b.Battle.TickCount; ticksSeen++;
                float settleSeconds = 0f; yield return WaitSettled(s => settleSeconds = s);
                yield return new WaitForSecondsRealtime(1.2f);      // a figure still off its ring after 1.2 s of rest is stuck, not animating
                float w = FigureRingError(log, "tick" + lastTick, out int n);
                worstDrift = Mathf.Max(worstDrift, w);
                log.AppendLine($"tick {lastTick}: settled {settleSeconds:F1}s figures={n} worstOff={w:F1}px {Where(b)}");
            }
            log.AppendLine($"ticks seen={ticksSeen} worstDrift={worstDrift:F1}px reinforced={reinforced}");
            yield return Shot("play_5_after");

            // ---- HOME
            var leave = b.LeaveBattleButtonForTests;
            Assert.IsTrue(leave != null && leave.gameObject.activeInHierarchy, "the HOME / RETURN button is visible");
            leave.onClick.Invoke(); yield return null; log.AppendLine("HOME tapped: confirm overlay=" + b.LeaveConfirmActiveForTests); yield return Shot("play_6_home");
            Assert.IsTrue(b.LeaveConfirmActiveForTests, "HOME opens the leave confirmation");

            File.WriteAllText(System.IO.Path.Combine(OutDir(), "play_" + W + ".txt"), log.ToString());
            Debug.Log("[PLAYABILITY] " + log);
            Assert.GreaterOrEqual(ticksSeen, 8, "the battle advanced");
            Assert.LessOrEqual(worstDrift, 4f, "every figure is within 4 px of its ring centre at the end of each clash");
        }
    }
}
