using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MyriadOfDragons.UI
{
    /// <summary>Procedural, alpha-masked decorative shine. It owns no input and is disabled by Reduced Motion.</summary>
    public sealed class ShineSweepDriver : MonoBehaviour
    {
        private static Sprite _bandSprite;
        private Image _band;
        private float _offset;
        private float _repeat;
        private float _started;
        private bool _holding;
        /// <summary>CR-145: at most this many shine sweeps are drawn at the same moment on screen (a sweep that would be the fourth waits for its next repeat).</summary>
        public const int MaxConcurrent = 3;
        private static int _playing;
        public static int PlayingForTests => _playing;
        private void OnDisable() { Release(); }
        private void OnDestroy() { Release(); }
        private void Release() { if (_holding) { _holding = false; _playing = Mathf.Max(0, _playing - 1); } }
        public static bool CanStart(int playing) => playing < MaxConcurrent;

        public static void AttachToMatching(Transform root, Func<string, bool> predicate)
        {
            if (root == null || predicate == null || MotionPolicy.ReduceMotion) return;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image == null || image.GetComponent<ShineSweepDriver>() != null || !predicate(image.name)) continue;
                Attach(image);
            }
        }

        public static ShineSweepDriver Attach(Image target)
        {
            if (target == null || MotionPolicy.ReduceMotion) return null;
            ShineSweepDriver driver = target.GetComponent<ShineSweepDriver>() ?? target.gameObject.AddComponent<ShineSweepDriver>();
            driver.Initialize(target);
            return driver;
        }

        private void Initialize(Image target)
        {
            if (_band != null) return;
            _offset = Mathf.Abs(GetHashCode() * 0.017f) % ShineSweepLogic.RepeatMaxSeconds;
            _repeat = Mathf.Lerp(ShineSweepLogic.RepeatMinSeconds, ShineSweepLogic.RepeatMaxSeconds,
                Mathf.Abs(GetHashCode() * 0.031f) % 1f);
            GameObject child = new GameObject("ShineSweep", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(target.transform, false);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _band = child.GetComponent<Image>();
            _band.sprite = BandSprite();
            _band.raycastTarget = false;
            _band.type = Image.Type.Simple;
            _band.preserveAspect = false;
            _band.canvasRenderer.cullTransparentMesh = false;
            _band.enabled = false;                       // CR-158: hidden until the first sweep (it drew a static white band before Update ran)
            child.transform.SetAsLastSibling();
            _started = Time.unscaledTime;
            if (_band.sprite == null) child.SetActive(false);
        }

        private void Update()
        {
            if (_band == null || MotionPolicy.ReduceMotion) return;
            ShineSweepSample sample = ShineSweepLogic.Sample(Time.unscaledTime - _started, _offset, _repeat);
            if (sample.visible && !_holding)
            {
                if (!CanStart(_playing)) { _band.enabled = false; return; }
                _holding = true; _playing++;
            }
            else if (!sample.visible) Release();
            _band.enabled = sample.visible;
            if (!sample.visible) return;
            Color color = Color.white;
            color.a = ShineSweepLogic.BandAlpha(sample.progress);
            _band.color = color;
            RectTransform rect = _band.rectTransform;
            float x = Mathf.Lerp(-1.2f, 1.2f, sample.progress);
            rect.localRotation = Quaternion.Euler(0f, 0f, -18f);
            rect.anchorMin = new Vector2(x - 0.22f, -0.35f);
            rect.anchorMax = new Vector2(x + 0.02f, 1.35f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Sprite BandSprite()
        {
            if (_bandSprite != null) return _bandSprite;
            const int size = 32;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.name = "ProceduralShineBand";
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Abs((x - y) / (float)size);
                    float alpha = Mathf.Clamp01(1f - distance * 7f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            texture.SetPixels(pixels); texture.Apply(false, true);
            _bandSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            _bandSprite.name = "ProceduralShineBand";
            return _bandSprite;
        }
    }

    public enum AmbientPreset { WarmDust, GoldDust, GreenEmbers, BlueEmbers, Mist, TealMist, DustMist }

    public static class ScreenMotion
    {
        /// <summary>
        /// CR-147: the heavy-rain overlay of the Empire (full rain intensity, stronger streaks). OFF by default; it stays off until AN-9 has re-checked the look. Only the Empire's weather layer reads it, and only outside Reduced Motion.
        /// </summary>
        public static bool HeavyRain { get; set; } = false;
        /// <summary>CR-152: the AN-7B Empire overlays. Weather and leaves are OFF by default (seasonal / event switches); the water shimmer and the ground fog are the two ambient clips that are ON.</summary>
        public static bool LightRain { get; set; } = false;
        public static bool Snow { get; set; } = false;
        public static bool FallingLeaves { get; set; } = false;
        public static bool WaterShimmer { get; set; } = true;
        public static bool GroundFog { get; set; } = true;

        /// <summary>
        /// The screen's effects in one call: the ambient particle layer (above the screen's full-bleed backdrop, below its content; skipped under Reduced Motion, which is the static fallback), a press squash on every Button,
        /// and the shine sweep on the shine-worthy plates (primary buttons, reward chips, pack objects, card tiles; at most <see cref="ShineSweepDriver.MaxConcurrent"/> play at once).
        /// </summary>
        public static void Attach(Transform root, AmbientPreset preset = AmbientPreset.WarmDust, bool onTop = false)
        {
            if (root == null) return;
            if (!MotionPolicy.ReduceMotion && root.GetComponentInChildren<AmbientParticlesDriver>(true) == null)
            {
                GameObject layer = new GameObject("AmbientParticles", typeof(RectTransform));
                layer.transform.SetParent(root, false);
                var lr = (RectTransform)layer.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
                layer.transform.SetSiblingIndex(onTop ? root.childCount - 1 : AboveBackdropIndex(root));
                layer.AddComponent<AmbientParticlesDriver>().Initialize(preset);
            }
            AddPress(root);
            AddShine(root);
        }

        /// <summary>PressFeedback on every Button under the root (idempotent).</summary>
        public static void AddPress(Transform root)
        {
            if (root == null) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                if (button != null && button.GetComponent<PressFeedback>() == null)
                    button.gameObject.AddComponent<PressFeedback>();
        }

        public static void AddShine(Transform root)
        {
            if (root == null || MotionPolicy.ReduceMotion) return;
            ShineSweepDriver.AttachToMatching(root, IsShineWorthy);
        }

        /// <summary>Names of the plates that earn a shine: primary actions, reward chips, pack objects, card tiles.</summary>
        public static bool IsShineWorthy(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string key in ShineNames) if (name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        public static readonly string[] ShineNames = { "Primary", "Claim", "Collect", "Continue", "RewardChip", "Reward_Chip", "PackObject", "CardTile" };      // CR-158: not the bare "Card_" / "Pack_" prefixes: every grid tile is named Card_<id> and got a shine driver (and a visible band in a still frame)

        /// <summary>The sibling index just above a leading full-bleed backdrop (so the particles are not hidden behind it), else 0.</summary>
        public static int AboveBackdropIndex(Transform root)
        {
            int index = 0;
            while (index < root.childCount)
            {
                var rt = root.GetChild(index) as RectTransform; var img = rt != null ? rt.GetComponent<Image>() : null;
                bool full = rt != null && img != null && rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;
                if (!full) break;
                index++;
            }
            return index;
        }
    }

    public sealed class AmbientParticlesDriver : MonoBehaviour
    {
        private readonly RectTransform[] _motes = new RectTransform[20];
        private float _phase;
        private Color _color;

        public void Initialize(AmbientPreset preset)
        {
            _phase = Mathf.Abs(GetHashCode() * 0.13f);
            _color = preset == AmbientPreset.GoldDust ? new Color(1f, .72f, .25f, .18f) :
                preset == AmbientPreset.GreenEmbers ? new Color(.35f, 1f, .48f, .18f) :
                preset == AmbientPreset.BlueEmbers ? new Color(.30f, .65f, 1f, .18f) :
                preset == AmbientPreset.Mist ? new Color(.75f, .85f, 1f, .12f) :
                preset == AmbientPreset.TealMist ? new Color(.45f, .95f, .9f, .13f) :          // CR-145: Avatar
                preset == AmbientPreset.DustMist ? new Color(.92f, .84f, .68f, .15f) :         // CR-145: Home / Empire (dust + mist)
                new Color(1f, .72f, .40f, .16f);
            for (int i = 0; i < _motes.Length; i++)
            {
                GameObject mote = new GameObject("Mote_" + i, typeof(RectTransform), typeof(Image));
                mote.transform.SetParent(transform, false);
                Image image = mote.GetComponent<Image>(); image.sprite = ShineDot(); image.color = _color; image.raycastTarget = false;
                RectTransform rect = mote.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2((i * .371f) % 1f, (i * .619f) % 1f); rect.pivot = rect.anchorMin; rect.sizeDelta = new Vector2(3f + i % 3, 3f + i % 3);
                _motes[i] = rect;
            }
        }

        private void Update()
        {
            if (MotionPolicy.ReduceMotion) return;
            float time = Time.unscaledTime + _phase;
            for (int i = 0; i < _motes.Length; i++)
            {
                RectTransform rect = _motes[i]; if (rect == null) continue;
                Vector2 p = rect.anchorMin; p.x = Mathf.Repeat(p.x + Time.unscaledDeltaTime * (.002f + i * .0003f), 1f); p.y = Mathf.Repeat(p.y + Mathf.Sin(time * (.4f + i * .03f)) * .00004f, 1f); rect.anchorMin = rect.anchorMax = p; rect.pivot = p;      // the pivot follows the anchor so a mote at the edge stays inside the canvas
            }
        }

        private static Sprite _dot;
        private static Sprite ShineDot()
        {
            if (_dot != null) return _dot;
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); texture.Apply(false, true); _dot = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 2f); return _dot;
        }
    }

    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private Vector3 _rest;
        public void Start() { _rest = transform.localScale; }
        public void OnPointerDown(PointerEventData eventData) { transform.localScale = MotionPolicy.ReduceMotion ? _rest : _rest * .96f; }
        public void OnPointerUp(PointerEventData eventData) { transform.localScale = _rest; }
    }
}
