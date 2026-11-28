using System;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.UI
{
    /// <summary>GUILDUI: Guild Research on the approved dark-navy research kit (GuildResearchExpedition3DV1). Left: one row per research, the selected one lit; right: the selected research with
    /// rank pips, a rank bar and CONTRIBUTE. CONTRIBUTE is blue when it will work and grey with the reason underneath when it will not (still tappable: it answers with the reason).</summary>
    public sealed class GuildResearchPresenter : MonoBehaviour
    {
        private const string Kit3D = Guild3D.ResearchExpedition;
        private static readonly Color Gold = new Color(0.96f, 0.82f, 0.46f, 1f);
        private static readonly Color Ivory = new Color(0.93f, 0.93f, 0.96f, 1f);
        private static readonly Color Blocked = new Color(1f, 0.62f, 0.45f, 1f);
        private static readonly Color MutedBlue = new Color(0.72f, 0.76f, 0.86f, 1f);

        private Action _onClose;
        private Transform _body;
        private string _pendingStatus = string.Empty;
        private string _selectedId = string.Empty;
        private Text _availableNumber;
        private int _lastContribution = -1;

        public string SelectedIdForTests => _selectedId;

        public static GuildResearchPresenter Open(Transform parent, Action onClose)
        {
            GameObject go = new GameObject("GuildResearchSandbox", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            GuildResearchPresenter presenter = go.AddComponent<GuildResearchPresenter>();
            presenter._onClose = onClose;
            presenter.Build();
            return presenter;
        }

        private static string NodeName(GuildResearchNode node) => StringTable.T(NameKey(node.id), node.branch == "COOP" && node.id.EndsWith("01") ? "Embassy Support" : node.branch == "COOP" ? "Swift Construction" : "Research Discipline");
        private static string NodeEffect(GuildResearchNode node) => StringTable.T(EffectKey(node.id), node.effectType == GuildResearchEffectType.HelpCapacity ? "+1 Embassy help charge per rank" : node.effectType == GuildResearchEffectType.ConstructionDurationMultiplier ? "Construction time -1% per rank" : "Research time -1% per rank up to rank 5");
        private static string IconFor(GuildResearchNode node) => node.effectType == GuildResearchEffectType.HelpCapacity ? "Research_Icon_Shield_Dragon" : node.effectType == GuildResearchEffectType.ConstructionDurationMultiplier ? "Research_Icon_Gear" : "Research_Icon_Hourglass";
        private static string SlotFor(GuildResearchNode node) => node.effectType == GuildResearchEffectType.HelpCapacity ? "Research_Slot_Teal" : node.effectType == GuildResearchEffectType.ConstructionDurationMultiplier ? "Research_Slot_Bronze" : "Research_Slot_Purple";

        /// <summary>Why CONTRIBUTE cannot buy a rank right now; empty when it can. Covers every gate CanContribute checks, not only the balance.</summary>
        public static string BlockedReason(GuildResearchSession session, GuildResearchNode node)
        {
            int current = GuildResearchSandbox.CurrentRank(session, node.id);
            if (current >= node.rankCap) return StringTable.T("research.guild.max_rank", "This research is at its top rank.");
            if (session.citadelLevel < node.citadelLevelGate) return StringTable.F("research.guild.needs_citadel", "Needs Citadel level {0}", node.citadelLevelGate);
            if (!string.IsNullOrEmpty(node.prerequisite) && GuildResearchSandbox.CurrentRank(session, node.prerequisite) < 1)
            {
                GuildResearchNode pre = null;
                var all = GuildResearchSandbox.DefaultNodes;
                for (int i = 0; i < all.Count; i++) if (all[i].id == node.prerequisite) pre = all[i];
                return StringTable.F("research.guild.needs_prereq", "Needs {0} at rank 1 first", pre != null ? NodeName(pre) : node.prerequisite);
            }
            int cost = GuildResearchSandbox.RankCost(node, current + 1);
            if (session.contribution < cost) return StringTable.F("research.guild.needs_contribution", "Needs {0} Guild Contribution", cost);
            return string.Empty;
        }

        private void Build()
        {
            RectTransform root = (RectTransform)transform;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            Image background = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            background.sprite = Kit("AcademyResearch_Backdrop_1920x1080");
            background.color = Color.white;
            background.raycastTarget = true;
            Image dim = Box(transform, "Dim", 0f, 0f, 1920f, 1080f).gameObject.AddComponent<Image>(); dim.color = new Color(0.02f, 0.04f, 0.10f, 0.70f); dim.raycastTarget = false;
            Font font = HomeArtBoundLayout.CinzelBold() ?? BodyFont.SemiBold();      // P2659: the serif of the neighbouring screens
            Font body = HomeArtBoundLayout.CinzelRegular() ?? BodyFont.Regular();
            _body = transform;
            GuildResearchSession session = GuildResearchSandbox.LoadSession();
            var nodes = GuildResearchSandbox.DefaultNodes;
            if (string.IsNullOrEmpty(_selectedId) && nodes.Count > 0) _selectedId = nodes[0].id;

            Guild3D.Piece(transform, "TitleFrame", Kit3D, "Research_Frame", 640f, 6f, 640f, 183f);
            Text title = Txt(transform, "Title", StringTable.T("research.guild.title", "Guild Research"), font, 38, Gold, TextAnchor.MiddleCenter, 704f, 64f, 520f, 54f);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 20; title.resizeTextMaxSize = 38;
            Text sub = Txt(transform, "Subtitle", StringTable.T("research.guild.subtitle", "Guild-wide progression"), body, 22, Ivory, TextAnchor.MiddleCenter, 704f, 120f, 520f, 36f);
            sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 16; sub.resizeTextMaxSize = 22;
            UiBackButton.Create(transform, Close);

            Guild3D.Piece(transform, "AvailableChip", Kit3D, "Research_Tab_Navy_A", 230f, 40f, 380f, 105f);
            Guild3D.Piece(transform, "AvailableIcon", Kit3D, "Research_Icon_Crystal", 250f, 58f, 40f, 66f);
            Txt(transform, "AvailableLabel", StringTable.T("research.guild.available_label", "Available Guild Contribution"), body, 17, Ivory, TextAnchor.MiddleLeft, 306f, 54f, 290f, 28f).horizontalOverflow = HorizontalWrapMode.Overflow;
            _availableNumber = Txt(transform, "AvailableNumber", session.contribution.ToString("N0"), font, 34, Gold, TextAnchor.MiddleLeft, 306f, 80f, 290f, 56f); _availableNumber.verticalOverflow = VerticalWrapMode.Overflow;
            Guild3D.Piece(transform, "ProgressChip", Kit3D, "Research_Tab_Navy_A", 1310f, 40f, 380f, 105f);
            Guild3D.Piece(transform, "ProgressIcon", Kit3D, "Research_Icon_Nodes", 1334f, 62f, 56f, 55f);
            Txt(transform, "ProgressLabel", StringTable.T("research.guild.progress_label", "Guild Development progress"), body, 17, Ivory, TextAnchor.MiddleLeft, 1400f, 54f, 280f, 28f).horizontalOverflow = HorizontalWrapMode.Overflow;
            Txt(transform, "ProgressNumber", Mathf.Abs(GuildResearchSandbox.ResearchMultiplierPercent(session)).ToString() + "%", font, 34, Gold, TextAnchor.MiddleLeft, 1400f, 80f, 280f, 56f).verticalOverflow = VerticalWrapMode.Overflow;
            if (Application.isPlaying && _lastContribution > session.contribution) { ContributionCountdown cd = _availableNumber.gameObject.AddComponent<ContributionCountdown>(); cd.Run(_availableNumber, _lastContribution, session.contribution); }
            _lastContribution = session.contribution;

            for (int i = 0; i < nodes.Count; i++) BuildRow(nodes[i], session, i, font, body);
            GuildResearchNode selected = null;
            for (int i = 0; i < nodes.Count; i++) if (nodes[i].id == _selectedId) selected = nodes[i];
            if (selected != null) BuildDetail(selected, session, font, body);

            Panel(transform, "ExplainBar", 60f, 905f, 1800f, 130f);
            Guild3D.Piece(transform, "ExplainIcon", Kit3D, "Research_Icon_Orb_Flame", 90f, 930f, 84f, 80f);
            Txt(transform, "ExplainTitle", StringTable.T("research.guild.contribute", "CONTRIBUTE"), font, 32, Gold, TextAnchor.MiddleLeft, 200f, 928f, 500f, 40f);
            Txt(transform, "ExplainHelp", StringTable.T("research.guild.contribute_help", "Help advance this research."), body, 20, Ivory, TextAnchor.MiddleLeft, 200f, 970f, 500f, 36f);
            Text every = Txt(transform, "ExplainEvery", StringTable.T("research.guild.every", "Every contribution strengthens the entire guild."), body, 22, Ivory, TextAnchor.MiddleLeft, 760f, 928f, 1060f, 40f);
            every.resizeTextForBestFit = true; every.resizeTextMinSize = 16; every.resizeTextMaxSize = 22;
            Text authority = Txt(transform, "Authority", StringTable.T("research.guild.authority_line", "Officers contribute to a research; the guild leader activates it."), body, 20, MutedBlue, TextAnchor.MiddleLeft, 760f, 970f, 1060f, 36f);
            authority.resizeTextForBestFit = true; authority.resizeTextMinSize = 16; authority.resizeTextMaxSize = 20;
        }

        private void BuildRow(GuildResearchNode node, GuildResearchSession session, int index, Font font, Font body)
        {
            bool sel = node.id == _selectedId;
            float y = 215f + index * 225f;
            RectTransform row = Box(_body, node.id, 60f, y, 800f, 217f);
            Image rowImage = row.gameObject.AddComponent<Image>(); rowImage.sprite = Guild3D.Get(Kit3D, sel ? "Research_Row_Selected" : "Research_Row_Normal"); rowImage.color = Color.white; rowImage.raycastTarget = true;
            Button hit = row.gameObject.AddComponent<Button>(); hit.targetGraphic = rowImage; hit.transition = Selectable.Transition.None;
            string id = node.id;
            hit.onClick.AddListener(() => { _selectedId = id; _pendingStatus = string.Empty; Rebuild(); });
            int rank = GuildResearchSandbox.CurrentRank(session, node.id);
            Guild3D.Piece(row, "Icon", Kit3D, IconFor(node), 38f, 56f, 100f, 100f);
            Text nm = Txt(row, "Name", NodeName(node), font, 30, Gold, TextAnchor.MiddleLeft, 200f, 26f, 560f, 44f); nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 18; nm.resizeTextMaxSize = 30;
            Text eff = Txt(row, "Effect", NodeEffect(node), body, 22, Ivory, TextAnchor.UpperLeft, 200f, 72f, 560f, 40f); eff.resizeTextForBestFit = true; eff.resizeTextMinSize = 16; eff.resizeTextMaxSize = 22;
            Pips(row, node.rankCap, rank, 205f, 156f, 24f);
            Txt(row, "Rank", StringTable.F("research.guild.rank", "Rank {0}/{1}", rank, node.rankCap), body, 22, Ivory, TextAnchor.MiddleRight, 560f, 148f, 210f, 36f);
            string why = BlockedReason(session, node);
            if (!string.IsNullOrEmpty(why) && rank < node.rankCap) { Text lk = Txt(row, "Lock", why, body, 18, Blocked, TextAnchor.MiddleLeft, 200f, 110f, 560f, 28f); lk.resizeTextForBestFit = true; lk.resizeTextMinSize = 16; lk.resizeTextMaxSize = 18; }
        }

        private static void Pips(Transform parent, int cap, int filled, float x, float y, float size)
        {
            for (int i = 0; i < cap; i++)
            {
                RectTransform gem = Box(parent, "Pip" + i, x + i * (size + 14f), y, size, size);
                gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
                Image edge = gem.gameObject.AddComponent<Image>(); edge.color = i < filled ? Gold : new Color(0.55f, 0.50f, 0.36f, 1f); edge.raycastTarget = false;
                RectTransform inner = Box(gem, "Fill", 3f, 3f, size - 6f, size - 6f);
                Image fill = inner.gameObject.AddComponent<Image>(); fill.color = i < filled ? new Color(0.30f, 0.62f, 1f, 1f) : new Color(0.06f, 0.08f, 0.14f, 1f); fill.raycastTarget = false;
            }
        }

        private static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform border = Box(parent, name, x, y, w, h);
            Image b = border.gameObject.AddComponent<Image>(); b.color = new Color(0.78f, 0.62f, 0.30f, 0.95f); b.raycastTarget = false;
            RectTransform inner = Box(border, "Inner", 3f, 3f, w - 6f, h - 6f);
            Image i = inner.gameObject.AddComponent<Image>(); i.color = new Color(0.04f, 0.07f, 0.15f, 0.93f); i.raycastTarget = false;
            return border;
        }

        private static Text Txt(Transform parent, string name, string value, Font font, int px, Color color, TextAnchor anchor, float x, float y, float w, float h)
        {
            Text t = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            t.text = value; t.font = font; t.fontSize = px; t.alignment = anchor; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t;
        }

        private void BuildDetail(GuildResearchNode node, GuildResearchSession session, Font font, Font body)
        {
            RectTransform panel = Panel(_body, "GuildResearchDetail", 900f, 215f, 960f, 668f);
            Transform d = panel;
            int rank = GuildResearchSandbox.CurrentRank(session, node.id);
            int cost = GuildResearchSandbox.RankCost(node, rank + 1);
            Guild3D.Piece(d, "Slot", Kit3D, SlotFor(node), 40f, 36f, 150f, 150f);
            Guild3D.Piece(d, "Icon", Kit3D, IconFor(node), 65f, 61f, 100f, 100f);
            Text nm = Txt(d, "Name", NodeName(node), font, 40, Gold, TextAnchor.MiddleLeft, 220f, 40f, 700f, 56f); nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 20; nm.resizeTextMaxSize = 40;
            Text scope = Txt(d, "Scope", StringTable.T("research.scope_guild", "GUILD - affects every eligible guild member"), body, 20, new Color(0.55f, 0.80f, 1f, 1f), TextAnchor.MiddleLeft, 220f, 102f, 700f, 34f); scope.resizeTextForBestFit = true; scope.resizeTextMinSize = 16; scope.resizeTextMaxSize = 20;
            Text eff = Txt(d, "Effect", NodeEffect(node), body, 26, Ivory, TextAnchor.UpperLeft, 220f, 140f, 700f, 52f); eff.resizeTextForBestFit = true; eff.resizeTextMinSize = 18; eff.resizeTextMaxSize = 26;
            Txt(d, "RankHeader", StringTable.T("research.guild.rank_header", "RESEARCH RANK"), font, 24, Gold, TextAnchor.MiddleLeft, 40f, 222f, 500f, 34f);
            Pips(d, node.rankCap, rank, 50f, 276f, 40f);
            Guild3D.Piece(d, "BarEmpty", Kit3D, "Research_Bar_Empty", 40f, 342f, 640f, 90f);
            Image fill = Guild3D.Piece(d, "BarFill", Kit3D, "Research_Bar_Blue", 40f, 342f, 640f, 90f);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0; fill.fillAmount = node.rankCap <= 0 ? 0f : Mathf.Clamp01((float)rank / node.rankCap);
            Txt(d, "Rank", StringTable.F("research.guild.rank", "Rank {0}/{1}", rank, node.rankCap), font, 32, Ivory, TextAnchor.MiddleLeft, 710f, 358f, 220f, 56f);

            string why = BlockedReason(session, node);
            bool ready = string.IsNullOrEmpty(why);
            if (rank < node.rankCap) Txt(d, "Cost", StringTable.F("research.guild.cost", "Next rank: {0} Guild Contribution", cost), body, 24, Ivory, TextAnchor.MiddleLeft, 40f, 448f, 700f, 36f);
            RectTransform bt = Box(d, "CONTRIBUTE", 330f, 490f, 300f, 106f);
            Image img = bt.gameObject.AddComponent<Image>(); img.sprite = Guild3D.Get(Kit3D, ready ? "Research_Button_Blue_Normal" : "Research_Button_Grey_Disabled"); img.color = Color.white;
            Button buy = bt.gameObject.AddComponent<Button>(); buy.targetGraphic = img; buy.transition = Selectable.Transition.None; TouchTarget.Expand(buy);
            Text bl = Txt(bt, "Label", StringTable.T("research.guild.contribute", "CONTRIBUTE"), font, 28, ready ? Color.white : new Color(0.72f, 0.72f, 0.76f, 1f), TextAnchor.MiddleCenter, 84f, 20f, 190f, 64f); bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 16; bl.resizeTextMaxSize = 28; bl.horizontalOverflow = HorizontalWrapMode.Overflow;
            Text reason = Txt(d, "Reason", ready ? StringTable.F("research.guild.ready", "Ready: costs {0} Guild Contribution", cost) : why, body, 24, ready ? new Color(0.55f, 0.92f, 0.60f, 1f) : Blocked, TextAnchor.MiddleCenter, 40f, 600f, 880f, 36f); reason.resizeTextForBestFit = true; reason.resizeTextMinSize = 16; reason.resizeTextMaxSize = 24;
            if (!string.IsNullOrEmpty(_pendingStatus)) { Text st = Txt(d, "ResearchStatus", _pendingStatus, body, 24, Gold, TextAnchor.MiddleRight, 420f, 448f, 500f, 36f); st.resizeTextForBestFit = true; st.resizeTextMinSize = 16; st.resizeTextMaxSize = 24; }
            buy.onClick.AddListener(() =>
            {
                GuildResearchSession current = GuildResearchSandbox.LoadSession();
                string label = NodeName(node);
                if (GuildResearchSandbox.BuyRank(current, node, 5)) { GuildResearchSandbox.SaveSession(current); _pendingStatus = StringTable.F("research.guild.contributed", "{0}: rank {1} / {2}.", label, GuildResearchSandbox.CurrentRank(current, node.id), node.rankCap); }
                else _pendingStatus = BlockedReason(current, node);
                Rebuild();      // P2666: the screen redraws in place (it used to call Back, which left the Guild Hall)
            });
        }

        /// <summary>Counts the available number down from the old value to the new one (timing only; in EditMode the text already holds the final value).</summary>
        private sealed class ContributionCountdown : MonoBehaviour
        {
            private Text _t; private int _from, _to; private float _time;
            public void Run(Text t, int from, int to) { _t = t; _from = from; _to = to; _time = 0f; if (_t != null) _t.text = from.ToString("N0"); }
            private void Update()
            {
                _time += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_time / 0.8f);
                if (_t != null) _t.text = Mathf.RoundToInt(Mathf.Lerp(_from, _to, k)).ToString("N0");
                if (k >= 1f) Destroy(this);
            }
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }

        private void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
            Build();
        }
        private void CloseAndReopen() { if (_onClose != null) _onClose(); if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject); }
        private void Close() { CloseAndReopen(); }
        public static string NameKey(string id) => id == "COOP-01" ? "research.guild.coop_01.name" : id == "COOP-02" ? "research.guild.coop_02.name" : "research.guild.dev_01.name";
        public static string EffectKey(string id) => id == "COOP-01" ? "research.guild.coop_01.effect" : id == "COOP-02" ? "research.guild.coop_02.effect" : "research.guild.dev_01.effect";
        private static Sprite Kit(string name) => Resources.Load<Sprite>("UI/AcademyResearch3DV1/pieces/" + name);
    }
}
