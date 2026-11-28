using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Shared tutorial callout overlay. Hosts supply the target rect for their screen;
    /// this file owns only the kit-framed pointer, highlight, NEXT and SKIP controls.</summary>
    public sealed class TutorialPointerOverlay : MonoBehaviour
    {
        public enum Step { Home, Campaign, BattleFormation, BattleCombat, Result, Deck, Shop, Empire }
        public static GameObject Show(Transform parent, Step step, Rect target, Action next, Action skip)
        {
            GameObject root = new GameObject("TutorialPointerOverlay", typeof(RectTransform)); root.transform.SetParent(parent, false);
            RectTransform rr = root.GetComponent<RectTransform>(); rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            GameObject canvasGo = new GameObject("TutorialPointerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 80;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            RectTransform cr = canvasGo.GetComponent<RectTransform>(); cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = cr.offsetMax = Vector2.zero;
            AddScrim(canvasGo.transform, target);
            AddPiece(canvasGo.transform, "Ring", "Ring_Highlight", target.x - 22f, target.y - 22f, target.width + 44f, target.height + 44f);
            AddPiece(canvasGo.transform, "Arrow", "Pointer_Arrow", target.xMax + 18f, target.center.y - 70f, 150f, 200f);
            AddPiece(canvasGo.transform, "Bubble", "Callout_Frame", Mathf.Clamp(target.xMax + 150f, 420f, 1180f), Mathf.Clamp(target.y - 20f, 70f, 610f), 610f, 220f);
            AddText(canvasGo.transform, "Instruction", Copy(step), Mathf.Clamp(target.xMax + 190f, 460f, 1220f), Mathf.Clamp(target.y + 35f, 120f, 660f), 530f, 120f);
            AddButton(canvasGo.transform, StringTable.T("tutorialpointeroverlay.next", "NEXT"), 1540f, 900f, next); AddButton(canvasGo.transform, StringTable.T("tutorialpointeroverlay.skip", "SKIP"), 1740f, 900f, skip);
            return canvasGo;
        }
        private static string Copy(Step step) => step switch
        {
            Step.Home => StringTable.T("tutorialpointeroverlay.welcome_to_myriad_of_dragons_start_h", "Welcome to Myriad of Dragons. Start here to choose your next adventure."),
            Step.Campaign => StringTable.T("tutorialpointeroverlay.choose_a_stage_on_the_campaign_map_t", "Choose a stage on the campaign map, then enter when your party is ready."),
            Step.BattleFormation => StringTable.T("tutorialpointeroverlay.arrange_your_cards_across_the_three", "Arrange your cards across the three lanes before starting the battle."),
            Step.BattleCombat => StringTable.T("tutorialpointeroverlay.watch_the_lanes_clash_and_use_your_a", "Watch the lanes clash and use your Avatar spells at the right moment."),
            Step.Result => StringTable.T("tutorialpointeroverlay.review_the_result_collect_your_rewar", "Review the result, collect your rewards, and continue your journey."),
            Step.Deck => StringTable.T("tutorialpointeroverlay.build_a_deck_from_your_cards_then_co", "Build a deck from your cards, then confirm it before entering battle."),
            Step.Shop => StringTable.T("tutorialpointeroverlay.visit_the_shop_to_spend_your_resourc", "Visit the Shop to spend your resources on packs and useful supplies."),
            _ => StringTable.T("tutorialpointeroverlay.empire_activities_are_ready_when_you", "Empire activities are ready when you are. Choose a destination to continue.")
        };
        private static void AddScrim(Transform p, Rect t)
        {
            Color c = new Color(0f, 0f, 0f, 0.68f);
            if (t.y > 0) AddBlock(p, "ScrimTop", 0, 0, 1920, t.y, c);
            if (t.yMax < 1080) AddBlock(p, "ScrimBottom", 0, t.yMax, 1920, 1080 - t.yMax, c);
            if (t.x > 0) AddBlock(p, "ScrimLeft", 0, t.y, t.x, t.height, c);
            if (t.xMax < 1920) AddBlock(p, "ScrimRight", t.xMax, t.y, 1920 - t.xMax, t.height, c);
        }
        private static void AddBlock(Transform p, string n, float x, float y, float w, float h, Color c)
        { GameObject g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(p, false); Place(g.GetComponent<RectTransform>(), x, y, w, h); g.GetComponent<Image>().color = c; g.GetComponent<Image>().raycastTarget = false; }
        private static void AddText(Transform p, string n, string s, float x, float y, float w, float h)
        { Text t = UISharedFoundation.CreateText(p, n, s, UITextRole.Body, TextAnchor.MiddleLeft, Color.white, false, new Vector2(w, h)); Place(t.rectTransform, x, y, w, h); t.fontSize = 22; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; }
        private static void AddPiece(Transform p, string n, string piece, float x, float y, float w, float h)
        { GameObject g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(p, false); Place(g.GetComponent<RectTransform>(), x, y, w, h); Image i = g.GetComponent<Image>(); i.sprite = Resources.Load<Sprite>("UI/Tutorial3DV1/pieces/" + piece); i.preserveAspect = true; i.raycastTarget = false; }
        private static void AddButton(Transform p, string label, float x, float y, Action click)
        { GameObject g = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); g.transform.SetParent(p, false); Place(g.GetComponent<RectTransform>(), x, y, 150, 70); Image i = g.GetComponent<Image>(); i.sprite = Resources.Load<Sprite>("UI/Tutorial3DV1/pieces/Button_" + label + "_Normal"); Button b = g.GetComponent<Button>(); b.onClick.AddListener(() => click?.Invoke()); Text t = UISharedFoundation.CreateText(g.transform, "Label", label, UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(150, 70)); UISharedFoundation.StretchFull(t.rectTransform); t.fontSize = 22; }
        private static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
    }
}
