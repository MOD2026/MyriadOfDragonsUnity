using System;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>GUILD HALL V1 art shell. Actions refuse while OpenValues stay OPEN.</summary>
    public class GuildHallEntryPresenter : MonoBehaviour
    {
        public enum GuildResearchRoute { ExistingCc10, WhSandbox }
        public static Func<bool> GuildResearchSandboxEnabled = () => false;
        public static Action<Transform, Action> OpenWhGuildResearch;

        public static void OpenEmbassyHelp(Transform parent, Action onClose = null)
        {
            if (parent == null) return;
            GuildHallEntryPresenter presenter = parent.GetComponent<GuildHallEntryPresenter>();
            if (presenter == null) presenter = parent.gameObject.AddComponent<GuildHallEntryPresenter>();
            presenter._canvasObj = parent.gameObject;
            presenter.OpenEmbassyScreen(StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP"));
        }

        public static GuildResearchRoute ResearchRouteFor(bool sandboxEnabled) => sandboxEnabled ? GuildResearchRoute.WhSandbox : GuildResearchRoute.ExistingCc10;

        public const string CanvasName = "GuildHallEntryCanvas";
        public const string KitFolder = "UI/Guild4DV1/backdrops/";      // the scene-only 4D backdrops; existing tests read these constants
        public const string BackdropSpriteName = "GuildLanding_Backdrop_1920x1080";
        public const string StoreBackdropSpriteName = "GuildStore_Backdrop_1920x1080";

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;

        public void Initialize(Action onBack)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) && !MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) { onBack?.Invoke(); return; } // CR-71 / CR-424; beta_unlock_all opens the closed-test route
            GuildResearchSandboxEnabled = () => MyriadOfDragons.Metagame.ReleaseFlags.GuildResearchSandboxEnabled;
            OpenWhGuildResearch = OpenWhGuildResearchPresenter;
            _onBack = onBack;
            BuildUI();
            ScreenInputGuard.Apply(_canvasObj);
        }


        public void PressEntryForTests() => OpenGuildExpedition();

        private static void OpenWhGuildResearchPresenter(Transform parent, Action onClose)
        {
            GuildResearchPresenter.Open(parent, onClose);      // GUILDUI: this used to look the type up by name in "Assembly-CSharp"; the scripts live in MyriadOfDragons.Runtime, so the lookup returned null and the GUILD RESEARCH tile did nothing
        }


        private void BuildUI()
        {
            TeardownUI();
            // Do not CleanupStaleMetagameCanvases - Guild Hall is a popup over Empire, same
            // convention as EmpireBuildingDetailPresenter; EmpireCanvas must stay underneath.

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.BlueEmbers);
            canvas.sortingOrder = 40;

            // Real bug (owner screenshot): the art background below used preserveAspect and could
            // letterbox, leaving gaps where EmpireCanvas visually bled through and stayed
            // clickable underneath. A guaranteed-opaque dimmer first, same pattern as
            // EmpireBuildingDetailPresenter's "Dimmer", fixes that regardless of art aspect ratio.
            GameObject dim = new GameObject("Dimmer", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(dim.GetComponent<RectTransform>());
            Image dimImg = dim.GetComponent<Image>();
            dimImg.color = new Color(0.08f, 0.09f, 0.12f, 1f);
            dimImg.raycastTarget = true;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image bgImg = bg.GetComponent<Image>();
            // The approved clean Guild Landing hall painting (the 3D kit ships pieces only, no backdrop); the opaque Dimmer above stays the fallback.
            Sprite backdrop = LoadBackdrop();
            if (backdrop != null) { bgImg.sprite = backdrop; bgImg.type = Image.Type.Simple; bgImg.preserveAspect = false; bgImg.color = Color.white; }
            else bgImg.color = Color.clear;
            bgImg.raycastTarget = false;

            BuildHeader();
            BuildBody();
            Transform backHost = _canvasObj.transform.Find("GuildHallHeader");
            if (backHost != null) backHost.SetAsLastSibling(); // WH-65: the header strip now starts at the mock x 80, so Back must stay above it
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // GUILD LANDING (owner-approved kit KIT_GUILD_LANDING_V1, 2026-10-11): clean hall backdrop + header, six pedestal tiles,
        // side buttons, office pill and bottom nav bar, every piece placed at its manifest rect (1920x1080 px, top-left origin).
        // Art children of a tile/button are children of that button (so no art ever draws over a control that is not its own).
        // ---------------------------------------------------------------------------------------------------------------------
        private const int TextMin = 22;
        private static readonly Color Ivory = new Color(0.93f, 0.90f, 0.80f);
        private static readonly Color Gold = new Color(0.86f, 0.74f, 0.48f);
        private static readonly Color PatchTone = new Color(0.04f, 0.07f, 0.12f, 1f);

        private struct LandingData
        {
            public string Name, Leader, Members, Power, Office, Available, Lifetime;
            public float DevelopmentFill;
            public bool Demo;
        }

        /// <summary>Header content. The clean build has no guild data source yet, so it shows the approved "not available" line in the
        /// name slot and "-" values; the demo build (MOD_DEMO_DATA) shows the in-memory demo guild. Nothing is invented either way.</summary>
        /// <summary>Proof-harness seam: shows the Demo-build look (the placeholder guild) without MOD_DEMO_DATA. Only a test sets it; a build never does.</summary>
        public static bool DemoLookForTests;

        private static LandingData BuildLandingData()
        {
            var d = new LandingData
            {
                Name = GuildHallEntryOpenValues.PlayerStatus, Leader = string.Empty, Members = string.Empty, Power = string.Empty,
                Office = StringTable.T("guildhallentrypresenter.no_active_office", "No active office"), Available = "-", Lifetime = "-", DevelopmentFill = 0f,
            };
#if MOD_DEMO_DATA
            d.Name = MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.GuildName;
            d.Leader = StringTable.F("guildhallentrypresenter.leader", "Leader: {0}", MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.OfficeHolder);
            d.Members = StringTable.F("guildhallentrypresenter.members", "Members: {0}", MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.MemberCount);
            d.Power = StringTable.F("guildhallentrypresenter.guild_power", "Guild Power: {0}", MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.Power);
            d.Office = MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.OfficeLine;
            d.Available = MyriadOfDragons.Empire.GuildResearchSandbox.Balance().ToString("N0");      // P2676: the same balance as the Research header
            d.Lifetime = MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.ContributionLifetime.ToString();
            d.DevelopmentFill = MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.DevelopmentFill;
            d.Demo = true;
#endif
            if (DemoLookForTests || (MyriadOfDragons.Metagame.ReviewBuild.IsOn && !d.Demo))      // CR-214: a non-sandbox review build shows a filled guild; a MOD_DEMO_DATA build keeps the full sandbox destinations visible
            {
                d.Name = StringTable.T("guildhallentrypresenter.demo_guild", "Knights of Avalor"); d.Leader = StringTable.T("guildhallentrypresenter.leader_demo_rider_1", "Leader: Aldric"); d.Members = StringTable.T("guildhallentrypresenter.members_6", "Members: 6"); d.Power = StringTable.T("guildhallentrypresenter.guild_power_120", "Guild Power: 120");
                d.Office = StringTable.T("guildhallentrypresenter.guild_master_demo_rider_1", "Guild Master: Aldric"); d.Available = MyriadOfDragons.Empire.GuildResearchSandbox.Balance().ToString("N0"); d.Lifetime = "120"; d.DevelopmentFill = 0.4f; d.Demo = false;
            }
            return d;
        }

        // Cinzel (owner decision D29; loaded with an OS-serif fallback by HomeArtBoundLayout): Bold for the guild name and tile captions,
        // Regular for subtitles and header labels. Guild Landing only.
        private static Font CinzelBold => HomeArtBoundLayout.CinzelBold();
        private static Font CinzelRegular => HomeArtBoundLayout.CinzelRegular();

        private static Sprite LoadBackdrop() => Resources.Load<Sprite>(KitFolder + BackdropSpriteName);

        private static Image Patch(Transform parent, string name, Rect px, Rect? parentPx = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = PatchTone;
            img.raycastTarget = false;
            PlaceIn(go.GetComponent<RectTransform>(), px, parentPx);
            return img;
        }

        private static Text Label(Transform parent, string name, string text, Rect px, int size, TextAnchor anchor, Color color,
            bool bold = false, Rect? parentPx = null, Font font = null)
        {
            Text t = UISharedFoundation.CreateText(parent, name, text, UITextRole.Body, anchor, color, true, new Vector2(px.width, px.height));
            t.fontSize = Mathf.Max(TextMin, size);
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (font != null) { t.font = font; t.fontStyle = FontStyle.Normal; } // Cinzel carries its own weight (Landing only)
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = TextMin;
            t.resizeTextMaxSize = Mathf.Max(TextMin, size);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            PlaceIn(t.rectTransform, px, parentPx);
            return t;
        }

        /// <summary>Normalised placement of a 1920x1080 px rect inside a parent whose 1920x1080 px rect is given (whole canvas by default).</summary>
        private static void PlaceIn(RectTransform rect, Rect px, Rect? parentPx)
        {
            Rect p = parentPx ?? new Rect(0f, 0f, 1920f, 1080f);
            SetNorm(rect, (px.xMin - p.xMin) / p.width, 1f - (px.yMax - p.yMin) / p.height,
                (px.xMax - p.xMin) / p.width, 1f - (px.yMin - p.yMin) / p.height);
        }

        /// <summary>An invisible hit button over <paramref name="px"/>; its decoration is built as CHILDREN by the caller.</summary>
        private static Button Hit(Transform parent, string name, Rect px, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false; // a culled (fully transparent) graphic would not take taps
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(onClick);
            PlaceIn(go.GetComponent<RectTransform>(), px, null);
            go.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;
            return b;
        }

        private void BuildHeader()
        {
            // Transparent header host (kept so GuildHallHeader/Btn_Back stays the one Back path): the landing header art is built in the body.
            GameObject topBar = new GameObject("GuildHallHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            topBg.color = Color.clear;
            topBg.raycastTarget = false;
            SetNorm(topBar.GetComponent<RectTransform>(), 0f, 0.90f, 1f, 1f);

            // The one shared Back (48,32, 160x96). Parented to the header so the path GuildHallHeader/Btn_Back is unchanged;
            // the header's top edge is the canvas top, so the shared offsets are canvas offsets.
            Guild3D.SkinBack(UiBackButton.Create(topBar.transform, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            }, "Btn_Back"), Guild3D.Rankings, "Close_Button");
        }

        public Text PortraitStatusForTests => _portraitStatus;
        private Text _portraitStatus;
        private GameObject _tilePanel;

        // WH-55: the Guild landing on the 3D kit (GuildLanding3DV1, GUI-102) over the approved clean hall backdrop. Pieces are placed at 1920x1080 px (top-left origin);
        // every text sits in one measured field of its piece (UI/plate_text_fields_guildlanding3dv1, top-left fractions, estimates about +-6 px).
        public const string Kit3DFolder = "UI/GuildLanding3DV1/pieces/";
        private const string Fields3D = "UI/plate_text_fields_guildlanding3dv1";
        private static readonly Rect Header3DPx = new Rect(337f, 17f, 1246f, 184f) /* CR-509 (P509): the strip at its NATIVE 6.77:1 (1584x234 -> 1246x184), centred; every field below is a fraction of this rect (FieldPx), so the name / power / member fields re-measure against the baked emblems. WH-65: 02_GuildLanding_ApprovedReference header strip (70-1610, 15-175 of 1670x941) */;
        private static readonly Rect Nav3DPx = new Rect(344f, 940f, 1232f, 128f);
        private const float TileW = 300f, TileH = 197f; // WH-65: tile CENTRES are the mock medallion + caption centres of 02_GuildLanding_ApprovedReference

        private static Sprite Kit3D(string piece) => Resources.Load<Sprite>(Kit3DFolder + piece);

        private static Image Art3D(Transform parent, string name, string piece, Rect px, Rect? parentPx = null)
        {
            Sprite sprite = Kit3D(piece);
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = false;
            img.raycastTarget = false;
            if (sprite == null) img.color = Color.clear;
            PlaceIn(go.GetComponent<RectTransform>(), px, parentPx);
            return img;
        }

        private void BuildBody()
        {
            // Closed-test sandbox: the player's guild (seeded / created / joined / none) lives in LocalSandboxState and is applied onto GuildSandbox.
            _sandbox = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled && !DemoLookForTests ? LocalSandboxState.Load() : null;
            if (_sandbox != null && GuildSandbox.Disbanded && !_sandbox.HasNoGuild) { _sandbox.LeaveGuild(); _sandbox.Save(); GuildSandbox.Reset(); } // Disband from Offices = the no-guild state
            ApplySandboxGuild(_sandbox);
            bool noGuild = _sandbox != null && _sandbox.HasNoGuild;
            LandingData data = BuildLandingData();
            if (noGuild)
            {
                data.Name = StringTable.T("guildhallentrypresenter.no_guild", "NO GUILD"); data.Leader = string.Empty; data.Members = string.Empty; data.Power = string.Empty;
                data.Office = StringTable.T("guildhallentrypresenter.no_guild_office", "Create a guild or join one"); data.Available = "-"; data.Lifetime = "-"; data.DevelopmentFill = 0f; data.Demo = false;
            }
            else if (_sandbox != null && _sandbox.HasChosenGuild) ApplySandboxLanding(ref data, _sandbox);
            GameObject panel = new GameObject("EntryPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            SetNorm(panel.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            Transform root = panel.transform;

            // ---- header strip: name, subtitle, the two contribution counters and the development bar, each in its measured field ----
            Art3D(root, "HeaderStrip", "Header_Strip", Header3DPx);
            // P2616: the screen title (the landing had none), top-right beside the header strip
            Text screenTitle = Guild3D.Label(root, "ScreenTitle", StringTable.T("guildhallentrypresenter.screen_title", "GUILD HALL"), 1596f, 50f, 300f, 56f, 36, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            AddDarkOutline(screenTitle);
            // the guild crest (GuildCrests3DV1): in the header's round shield window and, larger, on the hall's banner (the approved landing shows the guild's crest in both places)
            bool hasGuild = !noGuild && (data.Demo || data.Leader.Length > 0 || GuildSandbox.NameOverride != null);
            BuildCrests(root, hasGuild ? GuildSandbox.CrestFor(data.Name) : -1);
            Rect nameField = FieldPx(Header3DPx, Fields3D, "Header_Strip", "guild_name");
            nameField.x += 28f; nameField.width -= 28f;      // P2652: clear of the crest ring
            _portraitStatus = Label(root, "PortraitStatus", GuildSandbox.DisplayName(data.Name), nameField, 32, TextAnchor.MiddleLeft, Gold, false, null, CinzelBold);
            FitText(_portraitStatus, 32);
            _portraitStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            _portraitStatus.verticalOverflow = VerticalWrapMode.Truncate;
            _portraitStatus.resizeTextForBestFit = true;
            _portraitStatus.resizeTextMinSize = 18;
            _portraitStatus.resizeTextMaxSize = 32;
            _statusText = _portraitStatus;
            string subtitle = data.Demo
                ? data.Leader + "  ·  " + data.Members + "  ·  " + data.Power
                : data.Office;
            Rect subtitleField = FieldPx(Header3DPx, Fields3D, "Header_Strip", "subtitle");
            subtitleField.x += 28f;
            subtitleField.width = Mathf.Max(80f, subtitleField.width - 40f);
            subtitleField.height = Mathf.Max(subtitleField.height, 42f); subtitleField.y -= 2f;      // CR-776 (P776): the header strip is drawn at its native ratio (CR-509): the field is 30 percent narrower, so "LEADER / MEMBERS / GUILD POWER: n" wraps to two lines at 18 px and needs 42 px (it was cut after "GUILD POWER:")
            Text sub = Label(root, "GuildSubtitle", subtitle, subtitleField, 22, TextAnchor.MiddleLeft, Ivory, false, null, CinzelRegular);
            MeasuredOneLine(sub, subtitleField.width, 22, 14);      // CR-1508: the Guild Power value stays on the line
            _landingContribution = data.Available;
            Counter(root, "Available", StringTable.T("guildhallentrypresenter.available", "AVAILABLE"), data.Available, FieldPx(Header3DPx, Fields3D, "Header_Strip", "counter_1"));
            Counter(root, "Lifetime", StringTable.T("guildhallentrypresenter.lifetime", "LIFETIME"), data.Lifetime, FieldPx(Header3DPx, Fields3D, "Header_Strip", "counter_2"));
            Rect barText = FieldPx(Header3DPx, Fields3D, "Header_Strip", "progress_bar_text");
            float fill = Mathf.Clamp01(data.DevelopmentFill);
            // CR-1520 (P1520 D): the bar is kept (it is the guild-development progress); its label was the missing part (see below)
            if (fill > 0f)
            {
                Image fillImg = Patch(root, "DevelopmentFill", new Rect(barText.x, barText.y + 2f, barText.width * fill, barText.height - 4f));
                fillImg.color = new Color(0.20f, 0.45f, 0.95f, 0.85f);
            }
            Text devText = Label(root, "DevelopmentText", StringTable.T("guildhallentrypresenter.guild_development", "GUILD DEVELOPMENT"), new Rect(barText.x, barText.y, barText.width, barText.height), 18, TextAnchor.MiddleCenter, Ivory, false, null, CinzelBold);      // CR-1688 item 5: the label stands just BELOW the progress bar (it was centred on the bar and drew over its fill)
                        FitText(devText, 18);
            devText.verticalOverflow = VerticalWrapMode.Overflow;      // CR-1520: the GUILD DEVELOPMENT label never drew: a Truncate text whose line (18 px lifted to the 22 px floor) is taller than its 24 px rect draws nothing
            AddDarkOutline(devText);
            if (data.Demo) // the baked info glyph is gone with the 2D pill: the guild name slot opens the info panel (demo build only, DEAD-15)
                Hit(root, "Btn_OfficeInfo", nameField, () => OpenTilePanel("Info", StringTable.T("guildhallentrypresenter.guild_info", "GUILD INFO")));

            if (noGuild) // sandbox player without a guild: the Create / Join forms replace the tiles; only the nav bar stays
            {
                BuildNoGuildPanel(root);
                BuildNavBar(root, GetComponent<global::HomePagePresenter>() != null);
                MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true);
                GuildKit.MoveDemoTagTopRight(_canvasObj.transform);      // CR-653
                return;
            }

            // ---- six tiles: inner column x 660 / 1260, outer column x 320 / 1600 (the old pedestal arrangement), rows staggered ----
            BuildTile3D(root, "Management", "Tile_Members", new Rect(638f - TileW / 2f, 397f - TileH / 2f, TileW, TileH),
                StringTable.T("guildhallentrypresenter.members_628", "MEMBERS"), StringTable.T("guildhallentrypresenter.view_manage_guild", "MANAGE GUILD"), () => OpenGuildManagement(GuildHallManagementPresenter.LastTab), Guild3D.DonationsEmbassy, "Icon_Group");
            BuildTile3D(root, "Research", "Tile_GuildResearch", new Rect(1282f - TileW / 2f, 397f - TileH / 2f, TileW, TileH),
                StringTable.T("guildhallentrypresenter.guild_research", "GUILD RESEARCH"), StringTable.T("guildhallentrypresenter.unlock_guild_upgrades", "Unlock Guild Upgrades"), OpenGuildResearch, Guild3D.ResearchExpedition, "Research_Icon_Books");
            BuildTile3D(root, "Donations", "Tile_Donations", new Rect(420f - TileW / 2f, 615f - TileH / 2f, TileW, TileH),
                StringTable.T("guildhallentrypresenter.donations", "DONATIONS"), StringTable.T("guildhallentrypresenter.contribute_support", "CONTRIBUTE"), () => OpenTilePanel("Donations", StringTable.T("guildhallentrypresenter.donations", "DONATIONS")), null, null, LandingMedallionArt("Guild_Tile_Donations_Medallion", Guild3D.Get(Guild3D.DonationsEmbassy, "Icon_Barrel")));
            BuildTile3D(root, "GuildStore", "Tile_GuildStore", new Rect(1495f - TileW / 2f, 615f - TileH / 2f, TileW, TileH),
                StringTable.T("guildhallentrypresenter.guild_store", "GUILD STORE"), StringTable.T("guildhallentrypresenter.spend_guild_contribution", "SPEND CONTRIBUTION"), OpenGuildStore, Guild3D.Store, "Icon_Coin_Dragon"); // its own Store view (store[] from the guild snapshot)
            BuildTile3D(root, "EmbassyHelp", "Tile_EmbassyHelp", new Rect(760f - TileW / 2f, 742f - TileH / 2f, TileW, TileH),
                StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP"), StringTable.T("guildhallentrypresenter.aid_allies_earn_trust", "Aid Allies, Earn Trust"), () => OpenTilePanel("EmbassyHelp", StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP")), null, null, LandingMedallionArt("Guild_Tile_EmbassyHelp_Medallion", Guild3D.Get(Guild3D.DonationsEmbassy, "Icon_Group")));
            BuildTile3D(root, "Rankings", "Tile_RankingsRewards", new Rect(1229f - TileW / 2f, 742f - TileH / 2f, TileW, TileH),      // CR-1688 item 5: the mirror move (was 1265), clear of the GUILD STORE subline plate
                StringTable.T("guildhallentrypresenter.rankings_rewards", "RANK REWARDS"), StringTable.T("guildhallentrypresenter.track_progress_earn", "Track Progress & Earn"), () => OpenFrontierSection(MyriadOfDragons.Frontier.Cc10SystemId.GuildRankings), Guild3D.Rankings, "Icon_Crown_Laurel");

            // The approved landing keeps the player's current office in one quiet strip immediately above the nav.
            // The Chrome3DV1 toast plate carries it (one 3D piece, no extra panel painted over the hall).
            bool noOfficeYet = data.Office == StringTable.T("guildhallentrypresenter.no_active_office", "No active office");
            Image officePill = Guild3D.Piece(root, "OfficeStatus", "Chrome3DV1", "Toast_Plate", 800f, 888f, 270f, 53f);      // P2652: with no office the header already says so: the pill is not drawn      // CR-494: Toast_Plate is 743x147 (5.05:1); 270x53 is its own ratio (it was stretched 1.27x)      // QA13: clear of the Embassy / Rankings sublines (they end at y 887) and one line only
            Text officeText = Label(officePill.transform, "OfficeStatusText", data.Office,
                new Rect(24f, 7f, 222f, 38f), 22, TextAnchor.MiddleCenter, new Color(1f, 0.96f, 0.82f, 1f), false,
                new Rect(0f, 0f, 270f, 53f), CinzelBold);
            MeasuredOneLine(officeText, 236f, 22, 14);      // CR-1508: GUILD MASTER: <name> on one line inside the plate
            AddDarkOutline(officeText);
            if (noOfficeYet) officePill.gameObject.SetActive(false);

            // ---- side buttons (kit pieces, a caption under each): CHAT and OFFICES at the top corners, GUILD EXPEDITION under the left column ----
            bool hasHome = GetComponent<global::HomePagePresenter>() != null;
            if (hasHome)
                SideButton(root, "Btn_GuildChat", "Button_Chat", new Rect(48f, 224f, 150f, 160f), StringTable.T("guildhallentrypresenter.chat", "CHAT"),
                    () => LeaveThen((h, re) => h.OpenGuildChatDrawerFromGuildHall(re)));
            SideButton(root, "Btn_Offices", "Button_Offices", new Rect(1722f, 220f, 150f, 160f), StringTable.T("guildhallentrypresenter.offices", "OFFICES"),
                () => OpenGuildManagement(GuildHallManagementPresenter.OfficesTab.Offices));
            if (!MyriadOfDragons.Metagame.ReviewBuild.IsOn)      // CR-173: Guild Expedition is hidden in the review build
                SideButton(root, "Btn_EntryAction", "Button_GuildExpedition", new Rect(48f, 700f, 150f, 160f), StringTable.T("guildhallentrypresenter.guild_expedition", "GUILD EXPEDITION"), OpenGuildExpedition);

            if (_sandbox != null)
            {
                Rect leaveRect = new Rect(1722f, 412f, 150f, 62f);
                Button leave = Hit(root, "Btn_LeaveGuild", leaveRect, OpenLeaveConfirm);      // placed like the other side buttons: its art is a child that fills the hit area
                var lart = new GameObject("Plate", typeof(RectTransform), typeof(Image)); lart.transform.SetParent(leave.transform, false);
                UISharedFoundation.StretchFull((RectTransform)lart.transform);
                Image lim = lart.GetComponent<Image>(); lim.sprite = Guild3D.Get(Guild3D.DonationsEmbassy, "Button_Red_Normal"); lim.raycastTarget = false; lim.enabled = lim.sprite != null;
                Guild3D.Field(lim, Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.leave_guild_button", "LEAVE"), 22, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            }

            BuildNavBar(root, hasHome);

#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, data.Demo);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);      // CR-653: the tag sat top-centre (820-1100, 92-128) and its dark plate cut the header's "Guild Power" text; it now rides the top margin, top right, above the header art
#endif
        }

        /// <summary>The guild crest twice: in the header strip's empty shield window (the ring is drawn by the strip itself; the window sits at about (216, 117) after the strip's non-uniform
        /// scale) and large on the banner that hangs over the hall's brazier. Decorative, never raycast; no crest is drawn for a player without a guild.</summary>
        private static void BuildCrests(Transform root, int crestIndex)
        {
            if (crestIndex < 0) return;
            Sprite crest = Guild3D.Crest(crestIndex);
            if (crest == null) return;
            float aspect = crest.rect.width / crest.rect.height;
            Image banner = Guild3D.Piece(root, "GuildCrestBanner", Guild3D.Crests, "Crest_" + Guild3D.CrestNames[crestIndex], 955f - 76f, 300f - 90f, 152f, 152f / aspect);
            banner.preserveAspect = true; banner.raycastTarget = false;
            float crestCx = Header3DPx.x + (216f - 80f) / 1771f * Header3DPx.width;      // CR-509: the shield window keeps its fraction (0.077) of the strip at the strip's new native size
            Image head = Guild3D.Piece(root, "GuildCrestHeader", Guild3D.Crests, "Crest_" + Guild3D.CrestNames[crestIndex], crestCx - 52f * aspect, 117f - 52f, 104f * aspect, 104f);
            head.preserveAspect = true; head.raycastTarget = false;
        }

        /// <summary>A dark outline so a light text stays readable over a bright fill or a baked ornament.</summary>
        private static void AddDarkOutline(Text t)
        {
            if (t == null || t.GetComponent<Outline>() != null) return;
            Outline o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.02f, 0.05f, 0.95f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>A counter in its measured header field: a small caption over the value, both inside the field.</summary>
        private static void Counter(Transform root, string id, string caption, string value, Rect field)
        {
            Text cap = Label(root, id + "Caption", caption, new Rect(field.x, field.y, field.width, field.height * 0.42f), 18, TextAnchor.MiddleCenter, Gold, false, null, CinzelRegular);
            FitText(cap, 18);
            Text val = Label(root, id + "Value", value, new Rect(field.x, field.y + field.height * 0.42f, field.width, field.height * 0.58f), 28, TextAnchor.MiddleCenter, Ivory, false, null, CinzelBold);
            FitText(val, 28);
        }

        /// <summary>A kit icon button with its caption under it: art and caption are children of the button, so the whole rect is the tap target.</summary>
        private static void SideButton(Transform root, string name, string piece, Rect hit, string caption, UnityEngine.Events.UnityAction onClick)
        {
            Button b = Hit(root, name, hit, onClick);
            Rect icon = new Rect(hit.x + (hit.width - 96f) * 0.5f, hit.y, 96f, 105f);
            Art3D(b.transform, "Icon", piece, icon, hit);
            Image capPlate = Art3D(b.transform, "CaptionPlate", string.Empty, new Rect(hit.x + 2f, hit.y + 104f, hit.width - 4f, 58f), hit); capPlate.color = new Color(0.03f, 0.05f, 0.09f, 0.82f);      // P2652: a plate under the caption keeps it clear of the chain art
            Text t = Label(b.transform, "Text", caption, new Rect(hit.x + 4f, hit.y + 102f, hit.width - 8f, hit.height - 106f), 18, TextAnchor.UpperCenter, new Color(1f, 0.92f, 0.62f), false, hit, CinzelBold);
            FitText(t, 22);
        }

        /// <summary>One 3D tile: the kit piece at <paramref name="px"/>, the name and the subline each in ONE measured field (Cinzel, best-fit down to 18 px). The portrait
        /// window stays the kit's empty window; no old 2D medallion ring is drawn.</summary>
        private void BuildTile3D(Transform parent, string id, string piece, Rect px, string caption, string subtitle, UnityEngine.Events.UnityAction onClick, string iconKit = null, string iconPiece = null, Sprite iconSprite = null)
        {
            // the mock staggers the outer tiles into the inner ones: the later tile's art (non-raycast) overlaps the earlier tile's corner and taps there pass through to a control
            Rect hit = px;
            if (id == "GuildStore") hit = new Rect(px.x + 72f, px.y, px.width - 72f, px.height);      // its lower-left corner is the Rankings tile's top-right corner: the tap there belongs to Rankings, not to both
            if (id == "Rankings") hit = new Rect(px.x, px.y, px.width - 24f, px.height);      // the Guild Store subtitle line runs under its right edge
            Button tile = Hit(parent, "Tile_" + id, hit, onClick);
            Art3D(tile.transform, "Plate", piece, px, hit);
            // CR-3D-HOME-LIVE: the kit's round portrait window was left EMPTY (the old medallion ring was removed in WH-73 and nothing replaced it): the tile's own icon from its kit sits in the window
            Sprite tileIcon = iconSprite != null ? iconSprite : !string.IsNullOrEmpty(iconPiece) ? Guild3D.Get(iconKit, iconPiece) : null;
            if (tileIcon != null)
            {
                Rect win = FieldPx(px, Fields3D, piece, "portrait_window");
                float side = Mathf.Min(win.width, win.height) * 0.80f;
                var ig = new GameObject("TileIcon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(tile.transform, false);
                Image ii = ig.GetComponent<Image>(); ii.sprite = tileIcon; ii.preserveAspect = true; ii.raycastTarget = false;
                PlaceIn(ig.GetComponent<RectTransform>(), new Rect(win.center.x - side * 0.5f, win.center.y - side * 0.5f, side, side), hit);
            }
            // WH-73: ONE title line inside the medallion plate's name field (sized to its width), the subline UNDER the medallion on its own Chrome3DV1 toast plate
            // QA13 item 13: the caption is centred on the INSIDE of the kit's dark name plate (measured on the piece: interior x 0.19..0.80, y 0.755..0.925 of the tile), so it never touches the medallion rim or the plate's diamonds
            Rect nameField = new Rect(px.x + 0.140f * px.width, px.y + 0.760f * px.height, 0.720f * px.width, 0.160f * px.height);
            float captionLeft = Mathf.Max(nameField.x, hit.x + 4f), captionRight = Mathf.Min(nameField.xMax, hit.xMax - 4f);
            Rect captionField = new Rect(captionLeft + 10f, nameField.center.y - 15f, Mathf.Max(1f, captionRight - captionLeft - 20f), 30f);      // CR-840 (P840): 10 px in from each side of the name plate window (the long names touched its ornaments)
            Text cap = Label(tile.transform, "Caption", caption, captionField, 22, TextAnchor.MiddleCenter, Gold, false, hit, caption.Length > 13 ? CinzelRegular : CinzelBold);
            OneLine(cap, captionField.width, 22); LocaleFit.FitLine(cap, 22, captionField.width, cap.font == CinzelBold, false);
            Rect sp = new Rect(px.x + (px.width - 330f) * 0.5f, px.yMax - 6f, 330f, 60f);      // CR-1286: 330 x 60 (was 290 x 57): the two-line sublines spilled over the plate borders; one line now fits      // CR-494: 290x57 is the Toast_Plate ratio (it was 290x50, stretched 1.15x); moved up 2 px so the foot stays put
            GameObject plateGo = new GameObject("SublinePlate", typeof(RectTransform), typeof(Image));
            plateGo.transform.SetParent(tile.transform, false);
            PlaceIn(plateGo.GetComponent<RectTransform>(), sp, hit);
            Image pi = plateGo.GetComponent<Image>(); pi.sprite = Guild3D.Get("Chrome3DV1", "Toast_Plate"); pi.preserveAspect = false; pi.raycastTarget = false; pi.enabled = pi.sprite != null;
            Rect subRect = new Rect(sp.x + 34f, sp.y + 9f, sp.width - 68f, sp.height - 22f);      // CR-840 (P840): 8 px more inset each side (the lines touched the plate end ornaments)
            Text sub = Label(plateGo.transform, "Subtitle", subtitle, subRect, 18, TextAnchor.MiddleCenter, Ivory, false, sp, CinzelRegular);
            OneLine(sub, subRect.width, 20); LocaleFit.FitLine(sub, 20, subRect.width, false, true);      // CR-928: two lines at 18 px when one line cannot fit (the plate is 57 px tall)
        }

        /// <summary>The picture inside a GuildLandingV1 medallion (the chest for Donations, the handshake for Embassy Help), cut by code from the centre of the piece so its own gold ring is left out (no new art); <paramref name="fallback"/> when the piece is missing.</summary>
        private static Sprite LandingMedallionArt(string piece, Sprite fallback)
        {
            Sprite src = GuildKit.Landing(piece);
            if (src == null) return fallback;
            Rect r = src.rect;
            return Sprite.Create(src.texture, new Rect(r.x + r.width * 0.24f, r.y + r.height * 0.20f, r.width * 0.52f, r.height * 0.60f), new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
        }

        /// <summary>One line, sized by its width (16 px floor kept by the skin opt-out), never wrapped over the next element.</summary>
        /// <summary>CR-840: the font size from the shared width model (the character-count guess in OneLine ignores letter widths); the text stays on one line at the 18 px floor at the smallest.</summary>
        private static void FitToWidth(Text t, float widthPx, int max)
        {
            t.resizeTextForBestFit = false; t.fontSize = LocaleFit.FitFontSize(t.text, max, widthPx, 18);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>CR-1508 (P1508 item 1): ONE line, never wrapped and never cut: the largest size from <paramref name="max"/> down to <paramref name="min"/> at which the MEASURED text fits <paramref name="widthPx"/> (a Wrap label hid the value after "GUILD POWER:" and "GUILD MASTER:" on a second line).</summary>
        private static void MeasuredOneLine(Text t, float widthPx, int max, int min)
        {
            t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = min;
            int size = max; t.fontSize = size;
            while (size > min && t.preferredWidth > widthPx) { size--; t.fontSize = size; }
        }

        private static void OneLine(Text t, float widthPx, int max)
        {
            int chars = Mathf.Max(1, t.text.Length);
            t.fontSize = Mathf.Clamp(Mathf.FloorToInt(widthPx / (chars * 0.95f)), 16, max);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, max);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>A measured field (top-left fractions of the plate) as a 1920x1080 px rect.</summary>
        private static Rect FieldPx(Rect plate, string resource, string plateKey, string field)
        {
            PlateField f = PlateTextField.Load(plateKey, field, resource);
            return new Rect(plate.x + f.x0 * plate.width, plate.y + f.y0 * plate.height, (f.x1 - f.x0) * plate.width, (f.y1 - f.y0) * plate.height);
        }

        private static void FitText(Text t, int max)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = max;
        }

        private void BuildNavBar(Transform root, bool hasHome)
        {
            Art3D(root, "NavBar", "Nav_Bar_Bottom", Nav3DPx);
            // The six segments of the 3D bar carry text labels only (the bar's own medallion and round window hold no icon pieces). GUILD is the selected page: no button.
            string[] labels = { StringTable.T("guildhallentrypresenter.guild", "GUILD"), StringTable.T("guildhallentrypresenter.home", "HOME"), StringTable.T("guildhallentrypresenter.quests", "QUESTS"), StringTable.T("guildhallentrypresenter.events", "EVENTS"), StringTable.T("guildhallentrypresenter.mail", "MAIL"), StringTable.T("guildhallentrypresenter.more", "MORE") };
            for (int i = 0; i < 6; i++)
            {
                Rect f = FieldPx(Nav3DPx, Fields3D, "Nav_Bar_Bottom", "nav_label_" + (i + 1));
                Text t = Label(root, "NavLabel_" + (i + 1), labels[i], f, 22, TextAnchor.MiddleCenter, i == 0 ? Gold : Ivory, false, null, CinzelBold);
                FitText(t, 22);
                t.verticalOverflow = VerticalWrapMode.Truncate;
                {   // CR-1512 (P1512): an icon above each label that has an EXISTING suitable one: GUILD, QUESTS, EVENTS (Home3DV1 round icons) and MORE (the guild landing's own Guild_Nav_Icon_More). HOME and MAIL have none: no stand-in is drawn (UX to supply Nav_Round_Home / Nav_Round_Mail, 256 x 256 RGBA, the Home3DV1 round style)
                    string[] iconRes = { "UI/Home3DV1/pieces/Nav_Round_GuildHall_256", "UI/Home3DV1/pieces/Nav_Round_Home_256", "UI/Home3DV1/pieces/Nav_Round_Quests_256", "UI/Home3DV1/pieces/Nav_Round_Events_256", "UI/Home3DV1/pieces/Nav_Round_Mail_256", "UI/GuildLandingV1/Guild_Nav_Icon_More" };
                    Sprite isp = iconRes[i] != null ? EmpireSpriteLoader.Load(iconRes[i]) : null;
                    if (isp != null)
                    {
                        var ig = new GameObject("NavIcon_" + (i + 1), typeof(RectTransform), typeof(Image)); ig.transform.SetParent(root, false);
                        Guild3D.PlaceTopLeft((RectTransform)ig.transform, f.center.x - 28f, f.y - 62f, 56f, 56f);
                        Image ii = ig.GetComponent<Image>(); ii.sprite = isp; ii.preserveAspect = true; ii.raycastTarget = false;
                    }
                }
            }
            Rect Slot(int i)
            {
                Rect f = FieldPx(Nav3DPx, Fields3D, "Nav_Bar_Bottom", "nav_label_" + (i + 1));
                return new Rect(f.x - 6f, Nav3DPx.y + 6f, f.width + 12f, Nav3DPx.height - 12f);
            }
            Hit(root, "Btn_Nav_Home", Slot(1), () => { TeardownUI(); _onBack?.Invoke(); });
            if (hasHome)
            {
                Hit(root, "Btn_Nav_Quests", Slot(2), () => LeaveThen((h, re) => h.OpenQuestsEventsHubFromGuildHall(re)));
                Hit(root, "Btn_Nav_Events", Slot(3), () => LeaveThen((h, re) => h.OpenEventsFromGuildHall(re)));
                Hit(root, "Btn_Nav_Mail", Slot(4), () => LeaveThen((h, re) => h.OpenMailDrawerFromGuildHall(re)));
                Hit(root, "Btn_Nav_More", Slot(5), () => LeaveThen((h, re) => h.OpenMenuHubFromGuildHall(re)));
            }
        }

        /// <summary>Closes the Guild Hall exactly like Back (so Home's canvas is restored), then runs a Home destination.</summary>
        private void LeaveThen(Action<global::HomePagePresenter, Action> open)
        {
            global::HomePagePresenter home = GetComponent<global::HomePagePresenter>();
            Action caller = _onBack;
            TeardownUI();
            // N-53: the destination's Back re-opens THIS Landing with its own real caller (Home or Empire), not Home's Guild Hall.
            if (home != null) open(home, () => Initialize(caller));
            else caller?.Invoke();
        }

        // WH-62: the Donations / Embassy Help / Info modals are ONE kit screen (GuildDonationsEmbassy3DV1): the Modal_Frame, its row pieces and its buttons.
        // WH-65: UX62_EmbassyHelpDonations measured in 1920x1080 px: the frame (350,50)-(1570,1020), the title plate (615,170)-(1305,245), the rows from y 262 (pitch 103), the footer (630,905)-(1290,995)
        private const float ModalX = 350f, ModalY = 50f, ModalW = 1220f, ModalH = 970f;
        private static readonly Rect ModalContent = new Rect(515f, 335f, 890f, 520f), ModalFooter = new Rect(630f, 905f, 660f, 92f);

        /// <summary>The scrim + Modal_Frame; returns the frame image and the px rect (parent frame coordinates) of its measured content field.</summary>
        private Image BuildKitModal(string title, out Rect content)
        {
            _tilePanel = new GameObject("TilePanel", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _tilePanel.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(_tilePanel.GetComponent<RectTransform>());
            Image scrim = _tilePanel.GetComponent<Image>();
            scrim.color = new Color(0.01f, 0.02f, 0.05f, 0.80f);
            scrim.raycastTarget = true;
            _tilePanel.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Text modalTitle = PlateLabel.Add(_canvasObj.transform, "ModalTitle", title, 36, MyriadOfDragons.Metagame.ReviewBuild.IsOn ? Guild3D.Gold : new Color(0.16f, 0.12f, 0.2f, 1f), TextAnchor.MiddleCenter, 0.354f, 0.037f, 0.646f, 0.093f, true, 18);
            modalTitle.transform.SetParent(_tilePanel.transform, true);
            {   // the frame's centre is a window: a navy fill so nothing behind it shows through
                var nv = new GameObject("PanelFill", typeof(RectTransform), typeof(Image)); nv.transform.SetParent(_tilePanel.transform, false);
                Guild3D.PlaceTopLeft((RectTransform)nv.transform, ModalX + 0.07f * ModalW, ModalY + 0.14f * ModalH, 0.86f * ModalW, 0.80f * ModalH);
                nv.GetComponent<Image>().color = new Color(0.07f, 0.12f, 0.30f, 1f); nv.GetComponent<Image>().raycastTarget = false;
            }
            var fgo = new GameObject("TilePanelBox", typeof(RectTransform), typeof(Image)); fgo.transform.SetParent(_tilePanel.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)fgo.transform, ModalX, ModalY, ModalW, ModalH);
            Image frame = fgo.GetComponent<Image>(); frame.sprite = Guild3D.Get(Guild3D.DonationsEmbassy, "Modal_Frame_Blue"); frame.type = Image.Type.Sliced; frame.raycastTarget = false;      // CR-324: the blue frame
            Transform mt = _tilePanel.transform.Find("ModalTitle"); if (mt != null) mt.SetAsLastSibling();      // the title stands on top of the frame
            content = ModalContent;
            return frame;
        }

        /// <summary>The honest empty state of a tile with no destination (a release build): the Chrome3DV1 toast plate with one line and a CLOSE button, not the big dragon modal.</summary>
        private void OpenUnavailablePlate(string title)
        {
            _tilePanel = new GameObject("TilePanel", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _tilePanel.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(_tilePanel.GetComponent<RectTransform>());
            Image scrim = _tilePanel.GetComponent<Image>(); scrim.color = new Color(0.01f, 0.02f, 0.05f, 0.80f); scrim.raycastTarget = true;
            _tilePanel.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            float w = 780f, h = w * 147f / 743f, x = (1920f - w) * 0.5f, y = 380f;
            Image plate = Guild3D.Piece(_tilePanel.transform, "UnavailablePlate", "Chrome3DV1", "Toast_Plate", x, y, w, h);
            Text head = Guild3D.Label(plate.transform, "Title", title, 60f, 22f, w - 120f, 38f, 26, Guild3D.Gold, true);
            Text line = Guild3D.Label(plate.transform, "Line", StringTable.T("guildhallentrypresenter.not_available_yet", "Check back later."), 60f, 66f, w - 120f, 40f, 24, Guild3D.Ivory, false);
            Button close = Guild3D.PieceButton(_tilePanel.transform, "Btn_TilePanelClose", Guild3D.DonationsEmbassy, "Button_Red_Normal", (1920f - 190f) * 0.5f, y + h + 24f, 190f, 78f, CloseTilePanel);
            Guild3D.Field(close.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.close", "CLOSE"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
        }

        /// <summary>Proof-harness seam: the Demo-build rows of the tiles without a destination (the same placeholders DemoGuildHallSummary holds), shown only when a test sets <see cref="DemoLookForTests"/>.</summary>
        private static string[] DemoLookRows(string tile)
        {
            switch (tile)
            {
                case "Donations": return new[] { "Brienne - Supply Crate x1", "Dara - Supply Crate x2", "Edmund - Supply Crate x1" };
                case "EmbassyHelp": return new[] { "Brienne - Help available", "Dara - Already helped", "Edmund - Help available" };
                default: return new string[0];
            }
        }

        private void CloseTilePanel() { if (_tilePanel != null) DestroyImmediate(_tilePanel); _tilePanel = null; }

        // ---------------------------------------------------------------------------------------------------------------------
        // CLOSED-TEST SANDBOX GUILD FLOW: Create / Join (no guild) and Leave (with a confirmation). The state is LocalSandboxState (its own JSON, never
        // PlayerProfile); the Guild Hall reads it back through GuildSandbox (name, crest, rank). Nothing leaves the device.
        // ---------------------------------------------------------------------------------------------------------------------
        private LocalSandboxState _sandbox;
        private InputField _nameInput;
        private Text _formNotice;
        private int _crestChoice;
        private Image[] _crestFrames;
        private static readonly Color CrestOn = new Color(0.55f, 0.42f, 0.14f, 0.95f), CrestOff = new Color(0.03f, 0.05f, 0.10f, 0.55f);
        /// <summary>The first listed member of the sandbox guild snapshot is the signed-in player (see GuildHallManagementPresenter); this is that member's id in the sandbox gateway.</summary>
        private const string SandboxCallerId = "Member 1";

        /// <summary>Pushes the stored guild onto GuildSandbox (only fields not already edited this session): created/joined = name, crest and the caller's rank; none = a clean GuildSandbox.</summary>
        private static void ApplySandboxGuild(LocalSandboxState st)
        {
            if (st == null || st.guildMode == LocalSandboxState.GuildSeeded) return;
            if (st.HasNoGuild) { GuildSandbox.Reset(); return; }
            GuildSandbox.Disbanded = false;
            if (string.IsNullOrEmpty(GuildSandbox.NameOverride)) GuildSandbox.NameOverride = st.guildName;
            if (GuildSandbox.CrestOverride < 0) GuildSandbox.CrestOverride = st.guildCrest;
            GuildSandbox.CallerId = SandboxCallerId;
            if (!GuildSandbox.Rank.ContainsKey(SandboxCallerId)) GuildSandbox.Rank[SandboxCallerId] = st.GuildRank;
        }

        private static void ApplySandboxLanding(ref LandingData d, LocalSandboxState st)
        {
            bool created = st.guildMode == LocalSandboxState.GuildCreated;
            int members = created ? 1 : MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.MemberCount(st.guildJoinedIndex) + 1;
            d.Name = st.guildName;
            d.Leader = StringTable.F("guildhallentrypresenter.leader", "Leader: {0}", created ? StringTable.T("guildhallentrypresenter.you", "You") : MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Leader(st.guildJoinedIndex));
            d.Members = StringTable.F("guildhallentrypresenter.members", "Members: {0}", members);
            d.Power = StringTable.F("guildhallentrypresenter.guild_power", "Guild Power: {0}", members * 10);
            d.Office = StringTable.F("guildhallentrypresenter.your_rank", "Your rank: R{0}", st.GuildRank);
        }

        private void RebuildHall()
        {
            BuildUI();
            ScreenInputGuard.Apply(_canvasObj);
        }

        private static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.color = color; img.raycastTarget = raycast;
            return img;
        }

        private static Image CrestImage(Transform parent, string name, int crest, float x, float y, float w, float h)
        {
            Image im = Box(parent, name, x, y, w, h, Color.white);
            Sprite cs = Guild3D.Crest(crest);
            im.sprite = cs; im.preserveAspect = true; im.enabled = cs != null;
            return im;
        }

        private void BuildNoGuildPanel(Transform root)
        {
            _crestChoice = 0;
            // ---- CREATE card: (170, 236) 760 x 600; every child in px inside the card ----
            Image create = Box(root, "CreateGuildCard", 170f, 236f, 760f, 600f, new Color(0.04f, 0.07f, 0.16f, 0.93f));
            Box(create.transform, "TopBar", 0f, 0f, 760f, 6f, CrestOn);
            Guild3D.Label(create.transform, "Title", StringTable.T("guildhallentrypresenter.create_guild_title", "CREATE A GUILD"), 30f, 22f, 700f, 52f, 36, Guild3D.Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(create.transform, "NameCaption", StringTable.T("guildhallentrypresenter.guild_name_caption", "GUILD NAME (3-16 CHARACTERS)"), 30f, 90f, 700f, 30f, 22, Guild3D.Muted, true, TextAnchor.MiddleLeft);
            Image box = Box(create.transform, "NameBox", 30f, 124f, 700f, 64f, new Color(0.02f, 0.03f, 0.08f, 0.95f), true);
            _nameInput = box.gameObject.AddComponent<InputField>();
            Text value = Guild3D.Label(box.transform, "Text", string.Empty, 16f, 4f, 668f, 56f, 28, Guild3D.Ivory, true, TextAnchor.MiddleLeft);
            value.resizeTextForBestFit = true; value.resizeTextMinSize = 18; value.resizeTextMaxSize = 28; value.fontSize = 28; value.horizontalOverflow = HorizontalWrapMode.Wrap; value.verticalOverflow = VerticalWrapMode.Truncate; value.supportRichText = false;
            _nameInput.textComponent = value; _nameInput.characterLimit = LocalSandboxState.GuildNameMax; _nameInput.targetGraphic = box;
            Guild3D.Label(create.transform, "CrestCaption", StringTable.T("guildhallentrypresenter.choose_crest", "CHOOSE A CREST"), 30f, 210f, 700f, 30f, 22, Guild3D.Muted, true, TextAnchor.MiddleLeft);
            _crestFrames = new Image[Guild3D.CrestNames.Length];
            for (int i = 0; i < _crestFrames.Length; i++)
            {
                int ci = i;
                Image frame = Box(create.transform, "CrestFrame_" + i, 30f + i * 116f, 246f, 108f, 130f, i == _crestChoice ? CrestOn : CrestOff, true);
                _crestFrames[i] = frame;
                Button pick = frame.gameObject.AddComponent<Button>(); pick.targetGraphic = frame; pick.transition = Selectable.Transition.None;
                CrestImage(frame.transform, "Crest", i, 6f, 6f, 96f, 118f);
                pick.onClick.AddListener(() => { _crestChoice = ci; for (int j = 0; j < _crestFrames.Length; j++) _crestFrames[j].color = j == ci ? CrestOn : CrestOff; });
            }
            _formNotice = Guild3D.Label(create.transform, "Notice", string.Empty, 30f, 396f, 700f, 56f, 24, Guild3D.Gold, false, TextAnchor.MiddleLeft);
            Button createBtn = Guild3D.PieceButton(create.transform, "Btn_CreateGuild", Guild3D.DonationsEmbassy, "Button_Blue_Normal", 250f, 480f, 260f, 84f, SubmitCreateGuild);
            Guild3D.Field(createBtn.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Blue_Normal", "label", StringTable.T("guildhallentrypresenter.create_button", "CREATE"), 26, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");

            // ---- JOIN card: (990, 236) 760 x 600; six rows of 700 x 76 at y 84 + 84 i ----
            Image join = Box(root, "JoinGuildCard", 990f, 236f, 760f, 600f, new Color(0.04f, 0.07f, 0.16f, 0.93f));
            Box(join.transform, "TopBar", 0f, 0f, 760f, 6f, CrestOn);
            Guild3D.Label(join.transform, "Title", StringTable.T("guildhallentrypresenter.join_guild_title", "JOIN A GUILD"), 30f, 22f, 700f, 52f, 36, Guild3D.Gold, true, TextAnchor.MiddleLeft);
            for (int i = 0; i < MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Count; i++)
            {
                int gi = i;
                Image row = Box(join.transform, "GuildRow_" + i, 30f, 84f + i * 84f, 700f, 76f, new Color(0.02f, 0.03f, 0.08f, 0.85f));
                CrestImage(row.transform, "Crest", MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Crest(i), 8f, 6f, 56f, 64f);
                Guild3D.Label(row.transform, "Name", MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Name(i), 76f, 6f, 340f, 36f, 26, Guild3D.Ivory, true, TextAnchor.MiddleLeft);
                Guild3D.Label(row.transform, "Leader", StringTable.F("guildhallentrypresenter.leader", "Leader: {0}", MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Leader(i)), 76f, 42f, 340f, 28f, 20, Guild3D.Muted, false, TextAnchor.MiddleLeft);
                Guild3D.Label(row.transform, "Members", MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.MemberCount(i) + " / " + MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.MaxMembers, 424f, 18f, 120f, 40f, 24, Guild3D.Gold, true, TextAnchor.MiddleCenter);
                Button jb = Guild3D.PieceButton(row.transform, "Btn_Join_" + i, Guild3D.DonationsEmbassy, "Button_Blue_Normal", 556f, 8f, 136f, 60f, () => SubmitJoinGuild(gi));
                Guild3D.Field(jb.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Blue_Normal", "label", StringTable.T("guildhallentrypresenter.join_button", "JOIN"), 22, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            }
        }

        private void SubmitCreateGuild()
        {
            string n = _nameInput != null ? (_nameInput.text ?? string.Empty).Trim() : string.Empty;
            if (!LocalSandboxState.IsValidGuildName(n))
            {
                if (_formNotice != null) _formNotice.text = StringTable.T("guildhallentrypresenter.name_length_error", "A guild name needs 3 to 16 characters.");
                return;
            }
            GuildSandbox.Reset();
            _sandbox.CreateGuild(n, _crestChoice);
            _sandbox.Save();
            RebuildHall();
        }

        private void SubmitJoinGuild(int index)
        {
            GuildSandbox.Reset();
            _sandbox.JoinGuild(index, MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Name(index), MyriadOfDragons.Metagame.DemoData.DemoGuildDirectory.Crest(index));
            _sandbox.Save();
            RebuildHall();
        }

        /// <summary>The confirmation before leaving: a toast plate with the question, CANCEL and LEAVE.</summary>
        private void OpenLeaveConfirm()
        {
            CloseTilePanel();
            _tilePanel = new GameObject("TilePanel", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _tilePanel.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(_tilePanel.GetComponent<RectTransform>());
            Image scrim = _tilePanel.GetComponent<Image>(); scrim.color = new Color(0.01f, 0.02f, 0.05f, 0.80f); scrim.raycastTarget = true;
            _tilePanel.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            float w = 900f, h = w * 147f / 743f, x = (1920f - w) * 0.5f, y = 380f;
            Image plate = Guild3D.Piece(_tilePanel.transform, "LeavePlate", "Chrome3DV1", "Toast_Plate", x, y, w, h);
            Guild3D.Label(plate.transform, "Title", StringTable.T("guildhallentrypresenter.leave_title", "LEAVE THE GUILD?"), 60f, 20f, w - 120f, 40f, 28, Guild3D.Gold, true);
            string current = GuildSandbox.DisplayName(_sandbox != null && !string.IsNullOrEmpty(_sandbox.guildName) ? _sandbox.guildName : MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.GuildName);
            Guild3D.Label(plate.transform, "Line", StringTable.F("guildhallentrypresenter.leave_line", "You will leave {0}. You can create or join a guild again.", current), 60f, 64f, w - 120f, 84f, 24, Guild3D.Ivory, false);
            Button cancel = Guild3D.PieceButton(_tilePanel.transform, "Btn_LeaveCancel", Guild3D.DonationsEmbassy, "Button_Blue_Normal", 960f - 190f - 20f, y + h + 24f, 190f, 78f, CloseTilePanel);
            Guild3D.Field(cancel.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Blue_Normal", "label", StringTable.T("guildhallentrypresenter.cancel", "CANCEL"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            Button ok = Guild3D.PieceButton(_tilePanel.transform, "Btn_LeaveConfirm", Guild3D.DonationsEmbassy, "Button_Red_Normal", 960f + 20f, y + h + 24f, 190f, 78f, ConfirmLeaveGuild);
            Guild3D.Field(ok.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.leave_confirm", "LEAVE"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
        }

        private void ConfirmLeaveGuild()
        {
            if (_sandbox == null) { CloseTilePanel(); return; }
            _sandbox.LeaveGuild();
            _sandbox.Save();
            GuildSandbox.Reset();
            RebuildHall();
        }

        /// <summary>One kit row at (x, y, w, h) inside the modal with its measured fields filled (label / value, or name / action).</summary>
        private Image KitRow(Transform parent, string name, string piece, Rect r, string first, string second, bool nameAction = false, Color? firstColor = null, Color? secondColor = null)
        {
            Image row = Guild3D.Piece(parent, name, Guild3D.DonationsEmbassy, piece, r.x, r.y, r.width, r.height);
            string a = nameAction ? "name" : "label", b = nameAction ? "action" : (piece == "Row_Player_Self" ? "value" : "value");
            Guild3D.Field(row, Guild3D.DonationsEmbassy, piece, a, first, 24, firstColor ?? Guild3D.Ivory, true, TextAnchor.MiddleLeft, "Label");
            if (!string.IsNullOrEmpty(second))
            {
                PlateField vf = PlateTextField.Load(piece, b, Guild3D.FieldsPath(Guild3D.DonationsEmbassy));
                if (!nameAction) vf.x1 -= 0.035f;      // a right-aligned value keeps clear of its box edge
                Guild3D.FieldIn(row.transform, vf, "Value", second, 24, secondColor ?? Guild3D.Gold, true, nameAction ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight);
            }
            return row;
        }

        // P2616: POSITIONS: the guild's real offices (Master, Officers, Members) from the guild management snapshot, who holds each and what the role does.
        private Cc10FrontierClient _positionsClient;
        private void OpenPositionsPanel(string title)
        {
            if (_tilePanel != null) DestroyImmediate(_tilePanel);
            BuildKitModal(string.Empty, out Rect content);
            Transform host = _tilePanel.transform;
            Transform crestTitle = host.Find("ModalTitle"); if (crestTitle != null) crestTitle.gameObject.SetActive(false);      // the frame's own title spot sits on the lion crest: the title stands inside the window instead
            Guild3D.Label(host, "PositionsTitle", StringTable.T("guildhallentrypresenter.positions_title", "GUILD POSITIONS"), content.x, content.y - 70f, content.width, 56f, 40, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            Rect closeRow = new Rect(1340f, 908f, 190f, 86f);
            Button close = Guild3D.PieceButton(host, "Btn_TilePanelClose", Guild3D.DonationsEmbassy, "Button_Red_Normal", closeRow.x, closeRow.y, closeRow.width, closeRow.height, CloseTilePanel);
            Guild3D.Field(close.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.close", "CLOSE"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            var rowsHost = new GameObject("PositionRows", typeof(RectTransform)); rowsHost.transform.SetParent(host, false); UISharedFoundation.StretchFull((RectTransform)rowsHost.transform);
            _positionsClient = new Cc10FrontierClient(MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || DemoLookForTests ? (ICc10FrontierGateway)new DemoCc10FrontierGateway() : new UnityCloudCodeCc10FrontierGateway());
            Cc10FrontierClient client = _positionsClient;
            System.Action render = () => { if (rowsHost == null) return; for (int i = rowsHost.transform.childCount - 1; i >= 0; i--) DestroyImmediate(rowsHost.transform.GetChild(i).gameObject); BuildPositionRows(rowsHost.transform, content, client.GuildManagement); };
            client.Changed += render;
            render();
            _ = LoadPositions(client);
        }

        private static async System.Threading.Tasks.Task LoadPositions(Cc10FrontierClient client)
        {
            if (string.IsNullOrEmpty(client.GuildId)) await client.RefreshGuildIdentityAsync();
            if (!string.IsNullOrEmpty(client.GuildId)) await client.RefreshGuildHallManagementAsync();
        }

        private void BuildPositionRows(Transform host, Rect content, Cc10GuildManagementSnapshotDto snap)
        {
            string[] names = { StringTable.T("guildhallentrypresenter.pos_master", "MASTER"), StringTable.T("guildhallentrypresenter.pos_officers", "OFFICERS"), StringTable.T("guildhallentrypresenter.pos_members", "MEMBERS") };
            string[] notes =
            {
                StringTable.T("guildhallentrypresenter.pos_master_note", "Leads the guild: appoints offices, promotes officers, edits the guild and can transfer or disband it."),
                StringTable.T("guildhallentrypresenter.pos_officers_note", "Help run the guild: promote members up to Trusted and remove members below their own rank."),
                StringTable.T("guildhallentrypresenter.pos_members_note", "Fight, donate and help in the Embassy; Trusted and Recruit ranks grow into officer seats."),
            };
            var holders = new System.Collections.Generic.List<string>[3] { new System.Collections.Generic.List<string>(), new System.Collections.Generic.List<string>(), new System.Collections.Generic.List<string>() };
            if (snap != null && snap.members != null)
                foreach (Cc10GuildMemberDto m in snap.members)
                {
                    if (m == null) continue;
                    int rank = GuildHallManagementPresenter.RankOf(m);
                    if (rank <= 0) continue;
                    holders[rank >= 5 ? 0 : rank == 4 ? 1 : 2].Add(m.displayName);
                }
            const float RowH = 92f, Pitch = 172f;
            for (int i = 0; i < 3; i++)
            {
                Rect r = new Rect(content.x, content.y + i * Pitch, content.width, RowH);
                string who = holders[i].Count == 0 ? StringTable.T("guildhallentrypresenter.pos_vacant", "Vacant") : holders[i].Count == 1 ? holders[i][0] : holders[i][0] + " +" + (holders[i].Count - 1);
                if (i == 2 && holders[i].Count > 0) who = StringTable.F("guildhallentrypresenter.pos_member_count", "{0} members", holders[i].Count);
                KitRow(host, "PosRow_" + i, "Row_Contribution", r, names[i], who);
                Text note = Guild3D.Label(host, "PosNote_" + i, notes[i], r.x + 16f, r.yMax + 6f, r.width - 32f, 64f, 20, Guild3D.Ivory, false, TextAnchor.UpperLeft);
                note.horizontalOverflow = HorizontalWrapMode.Wrap; note.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        // A tile with no destination in the game yet: ONE honest kit modal. Demo build: DEMO DATA rows; clean build: "Not available yet".
        private void OpenTilePanel(string tileId, string title)
        {
            if (_tilePanel != null) DestroyImmediate(_tilePanel);
            if (tileId == "Donations") { _donatePending = false; OpenDonationsScreen(title); return; }
            if (tileId == "EmbassyHelp") { OpenEmbassyScreen(title); return; }
            if (title == "Positions" || tileId == "Positions") { OpenPositionsPanel(title); return; }
            string[] rows = System.Array.Empty<string>();
            bool demo = false;
#if MOD_DEMO_DATA
            rows = MyriadOfDragons.Metagame.DemoData.DemoGuildHallSummary.TileRows(tileId);
            demo = rows.Length > 0;
#endif
#if !MOD_DEMO_DATA
            if (DemoLookForTests) { rows = DemoLookRows(tileId); demo = rows.Length > 0; }
#endif
            if (!demo) { OpenUnavailablePlate(title); return; }
            Image frame = BuildKitModal(title, out Rect content);
            Transform host = _tilePanel.transform;
            const float RowH = 92f, Pitch = 103f;
            float rowW = content.width, rx = content.x;
            {
                int shownRows = Mathf.Min(rows.Length, 4);
                for (int i = 0; i < shownRows; i++)
                {
                    Rect r = new Rect(rx, content.y + i * Pitch, rowW, RowH);
                    string text = rows[i], status = null;
                    int cut = text.IndexOf(" - ", System.StringComparison.Ordinal);
                    {
                        int sep = text.IndexOf(": ", System.StringComparison.Ordinal);
                        KitRow(host, "RowPlate_" + i, "Row_Contribution", r, sep > 0 ? text.Substring(0, sep) : text, sep > 0 ? text.Substring(sep + 2) : string.Empty);
                    }
                }
            }
            Rect closeRow = new Rect(1340f, 908f, 190f, 86f);
            Button close = Guild3D.PieceButton(host, "Btn_TilePanelClose", Guild3D.DonationsEmbassy, "Button_Red_Normal", closeRow.x, closeRow.y, closeRow.width, closeRow.height, CloseTilePanel);
            Guild3D.Field(close.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.close", "CLOSE"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true);
#endif
        }

        // Embassy help requests and donation charges share one coherent destination.
        private int _revCharges = 8;
        private int _lastCredit;      // P2676: Guild Contribution the last donation credited (0 = none yet this visit)
        /// <summary>CR-566: the help queue is the eight sandbox requests (GuildSandboxData.Embassy, MS_OUT guild_demo_data.json embassy_requests); a request starts helped or not as the data says.</summary>
        private readonly bool[] _revHelped = InitialHelped();
        private static bool[] InitialHelped() { var h = new bool[MyriadOfDragons.Metagame.DemoData.GuildSandboxData.Embassy.Length]; for (int i = 0; i < h.Length; i++) h[i] = MyriadOfDragons.Metagame.DemoData.GuildSandboxData.Embassy[i].Helped; return h; }
        private int UnhelpedCount() { int n = 0; for (int i = 0; i < _revHelped.Length; i++) if (!_revHelped[i]) n++; return n; }

        /// <summary>Embassy/Donations is a sandbox interaction surface. It intentionally carries no invented timer,
        /// Gold cost or Contribution grant: those fields remain empty until the service sends them.</summary>
        public void HelpForTests(int row) { _revHelped[row] = true; }

        // ---------------- GUI-14: the guild pieces of GuildPieces4DV2 (Store / Embassy), drawn at native aspect, 9-slice where the manifest gives borders ----------------
        private const string GSF = "Store", GEF = "Embassy";
        private static readonly Color InkBrown = new Color(0.18f, 0.12f, 0.06f, 1f);

        private static Sprite P4Sprite(string folder, string piece) => Resources.Load<Sprite>("UI/GuildPieces4DV2/" + folder + "/" + piece);

        /// <summary>A GuildPieces4DV2 piece in a parent px frame. <paramref name="h"/> 0 = native aspect. A sliced piece keeps its corner ornaments at their native proportion (the borders are scaled by native height / drawn height).</summary>
        private static Image P4(Transform parent, string name, string folder, string piece, float x, float y, float w, float h = 0f, bool sliced = false, bool raycast = false)
        {
            Sprite sp = P4Sprite(folder, piece);
            if (h <= 0f) h = sp != null ? w * sp.rect.height / sp.rect.width : w;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sp; img.raycastTarget = raycast; img.enabled = sp != null;
            if (sliced && sp != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = Mathf.Max(0.05f, sp.rect.height / h); }
            else { img.type = Image.Type.Simple; img.preserveAspect = true; }
            return img;
        }

        private static Button P4Button(Transform parent, string name, string folder, string piece, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick, bool enabled = true)
        {
            Image img = P4(parent, name, folder, piece, x, y, w, h, true, true);
            Button b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
            if (onClick != null) b.onClick.AddListener(onClick);
            b.interactable = enabled;
            return b;
        }

        /// <summary>Invisible tap area.</summary>
        private static Button P4Hit(Transform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>(); img.color = new Color(0f, 0f, 0f, 0f); img.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; b.onClick.AddListener(onClick);
            return b;
        }

        /// <summary>A slot of a piece as a px rect: the piece placed at (x, y, w, h), the slot given as fractions of the piece (x0, y0, x1, y1).</summary>
        private static Rect Slot(float x, float y, float w, float h, float fx0, float fy0, float fx1, float fy1) => new Rect(x + fx0 * w, y + fy0 * h, (fx1 - fx0) * w, (fy1 - fy0) * h);

        private void OpenEmbassyScreen(string title, bool donationsOnly = false)
        {
            CloseTilePanel();
            _tilePanel = new GameObject("TilePanel", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _tilePanel.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(_tilePanel.GetComponent<RectTransform>());
            Image bd = _tilePanel.GetComponent<Image>(); bd.sprite = Resources.Load<Sprite>("UI/GuildDonationsEmbassy3DV1/pieces/Embassy_Backdrop_Hall_1920x1080"); bd.color = bd.sprite != null ? Color.white : new Color(0.03f, 0.05f, 0.09f, 1f);
            _tilePanel.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Transform host = _tilePanel.transform;

            // the main panel (9-slice) and the title plate (9-slice) from the Embassy pieces
            Image panel = P4(host, "TilePanelBox", GEF, "GE2_Panel_Main", 245f, 110f, 1425f, 690f, true);
            Image titlePlate = P4(host, "TitleScroll", GEF, "GE2_Title_Plate", 580f, 6f, 760f, 108f, true);
            Guild3D.Label(titlePlate.transform, "Title", StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP"), 120f, 20f, 520f, 70f, 46, Guild3D.Gold, true);
            const string K = Guild3D.DonationsEmbassy;      // only the close button (no close piece in the new set yet)
            Button close = Guild3D.PieceButton(host, "Btn_TilePanelClose", K, "Button_Red_Normal", 1808f, 18f, 82f, 62f, CloseTilePanel);
            Guild3D.Field(close.GetComponent<Image>(), K, "Button_Red_Normal", "label", "×", 32, Guild3D.Ivory, true, TextAnchor.MiddleCenter);

            int unhelped = UnhelpedCount();      // CR-566: HELP ALL counts, and helps, only the requests not helped yet
            int done = 0;
            for (int hi = 0; hi < _revHelped.Length; hi++) if (_revHelped[hi]) done++;
            if (!donationsOnly)
            {
                Button helpAll = P4Button(host, "Btn_HelpAll", GEF, unhelped > 0 ? "GE2_Help_All_Normal" : "GE2_Help_All_Disabled", 740f, 134f, 440f, 80f, HelpAll, unhelped > 0);
                Guild3D.Label(helpAll.transform, "Text", unhelped > 0 ? StringTable.F("guildhallentrypresenter.help_all_n", "HELP ALL ({0})", unhelped) : StringTable.T("guildhallentrypresenter.help_all_done", "ALL HELPED"), 70f, 12f, 300f, 56f, 30, Guild3D.Ivory, true);
                // R4 audit 2: Donations is its OWN screen, opened from this button (it used to be stacked under the list)
                Button toDonations = P4Button(host, "Btn_OpenDonations", GEF, "GE2_Button_Donate_Normal", 745f, 826f, 430f, 84f, () => OpenDonationsScreen(StringTable.T("guildhallentrypresenter.donations", "DONATIONS")));
                Guild3D.Label(toDonations.transform, "Text", StringTable.T("guildhallentrypresenter.donations", "DONATIONS"), 30f, 8f, 370f, 68f, 30, Guild3D.Ivory, true);
                BuildEmbassyRows(host, title);
                return;
            }
            BuildDonationsPanel(host, done);
        }

        private void BuildEmbassyRows(Transform host, string title)
        {
            const float RowW = 1085f, Pitch = 90f, rx = 420f, ry0 = 252f, viewH = 450f;      // five rows visible inside the frame (it ends at y 800); the rest scroll
            const float RowH = 80f;
            // eight requests do not fit the frame: the rows sit in a scrolling window of four
            var viewGo = new GameObject("RequestScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            viewGo.transform.SetParent(host, false);
            Guild3D.PlaceTopLeft((RectTransform)viewGo.transform, rx, ry0, RowW, viewH);
            Image viewImg = viewGo.GetComponent<Image>(); viewImg.color = new Color(0f, 0f, 0f, 0f); viewImg.raycastTarget = true;
            var contentGo = new GameObject("Content", typeof(RectTransform)); contentGo.transform.SetParent(viewGo.transform, false);
            RectTransform content = (RectTransform)contentGo.transform;
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(0f, MyriadOfDragons.Metagame.DemoData.GuildSandboxData.Embassy.Length * Pitch);
            var sr = viewGo.GetComponent<ScrollRect>(); sr.horizontal = false; sr.vertical = true; sr.content = content; sr.viewport = (RectTransform)viewGo.transform; sr.movementType = ScrollRect.MovementType.Clamped;
            for (int i = 0; i < _revHelped.Length; i++)
            {
                var req = MyriadOfDragons.Metagame.DemoData.GuildSandboxData.Embassy[i];
                bool helped = _revHelped[i]; int idx = i;
                float ry = i * Pitch;
                // R4 audit 2: four SEPARATE cells (requester | request | timer | HELP), each its own plate; nothing from the old row art sits under the text
                RowBar(content, "RowPlate_" + i, 0f, ry, RowW, RowH, new Color(0.05f, 0.08f, 0.15f, 0.96f));
                Rect portraitCell = new Rect(12f, ry + 6f, 68f, 68f), nameCell = new Rect(92f, ry + 10f, 240f, 60f), reqCell = new Rect(344f, ry + 10f, 370f, 60f), timeCell = new Rect(726f, ry + 10f, 160f, 60f), helpCell = new Rect(900f, ry + 10f, 170f, 60f);
                Sprite portrait = Resources.Load<Sprite>("UI/Avatar3DV1/pieces/Avatar_" + (i + 1));
                if (portrait == null) portrait = Guild3D.Crest(i);
                if (portrait != null)
                {
                    var pg = new GameObject("Requester_" + i, typeof(RectTransform), typeof(Image)); pg.transform.SetParent(content, false);
                    Guild3D.PlaceTopLeft((RectTransform)pg.transform, portraitCell.x, portraitCell.y, portraitCell.width, portraitCell.height);
                    Image ci = pg.GetComponent<Image>(); ci.sprite = portrait; ci.preserveAspect = true; ci.raycastTarget = false;
                }
                Color ink = helped ? new Color(0.72f, 0.72f, 0.76f) : Guild3D.Ivory;
                RowBar(content, "NameCell_" + i, nameCell.x, nameCell.y, nameCell.width, nameCell.height, new Color(0.10f, 0.16f, 0.30f, 0.95f));
                Text nm = Guild3D.Label(content, "Name_" + i, req.Requester, nameCell.x + 8f, nameCell.y, nameCell.width - 16f, nameCell.height, 22, ink, true);
                nm.horizontalOverflow = HorizontalWrapMode.Wrap; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 18; nm.resizeTextMaxSize = 22;
                RowBar(content, "RequestCell_" + i, reqCell.x, reqCell.y, reqCell.width, reqCell.height, new Color(0.08f, 0.12f, 0.22f, 0.95f));
                string kindLabel = req.Kind == "research" ? StringTable.T("guildhallentrypresenter.request_research", "RESEARCH") : StringTable.T("guildhallentrypresenter.request_building", "BUILDING UPGRADE");
                Text rq = Guild3D.Label(content, "Request_" + i, kindLabel + "\n" + StringTable.F("guildhallentrypresenter.request_target", "{0}  Lv {1}", req.Target, req.Level), reqCell.x + 10f, reqCell.y + 2f, reqCell.width - 20f, reqCell.height - 4f, 20, ink, true, TextAnchor.MiddleLeft);
                rq.resizeTextForBestFit = true; rq.resizeTextMinSize = 18; rq.resizeTextMaxSize = 20; rq.horizontalOverflow = HorizontalWrapMode.Wrap;
                RowBar(content, "TimerCell_" + i, timeCell.x, timeCell.y, timeCell.width, timeCell.height, new Color(0.08f, 0.12f, 0.22f, 0.95f));
                Text tm = Guild3D.Label(content, "Timer_" + i, helped ? StringTable.T("guildhallentrypresenter.helped", "HELPED") : StringTable.F("guildhallentrypresenter.minutes_left", "{0} min left", req.MinutesLeft), timeCell.x + 6f, timeCell.y, timeCell.width - 12f, timeCell.height, 20, ink, true);
                tm.resizeTextForBestFit = true; tm.resizeTextMinSize = 18; tm.resizeTextMaxSize = 20; tm.horizontalOverflow = HorizontalWrapMode.Wrap;
                Button hb = P4Button(content, "HelpPill_" + i, GEF, helped ? "GE2_Help_All_Disabled" : "GE2_Help_All_Normal", helpCell.x, helpCell.y, helpCell.width, helpCell.height, () => { _revHelped[idx] = true; OpenEmbassyScreen(title); }, !helped);
                Text hl = Guild3D.Label(hb.transform, "HelpLabel_" + i, StringTable.T("guildhallentrypresenter.help_pill", "HELP"), 20f, 6f, helpCell.width - 40f, helpCell.height - 12f, 24, helped ? new Color(0.78f, 0.78f, 0.80f) : Guild3D.Ivory, true);
                hl.resizeTextForBestFit = true; hl.resizeTextMinSize = 18; hl.resizeTextMaxSize = 24;
            }
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
        }

        private void BuildDonationsPanel(Transform host, int done)
        {
            // ---- Donations is a separate framed panel, with its own title band; it is not a divider merged into Help.
            Image sectionHeader = P4(host, "DonationsHeader", GEF, "GE2_Title_Plate", 580f, 300f, 760f, 60f, true); sectionHeader.gameObject.SetActive(false);      // R4: the screen title already says DONATIONS
            Guild3D.Label(sectionHeader.transform, "Title", StringTable.T("guildhallentrypresenter.donations", "DONATIONS"), 120f, 8f, 520f, 44f, 30, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            Image donation = P4(host, "DonationsStrip", GEF, "GE2_Panel_Main", 245f, 270f, 1425f, 450f, true); donation.enabled = false;      // R4: only a container; the content sits on the main panel parchment, not on a second nested frame
                        Guild3D.Label(donation.transform, "Charges", StringTable.F("guildhallentrypresenter.charges_short", "Charges {0} / 12", _revCharges), 330f, 22f, 300f, 40f, 26, InkBrown, true, TextAnchor.MiddleLeft);
            Image gaugeEmpty = P4(donation.transform, "ChargeGaugeTrack", GEF, "GE2_Donations_Strip_Empty", 330f, 64f, 330f);
            Image gauge = P4(donation.transform, "ChargeGauge", GEF, "GE2_Donations_Strip_Filled", 330f, 64f, 330f);
            gauge.type = Image.Type.Filled; gauge.fillMethod = Image.FillMethod.Horizontal; gauge.fillOrigin = 0; gauge.fillAmount = (14f + (704f - 36f) * Mathf.Clamp(_revCharges, 0, 12) / 12f) / 704f;
            Guild3D.Label(donation.transform, "NextCharge", StringTable.T("guildhallentrypresenter.next_charge_pending", "Next charge —"), 700f, 24f, 250f, 76f, 24, InkBrown, true);
            Button donate = P4Button(donation.transform, "Btn_Donate", GEF, _revCharges > 0 ? "GE2_Button_Donate_Normal" : "GE2_Button_Donate_Disabled", 960f, 26f, 230f, 78f, RequestDonation, _revCharges > 0);
            Guild3D.Label(donate.transform, "Text", StringTable.T("guildhallentrypresenter.donate", "DONATE"), 20f, 8f, 190f, 62f, 28, Guild3D.Ivory, true);
            Image goldSlot = P4(donation.transform, "GoldSlot", GEF, "GE2_Plate_Coin", 1210f, 26f, 270f, 78f, true); goldSlot.gameObject.SetActive(false);      // P2621: an empty pill (no Gold price is defined) is not drawn      // the Gold slot stays empty
            Sprite goldIcon = Resources.Load<Sprite>("UI/CurrencyIcons/CI_Gold_64");
            if (goldIcon != null)
            {
                var gi = new GameObject("GoldIcon", typeof(RectTransform), typeof(Image)); gi.transform.SetParent(goldSlot.transform, false);
                Guild3D.PlaceTopLeft((RectTransform)gi.transform, 20f, 14f, 50f, 50f);
                Image gim = gi.GetComponent<Image>(); gim.sprite = goldIcon; gim.preserveAspect = true; gim.raycastTarget = false;
            }
            Image helpsPlate = P4(donation.transform, "HelpsPlate", GEF, "GE2_Plate_Handshake", 70f, 124f, 600f, 70f, true);
            Guild3D.Label(helpsPlate.transform, "HelpsToday", StringTable.F("guildhallentrypresenter.helps_today", "Helps given today {0} / 20", done), 215f, 12f, 360f, 46f, 24, InkBrown, true, TextAnchor.MiddleLeft);
            Image gainPlate = P4(donation.transform, "GainPlate", GEF, "GE2_Plate_Shield", 730f, 124f, 640f, 70f, true);
            Guild3D.Label(gainPlate.transform, "ContributionGained", StringTable.T("guildhallentrypresenter.contribution_gained_empty", "Guild Contribution gained: —"), 200f, 12f, 420f, 46f, 22, InkBrown, true, TextAnchor.MiddleLeft);
            Guild3D.Label(donation.transform, "DonationsNote", StringTable.T("guildhallentrypresenter.donations_note_sandbox", "Donate a charge to support your guild. Each donation credits +10 Guild Contribution at once."), 70f, 230f, 1280f, 90f, 26, InkBrown, false, TextAnchor.UpperLeft);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
        }

        private void OpenDonationsScreen(string title)
        {
            // P2650: Donations has its OWN layout (the blue guild modal frame of the landing family), not the Embassy parchment: three info plates in a row,
            // DONATE centred under them, the sentence inset 40 px from the frame, and an EMBASSY HELP link below.
            if (_tilePanel != null) DestroyImmediate(_tilePanel);
            BuildKitModal(string.Empty, out Rect content);
            Transform host = _tilePanel.transform;
            Transform crestTitle = host.Find("ModalTitle"); if (crestTitle != null) crestTitle.gameObject.SetActive(false);
            {   // GUILDUI: Donations is its own screen, not a popup over a readable hall: an opaque hall scene behind the frame, the Guild Hall no longer shows through
                Image scene = _tilePanel.GetComponent<Image>(); scene.sprite = Resources.Load<Sprite>("UI/GuildDonationsEmbassy3DV1/pieces/Embassy_Backdrop_Hall_1920x1080"); scene.color = scene.sprite != null ? new Color(0.30f, 0.36f, 0.55f, 1f) : new Color(0.02f, 0.04f, 0.10f, 1f); scene.type = Image.Type.Simple;
            }
            Guild3D.Label(host, "DonationsTitle", StringTable.T("guildhallentrypresenter.donations", "DONATIONS"), content.x, content.y - 70f, content.width, 56f, 40, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            int done = 0;
            for (int hi = 0; hi < _revHelped.Length; hi++) if (_revHelped[hi]) done++;
            const float PW = 288f, PH = 92f, Gap = 13f;
            string[] heads = { StringTable.T("guildhallentrypresenter.donations_charges", "CHARGES"), StringTable.T("guildhallentrypresenter.donations_helps", "HELPS"), StringTable.T("guildhallentrypresenter.donations_contribution", "CREDITED") };
            string[] vals = { _revCharges + " / 12", done + " / 20", _lastCredit > 0 ? "+" + _lastCredit : "—" };
            for (int k = 0; k < 3; k++)
            {
                Image plate = KitRow(host, "InfoPlate_" + k, "Row_Contribution", new Rect(content.x + k * (PW + Gap), content.y + 4f, PW, PH), heads[k], vals[k]);
                foreach (Text t in plate.GetComponentsInChildren<Text>(true)) { t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 24; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; }
            }
            {   // GUILDUI: the charge gauge: twelve pips, the full ones filled, so what is left to donate reads at a glance
                const float pip = 30f, pg = 14f; float px0 = content.x + (content.width - (12 * pip + 11 * pg)) * 0.5f;
                for (int pi = 0; pi < 12; pi++)
                {
                    RectTransform gem = RowBar(host, "ChargePip" + pi, px0 + pi * (pip + pg), content.y + 452f, pip, pip, pi < _revCharges ? new Color(0.96f, 0.82f, 0.46f, 1f) : new Color(0.55f, 0.50f, 0.36f, 1f)).rectTransform;
                    gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    RowBar(gem, "Fill", 3f, 3f, pip - 6f, pip - 6f, pi < _revCharges ? new Color(0.30f, 0.62f, 1f, 1f) : new Color(0.06f, 0.08f, 0.14f, 1f));
                }
            }
            float bw = 340f, bh = 88f;
            string kitBlue = _revCharges > 0 ? "Button_Blue_Normal" : "Button_Blue_Disabled";
            if (_donatePending && _revCharges > 0)
            {
                // P2689: a DONATE tap only previews the cost and the credit; CONFIRM does the credit, CANCEL backs out and nothing is spent.
                float pw = 300f, pgap = 24f, px = content.x + (content.width - (2f * pw + pgap)) * 0.5f;
                Button confirm = Guild3D.PieceButton(host, "Btn_DonateConfirm", Guild3D.DonationsEmbassy, "Button_Blue_Normal", px, content.y + 124f, pw, bh, ConfirmDonation);
                Guild3D.Field(confirm.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Blue_Normal", "label", StringTable.T("guildhallentrypresenter.donate_confirm", "CONFIRM"), 30, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
                Button cancelDonate = Guild3D.PieceButton(host, "Btn_DonateCancel", Guild3D.DonationsEmbassy, "Button_Red_Normal", px + pw + pgap, content.y + 124f, pw, bh, CancelDonation);
                Guild3D.Field(cancelDonate.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.donate_cancel", "CANCEL"), 30, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            }
            else
            {
                Button donate = Guild3D.PieceButton(host, "Btn_Donate", Guild3D.DonationsEmbassy, kitBlue, content.x + (content.width - bw) * 0.5f, content.y + 124f, bw, bh, RequestDonation);
                donate.interactable = _revCharges > 0;
                Guild3D.Field(donate.GetComponent<Image>(), Guild3D.DonationsEmbassy, kitBlue, "label", StringTable.T("guildhallentrypresenter.donate", "DONATE"), 30, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            }
            string noteText = _donatePending && _revCharges > 0
                ? StringTable.F("guildhallentrypresenter.donate_preview", "This donation costs 1 charge ({0} left after) and credits +{1} Guild Contribution. Tap CONFIRM to donate.", _revCharges - 1, MyriadOfDragons.Empire.GuildResearchSandbox.DonationCredit)
                : StringTable.T("guildhallentrypresenter.donations_note_sandbox", "Donate a charge to support your guild. Each donation credits +10 Guild Contribution at once.");
            Text note = Guild3D.Label(host, "DonationsNote", noteText, content.x + 40f, content.y + 238f, content.width - 80f, 84f, 26, _donatePending ? Guild3D.Gold : Guild3D.Ivory, _donatePending, TextAnchor.UpperCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap; note.verticalOverflow = VerticalWrapMode.Overflow;
            Button link = Guild3D.PieceButton(host, "Btn_BackToEmbassy", Guild3D.DonationsEmbassy, "Button_Blue_Normal", content.x + (content.width - 380f) * 0.5f, content.y + 346f, 380f, 84f, () => OpenEmbassyScreen(StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP")));
            Guild3D.Field(link.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Blue_Normal", "label", StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP"), 26, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            Rect closeRow = new Rect(1340f, 908f, 190f, 86f);
            Button close = Guild3D.PieceButton(host, "Btn_TilePanelClose", Guild3D.DonationsEmbassy, "Button_Red_Normal", closeRow.x, closeRow.y, closeRow.width, closeRow.height, CloseTilePanel);
            Guild3D.Field(close.GetComponent<Image>(), Guild3D.DonationsEmbassy, "Button_Red_Normal", "label", StringTable.T("guildhallentrypresenter.close", "CLOSE"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
        }

        private static Image RowBar(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>(); img.color = c; img.raycastTarget = false; return img;
        }

        private void HelpAll()
        {
            for (int i = 0; i < _revHelped.Length; i++) _revHelped[i] = true;
            OpenEmbassyScreen(StringTable.T("guildhallentrypresenter.embassy_help", "EMBASSY HELP"));
        }

        private bool _donatePending;      // P2689: DONATE was tapped and the preview is showing; nothing is spent or credited until CONFIRM

        private void RequestDonation()
        {
            if (_revCharges <= 0) return;
            _donatePending = true;
            OpenDonationsScreen(StringTable.T("guildhallentrypresenter.donations", "DONATIONS"));
        }

        private void CancelDonation()
        {
            _donatePending = false;
            OpenDonationsScreen(StringTable.T("guildhallentrypresenter.donations", "DONATIONS"));
        }

        private void ConfirmDonation()
        {
            _donatePending = false;
            if (_revCharges <= 0) return;
            _revCharges--;
            MyriadOfDragons.Empire.GuildResearchSandbox.Credit(MyriadOfDragons.Empire.GuildResearchSandbox.DonationCredit);      // P2676: the sandbox credits at once
            _lastCredit = MyriadOfDragons.Empire.GuildResearchSandbox.DonationCredit;
            AudioService.PlayUi("Packs4_Guild_CoinPour");
            OpenDonationsScreen(StringTable.T("guildhallentrypresenter.donations", "DONATIONS"));
            MyriadOfDragons.Metagame.ExternalLink.ShowDefaultToast("guildhallentrypresenter.donated_toast", StringTable.F("guildhallentrypresenter.donated_credit_toast", "Donated: +{0} Guild Contribution. {1} charges left.", _lastCredit, _revCharges));      // CR-536 (P536): the donate is not sound-only
        }

        /// <summary>ApplyFramedPanel adds a hanging diamond ornament to content panels; the modal, its CLOSE button and the Store panel do not want it.</summary>
        private static void StripDiamond(Image img)
        {
            Transform d = img != null ? img.transform.Find("DiamondOverlay") : null;
            if (d != null) DestroyImmediate(d.gameObject);
        }

        // ---------------- Guild Store view: the store[] items of the guild snapshot, own Back to the Landing ----------------
        private GameObject _storeView;
        private MyriadOfDragons.Frontier.Cc10FrontierClient _storeClient;
        private RectTransform _storeList;
        private static readonly Rect StorePx = new Rect(430f, 150f, 1060f, 830f);

        /// <summary>GUILD_SYSTEM_COPY (D72, system language only): the out-of-stock line and the empty-shelf reason; neither names a person.</summary>
        public static string StoreOutOfStockCopy => StringTable.T("guildhallentrypresenter.out_of_stock_an_officer_can_restock", "Out of stock. An officer can restock this item.");
        public static string StoreEmptyShelfCopy => StringTable.T("guildhallentrypresenter.no_items_are_stocked_officers_can_re", "No items are stocked. Officers can restock the shelf.");

        private int _storeSelected;
        private const float StoreRootW = 1824f;
        private string _landingContribution = string.Empty;
        private int _storeTab;      // 0 ALL, 1 AVAILABLE, 2 OUT OF STOCK (the categories the store data actually carries: availability)
        private int _storeSort;     // 0 A-Z, 1 available first
        private string _storeSearch = string.Empty;
        private RectTransform _storeHeader;
        private string[] _storeNames = System.Array.Empty<string>();

        private void OpenGuildStore()
        {
            CloseGuildStore();
            _storeSelected = 0; _storeTab = 0; _storeSort = 0; _storeSearch = string.Empty;
            // WH-62: the Guild Store is ONE kit screen (GuildStore3DV1): panel frame, detail frame, filter tabs, search, sort, stock counter and tiles, all from the kit.
            RectTransform view = Guild3D.Root(_canvasObj.transform, "GuildStoreView", new Color(0.03f, 0.04f, 0.07f, 1f));
            _storeView = view.gameObject;
            Sprite hall = Resources.Load<Sprite>(KitFolder + StoreBackdropSpriteName) ?? LoadBackdrop();      // the Guild Store scene plate behind the store (the hall backdrop only if it is missing)
            if (hall != null)
            {
                var bgo = new GameObject("StoreBackdrop", typeof(RectTransform), typeof(Image)); bgo.transform.SetParent(_storeView.transform, false); bgo.transform.SetAsFirstSibling();
                UISharedFoundation.StretchFull((RectTransform)bgo.transform);
                Image bi = bgo.GetComponent<Image>(); bi.sprite = hall; bi.preserveAspect = false; bi.raycastTarget = false; bi.color = Color.white;
            }

            var rootGo = new GameObject("StorePanel", typeof(RectTransform));
            rootGo.transform.SetParent(_storeView.transform, false);
            UISharedFoundation.StretchFull((RectTransform)rootGo.transform);
            // WH-65: placements measured from UX59_GuildStore (title, grid panel, detail panel) and UX87_GuildStoreScale (tabs, search, sort, counters), 1920x1080 px
            Image headerPlate = P4(rootGo.transform, "StoreHeaderBanner", GSF, "GS_Header_Banner", 118f, 4f, 600f, 122f, true);
            Text storeTitle = Guild3D.Label(headerPlate.transform, "StoreTitle", StringTable.T("guildhallentrypresenter.guild_store", "GUILD STORE"), 125f, 14f, 400f, 88f, 54, Guild3D.Gold, true);
            storeTitle.resizeTextForBestFit = true; storeTitle.resizeTextMinSize = 18; storeTitle.resizeTextMaxSize = 54; storeTitle.fontSize = 54; storeTitle.horizontalOverflow = HorizontalWrapMode.Wrap; storeTitle.verticalOverflow = VerticalWrapMode.Truncate;

            var header = new GameObject("StoreHeader", typeof(RectTransform));
            header.transform.SetParent(rootGo.transform, false);
            _storeHeader = (RectTransform)header.transform;
            SetNorm(_storeHeader, 0f, 0f, 1f, 1f);

            // the search box lives outside the re-rendered parts so typing keeps its focus
            Image searchPlate = P4(rootGo.transform, "Search", GSF, "GS_Search_Field", 112f, 112f, 405f, 52f, true, true);
            var input = searchPlate.gameObject.AddComponent<InputField>();
            Text searchText = Guild3D.Label(searchPlate.transform, "Text", string.Empty, 62f, 4f, 320f, 44f, 22, Guild3D.Ivory, false, TextAnchor.MiddleLeft);
            searchText.supportRichText = false; searchText.resizeTextForBestFit = true; searchText.resizeTextMinSize = 18; searchText.resizeTextMaxSize = 22; searchText.fontSize = 22; searchText.horizontalOverflow = HorizontalWrapMode.Wrap; searchText.verticalOverflow = VerticalWrapMode.Truncate;
            Text searchHint = Guild3D.Label(searchPlate.transform, "Placeholder", StringTable.T("guildhallentrypresenter.search_short", "Search..."), 62f, 4f, 320f, 44f, 22, Guild3D.Muted, false, TextAnchor.MiddleLeft);
            searchHint.resizeTextForBestFit = true; searchHint.resizeTextMinSize = 18; searchHint.resizeTextMaxSize = 22; searchHint.fontSize = 22; searchHint.horizontalOverflow = HorizontalWrapMode.Wrap; searchHint.verticalOverflow = VerticalWrapMode.Truncate;
            input.textComponent = searchText; input.placeholder = searchHint;
            input.onValueChanged.AddListener(text => { _storeSearch = text ?? string.Empty; _storeSelected = 0; _storePage = 0; RenderStore(); });

            var list = new GameObject("StoreList", typeof(RectTransform));
            list.transform.SetParent(rootGo.transform, false);
            _storeList = (RectTransform)list.transform;
            SetNorm(_storeList, 0f, 0f, 1f, 1f);

            // The store view's own Back returns to the Landing (it only closes this view).
            Guild3D.SkinBack(UiBackButton.Create(_storeView.transform, CloseGuildStore, "Btn_StoreBack"), Guild3D.Store, "Close_Button");

            if (StoreClientOverrideForTests != null) _storeClient = StoreClientOverrideForTests();      // CR-213: the capture harness serves in-memory guild data
            else
            _storeClient = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.DemoCc10FrontierGateway())
#if MOD_DEMO_DATA
                : new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.DemoCc10FrontierGateway());
#else
                : new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.UnityCloudCodeCc10FrontierGateway());
#endif
            _storeClient.Changed += RenderStore;
            LoadStore(_storeClient);
            RenderStore();
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, _storeClient.IsDemoData);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
        }

        /// <summary>EditMode seam: a data source for the Guild Store view (null = the real / demo gateway).</summary>
        public static Func<MyriadOfDragons.Frontier.Cc10FrontierClient> StoreClientOverrideForTests;

        private async void LoadStore(MyriadOfDragons.Frontier.Cc10FrontierClient client)
        {
            try
            {
                if (string.IsNullOrEmpty(client.GuildId)) await client.RefreshGuildIdentityAsync();
                if (this != null && _storeClient == client && !string.IsNullOrEmpty(client.GuildId)) await client.RefreshGuildHallManagementAsync();
            }
            catch (System.Exception) { /* the screen shows the client's own state */ }
        }

        private void CloseGuildStore()
        {
            if (_storeClient != null) { _storeClient.Changed -= RenderStore; _storeClient = null; }
            if (_storeView != null) DestroyImmediate(_storeView);
            _storeView = null;
            _storeList = null;
        }

        /// <summary>A sandbox / demo guild store: the items carry a placeholder cost and BUY records a local purchase (nothing is spent or granted). A live store has no price data, so it shows availability only.</summary>
        private bool StoreSandbox => _storeClient != null && (_storeClient.IsDemoData || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || MyriadOfDragons.Metagame.ReviewBuild.IsOn);

        /// <summary>One line of text sized to its box width (never wrapped, never clipped; 16 px floor kept by the skin opt-out).</summary>
        private static Text StoreLine(Text t, float widthPx, int max, float charWidth = 0.75f)
        {
            int chars = Mathf.Max(1, t.text.Length);
            t.resizeTextForBestFit = true;
            t.fontSize = Mathf.Clamp(Mathf.FloorToInt(widthPx / (chars * charWidth)), 18, max);
            t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, max);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;      // P2648: a Truncate text whose line is taller than its pill draws NOTHING (the name and stat pills were empty)
            return t;
        }

        private int _storePage;
        // niche centres of GS_Shelf_4x2 in its own pixels (826 x 527): four columns, two rows
        private static readonly float[] ShelfNicheX = { 161f, 335f, 504f, 673f }, ShelfNicheY = { 175f, 371f };

        private void RenderStore()
        {
            if (_storeList == null || _storeClient == null) return;
            for (int i = _storeList.childCount - 1; i >= 0; i--) DestroyImmediate(_storeList.GetChild(i).gameObject);
            if (_storeHeader != null) for (int i = _storeHeader.childCount - 1; i >= 0; i--) DestroyImmediate(_storeHeader.GetChild(i).gameObject);

            var state = MyriadOfDragons.Frontier.Cc10ViewModels.ClassifyGuild(_storeClient);
            string message = null;
            if (state != MyriadOfDragons.Frontier.Cc10ViewModels.GuildLoad.Ready && state != MyriadOfDragons.Frontier.Cc10ViewModels.GuildLoad.ReadyStale)
                message = MyriadOfDragons.Frontier.Cc10ViewModels.GuildLoadMessage(state);
            var items = _storeClient.GuildManagement != null ? _storeClient.GuildManagement.store : null;
            if (message == null && (items == null || items.Length == 0)) message = StoreEmptyShelfCopy; // an empty shelf says why, neutrally

            // GUI-14: the shelf, the counter, the filters, the sort, the tiles, the detail panel, BUY and the footer are GuildPieces4DV2/Store pieces at native aspect
            const float SX = 76f, SY = 178f, SW = 1312f;
            Image shelf = P4(_storeList, "ItemsPanel", GSF, "GS_Shelf_4x2", SX, SY, SW);
            float ss = shelf.sprite != null ? SW / shelf.sprite.rect.width : 1.588f;
            Image detailPanel = P4(_storeList, "DetailPanel", GSF, "GS_Detail_Panel", 1414f, 150f, 480f);
            Image footer = P4(_storeList, "StoreFooter", GSF, "GS_Footer_Plate", 380f, 1016f, 1160f, 60f, true);
            Guild3D.Label(footer.transform, "FooterText", StringTable.T("guildhallentrypresenter.store_footer", "Officers restock the shelf."), 150f, 6f, 860f, 46f, 26, Guild3D.Ivory, false);
            if (message != null)
            {
                Guild3D.Label(_storeList, "StoreStatus", message, SX + 120f, SY + 250f, SW - 240f, 220f, 30, Guild3D.Ivory, false);
                return;
            }

            bool sandbox = StoreSandbox;
            int total = 0, availCount = 0;
            foreach (var it in items) { if (it == null) continue; total++; if (it.available) availCount++; }

            // the only permitted store balance: AVAILABLE Guild Contribution (the shield is baked in the pill)
            Image counter = P4(_storeHeader, "ContributionCounter", GSF, "GS_Counter_Pill", 1400f, 12f, 500f, 78f, true);
            StoreLine(Guild3D.Label(counter.transform, "Caption", StringTable.T("guildhallentrypresenter.guild_contribution_available", "GUILD CONTRIBUTION"), 100f, 8f, 250f, 62f, 22, Guild3D.Ivory, true, TextAnchor.MiddleLeft), 250f, 22, 0.72f);
            StoreLine(Guild3D.Label(counter.transform, "Value", MyriadOfDragons.Empire.GuildResearchSandbox.Balance().ToString("N0"), 350f, 8f, 130f, 62f, 30, Guild3D.Gold, true, TextAnchor.MiddleRight), 130f, 30, 0.72f);

            // ---- availability filters (ALL / IN STOCK / OUT)
            string[] tabNames = { StringTable.T("guildhallentrypresenter.all", "ALL"), StringTable.T("guildhallentrypresenter.in_stock_567", "IN STOCK"), StringTable.T("guildhallentrypresenter.out", "OUT") };
            int[] tabCounts = { total, availCount, total - availCount };
            for (int t = 0; t < tabNames.Length; t++)
            {
                int ct = t;
                Button tab = P4Button(_storeHeader, "Tab_" + t, GSF, (_storeTab == t ? "GS_Filter_Pill_Selected_" : "GS_Filter_Pill_Normal_") + (t + 1), 960f + t * 152f, 108f, 148f, 58f, () => { _storeTab = ct; _storeSelected = 0; _storePage = 0; RenderStore(); });
                StoreLine(Guild3D.Label(tab.transform, "Label", tabNames[t] + " " + tabCounts[t], 18f, 6f, 112f, 46f, 22, _storeTab == t ? Guild3D.Gold : Guild3D.Ivory, true), 98f, 22, 0.72f);
            }
            // ---- sort: one two-state toggle, the blue half marks the active order; each half is a tap area
            P4(_storeHeader, "Sort_Toggle", GSF, _storeSort == 0 ? "GS_Sort_Toggle_AZ" : "GS_Sort_Toggle_Stock", 600f, 108f, 320f, 58f, true);
            Guild3D.Label(_storeHeader, "SortAZ", "A-Z", 625f, 112f, 110f, 50f, 22, _storeSort == 0 ? Guild3D.Ivory : Guild3D.Muted, true);
            Guild3D.Label(_storeHeader, "SortStock", StringTable.T("guildhallentrypresenter.stock", "STOCK"), 755f, 112f, 120f, 50f, 22, _storeSort == 1 ? Guild3D.Ivory : Guild3D.Muted, true);
            P4Hit(_storeHeader, "Btn_Sort", 600f, 108f, 160f, 58f, () => { _storeSort = 0; RenderStore(); });
            P4Hit(_storeHeader, "Btn_SortStock", 760f, 108f, 160f, 58f, () => { _storeSort = 1; RenderStore(); });

            // ---- filtered, sorted view of the items
            var shown = new System.Collections.Generic.List<int>();
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                if (_storeTab == 1 && !items[i].available) continue;
                if (_storeTab == 2 && items[i].available) continue;
                if (!string.IsNullOrEmpty(_storeSearch) && (items[i].name ?? string.Empty).IndexOf(_storeSearch, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown.Add(i);
            }
            shown.Sort((a, b) =>
            {
                if (_storeSort == 1 && items[a].available != items[b].available) return items[a].available ? -1 : 1;
                return string.CompareOrdinal(items[a].name, items[b].name);
            });
            if (_storeSelected >= shown.Count) _storeSelected = 0;
            int pages = Mathf.Max(1, (shown.Count + 7) / 8);
            _storePage = Mathf.Clamp(shown.Count > 0 ? _storeSelected / 8 : 0, 0, pages - 1);
            if (shown.Count == 0) Guild3D.Label(_storeList, "NoMatch", StringTable.T("guildhallentrypresenter.no_items_match", "No items match."), SX + 200f, SY + 300f, SW - 400f, 80f, 28, Guild3D.Ivory, false);

            // ---- the tiles in the niches of the shelf (eight per page)
            const float TW = 238f, TH = 247f;
            for (int k = 0; k < 8; k++)
            {
                int n = _storePage * 8 + k;
                if (n >= shown.Count) break;
                int idx = shown[n], captured = n;
                bool sel = n == _storeSelected;
                bool bought = _storeBought.Contains(items[idx].name ?? string.Empty);
                int figPrice = 0, figStock = 0, figLimit = 0, figBought = 0; bool hasFig = sandbox && TryStoreFigures(items[idx].name, out figPrice, out figStock, out figLimit, out figBought);
                bool soldOut = hasFig && (figStock <= 0 || figBought >= figLimit);
                bool outOfStock = !items[idx].available || (hasFig && figStock <= 0);
                bool purchased = !outOfStock && bought && (!hasFig || soldOut);
                string piece = purchased ? "GS_Tile_Purchased" : outOfStock ? "GS_Tile_OutOfStock" : sel ? "GS_Tile_Selected" : "GS_Tile_Normal";
                float cx = SX + ShelfNicheX[k % 4] * ss, cy = SY + ShelfNicheY[k / 4] * ss;
                float x0 = cx - TW * 0.5f, y0 = cy - TH * 0.5f;
                Sprite psp = P4Sprite(GSF, piece);
                float pw = psp != null ? psp.rect.width * (TW / 237f) : TW, ph = psp != null ? psp.rect.height * (TW / 237f) : TH;
                Button tile = P4Button(_storeList, "StoreRow_" + n, GSF, piece, cx - pw * 0.5f, cy - ph * 0.5f, pw, ph, () => { _storeSelected = captured; RenderStore(); });
                Rect well = Slot(x0, y0, TW, TH, 0.27f, 0.077f, 0.72f, 0.49f), namePl = Slot(x0, y0, TW, TH, 0.13f, 0.53f, 0.865f, 0.63f);
                Rect stockPl = Slot(x0, y0, TW, TH, 0.15f, 0.66f, 0.48f, 0.756f), limitPl = Slot(x0, y0, TW, TH, 0.53f, 0.66f, 0.865f, 0.756f), pricePl = Slot(x0, y0, TW, TH, 0.15f, 0.79f, 0.865f, 0.91f);
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image)); iconGo.transform.SetParent(tile.transform, false);
                Guild3D.PlaceTopLeft((RectTransform)iconGo.transform, well.x - x0 + (pw - TW) * 0.5f, well.y - y0 + (ph - TH) * 0.5f, well.width, well.height);
                Image icon = iconGo.GetComponent<Image>(); icon.preserveAspect = true; icon.raycastTarget = false;
                Sprite itemArt = StoreItemArt(idx);      // CR-214 (3): item art from the existing object renders
                icon.sprite = itemArt; icon.enabled = itemArt != null;
                float ox = (pw - TW) * 0.5f, oy = (ph - TH) * 0.5f;
                StoreLine(Guild3D.Label(tile.transform, "Name", items[idx].name, namePl.x - x0 + ox, namePl.y - y0 + oy, namePl.width, namePl.height, 22, sel ? Guild3D.Gold : Guild3D.Ivory, true), namePl.width, 22, 0.70f);
                string stockText = hasFig ? StringTable.F("guildhallentrypresenter.stock_tile", "{0} left", figStock) : (items[idx].available ? StringTable.T("guildhallentrypresenter.stock_available", "In stock") : StringTable.T("guildhallentrypresenter.stock_tile_out", "0 left"));
                string limitText = hasFig ? StringTable.F("guildhallentrypresenter.limit_tile", "{0}/wk", figLimit) : StringTable.T("guildhallentrypresenter.limit_tile_none", "—");
                StoreLine(Guild3D.Label(tile.transform, "Stock", stockText, stockPl.x - x0 + ox, stockPl.y - y0 + oy, stockPl.width, stockPl.height, 20, Guild3D.Ivory, true), stockPl.width, 20, 0.70f);
                StoreLine(Guild3D.Label(tile.transform, "WeeklyLimit", limitText, limitPl.x - x0 + ox, limitPl.y - y0 + oy, limitPl.width, limitPl.height, 20, Guild3D.Muted, false), limitPl.width, 20, 0.70f);
                // the price plate names the approved currency (Guild Contribution is the counter's); it does not invent a value absent from the DTO
                string stateText = outOfStock ? StringTable.T("guildhallentrypresenter.out_of_stock", "OUT OF STOCK")
                    : purchased ? StringTable.T("guildhallentrypresenter.purchased", "PURCHASED")
                    : hasFig ? figPrice.ToString() : "—";
                StoreLine(Guild3D.Label(tile.transform, "State", stateText, pricePl.x - x0 + ox, pricePl.y - y0 + oy, pricePl.width, pricePl.height, 24, items[idx].available ? Guild3D.Gold : new Color(0.85f, 0.5f, 0.45f, 1f), true), pricePl.width, 24, 0.74f);
            }
            if (pages > 1)
            {
                Guild3D.Label(_storeList, "PageText", StringTable.F("guildhallentrypresenter.store_page", "{0} / {1}", _storePage + 1, pages), SX + SW * 0.5f - 60f, SY + 6f, 120f, 30f, 22, Guild3D.Ivory, true);
                P4Button(_storeList, "Btn_PagePrev", GSF, "GS_Filter_Pill_Normal_1", SX + SW * 0.5f - 200f, SY - 2f, 100f, 40f, () => { _storeSelected = Mathf.Max(0, (_storePage - 1) * 8); RenderStore(); }, _storePage > 0);
                P4Button(_storeList, "Btn_PageNext", GSF, "GS_Filter_Pill_Normal_1", SX + SW * 0.5f + 100f, SY - 2f, 100f, 40f, () => { _storeSelected = Mathf.Min(shown.Count - 1, (_storePage + 1) * 8); RenderStore(); }, _storePage < pages - 1);
                Guild3D.Label(_storeList, "PrevArrow", "<", SX + SW * 0.5f - 200f, SY - 2f, 100f, 40f, 24, Guild3D.Ivory, true);
                Guild3D.Label(_storeList, "NextArrow", ">", SX + SW * 0.5f + 100f, SY - 2f, 100f, 40f, 24, Guild3D.Ivory, true);
            }

            // ---- the selected item in the detail panel: art, name, description, availability, limit, price, then BUY
            if (shown.Count == 0) return;
            int chosenIdx = shown[_storeSelected];
            var chosen = items[chosenIdx];
            string chosenName = chosen.name ?? string.Empty;
            bool chosenBought = _storeBought.Contains(chosenName);
            const float DX = 1414f, DY = 150f, DW = 480f;
            float DH = detailPanel.rectTransform.sizeDelta.y;
            Rect dWell = Slot(DX, DY, DW, DH, 0.28f, 0.104f, 0.735f, 0.405f), dName = Slot(DX, DY, DW, DH, 0.14f, 0.44f, 0.862f, 0.50f), dBig = Slot(DX, DY, DW, DH, 0.12f, 0.526f, 0.887f, 0.72f);
            Rect dAvail = Slot(DX, DY, DW, DH, 0.133f, 0.745f, 0.472f, 0.80f), dLimit = Slot(DX, DY, DW, DH, 0.513f, 0.745f, 0.873f, 0.80f), dPrice = Slot(DX, DY, DW, DH, 0.236f, 0.83f, 0.774f, 0.89f);
            var selImgGo = new GameObject("SelectedIcon", typeof(RectTransform), typeof(Image)); selImgGo.transform.SetParent(_storeList, false);
            Guild3D.PlaceTopLeft((RectTransform)selImgGo.transform, dWell.x, dWell.y, dWell.width, dWell.height);
            Image sel0 = selImgGo.GetComponent<Image>(); sel0.preserveAspect = true; sel0.raycastTarget = false;
            Sprite selArt = StoreItemArt(chosenIdx); sel0.sprite = selArt; sel0.enabled = selArt != null;
            StoreLine(Guild3D.Label(_storeList, "SelectedTitle", chosenName, dName.x, dName.y, dName.width, dName.height, 28, Guild3D.Gold, true), dName.width, 28, 0.70f);

            int chPrice = 0, chStock = 0, chLimit = 0, chBought = 0; bool chosenFig = sandbox && TryStoreFigures(chosenName, out chPrice, out chStock, out chLimit, out chBought);
            bool chosenSoldOut = chosenFig && (chStock <= 0 || chBought >= chLimit);
            string note = !chosen.available || (chosenFig && chStock <= 0) ? StoreOutOfStockCopy
                : chosenBought ? StringTable.T("guildhallentrypresenter.closed_test_purchase", "Closed test purchase recorded. No balance changed.")
                : chosenFig ? StringTable.F("guildhallentrypresenter.store_item_note_sandbox", "Closed-test data. Stock {0}, limit {1} per week.", chStock, chLimit)
                : StringTable.T("guildhallentrypresenter.store_item_note", "In stock. Weekly limit and price load from the guild service.");
            Text noteT = Guild3D.Label(_storeList, "SelectedNote", note, dBig.x + 14f, dBig.y + 6f, dBig.width - 28f, dBig.height - 12f, 24, Guild3D.Ivory, false);
            noteT.resizeTextMinSize = 18;
            string subline = !chosen.available ? StringTable.T("guildhallentrypresenter.out_of_stock", "Out of stock") : chosenBought ? StringTable.T("guildhallentrypresenter.purchased", "PURCHASED") : StringTable.T("guildhallentrypresenter.in_stock_567", "IN STOCK");
            StoreLine(Guild3D.Label(_storeList, "SelectedState", subline, dAvail.x, dAvail.y, dAvail.width, dAvail.height, 22, Guild3D.Ivory, true), dAvail.width, 22, 0.80f);
            Guild3D.Label(_storeList, "SelectedLimit", chosenFig ? StringTable.F("guildhallentrypresenter.limit_n_short", "Limit {0}/wk", chLimit) : StringTable.T("guildhallentrypresenter.weekly_limit_short", "Limit —"), dLimit.x, dLimit.y, dLimit.width, dLimit.height, 22, Guild3D.Ivory, true);
            if (!sandbox) return;
            StoreLine(Guild3D.Label(_storeList, "SelectedCost", StringTable.T("guildhallentrypresenter.guild_contribution_short", "Guild Contribution") + "  " + (chosenFig ? chPrice.ToString() : "—"), dPrice.x + 6f, dPrice.y, dPrice.width - 12f, dPrice.height, 24, Guild3D.Gold, true), dPrice.width - 12f, 24, 0.72f);

            bool canBuy = chosen.available && (chosenFig ? !chosenSoldOut : !chosenBought);
            Button buy = P4Button(_storeList, "Btn_Buy", GSF, canBuy ? "GS_Button_Gold_Normal" : "GS_Button_Grey_Disabled", 1440f, 880f, 430f, 100f,
                canBuy ? (UnityEngine.Events.UnityAction)(() => { _storeBought.Add(chosenName); _storeCount[chosenName ?? string.Empty] = StoreBoughtCount(chosenName) + 1; AudioService.PlayUi("Packs4_Guild_CoinPour"); RenderStore(); }) : null, canBuy);
            Text buyT = Guild3D.Label(buy.transform, "Text", chosenBought && !(chosenFig && !chosenSoldOut) ? StringTable.T("guildhallentrypresenter.purchased", "PURCHASED") : StringTable.T("guildhallentrypresenter.buy", "BUY"), 40f, 14f, 350f, 72f, 44, canBuy ? new Color(0.22f, 0.12f, 0.02f, 1f) : new Color(0.22f, 0.22f, 0.24f, 1f), true);
            StoreLine(buyT, 350f, 44, 0.74f);
        }

        private readonly System.Collections.Generic.HashSet<string> _storeBought = new System.Collections.Generic.HashSet<string>();
        /// <summary>CR-566: how many of an item this session has bought (a purchase is local and spends nothing); the sandbox weekly limit and stock cap it.</summary>
        private readonly System.Collections.Generic.Dictionary<string, int> _storeCount = new System.Collections.Generic.Dictionary<string, int>();
        private int StoreBoughtCount(string name) => _storeCount.TryGetValue(name ?? string.Empty, out int n) ? n : 0;

        /// <summary>The sandbox store figures of an item (CLOSED-TEST DATA, MyriadOfDragons.Metagame.DemoData.GuildSandboxData); stock and limit are counted down by this session's purchases.</summary>
        private bool TryStoreFigures(string name, out int price, out int stockLeft, out int limit, out int bought)
        {
            price = stockLeft = limit = bought = 0;
            if (!MyriadOfDragons.Metagame.DemoData.GuildSandboxData.TryStore(name, out var f)) return false;
            bought = StoreBoughtCount(name);
            price = f.Price; limit = f.WeeklyLimit; stockLeft = System.Math.Max(0, f.Stock - bought);
            return true;
        }
        private static Sprite StoreItemArt(int idx)
        {
            string[] ids = { "UI/SpellObjects3DV1/divine_bolt", "UI/SpellObjects3DV1/mend", "UI/SpellObjects3DV1/war_cry", "UI/SpellObjects3DV1/oracle_sight", "UI/SpellObjects3DV1/stonewall", "UI/SpellObjects3DV1/vital_spark", "UI/SpellObjects3DV1/firestorm", "UI/SpellObjects3DV1/windstep" };
            return Resources.Load<Sprite>(ids[idx % ids.Length]);
        }

        /// <summary>A sub-band (fractions of the field's own height) of a measured field.</summary>
        private static PlateField SubField(PlateField f, float from, float to)
        {
            float h = f.y1 - f.y0;
            return new PlateField { x0 = f.x0, x1 = f.x1, y0 = f.y0 + h * from, y1 = f.y0 + h * to };
        }

        private void OpenFrontierSection(string section)
        {
            Action returnToCaller = _onBack;
            TeardownUI();
            MyriadOfDragons.Frontier.Cc10FrontierPresenter host = gameObject.GetComponent<MyriadOfDragons.Frontier.Cc10FrontierPresenter>();
            if (host == null) host = gameObject.AddComponent<MyriadOfDragons.Frontier.Cc10FrontierPresenter>();
            var client = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.DemoCc10FrontierGateway())
#if MOD_DEMO_DATA
                : new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.DemoCc10FrontierGateway());
#else
                : new MyriadOfDragons.Frontier.Cc10FrontierClient(new MyriadOfDragons.Frontier.UnityCloudCodeCc10FrontierGateway());
#endif
            host.Initialize(onBack: () =>
            {
                if (Application.isPlaying) Destroy(host); else DestroyImmediate(host);
                Initialize(returnToCaller);
            }, client: client, guildId: () => client.GuildId);
            _ = client.RefreshGuildIdentityAsync();
            _ = client.RefreshAsync();
            host.SelectSection(section);
        }

        private void OpenGuildResearch()
        {
            bool researchSandboxOpen = (GuildResearchSandboxEnabled != null && GuildResearchSandboxEnabled()) || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled;
            if (ResearchRouteFor(researchSandboxOpen) == GuildResearchRoute.WhSandbox && OpenWhGuildResearch != null)
            {
                OpenWhGuildResearch(_canvasObj != null ? _canvasObj.transform : transform, () => { });      // GUILDUI: Back from Guild Research returns to the Guild Hall it opened over (it used to call the hall's own caller and leave the hall)
                return;
            }
            OpenFrontierSection(MyriadOfDragons.Frontier.Cc10SystemId.GuildResearch);
        }

        /// <summary>Opens the real Guild Hall management drill-in (Members/Store/Offices/
        /// Positions/Research/Announcements + a Rankings entry) from Guild Hall entry.</summary>
        public void OpenGuildManagementForTests() => OpenGuildManagement(GuildHallManagementPresenter.OfficesTab.Offices);

        private void OpenGuildManagement(GuildHallManagementPresenter.OfficesTab tab)
        {
            Action returnToCaller = _onBack;
            TeardownUI();

            GuildHallManagementPresenter mgmt = gameObject.GetComponent<GuildHallManagementPresenter>();
            if (mgmt == null) mgmt = gameObject.AddComponent<GuildHallManagementPresenter>();

            mgmt.Initialize(() =>
            {
                if (Application.isPlaying) Destroy(mgmt);
                else DestroyImmediate(mgmt);
                // N2/N5: Back from Management returns to the Guild Hall it was opened from (not past it).
                Initialize(returnToCaller);
            }, null, tab);
        }

        /// <summary>Opens the live Guild Expedition gateway shell from Guild Hall entry.</summary>
        public void OpenGuildExpeditionForTests() => OpenGuildExpedition();
        public void OpenGuildStoreForTests() => OpenGuildStore();
        public void OpenTilePanelForTests(string tileId, string title) => OpenTilePanel(tileId, title);

        private void OpenGuildExpedition()
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) return;      // CR-173: no route in the review build
            Action returnToCaller = _onBack;
            TeardownUI();

            GuildExpeditionPresenter expedition = gameObject.GetComponent<GuildExpeditionPresenter>();
            if (expedition == null) expedition = gameObject.AddComponent<GuildExpeditionPresenter>();

            expedition.Initialize(() =>
            {
                if (Application.isPlaying) Destroy(expedition);
                else DestroyImmediate(expedition);
                // N1: the expedition was opened from the Guild Hall, so Back returns to the Guild Hall (whose own Back still goes to the caller).
                Initialize(returnToCaller);
            });
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                // The OpenValues diagnostic is mapped to its short player-facing form:
                // ActionResult.Message carries the full StatusNote when values are not
                // locked, which overflows this band. Repointing only the initial
                // CreateText would leave the long string one click away from returning.
                _statusText.text = message == GuildHallEntryOpenValues.StatusNote
                    ? GuildHallEntryOpenValues.PlayerStatus
                    : (message ?? string.Empty);
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void TeardownUI()
        {
            _statusText = null; // never hand out a reference into a canvas that is being torn down
            _tilePanel = null;
            if (_storeClient != null) { _storeClient.Changed -= RenderStore; _storeClient = null; }
            _storeView = null;
            _storeList = null;
            _portraitStatus = null;
            if (_canvasObj == null) return;
            // Destroy() is deferred to the end of the frame: hide the canvas NOW so a rebuild or Back never
            // leaves two live canvases (two backdrops, two control sets, a raycast dimmer) for a frame.
            if (Application.isPlaying)
            {
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
