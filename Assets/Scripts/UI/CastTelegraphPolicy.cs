using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Presentation-only cast telegraph timing and deterministic caster preference.</summary>
    public static class CastTelegraphPolicy
    {
        [Serializable] private sealed class Data { public float seconds = 0.5f; public float lineSeconds = 0.3f; public float reducedSeconds = 0.25f; }
        public readonly struct Candidate
        {
            public readonly bool Living, SchoolMatch; public readonly int Lane, Slot; public readonly string Role;
            public Candidate(bool living, bool schoolMatch, int lane, int slot, string role) { Living = living; SchoolMatch = schoolMatch; Lane = lane; Slot = slot; Role = role ?? string.Empty; }
        }
        private static Data _data;
        public static float Seconds(bool reduced) { Ensure(); return Mathf.Max(0f, reduced ? _data.reducedSeconds : _data.seconds); }
        public static float LineSeconds { get { Ensure(); return Mathf.Max(0f, _data.lineSeconds); } }
        public static int SelectCaster(IList<Candidate> candidates, int targetLane)
        {
            if (candidates == null) return -1; int best = -1, bestScore = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++) { Candidate c = candidates[i]; if (!c.Living) continue; int score = (c.Lane == targetLane ? 0 : 10000) + (c.SchoolMatch ? 0 : 1000) + RoleRank(c.Role) * 10 + Mathf.Max(0, c.Slot); if (score < bestScore) { best = i; bestScore = score; } }
            return best;
        }
        public static int RoleRank(string role) { if (string.IsNullOrEmpty(role)) return 5; if (role.IndexOf("caster", StringComparison.OrdinalIgnoreCase) >= 0) return 0; if (role.IndexOf("healer", StringComparison.OrdinalIgnoreCase) >= 0) return 1; if (role.IndexOf("ranged", StringComparison.OrdinalIgnoreCase) >= 0 || role.IndexOf("archer", StringComparison.OrdinalIgnoreCase) >= 0) return 2; if (role.IndexOf("guardian", StringComparison.OrdinalIgnoreCase) >= 0) return 3; return 4; }
        private static void Ensure() { if (_data != null) return; _data = new Data(); TextAsset asset = Resources.Load<TextAsset>("Config/cast_telegraph"); if (asset != null) try { _data = JsonUtility.FromJson<Data>(asset.text) ?? _data; } catch (Exception) { } }
    }
}
