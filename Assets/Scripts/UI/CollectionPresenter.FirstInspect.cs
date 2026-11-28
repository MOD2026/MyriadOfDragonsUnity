using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.UI.GuidedTutorial;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-1567 (P1567 item 3): the one-card inspection of the first session. The first time the Cards screen opens after Stage 1-1 is won, one starter card (the first card of the active deck) is described in one short panel: its lane role, its cost and its skill. A
    /// SKIP / GOT IT button closes it; it never comes back (a device flag in PlayerPrefs, no save-shape change).</summary>
    public partial class CollectionPresenter
    {
        public const string FirstInspectPrefKey = "mod.ftue.cardinspect_seen", FirstInspectPanelName = "FirstCardInspection";

        /// <summary>The rule (plain logic): the player has won Stage 1-1, the panel was not shown before, and the first-session gates are not bypassed.</summary>
        public static bool ShouldShowFirstInspection(bool bypass, bool won11, bool seen) => !bypass && won11 && !seen;

        /// <summary>The panel's lines for a card: the lane role, the cost and the skill (the same copy sources the card detail uses).</summary>
        public static string FirstInspectionText(Card card)
        {
            if (card == null) return string.Empty;
            string lane = CardLaneHint.For(card);
            string skill = CardSkillCopy.Describe(card);
            return StringTable.F("ftue.inspect.line1", "{0}", card.DisplayName) + "\n"
                + (string.IsNullOrEmpty(lane) ? string.Empty : StringTable.F("ftue.inspect.lane", "Lane role: {0}", lane) + "   ")
                + StringTable.F("ftue.inspect.cost", "Cost: {0}", card.ResourceCost) + "\n"
                + StringTable.F("ftue.inspect.skill", "Skill: {0}", string.IsNullOrEmpty(skill) ? "-" : skill);
        }

        private void ShowFirstCardInspection()
        {
            if (!Application.isPlaying || _canvasObj == null) return;
            var profile = SaveManager.SaveData;
            if (!ShouldShowFirstInspection(Ftue.BypassGates, Ftue.Won(profile, "1-1"), PlayerPrefs.GetInt(FirstInspectPrefKey, 0) == 1)) return;
            string id = profile != null && profile.activeDeckCardIds != null && profile.activeDeckCardIds.Count > 0 ? profile.activeDeckCardIds[0] : null;
            Card card = id != null ? EnsureCardDatabase()?.GetCard(id) : null;
            if (card == null) return;
            PlayerPrefs.SetInt(FirstInspectPrefKey, 1); PlayerPrefs.Save();
            Ftue.Funnel("card_inspection");

            var panel = new GameObject(FirstInspectPanelName, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_canvasObj.transform, false);
            var pr = (RectTransform)panel.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f); pr.pivot = new Vector2(0.5f, 0f); pr.anchoredPosition = new Vector2(0f, 44f); pr.sizeDelta = new Vector2(900f, 150f);
            Image bg = panel.GetComponent<Image>(); bg.color = new Color(0.03f, 0.05f, 0.09f, 0.96f); bg.raycastTarget = true;
            var rim = new GameObject("Rim", typeof(RectTransform), typeof(Image)); rim.transform.SetParent(panel.transform, false);
            var rr = (RectTransform)rim.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Image ri = rim.GetComponent<Image>(); ri.sprite = CardFaceKitV2.ThinBorder(); ri.type = Image.Type.Sliced; ri.color = new Color(1f, 0.82f, 0.35f, 0.95f); ri.raycastTarget = false;

            var tg = new GameObject("Text", typeof(RectTransform), typeof(Text)); tg.transform.SetParent(panel.transform, false);
            var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(24f, 12f); tr.offsetMax = new Vector2(-190f, -12f);
            Text t = tg.GetComponent<Text>(); t.font = BodyFont.Regular(); t.fontSize = 22; t.alignment = TextAnchor.MiddleLeft; t.color = new Color(1f, 0.96f, 0.82f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false; t.text = FirstInspectionText(card);

            var bg2 = new GameObject("Btn_InspectDone", typeof(RectTransform), typeof(Image), typeof(Button)); bg2.transform.SetParent(panel.transform, false);
            var br = (RectTransform)bg2.transform; br.anchorMin = br.anchorMax = new Vector2(1f, 0.5f); br.pivot = new Vector2(1f, 0.5f); br.anchoredPosition = new Vector2(-20f, 0f); br.sizeDelta = new Vector2(150f, 64f);
            Image bi = bg2.GetComponent<Image>(); bi.color = new Color(0.12f, 0.34f, 0.80f, 1f);
            Button b = bg2.GetComponent<Button>(); b.targetGraphic = bi; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (panel != null) Destroy(panel); });
            var bl = new GameObject("Label", typeof(RectTransform), typeof(Text)); bl.transform.SetParent(bg2.transform, false);
            var blr = (RectTransform)bl.transform; blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = blr.offsetMax = Vector2.zero;
            Text bt = bl.GetComponent<Text>(); bt.font = t.font; bt.fontSize = 22; bt.alignment = TextAnchor.MiddleCenter; bt.color = Color.white; bt.raycastTarget = false; bt.text = StringTable.T("ftue.inspect.skip", "GOT IT");
            panel.transform.SetAsLastSibling();
        }
    }
}
