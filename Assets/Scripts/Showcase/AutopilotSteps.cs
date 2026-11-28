using System;
using System.Collections.Generic;
using System.Globalization;

namespace MyriadOfDragons.Showcase
{
    /// <summary>
    /// CR-465: the step language of the autopilot routes and the three capture routes (battle_clash_strong, battle_victory, shop_single_sigil). Plain data and plain functions (no Unity objects), so EditMode can check every route; the player-side code that RUNS the steps is in PilotRuntimeLoader.AutopilotHost.
    /// Dev / capture builds only: this assembly is Editor and Windows standalone, never Android or a store build.
    /// Steps: "c:A|B" click the first button that exists (route fails if none); "?:A|B" the same but optional; "x:X,Y" click a 1920x1080 pixel; "?x:X,Y" optional pixel click; "w:N" wait N seconds; "u:NAME:N" wait up to N seconds for an active object;
    /// "a:NAME" a dev action (autoformation, start, weak_enemy); "s:NAME" a screenshot shots\NAME.png; "tk:NAME:N:FRAMES" wait until clash tick N+1 has resolved, step FRAMES frames of 50 ms (fixed time step), then shoot NAME.png.
    /// </summary>
    /// <summary>CR-489: what the command line asks of the autopilot. <c>-autopilot [file]</c> runs a script (default autopilot.txt next to the exe; a relative file is looked for next to the exe first, then as given); <c>-autopilot-route NAME</c> runs one named route and quits.</summary>
    public readonly struct AutopilotRequest
    {
        public readonly bool On; public readonly string ScriptFile, Route;
        public AutopilotRequest(bool on, string scriptFile, string route) { On = on; ScriptFile = scriptFile; Route = route; }
        public string Describe() => !On ? "off" : Route != null ? "route " + Route : "script " + ScriptFile;
    }

    public static class AutopilotArgs
    {
        public static AutopilotRequest Parse(string[] args, string exeDir, System.Func<string, bool> exists)
        {
            bool on = false; string file = null, route = null;
            if (args != null)
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i] ?? string.Empty;
                    bool hasNext = i + 1 < args.Length && args[i + 1] != null && !args[i + 1].StartsWith("-");
                    if (string.Equals(a, "-autopilot", StringComparison.OrdinalIgnoreCase)) { on = true; if (hasNext) file = args[i + 1]; }
                    else if (string.Equals(a, "-autopilot-route", StringComparison.OrdinalIgnoreCase) && hasNext) { on = true; route = args[i + 1]; }
                }
            if (!on) return new AutopilotRequest(false, null, null);
            string dir = exeDir ?? string.Empty;
            if (string.IsNullOrEmpty(file)) file = System.IO.Path.Combine(dir, "autopilot.txt");
            else if (!System.IO.Path.IsPathRooted(file) && exists != null && exists(System.IO.Path.Combine(dir, file))) file = System.IO.Path.Combine(dir, file);
            return new AutopilotRequest(true, file, route);
        }

        /// <summary>The script a named route stands for: the route, then quit.</summary>
        public static string[] ScriptFor(string route) => new[] { "route " + route, "quit" };
    }

    public static class AutopilotSteps
    {
        public enum Kind { Wait, Until, Click, OptionalClick, PixelClick, OptionalPixelClick, Action, Shot, TickShot, Unknown }

        public static Kind Classify(string step)
        {
            if (string.IsNullOrEmpty(step)) return Kind.Unknown;
            if (step.StartsWith("w:")) return Kind.Wait;
            if (step.StartsWith("u:")) return Kind.Until;
            if (step.StartsWith("c:")) return Kind.Click;
            if (step.StartsWith("?:")) return Kind.OptionalClick;
            if (step.StartsWith("x:")) return Kind.PixelClick;
            if (step.StartsWith("?x:")) return Kind.OptionalPixelClick;
            if (step.StartsWith("a:")) return Kind.Action;
            if (step.StartsWith("s:")) return Kind.Shot;
            if (step.StartsWith("tk:")) return Kind.TickShot;
            return Kind.Unknown;
        }

        /// <summary>"tk:NAME:N:FRAMES": name, the zero-based tick index N and the frames to advance after that tick resolved.</summary>
        public static bool ParseTickShot(string step, out string name, out int tick, out int frames)
        {
            name = null; tick = 0; frames = 0;
            if (Classify(step) != Kind.TickShot) return false;
            string[] p = step.Substring(3).Split(':');
            if (p.Length != 3 || p[0].Length == 0) return false;
            name = p[0];
            return int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out tick) && tick >= 0 && int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frames) && frames >= 0;
        }

        /// <summary>The control tick count the controller must have reached for "tk:NAME:N:..." (tick N is the (N+1)-th resolved one).</summary>
        public static int TicksNeeded(int tick) => tick + 1;

        /// <summary>The fixed capture step: 20 fps = 50 ms per frame.</summary>
        public const int CaptureFps = 20;

        // ------------------------------------------------------------------ the routes
        /// <summary>Boot to the Home on a fresh OR seeded profile without a hand click: wait for the landing CONTINUE and press it, then any further CONTINUE (age / terms gate).</summary>
        public const string Boot = "u:Btn_Decline:20|?:Btn_Decline|w:3|u:Btn_Continue:45|?:Btn_Continue|w:4|?:Btn_Decline|?:Btn_Continue|w:6";      // CR-471: the PRIVACY CHOICES screen first (ConsentPresenter: Btn_Decline, optional), then the landing CONTINUE
        /// <summary>The Deck's AUTO-FILL BY STATS result (Btn_Recommended), saved (Btn_Confirm), then back out of the deck builder and the collection.</summary>
        public const string DeckAutoFill = "c:Nav_Cards|Pillar_1_CARDS|w:4|c:OpenDeckBuilderButton|w:3|c:Btn_Recommended|w:2|?:Btn_Confirm|w:2|c:Btn_Back_Rail|w:3|?:BackButton|w:3";      // CR-471: the real names: the deck builder's Back is Btn_Back_Rail, the collection's is BackButton
        /// <summary>The lowest open Campaign stage, 1-1: the story map, big stage 1, its first stage row, LAUNCH, skip the story cinematic if one plays. Needs a profile that finished the tutorial (a fresh profile gets the guided tutorial battle instead: use route battle_clash).</summary>
        public const string LaunchStage11 = "c:Nav_Story|Pillar_0_STORY|w:4|c:StageNode_1-1|Stage_1-1|w:3|c:Btn_Launch|w:5|?:Btn_Skip|w:6";      // CR-471: the capture build opens the FLAT chapter map (StageNode_1-1, then the detail sheet Btn_Launch), not the two-level BigStage view
        /// <summary>The same formation the player gets from AUTO FORMATION, a screenshot of the placing screen, then START BATTLE.</summary>
        public const string PlaceAndStart = "a:autoformation|w:2|s:battle_placing|a:start|w:0.5";
        public const string ClashShots = "tk:battle_clash_t0:0:8|tk:battle_clash_t1:1:8|tk:battle_clash_t2:2:8|tk:battle_clash_t3:3:8";      // CR-471: stage 1-1 with the strongest deck ends after 4 ticks (Match Ended, Ticks: 4): t0 to t3

        public static string[] BattleClashStrong() => Normalise(Split(Boot + "|" + DeckAutoFill + "|" + LaunchStage11 + "|" + PlaceAndStart + "|" + ClashShots)).ToArray();
        public const string BattleClashStrongExpect = "tick:4";

        public static string[] BattleVictory() => Normalise(Split(Boot + "|" + DeckAutoFill + "|" + LaunchStage11 + "|" + PlaceAndStart + "|u:ResultOverlay:150|w:3|s:battle_victory")).ToArray();
        public const string BattleVictoryExpect = "o:ResultOverlay";

        /// <summary>Shop, Card Packs tab, the first pack (Single Sigil): its odds window shows the pity note.</summary>
        public static string[] ShopSingleSigil() => Normalise(Split(Boot + "|c:RailHit_SHOP|w:4|c:TabPlateV2_1|w:3|s:shop_single_sigil")).ToArray();
        public const string ShopSingleSigilExpect = "key:shoppresenter.single_sigil_pity_note";      // CR-471: compared through the string table, so the route passes in any language (the capture profile is Korean); Single Sigil is the pack selected by default, a tap on the pack opens the odds popup instead

        /// <summary>CR-480: one clash on stage 1-1 saved as six frames 0.4 s apart (battle_motion_0..5.png), so the lunge, flash, numbers and shake can be seen. Real time, not the fixed capture step.</summary>
        public static string[] BattleMotion() => Normalise(Split(Boot + "|" + DeckAutoFill + "|" + LaunchStage11 + "|" + PlaceAndStart + "|s:battle_motion_0|w:0.4|s:battle_motion_1|w:0.4|s:battle_motion_2|w:0.4|s:battle_motion_3|w:0.4|s:battle_motion_4|w:0.4|s:battle_motion_5")).ToArray();

        /// <summary>CR-476: four frames of the Home one second apart (the weather, the smoke, the sway: MT compares them to prove motion). The shots are home_motion_0..3.png.</summary>
        public static string[] HomeMotion() => Normalise(Split(Boot + "|s:home_motion_0|w:1|s:home_motion_1|w:1|s:home_motion_2|w:1|s:home_motion_3")).ToArray();
        /// <summary>CR-476: tap one building body on the 3D Home (the dev action projects a building to the screen and taps that pixel, the real ray pick) and save the frame after it.</summary>
        public static string[] HomeTapBuilding() => Normalise(Split(Boot + "|s:home_tap_building_before|a:home_tap_building|w:3")).ToArray();
        /// <summary>CR-476: tap one timer / UPGRADE bubble when the profile has one (the action logs and does nothing when there is none) and save the frame after it.</summary>
        public static string[] HomeTapBubble() => Normalise(Split(Boot + "|s:home_tap_bubble_before|a:home_tap_bubble|w:3")).ToArray();
        /// <summary>The three Home routes only need the Home to be up; the PNGs are the proof.</summary>
        public const string HomeRouteExpect = "none:";

        private static string[] Split(string s) => s.Split('|');

        /// <summary>The steps of a route that were not split correctly: a step that begins a kind of its own ("c:A" then "Pillar_1_CARDS" after the |) is rejoined here, because click alternatives are also separated by '|'.</summary>
        public static List<string> Normalise(string[] raw)
        {
            var result = new List<string>();
            foreach (string s in raw)
            {
                if (s.Length == 0) continue;
                if (Classify(s) == Kind.Unknown && result.Count > 0) result[result.Count - 1] += "|" + s; else result.Add(s);
            }
            return result;
        }
    }
}
