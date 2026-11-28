using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-194.3: the shared confirm modal on Progress3DV1 <c>Modal_Confirm_Blue</c> (a confirm) or <c>Modal_Confirm_Red</c> (insufficient funds / destructive): a dimmed scrim, the plate, a title, a body and two buttons.
    /// Usage: <c>ConfirmModal.Show(canvasRoot, "Leave without saving?", "Your unconfirmed picks will be lost.", "LEAVE", "STAY", onConfirm, red: false)</c>. Presentation only; the caller owns the consequence.
    /// </summary>
    public static class ConfirmModal
    {
        public const string RootName = "ConfirmModal";

        public static GameObject Show(Transform parent, string title, string body, string confirmLabel, string cancelLabel, Action onConfirm, Action onCancel = null, bool red = false)
        {
            Close(parent);
            string piece = red ? "Modal_Warning_Red" : "Modal_Success_Gold";
            var root = new GameObject(RootName, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false); root.transform.SetAsLastSibling();
            var rr = (RectTransform)root.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Image scrim = root.GetComponent<Image>(); scrim.color = new Color(0f, 0f, 0f, 0.62f); scrim.raycastTarget = true;      // blocks everything behind it
            const float w = 780f, h = 520f;
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(root.transform, false);
            var pr = (RectTransform)plate.transform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(w, h);
            Image pi = plate.GetComponent<Image>(); pi.sprite = EmpireSpriteLoader.Load("UI/Popups3DV1/pieces/" + piece); pi.raycastTarget = false; pi.preserveAspect = false; pi.type = Image.Type.Sliced;
            Font font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();
            Text body_ = Text(plate.transform, piece, "text_window", title + "\n" + body, 26, font, new Color(0.95f, 0.93f, 0.86f), TextAnchor.MiddleCenter, w, h);
            body_.horizontalOverflow = HorizontalWrapMode.Wrap;
            // CR-194b: the destructive action (LEAVE / DISCARD / DELETE) is on the RED (right) button; the safe action (STAY / CANCEL) is on the BLUE (left) one
            Button(plate.transform, piece, "button_left", cancelLabel, font, w, h, () => { Close(parent); onCancel?.Invoke(); });
            Button(plate.transform, piece, "button_right", confirmLabel, font, w, h, () => { Close(parent); onConfirm?.Invoke(); });
            AudioService.PlayPopupOpen();
            return root;
        }

        public static void Close(Transform parent)
        {
            Transform old = parent != null ? parent.Find(RootName) : null;
            if (old == null) return;
            AudioService.PlayPopupClose();
            if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject); else UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        private static Rect F(string piece, string field, float w, float h)
        {
            PlateField f = PlateTextField.Load(piece, field, "UI/plate_text_fields_popups3dv1");
            if (field.StartsWith("button_")) f = new PlateField(field == "button_left" ? 0.08f : 0.62f, 0.78f, field == "button_left" ? 0.38f : 0.92f, 0.94f);
            return new Rect(f.x0 * w, f.y0 * h, (f.x1 - f.x0) * w, (f.y1 - f.y0) * h);
        }

        private static void Place(RectTransform r, Rect px, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(px.x - w * 0.5f, h * 0.5f - px.y); r.sizeDelta = px.size;
        }

        private static Text Text(Transform parent, string piece, string field, string content, int size, Font font, Color color, TextAnchor anchor, float w, float h)
        {
            var go = new GameObject(field, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, F(piece, field, w, h), w, h);
            Text t = go.GetComponent<Text>(); t.font = font; t.text = content; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.color = color; t.alignment = anchor; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private static void Button(Transform parent, string piece, string field, string label, Font font, float w, float h, UnityEngine.Events.UnityAction act)
        {
            var go = new GameObject(field, typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button)); go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, F(piece, field, w, h), w, h);
            Image im = go.GetComponent<Image>(); im.color = new Color(0f, 0f, 0f, 0f);
            go.GetComponent<UnityEngine.UI.Button>().targetGraphic = im; go.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(act);
            Text t = Text(go.transform, piece, field, label, 28, font, Color.white, TextAnchor.MiddleCenter, w, h);
            var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.pivot = new Vector2(0.5f, 0.5f); tr.offsetMin = tr.offsetMax = Vector2.zero;
        }
    }
}
