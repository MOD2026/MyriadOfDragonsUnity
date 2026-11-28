using UnityEngine;

namespace MyriadOfDragons.UI
{
    public static class UITransitions
    {
        public const float ScreenInMs = 180f;
        public const float ScreenOutMs = 120f;
        public const float DrawerOpenMs = 220f;
        public const float DrawerCloseMs = 160f;

        public static float DurationMs(float proposedMs, bool reducedMotion) => reducedMotion ? 0f : proposedMs;

        public static float EaseOut01(float elapsedMs, float durationMs)
        {
            if (durationMs <= 0f) return 1f;
            float t = Mathf.Clamp01(elapsedMs / durationMs);
            return 1f - (1f - t) * (1f - t);
        }

        public static void Resolve(CanvasGroup group, RectTransform panel, float elapsedMs,
            bool opening, bool drawer, bool reducedMotion)
        {
            if (group == null) return;
            float duration = DurationMs(drawer ? (opening ? DrawerOpenMs : DrawerCloseMs) : (opening ? ScreenInMs : ScreenOutMs), reducedMotion);
            float t = EaseOut01(elapsedMs, duration);
            group.alpha = opening ? t : 1f - t;
            if (panel != null)
            {
                Vector2 offset = drawer ? new Vector2(-220f, 0f) : new Vector2(24f, 0f);
                panel.anchoredPosition = opening ? Vector2.Lerp(offset, Vector2.zero, t) : Vector2.Lerp(Vector2.zero, offset, t);
            }
            if (duration <= 0f || elapsedMs >= duration)
            {
                group.alpha = opening ? 1f : 0f;
                if (panel != null) panel.anchoredPosition = opening ? Vector2.zero : panel.anchoredPosition;
            }
        }
    }

    public sealed class UITransitionDriver : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform panel;
        private float startedAt;
        private bool opening;
        private bool drawer;
        private bool running;

        public void Begin(bool show, bool isDrawer)
        {
            group = group != null ? group : GetComponent<CanvasGroup>();
            panel = panel != null ? panel : transform as RectTransform;
            opening = show; drawer = isDrawer; startedAt = Time.unscaledTime; running = true;
            UITransitions.Resolve(group, panel, 0f, opening, drawer, MotionPolicy.ReduceMotion);
        }

        private void Update()
        {
            if (!running) return;
            float elapsed = (Time.unscaledTime - startedAt) * 1000f;
            float duration = drawer ? (opening ? UITransitions.DrawerOpenMs : UITransitions.DrawerCloseMs) : (opening ? UITransitions.ScreenInMs : UITransitions.ScreenOutMs);
            UITransitions.Resolve(group, panel, elapsed, opening, drawer, MotionPolicy.ReduceMotion);
            if (MotionPolicy.ReduceMotion || elapsed >= duration) running = false;
        }
    }
}
