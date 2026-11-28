using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Small, non-interactive glare sweeps for Home's action tiles.</summary>
    public sealed class HomeHudShine : MonoBehaviour
    {
        public const float PeriodSeconds = 4f;
        public const float SweepSeconds = 0.7f;
        public const float StaggerSeconds = 1.05f;

        private readonly List<RectTransform> _sweeps = new List<RectTransform>();

        public static bool IsSweepActive(float time, int tileIndex)
        {
            float phase = Mathf.Repeat(time - tileIndex * StaggerSeconds, PeriodSeconds);
            return phase < SweepSeconds;
        }

        public static int ActiveSweepCount(float time, int tileCount)
        {
            int active = 0;
            for (int i = 0; i < tileCount; i++) if (IsSweepActive(time, i)) active++;
            return active;
        }

        public static HomeHudShine Attach(Transform parent)
        {
            HomeHudShine shine = parent.GetComponent<HomeHudShine>() ?? parent.gameObject.AddComponent<HomeHudShine>();
            return shine;
        }

        public void Register(RectTransform tile)
        {
            if (tile == null) return;
            GameObject go = new GameObject("GlareSweep", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(tile, false);
            // BuildPillarTile has already added its art and label.  Keep the
            // sweep between them so it never washes out the live label.
            go.transform.SetSiblingIndex(Mathf.Max(0, tile.childCount - 2));
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(26f, 520f);
            r.anchoredPosition = Vector2.zero;
            r.localRotation = Quaternion.Euler(0f, 0f, -25f);
            Image image = go.GetComponent<Image>();
            image.color = new Color(1f, 0.96f, 0.78f, 0.13f);
            image.raycastTarget = false;
            _sweeps.Add(r);
        }

        private void Update()
        {
            bool reduced = MotionPolicy.ReduceMotion;
            float time = Time.unscaledTime;
            for (int i = 0; i < _sweeps.Count; i++)
            {
                RectTransform sweep = _sweeps[i];
                if (sweep == null) continue;
                if (reduced || !IsSweepActive(time, i))
                {
                    sweep.gameObject.SetActive(false);
                    continue;
                }
                sweep.gameObject.SetActive(true);
                float phase = Mathf.Clamp01(Mathf.Repeat(time - i * StaggerSeconds, PeriodSeconds) / SweepSeconds);
                sweep.anchoredPosition = new Vector2(Mathf.Lerp(-220f, 220f, phase), 0f);
            }
        }
    }
}
