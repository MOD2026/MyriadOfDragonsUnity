using UnityEngine;

namespace MyriadOfDragons.UI
{
    public readonly struct ShineSweepSample
    {
        public readonly float progress;
        public readonly bool visible;
        public ShineSweepSample(float progress, bool visible) { this.progress = progress; this.visible = visible; }
    }

    public static class ShineSweepLogic
    {
        public const float PassSeconds = 0.4f;
        public const float RepeatMinSeconds = 3f;
        public const float RepeatMaxSeconds = 5f;

        public static ShineSweepSample Sample(float elapsed, float offset, float repeatSeconds)
        {
            if (repeatSeconds <= 0f) return new ShineSweepSample(0f, false);
            float cycle = Mathf.Repeat(elapsed + offset, repeatSeconds);
            if (cycle > PassSeconds) return new ShineSweepSample(0f, false);
            return new ShineSweepSample(Mathf.Clamp01(cycle / PassSeconds), true);
        }

        public static float BandAlpha(float progress)
        {
            float edge = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            return 0.16f * edge;
        }
    }
}
