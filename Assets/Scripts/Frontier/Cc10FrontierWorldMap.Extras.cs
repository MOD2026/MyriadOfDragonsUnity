using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>CR-147 (d): the read-only additions to the approved UX74 World Map: a fog veil on unexplored nodes, a minimap and a node list. All from <see cref="Cc10WorldMapReadModel"/> (server fields only); none of it mutates anything.</summary>
    public sealed partial class Cc10FrontierPresenter
    {
        private bool _mapNodeListOpen;
        private const float FrameW = 420f, FrameH = 77f, MiniW = 370f, MiniH = 54f, ListRowW = 380f, ListRowH = 90f;      // CR-162: Frame_Minimap (866:159) and Row_Node_Normal (505:119) at their own ratios
        private const int ListMaxRows = 4;

        private void BuildMapExtras(Transform view, Cc10FrontierSnapshot snap)
        {
            // ---- minimap (top right of the map): every node at its server position, and the frame of what the viewport shows
            Image miniFrame = GuildKit.Panel(view, "MinimapFrame", MapW - FrameW - 16f, 12f, FrameW, FrameH, false);
            WorldMap3D.Skin(miniFrame, "Frame_Minimap");
            Rect mc = WorldMap3D.Field("Frame_Minimap", "content", FrameW, FrameH);
            var miniGo = new GameObject("Minimap", typeof(RectTransform), typeof(Image)); miniGo.transform.SetParent(miniFrame.transform, false);
            GuildKit.Place((RectTransform)miniGo.transform, mc.x, mc.y, mc.width, mc.height);
            Image mini = miniGo.GetComponent<Image>(); mini.color = new Color(0f, 0f, 0f, 0f); mini.raycastTarget = false;
            foreach (Cc10WorldMapReadModel.MinimapDot d in Cc10WorldMapReadModel.MinimapDots(snap.nodes))
            {
                var dot = new GameObject("Dot_" + d.NodeId, typeof(RectTransform), typeof(Image)); dot.transform.SetParent(mini.transform, false);
                GuildKit.Place((RectTransform)dot.transform, d.Norm.x * (mc.width - 12f) + 2f, d.Norm.y * (mc.height - 12f) + 2f, 8f, 8f);
                Image di = dot.GetComponent<Image>(); di.raycastTarget = false;
                di.color = d.Fog == Cc10NodeFog.Owned ? new Color(1f, 0.85f, 0.35f) : d.Fog == Cc10NodeFog.Discovered ? new Color(0.55f, 0.8f, 1f) : d.Fog == Cc10NodeFog.Reachable ? new Color(0.85f, 0.9f, 0.85f) : new Color(0.35f, 0.38f, 0.42f);
            }
            Rect vp = Cc10WorldMapReadModel.MinimapViewport(_worldMapPanX, _worldMapPanY, _worldMapScale, MapW, MapH);
            var frame = new GameObject("ViewFrame", typeof(RectTransform), typeof(Image), typeof(Outline)); frame.transform.SetParent(mini.transform, false);
            GuildKit.Place((RectTransform)frame.transform, vp.xMin * mc.width, vp.yMin * mc.height, Mathf.Max(6f, vp.width * mc.width), Mathf.Max(6f, vp.height * mc.height));
            Image fi = frame.GetComponent<Image>(); fi.color = new Color(1f, 1f, 1f, 0.03f); fi.raycastTarget = false;
            Outline fo = frame.GetComponent<Outline>(); fo.effectColor = new Color(1f, 0.9f, 0.6f, 0.9f); fo.effectDistance = new Vector2(1.5f, -1.5f);

            if (UseSandboxWorldMap) return;      // WORLDMAP: the closed-beta map has the minimap only

            // ---- node list (top left): a toggle with the count, then the first rows; a row selects the node and centres the map on it
            Image toggle = GuildKit.Row(view, "NodeListToggle", 12f, 12f, ListRowW, ListRowH, _mapNodeListOpen, true);
            WorldMap3D.Skin(toggle, _mapNodeListOpen ? "Row_Node_Selected" : "Row_Node_Normal", true);
            Rect tl = WorldMap3D.Field(_mapNodeListOpen ? "Row_Node_Selected" : "Row_Node_Normal", "label", ListRowW, ListRowH);
            SelectableCell(toggle, () => { _mapNodeListOpen = !_mapNodeListOpen; Render(); });
            GuildKit.Label(toggle.transform, "Text", (_mapNodeListOpen ? "HIDE NODES  " : "NODES  ") + snap.nodes.Length, tl.x, tl.y, tl.width, tl.height, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            if (!_mapNodeListOpen) return;
            Image panel = GuildKit.Panel(view, "NodeList", 12f, 12f + ListRowH + 4f, ListRowW, 44f + ListMaxRows * (ListRowH + 4f) + 40f, true);
            panel.sprite = null; panel.color = new Color(0.02f, 0.04f, 0.08f, 0.80f);      // a plain scrim behind the kit rows
            for (int i = panel.transform.childCount - 1; i >= 0; i--) DestroyImmediate(panel.transform.GetChild(i).gameObject);
            GuildKit.Label(panel.transform, StringTable.T("cc10frontierworldmap_extras.summary", "Summary"), Cc10WorldMapReadModel.Summary(snap.nodes), 12f, 4f, ListRowW - 24f, 36f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            List<Cc10WorldMapReadModel.NodeListEntry> entries = Cc10WorldMapReadModel.NodeList(snap.nodes);
            for (int i = 0; i < entries.Count && i < ListMaxRows; i++)
            {
                Cc10WorldMapReadModel.NodeListEntry e = entries[i]; string id = e.NodeId;
                bool sel = id == _mapSelectedNodeId;
                string rowPiece = sel ? "Row_Node_Selected" : "Row_Node_Normal";
                Image row = GuildKit.Row(panel.transform, "NodeRow_" + id, 0f, 44f + i * (ListRowH + 4f), ListRowW, ListRowH, sel, true);
                WorldMap3D.Skin(row, rowPiece, true);
                SelectableCell(row, () =>
                {
                    _mapSelectedNodeId = id;
                    Cc10MapNodeDto n = snap.nodes.FirstOrDefault(x => x.nodeId == id);
                    if (n != null) (_worldMapPanX, _worldMapPanY) = Cc10WorldMapReadModel.PanToCentre(n.layoutX, n.layoutY, _worldMapScale, MapW, MapH);
                    Render();
                });
                Rect rl = WorldMap3D.Field(rowPiece, "label", ListRowW, ListRowH);
                // the row's one label field: the node name and its fog state, one line each (the icon window carries the state's own node piece)
                GuildKit.Label(row.transform, "Name", e.Title, rl.x, rl.y - 8f, rl.width, rl.height * 0.5f + 8f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
                GuildKit.Label(row.transform, "State", Cc10WorldMapReadModel.FogLabel(e.Fog), rl.x, rl.y + rl.height * 0.5f, rl.width, rl.height * 0.5f + 8f, 22, TextAnchor.MiddleLeft, e.Fog == Cc10NodeFog.Fogged ? new Color(0.6f, 0.62f, 0.66f) : GuildKit.Gold);
                Rect ic = WorldMap3D.Field(rowPiece, "icon_window", ListRowW, ListRowH);
                Cc10MapNodeDto en = snap.nodes.FirstOrDefault(x => x.nodeId == id);
                Sprite nodeIcon = en != null ? WorldMap3D.NodePiece(en, false) : null;
                if (nodeIcon != null)
                {
                    var ig = new GameObject("NodeIcon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(row.transform, false);
                    GuildKit.Place((RectTransform)ig.transform, ic.x, ic.y, ic.width, ic.height);
                    Image ii = ig.GetComponent<Image>(); ii.sprite = nodeIcon; ii.preserveAspect = true; ii.raycastTarget = false;
                }
            }
            if (entries.Count > ListMaxRows)
                GuildKit.Label(panel.transform, "More", "+" + (entries.Count - ListMaxRows) + " more: tap a marker", 12f, 44f + ListMaxRows * (ListRowH + 4f), ListRowW - 24f, 36f, 22, TextAnchor.MiddleLeft, new Color(0.75f, 0.77f, 0.8f));
        }

        /// <summary>The fog veil on an unexplored node (not discovered, not reachable): a dark soft disc over its marker; owned, discovered and reachable nodes are untouched.</summary>
        private static void AddFogVeil(GameObject marker, Cc10MapNodeDto node)
        {
            if (marker == null || Cc10WorldMapReadModel.FogOf(node) != Cc10NodeFog.Fogged) return;
            var veil = new GameObject("FogVeil", typeof(RectTransform), typeof(Image)); veil.transform.SetParent(marker.transform, false);
            var rt = (RectTransform)veil.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(120f, 120f); rt.anchoredPosition = Vector2.zero;
            Image im = veil.GetComponent<Image>(); Sprite fog = WorldMap3D.Piece("Fog_Veil");      // CR-162: the kit's fog veil (the soft disc stays only as the fallback)
            im.sprite = fog != null ? fog : CombatFx.Glow(); im.color = fog != null ? Color.white : new Color(0.02f, 0.03f, 0.05f, 0.7f); im.raycastTarget = false;
            if (fog != null) rt.sizeDelta = new Vector2(150f, 74f);
        }
    }
}
