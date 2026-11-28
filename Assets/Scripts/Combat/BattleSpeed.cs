namespace MyriadOfDragons.Combat
{
    /// <summary>
    /// Battle speed (decision D47): x1 or x2. It changes ONLY the wait between combat ticks and the durations of presentation
    /// effects; it is never read by BattleController, so tick logic, results, RNG, event order and balance are identical at every speed.
    /// Session-only (kept for the running session): PlayerProfile has no non-frozen setting field for it and the Save files are frozen.
    /// Reduced Motion still resolves effects immediately (their duration is 0 before any scaling).
    /// </summary>
    public static class BattleSpeed
    {
        public const int Normal = 1;
        public const int Double = 2;

        public static int Multiplier { get; private set; } = Normal;

        public static void Set(int multiplier) => Multiplier = multiplier >= Double ? Double : Normal;

        public static int Toggle()
        {
            Set(Multiplier == Normal ? Double : Normal);
            return Multiplier;
        }

        /// <summary>Milliseconds divided by the speed (never below 0).</summary>
        public static int ScaleMs(int ms) => ms <= 0 ? 0 : ms / Multiplier;

        /// <summary>Seconds divided by the speed.</summary>
        public static float ScaleSeconds(float seconds) => seconds / Multiplier;
    }
}
