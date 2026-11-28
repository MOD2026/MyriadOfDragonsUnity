using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-597: the DEV-ONLY auto-tour. Launch option <c>-mod-tour &lt;outputDir&gt;</c> (optional <c>-mod-tour-hold &lt;seconds&gt;</c>, default 3, and <c>-mod-tour-only A,B,C</c>). It is honoured only in a development build,
    /// a MOD_DEMO_DATA build or a closed-test sandbox build (<see cref="Allowed"/>; BuildEnvironmentGuard itself is Editor-only, so the runtime test mirrors "beta / demo / dev"); in a store build the option is ignored.
    /// After the Terms page is accepted (the same Accept as a tap: it stores the device-only acceptance) and Home is built, it opens every target through the route a real tap uses, saves its own screenshot, logs
    /// "[MOD-TOUR] NN Name opened=... file=... openScreen=...", closes it with the screen's own Back button, checks the Home chrome and goes on. At the end: "[MOD-TOUR] DONE ok=n failed=n" and Application.Quit(0).
    /// It buys nothing, claims no reward and presses no destructive control; the only extras over a normal open are PlayerPrefs "how-to seen" flags for the Vanguard cards.
    /// </summary>
    public static class ModTour
    {
        public const string Option = "-mod-tour", BetaOption = "-tour-beta", HoldOption = "-mod-tour-hold", OnlyOption = "-mod-tour-only", LangOption = "-mod-lang";      // CR-644: -mod-lang <code> (ms, en, ja ...)
        public static string LangCode;
        private static bool _spriteExceptionLoggerInstalled;

        public static bool HasOption(string option)
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (string.Equals(a, option, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void LogTourDiagnostics()
        {
            Debug.Log("[FLAG] adaptive_enemy_hp=" + MyriadOfDragons.Metagame.ReleaseFlags.AdaptiveEnemyHpEnabled + " source=tour");
            if (_spriteExceptionLoggerInstalled) return;
            _spriteExceptionLoggerInstalled = true;
            Application.logMessageReceived += OnTourLogMessage;
        }

        private static void OnTourLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception && ((condition ?? string.Empty).IndexOf("Sprite.Create", System.StringComparison.OrdinalIgnoreCase) >= 0 || (stackTrace ?? string.Empty).IndexOf("Sprite.Create", System.StringComparison.OrdinalIgnoreCase) >= 0))
                Debug.Log("[TOUR] Sprite.Create exception: " + condition + "\n" + stackTrace);
        }

        /// <summary>Runtime test for "beta / demo / dev build" (never a store build).</summary>
        public static bool Allowed()
        {
#if MOD_DEMO_DATA
            return true;
#else
            return Debug.isDebugBuild || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled;
#endif
        }

        /// <summary>Pure parse of the command line: false when the option is absent. Plain data, no Unity objects.</summary>
        public static bool TryParse(string[] args, out string outputDir, out float hold, out HashSet<string> only)
        {
            outputDir = null; hold = 3f; only = null;
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, Option, System.StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) outputDir = args[i + 1];
                else if (string.Equals(a, HoldOption, System.StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hold);
                else if (string.Equals(a, OnlyOption, System.StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    only = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                    foreach (string n in args[i + 1].Split(',')) if (!string.IsNullOrWhiteSpace(n)) only.Add(n.Trim());
                }
            }
            for (int i = 0; i < args.Length - 1; i++) if (string.Equals(args[i], LangOption, System.StringComparison.OrdinalIgnoreCase)) LangCode = args[i + 1];      // CR-644
            if (hold < 0.5f) hold = 0.5f;
            return !string.IsNullOrEmpty(outputDir);
        }

        /// <summary>The tour order. A name starting "Building_" opens that building's detail.</summary>
        public static readonly string[] Targets =
        {
            "Home", "Quests", "Events", "Shop", "Chat", "WorldMap", StagePopupTarget, "GuildHall", "Story", "Cards", "Deck", "Formation", "Vanguard",
            "VeinRelay", "CommandCircuit", "Expedition", "WarRoom", "Spells", "Avatar", "Tavern", "BattlePass", "Settings",
            "Building_Castle", "Building_Barracks", "Building_Academy", "Building_Gate",
        };

        /// <summary>CR-1988 (P2304): the stage details popup on the campaign map (opened through the first stage node's own click).</summary>
        public const string StagePopupTarget = "StagePopup";
        /// <summary>CR-1988 (P2304): the battle HUD mid-combat with the reinforcement window open (file 98g_Battle_ReinforceOpen_ClashN). With -force-phone-layout the phone strip is in the frame.</summary>
        public const string BattleReinforceTarget = "BattleReinforce";
        /// <summary>The names -mod-tour-only accepts besides <see cref="Targets"/>: the battle routes run after the screens.</summary>
        public static readonly string[] BattleTargets = { "Battle", BattleReinforceTarget, "CircuitBattle" };

        /// <summary>True when a -mod-tour-only name is one the tour knows (case-insensitive): a screen of <see cref="Targets"/> or a battle route.</summary>
        public static bool IsKnownTarget(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string known in Targets) if (string.Equals(known, name, System.StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string battle in BattleTargets) if (string.Equals(battle, name, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The names of an -only set that the tour does not know (they would silently select nothing).</summary>
        public static List<string> UnknownTargets(HashSet<string> only)
        {
            var unknown = new List<string>();
            if (only != null) foreach (string name in only) if (!IsKnownTarget(name)) unknown.Add(name);
            return unknown;
        }

        /// <summary>The file stem of the reinforcement-window capture: the clash it was taken at is part of the name, so a frame at clash 4 and one at clash 8 never overwrite each other.</summary>
        public static string ReinforceShotStem(int clash) => "98g_Battle_ReinforceOpen_Clash" + Mathf.Max(0, clash);

        /// <summary>True when a reinforcement window frame is wanted now: the window is open at a clash of the first window (4) or a later one (8), and none was taken yet.</summary>
        public static bool WantReinforceShot(bool alreadyTaken, bool windowOpen, int clash) => !alreadyTaken && windowOpen && (clash == 4 || clash == 8);

        /// <summary>The four Vanguard modes whose first-time how-to card is captured too.</summary>
        public static readonly string[] HowToTargets = { "CommandCircuit", "VeinRelay", "Expedition", "WarRoom" };

        public static string FileName(int index, string name) => index.ToString("00") + "_" + name + ".png";

        /// <summary>CR-647: Unity stops the player loop when the window loses focus (Application.runInBackground is false in the project settings), so a tour started while another window is in front froze at frame 1. A run that carries -mod-tour keeps running in the background from before the first scene loads. Normal runs (no flag) and the project setting are unchanged.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepRunningInBackground()
        {
            foreach (string a in System.Environment.GetCommandLineArgs()) if (string.Equals(a, Option, System.StringComparison.OrdinalIgnoreCase)) { Application.runInBackground = true; return; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (HasOption(BetaOption))
            {
                LogTourDiagnostics();
                Application.runInBackground = true;
                var beta = new GameObject("BetaTourRunner");
                Object.DontDestroyOnLoad(beta);
                beta.AddComponent<BetaTourRunner>().Begin(System.Environment.GetCommandLineArgs());
                return;
            }
            if (!TryParse(System.Environment.GetCommandLineArgs(), out string dir, out float hold, out HashSet<string> only)) return;
            if (!Allowed()) { Debug.Log("[MOD-TOUR] ignored: this is not a beta / demo / dev build"); return; }
            LogTourDiagnostics();
            foreach (string unknownName in UnknownTargets(only)) Debug.Log("[MOD-TOUR] -mod-tour-only: unknown name " + unknownName);      // CR-1988 (P2304)
            MyriadOfDragons.UI.GuidedTutorial.Ftue.BypassGates = true;      // CR-645: the tour walks every screen, so the first-session unlock gates stay open
            Application.runInBackground = true; Debug.Log("[MOD-TOUR] runInBackground=" + Application.runInBackground);      // CR-647
            if (!string.IsNullOrEmpty(LangCode)) { bool applied = StringTable.ForceForTour(LangCode); Debug.Log("[MOD-TOUR] lang=" + LangCode + " applied=" + applied + " current=" + StringTable.Current); }      // CR-644: before any screen is built; every audit below runs under this language
            var go = new GameObject("ModTourRunner");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<ModTourRunner>().Begin(dir, hold, only);
        }
    }

    /// <summary>
    /// P2127/P2182 beta-plan driver. It deliberately records presentation routes separately
    /// from battle moments: the latter require a live BattleController tick driver and are
    /// reported as manual until that driver is explicitly enabled for a TOUR GO.
    /// </summary>
    public sealed class BetaTourRunner : MonoBehaviour
    {
        private string _dir;
        private HomePagePresenter _home;
        private readonly List<string> _written = new List<string>();

        public void Begin(string[] args)
        {
            _dir = ReadOutput(args);
            StartCoroutine(Run());
        }

        private static string ReadOutput(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], ModTour.BetaOption, System.StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return Path.Combine(Application.persistentDataPath, "beta_tour_dry");
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(_dir);
            Debug.Log("[TOUR] beta start dir=" + _dir + " size=" + Screen.width + "x" + Screen.height);
            Debug.Log("[FLAG] adaptive_enemy_hp=" + MyriadOfDragons.Metagame.ReleaseFlags.AdaptiveEnemyHpEnabled);
            Debug.Log("[FLAG] card_skills=" + MyriadOfDragons.Metagame.ReleaseFlags.CardSkillsEnabled);

            float started = Time.realtimeSinceStartup;
            while (_home == null && Time.realtimeSinceStartup - started < 60f)
            {
                _home = HomePagePresenter.Primary;
                yield return null;
            }
            if (_home == null)
            {
                for (int i = 1; i <= BetaTourPlan.ExpectedFrameCount; i++) Debug.Log(BetaTourPlan.FailureLine(i, "Home presenter unavailable"));
                Finish();
                yield break;
            }

            for (int i = 0; i < BetaTourPlan.Steps.Length; i++)
                yield return RunStep(i, BetaTourPlan.Steps[i]);
            Finish();
        }

        private IEnumerator RunStep(int index, BetaTourPlan.Step step)
        {
            int number = index + 1;
            if (!string.IsNullOrEmpty(step.StageId))
            {
                Debug.Log(BetaTourPlan.FailureLine(number, "battle driver requires TOUR GO; pure AdvanceCombatTick presentation capture is not enabled in this dry run"));
                yield break;
            }

            string target = step.Name == "Home" ? "Home" :
                step.Name.StartsWith("Empire", System.StringComparison.OrdinalIgnoreCase) ? "Building_Castle" :
                step.Name.StartsWith("Academy", System.StringComparison.OrdinalIgnoreCase) ? "Building_Academy" :
                step.Name.StartsWith("Guild", System.StringComparison.OrdinalIgnoreCase) ? "GuildHall" :
                step.Name.StartsWith("Collection", System.StringComparison.OrdinalIgnoreCase) ? "Cards" :
                step.Name.StartsWith("Deck", System.StringComparison.OrdinalIgnoreCase) ? "Deck" :
                step.Name.StartsWith("Settings", System.StringComparison.OrdinalIgnoreCase) ? "Settings" : null;
            if (target == null)
            {
                Debug.Log(BetaTourPlan.FailureLine(number, "no existing screen route for " + step.Name));
                yield break;
            }

            string how;
            bool opened = _home.TourOpen(target, out how);
            yield return new WaitForSecondsRealtime(0.25f);
            if (!opened)
            {
                Debug.Log(BetaTourPlan.FailureLine(number, "route failed: " + how));
                _home.TourRecoverHome();
                yield break;
            }
            string path = Path.Combine(_dir, step.FileName);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForEndOfFrame();
            if (File.Exists(path)) _written.Add(step.FileName);
            else Debug.Log(BetaTourPlan.FailureLine(number, "screenshot was not written: " + path));
            _home.TourRecoverHome();
            yield return null;
        }

        private void Finish()
        {
            int present = 0;
            foreach (BetaTourPlan.Step step in BetaTourPlan.Steps) if (File.Exists(Path.Combine(_dir, step.FileName))) present++;
            Debug.Log(BetaTourPlan.CompletionLine(present));
            Debug.Log("[TOUR] beta written=" + string.Join(",", _written.ToArray()));
            Application.Quit(0);
        }
    }

    public sealed class ModTourRunner : MonoBehaviour
    {
        private string _dir; private float _hold; private HashSet<string> _only;
        private int _ok, _failed, _n, _alignTotal, _touchTotal, _aspectStretched, _aspectFixed; private readonly Dictionary<string, int> _textFitByScreen = new Dictionary<string, int>(); private int _below18Total, _lowContrastTotal, _minFontAll = int.MaxValue;      // CR-602: _alignTotal sums the [ALIGN] violations
        private HomePagePresenter _home;

        public void Begin(string dir, float hold, HashSet<string> only) { _dir = dir; _hold = hold; _only = only; StartCoroutine(Run()); }

        private bool Wanted(string name) => _only == null || _only.Contains(name);

        private IEnumerator Run()
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("ModTour.Run");
            try { Directory.CreateDirectory(_dir); } catch (System.Exception e) { Debug.Log("[MOD-TOUR] cannot create " + _dir + ": " + e.Message); Finish(); yield break; }
            Debug.Log("[MOD-TOUR] START dir=" + _dir + " hold=" + _hold + " only=" + (_only == null ? "all" : string.Join(",", _only)) + " size=" + Screen.width + "x" + Screen.height);

            // the Terms page: the same Accept a tap makes
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 90f)
            {
                StartupSoftLandingPresenter landing = FindAnyObjectByType<StartupSoftLandingPresenter>();
                if (landing != null && StartupSoftLandingPresenter.IsUp) { yield return new WaitForSecondsRealtime(0.5f); Debug.Log(landing.ConsentProbe()); landing.PressContinueForTests(); Debug.Log("[MOD-TOUR] Terms accepted"); break; }
                if (!StartupSoftLandingPresenter.IsUp && FindAnyObjectByType<HomePagePresenter>() != null && Time.realtimeSinceStartup - t0 > 15f) break;
                yield return null;
            }
            // Home built, landing gone
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 90f)
            {
                _home = HomePagePresenter.Primary;      // CR-598: the owner of the Home logic
                if (!StartupSoftLandingPresenter.IsUp && _home != null && _home.TourHomeChromeOk()) break;
                yield return null;
            }
            if (_home == null) { Debug.Log("[MOD-TOUR] no Home presenter: stopping"); Finish(); yield break; }
            yield return new WaitForSecondsRealtime(3f);

            foreach (string target in ModTour.Targets)
            {
                if (!Wanted(target)) continue;
                yield return Visit(target);
            }
            if (Wanted("Battle") || Wanted(ModTour.BattleReinforceTarget)) yield return Battle(Wanted("Battle"), Wanted(ModTour.BattleReinforceTarget));      // CR-1988 (P2304): one launch serves both the strip and the reinforcement frame
            if (Wanted("CircuitBattle")) yield return CircuitBattle();      // CR-626 (C11)
            Finish();
        }

        private IEnumerator Visit(string target)
        {
            bool finished = false;
            Coroutine child = StartCoroutine(VisitCore(target, () => finished = true));
            float started = Time.realtimeSinceStartup;
            while (!finished && Time.realtimeSinceStartup - started < 20f) yield return null;
            if (finished) yield break;
            if (child != null) StopCoroutine(child);
            Debug.Log("[MOD-TOUR] watchdog screen=" + target + " timeout=20s; recovering Home");
            if (_home != null) _home.TourRecoverHome();
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator VisitCore(string target, System.Action completed)
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("ModTour.Visit." + target);
            int idx = ++_n;
            string how;
            VanguardMode? firstRun = target == "CommandCircuit" ? VanguardMode.CommandCircuit : target == "Expedition" ? VanguardMode.Missions : target == "WarRoom" ? VanguardMode.WarRoom : target == "VeinRelay" ? VanguardMode.VeinRelay : (VanguardMode?)null;
            if (firstRun.HasValue) VanguardHowTo.ResetForTests(firstRun.Value);      // CR-626 (C15): the tour enters each mode as a first-time player
            bool opened; how = string.Empty;
            if (target == ModTour.StagePopupTarget)
            {
                // CR-1988 (P2304): the campaign map, then the first stage node's own click (the same OpenStageDetails a tap runs): the popup is the frame
                opened = _home.TourOpen("WorldMap", out how); how = "WorldMap > " + how;
                yield return new WaitForSecondsRealtime(1.5f);
                CampaignMapPresenter map = FindAnyObjectByType<CampaignMapPresenter>();
                var allStages = CampaignMapPresenter.GetAllStagesForTests();
                if (opened && map != null && allStages != null && allStages.Count > 0)
                {
                    opened = map.ClickStageNodeForTests(allStages[0].stageId); if (!opened) { map.OpenStageDetailsForTests(allStages[0]); opened = map.IsDetailModalOpenForTests; how += " > OpenStageDetails " + allStages[0].stageId; }
                    else how += " > StageNode_" + allStages[0].stageId;
                    yield return new WaitForSecondsRealtime(0.8f);
                }
                else { opened = false; how += " (no campaign map or no stages)"; }
            }
            else opened = _home.TourOpen(target, out how);
            Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " " + target + " open via " + how + " -> " + opened);
            yield return new WaitForSecondsRealtime(_hold + 1f);
            yield return Shoot(idx.ToString("00") + "_" + target, target, opened);
            if (firstRun.HasValue)
            {
                Button firstGot = FindButton("Btn_GotIt"); bool card = firstGot != null;
                bool onStart = firstRun.Value == VanguardMode.VeinRelay;      // Vein Relay shows its card on the first START (no stamina spent), not on entry
                Debug.Log("[ROUNDC] C15 " + (card || onStart ? "ok" : "OPEN") + " first-run card for " + target + ": " + (card ? "shown on entry" : onStart ? "shown on first START (by design)" : "NOT shown"));
                if (card) { firstGot.onClick.Invoke(); yield return new WaitForSecondsRealtime(0.4f); }
            }
            if (target == "Settings")
            {
                SettingsPresenter sp = FindAnyObjectByType<SettingsPresenter>();
                if (sp != null)
                {
                    sp.SelectSectionForTests(5); yield return new WaitForSecondsRealtime(0.6f);
                    yield return Shoot(idx.ToString("00") + "_Settings_Help", "Settings_Help", true);
                    bool termsRow = FindButton("Btn_Link_1") != null, hasLink = SettingsLinks.HasHelpLink("terms");
                    Debug.Log("[ROUNDC] C1 " + (termsRow && hasLink ? "ok" : "OPEN") + " Terms of Service reachable from Settings > HELP: row=" + termsRow + " url=" + hasLink);
                    sp.SelectSectionForTests(0);
                }
            }
            AuditAndAvatar(idx, target);

            if (opened && System.Array.IndexOf(ModTour.HowToTargets, target) >= 0)
            {
                Button help = FindButton(VanguardHowTo.HelpButtonName);
                if (help != null)
                {
                    help.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shoot(idx.ToString("00") + "_" + target + "_HowTo", target + "_HowTo", true);
                    Button gotIt = FindButton("Btn_GotIt");
                    if (gotIt != null)
                    {
                        gotIt.onClick.Invoke();
                        yield return null;
                        yield return Shoot(idx.ToString("00") + "_" + target, target, opened);
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                else Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " " + target + " no how-to button on this screen (" + VanguardHowTo.HelpButtonName + ")");
            }

            // CR-598: Back = the screen's own Back / Close. A child of a hub (Vein Relay, Expedition ...) first returns to its opener (the hub): that is the correct back target; the hub is then closed and Home is required.
            string closedBy = "none needed"; string backTarget = "Home"; bool homeOk = true;
            if (opened && target != "Home")
            {
                for (int step = 0; step < 3; step++)
                {
                    string pressed = PressBack();
                    closedBy = step == 0 ? pressed : closedBy + " > " + pressed;
                    yield return new WaitForSecondsRealtime(1.0f);
                    // Some screens create the dirty-state confirmation one frame after Back.
                    // Give the harness a chance to press LEAVE after the modal exists.
                    Button deferredLeave = FindButton("Btn_ConfirmLeave") ?? FindButton("Btn_LeaveYes");
                    if (deferredLeave != null)
                    {
                        Debug.Log("[MOD-TOUR] confirming deferred LEAVE for " + pressed);
                        deferredLeave.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.6f);
                    }
                    string now = _home.TourOpenScreenName();
                    if (now == "Home") { backTarget = step == 0 ? "Home" : "opener>Home"; break; }
                    backTarget = "opener(" + now + ")";
                    if (pressed == "none") break;
                }
                // the watchdog needs up to 3 s: give Home 5 s to be intact before calling it broken
                float t0 = Time.realtimeSinceStartup;
                while (!_home.TourHomeChromeOk() && Time.realtimeSinceStartup - t0 < 5f) yield return null;
                homeOk = _home.TourHomeChromeOk();
                if (!homeOk) { _home.TourRecoverHome(); yield return new WaitForSecondsRealtime(2f); }
            }
            Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " back target=" + backTarget + " ok=" + homeOk + " (closed by " + closedBy + (homeOk ? "" : "; recovered with ForceHomeForSmoke") + ")");
            Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " back home=" + homeOk);
            if (target == "Avatar") { bool live = HomePagePresenter.TourEmpireInputsLive(); Debug.Log("[ROUNDC] C5 " + (homeOk && live ? "ok" : "FAIL") + " Back from Avatar: home=" + homeOk + " empireInputsLive=" + live); }      // CR-616
            if (opened && homeOk) _ok++; else _failed++;
            completed?.Invoke();
        }

        private IEnumerator Shoot(string fileStem, string name, bool opened, float settle = 1.0f)
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("ModTour.Shoot");
            string path = Path.Combine(_dir, fileStem + ".png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            if (settle > 0f) yield return new WaitForSecondsRealtime(settle);
            bool exists = File.Exists(path);
            Debug.Log("[MOD-TOUR] " + fileStem.Substring(0, Mathf.Min(3, fileStem.Length)) + " " + name + " opened=" + opened + " file=" + path + (exists ? "" : " (NOT WRITTEN)") + " openScreen=" + _home.TourOpenScreenName());
        }

        /// <summary>CR-597: the on-screen text overlap / clip counts LayoutAudit computes, summed over the open screen's canvases; for the Avatar also the Lady's body coverage (CR-593).</summary>
        private void AuditAndAvatar(int idx, string target)
        {
            try { _alignTotal += ModTourAlign.Audit(idx, target, target == "Home"); { int tf = ModTourAlign.TextFit(idx, target, target == "Home"); _textFitByScreen[idx.ToString("00") + "_" + target] = tf; ModTourAlign.AccessibilityAudit(idx, target, target == "Home", out int b18, out int lc, out int mf); _below18Total += b18; _lowContrastTotal += lc; if (mf > 0 && mf < _minFontAll) _minFontAll = mf; } ModTourAlign.KitAudit(idx, target, target == "Home"); _aspectStretched += ModTourAlign.AspectAudit(idx, target, target == "Home", out int afx); _aspectFixed += afx; _touchTotal += ModTourAlign.TouchAudit(idx, target, target == "Home"); }      // CR-602, CR-604, CR-612, CR-650
            catch (System.Exception e) { Debug.Log("[ALIGN] " + idx.ToString("00") + " " + target + " audit failed: " + e.Message); }
            var sum = new LayoutAudit.Report(); int canvases = 0;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || c.transform.parent != null && c.transform.parent.GetComponentInParent<Canvas>() != null) continue;
                string n = c.name;
                bool home = n == "EmpireCanvas";
                if (!home && (n == "HomePageCanvas" || n == "ModTourRunner" || n.StartsWith("Battle") && target != "Battle")) continue;
                if (target != "Home" && home) continue;
                LayoutAudit.Report r = LayoutAudit.Scan(c.transform);
                sum.TextCount += r.TextCount; sum.TextOverlaps += r.TextOverlaps; sum.TextOutsidePlate += r.TextOutsidePlate; sum.ButtonLabelsOutside += r.ButtonLabelsOutside; sum.OutsideSafeArea += r.OutsideSafeArea; sum.ActiveOldLayers += r.ActiveOldLayers;
                canvases++;
            }
            Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " " + target + " layout canvases=" + canvases + " texts=" + sum.TextCount + " overlaps=" + sum.TextOverlaps + " outsidePlate=" + sum.TextOutsidePlate + " labelsOutside=" + sum.ButtonLabelsOutside + " outsideSafe=" + sum.OutsideSafeArea + " oldLayers=" + sum.ActiveOldLayers);
            if (target == "Avatar") Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " Avatar body coverage: " + (string.IsNullOrEmpty(LadyAvatarStage.LastBodyCoverage) ? "no Lady stage report (the Lady is not the look, or the 3D stage is off)" : LadyAvatarStage.LastBodyCoverage));
            if (target == "Avatar" && !string.IsNullOrEmpty(LadyAvatarStage.LastRendererReport)) Debug.Log("[MOD-TOUR] " + idx.ToString("00") + " Avatar renderers:" + System.Environment.NewLine + LadyAvatarStage.LastRendererReport);      // CR-599: one line per renderer
        }

        /// <summary>The player's Back: the topmost open screen's own Back / Close button. Returns the button's path, or "none".</summary>
        private string PressBack()
        {
            Button best = null; int bestOrder = int.MinValue;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || c.name == "EmpireCanvas" || c.name == "HomePageCanvas") continue;
                foreach (Button b in c.GetComponentsInChildren<Button>(false))
                {
                    if (b == null || !b.interactable || !IsOwnBack(b.name)) continue;
                    if (c.sortingOrder >= bestOrder) { best = b; bestOrder = c.sortingOrder; }
                }
            }
            if (best == null)
            {
                foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (c == null || !c.gameObject.activeInHierarchy || c.name == "EmpireCanvas" || c.name == "HomePageCanvas") continue;
                    foreach (Button b in c.GetComponentsInChildren<Button>(false)) if (b != null && b.interactable && IsLooseBack(b.name) && c.sortingOrder >= bestOrder) { best = b; bestOrder = c.sortingOrder; }
                }
            }
            if (best == null) return "none";
            string path = best.name; for (Transform p = best.transform.parent; p != null; p = p.parent) path = p.name + "/" + path;
            best.onClick.Invoke();
            Transform modal = null;
            foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.name == ConfirmModal.RootName) { modal = candidate; break; }
            }
            if (modal != null)
            {
                Button leave = modal.Find("Plate/button_right")?.GetComponent<Button>();
                if (leave != null && leave.interactable)
                {
                    Debug.Log("[MOD-TOUR] confirming LEAVE for " + path);
                    leave.onClick.Invoke();
                    path += "/ConfirmModal/button_right";
                }
            }
            return path;
        }

        /// <summary>CR-598: a screen's own Back / Close control by exact name. Never a tile or slot (the Formation pressed "FormationTile_Back_2"). Btn_Return is the building sheet's red X.</summary>
        public static bool IsOwnBack(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Contains("Tile") || name.Contains("Slot")) return false;
            return name == "Btn_Back" || name == "Btn_Back_Rail" || name == "Btn_Return" || BackButtonRouter.IsBackButtonName(name);
        }

        /// <summary>The second pass: any button named Back or Close, still never a tile or slot.</summary>
        public static bool IsLooseBack(string name) => !string.IsNullOrEmpty(name) && !name.Contains("Tile") && !name.Contains("Slot") && (name.Contains("Back") || name.Contains("Close"));

        private static Button FindButton(string name)
        {
            foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None)) if (b != null && b.name == name && b.gameObject.activeInHierarchy && b.interactable) return b;
            return null;
        }

        private bool _reinforceShotTaken;

        /// <summary>CR-1988 (P2304): one frame of the battle HUD with a reinforcement window open (clash 4, else 8): spells, reinforcement cells and DONE in the frame. Logs the clash, the hold and whether DONE is visible. Returns true when a frame was taken.</summary>
        private IEnumerator ReinforceShot(GameBootstrap boot)
        {
            if (boot == null || !ModTour.WantReinforceShot(_reinforceShotTaken, boot.ReinforcementWindowOpenForTour, boot.BattleClashForTour)) yield break;
            int clashAtOpen = boot.BattleClashForTour;
            yield return new WaitForSecondsRealtime(0.3f);      // the window's own cells and DONE settle (the hold keeps the clash still for up to 10 real seconds)
            if (!boot.ReinforcementWindowOpenForTour) { Debug.Log("[MOD-TOUR] 98g reinforce window closed before the frame (clash " + clashAtOpen + "; nothing to confirm or auto-battle)"); yield break; }
            _reinforceShotTaken = true;
            Debug.Log("[MOD-TOUR] 98g reinforce window open clash=" + boot.BattleClashForTour + " holding=" + boot.ReinforcementHoldActiveForTests + " doneVisible=" + boot.ReinforcementDoneVisibleForTests + " phoneLayout=" + (BattleArenaV3Layout.Phone != null));
            yield return Shoot(ModTour.ReinforceShotStem(boot.BattleClashForTour), "Battle_ReinforceOpen", true, 0.05f);
        }

        private IEnumerator Battle(bool stripWanted, bool reinforceWanted)
        {
            _reinforceShotTaken = false;
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("ModTour.Battle");
            string outcome = _home.TourLaunchFirstStage();
            bool launched = outcome.EndsWith("Launched");
            Debug.Log("[MOD-TOUR] 98 battle launch: " + outcome);
            float t0 = Time.realtimeSinceStartup;
            // CR-598: a strip at 1..6 s into the fight (98a..98f) to judge the in-game animation and effects
            string[] strip = { "98a_Battle_1s", "98b_Battle_2s", "98c_Battle_3s", "98d_Battle_4s", "98e_Battle_5s", "98f_Battle_6s" };
            for (int i = 0; i < strip.Length; i++)
            {
                float wait = (i + 1) - (Time.realtimeSinceStartup - t0);
                if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
                if (stripWanted) yield return Shoot(strip[i], strip[i].Substring(4), launched, 0.05f);
                if (reinforceWanted && launched) yield return ReinforceShot(GameBootstrap.Instance);
            }
            if (reinforceWanted && launched)
            {
                // the window may open after the strip: poll up to 25 s more for clash 4 (or 8)
                float p0 = Time.realtimeSinceStartup;
                while (!_reinforceShotTaken && Time.realtimeSinceStartup - p0 < 25f && GameBootstrap.Instance != null && !GameBootstrap.Instance.ResultOverlayActiveForTests)
                {
                    yield return ReinforceShot(GameBootstrap.Instance);
                    yield return null;
                }
                if (!_reinforceShotTaken) Debug.Log("[MOD-TOUR] 98g no reinforcement window frame (the window never held an open state the tour could see)");
            }
            if (launched) { ModTourAlign.TextFit(98, "Battle", false); }      // CR-889 (P886): the hidden-text audit on the Battle HUD (clash counter, HP / energy, spell names, reinforcement window)
            if (launched) ModTourAlign.KitAudit(98, "Battle", false);      // CR-619
            if (launched && GameBootstrap.Instance != null) GameBootstrap.Instance.LogBattleHudBoxes();      // CR-620
            // the result overlay: the fight ends within seconds; CONTINUE is the way a player leaves it (no forfeit)
            GameBootstrap boot = GameBootstrap.Instance;
            float r0 = Time.realtimeSinceStartup; bool overlay = false;
            while (boot != null && Time.realtimeSinceStartup - r0 < 45f)      // CR-643: combat now takes 18-24 s; poll up to 45 s for the Result overlay itself (the return button object is active long before)
            {
                if (boot.ResultOverlayActiveForTests) { overlay = true; break; }
                yield return null;
            }
            int waitedMs = Mathf.RoundToInt((Time.realtimeSinceStartup - r0) * 1000f);
            Debug.Log("[MOD-TOUR] 99 waitedMs=" + waitedMs + " overlay=" + overlay);
            if (overlay)
            {
                yield return new WaitForSecondsRealtime(2.0f);      // the overlay's own entrance: the victory sequence (banner drop, reward pops) ends and CONTINUE unlocks at 1.5 s
                yield return Shoot("99_Result", "Result", true);
                ModTourAlign.TextFit(99, "Result", false);      // CR-889: the Result banner
                Debug.Log("[MOD-TOUR] 99 result overlay up; leaving through CONTINUE (" + (boot.ReturnToCityLabelForTests ?? "") + ")");
                boot.ReturnToCityForTests();
            }
            else if (boot != null)
            {
                Debug.Log("[MOD-TOUR] 99 no result overlay within 25 s; leaving through the Leave button");
                if (boot.LeaveBattleButtonActiveForTests) boot.LeaveBattleButtonForTests.onClick.Invoke(); else boot.LeaveBattleForTests();
                yield return new WaitForSecondsRealtime(1f);
                Button yes = FindButton("Btn_ConfirmLeave") ?? FindButton("Btn_LeaveYes");
                if (yes != null) yes.onClick.Invoke();
            }
            float h0 = Time.realtimeSinceStartup;
            while (!_home.TourHomeChromeOk() && Time.realtimeSinceStartup - h0 < 8f) yield return null;
            bool ok = _home.TourHomeChromeOk();
            Debug.Log("[MOD-TOUR] 99 back target=Home ok=" + ok + " (via " + (overlay ? "CONTINUE" : "Leave") + ")");
            if (launched && ok) _ok++; else _failed++;
        }

        /// <summary>CR-626 (C11): a real Command Circuit battle: the same START the Circuit screen makes. Proof: "[ROUNDC] C11 ok ... plate=final_clean_2026_11_04 painted=True" from GameBootstrap, the [BATTLEALIGN]/[PLATEFIT] lines, and 98g_CircuitBattle.png showing the Plate_Final arena.</summary>
        private IEnumerator CircuitBattle()
        {
            string outcome = _home.TourLaunchCircuitTrial();
            bool launched = outcome == "Launched";
            Debug.Log("[MOD-TOUR] 98g circuit battle launch: " + outcome);
            yield return new WaitForSecondsRealtime(3f);
            yield return Shoot("98g_CircuitBattle", "CircuitBattle", launched, 0.05f);
            GameBootstrap boot = GameBootstrap.Instance;
            if (boot != null && launched)
            {
                if (boot.LeaveBattleButtonActiveForTests) boot.LeaveBattleButtonForTests.onClick.Invoke(); else boot.LeaveBattleForTests();
                yield return new WaitForSecondsRealtime(1f);
                Button yes = FindButton("Btn_ConfirmLeave") ?? FindButton("Btn_LeaveYes");
                if (yes != null) yes.onClick.Invoke();
            }
            float h0 = Time.realtimeSinceStartup;
            while (!_home.TourHomeChromeOk() && Time.realtimeSinceStartup - h0 < 8f) yield return null;
            if (!_home.TourHomeChromeOk()) _home.TourRecoverHome();
            if (launched) _ok++; else _failed++;
        }

        private void Finish()
        {
            int howto = 0; foreach (VanguardMode m in System.Enum.GetValues(typeof(VanguardMode))) if (!string.IsNullOrEmpty(VanguardHowTo.TitleOf(m)) && !string.IsNullOrEmpty(VanguardHowTo.BodyOf(m))) howto++;
            Debug.Log("[ROUNDC] C15 " + (howto == 5 ? "ok" : "FAIL") + " how-to copy for " + howto + " of 5 Vanguard modes (Command Circuit, Expedition/Missions, Guild Expedition, War Room, Vein Relay)");      // CR-616
            { int flagged = 0; var parts = new List<string>(); foreach (KeyValuePair<string, int> kv in _textFitByScreen) { flagged += kv.Value; if (kv.Value > 0) parts.Add(kv.Key + ":" + kv.Value); }
              Debug.Log("[TEXTFIT] SUMMARY lang=" + StringTable.Current + " flagged=" + flagged + " screens=" + _textFitByScreen.Count + " by screen: " + (parts.Count > 0 ? string.Join(", ", parts) : "none")); }      // CR-644
            Debug.Log("[TEXTFIT] TOTAL minFont=" + (_minFontAll == int.MaxValue ? 0 : _minFontAll) + " below18=" + _below18Total + " lowContrast=" + _lowContrastTotal);      // CR-650
            Debug.Log("[ALIGN] TOTAL violations=" + _alignTotal); Debug.Log("[TOUCH] TOTAL undersized=" + _touchTotal); Debug.Log("[ASPECT] TOTAL stretched=" + _aspectStretched + " fixed=" + _aspectFixed + " before=" + (_aspectStretched + _aspectFixed));
            Debug.Log("[MOD-TOUR] DONE ok=" + _ok + " failed=" + _failed);
            Application.Quit(0);
        }
    }
}
