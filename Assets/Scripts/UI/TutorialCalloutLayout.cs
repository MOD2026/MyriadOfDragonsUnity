using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Which side of the highlighted target the callout sits on.</summary>
    public enum CalloutSide { Above, Below, Left, Right }

    /// <summary>Where the guide avatar stands relative to the speech bubble.</summary>
    public enum CalloutAvatarSide { Left, Right }

    /// <summary>One resolved callout: every rect is in canvas reference pixels, top-left origin, y down.</summary>
    public readonly struct CalloutPlacement
    {
        /// <summary>The speech surface (runtime text sits inside it).</summary>
        public readonly Rect Bubble;
        /// <summary>The visible avatar bust, standing at the bubble's outer end.</summary>
        public readonly Rect Avatar;
        /// <summary>Bubble + avatar: the whole footprint the callout occupies.</summary>
        public readonly Rect Footprint;
        /// <summary>Where the tail lands: on the target's own boundary.</summary>
        public readonly Vector2 TailTip;
        /// <summary>Where the tail leaves the bubble: on the bubble's own boundary.</summary>
        public readonly Vector2 TailBase;
        public readonly CalloutSide Side;
        public readonly CalloutAvatarSide AvatarSide;
        /// <summary>Total area of the footprint that still covers a keep-clear rect (0 = nothing important is hidden).</summary>
        public readonly float KeepClearOverlapArea;

        public CalloutPlacement(Rect bubble, Rect avatar, Vector2 tailTip, Vector2 tailBase, CalloutSide side,
            CalloutAvatarSide avatarSide, float keepClearOverlapArea)
        {
            Bubble = bubble;
            Avatar = avatar;
            Footprint = Union(bubble, avatar);
            TailTip = tailTip;
            TailBase = tailBase;
            Side = side;
            AvatarSide = avatarSide;
            KeepClearOverlapArea = keepClearOverlapArea;
        }

        private static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }

    /// <summary>
    /// Pure placement for the tutorial callout, so the rule "guidance is anchored to the relevant card or lane, stays in the
    /// safe area, and never hides the target or live battle state" is testable without a scene.
    ///
    /// Everything is in canvas reference pixels (1920x1080), top-left origin, y down - the same space as
    /// <see cref="BattleLayoutProfiles"/>. The callout tries the four sides of the target, five offsets along each side and
    /// both avatar sides, drops every candidate that leaves the safe area or touches the target, and takes the one that hides
    /// the least keep-clear area, then the one nearest the target. The candidate list is fixed, so the result is deterministic.
    /// </summary>
    public static class TutorialCalloutLayout
    {
        /// <summary>The Arcane asset rules' safe area (48,32,1824,1016).</summary>
        public static readonly Rect SafeArea = new Rect(48f, 32f, 1824f, 1016f);

        /// <summary>Clear space kept between the target and the bubble, so the highlight ring around the target stays visible.</summary>
        public const float TargetGap = 30f;

        /// <summary>How far the avatar bust overlaps the bubble's outer edge (it stands behind/beside it, not in a separate box).</summary>
        public const float AvatarOverlap = 36f;

        private static readonly float[] AlignmentSteps = { 0f, -0.5f, 0.5f, -1f, 1f };

        public static CalloutPlacement Place(Rect target, Vector2 bubbleSize, Vector2 avatarSize,
            IReadOnlyList<Rect> keepClear, Rect? safeArea = null)
        {
            Rect safe = safeArea ?? SafeArea;
            keepClear = keepClear ?? new Rect[0];

            CalloutPlacement best = default;
            float bestScore = float.MaxValue;
            bool found = false;
            Rect targetPadded = Inflate(target, TargetGap * 0.5f);

            foreach (CalloutSide side in new[] { CalloutSide.Above, CalloutSide.Right, CalloutSide.Left, CalloutSide.Below })
            foreach (CalloutAvatarSide avatarSide in new[] { CalloutAvatarSide.Left, CalloutAvatarSide.Right })
            foreach (float step in AlignmentSteps)
            {
                Rect bubble = BubbleFor(target, side, step, bubbleSize);
                Rect avatar = AvatarFor(bubble, avatarSide, avatarSize, side);
                Rect footprint = Union(bubble, avatar);

                if (!Contains(safe, footprint)) continue;
                if (footprint.Overlaps(targetPadded)) continue;

                float overlap = 0f;
                foreach (Rect keep in keepClear)
                {
                    overlap += OverlapArea(bubble, keep) * 3f; // the readable surface matters most
                    overlap += OverlapArea(avatar, keep);
                }

                float distance = Vector2.Distance(footprint.center, target.center);
                float score = overlap * 1000f + distance;
                if (score < bestScore)
                {
                    bestScore = score;
                    (Vector2 tailBase, Vector2 tailTip) = Tail(bubble, target, side);
                    best = new CalloutPlacement(bubble, avatar, tailTip, tailBase, side, avatarSide, overlap);
                    found = true;
                }
            }

            if (found) return best;

            // Nothing fits cleanly (a target filling most of the screen): clamp the Above candidate into the safe area so the
            // callout is still shown somewhere legal rather than off-screen. Never overlaps is not guaranteed here.
            Rect fallbackBubble = Clamp(BubbleFor(target, CalloutSide.Above, 0f, bubbleSize), safe);
            Rect fallbackAvatar = Clamp(AvatarFor(fallbackBubble, CalloutAvatarSide.Left, avatarSize, CalloutSide.Above), safe);
            (Vector2 fb, Vector2 ft) = Tail(fallbackBubble, target, CalloutSide.Above);
            return new CalloutPlacement(fallbackBubble, fallbackAvatar, ft, fb, CalloutSide.Above, CalloutAvatarSide.Left, float.MaxValue);
        }

        private static Rect BubbleFor(Rect target, CalloutSide side, float alignStep, Vector2 size)
        {
            float x, y;
            switch (side)
            {
                case CalloutSide.Above:
                    y = target.yMin - TargetGap - size.y;
                    x = target.center.x - size.x * 0.5f + alignStep * size.x * 0.5f;
                    break;
                case CalloutSide.Below:
                    y = target.yMax + TargetGap;
                    x = target.center.x - size.x * 0.5f + alignStep * size.x * 0.5f;
                    break;
                case CalloutSide.Left:
                    x = target.xMin - TargetGap - size.x;
                    y = target.center.y - size.y * 0.5f + alignStep * size.y * 0.5f;
                    break;
                default:
                    x = target.xMax + TargetGap;
                    y = target.center.y - size.y * 0.5f + alignStep * size.y * 0.5f;
                    break;
            }
            return new Rect(x, y, size.x, size.y);
        }

        private static Rect AvatarFor(Rect bubble, CalloutAvatarSide side, Vector2 size, CalloutSide bubbleSide)
        {
            // The bust stands at the bubble's outer end and always hangs AWAY from the target: bottom-aligned (rising above the
            // bubble) normally, top-aligned (hanging below it) when the bubble sits under its target - otherwise the taller bust
            // would climb back over the very card or lane the callout points at.
            float x = side == CalloutAvatarSide.Left ? bubble.xMin - size.x + AvatarOverlap : bubble.xMax - AvatarOverlap;
            float y = bubbleSide == CalloutSide.Below ? bubble.yMin : bubble.yMax - size.y;
            return new Rect(x, y, size.x, size.y);
        }

        /// <summary>Tail root on the bubble's edge facing the target, tip on the target's nearest edge - both clamped to real edges.</summary>
        private static (Vector2 tailBase, Vector2 tailTip) Tail(Rect bubble, Rect target, CalloutSide side)
        {
            switch (side)
            {
                case CalloutSide.Above:
                {
                    float x = Mathf.Clamp(target.center.x, bubble.xMin + 24f, bubble.xMax - 24f);
                    return (new Vector2(x, bubble.yMax), new Vector2(Mathf.Clamp(x, target.xMin, target.xMax), target.yMin));
                }
                case CalloutSide.Below:
                {
                    float x = Mathf.Clamp(target.center.x, bubble.xMin + 24f, bubble.xMax - 24f);
                    return (new Vector2(x, bubble.yMin), new Vector2(Mathf.Clamp(x, target.xMin, target.xMax), target.yMax));
                }
                case CalloutSide.Left:
                {
                    float y = Mathf.Clamp(target.center.y, bubble.yMin + 24f, bubble.yMax - 24f);
                    return (new Vector2(bubble.xMax, y), new Vector2(target.xMin, Mathf.Clamp(y, target.yMin, target.yMax)));
                }
                default:
                {
                    float y = Mathf.Clamp(target.center.y, bubble.yMin + 24f, bubble.yMax - 24f);
                    return (new Vector2(bubble.xMin, y), new Vector2(target.xMax, Mathf.Clamp(y, target.yMin, target.yMax)));
                }
            }
        }

        public static float OverlapArea(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMax <= outer.yMax + 0.01f;

        private static Rect Inflate(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        private static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static Rect Clamp(Rect r, Rect safe) =>
            new Rect(Mathf.Clamp(r.x, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - r.width)),
                     Mathf.Clamp(r.y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - r.height)), r.width, r.height);
    }
}
