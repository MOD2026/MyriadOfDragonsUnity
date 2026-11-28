using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-240 Part 1: the static UX74 World Map for the review build, drawn full-bleed from WorldMap3DV1 pieces and node_positions_ux74.json (fractions of the full 1920x1080 image, y from the top).
    /// 20 nodes (named ones get a 20 px label on a dark plate, unnamed ones none), short dotted routes between near neighbours, the detail panel at x 1490..1900 / y 60..940 (picture, title, Lv and Owned chip,
    /// description, requirements, four reward wells, EXPAND), the top tab bar, legend and zoom controls. Rects are 1920x1080 frame px (top-left origin). Demo data: no network, nothing mutates.</summary>
    public static class WorldMapReviewKit
    {
        private const string K = "WorldMap3DV1", Fields = "UI/plate_text_fields_worldmap3dv1";
        private static readonly Color Gold = Guild3D.Gold, Ivory = Guild3D.Ivory;

        [Serializable] private class NodeRow { public string name; public string nodeId; public string icon_type; public float mapX; public float mapY; public string[] adjacentNodeIds; public float x => mapX; public float y => mapY; }
        [Serializable] private class NodeFile { public NodeRow[] nodes; }

        private static string _selected = "Ravenford";

        private static string Icon(string type)
        {
            switch (type)
            {
                case "locked": case "reward_locked": return "Node_Locked";
                case "owned_castle": return "Node_Selected_Castle";
                case "cleared": return "Node_Owned_Claimed";
                case "alert": return "Node_Alert";
                case "battle": return "Node_Battle";
                default: return "Node_Available";
            }
        }

        /// <summary>CR-267 step 5: the review build shows the shared-realm map first; the minimap opens this static 20-node map and its REALM plate returns.</summary>
        public static bool ShowStatic;

        public static void Build(Transform parent, Action onChanged, Action onMissions = null, Action onRankings = null, Action onBack = null)
        {
            if (!ShowStatic)
            {
                var host = new GameObject("WorldMapReviewKit", typeof(RectTransform)); host.transform.SetParent(parent, false);
                var hr = (RectTransform)host.transform; hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.pivot = new Vector2(0.5f, 0.5f); hr.offsetMin = hr.offsetMax = Vector2.zero; host.AddComponent<SafeAreaOptOut>();      // CR-923: the host is the whole canvas (the realm map is full-bleed on a wide phone; it was a centred 1920 x 1080 box); the screen insets its own HUD
                var scr = MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(host.transform, MyriadOfDragons.Metagame.WorldMapServices.Gateway(), onBack);      // CC13 item 11: onBack = the Back button and the HOME icon (MT-56: the gateway of this build (real adapter, in-memory server, or the review realm)
                scr.OnMissions = onMissions;
                scr.OnRankings = onRankings;
                if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) scr.OnOverview = () => { ShowStatic = true; onChanged?.Invoke(); };      // the static 20-node map is a review-build page only
                return;
            }
            BuildStaticPage(parent, onChanged, onMissions, onRankings, true);
        }

        /// <summary>The static UX74 page. <paramref name="realmButton"/> adds the REALM plate that returns to the shared-realm map (not wanted where the page is the only map, e.g. the fallback view).</summary>
        public static void BuildStaticPage(Transform parent, Action onChanged, Action onMissions, Action onRankings, bool realmButton)
        {
            var go = new GameObject("WorldMapReviewKit", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1920f, 1080f); rt.anchoredPosition = Vector2.zero;
            Transform r = go.transform;

            Image bd = Guild3D.Piece(r, "Backdrop", K, "Backdrop_World_Clean", 0f, 0f, 1920f, 1080f);

            NodeFile file = JsonUtility.FromJson<NodeFile>(Resources.Load<TextAsset>("UI/WorldMap3DV1/node_positions_ux74").text);
            NodeRow[] nodes = file.nodes ?? new NodeRow[0];

            // short dotted routes: each node to its nearest neighbour(s) closer than 0.17 of the width
            var seen = new HashSet<string>();
            for (int i = 0; i < nodes.Length; i++)
            {
                int links = 0;
                var order = new List<int>(); for (int j = 0; j < nodes.Length; j++) if (j != i) order.Add(j);
                order.Sort((a, b) => Dist(nodes[i], nodes[a]).CompareTo(Dist(nodes[i], nodes[b])));
                foreach (int j in order)
                {
                    if (links >= 2 || Dist(nodes[i], nodes[j]) > 0.17f) break;
                    string key = Mathf.Min(i, j) + "-" + Mathf.Max(i, j);
                    links++;
                    if (!seen.Add(key)) continue;
                    Vector2 a = P(nodes[i]), b = P(nodes[j]);
                    int dots = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 16f));
                    for (int d = 1; d < dots; d++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, d / (float)dots);
                        Image dot = Guild3D.Piece(r, "Route_" + key + "_" + d, K, "Node_Available", p.x - 3f, p.y - 3f, 6f, 6f); dot.sprite = null; dot.color = new Color(0.95f, 0.92f, 0.8f, 0.9f);
                    }
                }
            }

            // nodes: icon, then the label below it (named nodes only); a label that would collide with an earlier one is dropped (earlier = higher priority)
            var labelRects = new List<Rect>();
            for (int i = 0; i < nodes.Length; i++)
            {
                NodeRow n = nodes[i];
                Vector2 c = P(n);
                if (c.x > 1480f && c.x < 1920f && c.y > 60f && c.y < 940f) continue;      // behind the detail panel
                float w = 56f, h = 56f * 246f / 232f;
                bool sel = n.name == _selected;
                Image ic = Guild3D.Piece(r, "Node_" + i, K, sel ? "Node_Selected_Castle" : Icon(n.icon_type), c.x - w * 0.5f, c.y - h * 0.5f, w, h, true);
                string cap = n.name; bool named = !string.IsNullOrEmpty(cap) && !cap.StartsWith("Unnamed");
                var btn = ic.gameObject.AddComponent<Button>(); btn.targetGraphic = ic; btn.transition = Selectable.Transition.None;
                string captured = n.name; btn.onClick.AddListener(() => { _selected = captured; onChanged?.Invoke(); });
                if (!named) continue;
                float lw = Mathf.Max(110f, cap.Length * 11f + 30f), lh = 30f;
                var lr = new Rect(Mathf.Clamp(c.x - lw * 0.5f, 8f, 1480f - lw), c.y + h * 0.5f - 2f, lw, lh);
                bool clash = false; foreach (Rect o in labelRects) if (o.Overlaps(lr)) { clash = true; break; }
                if (clash) continue;
                labelRects.Add(lr);
                Image plate = Guild3D.Piece(r, "LabelPlate_" + i, K, "Plate_NodeName_Short", lr.x, lr.y, lr.width, lr.height); plate.sprite = null; plate.color = new Color(0.03f, 0.05f, 0.09f, 0.82f);
                Text t = Guild3D.Label(plate.transform, "Label", cap, 0f, 0f, lr.width, lr.height, 20, Ivory, true);
                t.resizeTextForBestFit = false; t.fontSize = 20; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            // top tab bar
            Image bar = Guild3D.Piece(r, "TabBar", K, "Plate_Wide_Title", 0f, 0f, 1920f, 66f); bar.sprite = null; bar.color = new Color(0.02f, 0.04f, 0.07f, 0.9f);
            string[] tabs = { StringTable.T("worldmapreviewkit.missions", "MISSIONS"), StringTable.T("worldmapreviewkit.world_map", "WORLD MAP"), StringTable.T("worldmapreviewkit.rankings", "RANKINGS") };
            for (int i = 0; i < 3; i++)
            {
                Text tl = Guild3D.Label(r, "Tab_" + i, tabs[i], 810f + (i - 1) * 360f, 19f, 300f, 28f, 22, i == 1 ? Gold : Ivory, true);
                tl.resizeTextForBestFit = false; tl.fontSize = 22; tl.horizontalOverflow = HorizontalWrapMode.Overflow;
                Action go2 = i == 0 ? onMissions : i == 2 ? onRankings : null;
                if (go2 != null) { tl.raycastTarget = true; var tb = tl.gameObject.AddComponent<Button>(); tb.targetGraphic = tl; tb.transition = Selectable.Transition.None; tb.onClick.AddListener(() => go2()); }
            }

            // compass, legend, zoom
            Guild3D.Piece(r, "Compass", K, "Compass_Rose", 16f, 76f, 120f, 117f);
            Image leg = Guild3D.Piece(r, "TerritoryPlate", K, "Plate_TerritoryFuture", 24f, 770f, 330f, 170f);
            Guild3D.Label(leg.transform, "Title", StringTable.T("worldmapreviewkit.territory_layer", "TERRITORY LAYER"), 20f, 18f, 290f, 30f, 22, Gold, true);
            string[] ln = { StringTable.T("worldmapreviewkit.your_territory", "Your Territory"), StringTable.T("worldmapreviewkit.allied_territory", "Allied Territory"), StringTable.T("worldmapreviewkit.enemy_territory", "Enemy Territory"), StringTable.T("worldmapreviewkit.neutral_territory", "Neutral Territory") };
            Color[] lc = { new Color(0.3f, 0.8f, 0.4f), new Color(0.3f, 0.5f, 0.9f), new Color(0.85f, 0.3f, 0.3f), new Color(0.8f, 0.8f, 0.8f) };
            for (int i = 0; i < 4; i++)
            {
                Image sw = Guild3D.Piece(r, "Swatch_" + i, K, "Node_Available", 52f, 828f + i * 24f, 16f, 16f); sw.sprite = null; sw.color = lc[i];
                Text t = Guild3D.Label(r, "Name_" + i, ln[i], 76f, 822f + i * 24f, 250f, 26f, 18, Ivory, false, TextAnchor.MiddleLeft);
                t.resizeTextForBestFit = false; t.fontSize = 18;
            }
            string[] zt = { "+", "100%", "-" };
            for (int i = 0; i < 3; i++)
            {
                Image z = Guild3D.Piece(r, "Zoom_" + i, K, "Plate_NodeName_Short", 1500f + i * 130f, 956f, 110f, 56f); z.sprite = null; z.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);
                Guild3D.Label(z.transform, "Text", zt[i], 0f, 0f, 110f, 56f, 28, Ivory, true);
            }

            BuildDetail(r);
            if (!realmButton) return;
            Image back = Guild3D.Piece(r, "Btn_BackToRealm", K, "Button_Expand_Normal", 24f, 200f, 230f, 230f * 195f / 532f, true);
            PlateField bl = PlateTextField.Load("Button_Expand_Normal", "label", Fields);
            Text rl = Guild3D.Label(back.transform, "Text", StringTable.T("worldmapreviewkit.realm", "REALM"), bl.x0 * 230f, bl.y0 * 84f, (bl.x1 - bl.x0) * 230f, (bl.y1 - bl.y0) * 84f, 20, Ivory, true);
            rl.resizeTextForBestFit = false; rl.fontSize = 20; rl.horizontalOverflow = HorizontalWrapMode.Overflow;
            back.gameObject.AddComponent<Button>().onClick.AddListener(() => { ShowStatic = false; onChanged?.Invoke(); });
        }

        private static float Dist(NodeRow a, NodeRow b) => Vector2.Distance(new Vector2(a.x, a.y * 0.5625f), new Vector2(b.x, b.y * 0.5625f));
        private static Vector2 P(NodeRow n) => new Vector2(n.x * 1920f, n.y * 1080f);

        private static void BuildDetail(Transform r)
        {
            const float X = 1490f, Y = 74f, W = 410f, Pad = 8f;
            float ph = W * 635f / 562f;
            float rwW = W - 2f * Pad, rwH = rwW * 352f / 1427f, bw = 330f, bh = bw * 195f / 532f;
            float rwY = Y + ph + 30f, btnY = rwY + rwH + 14f, H = btnY + bh + 16f - Y;      // back plate fits its content; ends at y 828 (the zoom controls start at 956)
            Image back = Guild3D.Piece(r, "DetailBack", K, "Plate_Wide_Title", X, Y, W, H); back.sprite = null; back.color = new Color(0.03f, 0.05f, 0.09f, 0.96f);
            Image panel = Guild3D.Piece(r, "DetailPanel", K, "Panel_Detail", X, Y, W, ph);
            PlateField hw = PlateTextField.Load("Panel_Detail", "header_art", Fields);
            Sprite pic = Resources.Load<Sprite>("UI/WorldMap3DV1/pieces/Backdrop_World_Clean");
            if (pic != null)
            {
                var g = new GameObject("DetailPicture", typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(r, false);
                var gr = (RectTransform)g.transform; gr.anchorMin = gr.anchorMax = new Vector2(0f, 1f); gr.pivot = new Vector2(0f, 1f);
                gr.anchoredPosition = new Vector2(X + hw.x0 * W, -(Y + hw.y0 * ph)); gr.sizeDelta = new Vector2((hw.x1 - hw.x0) * W, (hw.y1 - hw.y0) * ph);
                RawImage ri = g.GetComponent<RawImage>(); ri.texture = pic.texture; ri.raycastTarget = false;
                ri.uvRect = new Rect(0.42f, 0.28f, 0.2f, 0.2f * (gr.sizeDelta.y / gr.sizeDelta.x) * (1920f / 1080f));
            }
            Rect Win(string f) { PlateField p = PlateTextField.Load("Panel_Detail", f, Fields); return new Rect(X + p.x0 * W, Y + p.y0 * ph, (p.x1 - p.x0) * W, (p.y1 - p.y0) * ph); }
            Rect t = Win("title"), r1 = Win("row_1"), r2 = Win("row_2"), r3 = Win("row_3");
            Text title = Guild3D.Label(r, "Title", _selected.ToUpperInvariant(), t.x, t.y, t.width, t.height, 24, Gold, true, TextAnchor.MiddleLeft);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 16;
            Text lv = Guild3D.Label(r, "Lv", StringTable.T("worldmapreviewkit.lv_8_region_node", "Lv. 8 Region Node"), r1.x, r1.y, r1.width * 0.6f, r1.height, 20, Ivory, false, TextAnchor.MiddleLeft);
            lv.resizeTextForBestFit = true; lv.resizeTextMinSize = 16; lv.resizeTextMaxSize = 20;
            Image chip = Guild3D.Piece(r, "OwnedChip", K, "Plate_NodeName_Short", r1.xMax - 110f, r1.y + 2f, 104f, r1.height - 4f); chip.sprite = null; chip.color = new Color(0.12f, 0.4f, 0.2f, 0.95f);
            Text oc = Guild3D.Label(chip.transform, "Text", StringTable.T("worldmapreviewkit.owned", "OWNED"), 0f, 0f, 104f, r1.height - 4f, 20, Ivory, true);
            oc.resizeTextForBestFit = false; oc.fontSize = 18; oc.horizontalOverflow = HorizontalWrapMode.Overflow;
            Text d = Guild3D.Label(r, "Description", StringTable.T("worldmapreviewkit.riverside_stronghold", "Riverside stronghold."), r2.x, r2.y, r2.width, r2.height, 20, Ivory, false, TextAnchor.MiddleLeft);
            d.horizontalOverflow = HorizontalWrapMode.Wrap; d.resizeTextForBestFit = true; d.resizeTextMinSize = 16; d.resizeTextMaxSize = 20;
            Guild3D.Label(r, "RequirementCaption", StringTable.T("worldmapreviewkit.requirement", "REQUIREMENT"), r3.x, r3.y - 22f, r3.width, 20f, 16, Gold, true, TextAnchor.MiddleLeft).resizeTextForBestFit = false;
            Text rq = Guild3D.Label(r, "Requirement", StringTable.T("worldmapreviewkit.clear_nearby_patrols_3_3", "Clear nearby patrols (3/3)"), r3.x, r3.y, r3.width, r3.height, 20, Ivory, false, TextAnchor.MiddleLeft);
            rq.resizeTextForBestFit = true; rq.resizeTextMinSize = 16; rq.resizeTextMaxSize = 20;

            Text rc = Guild3D.Label(r, "RewardsCaption", StringTable.T("worldmapreviewkit.rewards", "REWARDS"), X + 20f, rwY - 26f, W - 40f, 22f, 16, Gold, true, TextAnchor.MiddleLeft); rc.resizeTextForBestFit = false; rc.fontSize = 18;
            Image rw = Guild3D.Piece(r, "Rewards", K, "Row_Rewards_Blank", X + Pad, rwY, rwW, rwH);
            string[] rk = { "EXP", "GOLD", "CHEST", "GEM" }, rv = { "+500", "+1,200", "+2", "+1" };
            Color[] rcol = { new Color(0.25f, 0.55f, 1f), new Color(1f, 0.8f, 0.25f), new Color(0.45f, 0.6f, 0.85f), new Color(0.7f, 0.35f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                PlateField wf = PlateTextField.Load("Row_Rewards_Blank", "well_" + (i + 1), Fields);
                float wx = X + Pad + wf.x0 * rwW, wy = rwY + wf.y0 * rwH, ww = (wf.x1 - wf.x0) * rwW, wh = (wf.y1 - wf.y0) * rwH;
                float isz = Mathf.Min(ww - 10f, wh * 0.58f);      // the icon fills the upper part of the well, the amount sits in the lower part
                Sprite coin = rk[i] == "GOLD" ? GuildKit.CurrencySprite("Gold", 64f) : null;
                Image ic = Guild3D.Piece(r, "RewardIcon_" + i, K, "Plate_Wide_Title", wx + (ww - isz) * 0.5f, wy + 4f, isz, isz); ic.raycastTarget = false;
                if (coin != null) { ic.sprite = coin; ic.color = Color.white; ic.preserveAspect = true; }
                else { ic.sprite = ArcaneUiSprites.Disc(); ic.color = rcol[i]; ic.preserveAspect = true; Text tag = Guild3D.Label(ic.transform, "Tag", rk[i].Length > 3 ? rk[i].Substring(0, 1) : rk[i], 0f, 0f, isz, isz, 16, Color.white, true); tag.resizeTextForBestFit = true; tag.resizeTextMinSize = 10; tag.resizeTextMaxSize = 16; }
                Text v = Guild3D.Label(r, "RewardValue_" + i, rv[i], wx - 4f, wy + 4f + isz, ww + 8f, wh - isz - 6f, 16, Ivory, true); v.resizeTextForBestFit = false; v.fontSize = 16; v.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            Guild3D.Piece(r, "Btn_Expand", K, "Button_Expand_Normal", X + (W - bw) * 0.5f, btnY, bw, bh);
            PlateField bl = PlateTextField.Load("Button_Expand_Normal", "label", Fields);
            Text et = Guild3D.Label(r, "ExpandLabel", StringTable.T("worldmapreviewkit.expand", "EXPAND"), X + (W - bw) * 0.5f + bl.x0 * bw, btnY + bl.y0 * bh, (bl.x1 - bl.x0) * bw, (bl.y1 - bl.y0) * bh, 22, Ivory, true);
            et.resizeTextForBestFit = false; et.fontSize = 22; et.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
    }
}