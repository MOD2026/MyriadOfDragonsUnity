using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2532 owner-view harness: every screen under the flags AS SHIPPED (Assets/Resources/Config/release_flags.json read and applied as the one snapshot; no per-test flag or ReviewBuild overrides) at 1257x707 (the window the owner uses: ForScreen picks Compact1280 for the Battle) and at
    /// 1920x1080. Writes artifacts/owner_SCREEN_WIDTH.png plus owner_SCREEN_WIDTH.txt (every enabled Text with its effective font size in 1920 px reference space, the ones under 14 px marked SMALL). Never fixes or asserts a layout: a screen that cannot be built is written as BUILD ERROR in its txt.
    /// </summary>
    public partial class MockProofCapture
    {
        private static string OwnerDir() { string d = Path.Combine(Directory.GetCurrentDirectory(), "artifacts"); Directory.CreateDirectory(d); return d; }

        private void OwnerFlags(out string summary)
        {
            string text = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Resources", "Config", "release_flags.json"));
            ReleaseFlags.Snapshot snap = ReleaseFlags.Parse(text);
            ReleaseFlags.SetSnapshotForTests(snap);
            ReleaseFlags.SetBattleV2ForTests(snap.battle_v2);      // the Editor ignores the file's battle_v2 and beta_unlock_all: the shipped values are forced explicitly
            ReleaseFlags.SetBetaUnlockAllForTests(snap.beta_unlock_all);
            ReviewBuild.SetOverrideForTests(false);
            summary = "flags: closed_test_sandbox=" + snap.closed_test_sandbox + " battle_v2=" + snap.battle_v2 + " avatar_3d_hero=" + snap.avatar_3d_hero + " beta_unlock_all=" + snap.beta_unlock_all + " battle_pass=" + snap.battle_pass;
        }

        private static void OwnerFlagsReset()
        {
            ReleaseFlags.SetSnapshotForTests(null); ReleaseFlags.SetBattleV2ForTests(null); ReleaseFlags.SetBetaUnlockAllForTests(null); ReviewBuild.SetOverrideForTests(null);
        }

        private void OwnerProfile(bool rich)
        {
            PlayerProfile p = rich ? MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build() : new PlayerProfile { gold = 12_000, gems = 300, stamina = 80, maxStamina = 100, constructionMaterials = 4_000, avatarLevel = 8 };
            SaveSystem.Save(p); SaveSystem.ResetCurrentProfileForTests();
            if (CardDatabase.Instance == null) Host("OwnerCardDb").AddComponent<CardDatabase>().Initialize();
        }

        private void OwnerRun(string name, int w, int h, bool richProfile, Func<GameObject> build)
        {
            string txt = Path.Combine(OwnerDir(), "owner_" + name + "_" + w + ".txt");
            try
            {
                OwnerFlags(out string flags);
                OwnerProfile(richProfile);
                GameObject canvas = build();
                if (canvas == null) { File.WriteAllText(txt, "BUILD ERROR: no canvas\n" + flags); return; }
                OwnerShot(name, w, h, canvas, flags);
            }
            catch (Exception e) { File.WriteAllText(txt, "BUILD ERROR: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            finally { OwnerFlagsReset(); }
        }

        private void OwnerShot(string name, int w, int h, GameObject canvasObj, string flags)
        {
            Canvas canvas = canvasObj.GetComponent<Canvas>() ?? canvasObj.GetComponentInParent<Canvas>();
            Camera cam = Host("OwnerCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            cam.cullingMask = 1 << canvasObj.layer;      // P2607: only the canvas layer: the screen camera used to draw the 3D Home scene again in orthographic view (the two giant NPC figures were that)
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            foreach (CanvasGroup g in canvasObj.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
            canvasObj.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (Camera other in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (other != cam && other.enabled && other.targetTexture != null) other.Render();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OwnerDir(), "owner_" + name + "_" + w + ".png"), tex.EncodeToPNG());
            var sb = new StringBuilder();
            int small = 0, texts = 0;
            foreach (Text t in canvasObj.GetComponentsInChildren<Text>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text)) continue;
                texts++;
                int px = t.resizeTextForBestFit ? Mathf.Max(0, t.cachedTextGenerator.fontSizeUsedForBestFit) : t.fontSize;
                if (px <= 0) px = t.fontSize;
                string path = t.transform.name; for (Transform p = t.transform.parent; p != null && p != canvasObj.transform; p = p.parent) path = p.name + "/" + path;
                float refPx = px * 1920f / w; bool isSmall = refPx < 14f; if (isSmall) small++;      // refPx: the EFFECTIVE rendered size (the best-fit result) in the 1920 design space; px is the size on this render
                string flat = t.text.Replace("\n", " / ");
                sb.AppendLine((isSmall ? "SMALL " : "      ") + px + "px (design " + Mathf.RoundToInt(refPx) + ") | " + path + " | " + flat.Substring(0, Mathf.Min(60, flat.Length)));
            }
            File.WriteAllText(Path.Combine(OwnerDir(), "owner_" + name + "_" + w + ".txt"), flags + "\nsize " + w + "x" + h + "\ntexts=" + texts + " small(effective design size <14px)=" + small + "\n" + sb);
            if (true)
            {   // P2540: is CONTINUE tappable: what the pointer hits at the button centre (the first RaycastAll hit must be the button or its child)
                var tap = new StringBuilder();
                foreach (Button btn in canvasObj.GetComponentsInChildren<Button>(false))
                {
                    Text bt = btn.GetComponentInChildren<Text>();
                    if (btn.name.IndexOf("continue", StringComparison.OrdinalIgnoreCase) < 0 && (bt == null || bt.text.ToUpperInvariant().IndexOf("CONTINUE", StringComparison.Ordinal) < 0)) continue;
                    Vector3 sp = cam.WorldToScreenPoint(btn.transform.TransformPoint(((RectTransform)btn.transform).rect.center));
                    var ped = new UnityEngine.EventSystems.PointerEventData(null) { position = sp };
                    var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                    foreach (GraphicRaycaster gr in canvasObj.GetComponentsInChildren<GraphicRaycaster>(true)) { var part = new List<UnityEngine.EventSystems.RaycastResult>(); gr.Raycast(ped, part); hits.AddRange(part); }
                    hits.Sort((a, b) => a.sortingLayer != b.sortingLayer ? b.sortingLayer.CompareTo(a.sortingLayer) : a.sortingOrder != b.sortingOrder ? b.sortingOrder.CompareTo(a.sortingOrder) : b.depth.CompareTo(a.depth));      // the order EventSystem uses: top-most first
                    Canvas hc = hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Canvas>() : null;
                    string first = hits.Count > 0 ? hits[0].gameObject.name + " (canvas " + (hc != null ? hc.name + " order " + hc.sortingOrder : "-") + ")" : "NOTHING";
                    bool own = hits.Count > 0 && (hits[0].gameObject.transform == btn.transform || hits[0].gameObject.transform.IsChildOf(btn.transform));
                    tap.AppendLine("TAPCHECK " + btn.name + " interactable=" + btn.interactable + " centre=" + sp + " firstHit=" + first + " -> " + (own ? "TAPPABLE" : "COVERED"));
                }
                if (tap.Length > 0) File.AppendAllText(Path.Combine(OwnerDir(), "owner_" + name + "_" + w + ".txt"), tap.ToString());
            }
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
        }

        private static GameObject OwnerCanvasOf(Component c) => c.GetComponentInParent<Canvas>() != null ? c.GetComponentInParent<Canvas>().gameObject : null;

        private const int W1 = 1257, H1 = 707, W2 = 1920, H2 = 1080;

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Home(int w, int h) => OwnerRun("home", w, h, true, () => BuildOwnerHome(w, h, false));

        // P2665: the Home with a LOW Stamina (10) and LOW Materials (40): the small "+" recharge entries show beside those two pills
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_HomeLow(int w, int h) => OwnerRun("home_low", w, h, true, () => BuildOwnerHome(w, h, true));

        private GameObject BuildOwnerHome(int w, int h, bool low)
        {
            if (low) { PlayerProfile lp = MyriadOfDragons.Data.SaveManager.SaveData; if (lp != null) { lp.stamina = 10; lp.constructionMaterials = 40; } }
            EmpireWorldPilot.AspectOverrideForTests = w / (float)h;      // the batch Editor window is 4:3: the Home camera takes the shape of the owner's window
            EmpireHomeHint.ForceUnseenForTests = true;      // P2686: the first-visit view: the hint is drawn
            try
            {
                EmpirePresenter.OpenAsHome = true;
                GameObject homeHost = Host("OwnerHome");
                homeHost.AddComponent<HomePagePresenter>().BuildHomePageUIForTests();      // P2686: the REAL Home: its route host (HomeRail_WorldMap / HomeRail_Chat) lives on the same object as the Empire, as in the player build
                var e = homeHost.AddComponent<EmpirePresenter>(); e.Initialize(onBackToHome: () => { });
                // The player build opens the 3D world as the Home in Play Mode only (EmpirePresenter.Initialize: Application.isPlaying); EditMode shows the 2D fallback. The same private opener is called here so the capture shows what the player gets.
                typeof(EmpirePresenter).GetMethod("OpenWorld3D", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(e, null);
                EmpireWorldPilot pilot = e.World3DForTests;
                if (pilot != null && pilot.Cam != null)
                {
                    var rt3d = new RenderTexture(w, h, 24); pilot.Cam.targetTexture = rt3d; pilot.Cam.aspect = w / (float)h;
                    typeof(EmpireWorldPilot).GetMethod("ApplyHomeTags", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(pilot, null);      // P2643: the player runs this every Update with the live camera size; EditMode ran it once at build with the editor window size
                    pilot.Cam.Render();
                    var bgGo = new GameObject("OwnerWorld3D", typeof(RectTransform), typeof(RawImage)); bgGo.transform.SetParent(e.CanvasObjectForTests.transform, false); bgGo.transform.SetAsFirstSibling();
                    UISharedFoundation.StretchFull((RectTransform)bgGo.transform); bgGo.GetComponent<RawImage>().texture = rt3d; bgGo.GetComponent<RawImage>().raycastTarget = false;
                    pilot.Cam.enabled = false;
                    pilot.gameObject.SetActive(false);      // P2607: the pilot scene is already in the RT; left active, the UI camera drew its world objects a second time (the two giant NPCs)
                }
                return e.CanvasObjectForTests;
            }
            finally { EmpireWorldPilot.AspectOverrideForTests = 0f; EmpireHomeHint.ForceUnseenForTests = false; }
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AvatarTabs(int w, int h) => OwnerRun("avatar_tabs", w, h, true, () => { var a = Host("OwnerAvatar").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { }); a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(0); return a.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AvatarDeckTab(int w, int h) => OwnerRun("avatar_deck", w, h, true, () => { var a = Host("OwnerAvatar").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { }); a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(2); return a.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Events(int w, int h) => OwnerRun("events", w, h, false, () => { var e = Host("OwnerEvents").AddComponent<EventsPresenter>(); e.Initialize(() => { }, (out string n, out string c) => { n = "Dragon Festival"; c = "2d 18h"; return true; }, () => { }); return GameObject.Find("EventsCanvas"); });

        // P2620: the Events hub as the shipped app reaches it when Home's banner source reports NO active event (the getter returns false)
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_EventsHub(int w, int h) => OwnerRun("events_hub", w, h, true, () => { var e = Host("OwnerEventsHub").AddComponent<EventsPresenter>(); e.Initialize(() => { }, (out string n, out string c) => { n = null; c = null; return false; }, () => { }); return e.CanvasObjectForTests; });

        // P2620: the same hub when the sandbox switch is OFF (what a build without sandbox data shows): must still read as a finished screen
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_EventsHubNoSandbox(int w, int h) => OwnerRun("events_hub_nosandbox", w, h, true, () =>
        {
            var f = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text); f.closed_test_sandbox = false; ReleaseFlags.SetSnapshotForTests(f);
            var e = Host("OwnerEventsHubNS").AddComponent<EventsPresenter>(); e.Initialize(() => { }, (out string n, out string c) => { n = null; c = null; return false; }, () => { }); return e.CanvasObjectForTests;
        });

        // P2625: non-English layout check at 1920: the StringTable language is set BEFORE the screen is built and put back to English after
        private void LocRun(string name, string lang, bool rich, Func<GameObject> build)
        {
            try { StringTable.SetLanguage(lang); Assert.AreEqual(lang, StringTable.Current, "the " + lang + " table must be loaded"); OwnerRun(name + "_" + lang, W2, H2, rich, build); }
            finally { StringTable.SetLanguage("en"); }
        }

        [Test] public void Owner_Loc_EmpireDefenseEntry([Values("de", "ru", "th", "ja")] string lang) => LocRun("loc_ed_entry", lang, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); return p.CanvasObjectForTests;
        });

        [Test] public void Owner_Loc_EmpireDefenseBoard([Values("de", "ru", "th", "ja")] string lang) => LocRun("loc_ed_board", lang, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); p.StartRun(0, 5);
            for (int l = 0; l < 3; l++) { var c = p.CoreForTests; for (int k = 0; k < c.Hand.Count; k++) if (c.Hand[k].Cost <= c.Resource) { p.PlaceForTests(k, l, 0); break; } }
            for (int t = 0; t < 4; t++) p.AdvanceForTests(5f);
            return p.CanvasObjectForTests;
        });

        [Test] public void Owner_Loc_CargoBoard([Values("de", "ru", "th", "ja")] string lang) => LocRun("loc_cargo", lang, false, () => OwnerCanvasOf(BuildWhFrontier("OwnerCargo", Cc10SystemId.Cargo).Root));

        [Test] public void Owner_Loc_BarracksDetail([Values("de", "ru", "th", "ja")] string lang) => LocRun("loc_barracks", lang, false, () => { var d = Host("OwnerBuilding").AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Barracks, () => { }); return GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); });

        [Test] public void Owner_Loc_CastleDetail([Values("de", "ru", "th", "ja")] string lang) => LocRun("loc_castle", lang, false, () => { var d = Host("OwnerBuilding").AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, () => { }); return GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Tavern(int w, int h) => OwnerRun("tavern", w, h, false, () => OwnerCanvasOf(BuildWhFrontier("OwnerTavern", Cc10SystemId.Missions).Root));      // every Tavern entry opens the Missions section (FrontierSectionLauncher.Open maps Tavern to Missions, D79 / D87): the poster scene; the mock snapshot supplies the three missions

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Embassy(int w, int h) => OwnerRun("embassy", w, h, false, () => { var p = Host("OwnerEmbassy").AddComponent<GuildHallEntryPresenter>(); p.Initialize(onBack: () => { }); p.HelpForTests(2); p.HelpForTests(4); p.OpenTilePanelForTests("EmbassyHelp", "EMBASSY HELP"); return p.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildMembers(int w, int h) => OwnerRun("guild_members", w, h, false, () =>
        {
            var client = new Cc10FrontierClient(new MockProofGuildGateway());
            var m = Host("OwnerGuildMembers").AddComponent<GuildHallManagementPresenter>(); m.Initialize(onBack: () => { }, clientOrNull: client);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult(); client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            return OwnerCanvasOf(m.RootForTests);
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildExpedition(int w, int h) => OwnerRun("guild_expedition", w, h, false, () => { var g = Host("OwnerGuildExp").AddComponent<GuildExpeditionPresenter>(); g.Initialize(onBack: () => { }); return GameObject.Find(GuildExpeditionPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Friends(int w, int h) => OwnerRun("friends", w, h, false, () => { var f = Host("OwnerFriends").AddComponent<FriendsPresenter>(); f.Initialize(() => { }, new MockProofFriendsGateway()); return f.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_FriendsSelected(int w, int h) => OwnerRun("friends_selected", w, h, false, () =>
        {
            var f = Host("OwnerFriendsSel").AddComponent<FriendsPresenter>(); f.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoFriendsGateway());
            f.RefreshFriendsForTests().GetAwaiter().GetResult();
            var row = f.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "FriendRow_0");
            if (row != null) row.onClick.Invoke();
            return f.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Donations(int w, int h) => OwnerRun("donations", w, h, false, () => { var p = Host("OwnerDonations").AddComponent<GuildHallEntryPresenter>(); p.Initialize(onBack: () => { }); p.OpenTilePanelForTests("Donations", "DONATIONS"); return p.CanvasObjectForTests; });

        // P2689: the Donations screen after DONATE and before CONFIRM: the cost and credit preview with CONFIRM / CANCEL (the sandbox balance is put back afterwards)
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_DonationsPreview(int w, int h) => OwnerRun("donations_preview", w, h, false, () =>
        {
            var p = Host("OwnerDonationsPreview").AddComponent<GuildHallEntryPresenter>(); p.Initialize(onBack: () => { }); p.OpenTilePanelForTests("Donations", "DONATIONS");
            foreach (var b in p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Btn_Donate") { b.onClick.Invoke(); break; }
            return p.CanvasObjectForTests;
        });

        // P2676: the Donations screen after one DONATE tap: the CREDITED plate names the +10 Guild Contribution (the sandbox balance is put back afterwards)
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_DonationsDonated(int w, int h) => OwnerRun("donations_donated", w, h, false, () =>
        {
            var state = MyriadOfDragons.Metagame.LocalSandboxState.Load(); string before = JsonUtility.ToJson(state.guildResearch); bool granted = state.guildStarterGranted;
            try
            {
                var p = Host("OwnerDonationsDonated").AddComponent<GuildHallEntryPresenter>(); p.Initialize(onBack: () => { }); p.OpenTilePanelForTests("Donations", "DONATIONS");
                foreach (var b in p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Btn_Donate") { b.onClick.Invoke(); break; }
                foreach (var b in p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Btn_DonateConfirm") { b.onClick.Invoke(); break; }
                return p.CanvasObjectForTests;
            }
            finally { var r = MyriadOfDragons.Metagame.LocalSandboxState.Load(); r.guildResearch = JsonUtility.FromJson<MyriadOfDragons.Empire.GuildResearchSession>(before); r.guildStarterGranted = granted; r.Save(); }
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_ChatTranslated(int w, int h) => OwnerRun("chat_translated", w, h, false, () =>
        {
            var c = Host("OwnerChatTr").AddComponent<ChatSocialPresenter>(); c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
            foreach (var b in c.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Btn_Translate") b.onClick.Invoke();      // the real click on every translate icon
            return c.CanvasObjectForTests;
        });

        [TestCase(W2, H2)]
        public void Owner_GuildResearchClicked(int w, int h) => OwnerRun("guild_research_clicked", w, h, true, () =>
        {
            string beforeJson = JsonUtility.ToJson(MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession());
            var seeded = MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession(); seeded.contribution = 200; MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(seeded);
            try
            {
                var host = Host("OwnerGuildResearchClick"); Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerGuildResearchClickCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false);
                var pres = GuildResearchPresenter.Open(cv.transform, () => { });
                foreach (var b in cv.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "CONTRIBUTE") { b.onClick.Invoke(); break; }      // the real click on the first CONTRIBUTE
                return cv.gameObject;
            }
            finally { MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(JsonUtility.FromJson<MyriadOfDragons.Empire.GuildResearchSession>(beforeJson)); }
        });

        [TestCase(W2, H2)]
        public void Owner_AvatarTrainingClicked(int w, int h) => OwnerRun("avatar_training_clicked", w, h, true, () =>
        {
            var a = Host("OwnerAvatarTrain").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { });
            var btn = a.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == AvatarPresenter.TrainingButtonName);
            if (btn != null) btn.onClick.Invoke();      // the real START tap
            return a.CanvasObjectForTests;
        });

        // P2673: the STORY pill tapped (the real click handler), the Story overlay drawn with its first line shown
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AvatarStoryTapped(int w, int h) => OwnerRun("avatar_story_tapped", w, h, true, () =>
        {
            MyriadOfDragons.Story.StoryOverlayPresenter story = null;
            AvatarPresenter.StoryPlayerOverrideForTests = seq => story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(seq, () => { });
            try
            {
                var a = Host("OwnerAvatarStory").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
                a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(0);
                var pill = a.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == AvatarPresenter.StoryPillName);
                Assert.IsNotNull(pill, "no STORY pill"); pill.onClick.Invoke();      // the pill's own handler (the real pointer tap is proven in ButtonFixClickTests)
                Assert.IsNotNull(story, "the tap did not build the Story overlay");
                ButtonFixClickTests.StoryRevealFirstLine(story);
                return story.CanvasObjectForTests;
            }
            finally { AvatarPresenter.StoryPlayerOverrideForTests = null; }
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Chat(int w, int h) => OwnerRun("chat", w, h, false, () => { var c = Host("OwnerChat").AddComponent<ChatSocialPresenter>(); c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway()); return c.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Inbox(int w, int h) => OwnerRun("inbox", w, h, false, () => { var m = Host("OwnerMail").AddComponent<MailInboxPresenter>(); m.Initialize(() => { }, new MyriadOfDragons.Frontier.MailClient(new MockProofMailGateway())); return m.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_PackReveal(int w, int h) => OwnerRun("pack_reveal", w, h, true, () =>
        {
            PlayerProfile demo = SaveSystem.CurrentProfile;
            Canvas shop = UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
            var result = new PackReceiptResult { Success = true, SkuId = CollectionPackCatalog.ScoutCacheSkuId };
            for (int i = 0; i < 6; i++) result.Draws.Add(new ResolvedPackDraw { CardId = demo.cardCollection[i * 7 % demo.cardCollection.Count], Rarity = i == 0 ? 5 : 3, DrawKind = i == 0 ? PackDrawKind.High : PackDrawKind.Normal });
            PackOpenOverlayPresenter.Show(shop.transform, result, null);
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform);
            if (runner != null) for (int i = 0; i < 3; i++) runner.RevealNextForTests();
            PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
            { var kv = shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName)?.GetComponent<PackOpenKitView>(); kv?.GetType().GetField("_bannerT", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(kv, 1f); kv?.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(kv, null); }      // EditMode never runs Update: it is what enables the button plates and hides their baked lock
            return shop.gameObject;
        });

        // P2665: the END of a draw: every card revealed, DRAW AGAIN beside CONTINUE and OPEN COLLECTION (affordable, and the broke variant with its reason)
        private GameObject OwnerPackEnd(bool broke)
        {
            PlayerProfile demo = SaveSystem.CurrentProfile;
            Canvas shop = UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
            var result = new PackReceiptResult { Success = true, SkuId = CollectionPackCatalog.ScoutCacheSkuId };
            for (int i = 0; i < 6; i++) result.Draws.Add(new ResolvedPackDraw { CardId = demo.cardCollection[i * 7 % demo.cardCollection.Count], Rarity = i == 0 ? 5 : 3, DrawKind = i == 0 ? PackDrawKind.High : PackDrawKind.Normal });
            result.Draws.Add(new ResolvedPackDraw { CardId = result.Draws[1].CardId, Rarity = 3, DrawKind = PackDrawKind.Normal });      // a real duplicate inside the pack: only this one reads EXTRA COPY
            PackOpenOverlayPresenter.Show(shop.transform, result, null, onOpenCollection: () => { }, ownershipProfile: null, onDrawAgain: () => { }, drawAgainGems: 800, drawAgainBlockedReason: broke ? "Not enough Gems" : null);
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform);
            if (runner != null) { for (int i = 0; i < 12; i++) runner.RevealNextForTests(); runner.Skip(); }
            PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
            { var kv = shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName)?.GetComponent<PackOpenKitView>(); kv?.GetType().GetField("_bannerT", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(kv, 1f); kv?.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(kv, null); }      // EditMode never runs Update: it is what enables the button plates and hides their baked lock
            return shop.gameObject;
        }

        // P2688: a Single Sigil draw (ONE card), the end state with DRAW AGAIN
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_PackRevealSingle(int w, int h) => OwnerRun("pack_single", w, h, true, () =>
        {
            PlayerProfile demo = SaveSystem.CurrentProfile;
            Canvas shop = UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
            var result = new PackReceiptResult { Success = true, SkuId = CollectionPackCatalog.SingleSigilSkuId };
            result.Draws.Add(new ResolvedPackDraw { CardId = demo.cardCollection[3], Rarity = 3, DrawKind = PackDrawKind.Normal });
            PackOpenOverlayPresenter.Show(shop.transform, result, null, onOpenCollection: () => { }, ownershipProfile: null, onDrawAgain: () => { }, drawAgainGems: 150, drawAgainBlockedReason: null);
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform);
            if (runner != null) { runner.Skip(); }
            PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
            { var kv = shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName)?.GetComponent<PackOpenKitView>(); kv?.GetType().GetField("_bannerT", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(kv, 1f); kv?.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(kv, null); }      // EditMode never runs Update: it is what enables the button plates and hides their baked lock
            return shop.gameObject;
        });

        [TestCase(W2, H2)] public void Owner_PackRevealEnd(int w, int h) => OwnerRun("pack_end", w, h, true, () => OwnerPackEnd(false));
        [TestCase(W2, H2)] public void Owner_PackRevealEndBroke(int w, int h) => OwnerRun("pack_end_broke", w, h, true, () => OwnerPackEnd(true));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Formation(int w, int h) => OwnerRun("formation", w, h, true, () => { var d = Host("OwnerFormation").AddComponent<DeckBuilderPresenter>(); d.Initialize(onBackToHome: () => { }, startOnFormation: true); return GameObject.Find("DeckBuilderCanvas"); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Cards(int w, int h) => OwnerRun("cards", w, h, true, () => { var c = Host("OwnerCards").AddComponent<CollectionPresenter>(); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { }); return c.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Deck(int w, int h) => OwnerRun("deck", w, h, true, () => { SeedOwnerDeck2(); var d = Host("OwnerDeck").AddComponent<DeckBuilderPresenter>(); d.Initialize(onBackToHome: () => { }); return GameObject.Find("DeckBuilderCanvas"); });

        /// <summary>P2680: capture setup only: Deck 2 gets ten owned cards that are not in Deck 1 (strongest by rarity first), so the compare panel shows two different totals. The profile shape and save code are untouched.</summary>
        private static void SeedOwnerDeck2()
        {
            PlayerProfile pr = MyriadOfDragons.Data.SaveManager.SaveData; if (pr == null || pr.cardProgression == null) return;
            var inDeck1 = new HashSet<string>(pr.activeDeckCardIds ?? new List<string>(), StringComparer.Ordinal);
            var db = CardDatabase.Instance; if (db == null) return;
            List<string> ids = pr.cardProgression.Where(r => r != null && !inDeck1.Contains(r.cardId) && db.GetCard(r.cardId) != null).Select(r => r.cardId).OrderByDescending(i => db.GetCard(i).Rarity).ThenBy(i => i, StringComparer.Ordinal).Take(10).ToList();
            if (ids.Count == 10) SavedDecks.Upsert(pr, DeckBuilderPresenter.SecondDeckId, "Deck 2", ids, null, p => true);
        }

        private GameObject OwnerShopTab(int tab) { var shop = Host("OwnerShop").AddComponent<ShopPresenter>(); shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { }); shop.SelectTabForTests(tab); return shop.CanvasObjectForTests; }

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_ShopFeatured(int w, int h) => OwnerRun("shop_featured", w, h, false, () => OwnerShopTab(0));
        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_ShopPacks(int w, int h) => OwnerRun("shop_packs", w, h, false, () => OwnerShopTab(1));
        // P2606: Empire Defense entry (D1-D3 + the saved deck) and a mid-wave board (3 towers, enemies in all lanes); own temp progress file
        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_EmpireDefenseEntry(int w, int h) => OwnerRun("empire_defense_entry", w, h, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); return p.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_EmpireDefenseBoard(int w, int h) => OwnerRun("empire_defense_board", w, h, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); p.StartRun(0, 5);
            int lane = 0;
            for (int guard = 0; guard < 8 && lane < 3; guard++)
            {
                var hand = p.CoreForTests.Hand; int pick = -1;
                for (int k = 0; k < hand.Count; k++) if (hand[k].Cost <= p.CoreForTests.Resource) { pick = k; break; }
                if (pick < 0) break; p.PlaceForTests(pick, lane, 0); lane++;
            }
            for (int t = 0; t < 4; t++) p.AdvanceForTests(5f);      // 20 s: wave 2 is walking in all three lanes
            return p.CanvasObjectForTests;
        });

        // P2613: the two result panels, reached by playing the run through the core (a win needs towers placed as the run goes; a loss needs none)
        private static void OwnerPlay(EmpireDefensePresenter p, bool place)
        {
            var c = p.CoreForTests;
            for (int step = 0; step < 600 && c.Outcome == MyriadOfDragons.EmpireDefense.EmpireDefenseOutcome.Running; step++)
            {
                if (place) for (int i = 0; i < c.Hand.Count; i++) { if (c.Hand[i].Cost > c.Resource) continue; bool done = false; for (int l = 0; l < 3 && !done; l++) for (int pd = 0; pd < 2 && !done; pd++) if (c.PadEmpty(l, pd)) { p.PlaceForTests(i, l, pd); done = true; } if (done) break; }
                p.AdvanceForTests(1f);
            }
        }

        [TestCase(W2, H2)] public void Owner_EmpireDefenseResultWin(int w, int h) => OwnerRun("empire_defense_result_win", w, h, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { });
            for (int seed = 1; seed <= 40; seed++) { p.StartRun(0, seed); OwnerPlay(p, true); if (p.CoreForTests.Outcome == MyriadOfDragons.EmpireDefense.EmpireDefenseOutcome.Won) break; }
            return p.CanvasObjectForTests;
        });

        [TestCase(W2, H2)] public void Owner_EmpireDefenseResultLose(int w, int h) => OwnerRun("empire_defense_result_lose", w, h, true, () =>
        {
            MyriadOfDragons.EmpireDefense.EmpireDefenseProgress.PathOverrideForTests = Path.Combine(Path.GetTempPath(), "owner_ed_" + Guid.NewGuid().ToString("N") + ".json");
            var p = Host("OwnerEmpireDefense").AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); p.StartRun(0, 5); OwnerPlay(p, false);
            return p.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_ShopSupplies(int w, int h) => OwnerRun("shop_supplies", w, h, false, () => OwnerShopTab(2));
        // P2608: the Supplies tab after one Pouch and one Crate purchase (own temp caps file, so no real slot data is touched): Pouch reads "limit reached", Crate "1 left", Gems drop in the wallet strip
        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_ShopSuppliesBought(int w, int h) => OwnerRun("shop_supplies_bought", w, h, false, () =>
        {
            ShopSupplyOffers.PathOverrideForTests = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "owner_caps_" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                PlayerProfile pr = SaveSystem.CurrentProfile; long now = ShopStaminaCatalog.NowUtcTicks();
                ShopSupplyOffers.TryBuy(pr, ShopSupplyOffers.Find("materials_pouch"), now); ShopSupplyOffers.TryBuy(pr, ShopSupplyOffers.Find("materials_crate"), now);
                return OwnerShopTab(2);
            }
            finally { }
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_ShopGems(int w, int h) => OwnerRun("shop_gems", w, h, false, () => { var g = Host("OwnerShopGems").AddComponent<ShopGemsPresenter>(); g.Initialize(); return g.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BuildingTrainingGrounds(int w, int h) => OwnerRun("building_tg", w, h, false, () => { var d = Host("OwnerBuilding").AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.TrainingGrounds, () => { }); return GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BuildingAcademy(int w, int h) => OwnerRun("building_academy", w, h, false, () => { var d = Host("OwnerBuilding").AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Academy, () => { }); return GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BarracksDeck(int w, int h) => OwnerRun("building_barracks_deck", w, h, true, () =>
        {
            var home = Host("OwnerBuildingRouteHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            var empire = Host("OwnerBuildingRouteEmpire").AddComponent<EmpirePresenter>();
            empire.Initialize(() => { });
            empire.OpenBuildingDetailForTests(MyriadOfDragons.Empire.EmpireBuildingKind.Barracks);
            Button deck = null;
            foreach (Button candidate in GameObject.Find(EmpireBuildingDetailPresenter.CanvasName).GetComponentsInChildren<Button>(true))
                if (candidate.name == "Btn_Fn_Deck") { deck = candidate; break; }
            Assert.IsNotNull(deck, "Barracks detail must expose the DECK feature button.");
            deck.onClick.Invoke();
            return GameObject.Find("DeckBuilderCanvas");
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BattleCombat(int w, int h) => OwnerRun("battle_combat", w, h, false, () =>
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            b.ApplyBattleLayoutProfileForTests(w, h);      // ForScreen(1257, 707) = Compact1280
            b.ForceStageBoardForTests = true;
            PlaceDemoLineup(b, 3);
            b.StartBattleForTests();
            for (int i = 0; i < 2; i++) b.AdvanceTickWithFeedbackForTests();
            // Under Battle V2 the mirrored enemy casts on the first ticks and a spell with a clip opens a full-screen opaque SpellClipPanel (VideoPlayer, 3 s): EditMode never prepares the video, so the panel stays solid black over the arena. The harness removes it so the board is visible (in the game the clip plays, then the panel is destroyed).
            foreach (Transform t in GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "SpellClipPanel") t.gameObject.SetActive(false);
            return GameObject.Find("Canvas");
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_BattleWindow(int w, int h) => OwnerRun("battle_window", w, h, false, () =>
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            b.ApplyBattleLayoutProfileForTests(w, h);
            b.ForceStageBoardForTests = true;
            PlaceDemoLineup(b, 3);
            b.StartBattleForTests();
            for (int i = 0; i < 12 && !b.Battle.IsReinforcementWindowOpen; i++) b.AdvanceTickWithFeedbackForTests();      // the first reinforcement window (the strip is drawn only while a window is open under Battle V2)
            foreach (Transform t in GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "SpellClipPanel") t.gameObject.SetActive(false);
            return GameObject.Find("Canvas");
        });

        [Test]
        public void Owner_BuildingKind([Values(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)] int idx, [Values(W1, W2)] int w)
        {
            var k = (MyriadOfDragons.Empire.EmpireBuildingKind)idx;
            OwnerRun("buildingkind_" + k.ToString().ToLowerInvariant(), w, w == W1 ? H1 : H2, false, () => { var d = Host("OwnerBuilding").AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(k, () => { }); return GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); });
        }
        private GameObject OwnerResult(int avatarLevel, bool popup, bool win, int stars, int w, int h)
        {
            if (popup) MotionPolicy.ReduceMotion = true;      // EditMode runs no coroutines: the level-up popup shows as its still frame (what Reduced Motion draws); the same popup, the same layout
            else MotionPolicy.ReduceMotion = false;
            var b = SpawnBattle(10, avatarLevel);
            b.ApplyBattleLayoutProfileForTests(w, h);
            if (!popup) b.SuppressLevelUpPopupForTests(true);
            b.ForceMatchEndForTests(win, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            if (win && stars > 0) b.ForceStarsForTests(stars);
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            return GameObject.Find("Canvas");
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_BattleResultWin(int w, int h) => OwnerRun("result_win", w, h, false, () => OwnerResult(10, false, true, 2, w, h));
        /// <summary>The level-up popup (LevelProgress.ShowLevelUp) over a result-like canvas, with the beta end card and the FEEDBACK link built under it (the order of the result flow), so a tap check sees whether anything covers CONTINUE. A match no longer raises the Avatar level (training does), so the popup is shown directly.</summary>
        private GameObject OwnerLevelUpPopup(int level)
        {
            MotionPolicy.ReduceMotion = true;      // EditMode runs no coroutines: the still frame (PopIn finished)
            if (UnityEngine.EventSystems.EventSystem.current == null) { var es = Host("OwnerEventSystem"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>(); }
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("OwnerLevelUpCanvas", new Vector2(1920, 1080));
            var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(canvas.transform, false); UISharedFoundation.StretchFull((RectTransform)bg.transform); bg.GetComponent<Image>().color = new Color(0.1f, 0.14f, 0.12f, 1f);
            DemoEndCard.ShowOnce(canvas.transform); ResultFeedbackLink.Build(canvas.transform);
            LevelProgress.ShowLevelUp(canvas.transform, level, () => { });
            return canvas.gameObject;
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_LevelUp(int w, int h) => OwnerRun("levelup", w, h, false, () => OwnerLevelUpPopup(11));
        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_LevelUpTier(int w, int h) => OwnerRun("levelup_tier", w, h, false, () => OwnerLevelUpPopup(10));
        /// <summary>P2546: the tester kit under beta_unlock_all: the bootstrap loads the profile (it applies the kit), then the Shop and the Cards screens are built from that profile.</summary>
        private PlayerProfile OwnerKitProfile()
        {
            var b = SpawnBattle(10, 20);      // GameBootstrap.Initialize loads the profile and runs the starter grant, which applies the kit
            b.EnsureApprovedStarterCollectionGranted();
            return SaveSystem.CurrentProfile;
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_KitShop(int w, int h) => OwnerRun("kit_shop", w, h, false, () => { PlayerProfile p = OwnerKitProfile(); var shop = Host("OwnerKitShop").AddComponent<ShopPresenter>(); shop.Initialize(p, onBackToHome: () => { }); shop.SelectTabForTests(0); File.WriteAllText(Path.Combine(OwnerDir(), "kit_profile_" + w + ".txt"), "gold=" + p.gold + " gems=" + p.gems + " materials=" + p.constructionMaterials + " stamina=" + p.stamina + "/" + p.maxStamina + " ownedCards=" + (p.cardProgression != null ? p.cardProgression.Count : -1) + " minCopies=" + (p.cardProgression != null && p.cardProgression.Count > 0 ? System.Linq.Enumerable.Min(p.cardProgression, r => r.copyCount) : -1) + " dbCards=" + CardDatabase.Instance.AllCards.Count); return shop.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_KitCards(int w, int h) => OwnerRun("kit_cards", w, h, false, () => { OwnerKitProfile(); var c = Host("OwnerKitCards").AddComponent<CollectionPresenter>(); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { }); return c.CanvasObjectForTests; });
        // ---- P2545: the screens nobody had seen under the shipped flags ----
        [Test] public void Owner_SettingsSection([Values(0, 1, 2, 3, 4, 5)] int idx, [Values(W1, W2)] int w) => OwnerRun("settings_s" + idx, w, w == W1 ? H1 : H2, false, () => { var st = Host("OwnerSettings").AddComponent<SettingsPresenter>(); st.Initialize(() => { }, null, () => { }); st.SelectSectionForTests(idx); return st.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CampaignHub(int w, int h) => OwnerRun("campaign_hub", w, h, true, () => { var c = Host("OwnerCampaign").AddComponent<CampaignMapPresenter>(); c.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig); return c.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CampaignLevel1(int w, int h) => OwnerRun("campaign_level1", w, h, true, () => { var c = Host("OwnerCampaign").AddComponent<CampaignMapPresenter>(); c.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig); c.OpenChapterViewForTests(1); return c.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CampaignStagePopup(int w, int h) => OwnerRun("campaign_popup", w, h, true, () => { var c = Host("OwnerCampaign").AddComponent<CampaignMapPresenter>(); c.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig); c.OpenChapterViewForTests(1); c.OpenBigStagePanelForTests(0, "1-1"); return c.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CampaignStars(int w, int h) => OwnerRun("campaign_stars", w, h, true, () =>
        {
            PlayerProfile pr = SaveSystem.CurrentProfile;
            if (pr.claimedStageRewardIds == null) pr.claimedStageRewardIds = new List<string>();
            foreach (string id in new[] { "1-1", "1-2", "1-3" }) if (!pr.claimedStageRewardIds.Contains(id)) pr.claimedStageRewardIds.Add(id);
            MyriadOfDragons.Save.StageStarsStore.Record("1-1", 3); MyriadOfDragons.Save.StageStarsStore.Record("1-2", 2); MyriadOfDragons.Save.StageStarsStore.Record("1-3", 1);
            var c = Host("OwnerCampaign").AddComponent<CampaignMapPresenter>(); c.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig); c.OpenChapterViewForTests(1); return c.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Spells(int w, int h) => OwnerRun("spells", w, h, true, () => { var sp = Host("OwnerSpells").AddComponent<SpellLoadoutPickerPresenter>(); sp.Initialize(onBack: () => { }); return GameObject.Find(SpellLoadoutPickerPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Quests(int w, int h) => OwnerRun("quests", w, h, true, () => { var q = Host("OwnerQuests").AddComponent<DailyLoginQuestsPresenter>(); q.Initialize(() => { }, null, null, () => { }); return q.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_LoginClaimDay5(int w, int h) => OwnerRun("login_claim", w, h, true, () =>
        {
            var q = Host("OwnerClaim").AddComponent<DailyLoginQuestsPresenter>(); q.Initialize(() => { }, null, null, () => { });
            var d = MyriadOfDragons.Season.DailyLoginQuestsService.LoginDay(4);
            var res = new MyriadOfDragons.Season.DailyLoginQuestClaimResult { Status = MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, SlotIndex = 4, GoldGranted = d.Gold };
            var m = DailyLoginClaimMoment.Start(q.CanvasObjectForTests.transform, res, () => { }); m.Tick(1.6f);
            return q.CanvasObjectForTests;
        });

        private GameObject OwnerClaimWith(MyriadOfDragons.Season.DailyLoginQuestClaimResult res)
        {
            var q = Host("OwnerClaim").AddComponent<DailyLoginQuestsPresenter>(); q.Initialize(() => { }, null, null, () => { });
            var m = DailyLoginClaimMoment.Start(q.CanvasObjectForTests.transform, res, () => { }); m.Tick(1.6f);
            return q.CanvasObjectForTests;
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_LoginClaimGems(int w, int h) => OwnerRun("login_claim_gems", w, h, true, () => OwnerClaimWith(new MyriadOfDragons.Season.DailyLoginQuestClaimResult { Status = MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, SlotIndex = 2, GemsGranted = 25, GoldGranted = 150 }));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_LoginClaimMaterials(int w, int h) => OwnerRun("login_claim_materials", w, h, true, () => OwnerClaimWith(new MyriadOfDragons.Season.DailyLoginQuestClaimResult { Status = MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, SlotIndex = 4, MaterialsGranted = 60, EventMedalsGranted = 5 }));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WarRoomList(int w, int h) => OwnerRun("warroom_list", w, h, false, () => { var wr = Host("OwnerWarRoom").AddComponent<TacticalPuzzlePresenter>(); wr.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), () => { }); return GameObject.Find(TacticalPuzzlePresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WarRoomPuzzle(int w, int h) => OwnerRun("warroom_puzzle", w, h, false, () =>
        {
            var wr = Host("OwnerWarRoom").AddComponent<TacticalPuzzlePresenter>(); var puzzles = TacticalPuzzleLibrary.AvailablePuzzles(); wr.Initialize(puzzles, () => { });
            for (int i = 0; i < puzzles.Count; i++) { if (puzzles[i] == null || puzzles[i].PlayerBoard == null || puzzles[i].PlayerBoard.Count == 0) continue; if (wr.OpenSlotForTests(i)) break; }
            return wr.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CargoBoard(int w, int h) => OwnerRun("cargo", w, h, false, () => OwnerCanvasOf(BuildWhFrontier("OwnerCargo", Cc10SystemId.Cargo).Root));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_TitleLanding(int w, int h) => OwnerRun("title_landing", w, h, false, () => { bool seal = StartupSoftLandingPresenter.SealPage; StartupSoftLandingPresenter.SealPage = false; try { var s2 = Host("OwnerLanding").AddComponent<StartupSoftLandingPresenter>(); s2.Initialize(); return s2.CanvasObjectForTests; } finally { StartupSoftLandingPresenter.SealPage = seal; } });      // P2681: SealPage (on in the shipping build) makes the first screen the Terms panel for every launch; this capture turns it off to show the login / Continue landing that is otherwise never reached

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Terms(int w, int h) => OwnerRun("terms", w, h, false, () => { var s2 = Host("OwnerTerms").AddComponent<StartupSoftLandingPresenter>(); s2.Initialize(); typeof(StartupSoftLandingPresenter).GetMethod("BuildConsentPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s2, null); return s2.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)] public void Owner_LevelUpPopup(int w, int h) => OwnerRun("levelup_popup", w, h, false, () => OwnerLevelUpPopup(11));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Title(int w, int h) => OwnerRun("title", w, h, false, () => { bool was = StartupConsent.Given; StartupConsent.Set(true); try { var s2 = Host("OwnerTitle").AddComponent<StartupSoftLandingPresenter>(); s2.Initialize(); return s2.CanvasObjectForTests; } finally { StartupConsent.Set(was); } });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_Loading(int w, int h) => OwnerRun("loading", w, h, false, () => { Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerLoadingCanvas", new Vector2(1920, 1080)); var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(cv.transform, false); UISharedFoundation.StretchFull((RectTransform)bg.transform); bg.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.09f, 1f); LoadingSigilOverlay.Show(cv.transform); return cv.gameObject; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_LoginWelcome(int w, int h) => OwnerRun("login_welcome", w, h, false, () => { var prov = MyriadOfDragons.Account.AccountProviderPolicy.Offered(MyriadOfDragons.Account.AccountPlatform.Android, new MyriadOfDragons.Account.ProviderAvailability { google = true, facebook = true, apple = true }); var lw = LoginWelcomePresenter.Show(Host("OwnerLoginWelcome"), prov, _ => { }, () => { }); return lw.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AccountAge(int w, int h) => OwnerRun("account_age", w, h, false, () => AgeScreenPresenter.Show(Host("OwnerAge"), () => { }).CanvasObjectForTests);

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AccountDelete(int w, int h) => OwnerRun("account_delete", w, h, false, () => { var del = DeleteAccountFlow.Show(Host("OwnerDelete"), null); del.ShowStepForTests(1); return GameObject.Find("DeleteAccountCanvas"); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AccountLink(int w, int h) => OwnerRun("account_link", w, h, false, () => { AccountLinkPrompt.Show(Host("OwnerLink"), null, new List<MyriadOfDragons.Account.AccountProvider> { MyriadOfDragons.Account.AccountProvider.Google, MyriadOfDragons.Account.AccountProvider.Facebook }); return GameObject.Find("AccountLinkCanvas"); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_MemoryExpedition(int w, int h) => OwnerRun("memory", w, h, false, () => { var m = Host("OwnerMemory").AddComponent<MemoryExpeditionPresenter>(); m.Initialize(onBack: () => { }); return GameObject.Find(MemoryExpeditionPresenter.CanvasName); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_VeinRelay(int w, int h) => OwnerRun("veinrelay", w, h, false, () =>
        {
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1, nodes = Array.Empty<Cc10MapNodeDto>(), phases = Array.Empty<Cc10PhaseDto>(),
                minigame = new Cc10MinigameSessionDto { sessionId = "demo-relay", seed = "demo-seed", rulesetVersion = "demo-v1", status = Cc10MinigameStatus.Active, startedUtcMs = 1000, expiresUtcMs = 3100000 } };
            var client = new Cc10FrontierClient(new MapGateway { Snap = snap }, new Cc10ServerClock(() => 1000)); client.RefreshAsync().GetAwaiter().GetResult();
            var p = Host("OwnerVein").AddComponent<Cc10FrontierPresenter>(); p.Initialize(() => { }, client);
            typeof(Cc10FrontierPresenter).GetMethod("OpenMinigamePlaySurface", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, new object[] { snap.minigame });
            return p.Root.GetComponentInParent<Canvas>().gameObject;
        });
        // ---- P2545 v2: the rest of the UNSEEN rows ----
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AvatarSpellsTab(int w, int h) => OwnerRun("avatar_spells", w, h, true, () => { var a = Host("OwnerAvatar").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { }); a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(1); return a.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AvatarBonusesTab(int w, int h) => OwnerRun("avatar_bonuses", w, h, true, () => { var a = Host("OwnerAvatar").AddComponent<AvatarPresenter>(); a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { }); a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(3); return a.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AcademyResearch(int w, int h) => OwnerRun("academy_research", w, h, true, () => { var host = Host("OwnerAcademyResearch"); Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerResearchCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false); EmpireResearchPresenter.Open(cv.transform, () => { }); return cv.gameObject; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildResearch(int w, int h) => OwnerRun("guild_research", w, h, true, () => { var host = Host("OwnerGuildResearch"); Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerGuildResearchCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false); GuildResearchPresenter.Open(cv.transform, () => { }); return cv.gameObject; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildLanding(int w, int h) => OwnerRun("guild_landing", w, h, true, () => { var g = Host("OwnerGuildLanding").AddComponent<GuildHallEntryPresenter>(); g.Initialize(onBack: () => { }); return g.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildHallPositions(int w, int h) => OwnerRun("guild_hall", w, h, true, () => { var g = Host("OwnerGuildHall").AddComponent<GuildHallEntryPresenter>(); g.Initialize(onBack: () => { }); g.OpenTilePanelForTests("Management", "Positions"); return g.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildStore(int w, int h) => OwnerRun("guild_store", w, h, true, () => { var g = Host("OwnerGuildStore").AddComponent<GuildHallEntryPresenter>(); g.Initialize(onBack: () => { }); g.OpenGuildStoreForTests(); return g.CanvasObjectForTests; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_GuildRankings(int w, int h) => OwnerRun("guild_rankings", w, h, false, () => OwnerCanvasOf(BuildWhFrontier("OwnerGuildRank", Cc10SystemId.GuildRankings).Root));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WarRoomIntro(int w, int h) => OwnerRun("warroom_intro", w, h, false, () =>
        {
            var pr = MyriadOfDragons.Data.SaveManager.SaveData; if (pr != null && pr.seenChapters != null) pr.seenChapters.Remove(TacticalPuzzlePresenter.IntroChapterId);
            var wr = Host("OwnerWarRoomIntro").AddComponent<TacticalPuzzlePresenter>(); var puzzles = TacticalPuzzleLibrary.AvailablePuzzles(); wr.Initialize(puzzles, () => { });
            wr.OpenSlot(0); Debug.Log("[WARROOMINTRO] visible=" + wr.WarRoomIntroVisibleForTests + " pending=" + TacticalPuzzlePresenter.IntroPending());
            return wr.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_TutorialPointer(int w, int h) => OwnerRun("tutorial_pointer", w, h, true, () => { var host = Host("OwnerTutorial"); Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerTutorialCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false); var tbg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); tbg.transform.SetParent(cv.transform, false); UISharedFoundation.StretchFull((RectTransform)tbg.transform); tbg.GetComponent<Image>().color = new Color(0.85f, 0.75f, 0.45f, 1f); TutorialPointerOverlay.Show(cv.transform, TutorialPointerOverlay.Step.Campaign, new Rect(820f, 420f, 280f, 120f), () => { }, () => { }); return cv.gameObject; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_CardsSacrifice(int w, int h) => OwnerRun("cards_sacrifice", w, h, true, () =>
        {
            var c = Host("OwnerSacrifice").AddComponent<CollectionPresenter>(); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            var ids = c.VisibleCardIdsForTests; string pick = ids != null && ids.Count > 0 ? ids[0] : null;
            var dup = MyriadOfDragons.Data.SaveManager.SaveData?.cardProgression?.Find(r => r != null && r.copyCount >= 2 && ids != null && ids.Contains(r.cardId)); if (dup != null) pick = dup.cardId;
            if (pick != null) c.ShowDetailForTests(pick);
            c.BeginSacrificeSelectionForTests();      // P2680: no pick made, so the line must read FODDER 0/N
            return c.CanvasObjectForTests;
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_AccountReport(int w, int h) => OwnerRun("account_report", w, h, false, () => { ReportBlockModal.Show(Host("OwnerReport"), "Brienne", "You are a coward and a fool.", "12:04"); return GameObject.Find("ReportBlockCanvas") ?? GameObject.FindObjectOfType<Canvas>()?.gameObject; });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_StoryOverlay(int w, int h) => OwnerRun("story_overlay", w, h, true, () =>
        {
            var seq = MyriadOfDragons.Story.StoryDatabase.GetSequence("1-1_pre");
            Assert.IsNotNull(seq, "no story sequence found");
            typeof(MyriadOfDragons.Story.StoryOverlayPresenter).GetMethod("Initialize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(Host("OwnerStory").AddComponent<MyriadOfDragons.Story.StoryOverlayPresenter>(), new object[] { seq, (System.Action)(() => { }) });
            return GameObject.Find("StoryCanvas");
        });
        // ---- P2598: false-colour pass of the Home scene: every Renderer gets a unique flat unlit colour; the legend and the colours under the white streaks name the renderer ----
        [Test]
        public void Owner_HomeFalseColour()
        {
            const int w = 1920, h = 1080;
            EmpireWorldPilot.AspectOverrideForTests = w / (float)h;
            try
            {
                OwnerFlags(out string fcFlags); OwnerProfile(true);
                EmpirePresenter.OpenAsHome = true;
                var e = Host("OwnerHomeFc").AddComponent<EmpirePresenter>(); e.Initialize(onBackToHome: () => { });
                typeof(EmpirePresenter).GetMethod("OpenWorld3D", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(e, null);
                EmpireWorldPilot pilot = e.World3DForTests; Assert.IsNotNull(pilot);
                var sb = new System.Text.StringBuilder(); var legend = new System.Collections.Generic.List<KeyValuePair<Color32, string>>();
                Shader flat = Shader.Find("Unlit/Color"); int i = 0;
                foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    if (r == null || !r.enabled || r.gameObject.scene.IsValid() == false) continue;
                    var c = new Color32((byte)(16 + (i % 15) * 16), (byte)(16 + ((i / 15) % 15) * 16), (byte)(16 + (i / 225) * 16), 255); i++;
                    var mats = r.sharedMaterials; for (int k = 0; k < mats.Length; k++) mats[k] = new Material(flat) { color = c }; r.sharedMaterials = mats;
                    string path = r.name; Transform t = r.transform.parent; while (t != null) { path = t.name + "/" + path; t = t.parent; }
                    legend.Add(new KeyValuePair<Color32, string>(c, path + " [" + r.GetType().Name + "]"));
                    sb.AppendLine(c.r + "," + c.g + "," + c.b + " = " + path + " [" + r.GetType().Name + "]");
                }
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 1; pilot.Cam.targetTexture = rt; pilot.Cam.aspect = w / (float)h;
                var clearBefore = pilot.Cam.clearFlags; pilot.Cam.clearFlags = CameraClearFlags.SolidColor; pilot.Cam.backgroundColor = Color.black; RenderSettings.fog = false; pilot.Cam.allowMSAA = false;
                pilot.Cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(OwnerDir(), "owner_home_falsecolour.png"), tex.EncodeToPNG());
                string Name(Color32 px) { string best = "(background/none)"; int bd = 3 * 3 * 4; foreach (var kv in legend) { int d = Mathf.Abs(kv.Key.r - px.r) + Mathf.Abs(kv.Key.g - px.g) + Mathf.Abs(kv.Key.b - px.b); if (d < bd) { bd = d; best = kv.Value; } } return best; }
                void Probe(string label, Vector2 a, Vector2 b)
                {
                    var counts = new System.Collections.Generic.Dictionary<string, int>();
                    for (int s2 = 0; s2 <= 60; s2++) { Vector2 p = Vector2.Lerp(a, b, s2 / 60f); for (int dy = -6; dy <= 6; dy += 3) for (int dx = -6; dx <= 6; dx += 3) { string nm = Name(tex.GetPixel((int)p.x + dx, h - 1 - ((int)p.y + dy))); counts[nm] = counts.TryGetValue(nm, out int n0) ? n0 + 1 : 1; } }
                    sb.AppendLine("PROBE " + label + ":"); foreach (var kv in counts) sb.AppendLine("   " + kv.Value + " x " + kv.Key);
                }
                Probe("streak upper middle (650,80)->(1290,440)", new Vector2(650, 80), new Vector2(1290, 440));
                Probe("big NPC left (440,250)->(500,340)", new Vector2(440, 250), new Vector2(500, 340));
                Probe("big NPC dwarf (590,150)->(650,300)", new Vector2(590, 150), new Vector2(650, 300));
                Probe("right third (1500,300)->(1700,900)", new Vector2(1500, 300), new Vector2(1700, 900));
                Probe("streak over water (440,750)->(600,1000)", new Vector2(440, 750), new Vector2(600, 1000));
                Probe("long diagonal strip (700,150)->(1200,450)", new Vector2(700, 150), new Vector2(1200, 450));
                sb.AppendLine("RENDERERS projected near the big figures:");
                foreach (Renderer rr2 in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    if (rr2 == null || !rr2.enabled) continue; Vector3 sp = pilot.Cam.WorldToScreenPoint(rr2.bounds.center); Vector3 top = pilot.Cam.WorldToScreenPoint(rr2.bounds.center + Vector3.up * rr2.bounds.extents.y); Vector3 bot = pilot.Cam.WorldToScreenPoint(rr2.bounds.center - Vector3.up * rr2.bounds.extents.y);
                    float hpx = Mathf.Abs(top.y - bot.y); Vector2 c2 = new Vector2(sp.x, h - sp.y);
                    if (sp.z > 0f && (Vector2.Distance(c2, new Vector2(470, 280)) < 110f || Vector2.Distance(c2, new Vector2(620, 215)) < 110f) && hpx > 70f) sb.AppendLine("   " + rr2.transform.parent?.name + "/" + rr2.name + " [" + rr2.GetType().Name + "] centre=" + c2 + " heightPx=" + hpx + " scale=" + rr2.transform.lossyScale);
                }
                // P2607: every Graphic (canvas space), Animator, SkinnedMeshRenderer and SpriteRenderer within 150 px of the four candidate points
                {
                    var pts = new[] { new Vector2(465, 270), new Vector2(620, 210), new Vector2(700, 405), new Vector2(930, 315) };
                    bool Near(Vector2 q) { foreach (var pp in pts) if (Vector2.Distance(q, pp) < 150f) return true; return false; }
                    sb.AppendLine("P2607 SCENE OBJECTS near the figures:");
                    RectTransform cvRt = (RectTransform)e.CanvasObjectForTests.transform;
                    foreach (UnityEngine.UI.Graphic gfx in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Include))
                    {
                        Vector3 lp = cvRt.InverseTransformPoint(gfx.rectTransform.TransformPoint(gfx.rectTransform.rect.center)); Vector2 px = new Vector2(lp.x + cvRt.rect.width * 0.5f, cvRt.rect.height * 0.5f - lp.y) * (1920f / cvRt.rect.width);
                        if (Near(px) && gfx.rectTransform.rect.width > 40f) { string ch = gfx.name; Transform t3 = gfx.transform.parent; while (t3 != null) { ch = t3.name + "/" + ch; t3 = t3.parent; } sb.AppendLine("   GRAPHIC " + ch + " [" + gfx.GetType().Name + "] active=" + gfx.gameObject.activeInHierarchy + " size=" + gfx.rectTransform.rect.size + " px=" + px); }
                    }
                    sb.AppendLine("ALL ACTIVE GRAPHICS taller than 110:");
                    foreach (UnityEngine.UI.Graphic g2 in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Exclude))
                        if (g2.rectTransform.rect.height > 110f && g2.color.a > 0.05f) { string ch = g2.name; Transform t3 = g2.transform.parent; int d = 0; while (t3 != null && d++ < 6) { ch = t3.name + "/" + ch; t3 = t3.parent; } string spr = g2 is UnityEngine.UI.Image im2 && im2.sprite != null ? im2.sprite.name : (g2 is UnityEngine.UI.RawImage ri2 && ri2.texture != null ? ri2.texture.name : ""); sb.AppendLine("   " + ch + " [" + g2.GetType().Name + "] " + g2.rectTransform.rect.size + " " + spr); }
                    foreach (Component comp in UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Include))
                    {
                        if (!(comp is Animator || comp is SkinnedMeshRenderer || comp is SpriteRenderer)) continue;
                        Vector3 sp = pilot.Cam.WorldToScreenPoint(comp.transform.position); Vector2 px = new Vector2(sp.x, h - sp.y);
                        if (sp.z > 0f && Near(px)) { string ch = comp.name; Transform t3 = comp.transform.parent; while (t3 != null) { ch = t3.name + "/" + ch; t3 = t3.parent; } sb.AppendLine("   " + comp.GetType().Name + " " + ch + " layer=" + comp.gameObject.layer + " active=" + comp.gameObject.activeInHierarchy + " px=" + px + " scale=" + comp.transform.lossyScale); }
                    }
                }
                foreach (var pt in new[] { new Vector2(470, 270), new Vector2(620, 210) })
                {
                    sb.AppendLine("UI GRAPHICS at " + pt + ":");
                    foreach (UnityEngine.UI.Graphic gfx in e.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
                    {
                        var corners = new Vector3[4]; gfx.rectTransform.GetWorldCorners(corners); var rr = new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                        Vector2 canvasPt = new Vector2(pt.x / 1920f * ((RectTransform)e.CanvasObjectForTests.transform).rect.width, (1f - pt.y / 1080f) * ((RectTransform)e.CanvasObjectForTests.transform).rect.height);
                        Vector3 local = e.CanvasObjectForTests.transform.InverseTransformPoint(new Vector3(rr.center.x, rr.center.y, 0f));
                        var rct = gfx.rectTransform; Vector2 lp; RectTransformUtility.ScreenPointToLocalPointInRectangle(rct, canvasPt, null, out lp);
                        string spr = gfx is UnityEngine.UI.Image im && im.sprite != null ? im.sprite.name : (gfx is UnityEngine.UI.RawImage ri && ri.texture != null ? ri.texture.name : "");
                        sb.AppendLine("   " + gfx.name + " size=" + rct.rect.size + " sprite=" + spr);
                    }
                }
                File.WriteAllText(Path.Combine(OwnerDir(), "owner_home_falsecolour.txt"), sb.ToString());
                pilot.Cam.targetTexture = null; rt.Release();
            }
            finally { EmpireWorldPilot.AspectOverrideForTests = 0f; OwnerFlagsReset(); }
        }
    }
}
