using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-470: the lane rules on the battle PLACING screen (approved mock UX80_BattleFormationV3: "Front +1 ATK", "Middle +1 HP", "Back +2 Energy per clash"). One legend of three plates along the front edge of the player's board, in the band between the board rim and the hand tray:
    /// the existing Battle3DV1 lane plate (Plate_Lane_Player) with the existing lane plaque (Plaque_Lane_Front / Shield / Swirl _Blue) in its window, the lane name and its bonus in 22 px text. The numbers are READ from the rules constants
    /// (<see cref="BattleController.FrontLaneAttackBonus"/>, <see cref="BattleController.MiddleLaneHealthBonus"/>, <see cref="BattleController.BackLaneEnergyPerCard"/>), never typed here, so a tuning change shows up. Texts go through StringTable keys (battlelanelegend.*).
    /// Why a legend and not a label at the left of each row: on the real board the left side of the front and middle rows is the spell rail (x 10 to 186, CR-454) and the space between two rows is the head room of the figures standing in the row below; the band under the board is the only free strip. Shown while placing, hidden in combat (BattleArenaV3View.SetTray).
    /// </summary>
    public static class BattleLaneLegend
    {
        public const int FontPx = 22, MinFitPx = 17;      // the readability floor of the Battle HUD text
        public const string PlateResource = "UI/Battle3DV1/pieces/Plate_Lane_Player";
        public const float PlateW = 340f, PlateH = 44f, Gap = 30f, Left = 420f, Top = 740f;      // CR-536: three one-line texts centred under the board (Placing v4: FRONT +1 ATK / MIDDLE +1 HP / BACK +2 ENERGY PER CLASH)      // Top is the fallback; the plates stand just below the board edge, see PlateTop
        public static readonly Lane[] Lanes = { Lane.Front, Lane.Middle, Lane.Back };

        /// <summary>CR-483: just below the lowest slot plinth of the player's board (2 px air), never lower than the old fixed line, so the plates sit on the board edge and not on the hand tray frame.</summary>
        public static float PlateTop => Mathf.Min(Top, Mathf.Max(BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.FilePlayerPlinth(2, 0)).yMax, BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.FilePlayerPlinth(2, 2)).yMax) + 2f);
        public static Rect PlateRect(int index) => new Rect(Left + index * (PlateW + Gap), PlateTop, PlateW, PlateH);

        public static string PlaqueResource(Lane lane) => "UI/Battle3DV1/pieces/" + (lane == Lane.Front ? "Plaque_Lane_Front_Blue" : lane == Lane.Middle ? "Plaque_Lane_Shield_Blue" : "Plaque_Lane_Swirl_Blue");

        /// <summary>The bonus value of a lane, read from the rules code.</summary>
        public static int BonusValue(Lane lane) => lane == Lane.Front ? BattleController.FrontLaneAttackBonus : lane == Lane.Middle ? BattleController.MiddleLaneHealthBonus : BattleController.BackLaneEnergyPerCard;

        public static string NameText(Lane lane) => lane == Lane.Front ? StringTable.T("battlelanelegend.front", "Front") : lane == Lane.Middle ? StringTable.T("battlelanelegend.middle", "Middle") : StringTable.T("battlelanelegend.back", "Back");

        public static string BonusText(Lane lane)
        {
            int v = BonusValue(lane);
            if (lane == Lane.Front) return StringTable.F("battlelanelegend.bonus_atk", "+{0} ATK", v);
            if (lane == Lane.Middle) return StringTable.F("battlelanelegend.bonus_hp", "+{0} HP", v);
            if (BattleRules.V2Rules) return BattleV2HudLogic.BackLaneCaption();      // P2428: the Back lane pays Resource under V2
            return StringTable.F("battlelanelegend.bonus_energy", "+{0} Resource", BattleV2HudLogic.NumberText(BattleRules.BackLaneResourcePerClash)) + " " + StringTable.T("battlelanelegend.per_clash", "per clash");
        }

        /// <summary>The whole legend of one lane as it reads on screen ("Front +1 ATK").</summary>
        public static string FullText(Lane lane) => NameText(lane) + " " + BonusText(lane);

        /// <summary>Builds the three plates under <paramref name="parent"/> (the 1920x1080 arena container) and returns the root; hidden by the caller outside placing.</summary>
        public static GameObject Build(Transform parent, Font font)
        {
            var root = new GameObject("LaneLegend", typeof(RectTransform)); root.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)root.transform, new Rect(0f, 0f, 1920f, 1080f));
            Sprite plate = Resources.Load<Sprite>(PlateResource);
            for (int i = 0; i < Lanes.Length; i++)
            {
                Lane lane = Lanes[i]; Rect r = PlateRect(i);
                var pgo = new GameObject("LaneLegend_" + lane, typeof(RectTransform), typeof(Image)); pgo.transform.SetParent(root.transform, false);
                BattleArenaV3View.SetCanvasRect((RectTransform)pgo.transform, r);
                Image pim = pgo.GetComponent<Image>(); pim.raycastTarget = false;
                pim.sprite = ArcaneUiSprites.Disc(); pim.color = new Color(0.02f, 0.03f, 0.06f, 0.6f);      // FR: a small dark pill (alpha .6) behind each caption so it reads as a label, not stray text on the board rim
                if (lane == Lane.Back) { pim.raycastTarget = true; pgo.AddComponent<HoldTip>().Source = () => BattleRules.V2Rules ? BattleV2HudLogic.BackLaneRuleText() : null; }      // P2428: the Back lane rule sentence (V2) on a hold

                Sprite plaque = null;      // CR-536: no plaque icon either
                if (plaque != null)
                {
                    var igo = new GameObject("Plaque", typeof(RectTransform), typeof(Image)); igo.transform.SetParent(pgo.transform, false);
                    var ir = (RectTransform)igo.transform; ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0.5f, 0.5f); ir.anchoredPosition = new Vector2(0.115f * r.width, 0f); ir.sizeDelta = new Vector2(50f, 40f);
                    Image iim = igo.GetComponent<Image>(); iim.sprite = plaque; iim.preserveAspect = true; iim.raycastTarget = false;
                }

                var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text)); tgo.transform.SetParent(pgo.transform, false);
                var tr = (RectTransform)tgo.transform; tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(1f, 1f); tr.offsetMin = tr.offsetMax = Vector2.zero;
                Text t = tgo.GetComponent<Text>(); t.font = font; t.fontSize = FontPx; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 0.9f;
                t.supportRichText = true;
                t.text = "<color=#F3E2B0>" + NameText(lane) + "</color>  <color=#9BE8CF>" + BonusText(lane) + "</color>";
                float boxW = (tr.anchorMax.x - tr.anchorMin.x) * r.width;      // CR-530: "+1 Energy per clash" needs 263 px at 22 px in a 211 px box: step the font down (to MinFitPx) until the widest line fits; the box is not widened and nothing wraps
                while (t.fontSize > MinFitPx && t.preferredWidth > boxW) t.fontSize--;
                t.fontSize = Mathf.Min(t.fontSize, 20);      // FR: 20 px captions
                float pillW = Mathf.Min(PlateW, t.preferredWidth + 48f), pillH = 32f;
                BattleArenaV3View.SetCanvasRect((RectTransform)pgo.transform, new Rect(r.center.x - pillW * 0.5f, r.y + (r.height - pillH) * 0.5f, pillW, pillH));      // centred on its plate slot
                var ol = tgo.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.95f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            }
            root.SetActive(false);
            return root;
        }
    }
}
