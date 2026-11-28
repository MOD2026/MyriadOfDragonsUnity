using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// EMP-7: the drawn half of the sky ambient (mist drift, cloud drift, the dragon fly-by) of the living Empire. All state and timing is in the plain <see cref="EmpireDriftField"/> / <see cref="EmpireSpectacle"/>;
    /// this class only owns the Images and copies the state onto them. Mist and clouds are soft procedural blobs (the shipped cloud sprites carry a hard matte, see HomeAmbientLayer); the dragon uses the existing
    /// Home dragon flight strips (8 frames). Under Reduced Motion <see cref="Tick"/> hides everything and advances nothing.
    /// </summary>
    public sealed class EmpireAmbientLayer
    {
        private static readonly string[] DragonSheets = { "HOME_Dragon_Red_Flight_384x256", "HOME_Dragon_Crimson_Flight_384x256", "HOME_Dragon_Far_Flight_384x256" };
        private readonly RectTransform _root;
        private readonly EmpireDriftField _mist, _clouds;
        private readonly Image[] _mistImg, _cloudImg;
        private readonly EmpireSpectacle _spectacle;
        /// <summary>CR-353: which way each sheet's dragon faces as drawn (+1 right, -1 left), by sheet index.</summary>
        public static readonly float[] NativeFacing = { -1f, -1f, 1f };
        private readonly Image _dragon;
        private readonly Sprite[][] _dragonFrames = new Sprite[DragonSheets.Length][];
        private int _dragonSheet;
        private bool _wasActive;
        private static Sprite _blob;

        private static Vector2 ToLocal(Vector2 p) => new Vector2(p.x - LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - p.y);

        public Vector2[] SkyLayerPositionsForTests()
        {
            var l = new List<Vector2>();
            foreach (Image i in _mistImg) l.Add(i.rectTransform.anchoredPosition);
            foreach (Image i in _cloudImg) l.Add(i.rectTransform.anchoredPosition);
            return l.ToArray();
        }

        public bool DragonActive => _spectacle != null && _spectacle.Active;

        public EmpireAmbientLayer(RectTransform root, EmpireAmbientData data, int seed)
        {
            _root = root;
            Sprite blob = Blob();
            _mist = new EmpireDriftField(data.MistCount, new Rect(0f, 560f, LivingPaths.SceneW, 480f), data.MistMinSpeed, data.MistMaxSpeed, data.MistMinAlpha, data.MistMaxAlpha, 1, new Vector2(520f, 150f), new Vector2(820f, 240f), seed + 11);
            _clouds = new EmpireDriftField(data.CloudCount, new Rect(0f, 20f, LivingPaths.SceneW, 260f), data.CloudMinSpeed, data.CloudMaxSpeed, data.CloudMinAlpha, data.CloudMaxAlpha, 1, new Vector2(460f, 120f), new Vector2(760f, 190f), seed + 23);
            _mistImg = MakeImages("Mist", _mist, blob, new Color(0.88f, 0.92f, 0.98f));
            _cloudImg = MakeImages("Cloud", _clouds, blob, new Color(1f, 1f, 1f));
            _spectacle = new EmpireSpectacle(data.SpectacleMinSeconds, data.SpectacleMaxSeconds, data.SpectacleFlightSeconds, seed + 37);
            for (int s = 0; s < DragonSheets.Length; s++)
            {
                Texture2D tex = Resources.Load<Texture2D>("UI/Home/Ambient/" + DragonSheets[s]);
                if (tex == null) continue;
                _dragonFrames[s] = new Sprite[8];
                for (int f = 0; f < 8; f++) _dragonFrames[s][f] = Sprite.Create(tex, new Rect(f * tex.width / 8f, 0f, tex.width / 8f, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            _dragon = NewImage("Spectacle_Dragon", null, new Vector2(384f, 256f)); _dragon.enabled = false;
        }

        private Image[] MakeImages(string prefix, EmpireDriftField field, Sprite blob, Color tint)
        {
            var imgs = new Image[field.Items.Length];
            for (int i = 0; i < imgs.Length; i++) { imgs[i] = NewImage(prefix + "_" + i, blob, field.Items[i].Size); imgs[i].color = new Color(tint.r, tint.g, tint.b, field.Items[i].Alpha); }
            return imgs;
        }

        private Image NewImage(string name, Sprite sprite, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size;
            Image im = go.GetComponent<Image>(); im.sprite = sprite; im.raycastTarget = false; im.preserveAspect = false;
            return im;
        }

        /// <summary>Soft elliptical blob (generated once, alpha only): the mist and cloud shape, so it has no hard rectangle edge.</summary>
        private static Sprite Blob()
        {
            if (_blob != null) return _blob;
            const int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float lump = 0.8f + 0.2f * Mathf.Sin(x * 0.21f) * Mathf.Cos(y * 0.33f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d * (3f - 2f * d) * lump));
                }
            tex.Apply(false, false);
            _blob = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _blob;
        }

        /// <summary>Advances and draws. <paramref name="reduceMotion"/>: everything hidden, nothing advances (the next flight timer simply pauses).</summary>
        public void Tick(float dt, bool reduceMotion, float time)
        {
            if (_root.gameObject.activeSelf == reduceMotion) _root.gameObject.SetActive(!reduceMotion);
            if (reduceMotion) { _wasActive = false; return; }
            // CR-431 (NO FAKE PARALLAX): the mist and cloud pictures no longer slide across the scene; they stay where they were seeded.
            Place(_mist, _mistImg); Place(_clouds, _cloudImg);
            _spectacle.Update(dt);
            bool active = _spectacle.Active;
            if (active && !_wasActive) _dragonSheet = (_dragonSheet + 1) % DragonSheets.Length;
            _wasActive = active;
            _dragon.enabled = false;      // CR-361: the dragon was a still image sliding across the sky (Clean v2 R8: no moving stills): removed; real motion stays (torches, smoke, water, clouds, walkers)
            return;
            _spectacle.Pose(out Vector2 pos, out float facing, out float scale, out float alpha);
            _dragon.sprite = _dragonFrames[_dragonSheet][SpriteStrip.FrameIndex(time, 10f, 8)];
            RectTransform r = _dragon.rectTransform;
            r.anchoredPosition = ToLocal(pos); r.localScale = new Vector3(facing * NativeFacing[_dragonSheet] * scale, scale, 1f);      // CR-353: the sheets are drawn facing left (Red, Crimson) or right (Far); flip so the head leads the motion
            _dragon.color = new Color(1f, 1f, 1f, 0.9f * alpha);
        }

        private static void Place(EmpireDriftField f, Image[] imgs)
        {
            for (int i = 0; i < imgs.Length; i++) imgs[i].rectTransform.anchoredPosition = ToLocal(f.Items[i].Pos);
        }
    }
}
