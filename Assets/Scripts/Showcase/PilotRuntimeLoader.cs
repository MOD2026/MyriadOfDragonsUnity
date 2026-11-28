using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GLTFast;
using MyriadOfDragons.UI;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Showcase
{
    /// <summary>
    /// CR-3D-HOME-LIVE: loads the Home's hero models (the castle stages, the Barracks and the Gate) AT RUNTIME from <c>&lt;exe folder&gt;\Pilot3D</c> and hands them to the 3D Home through
    /// <see cref="PilotModelRuntime"/>. Windows only (this assembly is not built for Android): the play build that has a Pilot3D folder shows the real 3D Home, any other build keeps the sprite Home.
    /// Loading starts at launch and runs while the consent / landing / login screens are up.
    /// </summary>
    public static class PilotRuntimeLoader
    {
        /// <summary>The files the Home needs: castle stages 1-4, the stage-5 castle, the Barracks and the Gate (the clean Tencent-style set, see EmpireWorldPilot.IsCleanModel).</summary>
        public static readonly string[] Wanted =
        {
            "Castle_S1_hero", "Castle_S2_hero", "Castle_S3_hero", "Castle_S4_hero", "Castle_tencent_v31_hero",
            "Barracks_tencent_v31_multiview_hero", "Gate_tencent_v31_multiview_hero",
            // CR-426: the diorama props
            "Well", "WagonCrates", "MarketStall", "TrainingDummy", "BannerPole", "TreeAutumn", "TreeDead", "pine_1", "rock_1", "rock_2", "rock_3",
        };

        private static readonly List<GameObject> Loaded = new List<GameObject>();
        private static Transform _holder;
        public static int Pending { get; private set; }
        public static string Summary { get; private set; } = "not started";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Auto()
        {
            bool showcase = false; foreach (string a in Environment.GetCommandLineArgs()) if (a == "-showcase") showcase = true;      // the showcase loads its own copies
            if (showcase) { var ap = new GameObject("ShowcaseAutopilot"); UnityEngine.Object.DontDestroyOnLoad(ap); ap.AddComponent<AutopilotHost>(); return; }
            string[] cl = Environment.GetCommandLineArgs();      // CR-426: -devicetier high|mid|low forces the tier (measuring Mid on this machine)
            for (int i = 0; i + 1 < cl.Length; i++) if (cl[i] == "-devicetier") { string v = cl[i + 1].ToLowerInvariant(); DeviceTiers.OverrideForTests(v == "low" ? DeviceTier.Low : v == "mid" ? DeviceTier.Mid : DeviceTier.High); }
            // CR-489: the autopilot no longer depends on the Pilot3D folder (a capture build has it empty or absent): it starts whenever -autopilot is on the command line, and says so in the log
            if (AutopilotArgs.Parse(cl, Path.GetDirectoryName(Application.dataPath) ?? string.Empty, File.Exists).On)
            { var ap = new GameObject("Autopilot"); UnityEngine.Object.DontDestroyOnLoad(ap); ap.AddComponent<AutopilotHost>(); }
            string folder = ShowcaseMode.DefaultFolder();
            if (!Directory.Exists(folder)) { Summary = "no Pilot3D folder: the sprite Home stays"; return; }
            var go = new GameObject("PilotRuntimeLoader"); UnityEngine.Object.DontDestroyOnLoad(go);
            var host = go.AddComponent<LoaderHost>(); host.Begin(folder);
        }

        private sealed class LoaderHost : MonoBehaviour
        {
            public async void Begin(string folder)
            {
                var holderGo = new GameObject("PilotModelTemplates"); holderGo.transform.SetParent(transform, false); holderGo.SetActive(false); _holder = holderGo.transform;
                Pending = Wanted.Length; var sb = new StringBuilder(); float t0 = Time.realtimeSinceStartup;
                foreach (string name in Wanted)
                {
                    try
                    {
                        string path = Path.Combine(folder, name + ".glb");
                        if (!File.Exists(path)) { sb.Append(name).Append(" missing; "); continue; }
                        var gltf = new GltfImport();
                        if (!await gltf.Load(new Uri(path).AbsoluteUri)) { sb.Append(name).Append(" load failed; "); continue; }
                        var root = new GameObject(name); root.transform.SetParent(_holder, false);
                        if (!await gltf.InstantiateMainSceneAsync(root.transform)) { sb.Append(name).Append(" instantiate failed; "); Destroy(root); continue; }
                        Loaded.Add(root);
                    }
                    catch (Exception e) { sb.Append(name).Append(" error ").Append(e.Message).Append("; "); }
                    finally { Pending--; }
                }
                if (Loaded.Count > 0) PilotModelRuntime.Provider = () => Loaded.Count > 0 ? Loaded.ToArray() : null;
                Summary = Loaded.Count + "/" + Wanted.Length + " models in " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s" + (sb.Length > 0 ? " (" + sb + ")" : string.Empty);
                Debug.Log("[PilotRuntimeLoader] " + Summary);
            }
        }

        // ------------------------------------------------------------------ the autopilot (a text script next to the exe; for measuring and screenshots, never for players)
        /// <summary>CR-3D-HOME-LIVE: <c>-autopilot</c> runs <c>autopilot.txt</c> next to the exe, one command a line: <c>click NAME</c> (an active Button by object name), <c>clickany A|B|C</c> (the first that exists), <c>wait SECONDS</c>,
        /// <c>shot NAME</c> (a 1920x1080 PNG in &lt;exe&gt;\shots), <c>perf NAME SECONDS</c> (frame times into &lt;exe&gt;\shots\perf_NAME.txt and the log), <c>dump</c> (the active buttons and texts into the log), <c>quit</c>.
        /// It exists so the owner's build can be measured and photographed without anyone clicking; players never pass the flag.</summary>
        private sealed class AutopilotHost : MonoBehaviour
        {
            private void Start()
            {
                AutopilotRequest req = AutopilotArgs.Parse(Environment.GetCommandLineArgs(), Path.GetDirectoryName(Application.dataPath) ?? string.Empty, File.Exists);
                if (!req.On) { Destroy(this); return; }
                Debug.Log("[Autopilot] start " + req.Describe() + " (exe folder " + (Path.GetDirectoryName(Application.dataPath) ?? string.Empty) + ")");      // CR-489: always, even when there is no script
                if (req.Route != null) { StartCoroutine(Run(AutopilotArgs.ScriptFor(req.Route))); return; }
                if (!File.Exists(req.ScriptFile)) { Debug.Log("[Autopilot] no script at " + req.ScriptFile); Destroy(this); return; }
                StartCoroutine(Run(File.ReadAllLines(req.ScriptFile)));
            }

            private static string ShotsDir()
            {
                string d = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "shots"); Directory.CreateDirectory(d); return d;
            }

            private IEnumerator Run(string[] lines)
            {
                foreach (string raw in lines)
                {
                    string line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] p = line.Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries); string cmd = p[0].ToLowerInvariant();
                    int sp = line.IndexOf(' '); string arg = sp < 0 ? string.Empty : line.Substring(sp + 1).Trim();      // the whole rest of the line (object names may hold spaces)
                    Debug.Log("[Autopilot] > " + line);
                    if (cmd == "wait") { float s; float.TryParse(p.Length > 1 ? p[1] : "1", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s); yield return new WaitForSecondsRealtime(s); }
                    else if (cmd == "click") Debug.Log("[Autopilot] click " + arg + " => " + Click(arg));
                    else if (cmd == "clickany") { string hit = "none"; foreach (string n in arg.Split('|')) if (Click(n)) { hit = n; break; } Debug.Log("[Autopilot] clickany => " + hit); }
                    else if (cmd == "shot")
                    {
                        yield return new WaitForEndOfFrame();
                        string path = Path.Combine(ShotsDir(), (arg.Length > 0 ? arg : "shot") + ".png");
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex);
                        Debug.Log("[Autopilot] shot " + path + " (" + Screen.width + "x" + Screen.height + ")");
                    }
                    else if (cmd == "perf") yield return Perf(p.Length > 1 ? p[1] : "perf", p.Length > 2 ? p[2] : "10");
                    else if (cmd == "orbit") { string[] q = arg.Split(' '); float yw = 0f, pt = 0f; if (q.Length > 0) float.TryParse(q[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out yw); if (q.Length > 1) float.TryParse(q[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pt); EmpireWorldPilot.Instance?.OrbitBy(yw, pt); Debug.Log("[Autopilot] orbit " + yw + " " + pt + " => yaw " + (EmpireWorldPilot.Instance != null ? EmpireWorldPilot.Instance.OrbitYaw.ToString("0.0") : "no pilot")); }
                    else if (cmd == "sweep") yield return Sweep(arg);
                    else if (cmd == "strip") yield return Strip(arg);      // CR-448: fixed-step frame strip
                    else if (cmd == "route") yield return Route(arg);      // CR-432
                    else if (cmd == "select") { int idx; int.TryParse(arg, out idx); Debug.Log("[Autopilot] select " + idx + " => " + (ShowcaseMode.Instance != null && ShowcaseMode.Instance.SelectForAutopilot(idx))); }
                    else if (cmd == "dump") Dump();
                    else if (cmd == "quit") { Debug.Log("[Autopilot] quit"); Application.Quit(); yield break; }
                }
            }

            // ---- CR-432: named routes. "route NAME [1920x1080]" does what a player does, waits for the screen to settle, checks the visible screen is the one asked for (a loud failure otherwise) and writes shots/route_NAME.png.
            // Steps: "c:A|B" click the first of those buttons that exists; "x:X,Y" click at a 1920x1080-space pixel (the UI under it, like a finger); "w:N" wait N seconds; "u:NAME:N" wait up to N seconds for an active object NAME.
            // Expect: "canvas:NAME" an active Canvas of that name, "o:NAME" an active object, "t:TEXT" an active Text showing TEXT. The story and battle routes replay the guided-tutorial walk of tools/battle_player_capture.ps1 and need a FRESH save (delete the save first).
            private const string FreshStart = "x:1025,863|w:3|x:1820,62|w:3|x:1548,150|w:3";      // landing CONTINUE, prologue SKIP, Home START TUTORIAL -> the tutorial story
            private const string ToBattle = "|x:1543,889|w:2.5|x:1543,889|w:2.5|x:1543,889|w:2.5|x:1543,889|w:2.5|x:1543,889|w:2.5|x:1543,889|w:2.5|x:1825,52|w:5|x:1825,52|w:5"      // six story CONTINUEs, then skip both cinematics -> the guided battle
                + "|x:260,900|w:1.5|x:800,260|w:1.5|x:260,900|w:1.5|x:800,420|w:1.5|x:260,900|w:1.5|x:800,590|w:1.5";                                                           // place the three cards
            private static readonly Dictionary<string, KeyValuePair<string[], string>> Routes = new Dictionary<string, KeyValuePair<string[], string>>
            {
                { "cards", new KeyValuePair<string[], string>(new[] { "c:Nav_Cards|Pillar_1_CARDS", "w:4" }, "canvas:CollectionCanvas") },
                { "deck", new KeyValuePair<string[], string>(new[] { "c:Nav_Cards|Pillar_1_CARDS", "w:4", "c:OpenDeckBuilderButton", "w:3" }, "canvas:DeckBuilderCanvas") },
                { "shop_packs", new KeyValuePair<string[], string>(new[] { "c:RailHit_SHOP", "w:4", "c:TabPlateV2_1", "w:2" }, "canvas:ShopCanvas") },
                { "campaign_map", new KeyValuePair<string[], string>(new[] { "c:Nav_Story|Pillar_0_STORY", "w:4" }, "canvas:CampaignMapCanvas") },
                { "empire", new KeyValuePair<string[], string>(new[] { "c:Nav_Build|Pillar_2_EMPIRE", "w:5" }, "canvas:EmpireCanvas") },
                { "settings", new KeyValuePair<string[], string>(new[] { "c:MenuHit", "w:3" }, "canvas:SettingsCanvas") },
                { "quests", new KeyValuePair<string[], string>(new[] { "c:RailHit_QUESTS", "w:3" }, "o:Btn_QuestGo_0") },
                { "daily_login", new KeyValuePair<string[], string>(new[] { "c:RailHit_QUESTS", "w:3" }, "o:LoginDay_0") },
                { "story", new KeyValuePair<string[], string>(FreshStart.Split('|'), "canvas:StoryCanvas") },
                { "battle_clash", new KeyValuePair<string[], string>((FreshStart + ToBattle + "|x:1680,915|w:3").Split('|'), "o:VorthagaHealthBar") },
                { "battle_clash_strong", new KeyValuePair<string[], string>(AutopilotSteps.BattleClashStrong(), AutopilotSteps.BattleClashStrongExpect) },      // CR-465
                { "battle_victory", new KeyValuePair<string[], string>(AutopilotSteps.BattleVictory(), AutopilotSteps.BattleVictoryExpect) },
                { "shop_single_sigil", new KeyValuePair<string[], string>(AutopilotSteps.ShopSingleSigil(), AutopilotSteps.ShopSingleSigilExpect) },
                { "battle_motion", new KeyValuePair<string[], string>(AutopilotSteps.BattleMotion(), AutopilotSteps.HomeRouteExpect) },      // CR-480
                { "home_motion", new KeyValuePair<string[], string>(AutopilotSteps.HomeMotion(), AutopilotSteps.HomeRouteExpect) },      // CR-476
                { "home_tap_building", new KeyValuePair<string[], string>(AutopilotSteps.HomeTapBuilding(), AutopilotSteps.HomeRouteExpect) },
                { "home_tap_bubble", new KeyValuePair<string[], string>(AutopilotSteps.HomeTapBubble(), AutopilotSteps.HomeRouteExpect) },
                { "battle_result", new KeyValuePair<string[], string>((FreshStart + ToBattle + "|x:1680,915|w:3|x:1680,945|w:2|u:ResultOverlay:90|w:2").Split('|'), "o:ResultOverlay") },
            };

            private static bool ActiveByName(string name)
            {
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (t != null && t.name == name && t.gameObject.activeInHierarchy) return true;
                return false;
            }

            private static bool ClickAtPixel(float x, float y)
            {
                if (UnityEngine.EventSystems.EventSystem.current == null) return false;
                var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = new Vector2(x * Screen.width / 1920f, y * Screen.height / 1080f) };
                var hits = new List<UnityEngine.EventSystems.RaycastResult>(); UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
                foreach (var h in hits)
                    if (UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(h.gameObject, ped, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler) != null) return true;
                return false;
            }

            private IEnumerator Route(string arg)
            {
                string[] q = arg.Split(' '); string name = q[0].Trim().ToLowerInvariant();
                if (q.Length > 1 && q[1].ToLowerInvariant() != "1920x1080") { RouteFail(name, "only 1920x1080 is supported (the game is 16:9 landscape); asked for " + q[1]); yield break; }
                if (!Routes.ContainsKey(name)) { RouteFail(name, "unknown route (shop_gems was dropped for this build: store_iap is off in the closed test, there is no GEMS tab)"); yield break; }
                if (Screen.width * 9 != Screen.height * 16) { RouteFail(name, "window is " + Screen.width + "x" + Screen.height + ", not 16:9"); yield break; }
                KeyValuePair<string[], string> r = Routes[name];
                foreach (string step in r.Key)
                {
                    if (step.Length == 0) continue;
                    if (step.StartsWith("w:")) { float sec; float.TryParse(step.Substring(2), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec); yield return new WaitForSeconds(sec); continue; }
                    if (step.StartsWith("u:"))
                    {
                        string[] uw = step.Substring(2).Split(':'); float limit; float.TryParse(uw[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out limit); float t0 = Time.realtimeSinceStartup;
                        while (!ActiveByName(uw[0]) && Time.realtimeSinceStartup - t0 < limit) yield return new WaitForSeconds(0.5f);
                        continue;
                    }
                    AutopilotSteps.Kind kind0 = AutopilotSteps.Classify(step);      // CR-465: optional clicks, dev actions, named shots and tick shots
                    if (kind0 == AutopilotSteps.Kind.OptionalClick) { foreach (string optName in step.Substring(2).Split((char)124)) if (Click(optName)) break; yield return new WaitForSeconds(0.3f); continue; }
                    if (kind0 == AutopilotSteps.Kind.OptionalPixelClick) { string[] oxy = step.Substring(3).Split(','); ClickAtPixel(P(oxy[0]), P(oxy[1])); yield return new WaitForSeconds(0.3f); continue; }
                    if (kind0 == AutopilotSteps.Kind.Action) { DevAction(name, step.Substring(2)); yield return new WaitForSeconds(0.3f); continue; }
                    if (kind0 == AutopilotSteps.Kind.Shot) { yield return NamedShot(name, step.Substring(2)); continue; }
                    if (kind0 == AutopilotSteps.Kind.TickShot) { yield return TickShot(name, step); continue; }
                    if (step.StartsWith("x:"))
                    {
                        string[] xy = step.Substring(2).Split(','); float px, py; float.TryParse(xy[0], out px); float.TryParse(xy[1], out py);
                        if (!ClickAtPixel(px, py)) { RouteFail(name, "nothing clickable at " + step.Substring(2)); yield break; }
                        yield return new WaitForSeconds(0.3f); continue;
                    }
                    bool hit = false; foreach (string n in step.Substring(2).Split('|')) if (Click(n)) { hit = true; break; }
                    if (!hit) { RouteFail(name, "button not found: " + step.Substring(2)); yield break; }
                    yield return new WaitForSeconds(0.3f);
                }
                string kind = r.Value.Substring(0, r.Value.IndexOf(':')), want = r.Value.Substring(r.Value.IndexOf(':') + 1); bool shown = false;
                if (kind == "key") { want = StringTable.T(want, null) ?? string.Empty; kind = "t"; }      // CR-471: "key:ID" = the localised text of a string-table key
                if (kind == "tick") { int needTicks; int.TryParse(want, out needTicks); shown = GameBootstrap.Instance != null && GameBootstrap.Instance.Battle != null && GameBootstrap.Instance.Battle.TickCount >= needTicks; }      // CR-465
                else if (kind == "canvas") { foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c != null && c.gameObject.activeInHierarchy && c.name == want) { shown = true; break; } }
                else if (kind == "none") shown = true;      // CR-476: the Home routes: the PNGs are the proof
                else if (kind == "o") shown = ActiveByName(want);
                else foreach (Text tx in FindObjectsByType<Text>(FindObjectsSortMode.None)) if (tx != null && tx.gameObject.activeInHierarchy && string.Equals(tx.text, want, StringComparison.OrdinalIgnoreCase)) { shown = true; break; }
                if (!shown) { RouteFail(name, "expected screen not visible: " + r.Value); yield break; }
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex.width != 1920 || tex.height != 1080) { string got = tex.width + "x" + tex.height; Destroy(tex); RouteFail(name, "capture is " + got + ", not 1920x1080: no PNG written"); yield break; }
                string path = Path.Combine(ShotsDir(), "route_" + name + ".png"); File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex);
                Debug.Log("[Autopilot] ROUTE OK " + name + " -> " + path + " (expected " + r.Value + ")");
            }

            /// <summary>CR-465: the dev actions of the capture routes (the same seams the EditMode tests use): autoformation = the real AUTO FORMATION control; start = START BATTLE; weak_enemy = the enemy Avatar at 1 HP so a stage is winnable for the VICTORY capture (a dev seam, never in a store build: this assembly is Windows and Editor only).</summary>
            private static void DevAction(string route, string action)
            {
                if (action == "home_tap_building" || action == "home_tap_bubble")      // CR-476: the 3D Home's own dev seams
                {
                    EmpireWorldPilot home = EmpireWorldPilot.Instance;
                    string result = home == null ? "no 3D Home is open" : action == "home_tap_building" ? (home.TapFirstBuildingForTests() ? "tapped" : "no building to tap") : (home.TapFirstBubbleForTests() ? "tapped" : "no bubble on screen");
                    Debug.Log("[Autopilot] action " + action + ": " + result + " (route " + route + ")"); return;
                }
                GameBootstrap gb = GameBootstrap.Instance;
                if (gb == null) { Debug.LogError("[Autopilot] action " + action + ": no GameBootstrap"); return; }
                if (action == "autoformation") gb.AutoFormationForTests();
                else if (action == "start") gb.StartBattleForTests();
                else if (action == "weak_enemy") { if (gb.Battle != null && gb.Battle.EnemyState != null) gb.Battle.EnemyState.AvatarHealth = 1; }
                else Debug.LogError("[Autopilot] unknown action " + action);
                Debug.Log("[Autopilot] action " + action + " (route " + route + ")");
            }

            private IEnumerator NamedShot(string route, string shot)
            {
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex.width != 1920 || tex.height != 1080) { string got = tex.width + "x" + tex.height; Destroy(tex); RouteFail(route, "shot " + shot + " is " + got + ", not 1920x1080"); yield break; }
                string path = Path.Combine(ShotsDir(), shot + ".png"); File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex);
                Debug.Log("[Autopilot] shot " + path);
            }

            /// <summary>tk:NAME:N:FRAMES: waits (up to 90 s) until clash tick N+1 has resolved, steps FRAMES frames of 50 ms (Time.captureFramerate = 20), shoots NAME.png. At FRAMES 8 (400 ms) the strike, the hit numbers and the impact strips of that tick are on screen.</summary>
            private IEnumerator TickShot(string route, string step)
            {
                if (!AutopilotSteps.ParseTickShot(step, out string shot, out int tick, out int frames)) { RouteFail(route, "bad tick shot step " + step); yield break; }
                Time.captureFramerate = AutopilotSteps.CaptureFps;
                float t0 = Time.realtimeSinceStartup;
                while ((GameBootstrap.Instance == null || GameBootstrap.Instance.Battle == null || GameBootstrap.Instance.Battle.TickCount < AutopilotSteps.TicksNeeded(tick)) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
                bool reached = GameBootstrap.Instance != null && GameBootstrap.Instance.Battle != null && GameBootstrap.Instance.Battle.TickCount >= AutopilotSteps.TicksNeeded(tick);
                for (int i = 0; i < frames; i++) yield return new WaitForEndOfFrame();
                yield return NamedShot(route, shot);
                Time.captureFramerate = 0;
                if (!reached) RouteFail(route, "tick " + tick + " was not reached in 90 s (the battle ended or never started): " + shot + " is a late frame");
            }

            private static void RouteFail(string name, string why)
            {
                Debug.LogError("[Autopilot] ROUTE FAIL " + name + ": " + why);
                File.WriteAllText(Path.Combine(ShotsDir(), "route_" + name + "_FAILED.txt"), why);
            }

            private static bool Click(string name)
            {
                foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                    if (b != null && b.name == name && b.gameObject.activeInHierarchy && b.interactable) { b.onClick.Invoke(); return true; }
                return false;
            }

            private static void Dump()
            {
                var sb = new StringBuilder("[Autopilot] dump buttons:");
                foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None)) if (b != null && b.gameObject.activeInHierarchy) sb.Append(' ').Append(b.name).Append(b.interactable ? string.Empty : "(off)");
                Debug.Log(sb.ToString()); sb.Length = 0; sb.Append("[Autopilot] dump texts:"); int n = 0;
                foreach (Text t in FindObjectsByType<Text>(FindObjectsSortMode.None)) if (t != null && t.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(t.text) && n++ < 60) sb.Append(" | ").Append(t.text.Replace("\n", " / "));
                Debug.Log(sb.ToString());
            }

            /// <summary>strip NAME FPS FRAMES [jpg]: a frame strip with a FIXED time step (Time.captureFramerate = FPS, so every rendered frame advances the game by exactly 1/FPS second, whatever the real speed): strip attack 20 60 captures 60 frames 50 ms apart.
            /// Used for the CR-448 attack strip (pull-back to the end of the recovery); the files are NAME_000.png ...</summary>
            private IEnumerator Strip(string arg)
            {
                string[] q = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (q.Length < 3) { Debug.Log("[Autopilot] strip needs NAME FPS FRAMES"); yield break; }
                string name = q[0]; int fps = Mathf.Max(1, (int)P(q[1])), frames = Mathf.Max(1, (int)P(q[2])); bool jpg = q.Length > 3 && q[3] == "jpg";
                Time.captureFramerate = fps;
                for (int i = 0; i < frames; i++)
                {
                    yield return new WaitForEndOfFrame();
                    string path = Path.Combine(ShotsDir(), name + "_" + i.ToString("000") + (jpg ? ".jpg" : ".png"));
                    var tex = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(path, jpg ? tex.EncodeToJPG(92) : tex.EncodeToPNG()); Destroy(tex);
                }
                Time.captureFramerate = 0;
                Debug.Log("[Autopilot] strip " + name + ": " + frames + " frames at " + fps + " fps (" + (1000f / fps).ToString("0") + " ms apart)");
            }

            private static float P(string s) { float v; float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v); return v; }

            /// <summary>sweep NAME SECONDS YAW PANX PANY FRAMES [png|jpg] [PITCH]: moves the diorama camera along ONE path (orbit yaw degrees, pan in world units, optional pitch) and captures FRAMES stills along it, named NAME_01.. (virtual time: evenly spaced on the path whatever the machine does).</summary>
            private IEnumerator Sweep(string arg)
            {
                string[] q = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (q.Length < 6) { Debug.Log("[Autopilot] sweep needs NAME SECONDS YAW PANX PANY FRAMES"); yield break; }
                string name = q[0]; float secs = P(q[1]), yaw = P(q[2]), panX = P(q[3]), panY = P(q[4]); int frames = Mathf.Max(1, (int)P(q[5])); bool jpg = q.Length > 6 && q[6] == "jpg"; float pitch = q.Length > 7 ? P(q[7]) : 0f;
                EmpireWorldPilot pilot = EmpireWorldPilot.Instance; if (pilot == null) { Debug.Log("[Autopilot] sweep: no pilot (Home 3D not open)"); yield break; }
                Vector2 t0 = pilot.Target; float yaw0 = pilot.OrbitYaw, pitch0 = pilot.OrbitPitch;
                for (int i = 0; i < frames; i++)
                {
                    float k = frames == 1 ? 1f : Mathf.SmoothStep(0f, 1f, i / (float)(frames - 1));
                    pilot.Target = PilotCameraMath.ClampTarget(t0 + new Vector2(panX, panY) * k); pilot.OrbitBy(yaw0 + yaw * k - pilot.OrbitYaw, pitch0 + pitch * k - pilot.OrbitPitch);
                    yield return null; yield return new WaitForEndOfFrame();
                    string path = Path.Combine(ShotsDir(), name + "_" + (i + 1).ToString("00") + (jpg ? ".jpg" : ".png"));
                    var tex = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(path, jpg ? tex.EncodeToJPG(90) : tex.EncodeToPNG()); Destroy(tex);
                }
                Debug.Log("[Autopilot] sweep " + name + ": " + frames + " frames, yaw " + yaw + ", pan (" + panX + "," + panY + "), end yaw " + pilot.OrbitYaw.ToString("0.0"));
            }

            private static IEnumerator Perf(string name, string secondsText)
            {
                float seconds; float.TryParse(secondsText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds); if (seconds <= 0f) seconds = 10f;
                var ms = new List<float>(); float t = 0f; yield return null;
                ProfilerRecorder dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"), sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"), tr = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                while (t < seconds) { float dt = Time.unscaledDeltaTime; ms.Add(dt * 1000f); t += dt; yield return null; }
                ms.Sort(); float sum = 0f; foreach (float m in ms) sum += m;
                int worstN = Mathf.Max(1, ms.Count / 100); float worstSum = 0f; for (int i = ms.Count - worstN; i < ms.Count; i++) worstSum += ms[i];      // the 1 percent lows: the mean frame time of the slowest 1 percent of frames
                float low1 = 1000f / (worstSum / worstN);
                string gfx = "draw calls " + (dc.Valid ? ((long)dc.LastValue).ToString() : "n/a (needs a Development build)") + ", set-pass calls " + (sp.Valid ? ((long)sp.LastValue).ToString() : "n/a") + ", triangles " + (tr.Valid ? ((long)tr.LastValue).ToString() : "n/a")
                    + ", texture memory " + (Texture.currentTextureMemory / 1048576UL) + " MB (of " + (Texture.totalTextureMemory / 1048576UL) + " MB wanted), managed heap " + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576L) + " MB";
                dc.Dispose(); sp.Dispose(); tr.Dispose();
                string text = name + ": frames " + ms.Count + ", avg " + (sum / ms.Count).ToString("0.00") + " ms (" + (1000f * ms.Count / Mathf.Max(0.001f, sum)).ToString("0") + " fps), 1% low " + low1.ToString("0") + " fps, p50 " + ms[ms.Count / 2].ToString("0.00") + ", p95 " + ms[(int)(ms.Count * 0.95f)].ToString("0.00") + ", max " + ms[ms.Count - 1].ToString("0.00")
                    + ", " + gfx + ", tier " + DeviceTiers.Current + ", 3D Home models " + (PilotModelRuntime.Ready ? "loaded" : "none") + ", screen " + Screen.width + "x" + Screen.height + ", gfx " + SystemInfo.graphicsDeviceName;
                File.WriteAllText(Path.Combine(ShotsDir(), "perf_" + name + ".txt"), text + Environment.NewLine);
                Debug.Log("[Autopilot] perf " + text);
            }
        }
    }
}
