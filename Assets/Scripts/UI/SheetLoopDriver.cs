using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-145: loops an EXISTING 8-frame VFX sheet (UI/VFX/Sheets/*_sheet_8) on an Image: timing only, the frame maths is <see cref="SpriteStrip"/>. Reduced Motion shows one still frame (the static fallback). Never takes input.</summary>
    public sealed class SheetLoopDriver : MonoBehaviour
    {
        public const int StillFrame = 3;
        private Image _image; private Sprite[] _frames; private float _fps = 10f, _t;

        /// <summary>Adds the loop as a child of <paramref name="parent"/> at a top-left canvas box (x, y, w, h). Returns null when the sheet is missing.</summary>
        public static SheetLoopDriver Add(Transform parent, string name, string effectBaseName, Vector4 box, float fps, Color tint)
        {
            Texture2D tex = Resources.Load<Texture2D>(SpriteStrip.SheetPath(effectBaseName));
            if (tex == null || parent == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(SheetLoopDriver));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(box.x, -box.y); rt.sizeDelta = new Vector2(box.z, box.w);
            var d = go.GetComponent<SheetLoopDriver>();
            d._image = go.GetComponent<Image>(); d._image.raycastTarget = false; d._image.color = tint; d._fps = fps;
            d._frames = new Sprite[SpriteStrip.DefaultFrames];
            for (int i = 0; i < d._frames.Length; i++)
                d._frames[i] = Sprite.Create(tex, SpriteStrip.FrameRect(i, d._frames.Length, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            d.Show();
            return d;
        }

        public static int FrameFor(float elapsed, float fps, int frames, bool reduced) => reduced ? Mathf.Min(StillFrame, frames - 1) : Mathf.FloorToInt(Mathf.Max(0f, elapsed) * Mathf.Max(1f, fps)) % Mathf.Max(1, frames);

        private void Show() { if (_image != null && _frames != null) _image.sprite = _frames[FrameFor(_t, _fps, _frames.Length, MotionPolicy.ReduceMotion)]; }

        private void Update()
        {
            if (MotionPolicy.ReduceMotion) { Show(); return; }
            _t += Time.unscaledDeltaTime; Show();
        }
    }
}
