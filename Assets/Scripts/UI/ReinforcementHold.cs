namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1988 (P2273, BS P2261): the PRESENTATION hold of a reinforcement window. While a window is open (after clash 4 and after clash 8) the combat loop does not start the next clash until the player taps DONE or <see cref="SafetyTimeoutSeconds"/> of REAL time pass
    /// (unscaled real time: the same at 1x and 2x). Presentation only: it never ticks the match, never touches Resource, legality, result or transcript; the loop merely waits on it. The speed in force is saved when the hold begins and handed back when it ends.
    /// A hold does not begin outside the two windows, and it is released at once when the side that decides (the player's auto-battle, or an empty hand with nothing to place) needs no confirmation; the mirrored enemy AI deploys inside the controller's own tick and has no UI to wait for.
    /// </summary>
    public sealed class ReinforcementHold
    {
        /// <summary>BS (later ruling): the safety timeout and the minimum hold at any speed are 10 real seconds.</summary>
        public const float SafetyTimeoutSeconds = 10f;
        public const int OpenAtFirstClash = 4, OpenAtSecondClash = 8, MaxCards = 3;

        public enum Outcome { None, Held, ReleasedByDone, ReleasedByTimeout, ReleasedImmediately }

        public bool IsHolding { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public int ClashNumber { get; private set; }
        public Outcome Last { get; private set; } = Outcome.None;
        /// <summary>The speed multiplier that was in force when the hold began: the caller restores it when the hold is released.</summary>
        public int SpeedToRestore { get; private set; } = 1;

        public static bool IsWindowClash(int clashNumber) => clashNumber == OpenAtFirstClash || clashNumber == OpenAtSecondClash;

        /// <summary>
        /// A window opened after <paramref name="clashNumber"/> clashes. Returns true when the loop must now WAIT (a hold began); false when there is nothing to wait for: not a window clash, or <paramref name="confirmImmediately"/> (auto-battle, nothing to place).
        /// </summary>
        public bool Open(int clashNumber, int currentSpeedMultiplier, bool confirmImmediately)
        {
            IsHolding = false; ElapsedSeconds = 0f; ClashNumber = clashNumber;
            if (!IsWindowClash(clashNumber)) { Last = Outcome.None; return false; }
            SpeedToRestore = currentSpeedMultiplier < 1 ? 1 : currentSpeedMultiplier;
            if (confirmImmediately) { Last = Outcome.ReleasedImmediately; return false; }
            IsHolding = true; Last = Outcome.Held;
            return true;
        }

        /// <summary>The DONE control. Releases a running hold; does nothing otherwise.</summary>
        public bool Done()
        {
            if (!IsHolding) return false;
            IsHolding = false; Last = Outcome.ReleasedByDone;
            return true;
        }

        /// <summary>Adds REAL seconds (the caller passes unscaled time, never battle-scaled time). Held while it runs; ReleasedByTimeout the moment the safety timeout is reached.</summary>
        public Outcome Advance(float realSeconds)
        {
            if (!IsHolding) return Outcome.None;
            ElapsedSeconds += realSeconds < 0f ? 0f : realSeconds;
            if (ElapsedSeconds >= SafetyTimeoutSeconds) { IsHolding = false; Last = Outcome.ReleasedByTimeout; return Last; }
            return Outcome.Held;
        }

        /// <summary>Drops a hold without a release reason (the match ended, or the screen was left).</summary>
        public void Cancel() { IsHolding = false; ElapsedSeconds = 0f; Last = Outcome.None; }
    }
}
