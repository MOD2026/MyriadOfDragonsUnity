using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-73: interim card STANDEE motion as plain functions (idle bob, hit flash, knock-back, death fade/collapse), reusing <see cref="CombatPresentationTimeline"/> for the lunge.
    /// Presentation only. Reduced Motion = static (every function returns the rest value).
    /// </summary>
    public static class StandeeMotion
    {
        public const float BobPx = 3f, BobPeriod = 2.4f;

        /// <summary>Vertical idle offset (px): +-3 px sine over 2.4 s, shifted by a per-tile phase so neighbours do not move in sync.</summary>
        public static float IdleBob(float seconds, int tileIndex, bool reducedMotion)
        {
            if (reducedMotion) return 0f;
            float phase = (tileIndex * 0.37f) % 1f * BobPeriod;
            return BobPx * Mathf.Sin((seconds + phase) * Mathf.PI * 2f / BobPeriod);
        }

        /// <summary>White overlay alpha 1 -> 0 over <see cref="CombatPresentationTimeline.FlashSeconds"/>.</summary>
        public static float FlashAlpha(float t, bool reducedMotion)
        {
            float d = reducedMotion ? CombatPresentationTimeline.ReducedMotionFlashSeconds : CombatPresentationTimeline.FlashSeconds;
            return t < 0f || t >= d ? 0f : 1f - t / d;
        }

        /// <summary>Knock-back offset (px, away from the attacker): out 8 px in the first third, settle back to 0.</summary>
        public static float KnockBack(float t, bool reducedMotion)
        {
            if (reducedMotion || t <= 0f || t >= 0.2f) return 0f;
            float peak = 0.07f;
            return CombatPresentationTimeline.KnockBackPx * (t < peak ? t / peak : 1f - (t - peak) / (0.2f - peak));
        }

        /// <summary>Death progress 0..1 over 0.3 s: drives alpha (1 - p) and a collapse scale (1 - 0.3 p on Y).</summary>
        public static float DeathProgress(float t) => Mathf.Clamp01(t / CombatPresentationTimeline.DeathSeconds);

        public static float DeathAlpha(float t, bool reducedMotion) => reducedMotion ? (t > 0f ? 0f : 1f) : 1f - DeathProgress(t);
        public static float DeathScaleY(float t, bool reducedMotion) => reducedMotion ? 1f : 1f - 0.3f * DeathProgress(t);

        /// <summary>Drives the idle bob of one placed card. The rest position is captured on enable; off under Reduced Motion.</summary>
        public sealed class Bob : MonoBehaviour
        {
            public int TileIndex;
            private RectTransform _rt; private float _baseY; private float _t;
            private void OnEnable() { _rt = (RectTransform)transform; _baseY = _rt.anchoredPosition.y; _t = 0f; }
            private void Update()
            {
                if (MotionPolicy.ReduceMotion) return;
                _t += Time.unscaledDeltaTime;
                Vector2 p = _rt.anchoredPosition; p.y = _baseY + IdleBob(_t, TileIndex, false); _rt.anchoredPosition = p;
            }
            private void OnDisable() { if (_rt != null) { Vector2 p = _rt.anchoredPosition; p.y = _baseY; _rt.anchoredPosition = p; } }
        }

        /// <summary>Soft shadow ellipse + base disc under a standing card (static; added behind the card).</summary>
        public static void AddBase(Transform cell, Vector2 cardSize)
        {
            Sprite glow = CombatFx.Glow();
            if (glow == null) return;
            Image shadow = NewImage(cell, "StandeeShadow", glow, new Color(0f, 0f, 0f, 0.45f), new Vector2(cardSize.x * 1.15f, cardSize.x * 0.38f), -cardSize.y * 0.5f + 4f);
            Image disc = NewImage(cell, "StandeeDisc", glow, new Color(0.62f, 0.52f, 0.32f, 0.55f), new Vector2(cardSize.x * 0.95f, cardSize.x * 0.26f), -cardSize.y * 0.5f + 6f);
            shadow.transform.SetAsFirstSibling(); disc.transform.SetSiblingIndex(1);
        }

        private static Image NewImage(Transform parent, string name, Sprite s, Color c, Vector2 size, float y)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size; rt.anchoredPosition = new Vector2(0f, y);
            Image im = go.GetComponent<Image>(); im.sprite = s; im.color = c; im.raycastTarget = false;
            return im;
        }
    }
}
