using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Data;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Guild create / join / manage, drawn on the guild frame (GuildMembersOffices backdrop, GuildMembers3DV1 panels and rows, Friends3DV1 field and plates), through <see cref="IGuildGateway"/>. A Create panel (name field, emblem
    /// picker, CREATE plate), a Join panel (search field, guild rows with name, leader, members n/50 and a JOIN plate), and a My Guild panel (member rows with rank, PROMOTE / DEMOTE / KICK per the rank rules, LEAVE through ConfirmModal,
    /// DONATE). Every list and every write goes through the gateway (the review build's fake mirrors GuildAuthority, with its own members); a failed call shows one neutral line and changes nothing. The member rows are paged three at a time.</summary>
    public sealed class GuildSocialActionsPresenter : MonoBehaviour
    {
        public GameObject CanvasObjectForTests => _canvas;
        private GameObject _canvas;
        private int _emblem = 2;
        private const string GM = "GuildMembers3DV1", FR = "Friends3DV1", GmFields = "UI/plate_text_fields_guildmembers3dv1", FrFields = "UI/plate_text_fields_friends3dv1";
        private static readonly Color Gold = new Color(0.95f, 0.84f, 0.55f), Ivory = new Color(0.93f, 0.90f, 0.80f), Muted = new Color(0.72f, 0.70f, 0.64f);
        private static readonly string[] Figs = { "elven_high_lord", "castle_lady", "conquistador" };
        private static readonly string[] Emblems = { "GM2_FIRST_ENVOY", "GM2_GUILD_CHAMPION", "GM2_MASTER_BUILDER", "GM2_QUARTERMASTER", "GM2_ROYAL_SCHOLAR" };
        private const int RowsPerPage = 3;

        private GuildClient _client;
        private PlayerProfile _profile;
        private Action _onBack;
        private GuildView _view;
        private List<GuildRowView> _guilds = new List<GuildRowView>();
        private string _search = string.Empty, _name = string.Empty, _status = string.Empty;
        private int _selected = -1, _page;
        private IDonationReceiptStore _receipts;
        private IGrantGateway _grants;
        private bool _offline;
        public bool OfflineForTests => _offline;

        public GuildView ViewForTests => _view;
        public string StatusForTests => _status;
        public static string NoGuildCopy => StringTable.T("guildsocialactionspresenter.you_are_not_in_a_guild_yet", "You are not in a guild yet. Create one or join one.");
        public static string NoGuildsCopy => StringTable.T("guildsocialactionspresenter.no_guilds_to_show", "No guilds to show.");

        public void Initialize(Action onBack = null, IGuildGateway gateway = null, PlayerProfile profile = null, IDonationReceiptStore receipts = null, IGrantGateway grants = null)
        {
            _onBack = onBack;
            IGuildGateway gw = gateway ?? GuildServices.Gateway();
            _client = new GuildClient(gw);
            _grants = grants ?? GrantServices.ForGuild(gw);
            _profile = profile ?? SaveManager.SaveData;
            _receipts = receipts ?? new AppliedGrantStore();
            _ = RecoverThenRefresh();
        }

        /// <summary>Opening the screen lists the receipts the server still holds unacknowledged (a crash after a donation or a purchase), applies each once and acknowledges it; then the screen draws.</summary>
        private async Task RecoverThenRefresh()
        {
            try { await GrantServices.RecoverAsync(_grants, _profile, _receipts); } catch (Exception) { }
            if (this == null) return;
            await Refresh(null);
        }

        /// <summary>Reads the guild and the guild list through the gateway and draws the screen. The status line carries the outcome of the last action.</summary>
        private async Task Refresh(string status)
        {
            GuildView view = null; List<GuildRowView> guilds = null;
            try { view = await _client.GetMyGuildAsync(); guilds = await _client.ListGuildsAsync(_search); } catch (Exception) { }
            if (this == null) return;
            _offline = _client.LastReadStatus == GuildReadStatus.Offline;      // a null guild then means "could not read", not "no guild"
            _view = view; _guilds = guilds ?? new List<GuildRowView>(); _status = status ?? string.Empty;
            if (_view != null) _selected = Mathf.Clamp(_selected, -1, _view.Members.Count - 1); else _selected = -1;
            _page = Mathf.Clamp(_page, 0, _view != null ? Mathf.Max(0, (_view.Members.Count - 1) / RowsPerPage) : 0);
            Build();
        }

        /// <summary>MT-30: one view at a time. Hall (landing) and Members when the player has a guild; Start (create or join) when they have none.</summary>
        public enum GuildScreen { Hall, Members, Start }
        private GuildScreen _screen = GuildScreen.Hall;
        public GuildScreen ScreenForTests => _screen;
        private const string LD = "GuildLanding3DV1", LdFields = "UI/plate_text_fields_guildlanding3dv1";

        private void Build()
        {
            if (_canvas != null) { _canvas.SetActive(false); if (Application.isPlaying) Destroy(_canvas); else DestroyImmediate(_canvas); _canvas = null; }
            if (!InGuild) _screen = GuildScreen.Start; else if (_screen == GuildScreen.Start) _screen = GuildScreen.Hall;
            if (_offline) _screen = GuildScreen.Start;
            Canvas c = UISharedFoundation.CreateScreenCanvas("GuildSocialActionsCanvas", new Vector2(1920, 1080)); _canvas = c.gameObject;
            Transform r = _canvas.transform;
            var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(r, false);
            UISharedFoundation.StretchFull((RectTransform)bg.transform);
            Image bi = bg.GetComponent<Image>(); bi.sprite = Resources.Load<Sprite>(GuildHallManagementPresenter.KitFolder + GuildHallManagementPresenter.BackdropSpriteName); bi.color = new Color(0.55f, 0.55f, 0.6f, 1f);

            if (_offline) BuildOffline(r);
            else if (_screen == GuildScreen.Hall) BuildHall(r);
            else if (_screen == GuildScreen.Members) BuildMembers(r);
            else BuildStart(r);

            if (!string.IsNullOrEmpty(_status)) Guild3D.Label(r, "Status", _status, 460f, 1000f, 1000f, 40f, 24, _status == RealmCopy.Neutral || _status == RealmCopy.Conflict ? new Color(1f, 0.6f, 0.55f) : Ivory, false);
            float bw = 200f, bh = bw * 227f / 472f;
            Button back = Guild3D.PieceButton(r, "Btn_Back", FR, "Button_Add_Normal", 24f, 24f, bw, bh, () => { if (_screen == GuildScreen.Members) { _screen = GuildScreen.Hall; _selected = -1; _ = Refresh(string.Empty); } else _onBack?.Invoke(); });
            PlateField bl = PlateTextField.Load("Button_Add_Normal", "label", FrFields);
            Guild3D.Label(back.transform, "Text", StringTable.T("guildsocialactionspresenter.back", "BACK"), bl.x0 * bw, bl.y0 * bh, (bl.x1 - bl.x0) * bw, (bl.y1 - bl.y0) * bh, 22, Color.white, true);
        }

        private const float RowAspect = 177f / 1073f;
        private bool InGuild => _view != null;

        /// <summary>A transparent input over a kit field plate, bound to the plate's value text.</summary>
        private static InputField InputOver(Image plate, Text hint, string initial, int limit, Action<string> changed)
        {
            Text value = Guild3D.Field(plate, FR, "Search_Field", "text", string.Empty, 22, Ivory, false, TextAnchor.MiddleLeft, "Value");
            InputField input = plate.gameObject.AddComponent<InputField>();
            plate.raycastTarget = true;
            input.targetGraphic = plate; input.textComponent = value; input.placeholder = hint; input.characterLimit = limit; input.text = initial;
            hint.enabled = string.IsNullOrEmpty(initial);
            input.onEndEdit.AddListener(v => changed?.Invoke(v));
            return input;
        }

        private static Text Fit(Text t, int max) { t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = max; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t; }

        // ---- HALL: the landing. Guild name, crest, size and Contribution, then three action tiles.
        private void BuildHall(Transform r)
        {
            const float SX = 270f, SY = 130f, SW = 1380f, SH = SW * 234f / 1584f;
            Image strip = Guild3D.Piece(r, "HallStrip", LD, "Header_Strip", SX, SY, SW, SH);
            PlateField nm = PlateTextField.Load("Header_Strip", "guild_name", LdFields), sb = PlateTextField.Load("Header_Strip", "subtitle", LdFields), c1 = PlateTextField.Load("Header_Strip", "counter_1", LdFields), c2 = PlateTextField.Load("Header_Strip", "counter_2", LdFields);
            Fit(Guild3D.FieldIn(strip.transform, nm, "GuildName", _view.Name.ToUpperInvariant(), 40, Gold, true, TextAnchor.MiddleLeft), 40);
            Guild3D.FieldIn(strip.transform, sb, "Rank", StringTable.F("guildsocialactionspresenter.your_rank", "Your rank {0}", RankLabel(_view.MyRank)), 22, Ivory, false, TextAnchor.MiddleLeft);
            Guild3D.FieldIn(strip.transform, c1, "Members", _view.Members.Count + " / " + _view.MemberCap, 28, Ivory, true, TextAnchor.MiddleCenter);
            Guild3D.FieldIn(strip.transform, c2, "Contribution", _view.Contribution.ToString("N0"), 28, Ivory, true, TextAnchor.MiddleCenter);
            Guild3D.Label(strip.transform, "MembersCap", StringTable.T("guildsocialactionspresenter.members_word", "MEMBERS"), c1.x0 * SW, (c1.y1 + 0.02f) * SH, (c1.x1 - c1.x0) * SW, 0.2f * SH, 16, Muted, false);
            Guild3D.Label(strip.transform, "ContributionCap", StringTable.T("guildsocialactionspresenter.contribution_word", "CONTRIBUTION"), c2.x0 * SW - 20f, (c2.y1 + 0.02f) * SH, (c2.x1 - c2.x0) * SW + 40f, 0.2f * SH, 16, Muted, false);
            var crest = new GameObject("Crest", typeof(RectTransform), typeof(Image)); crest.transform.SetParent(strip.transform, false);
            var cr = (RectTransform)crest.transform; cr.anchorMin = new Vector2(0.025f, 0.12f); cr.anchorMax = new Vector2(0.125f, 0.88f); cr.offsetMin = cr.offsetMax = Vector2.zero;
            Image ci = crest.GetComponent<Image>(); ci.sprite = Resources.Load<Sprite>("UI/GuildMarks/" + Emblems[EmblemOf(_view.GuildId)] + "_128"); ci.preserveAspect = true; ci.raycastTarget = false;

            const float TW = 420f, TY = 420f, Gap = 60f, TX = 270f;
            HallTile(r, "Btn_Members", "Tile_Members", TX, TY, TW, Figs[0], StringTable.T("guildsocialactionspresenter.members_tile", "MEMBERS"), _view.Members.Count + " / " + _view.MemberCap, () => { _screen = GuildScreen.Members; _selected = -1; _ = Refresh(string.Empty); });
            HallTile(r, "Btn_Donate", "Tile_Donations", TX + TW + Gap, TY, TW, "UI/GuildMarks/" + Emblems[3] + "_128", StringTable.T("guildsocialactionspresenter.donations_tile", "DONATIONS"), StringTable.F("guildsocialactionspresenter.three_a_day", "{0} of 3 given today", Bits(_view.DonatedTodayMask)), OpenDonate);
            HallTile(r, "Btn_Store", "Tile_GuildStore", TX + 2 * (TW + Gap), TY, TW, "UI/GuildMarks/" + Emblems[1] + "_128", StringTable.T("guildsocialactionspresenter.store_tile", "GUILD STORE"), StringTable.T("guildsocialactionspresenter.store_sub", "Spend Contribution"), OpenStore);
            Plate(r, "Btn_Leave", StringTable.T("guildsocialactionspresenter.leave_tile", "LEAVE GUILD"), TX, TY + TW * 275f / 419f + 40f, 300f, GuildRank(_view.MyRank) < 5, OpenLeave);
        }

        private static int Bits(int mask) { int n = 0; for (int i = 0; i < 3; i++) if ((mask & (1 << i)) != 0) n++; return n; }
        private static int EmblemOf(string id) { int h = 0; foreach (char c in id ?? string.Empty) h = unchecked(h * 31 + c); return (h & 0x7FFFFFFF) % Emblems.Length; }

        private static void HallTile(Transform r, string name, string piece, float x, float y, float w, string iconPath, string title, string sub, Action onClick, bool enabled = true)
        {
            float h = w * 275f / 419f;
            Button b = Guild3D.PieceButton(r, name, LD, piece, x, y, w, h, () => onClick?.Invoke(), enabled);
            if (!enabled) b.GetComponent<Image>().color = new Color(0.5f, 0.5f, 0.52f, 1f);
            PlateField pw = PlateTextField.Load(piece, "portrait_window", LdFields);
            Sprite ico = Resources.Load<Sprite>(iconPath.StartsWith("UI/") ? iconPath : "UI/Standees/Figures3D/" + iconPath);
            if (ico != null) Icon(b.transform, ico, new PlateField(pw.x0 + (pw.x1 - pw.x0) * 0.12f, pw.y0 + (pw.y1 - pw.y0) * 0.08f, pw.x1 - (pw.x1 - pw.x0) * 0.12f, pw.y1 - (pw.y1 - pw.y0) * 0.08f));
            PlateField nf = PlateTextField.Load(piece, "name", LdFields), sf = PlateTextField.Load(piece, "subline", LdFields);
            Fit(Guild3D.Label(b.transform, "Name", title, nf.x0 * w, nf.y0 * h, (nf.x1 - nf.x0) * w, (nf.y1 - nf.y0) * h, 26, enabled ? Gold : Muted, true), 26);
            Fit(Guild3D.Label(b.transform, "Sub", sub, sf.x0 * w, sf.y0 * h, (sf.x1 - sf.x0) * w, (sf.y1 - sf.y0) * h, 18, Ivory, false), 18);
        }

        // ---- OFFLINE: the server cannot be read. One neutral state with TRY AGAIN; nothing else is drawn, so no guild is invented.
        private void BuildOffline(Transform r)
        {
            Image hdr = Guild3D.Piece(r, "Header", GM, "Header_Members", 700f, 40f, 520f, 0f);
            Guild3D.Field(hdr, GM, "Header_Members", "text", StringTable.T("guildsocialactionspresenter.guild", "GUILD"), 36, Gold, true);
            var host = new GameObject("OfflineState", typeof(RectTransform)); host.transform.SetParent(r, false);
            Guild3D.PlaceTopLeft((RectTransform)host.transform, 260f, 260f, 1400f, 600f);
            OfflineRetryState.Build((RectTransform)host.transform, () => { _ = Refresh(string.Empty); });
        }

        // ---- START: no guild. Create on the left, join on the right, nothing else on screen.
        private void BuildStart(Transform r)
        {
            Image hdr = Guild3D.Piece(r, "Header", GM, "Header_Members", 700f, 40f, 520f, 0f);
            Guild3D.Field(hdr, GM, "Header_Members", "text", StringTable.T("guildsocialactionspresenter.guild", "GUILD"), 36, Gold, true);
            Guild3D.Label(r, "NoGuild", NoGuildCopy, 460f, 175f, 1000f, 40f, 24, Muted, false);
            BuildCreate(r); BuildJoin(r);
        }

        private void BuildCreate(Transform r)
        {
            const float X = 100f, Y = 250f, W = 640f, H = W * 527f / 741f;
            Guild3D.Piece(r, "CreatePanel", GM, "Panel_Offices_Clean", X, Y, W, H);
            Rect Win(string f) { PlateField p = PlateTextField.Load("Panel_Offices_Clean", f, GmFields); return new Rect(X + p.x0 * W, Y + p.y0 * H, (p.x1 - p.x0) * W, (p.y1 - p.y0) * H); }
            Rect tw = Win("title_window"), bw = Win("body_window");
            Guild3D.Label(r, "CreateTitle", StringTable.T("guildsocialactionspresenter.create_guild", "CREATE GUILD"), tw.x, tw.y, tw.width, tw.height, 26, Gold, true);
            Guild3D.Label(r, "NameLabel", StringTable.T("guildsocialactionspresenter.guild_name", "Guild name"), bw.x + 8f, bw.y + 2f, bw.width - 16f, 26f, 20, Muted, false, TextAnchor.MiddleLeft);
            float fw = bw.width - 16f, fh = fw * 166f / 660f;
            Image field = Guild3D.Piece(r, "NameField", FR, "Search_Field", bw.x + 8f, bw.y + 28f, fw, fh);
            Text value = Guild3D.Field(field, FR, "Search_Field", "text", StringTable.T("guildsocialactionspresenter.guild_name", "Guild name"), 22, Muted, false, TextAnchor.MiddleLeft, "Placeholder");
            InputOver(field, value, _name, 20, v => _name = v.Trim());
            float ey = bw.y + 28f + fh + 6f;
            Guild3D.Label(r, "EmblemLabel", StringTable.T("guildsocialactionspresenter.emblem", "Emblem"), bw.x + 8f, ey, 200f, 26f, 20, Muted, false, TextAnchor.MiddleLeft);
            float cell = Mathf.Min(64f, (bw.width - 16f) / Emblems.Length - 6f);
            for (int i = 0; i < Emblems.Length; i++)
            {
                int idx = i; float ex = bw.x + 8f + i * (cell + 6f);
                Button b = Guild3D.PieceButton(r, "Emblem_" + i, GM, "Tile_Portrait_" + (i == _emblem ? "Selected" : "Normal"), ex, ey + 28f, cell, cell, () => { _emblem = idx; _ = Refresh(_status); });
                var g = new GameObject("Mark", typeof(RectTransform), typeof(Image)); g.transform.SetParent(b.transform, false);
                var gr = (RectTransform)g.transform; gr.anchorMin = new Vector2(0.14f, 0.14f); gr.anchorMax = new Vector2(0.86f, 0.86f); gr.offsetMin = gr.offsetMax = Vector2.zero;
                Image gi = g.GetComponent<Image>(); gi.sprite = Resources.Load<Sprite>("UI/GuildMarks/" + Emblems[i] + "_128"); gi.preserveAspect = true; gi.raycastTarget = false;
            }
            float pw = 220f;
            Plate(r, "Btn_Create", StringTable.T("guildsocialactionspresenter.create", "CREATE"), X + (W - pw) * 0.5f, Y + H + 24f, pw, true, CreateGuild);
        }

        private async void CreateGuild()
        {
            if (InGuild) return;
            if (string.IsNullOrEmpty(_name)) { _ = Refresh(StringTable.T("guildsocialactionspresenter.enter_a_guild_name", "Enter a guild name.")); return; }
            bool linked = MyriadOfDragons.Metagame.ReviewBuild.IsOn || AccountLinkPrompt.IsAlreadyLinked();
            RealmResult res = await _client.CreateAsync(_name, linked);
            if (this == null) return;
            if (res.Ok) { _name = string.Empty; _screen = GuildScreen.Hall; }
            await Refresh(res.Ok ? string.Empty : RealmCopy.For(res.Code));
        }

        private void BuildJoin(Transform r)
        {
            const float X = 820f, W = 560f, H = W * RowAspect;
            Image jh = Guild3D.Piece(r, "JoinHeader", GM, "Header_Members", X, 250f, 300f, 300f * 203f / 755f);
            Guild3D.Field(jh, GM, "Header_Members", "text", StringTable.T("guildsocialactionspresenter.join_a_guild", "JOIN A GUILD"), 22, Gold, true);
            float sw = 400f; Image field = Guild3D.Piece(r, "SearchField", FR, "Search_Field", 1260f, 244f, sw, sw * 166f / 660f);
            Text hint = Guild3D.Field(field, FR, "Search_Field", "text", StringTable.T("guildsocialactionspresenter.search_guilds", "Search guilds"), 22, Muted, false, TextAnchor.MiddleLeft, "Placeholder");
            InputOver(field, hint, _search, 20, v => { _search = v.Trim(); _ = Refresh(null); });
            if (_guilds.Count == 0) Guild3D.Label(r, "NoGuilds", NoGuildsCopy, X, 360f, 900f, 40f, 22, Muted, false);
            for (int i = 0; i < Mathf.Min(4, _guilds.Count); i++)
            {
                GuildRowView g = _guilds[i];
                float y = 340f + i * (H + 14f);
                Image row = Guild3D.Piece(r, "GuildRow_" + i, GM, "Row_Member", X, y, W, H);
                Icon(row.transform, "UI/GuildMarks/" + Emblems[i % Emblems.Length] + "_64", PlateTextField.Load("Row_Member", "portrait", GmFields));
                Cell(row, "name", g.Name, W, H, 22, Gold, true);
                Cell(row, "detail", g.Members + " / " + g.Cap, W, H, 20, Ivory, false);
                Fit(Guild3D.Label(r, "Leader_" + i, StringTable.F("guildsocialactionspresenter.leader", "Leader {0}", g.Leader), X + W + 12f, y + H * 0.2f, 190f, H * 0.6f, 20, Ivory, false, TextAnchor.MiddleLeft), 20);
                string guildId = g.GuildId;
                Plate(r, "Btn_Join_" + i, StringTable.T("guildsocialactionspresenter.join", "JOIN"), X + W + 214f, y + (H - 170f * 227f / 472f) * 0.5f, 170f, true, () => JoinGuild(guildId));
            }
        }

        private async void JoinGuild(string guildId)
        {
            if (InGuild) return;
            RealmResult res = await _client.JoinAsync(guildId);
            if (this == null) return;
            if (res.Ok) _screen = GuildScreen.Hall;
            await Refresh(res.Ok ? string.Empty : RealmCopy.For(res.Code));
        }

        // ---- MEMBERS: the list; the role sheet opens at the side only when a member is selected.
        private void BuildMembers(Transform r)
        {
            Image hdr = Guild3D.Piece(r, "Header", GM, "Header_Members", 400f, 40f, 520f, 0f);
            Fit(Guild3D.Field(hdr, GM, "Header_Members", "text", _view.Name.ToUpperInvariant(), 30, Gold, true), 30);
            int myRank = GuildRank(_view.MyRank);
            bool sheet = _selected >= 0 && _selected < _view.Members.Count;
            const float X = 120f, W = 880f, H = W * RowAspect;
            int first = _page * RowsPerPage;
            for (int i = 0; i < RowsPerPage && first + i < _view.Members.Count; i++)
            {
                int memberIndex = first + i;
                GuildMemberView m = _view.Members[memberIndex];
                float y = 220f + i * (H + 20f);
                Image row = Guild3D.Piece(r, "MemberRow_" + i, GM, "Row_Member", X, y, W, H, true);
                Button rowButton = row.gameObject.AddComponent<Button>(); rowButton.targetGraphic = row; rowButton.onClick.AddListener(() => { _selected = memberIndex; _ = Refresh(string.Empty); });
                Sprite fig = Resources.Load<Sprite>("UI/Standees/Figures3D/" + Figs[memberIndex % Figs.Length]);
                PlateField pf = PlateTextField.Load("Row_Member", "portrait", GmFields);
                string wellPiece = memberIndex == _selected ? "Well_Portrait_Active" : "Well_Portrait_Idle";
                float wx = pf.x0 * W, wy = pf.y0 * H, ww = (pf.x1 - pf.x0) * W, wh = (pf.y1 - pf.y0) * H;
                Guild3D.Piece(row.transform, "Well", GM, wellPiece, wx - ww * 0.06f, wy - wh * 0.06f, ww * 1.12f, wh * 1.12f);
                if (fig != null) Icon(row.transform, fig, new PlateField(pf.x0 + (pf.x1 - pf.x0) * 0.1f, pf.y0 + (pf.y1 - pf.y0) * 0.1f, pf.x1 - (pf.x1 - pf.x0) * 0.1f, pf.y1 - (pf.y1 - pf.y0) * 0.1f));
                Cell(row, "name", m.Name, W, H, 24, Gold, true);
                Cell(row, "detail", RankLabel(m.Rank), W, H, 20, Ivory, false);
            }
            int pages = Mathf.Max(1, (_view.Members.Count + RowsPerPage - 1) / RowsPerPage);
            if (pages > 1)
            {
                Plate(r, "Btn_PagePrev", "<", 120f, 900f, 100f, _page > 0, () => { _page--; _selected = -1; _ = Refresh(string.Empty); });
                Plate(r, "Btn_PageNext", ">", 240f, 900f, 100f, _page < pages - 1, () => { _page++; _selected = -1; _ = Refresh(string.Empty); });
            }
            if (!sheet) return;

            GuildMemberView sel = _view.Members[_selected];
            bool isMe = sel.AccountId == _view.MyAccountId;
            const float RX = 1100f, RY = 260f, RW = 640f, RH = RW * 527f / 741f;
            Guild3D.Piece(r, "RolePanel", GM, "Panel_Offices_Clean", RX, RY, RW, RH);
            Rect Win(string f) { PlateField p = PlateTextField.Load("Panel_Offices_Clean", f, GmFields); return new Rect(RX + p.x0 * RW, RY + p.y0 * RH, (p.x1 - p.x0) * RW, (p.y1 - p.y0) * RH); }
            Rect tw = Win("title_window"), bw = Win("body_window");
            Guild3D.Label(r, "RoleTitle", sel.Name.ToUpperInvariant(), tw.x, tw.y, tw.width, tw.height, 24, Gold, true);
            Guild3D.Label(r, "RoleNote", RankLabel(sel.Rank), bw.x + 8f, bw.y + 6f, bw.width - 16f, 30f, 20, Ivory, false);
            int selRank = GuildRank(sel.Rank);
            bool canPromote = !isMe && CanSetRole(myRank, selRank, selRank + 1), canDemote = !isMe && CanSetRole(myRank, selRank, selRank - 1) && selRank > 1, canKick = !isMe && myRank >= 4 && selRank < 5 && myRank > selRank;
            string[] pieces = { "Button_Promote", "Button_Demote", "Button_Remove" }, labels = { StringTable.T("guildsocialactionspresenter.promote", "PROMOTE"), StringTable.T("guildsocialactionspresenter.demote", "DEMOTE"), StringTable.T("guildsocialactionspresenter.kick", "KICK") };
            bool[] allowed = { canPromote, canDemote, canKick };
            float bwid = 130f, bh = bwid * 124f / 173f, gap = (bw.width - 3 * bwid) / 4f;
            for (int i = 0; i < 3; i++)
            {
                int idx = i; float bx = bw.x + gap + i * (bwid + gap), by = bw.y + 56f;
                Button b = Guild3D.PieceButton(r, "Btn_" + labels[i], GM, pieces[i], bx, by, bwid, bh, () => RoleAction(idx, sel), allowed[i]);
                if (!allowed[i]) b.GetComponent<Image>().color = new Color(0.5f, 0.5f, 0.52f, 1f);
                Guild3D.Label(r, "Cap_" + labels[i], labels[i], bx - 10f, by + bh + 2f, bwid + 20f, 28f, 18, Ivory, true);
            }
        }

        private static int GuildRank(string rank) => string.IsNullOrEmpty(rank) || rank.Length < 2 || !int.TryParse(rank.Substring(1), out int n) ? 1 : n;
        private static string RankLabel(string rank) => rank + " " + (rank == "R5" ? StringTable.T("guildsocialactionspresenter.r5_leader_word", "Leader") : rank == "R4" ? StringTable.T("guildsocialactionspresenter.r4_officer_word", "Officer") : StringTable.T("guildsocialactionspresenter.member_word", "Member"));

        /// <summary>The office rules the server enforces (GuildAuthority): R5 sets R1 to R4 for anyone but themselves; an R4 sets up to R3 for anyone below R5. R5 itself only moves by a transfer.</summary>
        public static bool CanSetRole(int actorRank, int targetRank, int newRank)
            => newRank >= 1 && newRank <= 4 && targetRank < 5 && (actorRank == 5 || (actorRank == 4 && newRank <= 3));

        private async void RoleAction(int which, GuildMemberView sel)
        {
            if (_view == null) return;
            int selRank = GuildRank(sel.Rank);
            if (which == 2)
            {
                ConfirmModal.Show(_canvas.transform, StringTable.F("guildsocialactionspresenter.kick_member", "Kick {0}?", sel.Name), StringTable.T("guildsocialactionspresenter.they_lose_their_place_in_the_guild", "They lose their place in the guild."), StringTable.T("guildsocialactionspresenter.kick", "KICK"), StringTable.T("guildsocialactionspresenter.cancel", "CANCEL"), async () =>
                {
                    RealmResult k = await _client.KickAsync(_view.GuildId, sel.AccountId);
                    if (this != null) await Refresh(k.Ok ? string.Empty : RealmCopy.For(k.Code));
                }, null, true);
                return;
            }
            RealmResult res = await _client.SetRoleAsync(_view.GuildId, sel.AccountId, "R" + (which == 0 ? selRank + 1 : selRank - 1));
            if (this != null) await Refresh(res.Ok ? string.Empty : RealmCopy.For(res.Code));
        }

        private void OpenLeave()
        {
            if (_view == null) return;
            ConfirmModal.Show(_canvas.transform, StringTable.T("guildsocialactionspresenter.leave_guild", "Leave guild?"), StringTable.T("guildsocialactionspresenter.you_will_lose_access_to_guild_featur", "You will lose access to guild features."), StringTable.T("guildsocialactionspresenter.leave", "LEAVE"), StringTable.T("guildsocialactionspresenter.cancel", "CANCEL"), async () =>
            {
                RealmResult l = await _client.LeaveAsync(_view.GuildId);
                if (this != null) await Refresh(l.Ok ? string.Empty : RealmCopy.For(l.Code));
            }, null, true);
        }

        private GuildDonationModal _donation;

        private void OpenDonate()
        {
            if (_view == null) return;
            if (_donation != null) _donation.Close();
            _donation = GuildDonationModal.Show(gameObject, _grants, _profile, _receipts, _view, () => { _donation = null; _ = Refresh(string.Empty); });
        }

        public GuildDonationModal DonationForTests => _donation;

        private GuildStoreModal _store;
        private void OpenStore()
        {
            if (_view == null) return;
            if (_store != null) _store.Close();
            _store = GuildStoreModal.Show(gameObject, _grants, _profile, _receipts, _view, () => { _store = null; _ = Refresh(string.Empty); });
        }
        public GuildStoreModal StoreForTests => _store;
        public void OpenStoreForTests() { _canvas.transform.Find("Btn_Store").GetComponent<Button>().onClick.Invoke(); }

        private static void Cell(Image row, string field, string text, float w, float h, int size, Color color, bool bold)
        {
            PlateField f = PlateTextField.Load("Row_Member", field, GmFields);
            Text t = Guild3D.Label(row.transform, "T_" + field, text, f.x0 * w, f.y0 * h, (f.x1 - f.x0) * w, (f.y1 - f.y0) * h, size, color, bold, TextAnchor.MiddleLeft);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = size;
        }

        private void PressForTests(string name)
        {
            Transform t = _canvas == null ? null : _canvas.transform.Find(name);
            if (t == null) throw new System.InvalidOperationException("MT-62: no '" + name + "' on this screen (screen " + _screen + (_offline ? ", offline" : string.Empty) + (InGuild ? ", in a guild" : ", no guild") + ")");
            t.GetComponent<Button>().onClick.Invoke();
        }

        public void OpenLeaveForTests() { PressForTests("Btn_Leave"); }
        public void OpenKickForTests() { Transform k = _canvas.transform.Find("Btn_KICK"); if (k != null) k.GetComponent<Button>().onClick.Invoke(); }
        public void OpenDonateForTests() { PressForTests("Btn_Donate"); }
        public void SelectMemberForTests(int index) { _screen = GuildScreen.Members; _selected = index; _page = index / RowsPerPage; _ = Refresh(string.Empty); }
        public void RetryForTests() { _ = Refresh(string.Empty); }
        public void OpenMembersForTests() { _screen = GuildScreen.Members; _selected = -1; _ = Refresh(string.Empty); }

        private static void Icon(Transform parent, string path, PlateField f) { Icon(parent, Resources.Load<Sprite>(path), f); }
        private static void Icon(Transform parent, Sprite sprite, PlateField f)
        {
            var g = new GameObject("Icon", typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent, false);
            var gr = (RectTransform)g.transform; gr.anchorMin = new Vector2(f.x0, 1f - f.y1); gr.anchorMax = new Vector2(f.x1, 1f - f.y0); gr.offsetMin = gr.offsetMax = Vector2.zero;
            Image gi = g.GetComponent<Image>(); gi.sprite = sprite; gi.preserveAspect = true; gi.raycastTarget = false;
        }

        /// <summary>A kit plate button (Friends3DV1 Button_Add_Normal) with its label inside the plate's own label window; dimmed and inert when not enabled.</summary>
        private static void Plate(Transform r, string name, string label, float x, float y, float w, bool enabled, Action onClick)
        {
            float h = w * 227f / 472f;
            Button b = Guild3D.PieceButton(r, name, FR, "Button_Add_Normal", x, y, w, h, () => onClick?.Invoke(), enabled);
            if (!enabled) b.GetComponent<Image>().color = new Color(0.5f, 0.5f, 0.52f, 1f);
            PlateField lw = PlateTextField.Load("Button_Add_Normal", "label", FrFields);
            Text t = Guild3D.Label(b.transform, "Text", label, lw.x0 * w, lw.y0 * h, (lw.x1 - lw.x0) * w, (lw.y1 - lw.y0) * h, 22, enabled ? Color.white : new Color(0.7f, 0.7f, 0.72f), true);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 24;
        }
    }

    /// <summary>The Donation modal: three donations (450 / 1,300 / 2,500 Gold), one of each per UTC day, each giving 10 / 25 / 50 Contribution. A tier already given today and a tier the player cannot afford are inert. The Gold is
    /// taken only when the server's receipt arrives (<see cref="GuildDonationFlow"/>); a failure shows one neutral line and takes nothing.</summary>
    public sealed class GuildDonationModal : StepModalBase
    {
        public const string CanvasName = "GuildDonationCanvas";
        public static string TitleCopy => StringTable.T("guilddonation.title", "DONATE TO YOUR GUILD");
        private IGrantGateway _grants;
        private PlayerProfile _profile;
        private IDonationReceiptStore _receipts;
        private GuildView _view;
        private Action _onClosed;
        private string _line = string.Empty;
        private bool _busy;

        public static GuildDonationModal Show(GameObject host, IGrantGateway grants, PlayerProfile profile, IDonationReceiptStore receipts, GuildView view, Action onClosed)
        {
            var m = host.AddComponent<GuildDonationModal>();
            m._grants = grants; m._profile = profile; m._receipts = receipts; m._view = view; m._onClosed = onClosed;
            m.Begin(CanvasName, LoginModalBase.SceneBridgeNight);
            m.Draw();
            return m;
        }

        private void Draw()
        {
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Gold", StringTable.F("guilddonation.you_have", "You have {0} Gold", (_profile != null ? _profile.gold : 0).ToString("N0")), Usable.x, y, Usable.width, 36f, 24, Login3D.Ivory, false);
            for (int i = 0; i < FakeGuildWorld.DonationTiers.Length; i++)
            {
                int tier = i; int amount = FakeGuildWorld.DonationTiers[i];
                bool given = (_view.DonatedTodayMask & (1 << i)) != 0, affordable = _profile != null && _profile.gold >= amount;
                string label = StringTable.F("guilddonation.gold_word", "{0} Gold  +{1}", amount.ToString("N0"), FakeGuildWorld.DonationContribution[i]);
                Button b = Primary("Btn_Donate_" + i, given ? label + "  " + StringTable.T("guilddonation.done_today", "(today)") : label, y + 48f + i * 112f, 480f, () => Give(tier), !given && affordable && !_busy);
                CloudSaveCopy.OneLine(b);
            }
            Login3D.Label(Root, "Line", _line, Usable.x, y + 48f + 3 * 112f + 4f, Usable.width, 34f, 22, _line == RealmCopy.Neutral ? Login3D.Red : Login3D.Ivory, false);
            TextAction("Btn_Close", StringTable.T("guilddonation.close", "CLOSE"), Usable.x + Usable.width * 0.5f, y + 48f + 3 * 112f + 44f, 260f, Close2);
        }

        private async void Give(int tier)
        {
            if (_busy) return;
            _busy = true;
            DonateOutcome o = await GuildDonationFlow.DonateAsync(_grants, _profile, _view.GuildId, tier, _receipts);
            _busy = false;
            if (this == null) return;
            if (o == DonateOutcome.Donated || o == DonateOutcome.AlreadyToday) _view.DonatedTodayMask |= 1 << tier;
            if (o == DonateOutcome.Donated) _view.Contribution += FakeGuildWorld.DonationContribution[tier];
            _line = GuildDonationFlow.Copy(o);
            Draw();
        }

        public void GiveForTests(int tier) => Give(tier);
        public string LineForTests => _line;
        private void Close2() { Action done = _onClosed; Close(); done?.Invoke(); }
    }

    /// <summary>MT-29: the Guild Store. Each purchase goes through <see cref="IGrantGateway.StorePurchaseAsync"/>: the server debits Contribution and returns a receipt; the client applies the receipt once and acknowledges it. A failure shows one neutral line and grants nothing.
    /// The item ids are the server's (economy.json): gold_bundle, materials_bundle, relocation_writ, badge, frame_or_title.</summary>
    public sealed class GuildStoreModal : StepModalBase
    {
        public const string CanvasName = "GuildStoreCanvas";
        private const float ItemW = 340f, ItemStep = ItemW * 176f / 733f + 12f;      // each button 12 px below the one above; the Claimed line and CLOSE have their own rows below
        public static readonly (string id, string name)[] Items = { ("gold_bundle", "Gold Bundle"), ("materials_bundle", "Materials Bundle"), ("relocation_writ", "Relocation Writ"), ("badge", "Badge"), ("frame_or_title", "Frame or Title") };
        private IGrantGateway _grants;
        private PlayerProfile _profile;
        private IDonationReceiptStore _receipts;
        private GuildView _view;
        private Action _onClosed;
        private string _line = string.Empty;
        private bool _busy;

        public static GuildStoreModal Show(GameObject host, IGrantGateway grants, PlayerProfile profile, IDonationReceiptStore receipts, GuildView view, Action onClosed)
        {
            var m = host.AddComponent<GuildStoreModal>();
            m._grants = grants; m._profile = profile; m._receipts = receipts; m._view = view; m._onClosed = onClosed;
            m.Begin(CanvasName, LoginModalBase.SceneBridgeNight);
            m.Draw();
            return m;
        }

        private void Draw()
        {
            Reset();
            float y = Title(StringTable.T("guildstore.title", "GUILD STORE"));
            Login3D.Label(Root, "Contribution", StringTable.F("guildstore.contribution", "Your Contribution: {0}", _view.Contribution.ToString("N0")), Usable.x, y, Usable.width, 36f, 24, Login3D.Ivory, false);
            for (int i = 0; i < Items.Length; i++)
            {
                string id = Items[i].id;
                Button b = Primary("Btn_Buy_" + i, StringTable.T("guildstore.item_" + id, Items[i].name), y + 48f + i * ItemStep, ItemW, () => Buy(id), !_busy);
                CloudSaveCopy.OneLine(b);
            }
            Login3D.Label(Root, "Line", _line, Usable.x, y + 48f + Items.Length * ItemStep + 4f, Usable.width, 34f, 22, _line == RealmCopy.Neutral ? Login3D.Red : Login3D.Ivory, false);
            TextAction("Btn_Close", StringTable.T("guilddonation.close", "CLOSE"), Usable.x + Usable.width * 0.5f, y + 48f + Items.Length * ItemStep + 44f, 260f, Close2);
        }

        private async void Buy(string itemId)
        {
            if (_busy) return;
            _busy = true;
            var res = await GrantFlow.StorePurchaseAsync(_grants, _profile, _view.GuildId, itemId, _receipts);
            _busy = false;
            if (this == null) return;
            _line = GrantFlow.Copy(res.outcome, res.applied);
            Draw();
        }

        public void BuyForTests(string itemId) => Buy(itemId);
        public string LineForTests => _line;
        private void Close2() { Action done = _onClosed; Close(); done?.Invoke(); }
    }
}
