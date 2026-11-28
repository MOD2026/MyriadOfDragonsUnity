using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum RewardFxMoment { BuildComplete, LevelUp, PackReveal, StageStar, ChestOpen }

    public readonly struct RewardFxLayer
    {
        public readonly string Sheet;          // Resources path of an EXISTING 8-frame sheet under UI/RewardFx
        public readonly Vector2 Size;          // px at 1x
        public readonly Vector2 Offset;        // px from the anchor, y DOWN (a shaft rises: negative y)
        public readonly float Delay;           // seconds before it starts
        public RewardFxLayer(string sheet, Vector2 size, Vector2 offset, float delay) { Sheet = sheet; Size = size; Offset = offset; Delay = delay; }
    }

    /// <summary>
    /// CR-147: which EXISTING RewardFx sheets (rune ring, shaft, burst; nothing is generated) play at the build-complete, level-up and pack-reveal moments. Pure data and rules so it is testable; <see cref="RewardFxPlayer"/> draws it.
    /// </summary>
    public static class RewardFxPlan
    {
        public const string Root = "UI/RewardFx/";
        public const string RingGold = Root + "FX_RuneRing_Gold_320x320_8f", RingBlue = Root + "FX_RuneRing_Blue_320x320_8f";
        public const string ShaftGold = Root + "FX_Shaft_Gold_192x512_8f", ShaftBlue = Root + "FX_Shaft_Blue_192x512_8f", ShaftPurple = Root + "FX_Shaft_Purple_192x512_8f";
        public const string BurstMaterial = Root + "FX_Burst_Material_256x256_8f", BurstGem = Root + "FX_Burst_Gem_Emerald_256x256_8f", BurstCoin = Root + "FX_Burst_Coin_256x256_8f";
        public const string SparkleFall = Root + "FX_Sparkle_Fall_160x480_8f";
        public const float Fps = 12f, StarStagger = 0.25f;

        /// <summary>CR-404 (FX_SPEC 4): one burst per earned star, staggered by <see cref="StarStagger"/>: a gold rune ring behind the star and a sparkle fall over it. Reduced Motion (RewardFxPlayer) shows the ring as one still and no sparkle.</summary>
        public static RewardFxLayer[] ForStageStar(int index)
        {
            float t = Mathf.Max(0, index) * StarStagger;
            return new[]
            {
                new RewardFxLayer(RingGold, new Vector2(170f, 170f), Vector2.zero, t),
                new RewardFxLayer(SparkleFall, new Vector2(80f, 240f), new Vector2(0f, 30f), t + 0.1f),
            };
        }

        public static RewardFxLayer[] For(RewardFxMoment moment, int rarity = 1)
        {
            switch (moment)
            {
                case RewardFxMoment.StageStar:           // the star index rides in the rarity argument (0-based)
                    return ForStageStar(rarity);
                case RewardFxMoment.ChestOpen:           // FX_SPEC 9: about 2.5 s: the rune ring, the gold shaft rising, the material burst, then the coin burst
                    return new[]
                    {
                        new RewardFxLayer(RingGold, new Vector2(320f, 320f), new Vector2(0f, 40f), 0f),
                        new RewardFxLayer(ShaftGold, new Vector2(150f, 400f), new Vector2(0f, -120f), 0.3f),
                        new RewardFxLayer(BurstMaterial, new Vector2(260f, 260f), Vector2.zero, 0.9f),
                        new RewardFxLayer(BurstCoin, new Vector2(240f, 240f), new Vector2(0f, -20f), 1.4f),
                    };
                case RewardFxMoment.BuildComplete:       // a gold rune ring on the ground under the building, a gold shaft rising from it, and the material burst on top
                    return new[]
                    {
                        new RewardFxLayer(RingGold, new Vector2(300f, 300f), new Vector2(0f, 40f), 0f),
                        new RewardFxLayer(ShaftGold, new Vector2(132f, 352f), new Vector2(0f, -110f), 0.1f),
                        new RewardFxLayer(BurstMaterial, new Vector2(240f, 240f), Vector2.zero, 0.2f),
                    };
                case RewardFxMoment.LevelUp:             // blue: the player's own level, not a building
                    return new[]
                    {
                        new RewardFxLayer(RingBlue, new Vector2(260f, 260f), Vector2.zero, 0f),
                        new RewardFxLayer(ShaftBlue, new Vector2(120f, 320f), new Vector2(0f, -90f), 0.1f),
                        new RewardFxLayer(BurstGem, new Vector2(200f, 200f), Vector2.zero, 0.2f),
                    };
                default:                                 // PackReveal, by rarity (the same ladder as RewardEffectLogic.EffectForRarity)
                    if (rarity >= 6) return new[] { new RewardFxLayer(RingGold, new Vector2(360f, 360f), Vector2.zero, 0f), new RewardFxLayer(ShaftGold, new Vector2(150f, 400f), new Vector2(0f, -120f), 0.1f) };
                    if (rarity == 5) return new[] { new RewardFxLayer(ShaftPurple, new Vector2(150f, 400f), new Vector2(0f, -120f), 0f) };
                    if (rarity >= 3) return new[] { new RewardFxLayer(BurstMaterial, new Vector2(260f, 260f), Vector2.zero, 0f) };
                    return new RewardFxLayer[0];         // rarity 1-2: the still FX_Rarity ring (no sheet)
            }
        }

        /// <summary>A level-up moment: the level is known to have gone UP since the last time this screen saw it (never on the first look).</summary>
        public static bool IsLevelUp(int lastSeen, int now) => lastSeen > 0 && now > lastSeen;

        /// <summary>The Reduced Motion fallback: one still frame of the first layer, held briefly (or nothing when the plan is empty).</summary>
        public const int StillFrame = 3;
        public const float StillSeconds = 0.6f;
    }

    /// <summary>Plays a <see cref="RewardFxPlan"/> once on a uGUI parent at a top-left canvas anchor; the instance removes itself when done. Reduced Motion: one still frame, held <see cref="RewardFxPlan.StillSeconds"/>.</summary>
    public sealed class RewardFxPlayer : MonoBehaviour
    {
        private sealed class Item { public Image Img; public Sprite[] Frames; public float Delay; }
        private readonly List<Item> _items = new List<Item>();
        private float _t, _end;

        public static RewardFxPlayer Play(Transform parent, Vector2 anchorTopLeft, RewardFxLayer[] layers)
        {
            if (parent == null || layers == null || layers.Length == 0) return null;
            var go = new GameObject("RewardFxPlayer", typeof(RectTransform), typeof(RewardFxPlayer));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.GetComponent<RewardFxPlayer>();
            bool reduced = MotionPolicy.ReduceMotion;
            foreach (RewardFxLayer l in layers)
            {
                Sprite[] frames = SpriteStrip.Load(l.Sheet);
                if (frames == null || frames.Length == 0) continue;
                var ig = new GameObject("Fx_" + l.Sheet.Substring(l.Sheet.LastIndexOf('/') + 1), typeof(RectTransform), typeof(Image));
                ig.transform.SetParent(go.transform, false);
                var r = (RectTransform)ig.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = l.Size; r.anchoredPosition = new Vector2(anchorTopLeft.x + l.Offset.x, -(anchorTopLeft.y + l.Offset.y));
                Image im = ig.GetComponent<Image>(); im.raycastTarget = false; im.sprite = frames[reduced ? Mathf.Min(RewardFxPlan.StillFrame, frames.Length - 1) : 0]; im.enabled = !(l.Delay > 0f && !reduced);
                p._items.Add(new Item { Img = im, Frames = frames, Delay = reduced ? 0f : l.Delay });
                p._end = Mathf.Max(p._end, reduced ? RewardFxPlan.StillSeconds : l.Delay + SpriteStrip.Duration(frames.Length, DeviceTiers.FxFpsNow(RewardFxPlan.Fps)));
                if (reduced) break;                      // one still is enough
            }
            if (p._items.Count == 0) { Destroy(go); return null; }
            return p;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (!MotionPolicy.ReduceMotion)
                foreach (Item it in _items)
                {
                    float e = _t - it.Delay;
                    if (e < 0f) continue;
                    it.Img.enabled = true;
                    it.Img.sprite = it.Frames[SpriteStrip.FrameIndex(e, DeviceTiers.FxFpsNow(RewardFxPlan.Fps), it.Frames.Length)];
                }
            if (_t >= _end) Destroy(gameObject);
        }
    }
}
