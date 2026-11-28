using System;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1988 (P2224): the schedule of the tutorial finish step. The Finish step used to resolve every remaining clash in one synchronous loop, so the player saw the first clash and then the result. The pacer decides WHEN each remaining clash
    /// is advanced (one every <c>interval</c> seconds of battle time, the normal 2.2 s clash pace of the combat loop) and WHEN the finish is complete; the MonoBehaviour only supplies the time (<see cref="Advance"/>) and the one clash action.
    /// It plays the same real clashes through the same advance delegate (BattleController.AdvanceCombatTick), so the seed, the encounter, the result and the rewards are those of the synchronous path; nothing here changes a combat rule.
    /// <para>Complete means: the match is no longer in Combat (the last scheduled clash was advanced) AND the result transition was marked (<see cref="MarkResultShown"/>).
    /// <see cref="Skip"/> plays every remaining clash at once (the existing battle SKIP): the same clashes, so the same result as the unskipped run.</para>
    /// </summary>
    public sealed class TutorialFinishPacer
    {
        private readonly Func<bool> _inCombat;
        private readonly Action<bool> _advance;      // true: a presented clash (effects and a refresh), false: a skipped clash (the tick only)
        private readonly float _interval;
        private readonly int _maxClashes;
        private float _clock;

        public TutorialFinishPacer(Func<bool> inCombat, Action<bool> advanceOneClash, float intervalSeconds, int maxClashes)
        {
            _inCombat = inCombat; _advance = advanceOneClash; _interval = intervalSeconds > 0.01f ? intervalSeconds : 0.01f; _maxClashes = maxClashes;
        }

        public int ClashesPlayed { get; private set; }
        public bool Skipped { get; private set; }
        public bool ResultShown { get; private set; }

        /// <summary>True once no clash is left to play: the match left Combat, or the clash cap of this step was reached.</summary>
        public bool MatchOver => !_inCombat() || ClashesPlayed >= _maxClashes;

        /// <summary>The finish step reports complete only after the last scheduled clash AND the result transition.</summary>
        public bool IsComplete => MatchOver && ResultShown;

        /// <summary>Seconds of battle time until the next scheduled clash (0 when none is left).</summary>
        public float SecondsToNextClash => MatchOver ? 0f : Math.Max(0f, _interval - _clock);

        /// <summary>Adds battle time; advances every clash that has become due (normally 0 or 1). Returns the clashes advanced.</summary>
        public int Advance(float seconds)
        {
            if (Skipped || MatchOver) return 0;
            _clock += Math.Max(0f, seconds);
            int n = 0;
            while (_clock >= _interval && !MatchOver)
            {
                _clock -= _interval; _advance(true); ClashesPlayed++; n++;
            }
            return n;
        }

        /// <summary>The existing battle SKIP: every remaining clash now. Returns the clashes advanced.</summary>
        public int Skip()
        {
            Skipped = true; int n = 0;
            while (!MatchOver) { _advance(false); ClashesPlayed++; n++; }
            return n;
        }

        /// <summary>The result transition happened (the match has ended and the result overlay is up). Ignored while a clash is still to play.</summary>
        public void MarkResultShown() { if (MatchOver) ResultShown = true; }
    }
}
