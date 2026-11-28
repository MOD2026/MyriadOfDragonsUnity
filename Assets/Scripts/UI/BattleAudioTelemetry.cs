using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>FR-436: one null-tolerant audio route for the battle beats, with a per-battle audit.</summary>
    public static class BattleAudioTelemetry
    {
        private sealed class Cue { public string Resource; public bool Combat; public Cue(string resource, bool combat) { Resource = resource; Combat = combat; } }
        private static readonly Dictionary<string, Cue> Cues = new Dictionary<string, Cue>
        {
            { "attack", new Cue("combat_commit", true) }, { "impact", new Cue("combat_impact", true) } , { "hit", new Cue("Battle4_Hit_Light", false) },
            { "death", new Cue("Battle4_Hit_Heavy", false) }, { "spell_cast", new Cue("combat_cast", true) },
            { "clash_resolve", new Cue("combat_resolve_soft", true) }, { "victory", new Cue("Battle4_Clash_Win", false) },
            { "defeat", new Cue("Battle4_Clash_Lose", false) }
        };
        private static readonly HashSet<string> Missing = new HashSet<string>();
        private static readonly HashSet<string> Deaths = new HashSet<string>();
        private static readonly HashSet<string> SpellImpacts = new HashSet<string>();
        private static readonly Dictionary<string, bool> LowHealth = new Dictionary<string, bool>();
        private static int _events; private static bool _active;
        private static int _unmapped;
        public static void Begin() { _events = 0; _unmapped = 0; Missing.Clear(); Deaths.Clear(); SpellImpacts.Clear(); LowHealth.Clear(); _active = true; }
        public static void Event(string eventName)
        {
            if (!_active || !Cues.TryGetValue(eventName, out Cue cue)) return;
            AudioClip clip = Resources.Load<AudioClip>((cue.Combat ? "Audio/Combat/" : "Audio/Battle4/") + cue.Resource);
            if (clip == null) { Missing.Add(eventName + ":" + cue.Resource); return; }
            _events++;
            if (cue.Combat) AudioService.PlayCombatClip(cue.Resource); else AudioService.PlayBattleClip(cue.Resource);
        }

        public static void FeaturedAttack(string figureId)
        {
            // No dedicated role clips are shipped; combat_commit is the approved nearest blade/bow/magic-start cue.
            Event("attack");
        }

        public static void Critical(string strikeId) => PlayNamed("crit", "Battle4_Hit_Crit", strikeId);

        public static void DeathOnce(string unitId)
        {
            string key = string.IsNullOrEmpty(unitId) ? "unknown" : unitId;
            if (Deaths.Add(key)) PlayNamed("death_once", "Battle4_Death", key);
        }

        public static void SpellImpact(string school, string targetId)
        {
            string key = (school ?? "unknown") + ":" + (targetId ?? "unknown");
            if (SpellImpacts.Add(key)) PlayNamed("spell_impact_" + (school ?? "unknown").ToLowerInvariant(), "Battle4_SpellImpact_" + school, key);
        }

        public static void LowHealthDanger(string unitId, float normalizedHealth, float resetThreshold = 0.35f, float dangerThreshold = 0.2f)
        {
            string key = string.IsNullOrEmpty(unitId) ? "unknown" : unitId;
            bool armed = LowHealth.TryGetValue(key, out bool wasArmed) && wasArmed;
            if (!armed && normalizedHealth <= dangerThreshold) { LowHealth[key] = true; PlayNamed("low_health", "Battle4_LowHealth", key); }
            else if (armed && normalizedHealth >= resetThreshold) LowHealth[key] = false;
        }

        private static void PlayNamed(string eventName, string resource, string dedupeKey)
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/Battle4/" + resource);
            if (clip == null) { Missing.Add(eventName + ":" + resource); return; }
            _events++; AudioService.PlayBattleClip(resource);
        }

        public static void Impact(float damageShare)
        {
            Event("impact");
            AudioService.DuckBattleMusic(0.3f);
        }

        public static void Finisher(int clash)
        {
            string resource = (clash == 4 || clash == 8) ? "Battle4_Horn_Clash" + clash : "Battle4_Horn_Clash8";
            AudioClip clip = Resources.Load<AudioClip>("Audio/Battle4/" + resource);
            if (clip == null) { _unmapped++; return; }
            _events++; AudioService.PlayBattleClip(resource);
        }
        public static void End()
        {
            if (!_active) return;
            _active = false;
            Debug.Log("[AUDIO] events=" + _events + " missing=" + (Missing.Count == 0 ? "none" : string.Join(",", Missing)));
            Debug.Log("[BATTLESFX] unmapped=" + (_unmapped + Missing.Count));
        }
    }
}
