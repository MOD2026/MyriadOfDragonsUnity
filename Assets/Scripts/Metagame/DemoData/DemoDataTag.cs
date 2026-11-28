using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>Marks an in-memory closed-test gateway (compiled under MOD_DEMO_DATA). A screen that sees its
    /// gateway implement this shows the visible <see cref="DemoDataTag.Label"/> tag. Nothing here is persisted or sent anywhere.</summary>
    public interface IDemoDataSource { }

    public static class DemoDataTag
    {
        public static string Label => MyriadOfDragons.UI.StringTable.T("closedtest.data_tag", "CLOSED TEST DATA");

        /// <summary>Fixed, obviously fake epoch for demo timestamps (2026-10-01 00:00 UTC), so nothing depends on a real clock.</summary>
        public const long BaseUtcMs = 1790812800000L;

        public const string TagName = "DemoDataTag";

        /// <summary>Adds the small "CLOSED TEST DATA" tag, top-center inside the safe area (y 36-68, clear of the shared Back at x 48-208), when
        /// <paramref name="isDemo"/> is true. Non-raycast, last sibling so it draws on top. Replaces any earlier tag on the same parent.</summary>
        public static void AttachIfDemo(Transform parent, bool isDemo, float topOffset = 36f)
        {
            if (parent == null || !isDemo) return;
            Transform old = parent.Find(TagName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(TagName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image plate = go.GetComponent<Image>();
            plate.color = new Color(0.04f, 0.05f, 0.09f, 0.92f);
            plate.raycastTarget = false;
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(6f, 2f);      // CR-658 (P658): 2 px top and bottom (was 6): a 36 px tag leaves a 32 px label rect for the 29 px text (TEXTFIT clipped=1)
            labelRect.offsetMax = new Vector2(-6f, -2f);
            var t = labelGo.GetComponent<Text>();
            t.font = MyriadOfDragons.UI.BodyFont.Regular();
            t.text = Label;
            t.fontSize = 22;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 0.82f, 0.3f, 0.95f);
            t.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -(topOffset + 56f));
            rt.sizeDelta = new Vector2(280f, 36f);
            go.transform.SetAsLastSibling();
        }

        /// <summary>The one small "REVIEW BUILD" tag (Landing and Home only).</summary>
        public static void AttachReviewTag(Transform parent)
        {
            if (parent == null) return;
            Transform old = parent.Find("ReviewBuildTag"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("ReviewBuildTag", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.text = MyriadOfDragons.UI.StringTable.T("demodatatag.review_build", "REVIEW BUILD"); t.fontSize = 18; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 0.82f, 0.3f, 0.7f); t.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 10f); rt.sizeDelta = new Vector2(200f, 26f);
            go.transform.SetAsLastSibling();
        }
    }
}
