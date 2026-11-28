using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Closed-test Academy research surface. It is deliberately isolated behind research_sandbox.</summary>
    public sealed class EmpireResearchPresenter : MonoBehaviour
    {
        public enum NodeState { Locked, Available, InProgress, ReadyToCollect, Done }
        public static NodeState StateFor(PlayerProfile profile, ResearchSandboxNode node, long nowUtcMs)
        {
            if (profile == null || node == null) return NodeState.Locked;
            if (profile.research.items.Any(i => i.itemId == node.id && i.completedRank > 0)) return NodeState.Done;
            ResearchSlotState slot = profile.research.activeSlots.FirstOrDefault(s => s.itemId == node.id);
            if (slot != null) return nowUtcMs >= slot.startedUtcMs + slot.durationSeconds * 1000L ? NodeState.ReadyToCollect : NodeState.InProgress;
            return AcademyResearchSandbox.CanStart(profile, node) == ResearchStartStatus.Started ? NodeState.Available : NodeState.Locked;
        }
        public static Vector2 NodePosition(int branch, int tier) => new Vector2(330f + branch * 630f, 300f + tier * 218f);

        private GameObject _root;
        private PlayerProfile _profile;
        private readonly List<GameObject> _nodes = new List<GameObject>();
        private readonly Dictionary<string, ResearchSandboxNode> _byId = new Dictionary<string, ResearchSandboxNode>();
        private Action _onClose;
        private Text _effects;
        private GameObject _detail;
        private ResearchSandboxNode _selected;

        public static EmpireResearchPresenter Open(Transform parent, Action onClose)
        {
            GameObject go = new GameObject("EmpireResearchPresenter", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            EmpireResearchPresenter presenter = go.AddComponent<EmpireResearchPresenter>();
            presenter._onClose = onClose;
            presenter.Build();
            return presenter;
        }

        private void Build()
        {
            _profile = SaveManager.SaveData;
            _root = gameObject;
            RectTransform rr = (RectTransform)_root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Image bg = _root.AddComponent<Image>(); bg.sprite = Kit("AcademyResearch_Backdrop_1920x1080"); bg.color = Color.white; bg.raycastTarget = true;
            Font font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();
            UiBackButton.Create(_root.transform, Close);
            Label(StringTable.T("academy.title", "ACADEMY RESEARCH"), new Vector2(960f, -58f), new Vector2(720f, 70f), 40, TextAnchor.MiddleCenter, Color.white, font);
            // P2648: the "closed test data" label was a dev string on a player screen
            _effects = Label(string.Empty, new Vector2(960f, -145f), new Vector2(1300f, 56f), 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.95f, 1f), font);
            Label(StringTable.T("academy.summary", "Research improves stamina, construction, Gold quests, research speed and guild assistance - without adding direct combat power.") + "\n" + StringTable.T("academy.summary_slots", "Unlocks spell slots"), new Vector2(960f, -190f), new Vector2(1500f, 54f), 18, TextAnchor.MiddleCenter, Color.white, BodyFont.Regular());
            ResearchSandboxNode[] nodes = AcademyResearchSandbox.DefaultNodes;
            for (int i = 0; i < nodes.Length; i++) { _byId[nodes[i].id] = nodes[i]; BuildNode(nodes[i], i / 3, i % 3, font); }
            _detail = BuildDetail(font);
            Refresh();
        }

        private static readonly Color PlateDark = new Color(0.04f, 0.05f, 0.09f, 0.85f);
        private static readonly Color PlateText = new Color(0.94f, 0.95f, 0.98f, 1f);

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }

        private static Text PlateLine(Transform parent, string name, string value, int px, FontStyle style, Font font, float x, float y, float w, float h)
        {
            RectTransform r = Box(parent, name, x, y, w, h); Text t = r.gameObject.AddComponent<Text>();
            t.text = value; t.font = font; t.fontSize = px; t.fontStyle = style; t.alignment = TextAnchor.UpperLeft; t.color = PlateText; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t;
        }

        // One 560 x 168 plate per node: icon box left, three text lines to its right, START/COLLECT inside bottom-right. Everything is a child of the plate.
        private void BuildNode(ResearchSandboxNode node, int branch, int tier, Font font)
        {
            const float W = 420f, H = 168f, Gap = 24f;
            float gx = (1920f - (4f * W + 3f * Gap)) * 0.5f;
            RectTransform r = Box(_root.transform, "ResearchNode_" + node.id, gx + branch * (W + Gap), 290f + tier * (H + Gap), W, H);
            GameObject card = r.gameObject; Image plate = card.AddComponent<Image>(); plate.color = PlateDark; var fr = plate.gameObject.AddComponent<Outline>(); fr.effectColor = new Color(0.86f, 0.72f, 0.38f, 0.9f); fr.effectDistance = new Vector2(3f, -3f); var fr2 = plate.gameObject.AddComponent<Outline>(); fr2.effectColor = new Color(0.30f, 0.20f, 0.06f, 0.9f); fr2.effectDistance = new Vector2(-1.5f, 1.5f);      // P2648: a thin gold frame
            Button cardHit = card.AddComponent<Button>(); cardHit.targetGraphic = plate; cardHit.transition = Selectable.Transition.None; cardHit.onClick.AddListener(() => ShowDetail(node));
            string nodeIcon = SkillResearchIconMappings.ResearchNodeIconName(node.id);
            RectTransform iconBox = Box(card.transform, "IconBox", 16f, 16f, 72f, 72f);
            Image iconBack = iconBox.gameObject.AddComponent<Image>(); iconBack.color = new Color(1f, 1f, 1f, 0.10f); iconBack.raycastTarget = false;
            AddIcon(iconBox, string.IsNullOrEmpty(nodeIcon) ? SkillResearchIconMappings.ResearchBranchIconName(node.branch) : nodeIcon, new Vector2(4f, -4f), new Vector2(64f, 64f));
            string nodeName = ResearchNodePresentation.LocalizedName(node.id, NameDefault(node.id));
            Text nameText = PlateLine(card.transform, "Name", nodeName, 22, FontStyle.Bold, font, 104f, 12f, 300f, 30f); nameText.resizeTextForBestFit = true; nameText.resizeTextMinSize = 18; nameText.resizeTextMaxSize = 22;
            PlateLine(card.transform, "Effect", EffectLine(node), 18, FontStyle.Normal, BodyFont.Regular(), 104f, 44f, 304f, 48f);
            PlateLine(card.transform, "Cost", StringTable.F("academy.cost_gold", "Cost {0} Gold", node.goldCost) + " \u00B7 " + Duration(node.durationSeconds), 16, FontStyle.Normal, BodyFont.Regular(), 16f, 116f, 240f, 44f);
            Text stateText = PlateLine(card.transform, "State", string.Empty, 16, FontStyle.Bold, font, 104f, 94f, 300f, 22f); stateText.color = new Color(1f, 0.86f, 0.45f, 1f);      // BTNFIX: START made the button vanish and showed nothing else; the card now says what state it is in
            Vector2 bp = new Vector2(W - 16f - 140f, -(H - 12f - 48f));
            Button start = AddButton(card.transform, StringTable.T("academy.start", "START"), new Vector2(140f, 48f), bp, font); start.name = "START"; start.onClick.AddListener(() => StartResearch(node));
            Button collect = AddButton(card.transform, StringTable.T("academy.collect", "COLLECT"), new Vector2(140f, 48f), bp, font); collect.name = "COLLECT"; collect.onClick.AddListener(() => Collect(node));
            _nodes.Add(card);
        }

        private void Refresh()
        {
            if (_profile == null) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            ResearchSandboxNode[] nodes = AcademyResearchSandbox.DefaultNodes;
            for (int i = 0; i < nodes.Length && i < _nodes.Count; i++)
            {
                NodeState state = StateFor(_profile, nodes[i], now); Image image = _nodes[i].GetComponent<Image>(); image.color = state == NodeState.Locked ? new Color(0.04f, 0.05f, 0.09f, 0.92f) : state == NodeState.Done ? new Color(0.05f, 0.12f, 0.08f, 0.85f) : PlateDark;
                Transform stateTr = _nodes[i].transform.Find("State"); Text stateLabel = stateTr != null ? stateTr.GetComponent<Text>() : null; if (stateLabel != null) stateLabel.text = StateText(state);
                Button[] buttons = _nodes[i].GetComponentsInChildren<Button>(true); foreach (Button b in buttons) if (b.name == "START" || b.name == "COLLECT") b.gameObject.SetActive(state == NodeState.Available && b.name == "START" || state == NodeState.ReadyToCollect && b.name == "COLLECT");
            }
            _effects.text = StringTable.F("academy.effects", "Construction {0}%   Research {1}%", AcademyResearchSandbox.ConstructionMultiplierPercent(_profile.research), AcademyResearchSandbox.ResearchMultiplierPercent(_profile.research));
        }

        private void StartResearch(ResearchSandboxNode node) { if (AcademyResearchSandbox.Start(_profile, node, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).Succeeded) SaveManager.Save(); Refresh(); }
        private void Collect(ResearchSandboxNode node) { if (AcademyResearchSandbox.Collect(_profile.research, node)) { SaveManager.Save(); Refresh(); } }
        private void Close() { if (_onClose != null) _onClose(); Destroy(gameObject); }
        private GameObject BuildDetail(Font font)
        {
            GameObject panel = new GameObject("ResearchDetail", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(_root.transform, false);
            RectTransform rect = (RectTransform)panel.transform; rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0.5f, 1f); rect.anchoredPosition = new Vector2(1580f, -650f); rect.sizeDelta = new Vector2(520f, 300f);
            Image image = panel.GetComponent<Image>(); image.sprite = Kit("Detail_Panel_Frame"); image.type = Image.Type.Sliced; image.color = Color.white;
            Label(StringTable.T("academy.detail", "RESEARCH DETAILS"), new Vector2(0f, -22f), new Vector2(460f, 36f), 24, TextAnchor.MiddleCenter, Color.white, font, panel.transform).name = "Title";
            Label(string.Empty, new Vector2(0f, -72f), new Vector2(460f, 150f), 18, TextAnchor.UpperLeft, Color.white, BodyFont.Regular(), panel.transform).name = "Body";
            panel.SetActive(false); return panel;
        }
        private void ShowDetail(ResearchSandboxNode node)
        {
            _selected = node; if (_detail == null) return; _detail.SetActive(true);
            Text body = _detail.transform.Find("Body")?.GetComponent<Text>(); if (body == null) return;
            string prerequisite = string.IsNullOrEmpty(node.prerequisite) ? StringTable.T("academy.none", "None") : node.prerequisite;
            body.text = ResearchNodePresentation.LocalizedName(node.id, node.id) + "\n" + StringTable.T("research.scope_personal", "PERSONAL - affects only your account") + "\n" + EffectLine(node) + "\n" + StringTable.F("academy.cost_gold", "Cost {0} Gold", node.goldCost) + "   " + Duration(node.durationSeconds) + "\n" + StringTable.F("academy.level", "Academy Lv {0}", node.academyLevel) + "   " + StringTable.F("academy.prerequisite", "Prerequisite: {0}", prerequisite);
        }
        private static string NameDefault(string id)
        {
            switch (id)
            {
                case "CS-01": return "Stamina Reserve I"; case "CS-02": return "Daily Gold I"; case "CS-03": return "Stamina Reserve II";
                case "CP-01": return "Swift Construction I"; case "CP-02": return "Swift Construction II"; case "CP-03": return "Swift Construction III";
                case "EU-01": return "Swift Research I"; case "EU-02": return "Swift Research II"; case "EU-03": return "Swift Research III";
                case "CG-01": return "Builder's Accounting"; case "CG-02": return "Royal Ledger"; case "FD-01": return "Formation Doctrine";
                default: return id;
            }
        }

        /// <summary>The real effect from the node data (value and the cap the stacked nodes share), e.g. "+5 Stamina cap (max +10)".</summary>
        private static string EffectLine(ResearchSandboxNode node)
        {
            int v = node.effectValue; string text; int cap = 0; string capText = null;
            switch (node.effectType)
            {
                case ResearchSandboxEffectType.StaminaCap: text = "+" + v + " Stamina cap"; cap = AcademyResearchSandbox.MaxStaminaCapBonus; capText = "+" + cap; break;
                case ResearchSandboxEffectType.QuestGoldPercent: text = "+" + v + "% daily-quest Gold"; cap = AcademyResearchSandbox.MaxQuestGoldPercent; capText = "+" + cap + "%"; break;
                case ResearchSandboxEffectType.ConstructionGoldDiscountPercent: text = "Construction Gold cost -" + v + "%"; cap = AcademyResearchSandbox.MaxConstructionGoldDiscountPercent; capText = "-" + cap + "%"; break;
                case ResearchSandboxEffectType.ConstructionDurationMultiplier: text = "Construction time " + v + "%"; cap = AcademyResearchSandbox.MaxConstructionReductionPercent; capText = "-" + cap + "%"; break;
                case ResearchSandboxEffectType.ResearchDurationMultiplier: text = "Research time " + v + "%"; cap = AcademyResearchSandbox.MaxResearchReductionPercent; capText = "-" + cap + "%"; break;
                case ResearchSandboxEffectType.SpellSlot: text = "Unlocks spell slot 2"; break;
                default: text = node.effectType.ToString(); break;
            }
            string line = ResearchNodePresentation.LocalizedEffect(node.id, text);
            return capText == null ? line : line + " " + StringTable.F("academy.effect_max", "(max {0})", capText);
        }
        private static string Duration(int seconds) { TimeSpan t = TimeSpan.FromSeconds(seconds); return t.TotalDays >= 1 ? ((int)t.TotalDays) + "d" : t.TotalHours >= 1 ? ((int)t.TotalHours) + "h" : ((int)t.TotalMinutes) + "m"; }
        private Text Label(string text, Vector2 pos, Vector2 size, int sizePx, TextAnchor anchor, Color color, Font font, Transform parent = null) { GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent ?? _root.transform, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Text t = go.GetComponent<Text>(); t.text = text; t.font = font; t.fontSize = sizePx; t.alignment = anchor; t.color = color; t.raycastTarget = false; return t; }
        private Button AddButton(Transform parent, string label, Vector2 size, Vector2 pos, Font font) { GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Image image = go.GetComponent<Image>(); image.color = new Color(0.45f, 0.28f, 0.08f); Button b = go.GetComponent<Button>(); b.targetGraphic = image; TouchTarget.Expand(b); Text t = Label(label, Vector2.zero, size, 18, TextAnchor.MiddleCenter, Color.white, font, go.transform); t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.anchoredPosition = Vector2.zero; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero; return b; }
        private void AddIcon(Transform parent, string name, Vector2 pos, Vector2 size)
        { GameObject go = new GameObject("BranchIcon", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; Image image = go.GetComponent<Image>(); image.sprite = string.IsNullOrEmpty(name) ? null : Resources.Load<Sprite>("UI/SkillResearchIcons/" + name); image.enabled = image.sprite != null; image.preserveAspect = true; image.raycastTarget = false; }
        public static string StateText(NodeState state) => state == NodeState.InProgress ? StringTable.T("academy.in_progress", "IN PROGRESS") : state == NodeState.ReadyToCollect ? StringTable.T("academy.ready_to_collect", "READY TO COLLECT") : state == NodeState.Locked ? StringTable.T("academy.locked", "LOCKED") : state == NodeState.Available ? StringTable.T("academy.available", "AVAILABLE") : StringTable.T("academy.done", "DONE");
        private void AddKitImage(Transform parent, string name, string piece, Vector2 position, Vector2 size) { GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false); RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(position.x, -position.y); r.sizeDelta = size; Image image = go.GetComponent<Image>(); image.sprite = Kit(piece); image.preserveAspect = true; image.raycastTarget = false; }
        private static Sprite Kit(string name) => Resources.Load<Sprite>("UI/AcademyResearch3DV1/pieces/" + name);
        private static void LogRectProbe(string id, RectTransform plate, RectTransform text) { Debug.Log("[ResearchRectProbe] " + id + " plate=" + WorldRect(plate) + " text=" + WorldRect(text) + " textName=" + text.name + " textParent=" + text.parent.name + " textPos=" + text.anchoredPosition + " textSize=" + text.sizeDelta); }
        private static string WorldRect(RectTransform rect) { Vector3[] corners = new Vector3[4]; rect.GetWorldCorners(corners); return "(" + corners[0] + ")..(" + corners[2] + ")"; }
        private static void Connector(Transform parent, Vector2 from, Vector2 to, int branch) { GameObject go = new GameObject("ResearchConnector", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false); Image image = go.GetComponent<Image>(); image.sprite = Kit(branch == 0 ? "Connector_Curved_Blue" : branch == 1 ? "Connector_Curved_Green" : "Connector_Curved_Purple"); image.raycastTarget = false; RectTransform r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.anchoredPosition = (from + to) * 0.5f; r.sizeDelta = new Vector2(90f, 42f); }
    }
}
