using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-65: the plain, testable once-per-event rule for battle VFX (no Unity types). A key names ONE event (for example "kill:5:Front:enemy" or "reinforce-strip:4");
    /// <see cref="TryFireOnce"/> lets the first call through and refuses every repeat until <see cref="Reset"/> (a new match). <see cref="TryFire"/> adds a cooldown for
    /// effects that may legitimately recur: a repeat inside <c>cooldown</c> seconds of the last allowed one is refused. Time is passed in, never read, so tests drive it directly.
    /// </summary>
    public sealed class VfxEventGate
    {
        private readonly HashSet<string> _fired = new HashSet<string>();
        private readonly Dictionary<string, float> _lastAllowed = new Dictionary<string, float>();

        public int FiredCount => _fired.Count;

        public bool HasFired(string key) => _fired.Contains(key);

        /// <summary>True the first time <paramref name="key"/> is seen, false afterwards (until Reset).</summary>
        public bool TryFireOnce(string key) => !string.IsNullOrEmpty(key) && _fired.Add(key);

        /// <summary>True when <paramref name="key"/> has not fired within <paramref name="cooldownSeconds"/> of <paramref name="now"/>; records the firing when it returns true.</summary>
        public bool TryFire(string key, float now, float cooldownSeconds)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (_lastAllowed.TryGetValue(key, out float last) && now - last < cooldownSeconds) return false;
            _lastAllowed[key] = now;
            _fired.Add(key);
            return true;
        }

        public void Reset()
        {
            _fired.Clear();
            _lastAllowed.Clear();
        }
    }
}
