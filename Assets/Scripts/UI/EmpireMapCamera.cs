using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-141: the pure maths of the Empire map camera (drag pan with inertia, zoom limits, the pan clamp, tap versus drag, double tap), so it is testable without Update(). Positions are the content's anchored position in
    /// viewport units (centre origin), the same convention the view uses.
    /// </summary>
    public static class EmpireMapCamera
    {
        public const float MinZoom = 1f, MaxZoom = 1.6f, DefaultZoom = 1.35f;
        public const float DoubleTapSeconds = 0.35f, InertiaStopSpeed = 20f, InertiaDecayPerSecond = 4.5f;

        public static float ClampZoom(float z) => Mathf.Clamp(z, MinZoom, MaxZoom);

        /// <summary>The pan clamp: the scene (sceneSize at this zoom) always covers the viewport, so a blank edge can never show. When the scene is smaller than the viewport on an axis it is centred.</summary>
        public static Vector2 ClampPan(Vector2 pos, float zoom, Vector2 viewport, Vector2 sceneSize)
        {
            float coverX = Mathf.Max(0f, (sceneSize.x * zoom - viewport.x) * 0.5f), coverY = Mathf.Max(0f, (sceneSize.y * zoom - viewport.y) * 0.5f);
            return new Vector2(Mathf.Clamp(pos.x, -coverX, coverX), Mathf.Clamp(pos.y, -coverY, coverY));
        }

        /// <summary>Tap or drag: a press that moved further than the threshold is a drag and never a building tap. The threshold grows with the screen density so a thumb's jitter on a phone is still a tap.</summary>
        public static float DragThreshold(float dpi) => Mathf.Clamp(dpi > 1f ? dpi * 0.06f : 12f, 12f, 36f);
        public static bool IsDrag(Vector2 pressScreen, Vector2 nowScreen, float threshold) => (nowScreen - pressScreen).magnitude > threshold;

        /// <summary>The velocity (viewport units per second) after a drag step: a smoothed estimate of the last moves, used when the finger lifts.</summary>
        public static Vector2 BlendVelocity(Vector2 previous, Vector2 delta, float dt) => dt <= 0f ? previous : Vector2.Lerp(previous, delta / dt, 0.5f);

        /// <summary>One inertia step: the new position (clamped) and the decayed velocity; the velocity is zeroed on an axis that hit the clamp, and below the stop speed.</summary>
        public static void StepInertia(ref Vector2 pos, ref Vector2 vel, float dt, float zoom, Vector2 viewport, Vector2 sceneSize)
        {
            Vector2 target = pos + vel * dt;
            Vector2 clamped = ClampPan(target, zoom, viewport, sceneSize);
            if (!Mathf.Approximately(clamped.x, target.x)) vel.x = 0f;
            if (!Mathf.Approximately(clamped.y, target.y)) vel.y = 0f;
            pos = clamped;
            vel *= Mathf.Exp(-InertiaDecayPerSecond * dt);
            if (vel.magnitude < InertiaStopSpeed) vel = Vector2.zero;
        }

        /// <summary>A second tap on the same building within the window is a double tap (focus).</summary>
        public static bool IsDoubleTap(float lastTapTime, string lastKey, float now, string key) => !string.IsNullOrEmpty(key) && key == lastKey && now - lastTapTime <= DoubleTapSeconds;

        /// <summary>The position after zooming about a viewport point so the content point under it stays under it.</summary>
        public static Vector2 ZoomAbout(Vector2 pos, float oldZoom, float newZoom, Vector2 viewportPoint) => viewportPoint - (viewportPoint - pos) / oldZoom * newZoom;
    }
}
