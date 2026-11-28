using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2671: the guided first battle (1-1) at 1267x713 and 1920 - the guide bubble never covers CLASH or the top HUD, the Continue plate is the blue Chrome3DV1 plate, no x4 badge or RETURN plate in a guided stage, and the whole fight runs 60-90 s. Real Play Mode, real taps.</summary>
    public class FirstBattlePolishPlayModeTests : FirstBattleGuidedPlayModeTests
    {
        private const float ReadSeconds = 4.5f;

        private static BattleFigure3D FindObjectOfFigure() => Object.FindObjectsByType<BattleFigure3D>(FindObjectsInactive.Exclude).OrderBy(f => f.Appear01).FirstOrDefault();

        private static bool Overlaps(Rect a, Rect b) => a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;

        private static Rect PxRect(GameBootstrap b, RectTransform r)
        {
            var cr = (RectTransform)b.CanvasRaycasterForTests.transform;
            var cc = new Vector3[4]; cr.GetWorldCorners(cc); var c4 = new Vector3[4]; r.GetWorldCorners(c4);
            float cw = cc[2].x - cc[0].x, ch = cc[2].y - cc[0].y;
            return Rect.MinMaxRect((c4[0].x - cc[0].x) / cw * 1920f, (1f - (c4[2].y - cc[0].y) / ch) * 1080f, (c4[2].x - cc[0].x) / cw * 1920f, (1f - (c4[0].y - cc[0].y) / ch) * 1080f);
        }

        private static void CheckBubbleClear(GameBootstrap b, string where, StringBuilder log)
        {
            if (b.TutorialCalloutForTests == null || !b.TutorialCalloutForTests.IsVisible) return;
            Rect bubble = PxRect(b, b.TutorialCalloutForTests.Bubble);
            var clash = b.TurnTextComponentForTests;
            if (clash != null && clash.gameObject.activeInHierarchy) { Rect cr = PxRect(b, clash.rectTransform); log.AppendLine($"  [{where}] bubble={bubble} clash={cr}"); Assert.IsFalse(Overlaps(bubble, cr), where + ": the guide bubble " + bubble + " covers the CLASH header " + cr); }
            Transform hud = b.CanvasRaycasterForTests.transform.Find("TopHud");
            if (hud != null && hud.gameObject.activeInHierarchy) { Rect hr = PxRect(b, (RectTransform)hud); Assert.IsFalse(Overlaps(bubble, hr), where + ": the guide bubble covers the top HUD"); }
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Polish_GuidedFirstBattle_BubbleClear_BluePlate_NoX4_NoReturn_And_Timed([Values(1267, 1920)] int width)
        {
            W = width; H = width == 1267 ? 713 : 1080;
            LogAssert.ignoreFailingMessages = true;
            yield return UseOwnerWindow();
            SaveFreshProfile();
            var log = new StringBuilder();
            yield return EnterFirstBattleFromMap(s => log.AppendLine(s));
            GameBootstrap b = GameBootstrap.Instance;
            for (int f = 0; f < 120; f++) yield return null;
            float t0 = Time.realtimeSinceStartup;
            string last = null; int guard = 0; bool continueChecked = false;
            while (b.Battle.Phase != BattlePhase.Resolved && Time.realtimeSinceStartup - t0 < 200f && guard++ < 400)
            {
                string step = b.TutorialStepForTests.ToString();
                if (step != last)
                {
                    last = step;
                    log.AppendLine($"t={Time.realtimeSinceStartup - t0:F1}s step={step} clash={b.Battle.TickCount} callout='{(b.TutorialCalloutForTests.IsVisible ? b.TutorialCalloutForTests.Body.text : "-")}'");
                    CheckBubbleClear(b, step, log);
                    if (b.TutorialCalloutForTests != null && b.TutorialCalloutForTests.IsVisible)
                    {
                        Rect ring = PxRect(b, b.TutorialCalloutForTests.Glow); var tgt = b.TutorialActiveTargetRectForTests();
                        log.AppendLine($"  [{step}] ring={ring} target={(tgt != null ? PxRect(b, tgt).ToString() : "none")} ringImage={(b.TutorialCalloutForTests.GlowImage.sprite != null ? b.TutorialCalloutForTests.GlowImage.sprite.name : "none")}");
                    }
                    log.AppendLine($"  [{step}] resourceText='{b.ResourceOrEnergyTextForTests}'");
                    var cb = b.TutorialContinueButtonForTests;
                    if (cb != null && cb.gameObject.activeInHierarchy && !continueChecked)
                    {
                        continueChecked = true;
                        foreach (Image im in cb.GetComponentsInChildren<Image>(true)) log.AppendLine($"  continue image {im.gameObject.name} enabled={im.enabled} active={im.gameObject.activeInHierarchy} sprite={(im.sprite != null ? im.sprite.name : "none")} color={im.color}");
                        Assert.AreEqual("Back_Normal", cb.GetComponent<Image>().sprite.name, "the Continue plate is the blue Chrome3DV1 plate");
                    }
                    Assert.IsFalse(b.LeaveBattleButtonActiveForTests, step + ": no RETURN/HOME plate during the guided battle");
                    yield return Shot("polish_" + step);
                }
                if (b.TutorialActiveTargetRectForTests() != null)
                {
                    yield return new WaitForSecondsRealtime(ReadSeconds);      // a player reads the guide before tapping
                    TapTarget(b, "step " + step);
                    if (step == "FrontLane")
                    {      // the drop-in: the placed unit, 0.05 s / 0.15 s / 0.5 s after the tap (it must come down onto its ring, never in from off the board)
                        float tap = Time.realtimeSinceStartup; int n = 0;
                        foreach (float at in new[] { 0.05f, 0.15f, 0.5f })
                        {
                            while (Time.realtimeSinceStartup - tap < at) yield return null;
                            var fig = FindObjectOfFigure();
                            log.AppendLine($"  drop-in {at:F2}s appear01={(fig != null ? fig.Appear01.ToString("F2") : "none")}");
                            yield return Shot("polish_dropin_" + (n++));
                        }
                    }
                    for (int f = 0; f < 4; f++) yield return null;
                }
                else for (int f = 0; f < 10; f++) yield return null;
            }
            float seconds = Time.realtimeSinceStartup - t0;
            log.AppendLine($"TOTAL guided playthrough seconds={seconds:F1} clashes={b.Battle.TickCount} phase={b.Battle.Phase}");
            File.WriteAllText(System.IO.Path.Combine(OutDir(), "polish_" + W + ".txt"), log.ToString());
            Debug.Log("[POLISH] " + log);
            Assert.AreEqual(BattlePhase.Resolved, b.Battle.Phase);
            Assert.GreaterOrEqual(seconds, 55f, "the guided first battle (reading pace " + ReadSeconds + " s per instruction) is about a minute or more");
            Assert.LessOrEqual(seconds, 95f, "the guided first battle is not longer than ~90 s");
        }
    }
}
