using System;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The numbers of the battle motion (docs/BATTLE_MOTION_SPEC_2026-10-24.md). Loaded from Resources/Config/battle_motion.json; the defaults below are the same numbers, used when the file is missing or unreadable.</summary>
    [Serializable]
    public sealed class BattleMotionData
    {
        [Serializable] public sealed class Attack { public float anticipation = 0.14f, anticipationPx = 8f, strike = 0.14f, overshoot = 0.04f, overshootFraction = 0.08f, recovery = 0.18f, contactHitStop = 0.05f, heavyHitStop = 0.07f, reachFraction = 0.15f, maxPx = 28f, squash = 0.04f, approachFraction = 0.45f, approachMaxPx = 600f, approachSeconds = 0.9f, v2TimeScale = 3.5f; }      // P2522: the Battle V2 approach: at least approachFraction of the distance to the opposing figure (up to approachMaxPx), over approachSeconds, and the strike / anticipation / recovery stretched by v2TimeScale; data, never code constants (classic and tutorial keep their numbers)
        [Serializable] public sealed class Hit { public float flashSeconds = 0.09f, flashPeak = 0.85f, recoilBase = 8f, recoilPerDamage = 2f, recoilMax = 28f, recoilOut = 0.06f, recoilBack = 0.09f, shakeBase = 1.5f, shakePerDamage = 0.8f, shakeMax = 6f, shakeSeconds = 0.07f, shakeHz = 38f; public int heavyDamage = 3; }
        [Serializable] public sealed class Impact { public string lightSheet = "Blood_Splash", heavySheet = "Critical_Slash", deathSheet = "Kill_Burst"; public float fps = 24f, lightSize = 120f, heavySize = 170f, popScale = 1.14f, fadeSeconds = 0.12f; }
        [Serializable] public sealed class Number { public float popIn = 0.10f, popOut = 0.10f, startScale = 0.5f, peakScale = 1.35f, risePx = 36f, seconds = 0.40f, fadeFraction = 0.4f; }
        [Serializable] public sealed class Death { public float hitStop = 0.10f, seconds = 0.50f, tiltDeg = 70f, fallPx = 24f, edge = 0.04f; }
        [Serializable] public sealed class Idle { public float periodSeconds = 2.4f, swayPx = 4f, rollDeg = 2f; }
        /// <summary>CR-450: the skeletal (Mixamo) figure clips, measured by AN: attack 2.40 s with the contact at 0.93 s, death 2.57 s, 30 fps. The Attack clip is trimmed to [attackRangeStart, attackRangeEnd] seconds and played at attackSpeed so the contact lands near 0.25 s; Death plays at deathSpeed.</summary>
        [Serializable] public sealed class Figure { public float fps = 30f, attackRangeStart = 0.55f, attackRangeEnd = 1.55f, attackContactSource = 0.93f, attackSpeed = 1.5f, deathSource = 2.57f, deathSpeed = 2.5f, idleRangeEnd = 0f; }      // CR-529: idleRangeEnd = the loop point of the shared Idle in seconds (0 = the whole Mixamo clip); the Idle trim picks the frame whose pose is closest to frame 0

        /// <summary>CR-451: a weapon that is a SEPARATE mesh parked on a hand bone of a skeletal figure (AN-32 body/weapon split). handSide "right" or "left" (the character's own hand); the weapon file origin is the grip, so localPos/localEuler/scale are the offset from the hand bone.</summary>
        [Serializable] public sealed class Weapon { public string figureId = ""; public string handSide = "right"; public Vector3 localPos = Vector3.zero, localEuler = Vector3.zero; public float scale = 1f; }

        /// <summary>CR-480: the victory / defeat banner pop (start scale, overshoot peak, seconds) and the reward count-up (delay, seconds).</summary>
        [Serializable] public sealed class Result { public float bannerStart = 0.4f, bannerOvershoot = 1.12f, bannerSeconds = 0.45f, countDelay = 0.3f, countSeconds = 0.9f; }
        [Serializable] public sealed class Polish { public bool enabled = true, cameraShake = false, reduceShake = false, dustPuffs = true, projectileTrails = true, damageNumberStyles = true, cleanDeaths = true, sidePoses = true, poolingAudit = true; }
        public Result result = new Result();
        public Polish polish = new Polish();
        /// <summary>CR-480: a hit shakes the screen only when its damage is at least this share of the max HP of the unit hit.</summary>
        public float bigHitShare = 0.15f;

        public Attack attack = new Attack();
        public Hit hit = new Hit();
        public Impact impact = new Impact();
        public Number number = new Number();
        public Death death = new Death();
        public Idle idle = new Idle();
        public Figure figure = new Figure();

        /// <summary>CR-540: an OPTIONAL per-figure clip set (Config/battle_motion.json "figures", keyed by card id). A figure with no entry keeps the shared clips and the shared "figure" trim exactly. The clip files live in Assets/BattleFigureSource/&lt;id&gt;/ (&lt;id&gt;_idle / _attack / _hit / _death .fbx); a role with no file keeps the shared clip. attackRangeStart / End / ContactSource trim THIS figure's attack (0 = use the shared value).</summary>
        [Serializable] public sealed class FigureClips { public string id = ""; public float attackRangeStart = 0f, attackRangeEnd = 0f, attackContactSource = 0f; }
        public FigureClips[] figures = new FigureClips[0];
        public FigureClips FigureClipsFor(string id)
        {
            if (figures == null || string.IsNullOrEmpty(id)) return null;
            foreach (FigureClips f in figures) if (f != null && string.Equals(f.id, id, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }
        public Weapon[] weapons = new Weapon[0];

        public static BattleMotionData Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new BattleMotionData();
            try { return JsonUtility.FromJson<BattleMotionData>(json) ?? new BattleMotionData(); } catch (Exception) { return new BattleMotionData(); }
        }
    }

    /// <summary>
    /// CR-446: the curves and timings of the battle motion as plain methods (no coroutine, no scene object), so EditMode can test them. The coroutines in GameBootstrap only feed time into these and apply the result.
    /// Every method takes the time in seconds at battle speed x1; the caller divides real time by its speed factor first.
    /// </summary>
    public static class BattleMotion
    {
        public const string DataResource = "Config/battle_motion";
        private static BattleMotionData _data;

        /// <summary>The loaded data (cached).</summary>
        public static BattleMotionData Data
        {
            get
            {
                if (_data != null) return _data;
                TextAsset asset = Resources.Load<TextAsset>(DataResource);
                _data = BattleMotionData.Parse(asset != null ? asset.text : null);
                return _data;
            }
        }

        public static void SetDataForTests(BattleMotionData d) { _data = d; }

        /// <summary>The kill switch: false = every caller keeps the earlier motion unchanged.</summary>
        public static bool Enabled => ReleaseFlags.BattleMotionV2Enabled;

        // ------------------------------------------------------------------ easing
        public static float EaseOut(float x) { x = Mathf.Clamp01(x); float y = 1f - x; return 1f - y * y * y; }
        public static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x * x; }
        public static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        public static float ReturnToRest(float from, float elapsed, float duration) => Mathf.Lerp(from, 0f, EaseInOut(elapsed / Mathf.Max(0.0001f, duration)));

        // ------------------------------------------------------------------ attack: anticipation, strike, overshoot, recovery
        public static float StrikeEnd(BattleMotionData d) => d.attack.anticipation + d.attack.strike;

        /// <summary>CR-446 / BS-92: the hit-stop at the contact frame, always between 60 and 100 ms whatever the data file says.</summary>
        public static float ContactHitStop(BattleMotionData d, bool heavy = false) => d == null || d.polish == null || !d.polish.enabled || MotionPolicy.ReduceMotion ? 0f : Mathf.Clamp(heavy ? d.attack.heavyHitStop : d.attack.contactHitStop, 0.05f, 0.07f);
        public static float AttackTotal(BattleMotionData d) => d.attack.anticipation + d.attack.strike + d.attack.overshoot + d.attack.recovery;

        /// <summary>How far the attacker travels toward the target: the reach fraction of the distance to the target slot, never more than the cap.</summary>
        /// <summary>P2522: how far a figure moves toward the opposing figure under Battle V2: approachFraction (0.45) of the distance to it, never more than approachMaxPx. The classic lunge keeps <see cref="LungeDistance"/>.</summary>
        public static float ApproachPx(float distanceToTarget, BattleMotionData d) => Mathf.Min(d.attack.approachMaxPx, Mathf.Max(0f, distanceToTarget) * d.attack.approachFraction);

        /// <summary>P2522: the factor on the attack durations under Battle V2 (1 outside it): windup lean, strike and return become readable at the 4.5 s clash.</summary>
        public static float V2TimeScale(BattleMotionData d) => MyriadOfDragons.Battle.BattleRules.V2 && d != null ? Mathf.Max(1f, d.attack.v2TimeScale) : 1f;

        public static float LungeDistance(float distanceToTarget, BattleMotionData d) => Mathf.Min(d.attack.maxPx, Mathf.Max(0f, distanceToTarget) * d.attack.reachFraction);

        /// <summary>
        /// The attacker's offset toward the target in pixels at time <paramref name="t"/>: it first pulls back (negative), then strikes with an ease-in so it is fastest at the end and REACHES <paramref name="distance"/> exactly at <see cref="StrikeEnd"/>,
        /// overshoots by the overshoot fraction, and eases back to 0.
        /// </summary>
        public static float LungePx(float t, float distance, BattleMotionData d)
        {
            BattleMotionData.Attack a = d.attack;
            if (t <= 0f) return 0f;
            if (t < a.anticipation) return -a.anticipationPx * EaseInOut(t / a.anticipation);
            if (t < a.anticipation + a.strike) return Mathf.Lerp(-a.anticipationPx, distance, EaseIn((t - a.anticipation) / a.strike));
            float over = StrikeEnd(d);
            if (t < over + a.overshoot) return distance * (1f + a.overshootFraction * EaseOut((t - over) / a.overshoot));
            float rec = over + a.overshoot;
            if (t < rec + a.recovery) return Mathf.Lerp(distance * (1f + a.overshootFraction), 0f, EaseOut((t - rec) / a.recovery));
            return 0f;
        }

        /// <summary>A small squash during the pull-back (1.0 to 1 - squash and back to 1.0 at the strike).</summary>
        public static float SquashScale(float t, BattleMotionData d)
        {
            BattleMotionData.Attack a = d.attack;
            if (t <= 0f || t >= a.anticipation + a.strike) return 1f;
            float k = t < a.anticipation ? EaseInOut(t / a.anticipation) : 1f - EaseIn((t - a.anticipation) / a.strike);
            return 1f - a.squash * k;
        }

        // ------------------------------------------------------------------ hit: flash, recoil, shake
        public static float FlashAmount(float t, BattleMotionData d)
        {
            if (t < 0f || t >= d.hit.flashSeconds) return 0f;
            float x = 1f - t / d.hit.flashSeconds;
            return d.hit.flashPeak * x * x;
        }

        /// <summary>White-hot at the start, cooling to red.</summary>
        public static Color FlashColour(float t, BattleMotionData d)
        {
            float x = Mathf.Clamp01(t / Mathf.Max(0.0001f, d.hit.flashSeconds));
            return Color.Lerp(Color.white, new Color(1f, 0.25f, 0.2f, 1f), x);
        }

        /// <summary>The flash as an HDR emission colour for a 3D figure's materials: the flash colour times twice the amount.</summary>
        public static Color EmissionColour(float amount, Color flash) { float a = Mathf.Max(0f, amount) * 2f; return new Color(flash.r * a, flash.g * a, flash.b * a, 1f); }

        public static float RecoilDistance(float damage, BattleMotionData d) => Mathf.Clamp(d.hit.recoilBase + d.hit.recoilPerDamage * damage, d.hit.recoilBase, d.hit.recoilMax);
        public static float RecoilTotal(BattleMotionData d) => d.hit.recoilOut + d.hit.recoilBack;

        /// <summary>The push away from the attacker in pixels: out with an ease-out, back with an ease-in-out.</summary>
        public static float RecoilPx(float t, float damage, BattleMotionData d)
        {
            if (t <= 0f || t >= RecoilTotal(d)) return 0f;
            float dist = RecoilDistance(damage, d);
            if (t < d.hit.recoilOut) return dist * EaseOut(t / d.hit.recoilOut);
            return dist * (1f - EaseInOut((t - d.hit.recoilOut) / d.hit.recoilBack));
        }

        public static float ShakeAmplitude(float damage, BattleMotionData d) => damage <= 0f ? 0f : Mathf.Clamp(d.hit.shakeBase + d.hit.shakePerDamage * damage, 0f, d.hit.shakeMax);

        /// <summary>The scenery shake offset at time t: a decaying oscillation scaled by the damage.</summary>
        public static Vector2 ShakeOffset(float t, float damage, BattleMotionData d)
        {
            if (t <= 0f || t >= d.hit.shakeSeconds) return Vector2.zero;
            float a = ShakeAmplitude(damage, d) * (1f - t / d.hit.shakeSeconds);
            float w = 2f * Mathf.PI * d.hit.shakeHz * t;
            return new Vector2(Mathf.Sin(w) * a, Mathf.Cos(w * 0.8f) * a * 0.6f);
        }

        // ------------------------------------------------------------------ CR-480: reduced motion, big-hit shake by HP share, result banner pop and count-up
        public enum MotionMode { Legacy, Full, Still }

        /// <summary>Legacy = the flag is off (earlier motion); Full = the new motion; Still = the new flag on under Reduced Motion: no lunge, no flash, no recoil, no shake, only the numbers and the HP bars.</summary>
        public static MotionMode ModeFor(bool enabled, bool reduceMotion) => !enabled ? MotionMode.Legacy : reduceMotion ? MotionMode.Still : MotionMode.Full;
        public static MotionMode Mode => ModeFor(Enabled, MotionPolicy.ReduceMotion);

        public static float DamageShare(float damage, float maxHp) => maxHp <= 0f ? 0f : Mathf.Clamp01(Mathf.Max(0f, damage) / maxHp);
        public static float ClashWeight(float bestShare, int bestDamage)
        {
            float damageWeight = Mathf.Clamp01(bestDamage / 6f);
            return Mathf.Clamp(0.75f + Mathf.Max(bestShare, damageWeight) * 0.6f, 0.75f, 1.35f);
        }
        public static bool IsBigHit(float share, BattleMotionData d) => share >= d.bigHitShare;

        /// <summary>Zero for a small hit; from the base amplitude up to the maximum as the share grows from the big-hit threshold to the whole HP bar.</summary>
        public static float ShakeAmplitudeByShare(float share, BattleMotionData d)
        {
            if (!IsBigHit(share, d)) return 0f;
            float x = Mathf.Clamp01((share - d.bigHitShare) / Mathf.Max(0.0001f, 1f - d.bigHitShare));
            return Mathf.Lerp(d.hit.shakeBase, d.hit.shakeMax, x);
        }

        public static Vector2 ShakeOffsetByShare(float t, float share, BattleMotionData d)
        {
            if (t <= 0f || t >= d.hit.shakeSeconds) return Vector2.zero;
            float a = ShakeAmplitudeByShare(share, d) * (1f - t / d.hit.shakeSeconds);
            float w = 2f * Mathf.PI * d.hit.shakeHz * t;
            return new Vector2(Mathf.Sin(w) * a, Mathf.Cos(w * 0.8f) * a * 0.6f);
        }

        /// <summary>The banner scale over time: from the start scale up to the overshoot peak (first 60 percent), then settling to exactly 1.</summary>
        public static float BannerScale(float t, BattleMotionData d)
        {
            BattleMotionData.Result r = d.result;
            if (t <= 0f) return r.bannerStart;
            if (t >= r.bannerSeconds) return 1f;
            float up = r.bannerSeconds * 0.6f;
            return t < up ? Mathf.Lerp(r.bannerStart, r.bannerOvershoot, EaseOut(t / up)) : Mathf.Lerp(r.bannerOvershoot, 1f, EaseInOut((t - up) / (r.bannerSeconds - up)));
        }

        /// <summary>The count-up of a reward: 0 until the delay, an ease-out to the target, exactly the target at the end.</summary>
        public static int CountUp(float t, int target, BattleMotionData d)
        {
            BattleMotionData.Result r = d.result;
            if (target <= 0 || t <= r.countDelay) return 0;
            if (t >= r.countDelay + r.countSeconds) return target;
            return Mathf.Min(target, Mathf.RoundToInt(target * EaseOut((t - r.countDelay) / r.countSeconds)));
        }

        // ------------------------------------------------------------------ impact effect (existing strip art)
        public static bool IsHeavy(float damage, BattleMotionData d) => damage >= d.hit.heavyDamage;
        public static string ImpactSheet(float damage, bool died, BattleMotionData d) => died ? d.impact.deathSheet : IsHeavy(damage, d) ? d.impact.heavySheet : d.impact.lightSheet;
        public static float ImpactSize(float damage, BattleMotionData d) => IsHeavy(damage, d) ? d.impact.heavySize : d.impact.lightSize;

        // ------------------------------------------------------------------ floating number: pop and fade
        public static void NumberPose(float t, BattleMotionData d, out float scale, out float risePx, out float alpha)
        {
            BattleMotionData.Number n = d.number;
            float tt = Mathf.Clamp(t, 0f, n.seconds);
            if (tt < n.popIn) scale = Mathf.Lerp(n.startScale, n.peakScale, EaseOut(tt / n.popIn));
            else if (tt < n.popIn + n.popOut) scale = Mathf.Lerp(n.peakScale, 1f, EaseInOut((tt - n.popIn) / n.popOut));
            else scale = 1f;
            risePx = n.risePx * EaseOut(tt / n.seconds);
            float fadeStart = n.seconds * (1f - n.fadeFraction);
            alpha = tt <= fadeStart ? 1f : Mathf.Clamp01(1f - (tt - fadeStart) / Mathf.Max(0.0001f, n.seconds - fadeStart));
        }

        // ------------------------------------------------------------------ death: hit-stop, tilt and fall, dissolve
        public static float DeathTotal(BattleMotionData d) => d.death.hitStop + d.death.seconds;

        public static void DeathPose(float t, BattleMotionData d, out float rotationDeg, out float fallPx, out float dissolve)
        {
            if (t <= d.death.hitStop) { rotationDeg = 0f; fallPx = 0f; dissolve = 0f; return; }
            float u = Mathf.Clamp01((t - d.death.hitStop) / d.death.seconds);
            rotationDeg = d.death.tiltDeg * EaseIn(u); fallPx = d.death.fallPx * EaseIn(u); dissolve = u;
        }

        // ------------------------------------------------------------------ idle: the breathing stays (StandeeMotion.IdleBob); this adds a slow weight shift
        public static void Idle(float t, float phase, BattleMotionData d, out float dxPx, out float rollDeg)
        {
            float w = 2f * Mathf.PI / Mathf.Max(0.1f, d.idle.periodSeconds);
            dxPx = Mathf.Sin((t + phase) * w) * d.idle.swayPx;
            rollDeg = Mathf.Sin((t + phase) * w * 0.8f + 1f) * d.idle.rollDeg;
        }
    }

    /// <summary>
    /// CR-446 addendum (BS-92, docs/LOCKED_DECISIONS_REGISTER.md row "BATTLE ANIMATION TIERS"): at most the attacker and the target animate at the same time. Every other unit keeps a static pose with only its light idle (breathing or the slow weight shift, no particles).
    /// For one clash beat this picks the FEATURED pair: the target is the unit that lost the most (nobody lost anything: nobody animates), the attacker is a unit of the opposite side, preferably in the same lane.
    /// </summary>
    public static class BattleAnimBudget
    {
        public static void PickFeatured<T>(System.Collections.Generic.IList<(T unit, bool enemy, int loss, int lane)> units, out T attacker, out T target) where T : class
        {
            attacker = null; target = null;
            if (units == null) return;
            int best = 0, bestIndex = -1;
            for (int i = 0; i < units.Count; i++) if (units[i].unit != null && units[i].loss > best) { best = units[i].loss; bestIndex = i; }
            if (bestIndex < 0) return;
            target = units[bestIndex].unit;
            T anyOpposite = null;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].unit == null || units[i].enemy == units[bestIndex].enemy) continue;
                if (anyOpposite == null) anyOpposite = units[i].unit;
                if (units[i].lane == units[bestIndex].lane) { attacker = units[i].unit; return; }
            }
            attacker = anyOpposite;
        }

        /// <summary>A unit animates only when it is the featured attacker or the featured target.</summary>
        public static bool MayAnimate<T>(T unit, T attacker, T target) where T : class => unit != null && (ReferenceEquals(unit, attacker) || ReferenceEquals(unit, target));
    }

    /// <summary>
    /// CR-446: the flash on the CHARACTER'S OWN SHAPE. The sprite shader blends the sprite colour toward the flash colour and leaves the alpha alone, so a transparent corner stays transparent: the silhouette flashes, never a box.
    /// <see cref="Blend"/> is the same formula in C# (the tests check it). If the shader is not found (a stripped or renamed one) <see cref="Apply"/> returns false and the caller keeps its earlier flash.
    /// </summary>
    public static class MaskedFlash
    {
        public const string ShaderName = "MyriadOfDragons/SpriteFlash";

        /// <summary>Blends rgb toward <paramref name="flash"/> by <paramref name="amount"/>; the alpha is the source alpha, untouched.</summary>
        public static Color Blend(Color source, float amount, Color flash)
        {
            float a = Mathf.Clamp01(amount);
            return new Color(Mathf.Lerp(source.r, flash.r, a), Mathf.Lerp(source.g, flash.g, a), Mathf.Lerp(source.b, flash.b, a), source.a);
        }

        public sealed class State : MonoBehaviour { public Material Mat; private void OnDestroy() { if (Mat != null) { if (Application.isPlaying) Destroy(Mat); else DestroyImmediate(Mat); } } }

        /// <summary>Puts the flash material on the image and sets the amount, colour and dissolve. Returns false when the shader is missing.</summary>
        public static bool Apply(Image image, float amount, Color flashColour, float dissolve = 0f, float edge = 0f)
        {
            if (image == null) return false;
            State st = image.GetComponent<State>();
            if (st == null)
            {
                Shader sh = Shader.Find(ShaderName);
                if (sh == null || !sh.isSupported) return false;
                st = image.gameObject.AddComponent<State>();
                st.Mat = new Material(sh) { name = "SpriteFlash (instance)" };
                image.material = st.Mat;
            }
            st.Mat.SetColor("_FlashColor", flashColour);
            st.Mat.SetFloat("_FlashAmount", Mathf.Clamp01(amount));
            st.Mat.SetFloat("_Dissolve", Mathf.Clamp01(dissolve));
            st.Mat.SetFloat("_DissolveEdge", edge);
            return true;
        }

        /// <summary>The images of a unit tile that carry the character (a sprite, and not a base, shadow, frame, glow or hit area).</summary>
        public static Image[] Targets(Transform tile)
        {
            var list = new System.Collections.Generic.List<Image>();
            if (tile == null) return list.ToArray();
            foreach (Image im in tile.GetComponentsInChildren<Image>(false))
            {
                if (im == null || im.sprite == null) continue;
                string n = im.name;
                if (n.Contains("Base") || n.Contains("Shadow") || n.Contains("Frame") || n.Contains("Glow") || n.Contains("Hold") || n.Contains("HitFlash") || n.Contains("Plate")) continue;
                list.Add(im);
            }
            return list.ToArray();
        }

        /// <summary>Back to the image's normal material.</summary>
        public static void Clear(Image image)
        {
            if (image == null) return;
            State st = image.GetComponent<State>();
            if (st == null) return;
            image.material = null;
            if (Application.isPlaying) UnityEngine.Object.Destroy(st); else UnityEngine.Object.DestroyImmediate(st);
        }
    }
}
