using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>Campaign TWO LEVELS (owner decision D23, grouping amended by D28): Level 1 is the map of BIG stages (six per chapter); Level 2 is the panel of
    /// the selected big stage's sub-stages (the existing battles 1-1, 1-2 ...). Pure presentation: unlocks, rewards, stamina, Gate, battle configuration,
    /// TryLaunchCampaignStage, GetNextStageId and the Next Stage seam are untouched - the PLAY button goes through the same gate/story/launch path as before.</summary>
    public static class CampaignBigStages
    {
        /// <summary>D28: the locked story template has six beats per chapter, so six big stages.</summary>
        public const int BigStagesPerChapter = 6;

        public enum BigState { Cleared, Playable, Locked }

        /// <summary>Splits a chapter's sub-stages (in the existing chapterStages order) into six consecutive groups, the remainder going to the earlier groups:
        /// 12 stages = 2,2,2,2,2,2; 21 = 4,4,4,3,3,3; 30 = 5 each. A chapter with fewer than six stages gets one group per stage.</summary>
        public static List<List<CampaignStageData>> Group(List<CampaignStageData> stages)
        {
            var groups = new List<List<CampaignStageData>>();
            if (stages == null || stages.Count == 0) return groups;
            int count = Mathf.Min(BigStagesPerChapter, stages.Count);
            int baseSize = stages.Count / count, remainder = stages.Count % count, at = 0;
            for (int g = 0; g < count; g++)
            {
                int size = baseSize + (g < remainder ? 1 : 0);
                groups.Add(stages.GetRange(at, size));
                at += size;
            }
            return groups;
        }

        public static bool IsStageCleared(PlayerProfile profile, CampaignStageData stage) =>
            profile?.claimedStageRewardIds != null && stage != null && profile.claimedStageRewardIds.Contains(stage.stageId);

        /// <summary>CLEARED when every sub-stage is cleared; PLAYABLE when its first sub-stage is unlocked; LOCKED otherwise.</summary>
        public static BigState StateOf(List<CampaignStageData> group, PlayerProfile profile)
        {
            if (group == null || group.Count == 0) return BigState.Locked;
            bool all = true;
            foreach (CampaignStageData s in group) if (!IsStageCleared(profile, s)) { all = false; break; }
            if (all) return BigState.Cleared;
            return group[0].isUnlocked ? BigState.Playable : BigState.Locked;
        }
    }

    public partial class CampaignMapPresenter
    {
        private const string KitRoot = "UI/Campaign3DV1/pieces/";
        private List<List<CampaignStageData>> _bigGroups;
        private GameObject _bigStagePanelObj;
        private int _selectedBigStage = -1;
        /// <summary>BACK-6: the stage whose PLAY launched the last battle; consumed when the map is rebuilt so the result returns to that L2 panel.</summary>
        public static string ReturnStageId;
        private string _selectedSubStageId;

        // Level 1 (MS-26): the owner-approved layout (APPROVED_ART/Camaign/Campaign_Level1_Approved_2026-10-11, CH1_LEVEL2_PATHS_SAMPLE.json "level1"):
        // six node centres and the land route as a point list, 1920x1080 px. Used for ALL chapters until per-chapter maps exist.
        private static readonly Vector2[] BigStageNodeCentres =
        {
            new Vector2(220f, 800f),
            new Vector2(546f, 699f),
            new Vector2(800f, 538f),
            new Vector2(1058f, 479f),
            new Vector2(1344f, 622f),
            new Vector2(1598f, 458f)
        };

        private static readonly Vector2[] Level1RoutePoints =
        {
            new Vector2(203f, 762f), new Vector2(218f, 798f), new Vector2(254f, 806f), new Vector2(294f, 809f),
            new Vector2(334f, 813f), new Vector2(370f, 802f), new Vector2(410f, 785f), new Vector2(450f, 766f),
            new Vector2(485f, 755f), new Vector2(501f, 718f), new Vector2(538f, 700f), new Vector2(574f, 689f),
            new Vector2(591f, 650f), new Vector2(596f, 610f), new Vector2(614f, 587f), new Vector2(654f, 600f),
            new Vector2(685f, 586f), new Vector2(714f, 558f), new Vector2(754f, 557f), new Vector2(786f, 534f),
            new Vector2(822f, 544f), new Vector2(862f, 537f), new Vector2(898f, 518f), new Vector2(908f, 478f),
            new Vector2(901f, 447f), new Vector2(938f, 442f), new Vector2(978f, 429f), new Vector2(1009f, 446f),
            new Vector2(1030f, 474f), new Vector2(1070f, 484f), new Vector2(1110f, 487f), new Vector2(1150f, 494f),
            new Vector2(1187f, 493f), new Vector2(1178f, 506f), new Vector2(1198f, 534f), new Vector2(1238f, 544f),
            new Vector2(1278f, 562f), new Vector2(1314f, 586f), new Vector2(1347f, 626f), new Vector2(1382f, 639f),
            new Vector2(1420f, 639f), new Vector2(1454f, 629f), new Vector2(1494f, 625f), new Vector2(1524f, 604f),
            new Vector2(1557f, 575f), new Vector2(1568f, 538f), new Vector2(1572f, 498f), new Vector2(1598f, 458f)
        };

        public IReadOnlyList<List<CampaignStageData>> BigGroupsForTests => _bigGroups;
        public bool IsBigStagePanelOpenForTests => _bigStagePanelObj != null;
        public void OpenBigStagePanelForTests(int bigIndex, string subStageId = null) => OpenBigStagePanel(bigIndex, subStageId);

        /// <summary>CR-463: the kit piece name behind a Campaign_Node_* sprite name (Node_Cleared / Node_Current / Node_Locked), or the name itself.</summary>
        private static string Kit_PieceOf(string name) => name == "Campaign_Node_Cleared" ? "Node_Cleared" : name == "Campaign_Node_Playable" ? "Node_Current" : name == "Campaign_Node_Locked" ? "Node_Locked" : name;

        private static Sprite Kit(string name)
        {
            string piece = name switch
            {
                "Campaign_ChapterBanner_Empty" => "Chapter_Title_Plate",
                "Campaign_Node_Cleared" => "Node_Cleared",
                "Campaign_Node_Playable" => "Node_Current",
                "Campaign_Node_Locked" => "Node_Locked",
                "Campaign_StageInfo_FrameRing" => "Stage_Card_Parchment",
                "Spot_Cleared" => "Pedestal_Stage_Cleared", "Spot_Active" => "Pedestal_Stage_Active", "Spot_Empty" => "Pedestal_Stage_Empty", "Spot_Locked" => "Pedestal_Stage_Locked",      // CR-305 (UX75): the stage markers
                "Campaign_PlayButton_Empty" => "Button_Enter_Normal",
                "Button_Enter_Pressed" => "Button_Enter_Pressed",
                "Button_Enter_Disabled" => "Button_Enter_Disabled",
                "Campaign_Star_Empty_1" => "Stars_Empty_1",
                "Campaign_Star_Empty_2" => "Stars_Empty_2",
                "Campaign_Star_Empty_3" => "Stars_Empty_3",
                "Campaign_Star_Filled_1" => "Stars_Filled_1",
                "Campaign_Star_Filled_2" => "Stars_Filled_2",
                "Campaign_Star_Filled_3" => "Stars_Filled_3",
                _ => name,
            };
            return Resources.Load<Sprite>(KitRoot + piece);
        }

        private static Image AddKitImage(Transform parent, string objectName, string spriteName, float left, float top, float width, float height, bool sliced = false)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), left, top, left + width, top + height);
            Image img = go.GetComponent<Image>();
            img.sprite = Kit(spriteName);
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = new Color(1f, 1f, 1f, 0f); // missing art: nothing drawn, never a black box
            return img;
        }

        private static Text AddKitText(Transform parent, string objectName, string content, float left, float top, float width, float height,
            int maxSize, TextAnchor anchor, Color color, bool bold)
        {
            GameObject go = CreateWellTextStatic(parent, objectName, content, maxSize, anchor);
            SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), left, top, left + width, top + height);
            Text t = go.GetComponent<Text>();
            FitWellText(t, maxSize, Mathf.Min(22, maxSize), anchor); // never below 22 px
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }

        private static GameObject CreateWellTextStatic(Transform parent, string objectName, string content, int fontSize, TextAnchor alignment)
        {
            GameObject textObj = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(parent, false);
            Text txt = textObj.GetComponent<Text>();
            txt.text = content;
            txt.font = MyriadOfDragons.UI.BodyFont.Regular();
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.supportRichText = true;
            txt.raycastTarget = false;
            return textObj;
        }

        /// <summary>LEVEL 1: the chapter banner, the big-stage medals on a dashed gold path, the Normal/Hard tabs and the progress track, all inside the
        /// ChapterView host (full screen, non-raycast itself so the shared Back above stays tappable).</summary>
        /// <summary>CR-49 (N-43): Level 1 chapter selector. Two arrows beside the banner step through the chapters the player may open (1 .. the highest chapter their
        /// unlocked stages and Gate allow, the same rule that picks the landing chapter), so earlier chapters can be revisited and replayed.</summary>
        public const string ChapterArrowSprite = "UI/Campaign3DV1/pieces/Next_Stage_Arrow_Normal";

        private void BuildChapterSelector(Transform host, int chapter, PlayerProfile profile)
        {
            int highest = Mathf.Max(1, ResolveDisplayChapterForTests(profile));
            for (int dir = -1; dir <= 1; dir += 2)
            {
                int target = chapter + dir;
                if (target < 1 || target > highest) continue;
                var go = new GameObject(dir < 0 ? "Btn_ChapterPrev" : "Btn_ChapterNext", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(host, false);
                float left = dir < 0 ? 672f : 740f;
                SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), left, 142f, left + 60f, 202f);
                Image im = go.GetComponent<Image>(); im.raycastTarget = true;
                Sprite arrow = Resources.Load<Sprite>(ChapterArrowSprite);      // CR-518: the same kit arrow the flat map uses (it was a plain dark square with gold edge lines); the previous-chapter button is its mirror
                if (arrow != null) { im.sprite = arrow; im.preserveAspect = true; im.color = Color.white; if (dir < 0) go.transform.localScale = new Vector3(-1f, 1f, 1f); }
                else { im.color = new Color(0.04f, 0.05f, 0.08f, 0.95f); HomeArtBoundLayout.AddGoldEdgeLines(go.transform, 1f); }
                Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
                Text t = UISharedFoundation.CreateText(go.transform, "Label", dir < 0 ? "<" : ">", UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.84f), true, new Vector2(56f, 56f));
                t.fontSize = 36; t.fontStyle = FontStyle.Bold; t.raycastTarget = false;
                UISharedFoundation.StretchFull(t.rectTransform);
                if (dir < 0 && arrow != null) t.transform.localScale = new Vector3(-1f, 1f, 1f);      // CR-518: the button is mirrored, the glyph is mirrored back
                int captured = target;
                b.onClick.AddListener(() => OpenChapterView(captured));
            }
        }

        private void BuildLevelOneMap(int chapter, List<CampaignStageData> stages)
        {
            if (FlatStageMap) { BuildFlatStageMap(chapter, stages); return; }      // CR-363: every stage a node, one popup; the two-level code below stays for reference
            PlayerProfile profile = SaveSystem.CurrentProfile;
            _bigGroups = CampaignBigStages.Group(stages);
            _selectedBigStage = -1;
            _selectedSubStageId = null;
            Transform host = chapterViewObj.transform;

            // Chapter banner: crest + empty banner plate with runtime text.
            AddKitImage(host, "ChapterCrest", "Campaign_ChapterCrest", 48f, 100f, 145f, 170f);
            AddKitImage(host, "ChapterBanner", "Campaign_ChapterBanner_Empty", 188f, 110f, 490f, 490f * 152f / 708f); // WH-76.1: the plate at its native aspect (708:152)
            BuildChapterSelector(host, chapter, profile);
            string full = GetChapterTitle(chapter);                       // "CHAPTER 1: THE ORC INVASION"
            int colon = full.IndexOf(':');
            string chapterLine = colon > 0 ? full.Substring(0, colon) : full;
            string nameLine = colon > 0 ? full.Substring(colon + 1).Trim() : string.Empty;
            AddKitText(host, "ChapterBannerLine", chapterLine, 262f, 134f, 340f, 26f, 22, TextAnchor.MiddleCenter, new Color(0.9f, 0.78f, 0.5f), false);
            AddKitText(host, "ChapterBannerName", nameLine, 262f, 160f, 340f, 34f, 26, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.84f), true);

            // ONE continuous route (smooth curve through the approved point list), behind the medals: bright up to the first open big stage, dim after it.
            GameObject connectors = new GameObject("BigStageConnectors", typeof(RectTransform));
            connectors.transform.SetParent(host, false);
            UISharedFoundation.StretchFull(connectors.GetComponent<RectTransform>());
            int firstOpen = _bigGroups.FindIndex(g => CampaignBigStages.StateOf(g, profile) != CampaignBigStages.BigState.Cleared);
            for (int i = 0; i + 1 < _bigGroups.Count && i + 1 < BigStageNodeCentres.Length; i++)
                AddRouteSegment(connectors.transform, i, firstOpen < 0 || i < firstOpen ? 1f : 0.45f);

            // Big-stage medals.
            for (int g = 0; g < _bigGroups.Count && g < BigStageNodeCentres.Length; g++)
            {
                CampaignBigStages.BigState state = CampaignBigStages.StateOf(_bigGroups[g], profile);
                string spriteName = state == CampaignBigStages.BigState.Cleared ? "Campaign_Node_Cleared"
                    : state == CampaignBigStages.BigState.Playable ? "Campaign_Node_Playable" : "Campaign_Node_Locked";
                Sprite medal = OptionalBattleArt.BossNode(Kit_PieceOf(spriteName), OptionalBattleArt.IsBossGroup(g, _bigGroups.Count), OptionalBattleArt.ResourcesLoader, () => Kit(spriteName));      // CR-463: the chapter-end boss node art when it exists, else the regular node
                float w = medal != null ? medal.rect.width : 145f, h = medal != null ? medal.rect.height : 133f;
                Vector2 c = BigStageNodeCentres[g];

                GameObject node = new GameObject("BigStage_" + (g + 1), typeof(RectTransform), typeof(Image), typeof(Button));
                node.transform.SetParent(host, false);
                SetScreenRectFromTopLeftPixels(node.GetComponent<RectTransform>(), c.x - w * 0.5f, c.y - h * 0.5f, c.x + w * 0.5f, c.y + h * 0.5f);
                Image img = node.GetComponent<Image>();
                img.sprite = medal;
                img.preserveAspect = true;
                img.raycastTarget = true;
                if (medal == null) img.color = new Color(1f, 1f, 1f, 0f);
                Button btn = node.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.interactable = state != CampaignBigStages.BigState.Locked;
                int captured = g;
                btn.onClick.AddListener(() => OpenBigStagePanel(captured, null));

                if (state == CampaignBigStages.BigState.Cleared)      // CR-258: a cleared big stage shows the stars of its weakest sub-stage (unplayed-with-stars = 0), dim for unearned
                {
                    int least = 3; foreach (CampaignStageData sub in _bigGroups[g]) least = Mathf.Min(least, MyriadOfDragons.Save.StageStarsStore.DisplayBest(sub.stageId, true));
                    Sprite starOn = MyriadOfDragons.UI.EmpireSpriteLoader.Load("UI/Result3DV1/pieces/Star_Earned"), starOff = MyriadOfDragons.UI.EmpireSpriteLoader.Load("UI/Result3DV1/pieces/Star_Unearned");
                    const float AW = 150f, AH = 150f * 300f / 640f;
                    float ax = c.x - AW * 0.5f, ay = c.y - h * 0.5f - AH + 6f;      // the arc sits on the medal's top edge, centred
                    var arc = new GameObject("BigStageStarArc_" + (g + 1), typeof(RectTransform), typeof(Image)); arc.transform.SetParent(host, false);
                    SetScreenRectFromTopLeftPixels(arc.GetComponent<RectTransform>(), ax, ay, ax + AW, ay + AH);
                    Image aim = arc.GetComponent<Image>(); aim.sprite = MyriadOfDragons.UI.EmpireSpriteLoader.Load("UI/Result3DV1/pieces/Star_Arc_Plate"); aim.raycastTarget = false;
                    for (int si = 0; si < 3; si++)
                    {
                        PlateField sf = PlateTextField.Load("Star_Arc_Plate", "star_" + (si + 1), "UI/plate_text_fields_result3dv1");
                        float scx = ax + (sf.x0 + sf.x1) * 0.5f * AW, scy = ay + (sf.y0 + sf.y1) * 0.5f * AH;
                        var sgo = new GameObject("BigStageStar_" + (g + 1) + "_" + si, typeof(RectTransform), typeof(Image)); sgo.transform.SetParent(host, false);
                        SetScreenRectFromTopLeftPixels(sgo.GetComponent<RectTransform>(), scx - 18f, scy - 18f, scx + 18f, scy + 18f);
                        Image sim = sgo.GetComponent<Image>(); sim.sprite = si < least ? starOn : starOff; sim.preserveAspect = true; sim.raycastTarget = false;
                    }
                }
                string stateLabel = state == CampaignBigStages.BigState.Cleared ? StringTable.T("campaignmappresenter_twolevel.cleared", "WON") : state == CampaignBigStages.BigState.Playable ? StringTable.T("campaignmappresenter_twolevel.playable", "PLAYABLE") : StringTable.T("campaignmappresenter_twolevel.locked", "LOCKED");
                Color stateColor = state == CampaignBigStages.BigState.Playable ? new Color(0.45f, 0.95f, 0.65f) : new Color(0.92f, 0.86f, 0.7f);
                // Kit label plate (the approved empty banner plate) behind the two label lines, placed where it does not touch the route or another medal.
                Rect lab = PickLabelRect(g, c, h);
                Image plateImg = AddKitImage(host, "BigStageLabelPlate_" + (g + 1), "Campaign_ChapterBanner_Empty", lab.x, lab.y, lab.width, lab.height);
                // Level 1 is the six BIG STAGE selector. Sub-stage IDs (1-1, 1-2, ...)
                // belong only to the level-2 panel opened from this node.
                // WH-76.1: one line inside the plate ("STAGE n"); the node sprite already says playable / cleared / locked, so the state word is drawn only for CLEARED and LOCKED, under the plate
                Text stageT = AddKitText(host, "BigStageLabel_" + (g + 1), StringTable.F("campaignmappresenter_twolevel.stage", "STAGE {0}", (g + 1)), lab.x + lab.width * 0.14f, lab.y, lab.width * 0.72f, lab.height, 22, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.84f), true);
                stageT.resizeTextForBestFit = false; stageT.fontSize = 22; stageT.verticalOverflow = VerticalWrapMode.Overflow;
                Text stateT = AddKitText(host, "BigStageState_" + (g + 1), state == CampaignBigStages.BigState.Playable ? string.Empty : stateLabel, lab.x, lab.yMax + 2f, lab.width, 26f, 20, TextAnchor.MiddleCenter, stateColor, false);
                stateT.resizeTextForBestFit = false; stateT.fontSize = 20; stateT.verticalOverflow = VerticalWrapMode.Overflow;
            }

            BuildLevelOneBottomBar(host, profile);

            // Onboarding / return target: open the big stage that holds the requested sub-stage.
            string openStageId = !string.IsNullOrEmpty(initialCampaignStageId) ? initialCampaignStageId : ReturnStageId;
            ReturnStageId = null;
            if (!string.IsNullOrEmpty(openStageId))
            {
                for (int g = 0; g < _bigGroups.Count; g++)
                    if (_bigGroups[g].Exists(s => s.stageId == openStageId)) { OpenBigStagePanel(g, openStageId); break; }
            }
        }

        /// <summary>The route points for the segment from node <paramref name="i"/> to node i+1: the approved point list between the two nodes,
        /// smoothed with a Catmull-Rom spline (3 samples per interval) so it reads as one flowing path, never straight lines across the scenery.</summary>
        private static List<Vector2> RouteBetween(int i)
        {
            int from = NearestRouteIndex(BigStageNodeCentres[i]), to = NearestRouteIndex(BigStageNodeCentres[i + 1]);
            var pts = new List<Vector2> { BigStageNodeCentres[i] };
            for (int k = from + 1; k < to; k++) pts.Add(Level1RoutePoints[k]);
            pts.Add(BigStageNodeCentres[i + 1]);
            var smooth = new List<Vector2>();
            for (int k = 0; k + 1 < pts.Count; k++)
            {
                Vector2 p0 = pts[Mathf.Max(0, k - 1)], p1 = pts[k], p2 = pts[k + 1], p3 = pts[Mathf.Min(pts.Count - 1, k + 2)];
                for (int s = 0; s < 3; s++)
                {
                    float t = s / 3f, t2 = t * t, t3 = t2 * t;
                    smooth.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            smooth.Add(pts[pts.Count - 1]);
            return smooth;
        }

        private static int NearestRouteIndex(Vector2 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int k = 0; k < Level1RoutePoints.Length; k++)
            {
                float d = (Level1RoutePoints[k] - p).sqrMagnitude;
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        private static void AddRouteSegment(Transform parent, int i, float alpha)
        {
            List<Vector2> pts = RouteBetween(i);
            AddRouteGraphic(parent, "RouteShadow_" + (i + 1), pts, 18f, new Color(0.02f, 0.03f, 0.05f, 0.55f * alpha));
            AddRouteGraphic(parent, "Route_" + (i + 1), pts, 9f, new Color(0.90f, 0.76f, 0.50f, alpha));
        }

        private static void AddRouteGraphic(Transform parent, string name, List<Vector2> pts, float thickness, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CampaignRouteGraphic));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)go.transform);
            CampaignRouteGraphic g = go.GetComponent<CampaignRouteGraphic>();
            g.Set(pts, thickness, color);
            g.raycastTarget = false;
        }

        /// <summary>Label plate rect (left, top, w, h) for node <paramref name="g"/>: below, above, right or left of the medal, whichever does not touch the route
        /// (a margin around every route point) or another medal. Falls back to below.</summary>
        private static Rect PickLabelRect(int g, Vector2 c, float medalH)
        {
            const float w = 200f, h = 62f, gap = 4f, margin = 12f;
            float half = medalH * 0.5f;
            Rect[] candidates =
            {
                new Rect(c.x - w * 0.5f, c.y + half + gap, w, h),
                new Rect(c.x - w * 0.5f, c.y - half - gap - h, w, h),
                new Rect(c.x + 78f, c.y - h * 0.5f, w, h),
                new Rect(c.x - 78f - w, c.y - h * 0.5f, w, h),
            };
            foreach (Rect r in candidates)
            {
                Rect grown = new Rect(r.x - margin, r.y - margin, r.width + 2f * margin, r.height + 2f * margin);
                bool clear = r.xMin >= 48f && r.xMax <= 1872f && r.yMin >= 32f && r.yMax <= 1048f;
                for (int k = 0; clear && k < Level1RoutePoints.Length; k++)
                {
                    Vector2 p = Level1RoutePoints[k];
                    if (grown.Contains(p)) clear = false;
                    if (k + 1 < Level1RoutePoints.Length && clear)
                    {
                        Vector2 mid = (p + Level1RoutePoints[k + 1]) * 0.5f; // the polyline step is ~40 px: also test the midpoint
                        if (grown.Contains(mid)) clear = false;
                    }
                }
                for (int n = 0; clear && n < BigStageNodeCentres.Length; n++)
                {
                    if (n == g) continue;
                    Vector2 o = BigStageNodeCentres[n];
                    if (grown.Overlaps(new Rect(o.x - 76f, o.y - medalH * 0.5f, 152f, medalH))) clear = false;
                }
                if (clear) return r;
            }
            return candidates[0];
        }

        private void BuildLevelOneBottomBar(Transform host, PlayerProfile profile)
        {
            // TAB-8 / DEAD-18 / MISS-7: the NORMAL / HARD tab plates are removed (inert; the game has no hard mode).

            // Progress track: start medallion, bar, six milestones (gold when that big stage is cleared), end medallion.
            AddKitImage(host, "Track_Start", "Campaign_Track_StartMedallion", 574f, 938f, 87f, 103f);
            AddKitImage(host, "Track_Bar", "Campaign_Track_Bar", 657f, 978f, 638f, 23f);
            for (int g = 0; g < _bigGroups.Count; g++)
            {
                bool cleared = CampaignBigStages.StateOf(_bigGroups[g], profile) == CampaignBigStages.BigState.Cleared;
                float cx = 657f + (g + 0.5f) * (638f / _bigGroups.Count);
                AddKitImage(host, "Track_Milestone_" + (g + 1), cleared ? "Campaign_Track_Milestone_Gold" : "Campaign_Track_Milestone_Locked", cx - 23f, 964f, 46f, 50f);
            }
            AddKitImage(host, "Track_End", "Campaign_Track_EndMedallion", 1290f, 936f, 94f, 108f);
        }

        // ---------------- LEVEL 2: the big stage's sub-stages ----------------

        private void CloseBigStagePanel()
        {
            if (_level2MapObj != null) { _level2MapObj.SetActive(false); SafeDestroy(_level2MapObj); _level2MapObj = null; }
            GameObject p = _bigStagePanelObj;
            _bigStagePanelObj = null;
            _selectedBigStage = -1;
            _selectedSubStageId = null;
            if (p == null) return;
            p.SetActive(false);
            SafeDestroy(p);
        }

        // ---- CR-35: the approved Level 2 map for Chapter 1 big stage 1 (the Volcanic Ridge, UX36 master + UX43 spot layouts, D57: 2-5 spots, no boss spot).
        // Spot positions are in the 3840x2160 frame of the master; they are scaled into the map area left of the stage panel. Other big stages keep their current look.
        private const string Level2MapCh1Path = "UI/Campaign/Level2/UX36_CH1_01_VolcanicRidge_Master_3840x2160";
        // UX48 (supersedes UX43): bridge / sand / road positions in the 3840x2160 frame; the last spot is the top-right clearing, no boss spot (D57).
        private static readonly Vector2[][] Ch1VolcanicSpots =
        {
            null, null,
            new[] { new Vector2(520f, 1760f), new Vector2(830f, 1380f) },
            new[] { new Vector2(520f, 1760f), new Vector2(1632f, 1046f), new Vector2(3150f, 230f) },
            new[] { new Vector2(520f, 1760f), new Vector2(960f, 1046f), new Vector2(1632f, 1046f), new Vector2(3150f, 230f) },
            new[] { new Vector2(520f, 1760f), new Vector2(960f, 1046f), new Vector2(1632f, 1046f), new Vector2(2169f, 845f), new Vector2(3150f, 230f) },
        };
        private static readonly Rect Level2MapRect = new Rect(48f, 104f, 1264f, 711f); // 16:9, left of the stage panel (x < 1328), inside the safe area
        private GameObject _level2MapObj;

        // CR-54: the far end of each Chapter 1 map's road (the former second spot): where the road leaves for the next big stage. 3840x2160 frame.
        private static readonly Vector2[] Ch1NextStageMarkers =
        {
            new Vector2(3150f, 230f), new Vector2(3150f, 300f), new Vector2(3120f, 360f),
            new Vector2(2688f, 230f), new Vector2(3264f, 432f), new Vector2(3000f, 450f),
        };

        private readonly Dictionary<string, Vector2> _level2SpotCenters = new Dictionary<string, Vector2>(); // stage id -> centre on the 1920x1080 canvas
        public GameObject Level2MapForTests => _level2MapObj;

        /// <summary>Spot centres (3840x2160 frame) for a sub-stage count (D57: 2 to 5; more than 5 uses the 5-spot layout), or null.</summary>
        public static Vector2[] SpotLayoutFor(int subStageCount) => SpotLayoutFor(0, subStageCount);

        // CH1_02 Stronghold Gate (UX40 master, UX50 spots which supersede UX49): same format, 3840x2160 frame, last spot top right, no boss spot.
        private const string Level2MapCh1BigStage2Path = "UI/Campaign/Level2/UX40_CH1_02_StrongholdGate_Master_3840x2160";
        private static readonly Vector2[][] Ch1StrongholdSpots =
        {
            null, null,
            new[] { new Vector2(500f, 1750f), new Vector2(608f, 1560f) },
            new[] { new Vector2(500f, 1750f), new Vector2(1700f, 950f), new Vector2(3150f, 300f) },
            new[] { new Vector2(500f, 1750f), new Vector2(1267f, 1248f), new Vector2(2050f, 800f), new Vector2(3150f, 300f) },
            new[] { new Vector2(500f, 1750f), new Vector2(1267f, 1248f), new Vector2(1700f, 950f), new Vector2(2050f, 800f), new Vector2(3150f, 300f) },
        };

        /// <summary>Per big stage map + spot table (Chapter 1 only so far; a big stage with no entry keeps its current look).</summary>
        // CH1_03 Whispering Grove (UX49 master, UX51 spots): Chapter 1 big stages have exactly 2 sub-stages (D57), so only the 2-spot layout exists.
        private const string Level2MapCh1BigStage3Path = "UI/Campaign/Level2/UX49_CH1_03_WhisperingGrove_Master_3840x2160";
        private static readonly Vector2[][] Ch1GroveSpots =
        {
            null, null,
            new[] { new Vector2(520f, 1760f), new Vector2(1031f, 1401f) },
        };

        // CH1_04 Iron Quarry / Wolfsbane Pass (UX51 master, UX52 spots): 2 sub-stages (D57), 2-spot layout only.
        private const string Level2MapCh1BigStage4Path = "UI/Campaign/Level2/UX51_CH1_04_IronQuarry_WolfsbanePass_Master_3840x2160";
        private static readonly Vector2[][] Ch1QuarrySpots =
        {
            null, null,
            new[] { new Vector2(450f, 1800f), new Vector2(720f, 1448f) },
        };

        // CH1_05 Sunken Aqueduct / Obsidian Watchtower (UX52 master, UX53 spots): 2 sub-stages (D57), 2-spot layout only.
        private const string Level2MapCh1BigStage5Path = "UI/Campaign/Level2/UX52_CH1_05_SunkenAqueduct_ObsidianWatchtower_Master_3840x2160";
        private static readonly Vector2[][] Ch1AqueductSpots =
        {
            null, null,
            new[] { new Vector2(806f, 1651f), new Vector2(1248f, 1296f) },
        };

        // CH1_06 Ember Hollow / Boiotia Gate (UX53 master, UX54 spots): 2 sub-stages (D57), 2-spot layout only.
        private const string Level2MapCh1BigStage6Path = "UI/Campaign/Level2/UX53_CH1_06_EmberHollow_BoiotiaGate_Master_3840x2160";
        private static readonly Vector2[][] Ch1EmberSpots =
        {
            null, null,
            new[] { new Vector2(864f, 1709f), new Vector2(944f, 1336f) },
        };

        private static string Level2MapPathFor(int bigIndex) => bigIndex == 0 ? Level2MapCh1Path : bigIndex == 1 ? Level2MapCh1BigStage2Path : bigIndex == 2 ? Level2MapCh1BigStage3Path : bigIndex == 3 ? Level2MapCh1BigStage4Path : bigIndex == 4 ? Level2MapCh1BigStage5Path : bigIndex == 5 ? Level2MapCh1BigStage6Path : null;

        public static Vector2[] SpotLayoutFor(int bigIndex, int subStageCount)
        {
            if (subStageCount < 2) return null;
            Vector2[][] table = bigIndex == 0 ? Ch1VolcanicSpots : bigIndex == 1 ? Ch1StrongholdSpots : bigIndex == 2 ? Ch1GroveSpots : bigIndex == 3 ? Ch1QuarrySpots : bigIndex == 4 ? Ch1AqueductSpots : bigIndex == 5 ? Ch1EmberSpots : null;
            return table == null ? null : table[Mathf.Min(subStageCount, table.Length - 1)];
        }

        private static float SheetW = 544f, SheetH = 845f;

        /// <summary>CR-43 (D63): the Level 2 map is its own FULL-SCREEN view (cover-fit, nothing of Level 1 behind it) with its own Back to Level 1, a header strip and a
        /// numbered, state-ringed spot per sub-stage. Returns false (and builds nothing) for a big stage that has no approved map yet.</summary>
        private bool BuildLevel2Map(int bigIndex, List<CampaignStageData> subs, PlayerProfile profile, string selectedId)
        {
            if (subs == null || subs.Count == 0 || !subs[0].stageId.StartsWith("1-")) return false;
            string mapPath = Level2MapPathFor(bigIndex);
            Sprite map = mapPath != null ? Resources.Load<Sprite>(mapPath) : null;
            Vector2[] spots = SpotLayoutFor(bigIndex, subs.Count);
            if (map == null || spots == null) return false;
            _level2SpotCenters.Clear();
            _level2MapObj = new GameObject("Level2Map", typeof(RectTransform), typeof(Image));
            _level2MapObj.transform.SetParent(chapterViewObj.transform, false);
            UISharedFoundation.StretchFull(_level2MapObj.GetComponent<RectTransform>());
            Image mapImg = _level2MapObj.GetComponent<Image>();
            mapImg.sprite = map; mapImg.preserveAspect = true; mapImg.raycastTarget = true; // the master is 16:9: it covers the screen exactly, and swallows Level 1 taps
            Transform view = _level2MapObj.transform;

            for (int i = 0; i < spots.Length && i < subs.Count; i++)
            {
                CampaignStageData stage = subs[i];
                bool cleared = CampaignBigStages.IsStageCleared(profile, stage);
                bool selected = stage.stageId == selectedId;
                string spriteName = cleared ? "Spot_Cleared" : stage.isUnlocked ? (selected ? "Spot_Active" : "Spot_Empty") : "Spot_Locked";
                float size = selected ? 170f : 140f;
                float cx = spots[i].x / 2f, cy = spots[i].y / 2f; // 3840x2160 frame -> 1920x1080
                _level2SpotCenters[stage.stageId] = new Vector2(cx, cy);
                var go = new GameObject("Spot_" + stage.stageId, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(view, false);
                SetScreenRectFromTopLeftPixels(go.GetComponent<RectTransform>(), cx - size * 0.5f, cy - size * 0.5f, cx + size * 0.5f, cy + size * 0.5f);
                Image im = go.GetComponent<Image>(); im.sprite = Kit(spriteName); im.preserveAspect = true; im.raycastTarget = true;
                if (stage.isUnlocked && !cleared && !MotionPolicy.ReduceMotion) go.AddComponent<SpotPulse>(); // CR-70: the open spot pulses (a still ring under Reduced Motion)
                if (im.sprite == null) im.color = new Color(0.9f, 0.7f, 0.3f, 0.9f);
                Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None; b.interactable = stage.isUnlocked || cleared;
                string id = stage.stageId;
                b.onClick.AddListener(() => OpenBigStagePanel(_selectedBigStage, id));

                // Label plate under the ring: the sub-stage number in S-N style (1-1, 1-2), 28 px.
                var plate = new GameObject("LabelPlate", typeof(RectTransform), typeof(Image));
                plate.transform.SetParent(go.transform, false);
                var pr = plate.GetComponent<RectTransform>();
                pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f); pr.pivot = new Vector2(0.5f, 1f);
                pr.sizeDelta = new Vector2(104f, 42f); pr.anchoredPosition = new Vector2(0f, 6f);
                Image pi = plate.GetComponent<Image>(); pi.raycastTarget = false;
                pi.color = selected ? new Color(0.30f, 0.22f, 0.06f, 0.95f) : new Color(0.04f, 0.05f, 0.08f, 0.9f);
                HomeArtBoundLayout.AddGoldEdgeLines(plate.transform, selected ? 2f : 1f);
                Text n = UISharedFoundation.CreateText(plate.transform, "Number", stage.stageId, UITextRole.Body, TextAnchor.MiddleCenter,
                    stage.isUnlocked || cleared ? new Color(0.98f, 0.94f, 0.84f) : new Color(0.6f, 0.6f, 0.62f), true, new Vector2(104f, 42f));
                n.fontSize = 28; n.fontStyle = FontStyle.Bold; n.raycastTarget = false; UISharedFoundation.ApplyTextShadow(n);
                UISharedFoundation.StretchFull(n.rectTransform);
            }

            // "To Stage N+1" marker at the far end of the road (decorative: the next stage opens from Level 1).
            if (bigIndex >= 0 && bigIndex < Ch1NextStageMarkers.Length && subs[0].stageId.StartsWith("1-"))
            {
                Vector2 m = Ch1NextStageMarkers[bigIndex] * 0.5f;
                float mw = 250f, mh = 56f;
                float mx = Mathf.Clamp(m.x - mw * 0.5f, 48f, 1872f - mw), my = Mathf.Clamp(m.y - mh * 0.5f, 120f, 1048f - mh);
                var marker = new GameObject("NextStageMarker", typeof(RectTransform), typeof(Image));
                marker.transform.SetParent(view, false);
                SetScreenRectFromTopLeftPixels(marker.GetComponent<RectTransform>(), mx, my, mx + mw, my + mh);
                Image mi = marker.GetComponent<Image>(); mi.color = new Color(0.04f, 0.05f, 0.08f, 0.9f); mi.raycastTarget = false;
                HomeArtBoundLayout.AddGoldEdgeLines(marker.transform, 1f);
                string next = bigIndex < Ch1NextStageMarkers.Length - 1 ? StringTable.F("campaignmappresenter_twolevel.to_stage", "TO STAGE {0}", (bigIndex + 2)) : StringTable.T("campaignmappresenter_twolevel.to_chapter_2", "TO CHAPTER 2");
                Text mt = UISharedFoundation.CreateText(marker.transform, "Text", next + "  >", UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.92f, 0.78f, 0.5f), true, new Vector2(mw, mh));
                mt.fontSize = 24; mt.fontStyle = FontStyle.Bold; mt.raycastTarget = false; UISharedFoundation.ApplyTextShadow(mt);
                if (HomeArtBoundLayout.CinzelBold() != null) mt.font = HomeArtBoundLayout.CinzelBold();
                UISharedFoundation.StretchFull(mt.rectTransform);
            }

            // Header strip: chapter and big stage.
            var hdr = new GameObject("Level2Header", typeof(RectTransform), typeof(Image));
            hdr.transform.SetParent(view, false);
            SetScreenRectFromTopLeftPixels(hdr.GetComponent<RectTransform>(), 232f, 36f, 1010f, 108f);
            Image hi = hdr.GetComponent<Image>(); hi.color = new Color(0.03f, 0.04f, 0.07f, 0.88f); hi.raycastTarget = false;
            HomeArtBoundLayout.AddGoldEdgeLines(hdr.transform, 1f);
            string chapterNo = subs[0].stageId.Substring(0, subs[0].stageId.IndexOf('-'));
            Text ht = UISharedFoundation.CreateText(hdr.transform, "Text", StringTable.F("campaignmappresenter_twolevel.chapter", "CHAPTER {0}  -  STAGE {1}", chapterNo, (bigIndex + 1)), UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.94f, 0.84f), true, new Vector2(778f, 72f));
            ht.fontSize = 32; ht.fontStyle = FontStyle.Bold; ht.raycastTarget = false; UISharedFoundation.ApplyTextShadow(ht);
            if (HomeArtBoundLayout.CinzelBold() != null) ht.font = HomeArtBoundLayout.CinzelBold();
            UISharedFoundation.StretchFull(ht.rectTransform);

            // Its own Back (48,32,160x96): Level 2 -> Level 1.
            UiBackButton.Create(view, CloseBigStagePanel, "Btn_Level2Back");
            return true;
        }

        /// <summary>Opens (or re-renders) the right-hand panel for big stage <paramref name="bigIndex"/>; <paramref name="subStageId"/> selects a row
        /// (null = the first unlocked, not yet cleared sub-stage, else the first row).</summary>
        private void OpenBigStagePanel(int bigIndex, string subStageId)
        {
            if (chapterViewObj == null || _bigGroups == null || bigIndex < 0 || bigIndex >= _bigGroups.Count) return;
            RefreshPersistentStatusText();
            CloseBigStagePanel();
            _selectedBigStage = bigIndex;
            List<CampaignStageData> subs = _bigGroups[bigIndex];
            PlayerProfile profile = SaveSystem.CurrentProfile;
            string mapSelectId = subStageId;

            if (string.IsNullOrEmpty(subStageId))
            {
                CampaignStageData pick = subs.Find(s => s.isUnlocked && !CampaignBigStages.IsStageCleared(profile, s)) ?? subs[0];
                subStageId = pick.stageId;
            }
            _selectedSubStageId = subStageId;
            CampaignStageData selected = subs.Find(s => s.stageId == subStageId) ?? subs[0];

            bool mapView = BuildLevel2Map(bigIndex, subs, profile, selected.stageId);

            // Plain view: panel (544x845) at the right (safe area right edge 1872). Map view (CR-54): a floating 520x520 card ANCHORED to the selected spot: to its right when
            // there is room, else to its left, vertically centred on the spot inside the safe area; it moves with the selection and is replaced, not docked.
            float px = 1328f, py = 104f, pw = mapView ? 400f : 544f, ph = mapView ? 400f * 610f / 938f : 845f;      // CR-320: about 330 wide, the Stage_Card_Parchment aspect // WH-76.1: the Stage_Card_Parchment piece at its native aspect
            if (mapView)
            {
                // CR-57 (UX75 floating stage card): the card stands ABOVE its spot's banner, nudged to the side with more room; below the spot when there is no room above.
                Vector2 spot = _level2SpotCenters.TryGetValue(selected.stageId, out Vector2 sc) ? sc : new Vector2(1400f, 600f);
                px = Mathf.Clamp(spot.x < 960f ? spot.x - 60f : spot.x - pw + 60f, 48f, 1872f - pw);
                py = spot.y - 70f - ph;
                if (py < 120f) py = spot.y + 90f;
                py = Mathf.Clamp(py, 120f, 1048f - ph);
            }
            SheetW = pw; SheetH = ph;
            _bigStagePanelObj = new GameObject("BigStagePanel", typeof(RectTransform), typeof(Image));
            _bigStagePanelObj.transform.SetParent(mapView ? _level2MapObj.transform : chapterViewObj.transform, false);
            SetScreenRectFromTopLeftPixels(_bigStagePanelObj.GetComponent<RectTransform>(), px, py, px + pw, py + ph);
            Image back = _bigStagePanelObj.GetComponent<Image>();
            back.color = new Color(0.03f, 0.05f, 0.10f, 0.94f);
            back.raycastTarget = true; // a panel tap never falls through to the map
            Transform panel = _bigStagePanelObj.transform;
            if (mapView)
            {
                back.sprite = Kit("Campaign_StageInfo_FrameRing"); back.type = Image.Type.Simple; back.preserveAspect = false; back.color = Color.white; // the parchment card (it is the surface; no dark slab, no gold edge lines)
                BuildFloatingStageCard(panel, selected, pw, ph);
                // CR-320 (UX75): the NEXT stage floats over its own marker too, as a second card (a child of this panel so it closes with it)
                int ni = subs.FindIndex(x => x.stageId == selected.stageId) + 1;
                if (ni > 0 && ni < subs.Count && _level2SpotCenters.TryGetValue(subs[ni].stageId, out Vector2 nspot))
                {
                    float nx = Mathf.Clamp(nspot.x < 960f ? nspot.x - 60f : nspot.x - pw + 60f, 48f, 1872f - pw), ny = nspot.y - 70f - ph; if (ny < 120f) ny = nspot.y + 90f; ny = Mathf.Clamp(ny, 120f, 1048f - ph);
                    if (Mathf.Abs(nx - px) < pw && Mathf.Abs(ny - py) < ph) nx = Mathf.Min(px + pw + 12f, 1872f - pw);      // CR-320: the two cards never overlap
                    var nc = new GameObject("NextStageCard", typeof(RectTransform), typeof(Image)); nc.transform.SetParent(panel, false);
                    var nr = (RectTransform)nc.transform; nr.anchorMin = new Vector2((nx - px) / pw, 1f - (ny - py + ph) / ph); nr.anchorMax = new Vector2((nx - px + pw) / pw, 1f - (ny - py) / ph); nr.offsetMin = nr.offsetMax = Vector2.zero;
                    Image ni2 = nc.GetComponent<Image>(); ni2.sprite = Kit("Campaign_StageInfo_FrameRing"); ni2.preserveAspect = false; ni2.raycastTarget = true;
                    BuildFloatingStageCard(nc.transform, subs[ni], pw, ph);
                }
                chapterViewObj.transform.SetAsLastSibling();
                return;
            }

            Image frame = AddPanelKit(panel, "Frame", "Campaign_StagePanel_FrameRing", 0f, 0f, pw, ph, true);
            AddPanelKit(panel, "OrnamentLeft", "Campaign_Panel_DragonOrnament_Left", 12f, 14f, 113f, 124f, false);
            AddPanelKit(panel, "OrnamentRight", "Campaign_Panel_DragonOrnament_Right", pw - 117f - 70f, 22f, 117f, 108f, false);

            CampaignBigStages.BigState state = CampaignBigStages.StateOf(subs, profile);
            string stateLabel = state == CampaignBigStages.BigState.Cleared ? StringTable.T("campaignmappresenter_twolevel.cleared", "WON") : state == CampaignBigStages.BigState.Playable ? StringTable.T("campaignmappresenter_twolevel.playable", "PLAYABLE") : StringTable.T("campaignmappresenter_twolevel.locked", "LOCKED");
            AddPanelText(panel, "PanelTitle", StringTable.F("campaignmappresenter_twolevel.stage", "STAGE {0}", (bigIndex + 1)), 130f, 18f, 284f, 44f, 30, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.84f), true);
            AddPanelText(panel, "PanelState", stateLabel, 130f, 62f, 284f, 32f, 24, TextAnchor.MiddleCenter,
                state == CampaignBigStages.BigState.Playable ? new Color(0.45f, 0.95f, 0.65f) : new Color(0.92f, 0.86f, 0.7f), false);

            // CR-49 (N-08 / N-18): no close button on the sheet in either view - the one shared Back (plain view) / the Level 2 Back (map view) leaves it.

            // Sub-stage rows (plain view only: in map view the spots select the sub-stage).
            const float rowTop = 130f, rowH = 62f, rowGap = 4f;
            for (int i = 0; i < subs.Count && !mapView; i++)
            {
                CampaignStageData s = subs[i];
                bool cleared = CampaignBigStages.IsStageCleared(profile, s);
                bool open = s.isUnlocked || cleared;
                GameObject row = new GameObject("ChapterStage_" + s.stageId, typeof(RectTransform), typeof(Image), typeof(Button));
                row.transform.SetParent(panel, false);
                PlacePanel(row.GetComponent<RectTransform>(), 24f, rowTop + i * (rowH + rowGap), pw - 48f, rowH, pw, ph);
                Image ri = row.GetComponent<Image>();
                bool isSel = s.stageId == selected.stageId;
                ri.color = isSel ? new Color(0.10f, 0.20f, 0.17f, 0.95f) : new Color(0.05f, 0.08f, 0.13f, 0.9f);
                ri.raycastTarget = true;
                Button rb = row.GetComponent<Button>();
                rb.targetGraphic = ri;
                rb.transition = Selectable.Transition.None;
                rb.interactable = open;
                string captured = s.stageId;
                rb.onClick.AddListener(() => OpenBigStagePanel(_selectedBigStage, captured));
                if (isSel) HomeArtBoundLayout.AddGoldEdgeLines(row.transform, 2f);

                string medalName = cleared ? "Campaign_Node_Cleared" : s.isUnlocked ? "Campaign_Node_Playable" : "Campaign_Node_Locked";
                GameObject medal = new GameObject("Medal", typeof(RectTransform), typeof(Image));
                medal.transform.SetParent(row.transform, false);
                PlacePanel(medal.GetComponent<RectTransform>(), 8f, 8f, 46f, 46f, pw - 48f, rowH);
                Image mi = medal.GetComponent<Image>();
                mi.sprite = OptionalBattleArt.BossNode(Kit_PieceOf(medalName), OptionalBattleArt.IsBossGroup(bigIndex, _bigGroups.Count) && ReferenceEquals(s, subs[subs.Count - 1]), OptionalBattleArt.ResourcesLoader, () => Kit(medalName));      // CR-463
                mi.preserveAspect = true;
                mi.raycastTarget = false;

                GameObject label = CreateWellTextStatic(row.transform, "Label", s.stageId + " " + s.title, 22, TextAnchor.MiddleLeft);
                PlacePanel(label.GetComponent<RectTransform>(), 62f, 2f, pw - 48f - 74f, rowH - 4f, pw - 48f, rowH);
                Text lt = label.GetComponent<Text>();
                FitWellText(lt, 22, 22, TextAnchor.MiddleLeft);
                lt.color = open ? new Color(0.98f, 0.94f, 0.84f) : new Color(0.6f, 0.6f, 0.62f);
                UISharedFoundation.ApplyTextShadow(lt);
            }

            BuildSubStageDetail(panel, selected, mapView ? 104f : rowTop + subs.Count * (rowH + rowGap) + 8f, pw, ph);
            chapterViewObj.transform.SetAsLastSibling();
        }

        private static void PlacePanel(RectTransform r, float x, float y, float w, float h, float pw, float ph)
        {
            r.anchorMin = new Vector2(x / pw, 1f - (y + h) / ph);
            r.anchorMax = new Vector2((x + w) / pw, 1f - y / ph);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        private static Image AddPanelKit(Transform panel, string name, string sprite, float x, float y, float w, float h, bool sliced)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            PlacePanel(go.GetComponent<RectTransform>(), x, y, w, h, SheetW, SheetH);
            Image img = go.GetComponent<Image>();
            img.sprite = Kit(sprite);
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }

        private static Text AddPanelText(Transform panel, string name, string content, float x, float y, float w, float h, int size, TextAnchor anchor, Color color, bool bold)
        {
            GameObject go = CreateWellTextStatic(panel, name, content, size, anchor);
            PlacePanel(go.GetComponent<RectTransform>(), x, y, w, h, SheetW, SheetH);
            Text t = go.GetComponent<Text>();
            FitWellText(t, size, Mathf.Min(22, size), anchor);
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }

        /// <summary>The selected battle's detail, as the current stage detail shows it: description, enemy, rewards and the launch button. PLAY runs the
        /// exact same gate -> pre-story -> AttemptLaunch path as the old Launch Battle.</summary>
        private void BuildSubStageDetail(Transform panel, CampaignStageData stage, float top, float pw, float ph)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile;
            bool cleared = CampaignBigStages.IsStageCleared(profile, stage);

            // Description (stage info frame).
            AddPanelKit(panel, "StageInfoFrame", "Campaign_StageInfo_FrameRing", 24f, top, pw - 48f, 150f, true);
            AddPanelText(panel, "StageTitle", StringTable.F("campaignmappresenter_twolevel.stage_f2", "STAGE {0}: {1}", stage.stageId, stage.title), 38f, top + 6f, pw - 76f, 40f, 24, TextAnchor.MiddleLeft, new Color(0.98f, 0.94f, 0.84f), true);
            AddPanelText(panel, "Desc", stage.description, 38f, top + 52f, pw - 76f, 94f, 22, TextAnchor.UpperLeft, Color.white, false);

            // Enemy and reward slots.
            float slotTop = top + 158f;
            AddPanelKit(panel, "EnemySlot", "Campaign_EnemySlot_FrameRing", 24f, slotTop, 236f, 84f, true);
            AddPanelText(panel, "Enemy", string.IsNullOrEmpty(stage.enemyName) ? StringTable.T("campaignmappresenter_twolevel.enemy_unavailable", "Enemy revealed on arrival.") : StringTable.F("campaignmappresenter_twolevel.enemy", "Enemy: {0}", stage.enemyName), 34f, slotTop + 6f, 216f, 72f, 22, TextAnchor.MiddleCenter, Color.white, false);
            var rewards = new List<string>();
            if (stage.goldReward > 0) rewards.Add($"{stage.goldReward} Gold");
            if (stage.gemReward > 0) rewards.Add($"{stage.gemReward} Gems");
            if (rewards.Count == 0) rewards.Add(StringTable.T("campaignmappresenter_twolevel.rewards_unavailable", "Rewards shown when the stage opens."));
            for (int i = 0; i < rewards.Count && i < 2; i++)
            {
                float rx = 272f + i * 124f;
                AddPanelKit(panel, "RewardSlot_" + i, "Campaign_RewardSlot_FrameRing", rx, slotTop, 116f, 84f, true);
                AddPanelText(panel, "Reward_" + i, rewards[i], rx + 6f, slotTop + 6f, 104f, 72f, 22, TextAnchor.MiddleCenter, Color.white, false);
            }

            // PLAY (or the existing locked / Gate states).
            bool gateBlocked = stage.isUnlocked && IsStageBlockedByGate(stage);
            string launchLabel = !stage.isUnlocked ? StringTable.T("campaignmappresenter_twolevel.chapter_locked", "CHAPTER LOCKED") : gateBlocked ? StringTable.T("campaignmappresenter_twolevel.upgrade_gate", "UPGRADE GATE") : StringTable.T("campaignmappresenter_twolevel.play", "PLAY");
            float playTop = Mathf.Min(slotTop + 94f, ph - 108f);
            GameObject play = new GameObject("Btn_Launch", typeof(RectTransform), typeof(Image), typeof(Button));
            play.transform.SetParent(panel, false);
            PlacePanel(play.GetComponent<RectTransform>(), 51f, playTop, 442f, 96f, pw, ph);
            Image pi = play.GetComponent<Image>();
            pi.sprite = Kit("Campaign_PlayButton_Empty");
            pi.type = Image.Type.Simple;
            pi.preserveAspect = false;
            pi.raycastTarget = true;
            pi.color = stage.isUnlocked ? Color.white : new Color(0.55f, 0.55f, 0.58f, 1f);
            Button pb = play.GetComponent<Button>();
            pb.targetGraphic = pi;
            pb.transition = Selectable.Transition.None;
            pb.interactable = stage.isUnlocked;
            CampaignStageData captured = stage;
            pb.onClick.AddListener(() => PressLaunchFromPanel(captured));
            GameObject pl = CreateWellTextStatic(play.transform, "Text", launchLabel, 32, TextAnchor.MiddleCenter);
            UISharedFoundation.StretchFull(pl.GetComponent<RectTransform>());
            Text plt = pl.GetComponent<Text>();
            FitWellText(plt, 32, 22, TextAnchor.MiddleCenter);
            plt.fontStyle = FontStyle.Bold;
            plt.color = !stage.isUnlocked ? new Color(0.7f, 0.7f, 0.7f, 0.85f) : gateBlocked ? new Color(1f, 0.86f, 0.4f) : Color.white;
            UISharedFoundation.ApplyTextShadow(plt);
            if (cleared) { /* a cleared battle can be replayed: same PLAY path */ }
        }

        /// <summary>CR-57 (UX75): the floating stage card of the Level 2 map: the S-N label, the stage's own title, reward wells for the rewards the stage really has
        /// (Gold, Materials, Gems) and ENTER (the existing PLAY path: Gate first, pre-story, then AttemptLaunch; same locked / Gate states). Runtime text and data only.</summary>
        private void BuildFloatingStageCard(Transform panel, CampaignStageData stage, float pw, float ph)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile;
            Color ivory = new Color(0.98f, 0.94f, 0.84f), gold = new Color(0.92f, 0.78f, 0.5f), ink = new Color(0.18f, 0.12f, 0.06f);
            // Stage_Card_Parchment (938x610): the dark title plate at the top (y 0.04-0.19), the parchment (y 0.24-0.80), the footer plate and the pointer under it
            // QA pass: the number sits on the parchment in dark ink (on the title plate the ornament diamond covered it); the stage name line is dropped (no room at card size, the number is the identity as in UX75)
            Text id = AddPanelText(panel, "StageLabel", stage.stageId, pw * 0.2f, ph * 0.235f, pw * 0.6f, ph * 0.12f, 34, TextAnchor.MiddleCenter, ink, true);
            if (HomeArtBoundLayout.CinzelBold() != null) id.font = HomeArtBoundLayout.CinzelBold();

            // three separate Campaign3DV1 star sockets, runtime-filled from the real cleared state, at their native aspect (164:155)
            int stars = CampaignBigStages.IsStageCleared(profile, stage) ? 3 : 0;
            float starW = 44f, starH = starW * 155f / 164f, starGap = 12f;
            float starLeft = (pw - (starW * 3f + starGap * 2f)) * 0.5f, starTop = ph * 0.375f;
            for (int i = 0; i < 3; i++)
            {
                string socket = i < stars ? "Campaign_Star_Filled_" : "Campaign_Star_Empty_";
                Image si = AddPanelKit(panel, "StarSocket_" + (i + 1), socket + (i + 1), starLeft + i * (starW + starGap), starTop, starW, starH, false);
                si.preserveAspect = true;
            }

            // the rewards the stage really has: the existing CurrencyIcons plus the amount on one row (no empty wells)
            var wells = new List<(CurrencyKind kind, string amount)>();
            if (stage.goldReward > 0) wells.Add((CurrencyKind.Gold, stage.goldReward.ToString()));
            if (stage.materialsReward > 0) wells.Add((CurrencyKind.Materials, stage.materialsReward.ToString()));
            if (stage.gemReward > 0) wells.Add((CurrencyKind.Gems, stage.gemReward.ToString()));
            float cellW = 96f, rowW2 = wells.Count * cellW, rewardTop = starTop + starH + 3f;
            for (int i = 0; i < wells.Count; i++)
            {
                float wx = (pw - rowW2) * 0.5f + i * cellW;
                Image icon = AddPanelKit(panel, "RewardIcon_" + i, "Campaign_RewardSlot_FrameRing", wx + 6f, rewardTop + 2f, 30f, 30f, false);
                icon.sprite = CurrencyIcons.Get(wells[i].kind, 32f); icon.preserveAspect = true; icon.color = Color.white; icon.enabled = icon.sprite != null;
                AddPanelText(panel, "RewardAmount_" + i, wells[i].amount, wx + 38f, rewardTop, cellW - 42f, 34f, 22, TextAnchor.MiddleLeft, ink, true);
            }

            // ENTER on the footer, all three states the same on-screen rect (Pressed / Disabled are 1735 px wide in the kit, Normal 713): the press also tints and moves the plate
            bool gateBlocked = stage.isUnlocked && IsStageBlockedByGate(stage);
            string launchLabel = !stage.isUnlocked ? StringTable.T("campaignmappresenter_twolevel.locked", "LOCKED") : gateBlocked ? StringTable.T("campaignmappresenter_twolevel.upgrade_gate", "UPGRADE GATE") : StringTable.T("campaignmappresenter_twolevel.enter", "ENTER");
            GameObject enter = new GameObject("Btn_Launch", typeof(RectTransform), typeof(Image), typeof(Button));
            enter.transform.SetParent(panel, false);
            float ew = pw * 0.62f, eh = ew * 144f / 713f;
            PlacePanel(enter.GetComponent<RectTransform>(), (pw - ew) * 0.5f, ph * 0.745f, ew, eh, pw, ph);
            Image ei = enter.GetComponent<Image>();
            ei.sprite = Kit("Campaign_PlayButton_Empty"); ei.type = Image.Type.Simple; ei.preserveAspect = false; ei.raycastTarget = true;
            ei.color = stage.isUnlocked ? Color.white : new Color(0.55f, 0.55f, 0.58f, 1f);
            Button eb = enter.GetComponent<Button>();
            eb.targetGraphic = ei; eb.transition = Selectable.Transition.SpriteSwap; eb.interactable = stage.isUnlocked;
            eb.spriteState = new SpriteState { pressedSprite = Kit("Button_Enter_Pressed"), disabledSprite = Kit("Button_Enter_Disabled"), highlightedSprite = ei.sprite, selectedSprite = ei.sprite };
            CampaignStageData captured = stage;
            eb.onClick.AddListener(() => PressLaunchFromPanel(captured));
            GameObject label = CreateWellTextStatic(enter.transform, "Text", launchLabel, 30, TextAnchor.MiddleCenter);
            UISharedFoundation.StretchFull(label.GetComponent<RectTransform>());
            Text lt = label.GetComponent<Text>();
            FitWellText(lt, 30, 22, TextAnchor.MiddleCenter);
            lt.fontStyle = FontStyle.Bold;
            lt.color = !stage.isUnlocked ? new Color(0.7f, 0.7f, 0.7f, 0.85f) : gateBlocked ? new Color(1f, 0.86f, 0.4f) : Color.white;
            if (HomeArtBoundLayout.CinzelBold() != null) lt.font = HomeArtBoundLayout.CinzelBold();
            UISharedFoundation.ApplyTextShadow(lt);
            var feel = enter.AddComponent<CampaignPressFeel>(); feel.Plate = ei; feel.Label = lt.rectTransform;
        }

        /// <summary>The existing Launch Battle behaviour, unchanged: Gate first (read-only, routes to Empire), then the stage's pre-story, then AttemptLaunch.</summary>
        private void PressLaunchFromPanel(CampaignStageData stage)
        {
            ReturnStageId = stage.stageId; // BACK-6 / N-49: set BEFORE the Gate branch so Back from Empire reopens this stage's sheet
            if (IsStageBlockedByGate(stage))
            {
                ShowGateBlocked();
                return;
            }

            string storyKey = $"{stage.stageId}_pre";
            MyriadOfDragons.Story.StorySequence seq = MyriadOfDragons.Story.StoryDatabase.GetSequence(storyKey);
            if (seq != null) { Debug.Log("[Battle] story " + storyKey + " opens before the battle"); MyriadOfDragons.Story.StoryOverlayPresenter.PlaySequence(seq, () => AttemptLaunch(stage)); }
            else AttemptLaunch(stage);
        }
    }

    /// <summary>CR-70: the pulse of the playable Level 2 spot. The scale is a pure function of time (<see cref="ScaleAt"/>), so it is testable; the component only supplies the clock.</summary>
    public sealed class SpotPulse : MonoBehaviour
    {
        public const float Period = 1.4f, Amplitude = 0.10f;
        private float _t;
        public static float ScaleAt(float seconds) => 1f + Amplitude * (0.5f - 0.5f * Mathf.Cos(seconds * Mathf.PI * 2f / Period));
        private void Update() { _t += Time.unscaledDeltaTime; transform.localScale = Vector3.one * ScaleAt(_t); }
        private void OnDisable() => transform.localScale = Vector3.one;
    }

    /// <summary>A thick polyline drawn as a quad strip (screen px, top-left origin on the 1920x1080 reference, scaled to the rect). Used for the Campaign route.</summary>
    public sealed class CampaignRouteGraphic : MaskableGraphic
    {
        private List<Vector2> _points = new List<Vector2>();
        private float _thickness = 8f;

        public void Set(List<Vector2> points, float thickness, Color c)
        {
            _points = points ?? new List<Vector2>();
            _thickness = thickness;
            color = c;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_points.Count < 2) return;
            Rect r = rectTransform.rect;
            Vector2 ToLocal(Vector2 p) => new Vector2(r.xMin + p.x / 1920f * r.width, r.yMax - p.y / 1080f * r.height);
            float half = _thickness * 0.5f;
            // Per-point normal (average of the two adjacent segment normals) so the strip bends smoothly with no gaps at the joins.
            Vector2[] left = new Vector2[_points.Count], right = new Vector2[_points.Count];
            for (int i = 0; i < _points.Count; i++)
            {
                Vector2 prev = _points[Mathf.Max(0, i - 1)], next = _points[Mathf.Min(_points.Count - 1, i + 1)];
                Vector2 dir = (next - prev); if (dir.sqrMagnitude < 1e-6f) dir = Vector2.right; dir.Normalize();
                Vector2 n = new Vector2(-dir.y, dir.x) * half;
                left[i] = ToLocal(_points[i] + n); right[i] = ToLocal(_points[i] - n);
            }
            UIVertex v = UIVertex.simpleVert; v.color = color;
            for (int i = 0; i < _points.Count; i++)
            {
                v.position = left[i]; vh.AddVert(v);
                v.position = right[i]; vh.AddVert(v);
            }
            for (int i = 0; i + 1 < _points.Count; i++)
            {
                int a = i * 2;
                vh.AddTriangle(a, a + 1, a + 2);
                vh.AddTriangle(a + 1, a + 3, a + 2);
            }
        }
    }
}
