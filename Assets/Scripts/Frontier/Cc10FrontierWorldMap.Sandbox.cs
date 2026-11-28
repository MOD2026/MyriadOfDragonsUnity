using System;
using System.Collections.Generic;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>WORLDMAP (closed beta): the UX74 World Map on the player's own progress. The nodes come from <see cref="WorldMapBetaModel"/> (campaign chapters reached, Cargo, Missions, Vein Relay, Empire Defense,
    /// Memory Expedition, Guild), the picture, markers, minimap and zoom are the shell's existing UX74 pieces. Selecting a node fills the detail panel (requirement checklist, rewards); EXPAND opens the matching screen.
    /// No network: used only with the sandbox's local demo gateway.</summary>
    public sealed partial class Cc10FrontierPresenter
    {
        private List<WorldMapBetaNode> _sandboxNodes = new List<WorldMapBetaNode>();
        private static readonly Color SandboxPanel = new Color(0.03f, 0.05f, 0.09f, 1f);
        private const float MarkerSize = 72f;

        /// <summary>Tests only: replaces the hand-over to Home for the targets that live outside this shell (Campaign, Empire Defense, Memory Expedition, Guild Hall).</summary>
        public static Action<WorldMapBetaTarget> ExternalTargetOverrideForTests;
        public WorldMapBetaTarget LastOpenedTarget { get; private set; }
        public IReadOnlyList<WorldMapBetaNode> SandboxNodesForTests => _sandboxNodes;
        public string SelectedMapNodeForTests => _mapSelectedNodeId;

        private bool UseSandboxWorldMap =>
            !MyriadOfDragons.Metagame.WorldMapServices.LegacyMapForTests && MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled && _client != null && _client.IsSandboxDemoGateway;

        private Cc10FrontierSnapshot BuildSandboxSnapshot()
        {
            _sandboxNodes = WorldMapBetaModel.Build(WorldMapBetaProgress.FromProfile(MyriadOfDragons.Data.SaveManager.SaveData));
            if (string.IsNullOrEmpty(_mapSelectedNodeId) || _sandboxNodes.Find(n => n.Key == _mapSelectedNodeId) == null) _mapSelectedNodeId = WorldMapBetaModel.DefaultSelection(_sandboxNodes);
            return new Cc10FrontierSnapshot { nodes = WorldMapBetaModel.ToDtos(_sandboxNodes), success = true };
        }

        private WorldMapBetaNode SandboxNode(string key) => _sandboxNodes.Find(n => n.Key == key);

        // ---- terrain decoration: the dotted roads between neighbours and the region names
        private static readonly (string key, string english, float fx, float fy)[] RegionLabels =
        {
            ("stormcoast", "STORMCOAST", 0.206f, 0.250f), ("emberwood", "EMBERWOOD", 0.340f, 0.470f), ("frostpeak", "FROSTPEAK RANGE", 0.400f, 0.100f),
            ("stonefields", "STONEFIELDS", 0.640f, 0.285f), ("ashen", "ASHEN WASTES", 0.690f, 0.540f), ("sunscar", "SUNSCAR DESERT", 0.285f, 0.870f),
            ("verdant", "VERDANT REACH", 0.500f, 0.905f), ("sea", "THE SHATTERED SEA", 0.098f, 0.640f),
        };

        private void BuildSandboxTerrainDecor()
        {
            var seen = new HashSet<string>();
            foreach (WorldMapBetaNode a in _sandboxNodes)
                foreach (string nb in a.Neighbors)
                {
                    WorldMapBetaNode b = SandboxNode(nb);
                    if (b == null || !seen.Add(string.CompareOrdinal(a.Key, b.Key) < 0 ? a.Key + ">" + b.Key : b.Key + ">" + a.Key)) continue;
                    bool lit = !a.Locked && !b.Locked;
                    var from = new Vector2(a.X, a.Y); var to = new Vector2(b.X, b.Y);
                    int dots = Mathf.Max(3, Mathf.RoundToInt((to - from).magnitude / 22f));
                    for (int d = 1; d < dots; d++)
                    {
                        Vector2 p = Vector2.Lerp(from, to, d / (float)dots);
                        var dot = new GameObject("Road_" + a.Key + "_" + b.Key + "_" + d, typeof(RectTransform), typeof(Image));
                        dot.transform.SetParent(_worldMapTerrain, false);
                        var rt = (RectTransform)dot.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.anchoredPosition = new Vector2(p.x, -p.y); rt.sizeDelta = new Vector2(8f, 8f);
                        Image im = dot.GetComponent<Image>(); im.sprite = ArcaneUiSprites.Disc(); im.raycastTarget = false;
                        im.color = lit ? new Color(1f, 0.95f, 0.78f, 0.95f) : new Color(0.85f, 0.88f, 0.95f, 0.55f);
                    }
                }
            foreach (var r in RegionLabels)
            {
                Text t = GuildKit.Label(_worldMapTerrain, "Region_" + r.key, StringTable.T("worldmapbeta.region_" + r.key, r.english), r.fx * 1920f - 190f, r.fy * 1080f - 24f, 380f, 48f, 30, TextAnchor.MiddleCenter, r.key == "sea" ? new Color(0.62f, 0.82f, 1f) : new Color(0.95f, 0.90f, 0.72f), true);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                UISharedFoundation.ApplyTextShadow(t);
            }
        }

        private void BuildSandboxMarkers()
        {
            foreach (WorldMapBetaNode n in _sandboxNodes)
            {
                string key = n.Key;
                bool selected = key == _mapSelectedNodeId;
                string piece = n.Locked ? "Node_Locked" : selected ? "Node_Selected_Castle" : n.Owned ? "Node_Owned_Claimed" : n.State == WorldMapBetaState.Battle ? "Node_Battle" : "Node_Available";
                GameObject marker = CreateWorldMapMarker("Node_" + key, n.X, n.Y, WorldMap3D.Piece(piece), () => { _mapSelectedNodeId = key; Render(); });
                ((RectTransform)marker.transform).sizeDelta = new Vector2(MarkerSize, MarkerSize);
                float pw = Mathf.Max(96f, n.Title.Length * 13f + 26f);
                var plate = new GameObject("NamePlate", typeof(RectTransform), typeof(Image));
                plate.transform.SetParent(marker.transform, false);
                GuildKit.Place((RectTransform)plate.transform, MarkerSize * 0.5f - pw * 0.5f, MarkerSize - 2f, pw, 32f);
                Image pi = plate.GetComponent<Image>(); pi.color = new Color(0.02f, 0.04f, 0.08f, 0.82f); pi.raycastTarget = false;
                Text label = GuildKit.Label(plate.transform, "Name", n.Title, 0f, 0f, pw, 32f, 22, TextAnchor.MiddleCenter, n.Locked ? new Color(0.78f, 0.80f, 0.86f) : GuildKit.Ivory, true);
                label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        /// <summary>The legend at the lower left: the four states a node can be in, each drawn with its own marker piece.</summary>
        private void BuildSandboxLegend(Transform view)
        {
            const float LW = 300f, LH = 196f;
            Image plate = GuildKit.Panel(view, "TerritoryLayer", 12f, MapH - 12f - LH, LW, LH, false);
            GuildKit.Label(plate.transform, "Title", StringTable.T("worldmapbeta.territory_layer", "TERRITORY LAYER"), 14f, 8f, LW - 28f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            string[] pieces = { "Node_Owned_Claimed", "Node_Battle", "Node_Available", "Node_Locked" };
            string[] names = { StringTable.T("worldmapbeta.legend_cleared", "Your territory"), StringTable.T("worldmapbeta.legend_current", "Current chapter"), StringTable.T("worldmapbeta.legend_open", "Open"), StringTable.T("worldmapbeta.legend_locked", "Locked") };
            for (int i = 0; i < 4; i++)
            {
                float y = 46f + i * 36f;
                GuildKit.Icon(plate.transform, "Key_" + i, WorldMap3D.Piece(pieces[i]), 16f, y, 34f, 34f);
                Text t = GuildKit.Label(plate.transform, "KeyName_" + i, names[i], 62f, y, LW - 76f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        // ---- the selected node's panel
        private void BuildSandboxDetail()
        {
            const float DX = 1500f, DY = 140f, DW = 372f, DH = 800f;
            WorldMapBetaNode node = SandboxNode(_mapSelectedNodeId);
            Image panel = GuildKit.Panel(_boardRoot, "NodeDetail", DX, DY, DW, DH);
            panel.sprite = null; panel.color = SandboxPanel;
            for (int i = panel.transform.childCount - 1; i >= 0; i--) DestroyImmediate(panel.transform.GetChild(i).gameObject);
            if (node == null)
            {
                GuildKit.Label(panel.transform, "Hint", StringTable.T("worldmapbeta.select_hint", "Select a node on the map."), 16f, 20f, DW - 32f, 60f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
                return;
            }

            // the picture: the painting around the node
            Sprite art = Resources.Load<Sprite>("UI/WorldMap3DV1/pieces/Backdrop_World_Clean");
            const float PicW = DW - 24f, PicH = 150f;
            if (art != null)
            {
                var g = new GameObject("DetailPicture", typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(panel.transform, false);
                GuildKit.Place((RectTransform)g.transform, 12f, 12f, PicW, PicH);
                RawImage ri = g.GetComponent<RawImage>(); ri.texture = art.texture; ri.raycastTarget = false;
                float uw = 0.20f, uh = uw * (PicH / PicW) * (1920f / 1080f);
                float cx = Mathf.Clamp(node.X / 1920f - uw * 0.5f, 0f, 1f - uw), cy = Mathf.Clamp(1f - node.Y / 1080f - uh * 0.5f, 0f, 1f - uh);
                ri.uvRect = new Rect(cx, cy, uw, uh);
                Image frame = GuildKit.Panel(panel.transform, "PictureFrame", 12f, 12f, PicW, PicH, false);
                frame.sprite = null; frame.color = Color.clear;
            }
            const float ChipW = 120f;
            Text title = GuildKit.Label(panel.transform, "NodeTitle", node.Title, 16f, 170f, DW - 32f - ChipW - 6f, 40f, 24, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 22; title.resizeTextMaxSize = 26; title.horizontalOverflow = HorizontalWrapMode.Overflow; title.verticalOverflow = VerticalWrapMode.Overflow;
            Color chipColor = node.State == WorldMapBetaState.Cleared ? new Color(0.12f, 0.42f, 0.22f, 1f) : node.State == WorldMapBetaState.Locked ? new Color(0.28f, 0.30f, 0.36f, 1f) : node.State == WorldMapBetaState.Battle ? new Color(0.50f, 0.32f, 0.08f, 1f) : new Color(0.12f, 0.30f, 0.55f, 1f);
            Image chip = GuildKit.Panel(panel.transform, "StateChip", DW - 16f - ChipW, 172f, ChipW, 36f, false);
            chip.sprite = null; chip.color = chipColor; for (int i = chip.transform.childCount - 1; i >= 0; i--) DestroyImmediate(chip.transform.GetChild(i).gameObject);
            Text chipText = GuildKit.Label(chip.transform, "Text", WorldMapBetaModel.StateLabel(node.State), 0f, 0f, ChipW, 36f, 22, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
            chipText.horizontalOverflow = HorizontalWrapMode.Overflow; chipText.verticalOverflow = VerticalWrapMode.Overflow;
            string where = string.IsNullOrEmpty(node.Subtitle) ? node.Region : node.Subtitle + "  -  " + node.Region;
            Text reg = GuildKit.Label(panel.transform, "Region", where, 16f, 214f, DW - 32f, 34f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            reg.horizontalOverflow = HorizontalWrapMode.Overflow; reg.verticalOverflow = VerticalWrapMode.Overflow;
            Text desc = GuildKit.Label(panel.transform, "Description", node.Description, 16f, 254f, DW - 32f, 92f, 22, TextAnchor.UpperLeft, GuildKit.Ivory);
            desc.resizeTextForBestFit = true; desc.resizeTextMinSize = 18; desc.resizeTextMaxSize = 22; desc.horizontalOverflow = HorizontalWrapMode.Wrap; desc.verticalOverflow = VerticalWrapMode.Truncate;

            GuildKit.Label(panel.transform, "RequirementCaption", StringTable.T("worldmapbeta.requirement", "REQUIREMENT"), 16f, 352f, DW - 32f, 30f, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            float y = 386f;
            for (int i = 0; i < node.Requirements.Count && i < 3; i++)
            {
                WorldMapBetaRequirement r = node.Requirements[i];
                GuildKit.StatusIcon(panel.transform, "ReqIcon_" + i, r.Met ? "GM_StatusIcon_Active" : "GM_StatusIcon_Archived", 16f, y + 2f, 30f);
                Text rt = GuildKit.Label(panel.transform, "Req_" + i, r.Text, 56f, y, DW - 72f, 34f, 22, TextAnchor.MiddleLeft, r.Met ? GuildKit.Ivory : new Color(0.80f, 0.72f, 0.60f), false);
                rt.horizontalOverflow = HorizontalWrapMode.Overflow; rt.verticalOverflow = VerticalWrapMode.Overflow;
                y += 38f;
            }

            const float RowW = DW - 24f, RowH = RowW * 352f / 1427f;
            float rowY = 534f;
            GuildKit.Label(panel.transform, "RewardsCaption", StringTable.T("worldmapbeta.rewards", "REWARDS"), 16f, rowY - 34f, DW - 32f, 30f, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            Image rewards = GuildKit.Row(panel.transform, "Rewards", 12f, rowY, RowW, RowH, false, false);
            WorldMap3D.Skin(rewards, "Row_Rewards_Blank");
            for (int i = 0; i < node.Rewards.Count && i < 4; i++)
            {
                Rect w = WorldMap3D.Field("Row_Rewards_Blank", "well_" + (i + 1), RowW, RowH);
                WorldMapBetaReward rw = node.Rewards[i];
                float isz = Mathf.Min(w.width - 8f, w.height * 0.62f);
                var disc = new GameObject("RewardIcon_" + i, typeof(RectTransform), typeof(Image)); disc.transform.SetParent(panel.transform, false);
                GuildKit.Place((RectTransform)disc.transform, 12f + w.x + (w.width - isz) * 0.5f, rowY + w.y + 3f, isz, isz);
                Image di = disc.GetComponent<Image>(); di.sprite = ArcaneUiSprites.Disc(); di.color = RewardColor(rw.Kind); di.raycastTarget = false;
                Text tag = GuildKit.Label(disc.transform, "Tag", RewardTag(rw.Kind), 0f, 0f, isz, isz, 22, TextAnchor.MiddleCenter, Color.white, true);
                tag.horizontalOverflow = HorizontalWrapMode.Overflow; tag.verticalOverflow = VerticalWrapMode.Overflow; tag.resizeTextForBestFit = true; tag.resizeTextMinSize = 16; tag.resizeTextMaxSize = 22;
                Text lab = GuildKit.Label(panel.transform, "RewardLabel_" + i, rw.Label, 12f + w.x - 8f, rowY + RowH + 4f, w.width + 16f, 28f, 22, TextAnchor.UpperCenter, GuildKit.Ivory, false);
                lab.horizontalOverflow = HorizontalWrapMode.Overflow; lab.verticalOverflow = VerticalWrapMode.Overflow; lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 16; lab.resizeTextMaxSize = 16;
            }

            // the action: EXPAND opens the node's screen; a locked node keeps its disabled plate
            WorldMapBetaNode captured = node;
            bool enabled = !node.Locked && node.Target != WorldMapBetaTarget.None;
            const float BW = 330f, BH = BW * 195f / 532f;
            Image action = GuildKit.Panel(panel.transform, "Btn_NodeAction", (DW - BW) * 0.5f, DH - BH - 14f, BW, BH, true);
            WorldMap3D.Skin(action, enabled ? "Button_Expand_Normal" : "Button_Expand_Disabled", true);
            Button ab = action.gameObject.AddComponent<Button>();
            ab.targetGraphic = action; ab.transition = Selectable.Transition.None; ab.interactable = enabled;
            ab.onClick.AddListener(() => OpenSandboxTarget(captured));
            Rect lf = WorldMap3D.Field("Button_Expand_Normal", "label", BW, BH);
            Text al = GuildKit.Label(action.transform, "ActionLabel", StringTable.T("worldmapbeta.expand", "EXPAND"), lf.x, lf.y, lf.width, lf.height, 22, TextAnchor.MiddleCenter, enabled ? GuildKit.Ivory : new Color(0.62f, 0.60f, 0.56f), true);
            al.horizontalOverflow = HorizontalWrapMode.Overflow; al.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static Color RewardColor(string kind)
        {
            switch (kind)
            {
                case "GOLD": return new Color(0.85f, 0.62f, 0.12f);
                case "MAT": return new Color(0.42f, 0.55f, 0.72f);
                case "XP": return new Color(0.22f, 0.50f, 0.95f);
                case "GEM": return new Color(0.62f, 0.30f, 0.95f);
                case "STA": return new Color(0.25f, 0.70f, 0.40f);
                default: return new Color(0.55f, 0.45f, 0.32f);
            }
        }

        private static string RewardTag(string kind)
        {
            switch (kind)
            {
                case "GOLD": return "G";
                case "MAT": return "M";
                case "XP": return "XP";
                case "GEM": return "P";
                case "STA": return "S";
                default: return "B";
            }
        }

        // ---- EXPAND
        /// <summary>Opens the screen a node stands for. Cargo, Missions and Vein Relay are sections of this shell; the rest are Home's own screens (the map returns to Home first, so Back from there is the normal Home Back).</summary>
        public void OpenSandboxTarget(WorldMapBetaNode node)
        {
            if (node == null || node.Locked || node.Target == WorldMapBetaTarget.None) return;
            LastOpenedTarget = node.Target;
            switch (node.Target)
            {
                case WorldMapBetaTarget.Cargo: SelectSection(Cc10SystemId.Cargo); return;
                case WorldMapBetaTarget.Missions: SelectSection(Cc10SystemId.Missions); return;
                case WorldMapBetaTarget.VeinRelay: SelectSection(Cc10SystemId.Minigame); return;
            }
            if (ExternalTargetOverrideForTests != null) { ExternalTargetOverrideForTests(node.Target); return; }
            WorldMapBetaTarget target = node.Target;
            HandleBack();
            OpenHomeTarget(target);
        }

        private static void OpenHomeTarget(WorldMapBetaTarget target)
        {
            HomePagePresenter home = HomePagePresenter.Primary;
            if (home == null) return;
            switch (target)
            {
                case WorldMapBetaTarget.Campaign: EmpireHomeRoutes.Invoke("Pillar_0_STORY"); break;
                case WorldMapBetaTarget.Guild: EmpireHomeRoutes.Invoke("HomeRail_Guild"); break;
                case WorldMapBetaTarget.EmpireDefense: home.OpenEmpireDefenseForTests(); break;
                case WorldMapBetaTarget.MemoryExpedition: home.OpenMemoryExpeditionForTests(); break;
            }
        }
    }
}
