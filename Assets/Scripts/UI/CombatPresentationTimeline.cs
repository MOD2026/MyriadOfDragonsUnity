using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-69: the plain, testable timeline of ONE lane clash's presentation (docs/BATTLE_COMBAT_PRESENTATION_STANDARD_2026-10-13.md, criteria 2-6, 9).
    /// Pure data and arithmetic: durations, offsets and the once-per-event gates (hit-stop and shake only on kill / critical / lane break; never under Reduced Motion).
    /// A MonoBehaviour only supplies the clock. Presentation only: it reads an already-resolved clash, it never decides one.
    /// </summary>
    public static class CombatPresentationTimeline
    {
        // Standard values (seconds / px) at speed x1.
        public const float WindUp = 0.15f, Strike = 0.11f, Return = 0.19f;
        public const float WindUpPx = 10f, LungePx = 36f, ArcherLeanPx = 8f, ArrowSeconds = 0.12f;
        public const float FlashSeconds = 0.09f, KnockBackPx = 8f;
        public const float NumberRise = 36f, NumberSeconds = 0.4f;
        public const float HitStopSeconds = 0.07f, ShakeSeconds = 0.15f, ShakePx = 5f;
        public const float HpDrainSeconds = 0.22f, DeathSeconds = 0.6f;
        public const float SpellFlightSeconds = 0.25f, ReducedMotionFlashSeconds = 0.12f;
        /// <summary>Time after the strike lands before the next clash may start; sized so 12 clashes at x1 land inside 20-30 s together with the pacing gap.</summary>
        public const float ClashGapSeconds = 1.35f;

        // CR-77: Avatar cues (overflow / siege / final blow). Numbers come from the real tick; this only schedules them.
        public const float AvatarHitSeconds = 0.5f, AvatarDeathSeconds = 0.7f, ResultHoldSeconds = 0.25f, SiegePulseSeconds = 0.6f;

        public struct AvatarCue
        {
            public int Overflow, Multiplier, Siege;
            public bool HasOverflow => Overflow > 0;
            public bool HasSiege => Siege > 0;
            /// <summary>Avatar damage the overflow part of this tick did (overflow x the real multiplier: x4 / x6 / x8); siege is shown separately.</summary>
            public int OverflowDamage => Overflow * Multiplier;
            public string MultiplierLabel => "x" + Multiplier;
        }

        public static AvatarCue AvatarCueFor(int overflow, int multiplier, int siege) => new AvatarCue { Overflow = overflow < 0 ? 0 : overflow, Multiplier = multiplier, Siege = siege < 0 ? 0 : siege };

        /// <summary>The Result screen waits for the last replay: after a final blow the Avatar death plays first (a short hold under Reduced Motion); otherwise no delay.</summary>
        public static float ResultDelay(bool finalBlow, bool reducedMotion, float speed)
        {
            if (!finalBlow) return 0f;
            float k = 1f / (speed < 1f ? 1f : speed);
            return reducedMotion ? ReducedMotionFlashSeconds : (AvatarDeathSeconds + ResultHoldSeconds) * k;
        }

        /// <summary>Red siege pulse alpha (0..0.55..0) over <see cref="SiegePulseSeconds"/>: two soft beats.</summary>
        public static float SiegePulseAlpha(float t)
        {
            if (t <= 0f || t >= SiegePulseSeconds) return 0f;
            float u = t / SiegePulseSeconds;
            return 0.55f * (float)System.Math.Abs(System.Math.Sin(u * 2f * System.Math.PI));
        }

        // CR-1988 (P2273): the former WindowHoldSeconds / GapAfterClash (dead code, never called) are gone: the reinforcement window hold is ReinforcementHold (DONE or a 10 s safety timeout), applied by the combat loop.

        public enum Kind { Hit, Critical, Kill, LaneBreak }

        public struct Plan
        {
            public float ContactAt;       // seconds from the clash start when the strike reaches the target (impact strip, flash, number, bar drain start)
            public float TotalSeconds;    // whole clash incl. return, death and the gap
            public bool HitStop;
            public bool Shake;
            public bool Death;
            public bool ReducedMotion;    // single flash, static numbers, no lunge
            public string ImpactStrip;    // SpriteStrip effect base name
        }

        public static Plan Build(Kind kind, bool reducedMotion, float speed)
        {
            float k = 1f / (speed < 1f ? 1f : speed); // x2 halves every duration
            var p = new Plan { ReducedMotion = reducedMotion };
            p.ImpactStrip = kind == Kind.Critical || kind == Kind.LaneBreak ? "Critical_Slash" : "Blood_Splash";
            if (reducedMotion)
            {
                p.ContactAt = 0f;
                p.TotalSeconds = (ReducedMotionFlashSeconds + ClashGapSeconds) * k;
                p.Death = kind == Kind.Kill;
                return p;
            }
            p.ContactAt = (WindUp + Strike) * k;
            p.HitStop = kind != Kind.Hit;
            p.Shake = kind == Kind.Kill || kind == Kind.LaneBreak;
            p.Death = kind == Kind.Kill;
            p.TotalSeconds = (WindUp + Strike + Return + (p.HitStop ? HitStopSeconds : 0f) + (p.Death ? DeathSeconds : 0f) + ClashGapSeconds) * k;
            return p;
        }

        /// <summary>Attacker offset toward the target (px, + = forward) at <paramref name="t"/> seconds into the clash (x1 timing): wind-up back, strike forward, return to 0.</summary>
        public static float LungeOffset(float t)
        {
            if (t <= 0f) return 0f;
            if (t < WindUp) return -WindUpPx * (t / WindUp);
            t -= WindUp;
            if (t < Strike) return -WindUpPx + (WindUpPx + LungePx) * (t / Strike);
            t -= Strike;
            if (t < Return) return LungePx * (1f - t / Return);
            return 0f;
        }

        /// <summary>CR-97: the archer does not lunge: she leans back 8 px through wind-up and strike (while the arrow flies) and returns.</summary>
        public static float LeanOffset(float t)
        {
            float to = WindUp + Strike;
            if (t <= 0f || t >= to + Return) return 0f;
            return t < to ? -ArcherLeanPx * (t / to) : -ArcherLeanPx * (1f - (t - to) / Return);
        }

        /// <summary>Screen shake amplitude (px) at <paramref name="t"/> seconds: strongest at the start, smooth decay, capped; 0 when disabled.</summary>
        public static float ShakeAmplitude(float t, bool enabled)
        {
            if (!enabled || t < 0f || t >= ShakeSeconds) return 0f;
            float u = 1f - t / ShakeSeconds;
            return ShakePx * u * u;
        }

        /// <summary>HP bar fill eased from <paramref name="from"/> to <paramref name="to"/> over <see cref="HpDrainSeconds"/>.</summary>
        public static float HpFill(float from, float to, float t)
        {
            float u = t <= 0f ? 0f : t >= HpDrainSeconds ? 1f : t / HpDrainSeconds;
            u = 1f - (1f - u) * (1f - u);
            return from + (to - from) * u;
        }

        /// <summary>Total fight length (seconds) for a list of clash kinds at a speed; the 20-30 s target for 12 clashes at x1.</summary>
        public static float FightSeconds(IReadOnlyList<Kind> clashes, bool reducedMotion, float speed)
        {
            float sum = 0f;
            for (int i = 0; i < clashes.Count; i++) sum += Build(clashes[i], reducedMotion, speed).TotalSeconds;
            return sum;
        }

        /// <summary>Once-per-event gate: true the first time a key is seen, false after (hit-stop / shake / strips never fire twice for one clash+lane).</summary>
        public sealed class OnceGate
        {
            private readonly HashSet<string> _seen = new HashSet<string>();
            public bool TryFire(string key) => _seen.Add(key);
            public void Reset() => _seen.Clear();
        }
    }
}
