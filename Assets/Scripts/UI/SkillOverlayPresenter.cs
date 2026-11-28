using UnityEngine;

namespace MyriadOfDragons.UI
{
    public struct SkillActivationEvent
    {
        public string Archetype;
        public bool LastStand;
        public bool ReinforcementReady;
        public int AshPips;
    }

    public struct SkillOverlayDecision
    {
        public string OverlayPath;
        public string RingPath;
        public string LastStandFramePath;
        public string ReinforcementBadgePath;
        public string AshPipsPath;
        public int AshPipCount;
        public bool ShowLastStandFrame;
        public bool ShowReinforcementBadge;
    }

    /// <summary>Pure overlay selection; asset loading is separate and no Unity objects are created here.</summary>
    public static class SkillOverlayPresenter
    {
        [System.Serializable] public sealed class SkillEntry { public string key; public string overlay; public string ring; }
        [System.Serializable] public sealed class Config { public SkillEntry[] skills; public string lastStandFrame; public string reinforcementBadge; public string ashPips; }

        public static Config Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/skill_overlays");
            if (asset == null) return new Config { skills = new SkillEntry[0] };
            try { return JsonUtility.FromJson<Config>(asset.text) ?? new Config { skills = new SkillEntry[0] }; }
            catch (System.Exception) { return new Config { skills = new SkillEntry[0] }; }
        }

        public static SkillOverlayDecision Decide(Config config, SkillActivationEvent activation)
        {
            SkillEntry selected = null;
            if (config != null && config.skills != null)
                foreach (SkillEntry entry in config.skills) if (entry != null && entry.key == activation.Archetype) { selected = entry; break; }
            int pips = activation.AshPips < 0 ? 0 : activation.AshPips;
            return new SkillOverlayDecision
            {
                OverlayPath = selected != null ? selected.overlay ?? string.Empty : string.Empty,
                RingPath = selected != null ? selected.ring ?? string.Empty : string.Empty,
                LastStandFramePath = config != null ? config.lastStandFrame ?? string.Empty : string.Empty,
                ReinforcementBadgePath = config != null ? config.reinforcementBadge ?? string.Empty : string.Empty,
                AshPipsPath = config != null ? config.ashPips ?? string.Empty : string.Empty,
                AshPipCount = pips,
                ShowLastStandFrame = activation.LastStand && config != null && !string.IsNullOrEmpty(config.lastStandFrame),
                ShowReinforcementBadge = activation.ReinforcementReady && config != null && !string.IsNullOrEmpty(config.reinforcementBadge)
            };
        }
    }
}
