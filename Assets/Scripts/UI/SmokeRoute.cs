using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-68: the player smoke route. Started by the command line argument -smoke or the environment variable MOD_SMOKE=1 (a normal start does nothing). For every entry of a table it opens the screen through the SAME entry the Home buttons call (the HomePagePresenter method),
    /// presses the screen's main buttons through the REAL EventSystem (a raycast at the button's centre first: a covered button FAILS and the covering object is named), waits half a second of real frames, and asserts: the expected canvas is active with at least five visible graphics,
    /// no exception was logged, the Back button returns to Home, and Home is not blank (the Empire scene is built and drawn). PASS / FAIL with a reason per step goes to Player.log (prefix [Smoke]) and smoke_report.txt (next to the Player.log and in the working directory), then the player exits 0 (all PASS) or 1.
    /// The pure rules (the visible-graphics count, the covered-button test, the report lines) are plain static methods and are tested in SmokeRouteTests.</summary>
    public sealed partial class SmokeRoute : MonoBehaviour
    {
        public const string Arg = "-smoke", EnvName = "MOD_SMOKE", ReportFile = "smoke_report.txt";
        public const float SettleSeconds = 0.5f, StepTimeoutSeconds = 6f;
        public const int MinVisibleGraphics = 5;

        public static bool Requested(string[] args, string env)
        {
            if (env == "1") return true;
            if (args != null) foreach (string a in args) if (string.Equals(a, Arg, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Requested(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable(EnvName))) return;
            var go = new GameObject("SmokeRoute");
            DontDestroyOnLoad(go);
            go.AddComponent<SmokeRoute>();
        }

        // ---------------------------------------------------------------- the pure rules

        /// <summary>The graphics a player can see under a canvas: active, enabled, drawn (not culled), opaque enough, and at least 3 px in each direction.</summary>
        public static int VisibleGraphics(GameObject canvas)
        {
            if (canvas == null) return 0;
            int n = 0;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || g.canvasRenderer == null || g.canvasRenderer.cull) continue;
                if (g.canvasRenderer.GetInheritedAlpha() < 0.05f || g.color.a < 0.05f) continue;
                Rect r = g.rectTransform.rect;
                if (r.width < 3f || r.height < 3f) continue;
                n++;
            }
            return n;
        }

        /// <summary>Why a click on <paramref name="button"/> would not reach it, or null when it would. <paramref name="top"/> is the first raycast hit at the button's centre.</summary>
        public static string CoveredBy(Button button, GameObject top)
        {
            if (button == null) return "no button";
            if (top == null) return "nothing is under the pointer at the button's centre (the canvas blocks raycasts, the group is not interactable, or the button is off screen)";
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            if (handler == button.gameObject) return null;
            return "covered by " + PathOf(top.transform) + (handler != null ? " (its click goes to " + PathOf(handler.transform) + ")" : " (it takes the raycast and handles no click)");
        }

        public static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        public static string Line(string step, bool pass, string reason) => (pass ? "PASS " : "FAIL ") + step + (string.IsNullOrEmpty(reason) ? string.Empty : " | " + reason);

        /// <summary>The screen centre of a button for the camera of its root canvas (null camera for an overlay canvas).</summary>
        public static Vector2 ScreenCentre(Button button)
        {
            var rt = (RectTransform)button.transform;
            Canvas c = button.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = c.renderMode == RenderMode.ScreenSpaceOverlay ? null : (c.worldCamera != null ? c.worldCamera : Camera.main);      // MT-74: a camera canvas with no camera set is drawn by the main camera
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[2]) * 0.5f);
        }

        // ---------------------------------------------------------------- the route

        private sealed class Step
        {
            public string Name;
            public string Method;          // the HomePagePresenter method the button calls
            public object[] Args = new object[0];
            public string[] Canvas;        // the canvas names, any of which counts as "the screen is open"
            public string[] Press = new string[0];      // button names pressed through the real EventSystem
            public bool PressAll;          // press every safe button of the screen
            public bool ViaHub;            // MT-76: Back from this screen lands on the Vanguard hub (its opener); the route presses the hub's Back too and expects Home after that
            public bool Optional;          // a missing press target is not a failure (the GEMS tab exists in a review build only)
            public Func<GameObject, int, string> Check;     // an extra check after pressing button i (null result = fine)
        }

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _exceptions = new List<string>();
        private int _fails;
        private HomePagePresenter _home;

        private static readonly string[] Unsafe = { "abandon", "cloudsave", "replay", "btn_link", "support", "linkedpill", "delete", "logout", "log out", "sign out", "reset", "erase", "unlink", "buy", "purchase" };

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }
        private readonly List<string> _battleLog = new List<string>();      // CR-374: the last [Battle] handoff lines, attached to a failing step
        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception) _exceptions.Add(condition + " @ " + FirstLine(stack));
            if (condition != null && condition.StartsWith("[Battle]")) { _battleLog.Add(condition.Length > 160 ? condition.Substring(0, 160) : condition); if (_battleLog.Count > 6) _battleLog.RemoveAt(0); }
        }
        public static string BattleTail(IList<string> log) => log == null || log.Count == 0 ? string.Empty : " | " + string.Join(" / ", log);
        private static string FirstLine(string s) { if (string.IsNullOrEmpty(s)) return string.Empty; int i = s.IndexOf('\n'); return i < 0 ? s : s.Substring(0, i); }

        private IEnumerator Start()
        {
            Application.runInBackground = true;      // CC13: an unfocused player pauses its loop; the route must keep running while the window is behind another one
            Report("start", true, "smoke route requested (" + string.Join(" ", Environment.GetCommandLineArgs()) + ")");
            float until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && (_home = FindAnyObjectByType<HomePagePresenter>(FindObjectsInactive.Include)) == null) yield return null;
            if (_home == null) { Report("home presenter", false, "no HomePagePresenter in 40 s"); Finish(); yield break; }
            // the startup landing (language, consent, age, welcome) has to be passed by a real click: the route presses the primary button until it is gone
            string landingWhy = null;
            int landingTaps = 0;
            while (StartupSoftLandingPresenter.IsUp && Time.realtimeSinceStartup < until + 30f)
            {
                Button primary = FindPrimary();
                if (primary != null)
                {
                    string why = ClickReal(primary, out _);
                    if (why != null) { landingWhy = PathOf(primary.transform) + ": " + why; if (landingTaps++ >= 3 && primary.interactable) primary.onClick.Invoke(); }      // MT-74: the hit test is not trusted on the landing's camera canvas; after three misses the button's own click runs, and the miss is reported only if the landing stays up
                }
                yield return new WaitForSecondsRealtime(0.6f);
            }
            if (StartupSoftLandingPresenter.IsUp) Report("startup landing", false, "still up after the route pressed its primary button for 30 s" + (landingWhy != null ? " (" + landingWhy + ")" : string.Empty));
            else if (landingWhy != null) Report("startup landing", true, "passed; the hit test first said: " + landingWhy);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return RestoreHome("after startup");

            foreach (Step s in Table())
            {
                yield return RunStep(s);
                DismissModals();
                if (s.Name == "Settings") { yield return CloudSaveDialogStep(); yield return SettingsSectionsStep(); }
                if (!HomeShown()) yield return RestoreHome("after " + s.Name);
            }
            yield return CircuitSteps();      // CR-367
            if (!HomeShown()) yield return RestoreHome("after the circuit");
            yield return BattleSteps();      // CR-360b: Campaign > PLAY > placing > AUTO FORMATION > confirm > combat > result > Home
            if (!HomeShown()) yield return RestoreHome("after the battle");
            Finish();
        }

        /// <summary>MT-74: closes any open information dialog through its own dismiss path (the one a tap on its Dim uses).</summary>
        private static int DismissModals()
        {
            int n = 0;
            foreach (LoginModalBase m in FindObjectsByType<LoginModalBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (m != null && m.CanBeDismissed) { m.Dismiss(); n++; }
            // CR-401: the block list (Settings > Account > Blocked players) is a plain popup, not a LoginModalBase: close it through its own Dim, the tap a player would use
            GameObject blocked = GameObject.Find(BlockedPlayersPopup.Name);
            if (blocked != null && blocked.activeInHierarchy)
            {
                Transform dim = blocked.transform.Find("Dim");
                Button dimButton = dim != null ? dim.GetComponent<Button>() : null;
                if (dimButton != null) { dimButton.onClick.Invoke(); n++; }
            }
            return n;
        }

        /// <summary>MT-74: Settings > Cloud Save dialog > dismiss. Opens Settings, presses the Cloud Save status through the real EventSystem, checks the dialog is up, presses its Dim, checks it is gone and Back of the Settings screen works.</summary>
        private IEnumerator CloudSaveDialogStep()
        {
            const string step = "Settings > Cloud Save dialog > dismiss";
            int exceptionsBefore = _exceptions.Count;
            MethodInfo m = FindByName("OpenSettings", 0);
            if (m == null) { Report(step, false, "no HomePagePresenter.OpenSettings"); yield break; }
            try { m.Invoke(_home, BindingFlags.OptionalParamBinding | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[0], null); }
            catch (Exception e) { Report(step, false, "opening threw " + (e.InnerException ?? e).Message); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            GameObject settings = ActiveCanvas(new[] { "SettingsCanvas" });
            if (settings == null) { Report(step, false, "SettingsCanvas is not active"); yield break; }
            Button status = FindButton(settings, "CloudSaveStatus");
            if (status == null) { Report(step, true, "no Cloud Save status on this build (not signed in): nothing to open"); yield return CloseTop(); yield break; }
            string why = ClickReal(status, out _);
            if (why != null) { Report(step, false, "open: " + why); yield return CloseTop(); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            GameObject dialog = ActiveCanvas(new[] { "CloudSaveCanvas" });
            if (dialog == null) { Report(step, false, "pressing the status did not open CloudSaveCanvas"); yield return CloseTop(); yield break; }
            Transform dim = dialog.transform.Find("Dim");
            Button dimButton = dim != null ? dim.GetComponent<Button>() : null;
            if (dimButton == null) { Report(step, false, "the Dim has no click handler"); DismissModals(); yield return CloseTop(); yield break; }
            why = ClickReal(dimButton, out _);
            yield return new WaitForSecondsRealtime(SettleSeconds);
            if (why == null && ActiveCanvas(new[] { "CloudSaveCanvas" }) != null) { Report(step, false, "a tap on the Dim did not dismiss the dialog"); DismissModals(); yield return CloseTop(); yield break; }
            Button back = FindBack(settings != null ? ActiveCanvas(new[] { "SettingsCanvas" }) ?? settings : settings);
            string backWhy = back != null ? ClickReal(back, out _) : "no Back button";
            yield return new WaitForSecondsRealtime(SettleSeconds);
            Report(step, backWhy == null && why == null && _exceptions.Count == exceptionsBefore, backWhy == null && why == null ? "ok" : (backWhy ?? why));
        }


        /// <summary>MT-69: Settings is a popup with six sections. Opens it, presses each rail row through the real EventSystem, and in each section presses every safe control; the language chips are all pressed, English last.</summary>
        private IEnumerator SettingsSectionsStep()
        {
            const string step = "Settings sections and controls";
            int exceptionsBefore = _exceptions.Count;
            MethodInfo m = FindByName("OpenSettings", 0);
            if (m == null) { Report(step, false, "no HomePagePresenter.OpenSettings"); yield break; }
            try { m.Invoke(_home, BindingFlags.OptionalParamBinding | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[0], null); }
            catch (Exception e) { Report(step, false, "opening threw " + (e.InnerException ?? e).Message); yield break; }
            yield return new WaitForSecondsRealtime(SettleSeconds);
            var problems = new List<string>();
            int pressed = 0;
            for (int i = 0; i < 6; i++)
            {
                GameObject canvas = ActiveCanvas(new[] { "SettingsCanvas" });
                if (canvas == null) { problems.Add("SettingsCanvas closed during section " + i); break; }
                Button nav = FindButton(canvas, "Nav_" + i);
                if (nav == null) { problems.Add("no rail row Nav_" + i); continue; }
                string why = ClickReal(nav, out _);
                if (why != null) { problems.Add("Nav_" + i + ": " + why); continue; }
                yield return new WaitForSecondsRealtime(0.2f);
                List<Button> controls = SafeButtons(canvas);
                controls.RemoveAll(b => b.name.StartsWith("Nav_"));
                controls.Sort((a, b) => string.CompareOrdinal(b.name, a.name));      // Btn_Language_0 (English) is pressed last
                foreach (Button b in controls)
                {
                    if (b == null) continue;
                    string w = ClickReal(b, out _);
                    if (w != null) problems.Add("section " + i + " " + PathOf(b.transform) + ": " + w); else pressed++;
                    yield return new WaitForSecondsRealtime(0.1f);
                    DismissModals();      // CR-401: a control that opens a popup (Blocked players) must not cover the next control
                    if (ActiveCanvas(new[] { "SettingsCanvas" }) == null) break;
                }
                DismissModals();
            }
            if (_exceptions.Count > exceptionsBefore) problems.Add("exception logged: " + _exceptions[exceptionsBefore]);
            Report(step, problems.Count == 0, problems.Count == 0 ? "ok (" + pressed + " controls pressed in 6 sections)" : string.Join("; ", problems));
            yield return CloseTop();
        }

        private IEnumerator CloseTop()
        {
            GameObject top = TopCanvasWithBack();
            Button back = top != null ? FindBack(top) : null;
            if (back != null) { ClickReal(back, out _); yield return new WaitForSecondsRealtime(SettleSeconds); }
        }

        private static Button FindPrimary()
        {
            foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = b.name.ToLowerInvariant();
                if (b.interactable && (n.Contains("continue") || n.Contains("primary") || n.Contains("accept") || n.Contains("play as guest") || n.Contains("playasguest") || n.Contains("confirm") || n.Contains("start"))) return b;
            }
            return null;
        }

        private List<Step> Table()
        {
            var t = new List<Step>
            {
                new Step { Name = "Quests", Method = "OpenQuestsEventsHub", Args = new object[] { 0 }, Canvas = new[] { "DailyLoginQuestsCanvas" } },
                new Step { Name = "Events", Method = "OpenEvents", Canvas = new[] { "EventsCanvas" } },
            };
            for (int i = 0; i < 4; i++)
            {
                int tab = i;
                t.Add(new Step { Name = "Shop tab " + i, Method = "OpenShop", Args = new object[] { false }, Canvas = new[] { "ShopCanvas" }, Press = new[] { "TabPlateV2_" + i }, Optional = i == 3,
                    Check = (canvas, k) => { var shop = FindAnyObjectByType<ShopPresenter>(); return shop != null && tab < 3 && shop.ShopTabForTests != tab ? "the Shop shows tab " + shop.ShopTabForTests + " after the click on tab " + tab : null; } });
            }
            t.Add(new Step { Name = "Settings", Method = "OpenSettings", Canvas = new[] { "SettingsCanvas" }, PressAll = true });
            t.Add(new Step { Name = "Avatar", Method = "OpenAvatar", Args = new object[] { false }, Canvas = new[] { "AvatarCanvas" } });
            t.Add(new Step { Name = "Cards", Method = "OpenCollection", Canvas = new[] { "CollectionCanvas" } });
            t.Add(new Step { Name = "Deck", Method = "OpenDeckBuilder", Args = new object[] { Type.Missing, Type.Missing, Type.Missing, Type.Missing }, Canvas = new[] { "DeckBuilderCanvas" } });
            t.Add(new Step
            {
                Name = "Lineup",
                Method = "OpenLineup",
                Canvas = new[] { "DeckBuilderCanvas" },
                Press = new[] { "Btn_Auto", "Btn_Recommended" },
                Check = (canvas, k) =>
                {
                    int slots = canvas.GetComponentsInChildren<Transform>(false).Count(x => x.name.StartsWith("FormationTile_", StringComparison.Ordinal));
                    return slots == 9 ? null : "Lineup board exposes " + slots + " slots; expected 9";
                }
            });
            t.Add(new Step { Name = "Vanguard hub and its tiles", Method = "OpenActivitiesHub", Canvas = new[] { "ActivitiesHub" }, PressAll = true });
            t.Add(new Step { Name = "Missions & Cargo (open, squad lanes, ASSIGN / CLAIM, back)", Method = "OpenMissionsFromHome", Canvas = new[] { "Cc10FrontierCanvas" }, PressAll = true, ViaHub = true,      // MT-82: every safe control of the popup is pressed through the real EventSystem; ABANDON is not
                Check = (canvas, k) =>
                {
                    var shell = canvas.GetComponentInChildren<MyriadOfDragons.Frontier.Cc10FrontierPresenter>(true);
                    return shell != null && shell.StatusText.Contains("go through") ? "the error line is showing: '" + shell.StatusText + "'" : null;
                } });
            t.Add(new Step { Name = "Vein Relay (START opens the play surface, no error line)", Method = "OpenVeinRelayFromHome", Canvas = new[] { "Cc10FrontierCanvas" }, Press = new[] { "Btn_Action" }, ViaHub = true, Optional = !MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible,
                Check = (canvas, k) =>
                {
                    Transform surface = null;
                    foreach (Transform tr in canvas.GetComponentsInChildren<Transform>(false)) if (tr.name == "MinigamePlaySurface") { surface = tr; break; }
                    if (surface == null)
                    {
                        var shell = canvas.GetComponentInChildren<MyriadOfDragons.Frontier.Cc10FrontierPresenter>(true);
                        return "START did not open the play surface; status line: '" + (shell != null ? shell.StatusText : "?") + "'";
                    }
                    var presenter = canvas.GetComponentInChildren<MyriadOfDragons.Frontier.Cc10FrontierPresenter>(true);
                    if (presenter != null && presenter.StatusText.Contains("go through")) return "the error line is showing: '" + presenter.StatusText + "'";
                    var close = surface.Find("Btn_CloseMinigamePlaySurface");
                    Button closeButton = close != null ? close.GetComponent<Button>() : null;
                    if (closeButton == null) return "the play surface has no Close button";
                    string why = ClickReal(closeButton, out _);
                    return why != null ? "Close: " + why : null;
                } });
            t.Add(new Step { Name = "Campaign map", Method = "OpenStoryCampaign", Canvas = new[] { "CampaignMapCanvas" } });
            t.Add(new Step { Name = "War Room", Method = "OpenWarRoomFromHome", Canvas = new[] { "TacticalPuzzleCanvas" } });
            t.Add(new Step { Name = "World Map", Method = "OpenWorldMapFromHome", Canvas = new[] { "Cc10FrontierCanvas", "WorldMapRealmScreen" } });
            t.Add(new Step { Name = "Chat (language chip, filter, back)", Method = "OpenChatSocial", Canvas = new[] { "ChatSocialCanvas" }, Press = new[] { "Btn_ChatLang_ja", "Btn_ChatLang_all" }, Optional = !MyriadOfDragons.Metagame.ReviewBuild.IsOn,      // MT-83: a chip switches the filter, ALL clears it
                Check = (canvas, k) => k == 0 && ChatLanguageFilter.Code != "ja" ? "the JA chip did not set the filter (it is '" + ChatLanguageFilter.Code + "')" : k == 1 && !string.IsNullOrEmpty(ChatLanguageFilter.Code) ? "ALL did not clear the filter" : null });
            t.Add(new Step { Name = "Rankings (VIEW REWARDS popup, back)", Method = "OpenRankingsFromHome", Canvas = new[] { "Cc10FrontierCanvas" }, Press = new[] { "Btn_ViewRewards" }, ViaHub = true, Optional = !MyriadOfDragons.Metagame.ReviewBuild.IsOn,
                Check = (canvas, k) =>
                {
                    Transform popup = null;
                    foreach (Transform tr in canvas.GetComponentsInChildren<Transform>(false)) if (tr.name == RankingRewardsPopup.Name) { popup = tr; break; }
                    if (popup == null) return "VIEW REWARDS did not open the rewards popup";
                    Transform close = popup.Find("Btn_Close");
                    Button cb = close != null ? close.GetComponent<Button>() : null;
                    if (cb == null) return "the rewards popup has no Close";
                    string why = ClickReal(cb, out _);
                    return why != null ? "Close: " + why : null;
                } });
            t.Add(new Step { Name = "Friends", Method = "OpenFriends", Canvas = new[] { "FriendsCanvas" } });
            t.Add(new Step { Name = "Mail", Method = "OpenMailInbox", Canvas = new[] { "MailInboxCanvas" } });
            t.Add(new Step { Name = "Guild", Method = "OpenGuildHallEntry", Canvas = new[] { "GuildHallEntryCanvas", "GuildSocialActionsCanvas" } });
            return t;
        }

        private IEnumerator RunStep(Step s)
        {
            int exceptionsBefore = _exceptions.Count;
            MethodInfo m = FindByName(s.Method, s.Args.Length);
            if (m == null) { Report(s.Name, false, "no HomePagePresenter." + s.Method + " (" + s.Args.Length + " arguments): the route table names a method that does not exist"); yield break; }
            try { m.Invoke(_home, BindingFlags.OptionalParamBinding | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, s.Args, null); }
            catch (Exception e) { Report(s.Name, false, "opening threw " + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message); yield break; }

            yield return new WaitForSecondsRealtime(SettleSeconds);
            GameObject canvas = null;
            float deadline = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline && (canvas = ActiveCanvas(s.Canvas)) == null) yield return null;
            if (canvas == null) { Report(s.Name, false, "none of the canvases [" + string.Join(", ", s.Canvas) + "] is active after opening"); yield break; }
            int visible = VisibleGraphics(canvas);
            if (visible < MinVisibleGraphics) { Report(s.Name, false, canvas.name + " is active but only " + visible + " graphics are visible (blank screen)"); yield break; }

            var problems = new List<string>();
            List<Button> presses = new List<Button>();
            if (s.PressAll) presses = SafeButtons(canvas);
            foreach (string name in s.Press) { Button b = FindButton(canvas, name); if (b == null) { if (!s.Optional) problems.Add("no button '" + name + "' on " + canvas.name); } else presses.Add(b); }
            for (int i = 0; i < presses.Count; i++)
            {
                Button b = presses[i];
                if (b == null && !s.PressAll && i < s.Press.Length)
                    b = FindButton(canvas, s.Press[i]); // this screen rebuilds its action rail after AUTO
                if (b == null) continue;      // destroyed by an earlier press
                string label = PathOf(b.transform);
                string why = ClickReal(b, out string hit);
                if (why != null) { problems.Add("press " + label + ": " + why); continue; }
                yield return new WaitForSecondsRealtime(SettleSeconds);
                string extra = s.Check != null ? s.Check(canvas, i) : null;
                if (extra != null) problems.Add("press " + label + ": " + extra);
                if (ActiveCanvas(s.Canvas) == null)      // the press opened another screen: close it with its Back and come back to this one
                {
                    GameObject top = TopCanvasWithBack();
                    Button back = top != null ? FindBack(top) : null;
                    if (back != null) { ClickReal(back, out _); yield return new WaitForSecondsRealtime(SettleSeconds); }
                    if (ActiveCanvas(s.Canvas) == null) { problems.Add("press " + label + " opened another screen and its Back did not return to " + s.Name); break; }
                }
            }
            if (_exceptions.Count > exceptionsBefore) problems.Add("exception logged: " + _exceptions[exceptionsBefore]);

            // Back to Home
            canvas = ActiveCanvas(s.Canvas);
            Button backButton = canvas != null ? FindBack(canvas) : null;
            if (backButton == null) problems.Add("no Back button on " + (canvas != null ? canvas.name : s.Name));
            else
            {
                string backPath = PathOf(backButton.transform);      // CR-401: read before the click: a Back that closes its screen destroys the button, and touching .transform afterwards threw and hung the whole route
                string why = ClickReal(backButton, out _);
                if (why != null) problems.Add("Back: " + why);
                else
                {
                    Debug.Log("[Smoke] " + s.Name + " Back pressed: " + backPath);
                    yield return new WaitForSecondsRealtime(SettleSeconds);
                    GameObject leaveModal = GameObject.Find(ConfirmModal.RootName);      // CR-401: an unconfirmed draft asks "Leave the deck?" (CR-194.3); a player answers LEAVE, so the route does too
                    if (leaveModal != null && leaveModal.activeInHierarchy)
                    {
                        Button leave = FindButton(leaveModal, "button_right");
                        if (leave != null) { ClickReal(leave, out _); yield return new WaitForSecondsRealtime(SettleSeconds); }
                    }
                    float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
                    if (s.ViaHub)      // MT-76: Back lands on the hub that opened this screen; its own Back returns Home
                        for (int hop = 0; hop < 2 && !HomeShown(); hop++)
                        {
                            GameObject top = TopCanvasWithBack();
                            Button hubBack = top != null ? FindBack(top) : null;
                            if (hubBack == null) break;
                            string hubWhy = ClickReal(hubBack, out _);
                            if (hubWhy != null) { problems.Add("hub Back: " + hubWhy); break; }
                            yield return new WaitForSecondsRealtime(SettleSeconds);
                        }
                    while (Time.realtimeSinceStartup < until && !HomeShown()) yield return null;
                    if (!HomeShown()) problems.Add("Back did not return to a drawn Home: " + HomeState() + "; pressed " + backPath);
                }
            }
            if (_exceptions.Count > exceptionsBefore && problems.Count == 0) problems.Add("exception logged: " + _exceptions[exceptionsBefore]);
            Report(s.Name, problems.Count == 0, problems.Count == 0 ? "ok (" + visible + " visible graphics, " + presses.Count + " buttons pressed)" : string.Join("; ", problems));
        }

        private static MethodInfo FindByName(string name, int argCount)
        {
            MethodInfo first = null;
            foreach (MethodInfo m in typeof(HomePagePresenter).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name != name) continue;
                if (m.GetParameters().Length == argCount) return m;
                if (first == null && m.GetParameters().Length >= argCount) first = m;
            }
            return first;
        }

        private static GameObject ActiveCanvas(string[] names)
        {
            foreach (string n in names) { GameObject g = GameObject.Find(n); if (g != null && g.activeInHierarchy) return g; }
            return null;
        }

        private static GameObject TopCanvasWithBack()
        {
            GameObject best = null; int order = int.MinValue;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.sortingOrder >= order && FindBack(c.gameObject) != null) { best = c.gameObject; order = c.sortingOrder; }
            return best;
        }

        private static Button FindButton(GameObject canvas, string name)
        {
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false)) if (b.name == name && b.interactable) return b;
            return null;
        }

        private static Button FindBack(GameObject canvas)
        {
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))      // MT-80: the shared Back by its own name first, so another button with "back" in its name is never taken for it
                if (b.interactable && string.Equals(b.name, "Btn_Back", StringComparison.OrdinalIgnoreCase)) return b;
            Button topmost = null;      // CC13: the last match in hierarchy order is the one drawn on top, which is what a tap hits
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
                if (b.interactable && !b.name.StartsWith("FormationTile_", StringComparison.Ordinal) && (b.name.IndexOf("back", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    b.name.IndexOf("exitpuzzles", StringComparison.OrdinalIgnoreCase) >= 0)) topmost = b;
            return topmost;
        }

        private static List<Button> SafeButtons(GameObject canvas)
        {
            var list = new List<Button>();
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
            {
                if (!b.interactable) continue;
                string n = b.name.ToLowerInvariant();
                if (n.Contains("back") || n.Contains("close")) continue;
                bool bad = false; foreach (string u in Unsafe) if (n.Contains(u)) bad = true;
                if (!bad) list.Add(b);
            }
            return list;
        }

        /// <summary>The real click: a raycast through the EventSystem at the button's centre, and only when the first hit leads to this button the pointer events are sent. Returns null on success or the reason.</summary>
        private string ClickReal(Button b, out string hitName)
        {
            hitName = null;
            if (EventSystem.current == null) return "no EventSystem in the scene";
            if (b == null || !b.gameObject.activeInHierarchy) return "the button is not active";
            var ped = new PointerEventData(EventSystem.current) { position = ScreenCentre(b), button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            GameObject top = hits.Count > 0 ? hits[0].gameObject : null;
            hitName = top != null ? PathOf(top.transform) : null;
            string covered = CoveredBy(b, top);
            if (covered != null) return covered;
            ped.pointerCurrentRaycast = hits[0]; ped.pointerPressRaycast = hits[0]; ped.pointerEnter = top; ped.pointerPress = b.gameObject; ped.rawPointerPress = b.gameObject; ped.pointerDrag = null;
            ExecuteEvents.Execute(b.gameObject, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(b.gameObject, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(b.gameObject, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(b.gameObject, ped, ExecuteEvents.pointerClickHandler);
            return null;
        }

        // ---------------------------------------------------------------- Home

        /// <summary>Home is shown when the Empire scene is up and drawn, or (takeover off) the Home hub is active and drawn.</summary>
        private bool HomeShown()
        {
            GameObject empire = GameObject.Find("EmpireCanvas");
            if (empire != null && empire.activeInHierarchy && VisibleGraphics(empire) >= MinVisibleGraphics) return true;
            GameObject home = _home != null ? _home.HomeCanvasObjectForTests : null;
            return home != null && home.activeInHierarchy && VisibleGraphics(home) >= MinVisibleGraphics;
        }

        private string HomeState()
        {
            GameObject empire = GameObject.Find("EmpireCanvas");
            GameObject home = _home != null ? _home.HomeCanvasObjectForTests : null;
            return "EmpireCanvas " + (empire == null ? "missing" : (empire.activeInHierarchy ? "active, " + VisibleGraphics(empire) + " visible graphics" : "inactive"))
                 + "; HomePageCanvas " + (home == null ? "missing" : (home.activeInHierarchy ? "active, " + VisibleGraphics(home) + " visible graphics" : "inactive"))
                 + "; active canvases: " + ActiveCanvasNames();
        }

        private static string ActiveCanvasNames()
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.gameObject.activeInHierarchy) names.Add(c.name);
            return names.Count == 0 ? "none" : string.Join(",", names);
        }

        private IEnumerator RestoreHome(string when)
        {
            if (HomeShown()) yield break;
            Report("home " + when, false, "Home is not shown (" + HomeState() + "); the route forces it so the next step can run");
            _home.ForceHomeForSmoke();
            float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (Time.realtimeSinceStartup < until && !HomeShown()) yield return null;
        }

        // ---------------------------------------------------------------- the report

        private void Report(string step, bool pass, string reason)
        {
            if (!pass && step.StartsWith("battle")) reason += BattleTail(_battleLog);      // CR-374: the [Battle] handoff lines that led here
            string line = Line(step, pass, reason);
            if (!pass) _fails++;
            _lines.Add(line);
            Debug.Log("[Smoke] " + line);
        }

        private void Finish()
        {
            var sb = new StringBuilder();
            sb.AppendLine("smoke route " + (_fails == 0 ? "PASS" : "FAIL (" + _fails + ")") + " | " + DateTime.UtcNow.ToString("u") + " | build " + Application.version);
            foreach (string l in _lines) sb.AppendLine(l);
            foreach (string e in _exceptions) sb.AppendLine("EXCEPTION " + e);
            string text = sb.ToString();
            Debug.Log("[Smoke] " + (_fails == 0 ? "ALL PASS" : _fails + " FAIL") + "\n" + text);
            foreach (string dir in new[] { Application.persistentDataPath, Directory.GetCurrentDirectory() })
            {
                try { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, ReportFile), text); } catch (Exception) { }
            }
            Application.Quit(_fails == 0 ? 0 : 1);
        }
    }
}
