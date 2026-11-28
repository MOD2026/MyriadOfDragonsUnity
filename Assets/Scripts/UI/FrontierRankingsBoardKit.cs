using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-224: the UX74_Rankings board from the FrontierV3_3DV1 kit (FR_R_* and RK_* pieces), review build only (demo rows: the ranking data carries no
    /// Activities / Rarity / Co-op / Time columns). Every rect is in 1920x1080 frame px (top-left origin), the pieces at their native size unless the mock stretches them.
    /// Tabs re-draw the board; the rows are fixed demo data.</summary>
    public static class FrontierRankingsBoardKit
    {
        private const string K = "FrontierV3_3DV1", Hub = "ActivitiesHub3DV1";
        private static readonly Color Gold = Guild3D.Gold, Ivory = Guild3D.Ivory, Muted = Guild3D.Muted, Ink = new Color(0.16f, 0.10f, 0.04f, 1f);

        private static readonly string[] TabName = { "EVENT", "CONTRIBUTION", "COMBAT", "BUILDER", "SCHOLAR" };
        private static readonly string[] TabSub = { "Special Activities", "Support the Frontier", "Battle Achievements", "Expand and Improve", "Discover and Research" };
        private static readonly string[] TabIcon = { "Icon_Crown", "Icon_Handshake", "Icon_Swords", "Icon_Gear", "Icon_Scroll" };
        private static readonly string[] Measure = { "Event Points", "Completed Activities", "Rarity Bonuses", "Co-op Multiplier", "Time Bonus" };

        private static readonly string[] Names = { "Nyxblade", "Kaelthas", "Lunara", "Dredan", "Mirelle", "Bromwick", "Elowen" };
        private static readonly string[] Points = { "98,610", "91,230", "87,550", "82,190", "76,880", "72,440", "68,900" };
        private static readonly string[] Acts = { "42", "38", "35", "33", "29", "27", "25" };
        private static readonly string[] Rarity = { "+18%", "+16%", "+15%", "+12%", "+11%", "+10%", "+9%" };
        private static readonly string[] Coop = { "x1.5", "x1.4", "x1.4", "x1.3", "x1.3", "x1.2", "x1.2" };
        private static readonly string[] Time = { "+9%", "+8%", "+7%", "+6%", "+6%", "+5%", "+5%" };
        private static readonly string[] Figs = { "hooded_rogue", "elf_wanderer", "forest_fairy", "barbarian", "dark_elf_witch", "dragon_helm_warrior", "elfangel" };

        public static void Build(Transform parent, int tab = 0)
        {
            Transform old = parent.Find("RankingsKit");
            if (old != null) { if (Application.isPlaying) Object.Destroy(old.gameObject); else Object.DestroyImmediate(old.gameObject); }
            var go = new GameObject("RankingsKit", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(1920f, 1080f);
            Transform r = go.transform;

            Image bdrop = Guild3D.Piece(r, "Backdrop", K, "Rankings_Backdrop_Valley_1920x1080", 0f, 0f, 1920f, 1080f); bdrop.transform.SetAsFirstSibling();
            Image tfill = Guild3D.Piece(r, "TitleFill", K, "FR_R_Period_ParchmentFill", 214f, 58f, 830f, 152f); tfill.color = new Color(0.04f, 0.07f, 0.11f, 0.9f);
            Sliced(Guild3D.Piece(r, "TitlePlate", K, "FR_M_Header_FrameRing", 214f, 58f, 830f, 152f));
            Guild3D.Piece(r, "Compass", K, "FR_R_CompassEmblem", 30f, 60f, 170f, 170f);
            Guild3D.Label(r, "Title", StringTable.T("frontierrankingsboardkit.frontier_rankings", "FRONTIER RANKINGS"), 220f, 66f, 820f, 92f, 68, Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(r, "Tagline", StringTable.T("frontierrankingsboardkit.bravery_builds_a_brighter_tomorrow", "BRAVERY BUILDS A BRIGHTER TOMORROW"), 224f, 160f, 760f, 36f, 22, Muted, false, TextAnchor.MiddleLeft);

            // scoring period (parchment) and rewards (dark ring with the chest)
            Guild3D.Piece(r, "PeriodFill", K, "FR_R_Period_ParchmentFill", 1060f, 98f, 438f, 128f);
            Sliced(Guild3D.Piece(r, "PeriodFrame", K, "FR_R_Period_ParchmentFrame", 1060f, 98f, 438f, 128f));
            Guild3D.Label(r, "PeriodLabel", StringTable.T("frontierrankingsboardkit.scoring_period", "SCORING PERIOD"), 1080f, 108f, 398f, 30f, 22, Ink, true);
            Guild3D.Label(r, "PeriodDates", StringTable.T("frontierrankingsboardkit.apr_01_2025_apr_30_2025", "APR 01, 2025 - APR 30, 2025"), 1068f, 138f, 422f, 46f, 26, Ink, true);
            Guild3D.Label(r, "PeriodEnds", StringTable.T("frontierrankingsboardkit.ends_in_5d_14h", "Ends in 5d 14h"), 1080f, 186f, 398f, 30f, 22, new Color(0.35f, 0.25f, 0.12f), false);
            Image rf = Guild3D.Piece(r, "RewardsFill", K, "FR_R_Period_ParchmentFill", 1512f, 98f, 365f, 128f); rf.color = new Color(0.05f, 0.07f, 0.10f, 0.95f);
            Sliced(Guild3D.Piece(r, "RewardsFrame", K, "FR_R_Rewards_FrameRing", 1512f, 98f, 365f, 128f));
            Guild3D.Piece(r, "Chest", Hub, "Icon_Crate", 1524f, 114f, 96f, 96f);
            Guild3D.Label(r, "RewardsLabel", StringTable.T("frontierrankingsboardkit.rewards", "REWARDS"), 1626f, 106f, 240f, 30f, 24, Gold, true);
            Guild3D.Label(r, "RewardsLine", StringTable.T("frontierrankingsboardkit.top_10_receive_exclusive_rewards", "Top 10 receive exclusive rewards"), 1626f, 136f, 240f, 40f, 20, Ivory, false);
            Button vr = Guild3D.PieceButton(r, "Btn_ViewRewards", K, "FR_R_ViewRewards_Button_Empty", 1636f, 178f, 218f, 44f, () => RankingRewardsPopup.Build(r, tab, TabName[tab], null));      // MT-83: the rewards popup (rules of the lit board and the rank bands)
            Guild3D.Field(vr.GetComponent<Image>(), K, "FR_R_ViewRewards_Button_Empty", "label_window", StringTable.T("frontierrankingsboardkit.view_rewards", "VIEW REWARDS"), 22, Ink, true, TextAnchor.MiddleCenter, "Text");

            // the five board tabs
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                float x = 102f + i * 344f;
                string piece = i == tab ? "FR_R_Tab_Active_Empty" : "FR_R_Tab_Idle_Empty";
                Button b = Guild3D.PieceButton(r, "Tab_" + i, K, piece, x, 240f, 340f, 78f, () => Build(parent, idx));
                Guild3D.Piece(b.transform, "Icon", Hub, TabIcon[i], 14f, 16f, 46f, 46f);
                Guild3D.Label(b.transform, "Name", TabName[i], 70f, 8f, 262f, 38f, 26, i == tab ? Ivory : Gold, true, TextAnchor.MiddleLeft);
                Guild3D.Label(b.transform, "Sub", TabSub[i], 70f, 44f, 262f, 28f, 18, Muted, false, TextAnchor.MiddleLeft);
            }

            // measures
            Guild3D.Piece(r, "Measures", K, "FR_R_MeasuresStrip_Empty", 102f, 326f, 1716f, 56f);
            Guild3D.Label(r, "MeasuresLabel", StringTable.T("frontierrankingsboardkit.measures", "MEASURES:"), 130f, 332f, 150f, 44f, 24, Gold, true, TextAnchor.MiddleLeft);
            float[] mx = { 300f, 640f, 960f, 1280f, 1610f };
            for (int i = 0; i < 5; i++) Guild3D.Label(r, "Measure_" + i, Measure[i], mx[i], 332f, 300f, 44f, 22, Ivory, false, TextAnchor.MiddleLeft);

            // podium: banner (portrait window, wreath), medal, name plate, points, stone
            Podium(r, 1, "RK_Banner_1_Red_Empty", "RK_Medal_1_Gold_Empty", "RK_PortraitWreath_Gold", "FR_R_Podium_1_Stone", 340f, 408f, 236f, 318f, 720f, 275f, 170f, "Valorian", "126,480", "conquistador");
            Podium(r, 2, "RK_Banner_2_Blue_Empty", "RK_Medal_2_Silver_Empty", "RK_PortraitWreath_Silver", "FR_R_Podium_2_Stone", 112f, 538f, 194f, 260f, 810f, 220f, 100f, "Seraphine", "118,720", "elfangel");
            Podium(r, 3, "RK_Banner_3_Green_Empty", "RK_Medal_3_Bronze_Empty", "RK_PortraitWreath_Bronze", "FR_R_Podium_3_Stone", 630f, 580f, 196f, 240f, 820f, 265f, 100f, "Thorgar", "103,940", "barbarian");

            // table: parchment with its ring, header, rows 4-10, your row
            Guild3D.Piece(r, "TableFill", K, "FR_R_Table_ParchmentFill", 916f, 402f, 972f, 584f);
            Sliced(Guild3D.Piece(r, "TableFrame", K, "FR_R_Table_FrameRing", 916f, 402f, 972f, 584f));
            string[] head = { StringTable.T("frontierrankingsboardkit.rank", "RANK"), StringTable.T("frontierrankingsboardkit.player", "PLAYER"), StringTable.T("frontierrankingsboardkit.event_points", "EVENT POINTS"), StringTable.T("frontierrankingsboardkit.activities", "ACTIVITIES"), StringTable.T("frontierrankingsboardkit.rarity", "RARITY"), StringTable.T("frontierrankingsboardkit.co_op", "CO-OP"), StringTable.T("frontierrankingsboardkit.time", "TIME") };
            float[] hx = { 936f, 1060f, 1230f, 1400f, 1530f, 1640f, 1740f }, hw = { 90f, 150f, 170f, 120f, 100f, 90f, 120f };
            for (int i = 0; i < head.Length; i++) Guild3D.Label(r, "Head_" + i, head[i], hx[i], 424f, hw[i], 34f, 20, Ink, true);
            for (int i = 0; i < 7; i++)
            {
                float y = 480f + i * 54f;
                Image rowImg = Guild3D.Piece(r, "Row_" + i, K, "FR_R_Row_Plate_Empty", 926f, y, 952f, 50f);
                Guild3D.Label(rowImg.transform, "Rank", (i + 4).ToString(), 10f, 0f, 90f, 50f, 30, Ink, true);
                Portrait(rowImg.transform, 112f, 5f, 40f, Figs[i]);
                Guild3D.Label(rowImg.transform, "Player", Names[i], 160f, 0f, 170f, 50f, 26, Ink, true, TextAnchor.MiddleLeft);
                Guild3D.Label(rowImg.transform, "Points", Points[i], 335f, 0f, 150f, 50f, 26, Ink, true);
                Guild3D.Label(rowImg.transform, "Acts", Acts[i], 490f, 0f, 110f, 50f, 24, Ink, false);
                Guild3D.Label(rowImg.transform, "Rarity", Rarity[i], 605f, 0f, 95f, 50f, 24, Ink, false);
                Guild3D.Label(rowImg.transform, "Coop", Coop[i], 705f, 0f, 85f, 50f, 24, Ink, false);
                Guild3D.Label(rowImg.transform, "Time", Time[i], 795f, 0f, 125f, 50f, 24, Ink, false);
            }
            Image you = Guild3D.Piece(r, "YouRow", K, "FR_R_YouRow_Teal_Empty", 912f, 872f, 975f, 76f);
            Guild3D.Piece(r, "YouArrow", K, "FR_R_YouArrow", 872f, 884f, 50f, 50f);
            Guild3D.Label(you.transform, "You", StringTable.T("frontierrankingsboardkit.you", "YOU"), 28f, 0f, 90f, 76f, 28, Ivory, true);
            Portrait(you.transform, 124f, 8f, 58f, "dragon_rider");
            Guild3D.Label(you.transform, "Player", "Aric", 190f, 0f, 150f, 76f, 28, Ivory, true, TextAnchor.MiddleLeft);
            Guild3D.Label(you.transform, "Points", "54,210", 345f, 0f, 145f, 76f, 28, Ivory, true);
            Guild3D.Label(you.transform, "Acts", "21", 495f, 0f, 110f, 76f, 24, Ivory, false);
            Guild3D.Label(you.transform, "Rarity", "+8%", 610f, 0f, 95f, 76f, 24, Ivory, false);
            Guild3D.Label(you.transform, "Coop", "x1.1", 710f, 0f, 85f, 76f, 24, Ivory, false);
            Guild3D.Label(you.transform, "Time", "+4%", 800f, 0f, 125f, 76f, 24, Ivory, false);
        }

        private static void Sliced(Image img) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }

        private static void PodiumPortrait(Transform banner, PlateField pw, float bw, float bh, int place)
        {
            Sprite sp = Guild3D.Get(K, "Podium_Portrait_" + place);
            if (sp == null) return;
            var go = new GameObject("PodiumPortrait", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(banner, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            float w = (pw.x1 - pw.x0) * bw, h = (pw.y1 - pw.y0) * bh;
            rt.anchoredPosition = new Vector2(pw.x0 * bw, -pw.y0 * bh); rt.sizeDelta = new Vector2(w, h);
            Image im = go.GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false;
        }

        private static void Portrait(Transform parent, float x, float y, float size, string fig)
        {
            Sprite sp = Resources.Load<Sprite>("UI/Standees/Figures3D/" + fig);
            if (sp == null) return;
            var go = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(size, size);
            Image im = go.GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false;
        }

        private static void Podium(Transform r, int place, string banner, string medal, string wreath, string stone, float bx, float by, float bw, float bh,
            float stoneY, float sw, float sh, string who, string pts, string fig)
        {
            Guild3D.Piece(r, "PodiumStone_" + place, K, stone, bx + bw * 0.5f - sw * 0.5f, stoneY, sw, sh);
            Image ban = Guild3D.Piece(r, "Banner_" + place, K, banner, bx, by, bw, bh);
            PlateField pw = PlateTextField.Load(banner, "portrait_window", Guild3D.FieldsPath(K));
            PodiumPortrait(ban.transform, pw, bw, bh, place);
            float wz = bw * 0.96f; Guild3D.Piece(r, "Wreath_" + place, K, wreath, bx + (bw - wz) * 0.5f, by + bh * 0.4f - wz * 0.5f, wz, wz);
            Image med = Guild3D.Piece(r, "Medal_" + place, K, medal, bx + bw * 0.5f - 62f, by - 74f, 124f, 108f);
            Guild3D.Field(med, K, medal, "number_window", place.ToString(), 44, Ivory, true, TextAnchor.MiddleCenter, "Number");
            Image plate = Guild3D.Piece(r, "NamePlate_" + place, K, "FR_R_PodiumName_Plate_Empty", bx + bw * 0.5f - 95f, by + bh * 0.66f, 190f, 41f);
            Guild3D.Field(plate, K, "FR_R_PodiumName_Plate_Empty", "label_window", who, 24, Ivory, true, TextAnchor.MiddleCenter, "Name");
            Guild3D.Label(r, "Points_" + place, pts, bx + bw * 0.5f - 95f, by + bh * 0.66f + 44f, 190f, 40f, 30, Gold, true);
        }
    }
}
