using System.Collections.Generic;

namespace MyriadOfDragons.Battle
{
    /// <summary>The Battle events that get camera / rail emphasis on top of the existing per-beat
    /// motion (placement land, clash pulse, attack / recoil, hit tint, result reveal).</summary>
    public enum BattleSequenceEvent
    {
        BattleStart,
        SpellTargeting,
        SpellCast,
        Clash,
        Result,
    }

    /// <summary>Which presentation layer a step animates. Camera layers are the scenery only
    /// (backdrop, atmosphere) - never a control, card, lane or panel - so a "camera" punch cannot
    /// move anything the player taps. The rail stage is the clipped combat-resolution stage.</summary>
    public enum SequenceTarget
    {
        CameraLayers,
        RailStage,
    }

    /// <summary>One emphasis step: which beat, on which layer, starting how long after the event.</summary>
    public readonly struct SequenceStep
    {
        public readonly BattleMotionKind Kind;
        public readonly SequenceTarget Target;
        public readonly int DelayMs;

        public SequenceStep(BattleMotionKind kind, SequenceTarget target, int delayMs)
        {
            Kind = kind;
            Target = target;
            DelayMs = delayMs;
        }

        /// <summary>When this step finishes, in ms after the event (full motion).</summary>
        public int EndMs => DelayMs + (int)(BattleMotionPlan.For(Kind, false).Duration * 1000f + 0.5f);
    }

    /// <summary>
    /// Pure, presentation-only ordering of the camera / rail emphasis around each Battle event
    /// (UI Beta: a readable action sequence - placement, start, targeting, cast, impact, clash,
    /// hit/recoil, result). It never reads or writes combat state, timing, targeting, damage,
    /// rewards or Save: the offsets below are presentation delays only, all inside
    /// <see cref="MaxSequenceMs"/>, far below one combat tick (2.2 s), so a sequence always
    /// finishes before the next tick resolves and never overlaps itself.
    ///
    /// Reduced Motion plays NO emphasis (an empty plan): the event's meaning is carried by the
    /// static state overlay and the held markers the existing beats already show.
    /// </summary>
    public static class BattleSequencePlan
    {
        /// <summary>Upper bound for any sequence's last step end (ms).</summary>
        public const int MaxSequenceMs = 600;

        private static readonly SequenceStep[] None = new SequenceStep[0];

        public static IReadOnlyList<SequenceStep> For(BattleSequenceEvent evt, bool heavy, bool reduceMotion)
        {
            if (reduceMotion) return None;

            switch (evt)
            {
                case BattleSequenceEvent.BattleStart:
                    // Rail wakes first, then the scenery gives one small punch as Combat begins.
                    return new[]
                    {
                        new SequenceStep(BattleMotionKind.RailEmphasis, SequenceTarget.RailStage, 0),
                        new SequenceStep(BattleMotionKind.CameraPunch, SequenceTarget.CameraLayers, 100),
                    };
                case BattleSequenceEvent.SpellTargeting:
                    return new[] { new SequenceStep(BattleMotionKind.RailEmphasis, SequenceTarget.RailStage, 0) };
                case BattleSequenceEvent.SpellCast:
                    // Cast reads on the rail first; the scenery punches at the impact moment.
                    return new[]
                    {
                        new SequenceStep(BattleMotionKind.RailEmphasis, SequenceTarget.RailStage, 0),
                        new SequenceStep(heavy ? BattleMotionKind.CameraPunchHeavy : BattleMotionKind.CameraPunch, SequenceTarget.CameraLayers, 120),
                    };
                case BattleSequenceEvent.Clash:
                    // Only a heavy clash (a unit lost, a lane broken, Avatar overflow) punches the
                    // scenery; an ordinary trade keeps just the existing clash pulse and hit cues.
                    return heavy
                        ? new[] { new SequenceStep(BattleMotionKind.CameraPunchHeavy, SequenceTarget.CameraLayers, 0) }
                        : None;
                case BattleSequenceEvent.Result:
                    return new[] { new SequenceStep(BattleMotionKind.CameraPunchHeavy, SequenceTarget.CameraLayers, 0) };
                default:
                    return None;
            }
        }

        /// <summary>When the last step of a plan ends (ms after the event); 0 for an empty plan.</summary>
        public static int TotalMs(IReadOnlyList<SequenceStep> steps)
        {
            int total = 0;
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].EndMs > total) total = steps[i].EndMs;
            return total;
        }
    }

    /// <summary>
    /// Single-fire guard for Battle sequences: an event key fires at most once until the ledger is
    /// reset (a new match / replay / retry / return). Pure and deterministic - the same key
    /// sequence always yields the same fire / skip sequence - so refreshes, repeated calls and
    /// duplicate callbacks can never play an emphasis twice.
    /// </summary>
    public sealed class BattleBeatLedger
    {
        private readonly HashSet<string> _fired = new HashSet<string>();

        public int Count => _fired.Count;

        /// <summary>True the first time `key` is seen since the last Reset; false afterwards.</summary>
        public bool TryFire(string key) => !string.IsNullOrEmpty(key) && _fired.Add(key);

        public bool HasFired(string key) => _fired.Contains(key);

        public void Reset() => _fired.Clear();
    }
}
