using System;
using System.Collections;
using System.Reflection;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-360b (CR owns the Battle steps of the smoke route): Home > Campaign map > stage > PLAY > placing > AUTO FORMATION > confirm > combat > result > Home. Every press is a real EventSystem click
    /// (the same hit test as the other steps); every stage logs [Smoke] PASS / FAIL with the reason and the [Battle] state, so a blank sky names the step it happened at.</summary>
    public sealed partial class SmokeRoute
    {
        public const float BattleCombatTimeoutSeconds = 180f;

        private static string BattleState()
        {
            GameBootstrap b = GameBootstrap.Instance;
            if (b == null) return "GameBootstrap.Instance is null";
            GameObject canvas = GameObject.Find("Canvas");
            return "battleCanvasVisible=" + b.BattleCanvasVisibleForTests + ", phase=" + (b.Battle != null ? b.Battle.Phase.ToString() : "no controller") + ", visibleGraphics=" + (canvas != null ? VisibleGraphics(canvas).ToString() : "no Canvas");
        }

        private static GameObject BattleCanvas()
        {
            GameBootstrap b = GameBootstrap.Instance;
            if (b == null || !b.BattleCanvasVisibleForTests) return null;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c != null && c.name == "Canvas" && c.transform.Find("BattlePresentationRoot") != null) return c.gameObject;
            return null;
        }

        private static Button FindByLabelOrName(GameObject root, params string[] needles)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(false))
            {
                if (!b.interactable || !b.gameObject.activeInHierarchy) continue;
                string n = b.name.ToLowerInvariant();
                Text t = b.GetComponentInChildren<Text>(false); string label = t != null ? t.text.ToLowerInvariant() : string.Empty;
                foreach (string needle in needles) if (n.Contains(needle) || label.Contains(needle)) return b;
            }
            return null;
        }

        private IEnumerator BattleSteps()
        {
            // 1) Home > Campaign map
            MethodInfo open = FindByName("OpenStoryCampaign", 0);
            if (open == null) { Report("battle: campaign", false, "no HomePagePresenter.OpenStoryCampaign"); yield break; }
            try { open.Invoke(_home, BindingFlags.OptionalParamBinding | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[0], null); }
            catch (Exception e) { Report("battle: campaign", false, "opening threw " + (e.InnerException ?? e).Message); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            GameObject map = null; float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < until && (map = ActiveCanvas(new[] { "CampaignMapCanvas" })) == null) yield return null;
            if (map == null || VisibleGraphics(map) < MinVisibleGraphics) { Report("battle: campaign", false, "the Campaign map is not shown (" + (map == null ? "no canvas" : VisibleGraphics(map) + " graphics") + ")"); yield break; }
            Report("battle: campaign", true, VisibleGraphics(map) + " visible graphics");

            // 2) a stage node (CR-363 names them Stage_<id>; the older map names its pedestals BigStage_<n>), then PLAY in the stage popup
            Button node = FindByLabelOrName(map, "stage_1-1", "stage_1_1", "bigstage_1");
            if (node == null) foreach (Button b in map.GetComponentsInChildren<Button>(false)) if (b != null && b.name.StartsWith("Stage_", StringComparison.Ordinal)) { node = b; break; }      // CC13: the review profile sits at chapter 10, so the first stage node is Stage_10-1
            if (node == null) { Report("battle: stage", false, "no stage node (Stage_1-1 / BigStage_1) on the Campaign map"); yield break; }
            string why = ClickReal(node, out _);
            if (why != null) { Report("battle: stage", false, "press " + PathOf(node.transform) + ": " + why); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            Report("battle: stage", true, "pressed " + node.name);

            Button play = null; until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < until && (play = FindByLabelOrName(map != null && map.activeInHierarchy ? map : GameObject.Find("CampaignMapCanvas") ?? map, "btn_play", "launch battle", "play")) == null) yield return null;
            if (play == null) { Report("battle: PLAY", false, "no PLAY / Launch Battle button after the stage was pressed"); yield break; }
            why = ClickReal(play, out _);
            if (why != null) { Report("battle: PLAY", false, "press " + PathOf(play.transform) + ": " + why); yield break; }
            Report("battle: PLAY", true, "pressed " + play.name);

            // 2b) CR-360c: a stage may open its Story first. Press the story's SKIP until it closes (at most 10 presses); only then wait for the Battle canvas.
            int storyPresses = 0;
            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                GameObject story = GameObject.Find("StoryCanvas");
                if (story == null || !story.activeInHierarchy) break;
                Button skip = FindByLabelOrName(story, "skip");
                if (skip == null) skip = FindByLabelOrName(story, "next", "continue");
                if (skip == null) break;
                ClickReal(skip, out _); storyPresses++;
            }
            if (storyPresses > 0) Report("battle: story", GameObject.Find("StoryCanvas") == null, storyPresses + " press(es) on SKIP; the story is " + (GameObject.Find("StoryCanvas") == null ? "closed" : "STILL OPEN"));

            // 3) the placing screen: the Battle canvas is active and drawn
            GameObject battle = null; until = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < until && (battle = BattleCanvas()) == null) yield return null;
            yield return new WaitForSecondsRealtime(1.0f);
            if (battle == null)
            {
                GameObject stillStory = GameObject.Find("StoryCanvas");
                if (stillStory != null && stillStory.activeInHierarchy) { Report("battle: placing", false, "the Story overlay is still open (not a blank sky): its SKIP did not close it (" + BattleState() + ")"); yield break; }
                Report("battle: placing", false, "the Battle canvas never appeared and no Story is open (" + BattleState() + "): this is the blank sky"); yield break;
            }
            int drawn = VisibleGraphics(battle);
            if (drawn < 12) { Report("battle: placing", false, "the Battle canvas is active with only " + drawn + " visible graphics (" + BattleState() + ")"); yield break; }
            GameBootstrap boot = GameBootstrap.Instance;
            if (boot.Battle == null || boot.Battle.Phase != BattlePhase.Formation) { Report("battle: placing", false, "expected the Formation phase (" + BattleState() + ")"); yield break; }
            Report("battle: placing", true, BattleState());

            // 4) AUTO FORMATION, a real click, then at least one unit stands on the board
            Button auto = FindByLabelOrName(battle, "auto formation");
            if (auto == null)
            {
                // The control is hidden by design once any lane holds a unit (the board is already filled); the confirm step below proves the board is usable.
                bool filled = boot.PrimaryActionButtonForTests != null && boot.PrimaryActionButtonForTests.interactable;
                Report("battle: AUTO FORMATION", filled, filled ? "button hidden because the board is already filled; START BATTLE is ready" : "no AUTO FORMATION button and START BATTLE is not ready");
            }
            else
            {
                why = ClickReal(auto, out _);
                if (why != null) Report("battle: AUTO FORMATION", false, "press: " + why);
                else { yield return new WaitForSecondsRealtime(SettleSeconds); Report("battle: AUTO FORMATION", true, "pressed; " + BattleState()); }
            }

            // 5) confirm (START BATTLE) and wait for combat
            Button confirm = boot.PrimaryActionButtonForTests;
            if (confirm == null || !confirm.interactable) { Report("battle: confirm", false, "the confirm button is missing or not interactable after AUTO FORMATION"); yield break; }
            why = ClickReal(confirm, out _);
            if (why != null) { Report("battle: confirm", false, "press: " + why); yield break; }
            until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until && boot.Battle.Phase == BattlePhase.Formation) yield return null;
            if (boot.Battle.Phase == BattlePhase.Formation) { Report("battle: combat", false, "combat did not start 10 s after confirm (" + BattleState() + ")"); yield break; }
            Report("battle: combat", true, "started; " + BattleState());

            // 6) the result screen (combat runs by itself; it is faster with the speed toggle when one exists)
            until = Time.realtimeSinceStartup + BattleCombatTimeoutSeconds;
            GameObject result = null;
            while (Time.realtimeSinceStartup < until)
            {
                result = GameObject.Find("ResultOverlay");
                if (result != null && result.activeInHierarchy && boot.Battle.Phase == BattlePhase.Resolved) break;
                result = null; yield return null;
            }
            if (result == null) { Report("battle: result", false, "no result screen " + (int)BattleCombatTimeoutSeconds + " s after combat started (" + BattleState() + ")"); yield break; }
            yield return new WaitForSecondsRealtime(1.5f);
            Report("battle: result", true, VisibleGraphics(result) + " visible graphics");

            // 7) the result's way out (a level-up popup first, when there is one), then Home
            for (int i = 0; i < 3; i++)
            {
                Button cont = FindByLabelOrName(result, "continue");
                if (cont == null) break;
                ClickReal(cont, out _); yield return new WaitForSecondsRealtime(SettleSeconds);
            }
            Button home = FindByLabelOrName(result, "home", "campaign map", "return");
            if (home == null) { Report("battle: back to Home", false, "no HOME / CAMPAIGN MAP button on the result screen"); yield break; }
            why = ClickReal(home, out _);
            if (why != null) { Report("battle: back to Home", false, "press " + PathOf(home.transform) + ": " + why); }
            yield return new WaitForSecondsRealtime(1.5f);
            if (GameObject.Find("CampaignMapCanvas") != null && ActiveCanvas(new[] { "CampaignMapCanvas" }) != null)      // CAMPAIGN MAP lands on the map: its Back goes Home
            {
                Button back = FindBack(ActiveCanvas(new[] { "CampaignMapCanvas" }));
                if (back != null) { ClickReal(back, out _); yield return new WaitForSecondsRealtime(1.0f); }
            }
            if (!HomeShown()) { Report("battle: back to Home", false, "Home is not shown after the result (" + HomeState() + "; " + BattleState() + ")"); yield break; }
            Report("battle: back to Home", true, "Home is shown; battle canvas " + (boot.BattleCanvasVisibleForTests ? "STILL VISIBLE" : "hidden"));
        }
    }
}
