using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-78: a full-screen backdrop keeps its own aspect. It is scaled to COVER its parent (the screen-sized canvas), centred, and the overflow is cropped by the screen edge, instead of being stretched to the window. Controls are not touched: they stay inside the
    /// 1920x1080 frame (<see cref="CanvasFit"/>), and only the painted scene behind them grows.
    /// <see cref="Apply"/> is the one way to opt a backdrop in; the full-screen background builder and the driver's sweep (<see cref="ApplyAll"/>) call it, and <see cref="BackdropCoverFitOptOut"/> keeps a plate out.</summary>
    public sealed class BackdropCoverFit : MonoBehaviour
    {
        private Vector2 _lastParent = new Vector2(-1f, -1f);
        private Sprite _lastSprite;

        /// <summary>The size that covers a parent of <paramref name="parentW"/> x <paramref name="parentH"/> at the sprite's aspect (width over height).</summary>
        public static Vector2 CoverSize(float parentW, float parentH, float aspect)
        {
            if (parentW <= 0f || parentH <= 0f || aspect <= 0f) return new Vector2(parentW, parentH);
            return parentW / parentH > aspect ? new Vector2(parentW, parentW / aspect) : new Vector2(parentH * aspect, parentH);
        }

        public static BackdropCoverFit Apply(Image backdrop)
        {
            if (backdrop == null || backdrop.GetComponent<BackdropCoverFitOptOut>() != null) return null;
            BackdropCoverFit fit = backdrop.GetComponent<BackdropCoverFit>();
            if (fit == null) fit = backdrop.gameObject.AddComponent<BackdropCoverFit>();
            fit.Refresh();
            return fit;
        }

        /// <summary>Lays the backdrop out now. No-op without a sprite or a parent rect.</summary>
        public void Refresh()
        {
            var rt = transform as RectTransform;
            var parent = transform.parent as RectTransform;
            Image img = GetComponent<Image>();
            if (rt == null || parent == null || img == null || img.sprite == null) return;
            Vector2 size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            Rect sr = img.sprite.rect;
            if (sr.height <= 0f) return;
            img.preserveAspect = false;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = CoverSize(size.x, size.y, sr.width / sr.height);
            _lastParent = size; _lastSprite = img.sprite;
        }

        private void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            Image img = GetComponent<Image>();
            if (parent == null || img == null) return;
            if (parent.rect.size != _lastParent || img.sprite != _lastSprite) Refresh();
        }

        /// <summary>True for an Image that is a full-screen painted backdrop: a backdrop-like name, a 16:9-ish sprite, and a rect that fills its (canvas-sized) parent.</summary>
        public static bool LooksLikeBackdrop(Image img)
        {
            if (img == null || img.sprite == null || img.GetComponent<BackdropCoverFitOptOut>() != null) return false;
            string n = img.name;
            bool named = n == "Backdrop" || n == "Background" || n == "Scene" || n.EndsWith("Backdrop") || n.StartsWith("Backdrop") || n == "NightBackdrop";
            if (!named) return false;
            Rect sr = img.sprite.rect;
            float a = sr.height > 0f ? sr.width / sr.height : 0f;
            if (a < 1.6f || a > 1.95f) return false;
            var rt = img.rectTransform; var parent = rt.parent as RectTransform;
            if (parent == null) return false;
            Canvas canvas = img.canvas != null ? img.canvas.rootCanvas : null;
            if (canvas == null) return false;
            Vector2 cs = ((RectTransform)canvas.transform).rect.size;
            Vector2 ps = parent.rect.size;
            if (Mathf.Abs(ps.x - cs.x) > 1f || Mathf.Abs(ps.y - cs.y) > 1f) return false;      // only a layer that is the whole canvas
            Vector2 s = rt.rect.size;
            return s.x >= cs.x - 1f && s.y >= cs.y - 1f || (Mathf.Abs(s.x - 1920f) < 2f && Mathf.Abs(s.y - 1080f) < 2f);      // it fills the canvas, or is a 1920x1080 plate
        }

        /// <summary>The driver's sweep: opts every backdrop-like image in. Returns how many it touched. Skipped at exactly 16:9, where cover and stretch are the same picture.</summary>
        public static int ApplyAll()
        {
            int n = 0;
            foreach (Image img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!LooksLikeBackdrop(img)) continue;
                if (img.GetComponent<BackdropCoverFit>() == null) n++;
                Apply(img);
            }
            return n;
        }
    }

    /// <summary>MT-78: keeps an image out of the cover-fit sweep (a plate that must stretch).</summary>
    public sealed class BackdropCoverFitOptOut : MonoBehaviour { }
}
