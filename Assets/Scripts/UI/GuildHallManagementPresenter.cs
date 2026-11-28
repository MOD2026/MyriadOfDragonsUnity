using System;
using System.Collections.Generic;
using MyriadOfDragons.Frontier;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The in-memory guild of the sandbox / demo build: the edits the Members and Offices screen can make (rank changes, removals, office
    /// appointments, leadership transfer, guild name and crest, disband). The shipped gateways have no command endpoints (the demo gateway answers every
    /// command DEMO_READ_ONLY), so the screen layers these edits over the gateway snapshot. Session-wide, in memory only, never saved, never sent anywhere.
    /// A live (non-sandbox) build never writes here: its controls stay disabled.</summary>
    public static class GuildSandbox
    {
        public static readonly Dictionary<string, int> Rank = new Dictionary<string, int>();
        public static readonly HashSet<string> Removed = new HashSet<string>();
        /// <summary>Seat index (0..4) -> holder member id; an empty string is an explicit VACANT seat (it beats the snapshot).</summary>
        public static readonly Dictionary<int, string> Holders = new Dictionary<int, string>();
        public static readonly Dictionary<int, string> Terms = new Dictionary<int, string>();
        public static string CallerId;
        public static string NameOverride;
        public static int CrestOverride = -1;
        public static bool Disbanded;

        public static void Reset()
        {
            Rank.Clear(); Removed.Clear(); Holders.Clear(); Terms.Clear();
            CallerId = null; NameOverride = null; CrestOverride = -1; Disbanded = false;
        }

        /// <summary>The guild name to show: the edited name, a "disbanded" line after Disband, else <paramref name="fallback"/>.</summary>
        public static string DisplayName(string fallback)
        {
            if (Disbanded) return StringTable.T("guildsandbox.disbanded_name", "Guild disbanded");
            return string.IsNullOrEmpty(NameOverride) ? fallback : NameOverride;
        }

        public static int CrestFor(string guildName) => CrestOverride >= 0 ? CrestOverride : Guild3D.CrestIndex(guildName);
    }

    /// <summary>GUILD MANAGEMENT (UX65 layout and style guide, approved 2026-10-12; decisions D66, D68, D71): two panels side by side on the GuildMembers3DV1 kit.
    /// MEMBERS = a rank filter row (R5 R4 R3 R2 R1), a compact scrolling member list (name, rank, role) and the selected member with PROMOTE / DEMOTE / REMOVE.
    /// OFFICES = the five appointed seats (MASTER BUILDER, ROYAL SCHOLAR, QUARTERMASTER, FIRST ENVOY, GUILD CHAMPION), the selected seat with APPOINT / REVOKE and,
    /// for R5 only, TRANSFER LEADERSHIP / EDIT GUILD / DISBAND (each behind a confirmation). Backed by the already-shipped GetGuildHallManagement contract
    /// (Cc10FrontierClient.GuildManagement). Rank is shown ONLY from the server's rankLevel field when present (never derived from positionId): without it a member
    /// shows "Rank unavailable" and every management control is disabled (fail-closed). No command endpoint exists in the client, so the controls act on the in-memory
    /// <see cref="GuildSandbox"/> in a sandbox / demo build only; a live build keeps them disabled. The shared Back is the only exit.</summary>
    public class GuildHallManagementPresenter : MonoBehaviour
    {
        public const string KitFolder = "UI/Guild4DV1/backdrops/";      // restored by CC13: existing tests read these constants
        public const string BackdropSpriteName = "GuildMembersOffices_Backdrop_1920x1080";
        private const float RefW = 1920f, RefH = 1080f;
        private const string K = Guild3D.Members; // WH-62: the one kit of this screen (GuildMembers3DV1)

        private RectTransform _root;
        private RectTransform _body;
        private Text _status;
        private Action _onBack;
        private Cc10FrontierClient _client;

        public RectTransform RootForTests => _root;
        public string StatusTextForTests => _status != null ? _status.text : null;
        public Cc10FrontierClient ClientForTests => _client;
        public void ShowRankAuthorityForTests() => ShowRankAuthority();
        public string NoticeForTests => _notice;

        /// <summary>Kept for callers that open Management on a named page (the Guild Landing MANAGEMENT tile): both panels are always shown now, so the
        /// value is remembered but changes nothing on screen (D66 cut the four tabs to two panels).</summary>
        public enum OfficesTab { Offices, Announcements, MemberDetail, Roles }
        public static OfficesTab LastTab = OfficesTab.Offices;

        /// <summary>The five appointed offices, in the guide's order.</summary>
        public static readonly string[] SeatNames = { "MASTER BUILDER", "ROYAL SCHOLAR", "QUARTERMASTER", "FIRST ENVOY", "GUILD CHAMPION" };
        public static string NoEligibleEvent => StringTable.T("guildhallmanagementpresenter.no_eligible_event", "No eligible event");
        public static string RankUnavailable => StringTable.T("guildhallmanagementpresenter.rank_unavailable", "Rank loads when you reconnect");

        private static readonly Color Ivory = Guild3D.Ivory, Gold = Guild3D.Gold;
        private static readonly Color Dim = new Color(0.78f, 0.74f, 0.64f, 1f);
        private static readonly Color Muted = new Color(0.85f, 0.78f, 0.62f, 1f);
        private static readonly Color Grey = new Color(0.55f, 0.56f, 0.6f, 1f);
        private const string GmResourceRoot = "UI/GuildPieces4DV2/Members/";

        private static Image GmPiece(Transform parent, string name, string piece, float x, float y, float w, float h, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image image = go.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>(GmResourceRoot + piece);
            image.type = image.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = raycast;
            return image;
        }

        private static Button GmButton(Transform parent, string name, string piece, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick, bool enabled = true)
        {
            Image image = GmPiece(parent, name, piece, x, y, w, h, true);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.interactable = enabled;
            if (onClick != null) button.onClick.AddListener(onClick);
            return button;
        }

        private int _rankFilter; // 0 = all
        private string _selectedMemberId;
        private int _selectedSeat;
        private bool _seenOnline, _wasOffline;
        private string _notice = string.Empty;
        private GameObject _dialog;

        // per-render facts the two panels share
        private string _effSelectedId;
        private int _callerRank;
        private string _callerId;

        /// <summary>The edits are real only on a sandbox / demo gateway (or the review build); a live gateway keeps every command disabled.</summary>
        private bool SandboxMode => _client != null && (_client.IsDemoData || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || MyriadOfDragons.Metagame.ReviewBuild.IsOn);

        public void Initialize(Action onBack, Cc10FrontierClient clientOrNull = null, OfficesTab initialTab = OfficesTab.Offices)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) && !MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) { onBack?.Invoke(); return; } // CR-71 / CR-424; beta_unlock_all opens the closed-test route
            _onBack = onBack;
            LastTab = initialTab;
            TeardownUI();
            if (clientOrNull != null) GuildSandbox.Reset(); // an injected data source (a test, a capture harness) always starts from its own snapshot
            _client = clientOrNull ?? (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new Cc10FrontierClient(new DemoCc10FrontierGateway())
#if MOD_DEMO_DATA
                : new Cc10FrontierClient(new DemoCc10FrontierGateway())
#else
                : new Cc10FrontierClient(new UnityCloudCodeCc10FrontierGateway())
#endif
            );
            _rankFilter = 0;
            _selectedMemberId = null;
            _selectedSeat = 0;
            _notice = string.Empty;
            Build();
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_root, _client.IsDemoData);
            GuildKit.MoveDemoTagTopRight(_root); // top-right corner, never over the panel titles
#endif
            _client.Changed += Render;
            Render();
            _ = Load();
        }

        private async System.Threading.Tasks.Task Load()
        {
            if (string.IsNullOrEmpty(_client.GuildId)) await _client.RefreshGuildIdentityAsync();
            if (this == null || _root == null) return;
            if (!string.IsNullOrEmpty(_client.GuildId)) await _client.RefreshGuildHallManagementAsync();
        }

        private static Sprite Backdrop() => Resources.Load<Sprite>(KitFolder + BackdropSpriteName);

        private void Build()
        {
            var canvasGo = new GameObject("GuildHallManagementCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = UISharedFoundation.MatchWidthOrHeight; // WH-33: aspect-aware (no right-edge cut at 16:10)
            canvasGo.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)canvasGo.transform;

            // one backdrop, full-bleed: the opaque colour is the fallback when the painting is missing
            var bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(_root, false);
            Image backdrop = bgGo.GetComponent<Image>();
            UISharedFoundation.StretchFull(backdrop.rectTransform);
            backdrop.color = new Color(0.06f, 0.07f, 0.1f, 1f);
            backdrop.raycastTarget = false;
            Sprite hall = Backdrop();
            if (hall != null) { backdrop.sprite = hall; backdrop.type = Image.Type.Simple; backdrop.preserveAspect = false; backdrop.color = Color.white; }

            // the 1824px safe-area container, centred: its x origin is the safe-area edge on any aspect
            var bodyGo = new GameObject("Body", typeof(RectTransform));
            bodyGo.transform.SetParent(_root, false);
            _body = (RectTransform)bodyGo.transform;
            GuildKit.PlaceTopCenter(_body, 0f, 0f, 1824f, 1080f);

            // The one shared Back (48,32 160x96): created last so nothing draws over it.
            UiBackButton.Create(_root, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            }, "Btn_Back").transform.SetAsLastSibling();
            Guild3D.SkinBack(_root.Find("Btn_Back").GetComponent<Button>(), Guild3D.Rankings, "Close_Button"); // WH-64
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // data helpers
        // ---------------------------------------------------------------------------------------------------------------------

        private static Cc10GuildMemberDto FindMember(List<Cc10GuildMemberDto> members, string memberId)
        {
            if (string.IsNullOrEmpty(memberId)) return null;
            foreach (Cc10GuildMemberDto m in members) if (m != null && m.memberId == memberId) return m;
            return null;
        }

        private static Cc10GuildPositionDto FindPosition(Cc10GuildManagementSnapshotDto g, string positionId)
        {
            if (string.IsNullOrEmpty(positionId) || g.positions == null) return null;
            foreach (Cc10GuildPositionDto p in g.positions) if (p != null && p.positionId == positionId) return p;
            return null;
        }

        private static string OfficeName(Cc10GuildManagementSnapshotDto g, Cc10GuildOfficeDto o)
        {
            Cc10GuildPositionDto p = FindPosition(g, o.positionId);
            return p != null && !string.IsNullOrEmpty(p.name) ? p.name : o.officeId;
        }

        /// <summary>Server rank (1..5) of a member, or 0 when the server did not supply one. Never derived from positionId.</summary>
        public static int RankOf(Cc10GuildMemberDto m) => m != null && m.rankLevel >= 1 && m.rankLevel <= 5 ? m.rankLevel : 0;

        private static string RankText(int rank) => rank > 0 ? "R" + rank : RankUnavailable;

        /// <summary>The rank title (the role a rank carries): R5 leader, R4 officer, and the three member ranks.</summary>
        private static string RankTitle(int rank)
        {
            switch (rank)
            {
                case 5: return StringTable.T("guildhallmanagementpresenter.role_leader", "Leader");
                case 4: return StringTable.T("guildhallmanagementpresenter.role_officer", "Officer");
                case 3: return StringTable.T("guildhallmanagementpresenter.role_trusted", "Trusted");
                case 2: return StringTable.T("guildhallmanagementpresenter.role_member", "Member");
                case 1: return StringTable.T("guildhallmanagementpresenter.role_recruit", "Recruit");
                default: return string.Empty;
            }
        }

        private static int SeatForOffice(string officeName)
        {
            string n = (officeName ?? string.Empty).ToUpperInvariant();
            for (int i = 0; i < SeatNames.Length; i++) if (n.Contains(SeatNames[i])) return i;
            return -1;
        }

        /// <summary>The snapshot members with the sandbox edits applied (removed members dropped, edited ranks swapped in), as fresh copies.</summary>
        private static List<Cc10GuildMemberDto> EffectiveMembers(Cc10GuildManagementSnapshotDto g)
        {
            var list = new List<Cc10GuildMemberDto>();
            if (g.members == null) return list;
            foreach (Cc10GuildMemberDto m in g.members)
            {
                if (m == null || GuildSandbox.Removed.Contains(m.memberId)) continue;
                list.Add(new Cc10GuildMemberDto
                {
                    memberId = m.memberId, displayName = m.displayName, positionId = m.positionId, joinedUtcMs = m.joinedUtcMs, online = m.online,
                    rankLevel = GuildSandbox.Rank.TryGetValue(m.memberId, out int r) ? r : m.rankLevel,
                });
            }
            return list;
        }

        /// <summary>Seat -> holder: the sandbox edit when there is one (an empty string is a vacated seat), else the snapshot office, else (review build) a demo holder.</summary>
        private Cc10GuildMemberDto[] SeatHolders(Cc10GuildManagementSnapshotDto g, List<Cc10GuildMemberDto> members)
        {
            var holders = new Cc10GuildMemberDto[SeatNames.Length];
            if (g.offices != null)
                foreach (Cc10GuildOfficeDto o in g.offices)
                {
                    if (o == null) continue;
                    int seat = SeatForOffice(OfficeName(g, o));
                    if (seat >= 0 && holders[seat] == null) holders[seat] = FindMember(members, o.holderMemberId);
                }
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn && g.members != null)      // CR-221: the five demo offices are filled
                for (int q = 0; q < holders.Length; q++)
                    if (holders[q] == null && !GuildSandbox.Holders.ContainsKey(q) && g.members.Length > q + 1) holders[q] = FindMember(members, g.members[q + 1].memberId);
            foreach (KeyValuePair<int, string> kv in GuildSandbox.Holders)
                if (kv.Key >= 0 && kv.Key < holders.Length) holders[kv.Key] = string.IsNullOrEmpty(kv.Value) ? null : FindMember(members, kv.Value);
            return holders;
        }

        private static readonly string[] Figures = { "elfangel_premium", "elven_high_lord", "princess_premium", "tribal_warrior", "undead_soldier", "wolf_king_premium", "corrupted_warrior", "archangel_premium" };

        /// <summary>One stable figure per member id, so the same member wears the same portrait in the list and on a throne.</summary>
        private static Sprite FigureFor(string memberId)
        {
            int h = 7;
            string id = memberId ?? string.Empty;
            for (int i = 0; i < id.Length; i++) h = unchecked(h * 31 + id[i]);
            return Resources.Load<Sprite>("UI/Standees/Figures3D/" + Figures[(h & 0x7fffffff) % Figures.Length]);
        }

        private static void Portrait(Transform parent, string name, Cc10GuildMemberDto m, float x, float y, float w, float h, int initialSize)
        {
            Sprite fig = m != null ? FigureFor(m.memberId) : null;
            if (fig != null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
                float side = Mathf.Min(w, h);      // a square box centred on the window, so a tall figure always stands in the middle of its circle
                Guild3D.PlaceTopLeft((RectTransform)go.transform, x + (w - side) * 0.5f, y + (h - side) * 0.5f, side, side);
                Image img = go.GetComponent<Image>(); img.sprite = fig; img.preserveAspect = true; img.raycastTarget = false;
            }
            else
            {
                string initial = m == null || string.IsNullOrEmpty(m.displayName) ? "?" : m.displayName.Substring(0, 1).ToUpperInvariant();
                Line(parent, name, initial, x, y, w, h, initialSize, Gold, true, TextAnchor.MiddleCenter, 1f);
            }
        }

        /// <summary>One line of text sized to its box width (the 16 px floor kept by the skin opt-out): never wrapped over a neighbour. <paramref name="charWidth"/> is the
        /// share of the font size one character takes (0.8 caps, about 0.66 mixed case).</summary>
        private static Text Line(Transform parent, string name, string text, float x, float y, float w, float h, int max, Color color, bool bold, TextAnchor anchor, float charWidth = 0.8f)
        {
            Text t = Guild3D.Label(parent, name, text, x, y, w, h, max, color, bold, anchor);
            FitLine(t, w, max, charWidth);
            return t;
        }

        private static void FitLine(Text t, float widthPx, int max, float charWidth = 0.8f)
        {
            int chars = Mathf.Max(1, t.text.Length);
            t.resizeTextForBestFit = false;
            t.fontSize = Mathf.Clamp(Mathf.FloorToInt(widthPx / (chars * charWidth)), 16, max);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = max;
            if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
        }

        /// <summary>A flat translucent plate (no sprite, so it belongs to no kit) under a text that sits outside its kit window.</summary>
        private static Image Backing(Transform parent, string name, float x, float y, float w, float h, float alpha)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>(); img.color = new Color(0.03f, 0.05f, 0.10f, alpha); img.raycastTarget = false;
            return img;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // render
        // ---------------------------------------------------------------------------------------------------------------------

        private void Render()
        {
            if (_body == null) return;
            for (int i = _body.childCount - 1; i >= 0; i--) DestroyImmediate(_body.GetChild(i).gameObject);

            // Reconnect refresh: a real drop after being online, then back online, re-reads identity + management once.
            bool offlineNow = _client.Connection != Cc10Connection.Online;
            if (_wasOffline && !offlineNow) { _wasOffline = false; _ = Load(); }
            else if (offlineNow) _wasOffline = _seenOnline;
            else _seenOnline = true;

            Cc10ViewModels.GuildLoad state = Cc10ViewModels.ClassifyGuild(_client);
            if (state != Cc10ViewModels.GuildLoad.Ready && state != Cc10ViewModels.GuildLoad.ReadyStale)
            {
                // WH-62: the load / empty state is one kit row (GuildMembers3DV1 Row_Member) with the message in the union of its name and detail fields
                Image plate = Guild3D.Piece(_body, "StatusPlate", K, "Row_Member", 312f, 400f, 1200f, 0f);
                PlateField nf = PlateTextField.Load("Row_Member", "name", Guild3D.FieldsPath(K)), df = PlateTextField.Load("Row_Member", "detail", Guild3D.FieldsPath(K));
                _status = Guild3D.FieldIn(plate.transform, new PlateField(nf.x0, nf.y0, df.x1, nf.y1), "Status", Cc10ViewModels.GuildLoadMessage(state), 30, Guild3D.Ivory, false, TextAnchor.MiddleCenter);
                return;
            }
            Cc10GuildManagementSnapshotDto g = _client.GuildManagement;
            if (g == null) return;

            if (SandboxMode && GuildSandbox.Disbanded)
            {
                BuildDisbandedState();
                return;
            }

            // keep a status text object for the stale note (empty when live)
            _status = Guild3D.Label(_body, "Status", state == Cc10ViewModels.GuildLoad.ReadyStale ? Cc10ViewModels.GuildStaleNote : string.Empty, 190f, 40f, 1100f, 40f, 22, Ivory, false, TextAnchor.MiddleLeft);

            List<Cc10GuildMemberDto> members = EffectiveMembers(g);
            _callerId = null; _callerRank = 0;
            if (SandboxMode && g.members != null && g.members.Length > 0)
            {
                if (string.IsNullOrEmpty(GuildSandbox.CallerId)) GuildSandbox.CallerId = g.members[0].memberId; // the first listed member is the signed-in player in a sandbox
                _callerId = GuildSandbox.CallerId;
                _callerRank = RankOf(FindMember(members, _callerId));
            }

            BuildMembersPanel(g, members);
            BuildOfficesPanel(g, members);
            BuildNotice();
        }

        private void BuildNotice()
        {
            if (string.IsNullOrEmpty(_notice)) return;
            Backing(_body, "NoticeBacking", 300f, 940f, 1224f, 56f, 0.72f);
            Transform plate = _body.Find("NoticeBacking");
            Text t = Guild3D.Label(plate, "Notice", _notice, 12f, 4f, 1200f, 48f, 26, Gold, true);
            t.resizeTextMinSize = 18;
        }

        private void SetNotice(string message)
        {
            _notice = message ?? string.Empty;
            Render();
        }

        private void BuildDisbandedState()
        {
            Image plate = Guild3D.Piece(_body, "StatusPlate", K, "Row_Member", 312f, 380f, 1200f, 0f);
            PlateField nf = PlateTextField.Load("Row_Member", "name", Guild3D.FieldsPath(K)), df = PlateTextField.Load("Row_Member", "detail", Guild3D.FieldsPath(K));
            _status = Guild3D.FieldIn(plate.transform, new PlateField(nf.x0, nf.y0, df.x1, nf.y1), "Status",
                StringTable.T("guildhallmanagementpresenter.disbanded_state", "The guild was disbanded (sandbox only). Nothing was changed on a server."), 28, Guild3D.Ivory, false, TextAnchor.MiddleCenter);
            Button restore = Guild3D.PieceButton(_body, "Btn_RestoreGuild", K, "Plate_Appoint_Timer", 712f, 620f, 400f, 120f, () => { GuildSandbox.Reset(); _notice = StringTable.T("guildhallmanagementpresenter.restored", "Sandbox guild restored."); Render(); });
            Guild3D.Field(restore.GetComponent<Image>(), K, "Plate_Appoint_Timer", "text", StringTable.T("guildhallmanagementpresenter.restore_guild", "RESTORE GUILD"), 26, Gold, true, TextAnchor.MiddleCenter, "Text");
            BuildNotice();
        }

        // ---- rank authority (read-only rank-to-permission text, MOS v1.2 11.7 / GUILD_RANKS_R1_R5_CONTRACT): what each rank can do, so officer benefits are visible ----

        private static readonly string[] RankAuthority =
        {
            StringTable.T("guildhallmanagementpresenter.chat_donate_help_and_request_help_vi", "Chat, donate, help and request help, view the roster and research, use the Guild Store after the new-member wait. No management authority."),
            StringTable.T("guildhallmanagementpresenter.same_access_as_r1_a_recognition_rank", "Same access as R1. A recognition rank for established participation."),
            StringTable.T("guildhallmanagementpresenter.same_access_plus_trusted_member_reco", "Same access plus trusted-member recognition. No membership, research or moderation authority by default."),
            StringTable.T("guildhallmanagementpresenter.officer_invite_accept_or_reject_appl", "Officer: invite, accept or reject applications, promote, demote and remove R1-R3, edit announcements, moderate chat, activate and queue guild research, select donation targets, schedule activities, store rotation, audit summaries."),
            StringTable.T("guildhallmanagementpresenter.leader_one_per_guild_every_r4_power", "Leader (one per guild): every R4 power plus appoint, demote and remove R4, edit guild identity, transfer ownership, cancel guild research, disband (24 h pending state)."),
        };

        private GameObject _authorityOverlay;
        private int _authorityRank = 5;

        private void ShowRankAuthority()
        {
            if (_root == null) return;
            if (_authorityOverlay != null) DestroyImmediate(_authorityOverlay);
            _authorityOverlay = new GameObject("RankAuthority", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _authorityOverlay.transform.SetParent(_root, false);
            UISharedFoundation.StretchFull((RectTransform)_authorityOverlay.transform);
            Image dim = _authorityOverlay.GetComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.92f);
            dim.raycastTarget = true;
            _authorityOverlay.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Transform host = _authorityOverlay.transform;
            Image header = Guild3D.Piece(host, "Title", K, "Header_Members", 560f, 90f, 800f, 0f);
            Guild3D.Field(header, K, "Header_Members", "text", StringTable.T("guildhallmanagementpresenter.rank_authority", "RANK AUTHORITY"), 36, Guild3D.Gold, true);
            string[] tabs = { "Tab_R1", "Tab_R2", "Tab_R3", "Tab_R4", "Tab_R5" };
            for (int i = 0; i < 5; i++)
            {
                int rank = i + 1;
                Button t = Guild3D.PieceButton(host, "Rank_R" + rank, K, tabs[i], 360f + i * 244f, 330f, 230f, 112f, () => { _authorityRank = rank; ShowRankAuthority(); });
                Image ti = t.GetComponent<Image>();
                if (rank != _authorityRank) ti.color = new Color(0.62f, 0.64f, 0.7f, 1f);
                Guild3D.Field(ti, K, tabs[i], "label", "R" + rank, 28, rank == _authorityRank ? Guild3D.Gold : Guild3D.Ivory, true);
            }
            Image card = Guild3D.Piece(host, "Box", K, "Card_Office_Held", 360f, 470f, 1200f, 0f);
            Guild3D.Field(card, K, "Card_Office_Held", "name", RankAuthority[_authorityRank - 1], 26, Guild3D.Ivory, false, TextAnchor.MiddleLeft, "Text");
            Button close = Guild3D.PieceButton(host, "Btn_CloseAuthority", K, "Plate_Appoint_Timer", 760f, 830f, 400f, 120f, () => { DestroyImmediate(_authorityOverlay); _authorityOverlay = null; });
            Guild3D.Field(close.GetComponent<Image>(), K, "Plate_Appoint_Timer", "text", StringTable.T("guildhallmanagementpresenter.close", "CLOSE"), 30, Guild3D.Gold, true, TextAnchor.MiddleCenter, "Text");
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // rules of the sandbox guild (the authority text above): who may do what to whom. Each check returns null when allowed, else the reason shown to the player.
        // ---------------------------------------------------------------------------------------------------------------------

        private enum MemberAct { Promote, Demote, Remove }

        private string CheckMemberAct(MemberAct act, Cc10GuildMemberDto target, List<Cc10GuildMemberDto> members, Cc10GuildManagementSnapshotDto g)
        {
            int tr = RankOf(target);
            if (target == null) return StringTable.T("guildhallmanagementpresenter.select_a_member", "Select a member first.");
            if (tr <= 0) return RankUnavailable;
            if (!SandboxMode) return StringTable.T("guildhallmanagementpresenter.only_the_guild_leader_can_do_this", "Only the guild leader can do this");
            if (_callerRank < 4) return StringTable.T("guildhallmanagementpresenter.only_r4_r5_manage", "Only R4 and R5 can manage members.");
            if (target.memberId == _callerId) return StringTable.T("guildhallmanagementpresenter.not_yourself", "You cannot change yourself.");
            if (tr >= _callerRank) return StringTable.T("guildhallmanagementpresenter.below_your_rank", "You can only manage members below your rank.");
            switch (act)
            {
                case MemberAct.Promote:
                    if (tr >= 4) return StringTable.T("guildhallmanagementpresenter.use_transfer", "Use Transfer Leadership to name a new leader.");
                    if (_callerRank == 4 && tr >= 3) return StringTable.T("guildhallmanagementpresenter.officer_promote_cap", "An R4 officer can promote up to R3.");
                    if (tr == 3)
                    {
                        int r4 = 0;
                        foreach (Cc10GuildMemberDto m in members) if (RankOf(m) == 4) r4++;
                        if (g.r4Slots > 0 && r4 >= g.r4Slots) return StringTable.T("guildhallmanagementpresenter.r4_slots_full", "All R4 officer slots are in use.");
                    }
                    return null;
                case MemberAct.Demote:
                    return tr <= 1 ? StringTable.T("guildhallmanagementpresenter.lowest_rank", "Already at the lowest rank.") : null;
                default:
                    return null;
            }
        }

        private string CheckAppoint(Cc10GuildMemberDto candidate, int seat, Cc10GuildMemberDto[] holders)
        {
            if (!SandboxMode) return NoEligibleEvent;
            if (_callerRank <= 0) return RankUnavailable;
            if (_callerRank < 4) return StringTable.T("guildhallmanagementpresenter.only_r4_r5_appoint", "Only R4 and R5 can appoint.");
            if (candidate == null) return StringTable.T("guildhallmanagementpresenter.select_a_member", "Select a member first.");
            if (candidate.memberId == _callerId) return StringTable.T("guildhallmanagementpresenter.no_self_appointment", "No self-appointment.");
            if (RankOf(candidate) <= 0) return RankUnavailable;
            if (RankOf(candidate) >= _callerRank) return StringTable.T("guildhallmanagementpresenter.appoint_lower_rank", "You can appoint members below your rank.");
            if (holders[seat] != null && holders[seat].memberId == candidate.memberId) return StringTable.T("guildhallmanagementpresenter.already_holds", "Already holds this office.");
            return null;
        }

        private void DoPromote(Cc10GuildMemberDto t)
        {
            int to = RankOf(t) + 1;
            GuildSandbox.Rank[t.memberId] = to;
            SetNotice(StringTable.F("guildhallmanagementpresenter.promoted", "{0} promoted to R{1}.", t.displayName, to));
        }

        private void DoDemote(Cc10GuildMemberDto t)
        {
            int to = RankOf(t) - 1;
            GuildSandbox.Rank[t.memberId] = to;
            SetNotice(StringTable.F("guildhallmanagementpresenter.demoted", "{0} demoted to R{1}.", t.displayName, to));
        }

        private void DoRemove(Cc10GuildMemberDto t)
        {
            GuildSandbox.Removed.Add(t.memberId);
            for (int s = 0; s < SeatNames.Length; s++)
                if (GuildSandbox.Holders.TryGetValue(s, out string h) && h == t.memberId) GuildSandbox.Holders[s] = string.Empty;
            // a seat the snapshot gave to this member is vacated too
            if (_selectedMemberId == t.memberId) _selectedMemberId = null;
            VacateSnapshotSeatsOf(t.memberId);
            SetNotice(StringTable.F("guildhallmanagementpresenter.removed", "{0} was removed from the guild.", t.displayName));
        }

        private void VacateSnapshotSeatsOf(string memberId)
        {
            Cc10GuildManagementSnapshotDto g = _client.GuildManagement;
            if (g == null || g.offices == null) return;
            foreach (Cc10GuildOfficeDto o in g.offices)
            {
                if (o == null || o.holderMemberId != memberId) continue;
                int seat = SeatForOffice(OfficeName(g, o));
                if (seat >= 0) GuildSandbox.Holders[seat] = string.Empty;
            }
        }

        private void DoAppoint(Cc10GuildMemberDto candidate, int seat)
        {
            for (int s = 0; s < SeatNames.Length; s++)
                if (s != seat && SeatHolderId(s) == candidate.memberId) GuildSandbox.Holders[s] = string.Empty; // one office per member
            GuildSandbox.Holders[seat] = candidate.memberId;
            GuildSandbox.Terms[seat] = "7d 0h";
            SetNotice(StringTable.F("guildhallmanagementpresenter.appointed", "{0} is now {1} for 7 days.", candidate.displayName, SeatNames[seat]));
        }

        private string SeatHolderId(int seat)
        {
            Cc10GuildManagementSnapshotDto g = _client.GuildManagement;
            if (g == null) return null;
            Cc10GuildMemberDto[] h = SeatHolders(g, EffectiveMembers(g));
            return seat >= 0 && seat < h.Length && h[seat] != null ? h[seat].memberId : null;
        }

        private void DoRevoke(int seat, Cc10GuildMemberDto holder)
        {
            GuildSandbox.Holders[seat] = string.Empty;
            SetNotice(StringTable.F("guildhallmanagementpresenter.revoked", "{0} no longer holds {1}.", holder.displayName, SeatNames[seat]));
        }

        private void DoTransfer(Cc10GuildMemberDto target)
        {
            GuildSandbox.Rank[target.memberId] = 5;
            if (!string.IsNullOrEmpty(_callerId)) GuildSandbox.Rank[_callerId] = 4;
            SetNotice(StringTable.F("guildhallmanagementpresenter.transferred", "{0} is the new guild leader. You are now R4.", target.displayName));
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // confirmation dialogs (kit panel + kit plates): REMOVE, TRANSFER LEADERSHIP, EDIT GUILD, DISBAND
        // ---------------------------------------------------------------------------------------------------------------------

        private void CloseDialog()
        {
            if (_dialog != null) DestroyImmediate(_dialog);
            _dialog = null;
        }

        /// <summary>The scrim + a kit panel of <paramref name="h"/> px height centred on the screen, its title in the panel's own title band; returns the panel image.</summary>
        private Image BeginDialog(string title, float h)
        {
            CloseDialog();
            _dialog = new GameObject("ConfirmDialog", typeof(RectTransform), typeof(Image), typeof(CanvasRenderer));
            _dialog.transform.SetParent(_root, false);
            UISharedFoundation.StretchFull((RectTransform)_dialog.transform);
            Image dim = _dialog.GetComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.88f); dim.raycastTarget = true;
            _dialog.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            const float w = 800f;
            Image panel = GmPiece(_dialog.transform, "Box", "GM_Confirm_Plate", (RefW - w) * 0.5f, (RefH - h) * 0.5f, w, h);
            Guild3D.FieldIn(panel.transform, new PlateField(0.08f, 0.08f, 0.92f, 0.28f), "DialogTitle", title, 30, Gold, true, TextAnchor.MiddleCenter);
            return panel;
        }

        /// <summary>CONFIRM and CANCEL on two kit plates at the foot of the panel.</summary>
        private void AddDialogButtons(Image panel, float panelH, string confirmLabel, Action onConfirm)
        {
            float y = panelH - 118f;
            Button cancel = GmButton(panel.transform, "Btn_DialogCancel", "GM_Button_Amber_Normal", 108f, y, 280f, 84f, CloseDialog);
            Guild3D.FieldIn(cancel.transform, new PlateField(0.08f, 0.16f, 0.92f, 0.84f), "Text", StringTable.T("guildhallmanagementpresenter.cancel", "CANCEL"), 26, Ivory, true, TextAnchor.MiddleCenter);
            Button ok = GmButton(panel.transform, "Btn_DialogConfirm", "GM_Button_Large_Green", 412f, y, 280f, 84f, () => { CloseDialog(); onConfirm?.Invoke(); });
            Guild3D.FieldIn(ok.transform, new PlateField(0.08f, 0.16f, 0.92f, 0.84f), "Text", confirmLabel, 26, Gold, true, TextAnchor.MiddleCenter);
        }

        private void OpenConfirm(string title, string body, string confirmLabel, Action onConfirm)
        {
            const float h = 440f;
            Image panel = BeginDialog(title, h);
            Text t = Guild3D.Label(panel.transform, "DialogBody", body, 80f, 100f, 640f, 190f, 26, Ivory, false, TextAnchor.MiddleCenter);
            t.resizeTextMinSize = 20;
            AddDialogButtons(panel, h, confirmLabel, onConfirm);
        }

        private void OpenEditGuild(string currentName)
        {
            const float h = 540f;
            Image panel = BeginDialog(StringTable.T("guildhallmanagementpresenter.edit_guild_title", "EDIT GUILD"), h);
            Text nameCap = Guild3D.Label(panel.transform, "NameCaption", StringTable.T("guildhallmanagementpresenter.guild_name", "GUILD NAME"), 80f, 100f, 640f, 30f, 22, Muted, true, TextAnchor.MiddleLeft);
            nameCap.resizeTextMinSize = 18;
            Image box = Backing(panel.transform, "NameBox", 80f, 134f, 640f, 58f, 0.9f);
            box.raycastTarget = true;
            var input = box.gameObject.AddComponent<InputField>();
            Text value = Guild3D.Label(box.transform, "Text", currentName, 14f, 4f, 612f, 50f, 28, Ivory, true, TextAnchor.MiddleLeft);
            value.resizeTextForBestFit = false; value.fontSize = 28; value.horizontalOverflow = HorizontalWrapMode.Overflow; value.supportRichText = false;
            input.textComponent = value; input.text = currentName; input.characterLimit = 24; input.targetGraphic = box;
            Text crestCap = Guild3D.Label(panel.transform, "CrestCaption", StringTable.T("guildhallmanagementpresenter.guild_crest", "GUILD CREST"), 80f, 208f, 640f, 30f, 22, Muted, true, TextAnchor.MiddleLeft);
            crestCap.resizeTextMinSize = 18;
            int chosen = GuildSandbox.CrestFor(currentName);
            var frames = new Image[Guild3D.CrestNames.Length];
            for (int i = 0; i < Guild3D.CrestNames.Length; i++)
            {
                int ci = i;
                float cx = 80f + i * 108f;
                frames[i] = Backing(panel.transform, "CrestFrame_" + i, cx, 244f, 96f, 118f, i == chosen ? 0.95f : 0.35f);
                frames[i].color = i == chosen ? new Color(0.55f, 0.42f, 0.14f, 0.95f) : new Color(0.03f, 0.05f, 0.10f, 0.55f);
                frames[i].raycastTarget = true;
                Button pick = frames[i].gameObject.AddComponent<Button>(); pick.targetGraphic = frames[i]; pick.transition = Selectable.Transition.None;
                Sprite cs = Guild3D.Crest(i);
                var cg = new GameObject("Crest_" + i, typeof(RectTransform), typeof(Image)); cg.transform.SetParent(frames[i].transform, false);
                Guild3D.PlaceTopLeft((RectTransform)cg.transform, 8f, 8f, 80f, 102f);
                Image cim = cg.GetComponent<Image>(); cim.sprite = cs; cim.preserveAspect = true; cim.raycastTarget = false; cim.enabled = cs != null;
                pick.onClick.AddListener(() =>
                {
                    chosen = ci;
                    for (int j = 0; j < frames.Length; j++) frames[j].color = j == chosen ? new Color(0.55f, 0.42f, 0.14f, 0.95f) : new Color(0.03f, 0.05f, 0.10f, 0.55f);
                });
            }
            AddDialogButtons(panel, h, StringTable.T("guildhallmanagementpresenter.save", "SAVE"), () =>
            {
                string n = (input.text ?? string.Empty).Trim();
                if (n.Length < 3) { SetNotice(StringTable.T("guildhallmanagementpresenter.name_too_short", "A guild name needs at least 3 letters. Nothing was changed.")); return; }
                GuildSandbox.NameOverride = n;
                GuildSandbox.CrestOverride = chosen;
                SetNotice(StringTable.F("guildhallmanagementpresenter.guild_updated", "Guild updated: {0}.", n));
            });
        }

        // ---- MEMBERS ----------------------------------------------------------------------------------------------------------

        private const float MX = 45f, MY = 130f, MW = 860f, MH = 765f;
        // QA13 item 14: the usable area INSIDE the panel's gold rails (measured on the render: rails at body x 36-64 and 802-832), the one grid every row of the panel snaps to
        private const float InX = MX + 68f, InW = 728f;
        private static readonly string[] TierBadges = { "Tier_1_Diamonds", "Tier_2_Star", "Tier_3_Spear", "Tier_4_Shield", "Tier_5_Winged" };

        private void BuildMembersPanel(Cc10GuildManagementSnapshotDto g, List<Cc10GuildMemberDto> members)
        {
            // UX65 mock: Members panel (canvas x 48-910, y 135-925). The clean panel (no baked portrait grid) carries the compact list.
            GmPiece(_body, "MembersPanelFrame", "GM_Panel_Members", MX, MY, MW, MH);
            Image header = GmPiece(_body, "MembersPanel", "GM_Plate_Cream_1", MX + 266f, MY, 330f, 89f);
            Guild3D.Field(header, K, "Header_Members", "text", StringTable.T("guildhallmanagementpresenter.members", "MEMBERS"), 36, Guild3D.Gold, true, TextAnchor.MiddleCenter, "MembersTitle");

            int[] rankCounts = new int[6];      // WH-GUILD-1: the rank tabs show how many members each rank holds
            for (int memberIndex = 0; memberIndex < members.Count; memberIndex++)
            {
                int memberRank = RankOf(members[memberIndex]);
                if (memberRank >= 1 && memberRank <= 5) rankCounts[memberRank]++;
            }
            Button authority = Guild3D.PieceButton(_body, "Btn_RankAuthority", K, "Plate_Appoint_Timer", MX + 598f, MY + 20f, 186f, 60f, ShowRankAuthority);
            Text authText = Guild3D.Field(authority.GetComponent<Image>(), K, "Plate_Appoint_Timer", "text", StringTable.T("guildhallmanagementpresenter.authority", "AUTHORITY"), 22, Guild3D.Gold, true, TextAnchor.MiddleCenter, "Text"); { RectTransform ar = authText.rectTransform; ar.anchorMin = new Vector2(0.30f, 0.10f); ar.anchorMax = new Vector2(0.97f, 0.90f); ar.offsetMin = ar.offsetMax = Vector2.zero; } FitLine(authText, 150f, 22);      // R4: right of the hourglass icon

            bool anyRank = false;
            int r4Used = 0;
            foreach (Cc10GuildMemberDto m in members) { if (RankOf(m) > 0) anyRank = true; if (RankOf(m) == 4) r4Used++; }
            members.Sort((a, b) =>
            {
                int c = RankOf(b).CompareTo(RankOf(a));
                return c != 0 ? c : string.CompareOrdinal(a.displayName, b.displayName);
            });

            // rank filter row R5 R4 R3 R2 R1 (text and shape, never colour alone); inert until the server supplies ranks
            string[] tabPieces = { "Tab_R5", "Tab_R4", "Tab_R3", "Tab_R2", "Tab_R1" };
            for (int i = 0; i < 5; i++)
            {
                int rank = 5 - i;
                bool filterOn = anyRank && _rankFilter == rank;
                int captured = rank;
                string tabPiece = "GM_Rank_Tab_" + (filterOn ? "Selected_" : "Normal_") + rank;
                Button tab = GmButton(_body, "RankFilter_R" + rank, tabPiece, InX + 20f + i * 134f, MY + 97f, 124f, 70f, () => { if (!anyRank) return; _rankFilter = _rankFilter == captured ? 0 : captured; Render(); }, anyRank);
                Image ti = tab.GetComponent<Image>();
                if (!anyRank) ti.color = Grey; else if (!filterOn && _rankFilter != 0) ti.color = new Color(0.7f, 0.72f, 0.78f, 1f);
                Text tabText = Guild3D.FieldIn(ti.transform, new PlateField(0.34f, 0.18f, 0.94f, 0.82f), "label", "R" + rank + " (" + rankCounts[rank] + ")", 22, filterOn ? Guild3D.Gold : Guild3D.Ivory, true, TextAnchor.MiddleCenter); FitLine(tabText, 80f, 20);      // R4: right of the round tier window, not over it
                // QA13 item 14: the tab's round window was empty: the rank's own Badges3DV1 tier badge (R1 diamonds .. R5 winged) sits in it
                Sprite tierIcon = Guild3D.Get("Badges3DV1", TierBadges[rank - 1]);
                if (tierIcon != null)
                {
                    PlateField iw = PlateTextField.Load(tabPieces[i], "icon_window", Guild3D.FieldsPath(K));
                    float iwW = (iw.x1 - iw.x0) * 124f, iwH = (iw.y1 - iw.y0) * 70f, side = Mathf.Min(iwW, iwH) * 1.05f;
                    var ig = new GameObject("RankBadge", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(ti.transform, false);
                    Guild3D.PlaceTopLeft((RectTransform)ig.transform, iw.x0 * 124f + (iwW - side) * 0.5f, iw.y0 * 70f + (iwH - side) * 0.5f, side, side);
                    Image iim = ig.GetComponent<Image>(); iim.sprite = tierIcon; iim.preserveAspect = true; iim.raycastTarget = false; iim.color = anyRank ? Color.white : Grey;
                }
            }

            // one summary line: "n / cap members  -  R4 used/slots", from server data only (a figure the snapshot lacks is left out)
            int r4Cap = Mathf.Max(g.r4Slots, r4Used);      // QA13: the officer count never shows above its cap (an over-full snapshot widens the cap to what is used)
            string summary = g.memberCap > 0 ? StringTable.F("guildhallmanagementpresenter.members_count_cap", "{0} / {1} members", members.Count, g.memberCap) : StringTable.F("guildhallmanagementpresenter.members_count", "{0} members", members.Count);
            if (g.r4Slots > 0) summary += "   -   " + StringTable.F("guildhallmanagementpresenter.r4_slots", "R4 officers {0} / {1}", r4Used, r4Cap);
            Line(_body, "MembersSummary", summary, InX + 12f, MY + 170f, InW - 24f, 30f, 22, Ivory, true, TextAnchor.MiddleLeft, 0.6f);

            // the compact list (scrolls): one Row_Member per member - name, rank, role
            const float ListX = InX, ListY = MY + 203f, ListW = InW - 24f, ListH = 300f, RowW = InW - 24f, RowH = 96f, Pitch = 102f;
            var scrollGo = new GameObject("MemberScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_body, false);
            GuildKit.Place((RectTransform)scrollGo.transform, ListX, ListY, ListW, ListH);
            Image scrollImg = scrollGo.GetComponent<Image>();
            scrollImg.color = new Color(0f, 0f, 0f, 0f);
            scrollImg.raycastTarget = true;
            scrollGo.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var content = (RectTransform)contentGo.transform;
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.content = content; sr.viewport = (RectTransform)scrollGo.transform; sr.movementType = ScrollRect.MovementType.Clamped; sr.inertia = false;
            Guild3D.AddFlatScrollbar(_body, sr, new Rect(ListX + ListW + 4f, ListY, 20f, ListH));

            // measured fields of the row, scaled to the row as drawn
            string fp = Guild3D.FieldsPath(K);
            Rect Fld(string field) { PlateField f = PlateTextField.Load("Row_Member", field, fp); return new Rect(f.x0 * RowW, f.y0 * RowH, (f.x1 - f.x0) * RowW, (f.y1 - f.y0) * RowH); }
            Rect portraitR = new Rect(6f, 6f, 86f, 86f);      // P2626: the figure stands whole between the row edge and the name plate
            Rect rankR = new Rect(100f, 58f, 56f, 26f);
            Rect nameR = new Rect(104f, 12f, RowW - 180f, 30f);
            Rect roleR = new Rect(104f, 54f, RowW - 180f, 26f);

            Cc10GuildMemberDto selected = null;
            int shown = 0;
            foreach (Cc10GuildMemberDto m in members)
            {
                if (_rankFilter > 0 && anyRank && RankOf(m) != _rankFilter) continue;
                if (m.memberId == _selectedMemberId) selected = m;
                shown++;
            }
            if (selected == null)
            {
                foreach (Cc10GuildMemberDto m in members) { if (_rankFilter > 0 && anyRank && RankOf(m) != _rankFilter) continue; selected = m; break; }
            }
            _effSelectedId = selected != null ? selected.memberId : null;

            int rowIndex = 0;
            foreach (Cc10GuildMemberDto m in members)
            {
                if (_rankFilter > 0 && anyRank && RankOf(m) != _rankFilter) continue;
                bool sel = selected != null && m.memberId == selected.memberId;
                string id = m.memberId;
                Button row = GmButton(content, "Member_" + rowIndex, sel ? "GM_Roster_Tile_Selected" : "GM_Roster_Tile_Normal", 0f, rowIndex * Pitch, RowW, RowH, () => { _selectedMemberId = id; Render(); });
                Image ri = row.GetComponent<Image>();
                ri.color = sel ? new Color(1f, 0.92f, 0.7f, 1f) : (m.online ? Color.white : new Color(0.68f, 0.7f, 0.76f, 1f));
                Portrait(row.transform, "PortraitImage", m, portraitR.x, portraitR.y, portraitR.width, portraitR.height, 26);
                int rank = RankOf(m);
                // R4 audit 3 (Guild): the row art's ornaments crossed the name and role; a dark plate under each text group keeps the light text readable
                Backing(row.transform, "RankPlate", rankR.x - 2f, rankR.y - 2f, rankR.width + 4f, rankR.height + 4f, 0.88f);
                Backing(row.transform, "NamePlate", nameR.x - 8f, nameR.y - 4f, nameR.width + 16f, 78f, 0.55f);
                if (rank > 0) Line(row.transform, "rank_icon", "R" + rank, rankR.x, rankR.y, rankR.width, rankR.height, 22, Gold, true, TextAnchor.MiddleCenter);
                Line(row.transform, "Name", m.displayName, nameR.x, nameR.y, nameR.width, nameR.height, 24, sel ? Gold : Ivory, true, TextAnchor.MiddleCenter, 0.66f);      // centred in its plate
                string role = rank > 0 ? RankTitle(rank) : string.Empty;
                if (role.Length > 0) Line(row.transform, "Role", role, roleR.x, roleR.y, roleR.width, roleR.height, 22, Muted, false, TextAnchor.MiddleCenter, 0.66f);
                rowIndex++;
            }
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rowIndex * Pitch));
            if (rowIndex == 0) Guild3D.Label(content, "Empty", StringTable.T("sandbox.guild.empty", "No guild members to show."), 0f, 8f, 700f, 48f, 26, Ivory, false);

            // selected member: portrait, name, rank - role - presence, the office held (or the reason a control is off) and the three actions
            if (selected == null) return;
            int srank = RankOf(selected);
            Image well = GmPiece(_body, "SelectedPortraitWell", "GM_Selected_Strip", InX + 8f, MY + 511f, 84f, 88f);
            PlateField pw = new PlateField(0.06f, 0.08f, 0.23f, 0.92f);
            Portrait(well.transform, "PortraitImage", selected, pw.x0 * 84f, pw.y0 * 88f, (pw.x1 - pw.x0) * 84f, (pw.y1 - pw.y0) * 88f, 30);
            Line(_body, "SelectedName", selected.displayName, InX + 108f, MY + 509f, 620f, 30f, 28, Gold, true, TextAnchor.MiddleLeft, 0.66f);
            string presence = selected.online ? StringTable.T("guildhallmanagementpresenter.online", "Online") : StringTable.T("guildhallmanagementpresenter.offline", "Offline");
            string rankLine = srank > 0 ? "R" + srank + "  -  " + RankTitle(srank) + "  -  " + presence : RankText(srank);
            Line(_body, "SelectedRank", rankLine, InX + 108f, MY + 545f, 620f, 22f, 20, Ivory, false, TextAnchor.MiddleLeft, 0.62f);
            int heldSeat = -1;
            Cc10GuildMemberDto[] holders = SeatHolders(g, members);
            for (int s = 0; s < holders.Length; s++) if (holders[s] != null && holders[s].memberId == selected.memberId) heldSeat = s;
            string joined = selected.joinedUtcMs > 0 ? StringTable.F("guildhallmanagementpresenter.joined", "Joined {0}", DateTimeOffset.FromUnixTimeMilliseconds(selected.joinedUtcMs).UtcDateTime.ToString("yyyy-MM-dd")) : string.Empty;
            string detail = heldSeat >= 0 ? StringTable.F("guildhallmanagementpresenter.holds_office", "Holds office: {0}", SeatNames[heldSeat]) : joined;
            Line(_body, "SelectedDetail", detail, InX + 108f, MY + 573f, 620f, 22f, 20, Muted, false, TextAnchor.MiddleLeft, 0.62f);

            MemberAct[] acts = { MemberAct.Promote, MemberAct.Demote, MemberAct.Remove };
            string[] pieces = { "Button_Promote", "Button_Demote", "Button_Remove" }, names = { "Btn_Promote", "Btn_Demote", "Btn_Remove" };
            string[] labels = { StringTable.T("guildhallmanagementpresenter.promote", "PROMOTE"), StringTable.T("guildhallmanagementpresenter.demote", "DEMOTE"), StringTable.T("guildhallmanagementpresenter.remove", "REMOVE") };
            string firstReason = null;
            for (int i = 0; i < 3; i++)
            {
                MemberAct act = acts[i];
                string reason = CheckMemberAct(act, selected, members, g);
                if (reason != null && firstReason == null && i == 0) firstReason = reason;
                Cc10GuildMemberDto target = selected;
                float bx = InX + InW * 0.5f + (i - 1) * 200f - 48f;      // 96 px wide, centred in the panel's inner width
                UnityEngine.Events.UnityAction click = null;
                if (reason == null)
                {
                    if (act == MemberAct.Promote) click = () => DoPromote(target);
                    else if (act == MemberAct.Demote) click = () => DoDemote(target);
                    else click = () => OpenConfirm(StringTable.T("guildhallmanagementpresenter.remove_title", "REMOVE MEMBER"),
                        StringTable.F("guildhallmanagementpresenter.remove_body", "Remove {0} from the guild? They lose their rank and any office.", target.displayName),
                        StringTable.T("guildhallmanagementpresenter.remove", "REMOVE"), () => DoRemove(target));
                }
                string gmButton = i == 0 ? "GM_Button_Large_Green" : (i == 1 ? "GM_Button_Amber_Normal" : "GM_Button_Large_Red");
                Button b = GmButton(_body, names[i], gmButton, bx + 8f, MY + 596f, 80f, 58f, click, reason == null);
                if (reason != null) b.GetComponent<Image>().color = Grey;
                Line(_body, names[i] + "Caption", labels[i], bx - 52f, MY + 656f, 200f, 22f, 20, reason == null ? Ivory : Dim, true, TextAnchor.MiddleCenter);
            }
            // why the actions are off: a dedicated band below the action buttons, never over member details
            string whyOff = CheckMemberAct(MemberAct.Promote, selected, members, g);
            if (whyOff != null && CheckMemberAct(MemberAct.Demote, selected, members, g) != null && CheckMemberAct(MemberAct.Remove, selected, members, g) != null)
            {
                Line(_body, "ControlsReason", whyOff, InX + 24f, MY + 680f, 680f, 28f, 22, Muted, false, TextAnchor.MiddleLeft, 0.7f);
            }
        }

        // ---- OFFICES ----------------------------------------------------------------------------------------------------------

        private static readonly string[] SeatMarkKeys = { "MASTER_BUILDER", "ROYAL_SCHOLAR", "QUARTERMASTER", "FIRST_ENVOY", "GUILD_CHAMPION" };

        private void BuildOfficesPanel(Cc10GuildManagementSnapshotDto g, List<Cc10GuildMemberDto> members)
        {
            // UX65 mock: Offices panel (canvas x 940-1872, y 135-925)
            const float OX = 935f, OY = 130f, OW = 945f, OH = 795f;
            GmPiece(_body, "OfficesPanelFrame", "GM_Panel_Offices", OX, OY, OW, OH);
            bool r5 = _callerRank == 5;
            Image header = GmPiece(_body, "OfficesPanel", "GM_Plate_Cream_2", OX + 301f, OY, 330f, 89f);
            Guild3D.Field(header, K, "Header_Offices", "text", StringTable.T("guildhallmanagementpresenter.offices", "OFFICES"), 36, Guild3D.Gold, true, TextAnchor.MiddleCenter, "OfficesTitle");

            Cc10GuildMemberDto[] holders = SeatHolders(g, members);
            if (_selectedSeat < 0 || _selectedSeat >= SeatNames.Length) _selectedSeat = 0;
            string[] timers = { "7d 0h", "6d 22h", "7d 0h", "5d 3h", "7d 0h" };

            // WH-GUILD-1: five native-aspect Seat_Office_1..5 thrones (a dais with a portrait ring and a badge socket), the office name on a plate above each,
            // the holder and the term below. APPOINT / REVOKE for the selected office are on the strip under the row.
            const float SeatY = 300f, SeatW = 154f, SeatH = SeatW * 188f / 193f;
            float pitch = 170f;
            for (int i = 0; i < SeatNames.Length; i++)
            {
                int captured = i;
                bool sel = i == _selectedSeat;
                float colX = OX + 30f + i * pitch;
                string tp = "Seat_Office_" + (i + 1);
                float sx = colX + (pitch - SeatW) * 0.5f;
                Button seat = GmButton(_body, "Seat_" + i, "GM_Throne_Card", sx, SeatY, SeatW, SeatH, () => { _selectedSeat = captured; Render(); });
                Image si = seat.GetComponent<Image>();
                si.preserveAspect = true;
                if (sel) si.color = new Color(1f, 0.92f, 0.7f, 1f);
                PlateField anchorF = PlateTextField.Load(tp, "portrait", Guild3D.FieldsPath(K));
                if (holders[i] != null)
                {
                    Sprite fig = FigureFor(holders[i].memberId);
                    if (fig != null)
                    {
                        var pg = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image)); pg.transform.SetParent(seat.transform, false);
                        Image pi = pg.GetComponent<Image>(); pi.sprite = fig; pi.preserveAspect = true; pi.raycastTarget = false;
                        RectTransform fr = pi.rectTransform;
                        fr.anchorMin = new Vector2(anchorF.x0, 1f - anchorF.y1); fr.anchorMax = new Vector2(anchorF.x1, 1f - anchorF.y0);
                        fr.offsetMin = fr.offsetMax = Vector2.zero;
                    }
                }
                PlateField socket = PlateTextField.Load(tp, "badge_socket", Guild3D.FieldsPath(K));
                Image mark = Guild3D.Piece(seat.transform, "OfficeMark_" + i, "GuildMarks", "GM2_" + SeatMarkKeys[i] + "_64", socket.x0 * SeatW, socket.y0 * SeatH, (socket.x1 - socket.x0) * SeatW, (socket.y1 - socket.y0) * SeatH);
                mark.preserveAspect = true;
                // the office name: a flat plate across the column above the dais, two lines (one word each) at a size the column holds
                Image plate = Backing(_body, "SeatNamePlate_" + i, colX + 11f, SeatY - 66f, pitch - 22f, 58f, 0.82f);
                string seatName = SeatNames[i].Replace("QUARTERMASTER", "QUARTER MASTER");      // P2626: the long word splits
                int longest = 1;
                foreach (string word in seatName.Split(' ')) longest = Mathf.Max(longest, word.Length);
                Text tn = Guild3D.Label(plate.transform, "SeatName_" + i, seatName.Replace(' ', '\n'), 2f, 2f, pitch - 28f, 54f, 22, sel ? Gold : Ivory, true);
                tn.resizeTextForBestFit = true; tn.resizeTextMinSize = 16; tn.resizeTextMaxSize = 20;
                tn.fontSize = Mathf.Clamp(Mathf.FloorToInt((pitch - 10f) / (longest * 0.8f)), 16, 20);
                tn.horizontalOverflow = HorizontalWrapMode.Wrap; tn.verticalOverflow = VerticalWrapMode.Truncate;
                if (tn.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) tn.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                tn.alignment = TextAnchor.MiddleCenter; tn.lineSpacing = 0.9f;
                string holderName = holders[i] != null ? holders[i].displayName : "-";
                Line(_body, "SeatHolder_" + i, holderName, colX, SeatY + SeatH + 10f, pitch, 28f, 20, sel ? Gold : Ivory, false, TextAnchor.MiddleCenter, 0.62f);
                string timerText = holders[i] != null ? (GuildSandbox.Terms.TryGetValue(i, out string term) ? term : timers[i]) : StringTable.T("guildhallmanagementpresenter.vacant", "VACANT");
                Text tt = Line(_body, "SeatTimerText_" + i, timerText, colX, SeatY + SeatH + 44f, pitch, 26f, 18, holders[i] != null ? Gold : Dim, true, TextAnchor.MiddleCenter, 0.7f);
                _ = tt;
            }

            // the selected office: its name, who holds it and the candidate; APPOINT and REVOKE on the kit strip
            Cc10GuildMemberDto selHolder = holders[_selectedSeat];
            Cc10GuildMemberDto candidate = FindMember(members, _effSelectedId);
            string appointReason = CheckAppoint(candidate, _selectedSeat, holders);
            float stripX = OX + 40f, stripY = 598f, stripW = OW - 80f, stripH = 96f;
            Image strip = GmPiece(_body, "HolderStrip", "GM_Selected_Strip", stripX, stripY, stripW, stripH);
            PlateField sf = PlateTextField.Load("Strip_Appoint", "name", Guild3D.FieldsPath(K));
            Backing(strip.transform, "SelectedOfficePlate", 0.035f * stripW, 0.22f * stripH, 0.335f * stripW, 0.56f * stripH, 0.88f);      // R4: the office name sits on its own plate, left of the two baked pills (it used to run over them)
            Line(strip.transform, "SelectedOffice", SeatNames[_selectedSeat], 0.045f * stripW, 0.24f * stripH, 0.315f * stripW, 0.52f * stripH, 24, Gold, true, TextAnchor.MiddleCenter);
            // the baked green and red pills of the strip are the two buttons: their hit areas sit exactly on them
            Rect green = new Rect(stripX + 0.39f * stripW, stripY + 0.30f * stripH, 0.26f * stripW, 0.48f * stripH);
            Rect red = new Rect(stripX + 0.68f * stripW, stripY + 0.30f * stripH, 0.27f * stripW, 0.48f * stripH);
            bool canAppoint = appointReason == null;
            bool canRevoke = SandboxMode && selHolder != null && _callerRank >= 4;
            int seatNow = _selectedSeat;
            Cc10GuildMemberDto cand = candidate, holderNow = selHolder;
            Button appoint = GmButton(_body, "Btn_Appoint", "GM_Button_Appoint_" + (canAppoint ? "Normal" : "Disabled"), green.x, green.y, green.width, green.height, () => DoAppoint(cand, seatNow), canAppoint);
            Button revoke = GmButton(_body, "Btn_Revoke", "GM_Button_Revoke_" + (canRevoke ? "Normal" : "Disabled"), red.x, red.y, red.width, red.height, () => DoRevoke(seatNow, holderNow), canRevoke);
            Guild3D.Label(appoint.transform, "Text", StringTable.T("guildhallmanagementpresenter.appoint", "APPOINT"), 0f, 0f, green.width, green.height, 20, Guild3D.Ivory, true);
            Guild3D.Label(revoke.transform, "Text", StringTable.T("guildhallmanagementpresenter.revoke", "REVOKE"), 0f, 0f, red.width, red.height, 20, Guild3D.Ivory, true);      // P2652: the two baked pills carry their labels

            string holderLine = StringTable.F("guildhallmanagementpresenter.holder", "Holder: {0}", selHolder != null ? selHolder.displayName : StringTable.T("guildhallmanagementpresenter.vacant_word", "Vacant"));
            string candLine = candidate != null ? StringTable.F("guildhallmanagementpresenter.candidate", "Candidate: {0}", candidate.displayName) : string.Empty;
            string info = candLine.Length > 0 ? holderLine + "      " + candLine : holderLine;
            Line(_body, "SelectedHolder", info, OX + 70f, stripY + stripH + 6f, OW - 140f, 26f, 20, Ivory, false, TextAnchor.MiddleLeft, 0.62f);
            string stateLine = appointReason != null ? appointReason : StringTable.T("guildhallmanagementpresenter.ready_to_appoint", "Ready to appoint for 7 days. A current holder is replaced.");
            Line(_body, "SelectedReason", stateLine, OX + 70f, stripY + stripH + 32f, OW - 140f, 26f, 20, appointReason != null ? new Color(0.78f, 0.72f, 0.60f, 1f) : Gold, false, TextAnchor.MiddleLeft, 0.62f);

            // R5 command: the three leader actions on kit plates, each with its caption under it in its own third of the panel; other ranks see who may appoint
            // everything below stays inside the panel's window (x OX+70 ... OX+OW-70, above y 830): no stray heading, each caption beside its own plate
            const float cy = 752f;
            float innerX = OX + 70f, innerW = OW - 140f;
            if (r5)
            {
                string[] cn = { "Btn_TransferLeadership", "Btn_EditGuild", "Btn_Disband" };
                string[] cp = { "Plate_Command_Transfer", "Plate_Command_Settings", "Plate_Command_Disband" };
                string[] cl = { StringTable.T("guildhallmanagementpresenter.transfer_leadership", "TRANSFER LEADERSHIP"), StringTable.T("guildhallmanagementpresenter.edit_guild", "EDIT GUILD"), StringTable.T("guildhallmanagementpresenter.disband", "DISBAND") };
                float third = innerW / 3f;
                for (int i = 0; i < 3; i++)
                {
                    int idx = i;
                    float cx = innerX + i * third;
                    Button b = Guild3D.PieceButton(_body, cn[i], K, cp[i], cx, cy, 76f, 68f, () => OnCommand(idx, candidate, g));
                    Text cap = Guild3D.Label(_body, cn[i] + "Caption", cl[i], cx + 84f, cy, third - 96f, 68f, 20, i == 2 ? new Color(0.95f, 0.62f, 0.55f, 1f) : Ivory, true, TextAnchor.MiddleLeft);
                    cap.resizeTextMinSize = 18;
                    _ = b;
                }
            }
            else
            {
                Text who = Guild3D.Label(_body, "WhoCanAppoint", StringTable.T("guildhallmanagementpresenter.who_can_appoint", "R4 appoints R1-R3. R5 appoints R1-R4. No self-appointment. One office per member."), innerX, cy, innerW, 36f, 20, Muted, false, TextAnchor.MiddleLeft);
                who.resizeTextMinSize = 18;
                Text lead = Guild3D.Label(_body, "LeaderOnly", StringTable.T("guildhallmanagementpresenter.leader_only", "Transfer Leadership, Edit Guild and Disband are for the guild leader (R5)."), innerX, cy + 40f, innerW, 36f, 20, Dim, false, TextAnchor.MiddleLeft);
                lead.resizeTextMinSize = 18;
            }
        }

        /// <summary>A transparent hit button over a baked pill of the Strip_Appoint plate with its label; greyed and inert when off.</summary>
        private Button PillButton(string name, Rect px, string label, bool enabled, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
            go.transform.SetParent(_body, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, px.x, px.y, px.width, px.height);
            Image img = go.GetComponent<Image>();
            img.color = enabled ? Color.clear : new Color(0.12f, 0.13f, 0.17f, 0.62f);      // a dull veil over the pill when it is off
            img.raycastTarget = true;
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img; b.transition = Selectable.Transition.None; b.interactable = enabled;
            if (enabled && onClick != null) b.onClick.AddListener(onClick);
            Line(go.transform, "Text", label, 6f, 2f, px.width - 12f, px.height - 4f, 24, enabled ? Ivory : Dim, true, TextAnchor.MiddleCenter);
            return b;
        }

        private void OnCommand(int index, Cc10GuildMemberDto candidate, Cc10GuildManagementSnapshotDto g)
        {
            if (!SandboxMode) { SetNotice(StringTable.T("guildhallmanagementpresenter.command_unavailable", "Leader commands are not available yet.")); return; }
            if (index == 0)
            {
                if (candidate == null) { SetNotice(StringTable.T("guildhallmanagementpresenter.select_a_member", "Select a member first.")); return; }
                if (candidate.memberId == _callerId) { SetNotice(StringTable.T("guildhallmanagementpresenter.choose_other", "Choose another member to lead.")); return; }
                Cc10GuildMemberDto target = candidate;
                OpenConfirm(StringTable.T("guildhallmanagementpresenter.transfer_title", "TRANSFER LEADERSHIP"),
                    StringTable.F("guildhallmanagementpresenter.transfer_body", "Make {0} the guild leader? You become R4 and lose the leader commands.", target.displayName),
                    StringTable.T("guildhallmanagementpresenter.transfer", "TRANSFER"), () => DoTransfer(target));
            }
            else if (index == 1)
            {
                OpenEditGuild(GuildSandbox.DisplayName(string.IsNullOrEmpty(_client.GuildId) ? "Guild" : _client.GuildId));
            }
            else
            {
                OpenConfirm(StringTable.T("guildhallmanagementpresenter.disband_title", "DISBAND GUILD"),
                    StringTable.T("guildhallmanagementpresenter.disband_body", "Disband the guild? Every member is released and every office is closed. This cannot be undone here."),
                    StringTable.T("guildhallmanagementpresenter.disband", "DISBAND"), () => { GuildSandbox.Disbanded = true; _notice = StringTable.T("guildhallmanagementpresenter.disbanded_notice", "Guild disbanded (sandbox only). Nothing was changed on a server."); Render(); });
            }
        }

        public void TeardownUI()
        {
            if (_client != null) _client.Changed -= Render;
            CloseDialog();
            if (_root == null) return;
            GameObject go = _root.gameObject;
            if (Application.isPlaying) { go.SetActive(false); Destroy(go); }
            else DestroyImmediate(go);
            _root = null;
            _body = null;
            _status = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
