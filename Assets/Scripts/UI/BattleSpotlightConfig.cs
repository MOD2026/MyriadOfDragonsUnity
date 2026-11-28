using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>FR-460 spotlight presentation settings. This is presentation-only and never changes combat resolution.</summary>
    [Serializable]
    public sealed class BattleSpotlightConfig
    {
        public bool enabled = true;
        public int laneGapMs = 200;
        public int spotlightFadeMs = 150;
        public int clashMs = 2900;
        public float contactNormalized = 0.45f;
        public int[] specialClashes = { 4, 8, 12 };
        private static BattleSpotlightConfig _current;

        public static BattleSpotlightConfig Current
        {
            get
            {
                if (_current != null) return _current;
                TextAsset asset = Resources.Load<TextAsset>("Config/battle_spotlight");
                try { _current = asset == null ? new BattleSpotlightConfig() : JsonUtility.FromJson<BattleSpotlightConfig>(asset.text); }
                catch (Exception) { _current = new BattleSpotlightConfig(); }
                if (_current == null) _current = new BattleSpotlightConfig();
                if (_current.laneGapMs < 0) _current.laneGapMs = 0;
                if (_current.spotlightFadeMs < 0) _current.spotlightFadeMs = 0;
                if (_current.clashMs < 1000) _current.clashMs = 2900;
                _current.contactNormalized = Mathf.Clamp01(_current.contactNormalized);
                return _current;
            }
        }

        public static void ResetForTests() { _current = null; }
    }
}
