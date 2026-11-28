using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Drag to pan and wheel to zoom for the World Map viewport (presentation only; the presenter clamps to the realm bounds).</summary>
    public sealed class Cc10MapPanZoom : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public Action<Vector2> OnPan;
        public Action<float> OnZoom;
        public void OnDrag(PointerEventData e) => OnPan?.Invoke(e.delta);
        public void OnScroll(PointerEventData e) => OnZoom?.Invoke(e.scrollDelta.y);
    }

    /// <summary>UX74 World Map: a pannable, zoomable map with selectable nodes, NPC spot markers, a Territory layer and a node detail panel. Real data only:
    /// the server's nodes (layoutX / layoutY), spots, phases and contest districts, the approved CC10 world art, and the existing handlers (DiscoverNode,
    /// ExpandNode - the only territory mutation - and the Territory view). It draws only for an online, enabled snapshot with nodes; every other state keeps
    /// the shell's own banner and rows (fail-closed). No player-placeable bases.</summary>
    public sealed partial class Cc10FrontierPresenter
    {
        private const float MapX = 0f, MapY = 152f, MapW = 1488f, MapH = 928f;
        private const float MapMaxScale = 2.0f;
        private string _mapSelectedNodeId;
        private bool _mapTerritoryLayer = true;
        private bool _mapScaleInitialised;

        private static float MapMinScale => Mathf.Max(MapW / Cc10WorldMapLayout.WorldWidth, MapH / Cc10WorldMapLayout.WorldHeight);

        private static string NodeTitle(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return string.Empty;
            string[] parts = nodeId.Replace('-', '_').Split('_');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(" ", parts);
        }

        private bool RenderWorldMapScreen(Cc10SectionVm vm)
        {
            if (MyriadOfDragons.Metagame.WorldMapServices.UseRealmScreen)      // MT-56: the realm map reads the gateway (real adapter, in-memory server or review realm), not the Cc10 snapshot
            {
                EnsureBoardRoot();
                MyriadOfDragons.UI.WorldMapReviewKit.Build(_boardRoot, () => Render(), () => SelectSection(Cc10SystemId.Missions), () => SelectSection(Cc10SystemId.IndividualRankings), () => HandleBack());      // CC13 item 11: Back / HOME return to the Empire home through the shell's own exit
                return true;
            }
            bool sandboxMap = UseSandboxWorldMap;      // WORLDMAP: the closed-beta map: nodes from the player's own progress, no network
            Cc10FrontierSnapshot snap = sandboxMap ? BuildSandboxSnapshot() : (_client != null ? _client.Snapshot : null);
            if (snap == null || snap.nodes == null || snap.nodes.Length == 0)
            {
                EnsureBoardRoot();
                GuildKit.Label(_boardRoot, "WorldMapEmpty", StringTable.T("sandbox.world_map.empty", "No nodes to show."), 480f, 470f, 960f, 80f, 28, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
                return true;
            }
            if (!sandboxMap && (_client.Connection != Cc10Connection.Online || _client.IsSystemDisabled(Cc10SystemId.WorldMap))) return false;
            EnsureBoardRoot();

            if (!_mapScaleInitialised) { _worldMapScale = MapMinScale; _worldMapPanX = 0f; _worldMapPanY = 0f; _mapScaleInitialised = true; }
            _worldMapScale = Mathf.Clamp(_worldMapScale, MapMinScale, MapMaxScale);
            (_worldMapPanX, _worldMapPanY) = Cc10WorldMapLayout.ClampPan(_worldMapPanX, _worldMapPanY, _worldMapScale, MapW, MapH);

            // ---- the viewport
            var viewGo = new GameObject("MapView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(Cc10MapPanZoom));
            viewGo.transform.SetParent(_boardRoot, false);
            GuildKit.Place((RectTransform)viewGo.transform, MapX, MapY, MapW, MapH);
            Image viewImg = viewGo.GetComponent<Image>();
            Sprite ground = WorldMap3D.GroundTile();
            viewImg.sprite = ground;
            viewImg.type = Image.Type.Tiled;
            viewImg.color = ground != null ? Color.white : new Color(0.03f, 0.04f, 0.06f, 1f);
            viewImg.raycastTarget = true;
            var pz = viewGo.GetComponent<Cc10MapPanZoom>();
            pz.OnPan = d => MapPan(d);
            pz.OnZoom = dy => { if (Mathf.Abs(dy) > 0.01f) MapZoom(dy > 0f ? 1.12f : 1f / 1.12f); };

            _worldMapTerrain = new GameObject("Terrain", typeof(RectTransform)).GetComponent<RectTransform>();
            _worldMapTerrain.SetParent(viewGo.transform, false);
            _worldMapTerrain.anchorMin = new Vector2(0f, 1f); _worldMapTerrain.anchorMax = new Vector2(0f, 1f); _worldMapTerrain.pivot = new Vector2(0f, 1f);
            bool reduced = MotionPolicy.ReduceMotion;
            Image cleanBackdrop = AddWorldMapLayer("Backdrop_WorldClean", "UI/WorldMap3DV1/pieces/" + (reduced ? "Backdrop_World_Clean_ReducedMotion" : "Backdrop_World_Clean"));
            if (cleanBackdrop != null) cleanBackdrop.color = new Color(1f, 1f, 1f, sandboxMap ? 1f : 0.86f);
            if (sandboxMap) BuildSandboxTerrainDecor(); else BuildWorldMapKitAtmosphere();

            var markersGo = new GameObject("Markers", typeof(RectTransform));
            markersGo.transform.SetParent(viewGo.transform, false);
            var markersRt = (RectTransform)markersGo.transform;
            markersRt.anchorMin = Vector2.zero; markersRt.anchorMax = Vector2.one; markersRt.offsetMin = markersRt.offsetMax = Vector2.zero;
            _worldMapMarkers = markersRt;
            if (sandboxMap) BuildSandboxMarkers();
            else { BuildMapMarkers(snap); if (_mapTerritoryLayer) RenderContestDistrictMarkers(snap); }
            ApplyWorldMapTransform();

            BuildMapOverlay(viewGo.transform, snap);
            BuildMapExtras(viewGo.transform, snap);      // CR-147 (d): minimap + node list (read-only)
            if (sandboxMap) BuildSandboxDetail(); else BuildMapDetail(snap);
            return true;
        }

        private void MapPan(Vector2 screenDelta)
        {
            float k = Root != null && Root.lossyScale.x > 0.0001f ? 1f / Root.lossyScale.x : 1f;
            _worldMapPanX += screenDelta.x * k; _worldMapPanY -= screenDelta.y * k;
            (_worldMapPanX, _worldMapPanY) = Cc10WorldMapLayout.ClampPan(_worldMapPanX, _worldMapPanY, _worldMapScale, MapW, MapH);
            ApplyWorldMapTransform();
        }

        private void MapZoom(float factor)
        {
            float old = _worldMapScale;
            _worldMapScale = Mathf.Clamp(old * factor, MapMinScale, MapMaxScale);
            // zoom about the viewport centre
            float cx = MapW * 0.5f, cy = MapH * 0.5f;
            float wx = (cx - _worldMapPanX) / old, wy = (cy - _worldMapPanY) / old;
            _worldMapPanX = cx - wx * _worldMapScale; _worldMapPanY = cy - wy * _worldMapScale;
            (_worldMapPanX, _worldMapPanY) = Cc10WorldMapLayout.ClampPan(_worldMapPanX, _worldMapPanY, _worldMapScale, MapW, MapH);
            ApplyWorldMapTransform();
            Render(); // refreshes the zoom label
        }

        private static string SpotPiece(string missionType) =>
            missionType == Cc10MissionType.RelicRescue ? "Marker_Hotspot_Relic" : missionType == Cc10MissionType.VeinConvoy ? "Marker_Hotspot_Convoy" : "Marker_Hotspot_Patrol";

        private void BuildMapMarkers(Cc10FrontierSnapshot snap)
        {
            foreach (Cc10MapNodeDto node in snap.nodes)
            {
                (float wx, float wy) = Cc10WorldMapLayout.WorldPositionForNode(node);
                string id = node.nodeId;
                Sprite kitNode = WorldMap3D.NodePiece(node, node.nodeId == _mapSelectedNodeId);      // the WorldMap3DV1 node pieces: locked, available, owned / cleared, contest, selected
                GameObject marker = CreateWorldMapMarker("Node_" + node.nodeId, wx, wy, kitNode, () => { _mapSelectedNodeId = id; Render(); });
                AddFogVeil(marker, node);      // CR-147 (d): unexplored nodes are veiled
                AttachMarkerPiece(marker, node.owned ? "Marker_Base_Own" : node.isContestDistrict ? "Marker_Enclave_Corner" : "Marker_Level_Badge");
                // name plate under the marker
                Text label = GuildKit.Label(marker.transform, "Name", NodeTitle(node.nodeId), -60f, 54f, 176f, 30f, 22, TextAnchor.UpperCenter, GuildKit.Ivory, true);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                UISharedFoundation.ApplyTextShadow(label);
            }
            foreach (Cc10NpcSpotDto spot in snap.spots ?? Array.Empty<Cc10NpcSpotDto>())
            {
                (float wx, float wy) = Cc10WorldMapLayout.WorldPositionFor(spot.spotId);
                string key = spot.status == Cc10SpotStatus.Available || string.IsNullOrEmpty(spot.boundMissionId) ? "assign:" + spot.spotId : spot.boundMissionId;
                GameObject spotMarker = CreateWorldMapMarker("Spot_" + spot.spotId, wx, wy, WorldMap3D.Piece(SpotPiece(spot.missionType)),
                    () => { _pendingMissionKey = key; SelectSection(Cc10SystemId.Missions); });
                AttachMarkerPiece(spotMarker, spot.missionType == Cc10MissionType.VeinConvoy ? "Marker_Cargo_Squad" : spot.missionType == Cc10MissionType.RelicRescue ? "Marker_Raider" : "Marker_ScoutCamp");
            }
        }

        private void BuildMapOverlay(Transform view, Cc10FrontierSnapshot snap)
        {
            Image compass = GuildKit.Panel(view, "CompassRose", MapW - 205f, MapH - 270f, 140f, 140f, false);
            WorldMap3D.SkinAspect(compass, "Compass_Rose");
            if (!UseSandboxWorldMap)
            {
            Image coordinates = GuildKit.Panel(view, "Coordinates", MapW - 246f, MapH - 82f, 222f, 52f, false);
            WorldMap3D.SkinAspect(coordinates, "Chip_Coordinates");
            Text coordText = GuildKit.Label(coordinates.transform, "Text", "REALM MAP", 18f, 8f, 186f, 32f, 18, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
            {   // CR-652: the plate is re-sized by SkinAspect, which left this label's stretch offsets at (18,-46)/(-18,-14) = 84 px tall, below the 52 px plate ([TEXTFIT] outside plate). Pin it inside the plate: fill with an 18 / 6 inset, 18 px (the floor), one line
                RectTransform ct = coordText.rectTransform; ct.anchorMin = Vector2.zero; ct.anchorMax = Vector2.one; ct.offsetMin = new Vector2(18f, 6f); ct.offsetMax = new Vector2(-18f, -6f);
                coordText.resizeTextForBestFit = false; coordText.fontSize = 18; coordText.horizontalOverflow = HorizontalWrapMode.Overflow; coordText.verticalOverflow = VerticalWrapMode.Overflow; coordText.alignment = TextAnchor.MiddleCenter;
            }
            // TERRITORY LAYER panel (bottom-left): the layer toggle, its legend (from what the data carries) and the Territory view
            // CR-162: TERRITORY LAYER on Plate_TerritoryFuture (360x171: title, the layer toggle and the Territory button inside its measured field) and the legend on Plate_Legend (360x92) beneath it
            const float PlateW = 300f, PlateH = 142f, LegendW = 300f, LegendH = 77f;      // CR-171: narrower, so a node label near the corner is not under it
            float plateY = MapH - 12f - 28f - LegendH - 6f - PlateH;
            Image layer = GuildKit.Panel(view, "TerritoryLayer", 12f, plateY, PlateW, PlateH, true);
            WorldMap3D.Skin(layer, "Plate_TerritoryFuture", true);
            Rect lf = WorldMap3D.Field("Plate_TerritoryFuture", "label", PlateW, PlateH);
            GuildKit.Label(layer.transform, "Title", "TERRITORY LAYER", lf.x, lf.y, lf.width, 30f, 24, TextAnchor.MiddleCenter, GuildKit.Gold, true);
            Image toggle = GuildKit.Row(layer.transform, "Toggle", lf.x, lf.y + 31f, lf.width, 34f, _mapTerritoryLayer, true);
            WorldMap3D.SkinAspect(toggle, _mapTerritoryLayer ? "Layer_Toggle_On" : "Layer_Toggle_Off", true);
            SelectableCell(toggle, () => { _mapTerritoryLayer = !_mapTerritoryLayer; Render(); });
            GuildKit.StatusIcon(toggle.transform, "Check", _mapTerritoryLayer ? "GM_StatusIcon_Active" : "GM_StatusIcon_Archived", 2f, 2f, 30f);
            GuildKit.Label(toggle.transform, "Text", _mapTerritoryLayer ? "Layer shown" : "Layer hidden", 38f, 0f, lf.width - 42f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            Cc10FrontierPresenter self = this;
            RingButton(layer.transform, "Btn_OpenTerritory", "TERRITORY", lf.x, lf.y + 67f, lf.width, 34f, false, true, () => self.OpenTerritoryFromWorldMap());
            // Plate_Legend is a strip of four swatch rings (green / blue / red / white); the four names sit under their ring (UX74: Your / Allied / Enemy / Neutral territory)
            Image legend = GuildKit.Panel(view, "Legend", 12f, MapH - 12f - 28f - LegendH, LegendW, LegendH, false);
            WorldMap3D.Skin(legend, "Plate_Legend");
            string[] legendNames = { "Yours", "Ally", "Foe", "Free" };
            float[] legendX = { 0.17f, 0.38f, 0.61f, 0.83f };
            for (int li = 0; li < 4; li++)
                GuildKit.Label(view, "Legend_" + legendNames[li], legendNames[li], 12f + legendX[li] * LegendW - 45f, MapH - 12f - 28f + 2f, 90f, 26f, 22, TextAnchor.MiddleCenter, GuildKit.Ivory);

            }
            else BuildSandboxLegend(view);      // WORLDMAP: the closed beta's legend (no realm-coordinate chip, no guild territory button)

            // zoom controls (CR-171): in the right column under the detail panel, clear of the map edge and of the legend
            const float ZY = 140f + 800f + 24f;
            Image zoomBack = GuildKit.Panel(_boardRoot, "ZoomBacking", 1500f, ZY - 10f, 372f, 84f, false);      // an opaque plate behind the three controls
            zoomBack.sprite = null; zoomBack.color = new Color(0.03f, 0.05f, 0.09f, 1f); for (int zi = zoomBack.transform.childCount - 1; zi >= 0; zi--) DestroyImmediate(zoomBack.transform.GetChild(zi).gameObject);
            RingButton(_boardRoot, "Btn_ZoomIn", "+", 1500f + 40f, ZY, 64f, 64f, false, _worldMapScale < MapMaxScale - 0.01f, () => MapZoom(1.25f));
            GuildKit.Label(_boardRoot, "ZoomPercent", Mathf.RoundToInt(_worldMapScale / MapMinScale * 100f) + "%", 1500f + 134f, ZY + 12f, 104f, 40f, 22, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
            RingButton(_boardRoot, "Btn_ZoomOut", "-", 1500f + 268f, ZY, 64f, 64f, false, _worldMapScale > MapMinScale + 0.01f, () => MapZoom(1f / 1.25f));
        }

        private void BuildMapDetail(Cc10FrontierSnapshot snap)
        {
            const float DX = 1500f, DY = 140f, DW = 372f, PH = 420f;      // PH: Panel_Detail at its own 562:635 ratio over the panel's width
            Cc10MapNodeDto node = snap.nodes.FirstOrDefault(n => n.nodeId == _mapSelectedNodeId);
            // CR-171: nothing selected = one small opaque plate with the hint (no empty rows); a selected node gets the full panel, opaque for its whole height
            float DH = node == null ? 96f : 800f;
            Image panel = GuildKit.Panel(_boardRoot, "NodeDetail", DX, DY, DW, DH);
            panel.sprite = null; panel.color = new Color(0.03f, 0.05f, 0.09f, 1f);
            for (int i = panel.transform.childCount - 1; i >= 0; i--) DestroyImmediate(panel.transform.GetChild(i).gameObject);
            if (node == null)
            {
                Image hp = GuildKit.Panel(panel.transform, "HintPlate", 0f, 0f, DW, DH, false);
                WorldMap3D.Skin(hp, "Row_Node_Normal");
                Rect hl = WorldMap3D.Field("Row_Node_Normal", "label", DW, DH);
                GuildKit.Label(hp.transform, "Hint", "Select a node on the map.", hl.x, hl.y, hl.width, hl.height, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
                return;
            }
            Image head = GuildKit.Panel(panel.transform, "DetailPlate", 0f, 0f, DW, PH, false);
            WorldMap3D.Skin(head, "Panel_Detail");
            bool adjacent = Cc10WorldMapLayout.IsAdjacentToOwned(snap.nodes, node.nodeId);
            string state = node.owned ? (node.expanded ? "EXPANDED" : "OWNED") : !node.phaseUnlocked ? "LOCKED" : node.discovered ? "DISCOVERED" : node.available ? "AVAILABLE" : "UNDISCOVERED";
            Cc10PhaseDto phase = snap.phases != null ? snap.phases.FirstOrDefault(p => p.phase == node.phase) : null;
            string phaseLine = node.phaseUnlocked ? "Phase unlocked"
                : phase != null ? "Needs Tavern Lv " + phase.requiredTavernLevel + (phase.requiredCampaignChapter > 0 ? " and Campaign chapter " + phase.requiredCampaignChapter : string.Empty) : "Phase locked";
            // the plate's measured fields: title, then three rows (state, region / phase, requirement)
            Rect tf = WorldMap3D.Field("Panel_Detail", "title", DW, PH), r1 = WorldMap3D.Field("Panel_Detail", "row_1", DW, PH), r2 = WorldMap3D.Field("Panel_Detail", "row_2", DW, PH), r3 = WorldMap3D.Field("Panel_Detail", "row_3", DW, PH);
            GuildKit.Label(head.transform, "State", state, r1.x, r1.y, r1.width, r1.height, 22, TextAnchor.MiddleLeft, node.owned ? GuildKit.Gold : GuildKit.Ivory, true);
            GuildKit.Label(head.transform, "RequirementCaption", "REQUIREMENT", r3.x, r3.y - 24f, r3.width, 24f, 18, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            string where = (!string.IsNullOrEmpty(node.regionId) ? NodeTitle(node.regionId) + "  -  " : string.Empty) + "Phase " + node.phase;
            GuildKit.Label(head.transform, "Region", where, r2.x, r2.y, r2.width, r2.height, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            GuildKit.Label(head.transform, "PhaseLine", phaseLine, r3.x, r3.y, r3.width, r3.height, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            float y = PH + 10f;
            Image titlePlate = GuildKit.Panel(panel.transform, "WideTitle", 12f, 8f, DW - 24f, 62f, false);
            WorldMap3D.Skin(titlePlate, "Plate_Wide_Title");
            GuildKit.Label(titlePlate.transform, "TitleText", NodeTitle(node.nodeId), 20f, 10f, DW - 64f, 40f, 22, TextAnchor.MiddleCenter, GuildKit.Gold, true);
            Image rewards = GuildKit.Row(panel.transform, "Rewards", 12f, y, DW - 24f, 82f, false, false);
            WorldMap3D.Skin(rewards, "Row_Rewards_Blank");
            GuildKit.Label(panel.transform, "RewardsLabel", "REWARDS", 18f, y - 26f, DW - 36f, 22f, 18, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            Cc10MapRewardDto[] payload = node.rewards ?? Array.Empty<Cc10MapRewardDto>();
            Rect[] wells = { WorldMap3D.Field("Row_Rewards_Blank", "well_1", DW - 24f, 82f), WorldMap3D.Field("Row_Rewards_Blank", "well_2", DW - 24f, 82f), WorldMap3D.Field("Row_Rewards_Blank", "well_3", DW - 24f, 82f), WorldMap3D.Field("Row_Rewards_Blank", "well_4", DW - 24f, 82f) };
            for (int i = 0; i < Mathf.Min(payload.Length, wells.Length); i++)
            {
                // in the panel's own px: the rewards row sits at (12, y); each well is a rect of that row. The well holds the icon (Gold) or the kind's first letters, the amount sits under it inside the row.
                Rect w = wells[i];
                string kind = payload[i].kind ?? string.Empty;
                Sprite coin = kind == "GOLD" ? GuildKit.CurrencySprite("Gold", 40f) : null;
                if (coin != null)
                {
                    Image ci = GuildKit.Icon(panel.transform, "RewardIcon_" + i, coin, 12f + w.x + 4f, y + w.y + 2f, w.width - 8f, w.height - 4f);
                    ci.raycastTarget = false;
                }
                else
                {
                    Text kt = GuildKit.Label(panel.transform, "RewardKind_" + i, kind.Length > 3 ? kind.Substring(0, 3) : kind, 12f + w.x - 10f, y + w.y, w.width + 20f, w.height, 18, TextAnchor.MiddleCenter, GuildKit.Gold, true);
                    kt.horizontalOverflow = HorizontalWrapMode.Overflow; kt.verticalOverflow = VerticalWrapMode.Overflow;
                }
                Text rt = GuildKit.Label(panel.transform, "Reward_" + i, "+" + payload[i].amount.ToString("N0"), 12f + w.x - 14f, y + 60f, w.width + 28f, 24f, 18, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
                rt.horizontalOverflow = HorizontalWrapMode.Overflow; rt.verticalOverflow = VerticalWrapMode.Overflow;
            }
            y += 88f;
            if (!string.IsNullOrEmpty(node.encounterBand)) { GuildKit.Label(panel.transform, "Band", "Encounter band: " + node.encounterBand, 20f, y, DW - 40f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory); y += 36f; }
            if (node.isContestDistrict) { GuildKit.Label(panel.transform, "Contest", "Contest district", 20f, y, DW - 40f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Gold); y += 36f; }
            if (!node.owned)
            {
                GuildKit.StatusIcon(panel.transform, "AdjIcon", adjacent ? "GM_StatusIcon_Active" : "GM_StatusIcon_Archived", 16f, y + 2f, 30f);
                GuildKit.Label(panel.transform, "AdjLine", adjacent ? "Next to your territory" : "Not next to your territory", 54f, y, DW - 70f, 34f, 22, TextAnchor.UpperLeft, GuildKit.Ivory); y += 44f;
            }

            // NPC spots on this node: each opens its mission row (Row_Node_Normal at its own 505:119 ratio)
            var spots = (snap.spots ?? Array.Empty<Cc10NpcSpotDto>()).Where(s => s.nodeId == node.nodeId).ToList();
            if (spots.Count > 0)
            {
                GuildKit.Label(panel.transform, "SpotsCaption", "NPC SPOTS", 20f, y, DW - 40f, 34f, 22, TextAnchor.MiddleLeft, Muted, true); y += 38f;
                float rowH = (DW - 28f) * 119f / 505f;
                foreach (Cc10NpcSpotDto spot in spots.Take(3))
                {
                    string key = spot.status == Cc10SpotStatus.Available || string.IsNullOrEmpty(spot.boundMissionId) ? "assign:" + spot.spotId : spot.boundMissionId;
                    Image row = GuildKit.Row(panel.transform, "Spot_" + spot.spotId, 14f, y, DW - 28f, rowH, false, true);
                    WorldMap3D.Skin(row, "Row_Node_Normal", true);
                    SelectableCell(row, () => { _pendingMissionKey = key; SelectSection(Cc10SystemId.Missions); });
                    Rect lab = WorldMap3D.Field("Row_Node_Normal", "label", DW - 28f, rowH);
                    GuildKit.Label(row.transform, "Text", Cc10ViewModels.MissionTitle(spot.missionType), lab.x, lab.y, lab.width, lab.height, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
                    y += rowH + 6f;
                }
            }

            // action: DISCOVER / EXPAND (ExpandNode is the only territory mutation); the server stays authoritative. (No WorldMap3DV1 button piece yet: the ring button stays, listed for UX.)
            if (!node.owned)
            {
                bool expand = node.discovered;
                bool enabled = node.phaseUnlocked && (expand ? adjacent : node.available);
                Cc10MapNodeDto captured = node;
                RingButton(panel.transform, "Btn_NodeAction", expand ? "EXPAND" : "DISCOVER", 14f, DH - 86f, DW - 28f, 72f, true, enabled, () => RunWorldMapNodeAction(captured, adjacent));
                Image action = panel.transform.Find("Btn_NodeAction")?.GetComponent<Image>();
                if (action != null)
                {
                    string buttonPiece = expand ? (enabled ? "Button_Expand_Normal" : "Button_Expand_Disabled") : (enabled ? "Button_Discover_Normal" : "Button_Discover_Disabled");
                    WorldMap3D.SkinAspect(action, buttonPiece, true);
                    Button actionButton = action.GetComponent<Button>();
                    if (actionButton != null)
                    {
                        SpriteState states = actionButton.spriteState;
                        states.pressedSprite = WorldMap3D.Piece(expand ? "Button_Expand_Pressed" : "Button_Discover_Pressed");
                        states.disabledSprite = WorldMap3D.Piece(expand ? "Button_Expand_Disabled" : "Button_Discover_Disabled");
                        actionButton.spriteState = states;
                    }
                    if (!expand)
                    {
                        Image well = new GameObject("PlacementWell", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                        well.transform.SetParent(action.transform, false);
                        GuildKit.Place((RectTransform)well.transform, 12f, 10f, 42f, 42f);
                        WorldMap3D.SkinAspect(well, "Marker_Placement_Wells");
                        well.raycastTarget = false;
                    }
                    GuildKit.Label(action.transform, "ActionLabel", expand ? "EXPAND" : StringTable.T("cc10frontierworldmap.discover", "DISCOVER"), 20f, 12f, DW - 68f, 42f, 22, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
                }
            }
        }

        private void BuildWorldMapKitAtmosphere()
        {
            AddWorldMapEdgePiece("FogEdgeTop", 0f, 0f, MapW, 82f);
            AddWorldMapEdgePiece("FogEdgeBottom", 0f, -MapH + 82f, MapW, 82f);
            AddWorldMapEdgePiece("FogEdgeLeft", 0f, -MapH + 82f, 82f, MapH - 164f);
            AddWorldMapEdgePiece("FogEdgeRight", MapW - 82f, -MapH + 82f, 82f, MapH - 164f);
            for (int i = 0; i < 3; i++)
            {
                var slot = new GameObject("MarchSlot_" + i, typeof(RectTransform), typeof(Image));
                slot.transform.SetParent(_worldMapTerrain, false);
                RectTransform rt = (RectTransform)slot.transform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(MapW - 212f + i * 66f, -MapH + 118f); rt.sizeDelta = new Vector2(58f, 58f);
                WorldMap3D.SkinAspect(slot.GetComponent<Image>(), "March_Slot_Ring");
                slot.GetComponent<Image>().raycastTarget = false;
            }
        }

        private static void AttachMarkerPiece(GameObject marker, string piece)
        {
            if (marker == null) return;
            var badge = new GameObject(piece, typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(marker.transform, false);
            RectTransform rt = (RectTransform)badge.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(34f, -28f); rt.sizeDelta = new Vector2(42f, 42f);
            WorldMap3D.SkinAspect(badge.GetComponent<Image>(), piece);
            badge.GetComponent<Image>().raycastTarget = false;
        }

        private void AddWorldMapEdgePiece(string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_worldMapTerrain, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
            WorldMap3D.Skin(go.GetComponent<Image>(), "Fog_Edge_Strip");
            go.GetComponent<Image>().raycastTarget = false;
        }
    }
}
