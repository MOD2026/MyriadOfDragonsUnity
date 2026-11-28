using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-608 (P608): the Result screen's FEEDBACK entry: a small tertiary text link at the lower left of the safe area (20 px, key result.feedback, English FEEDBACK), NOT a button-weight control, with an 88 px hit area
    /// (<see cref="TouchTarget.Expand(Graphic)"/>). It opens the same form as Settings (<see cref="MyriadOfDragons.Metagame.FeedbackLink.OpenForm"/>) and is not built when the feedback URL is empty.
    /// </summary>
    public static class ResultFeedbackLink
    {
        public const string ObjectName = "Btn_ResultFeedback";

        /// <summary>The link's rect in 1920 x 1080 px: x 64 (left safe margin), y 992 to 1032 (bottom safe margin 48).</summary>
        public static readonly Rect Px = new Rect(64f, 992f, 210f, 40f);

        public static GameObject Build(Transform resultOverlay)
        {
            if (resultOverlay == null) return null;
            if (!MyriadOfDragons.Metagame.FeedbackLink.Available(MyriadOfDragons.Metagame.FeedbackLink.ConfiguredUrl())) return null;      // an empty feedback URL hides it
            Transform old = resultOverlay.Find(ObjectName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Text), typeof(Button));
            go.transform.SetParent(resultOverlay, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(Px.xMin / 1920f, 1f - Px.yMax / 1080f); rt.anchorMax = new Vector2(Px.xMax / 1920f, 1f - Px.yMin / 1080f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = HomeArtBoundLayout.CinzelRegular() ?? MyriadOfDragons.UI.BodyFont.Regular();
            t.text = StringTable.T("result.feedback", "FEEDBACK"); t.fontSize = 20; t.alignment = TextAnchor.MiddleLeft; t.color = new Color(0.97f, 0.93f, 0.82f, 1f);      // CR-840 (P840): full-strength ivory with a dark outline (a Text cannot carry a backing image; it was low contrast over the rubble)
            { var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.95f); ol.effectDistance = new Vector2(2f, -2f); var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.8f); sh.effectDistance = new Vector2(0f, -3f); }
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = true;
            var line = new GameObject("Underline", typeof(RectTransform), typeof(Image)); line.transform.SetParent(go.transform, false);
            var lr = (RectTransform)line.transform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(0f, 0f); lr.pivot = new Vector2(0f, 0f); lr.anchoredPosition = new Vector2(0f, 4f); lr.sizeDelta = new Vector2(Mathf.Min(Px.width, LocaleFit.EstimateWidth(t.text, 20)), 2f);      // CR-739: the underline is as long as the word (a longer translation no longer sticks out past a fixed 96 px)
            Image li = line.GetComponent<Image>(); li.color = new Color(0.97f, 0.93f, 0.82f, 0.9f); li.raycastTarget = false;
            Button b = go.GetComponent<Button>(); b.targetGraphic = t; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => MyriadOfDragons.Metagame.FeedbackLink.OpenForm());
            TouchTarget.Expand(t);
            return go;
        }

        /// <summary>CR-781 (P781): the same link centred at an offset from the middle of <paramref name="parent"/> (the Battle's "Leave this battle?" dialog puts it under its panel). Absent when the feedback URL is empty.</summary>
        public static GameObject BuildCentred(Transform parent, Vector2 offsetFromCentre)
        {
            GameObject go = Build(parent); if (go == null) return null;
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = offsetFromCentre; rt.sizeDelta = new Vector2(Px.width, Px.height);
            go.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            Transform ul = go.transform.Find("Underline");
            if (ul != null) { var ur = (RectTransform)ul; ur.anchorMin = ur.anchorMax = new Vector2(0.5f, 0f); ur.pivot = new Vector2(0.5f, 0f); ur.anchoredPosition = new Vector2(0f, 4f); }
            return go;
        }
    }
}
