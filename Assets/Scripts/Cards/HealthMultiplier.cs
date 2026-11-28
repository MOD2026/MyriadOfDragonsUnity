using UnityEngine;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// CR-1988 (ruleset r6): the ONE choke point of the global card Health multiplier M (locked 2.5, register row RESET). Card.Health = Apply(BaseHealth); the authored value (rarity range, Evolution bonus, the 12 cap) stays on the BASE.
    /// Avatar HP, spells, skills and Attack buffs are not multiplied here. M is a RULESET constant (Config/battle_tuning.json, healthMultiplier), not a client flag: a flag would let one transcript replay two ways.
    /// Pure: <see cref="Apply(int, float)"/> has no state.
    /// </summary>
    public static class HealthMultiplier
    {
        public const float MinMultiplier = 0.5f, MaxMultiplier = 10f, DefaultMultiplier = 1f;

        [System.Serializable] private class Tuning { public float healthMultiplier = DefaultMultiplier; }

        private static float? _loaded, _override;

        /// <summary>floor(base * m + 0.5): round half UP (never banker's rounding), never below 1 for a positive base; a base of 0 or less stays 0.</summary>
        public static int Apply(int baseHealth, float multiplier)
        {
            if (baseHealth <= 0) return baseHealth;
            int v = (int)System.Math.Floor((double)baseHealth * multiplier + 0.5);
            return v < 1 ? 1 : v;
        }

        public static int Apply(int baseHealth) => Apply(baseHealth, Multiplier);

        /// <summary>The multiplier in force: the test override, else Config/battle_tuning.json healthMultiplier (missing or unreadable file = 1), clamped to 0.5 to 10.</summary>
        public static float Multiplier
        {
            get
            {
                if (_override.HasValue) return Clamp(_override.Value);
                if (!_loaded.HasValue) _loaded = Clamp(ReadConfig(Resources.Load<TextAsset>("Config/battle_tuning")?.text));
                return _loaded.Value;
            }
        }

        /// <summary>Pure parse used by the config read and its test: null, empty or malformed text gives 1.</summary>
        public static float ReadConfig(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return DefaultMultiplier;
            try { Tuning t = JsonUtility.FromJson<Tuning>(json); return t != null && t.healthMultiplier > 0f ? t.healthMultiplier : DefaultMultiplier; }
            catch (System.Exception) { return DefaultMultiplier; }
        }

        public static float Clamp(float m) => float.IsNaN(m) ? DefaultMultiplier : Mathf.Clamp(m, MinMultiplier, MaxMultiplier);

        public static void SetForTests(float? m) { _override = m; }
        public static void ResetForTests() { _override = null; _loaded = null; }
    }
}
