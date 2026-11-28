using System;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.UI
{
    /// <summary>Pure copy/state projection shared by Academy and Guild research surfaces.</summary>
    public static class ResearchNodePresentation
    {
        public struct View
        {
            public string Id, NameKey, EffectKey, IconName, Prerequisite;
            public int GoldCost, DurationSeconds;
            public EmpireResearchPresenter.NodeState State;
        }

        public static string KeyPart(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            var b = new System.Text.StringBuilder(id.Length);
            foreach (char c in id.ToLowerInvariant()) b.Append(char.IsLetterOrDigit(c) ? c : '_');
            return b.ToString().Trim('_');
        }

        public static string NameKey(string id) => "research." + KeyPart(id) + ".name";
        public static string EffectKey(string id) => "research." + KeyPart(id) + ".effect";

        public static View Personal(ResearchSandboxNode node, EmpireResearchPresenter.NodeState state)
        {
            if (node == null) return new View { State = EmpireResearchPresenter.NodeState.Locked };
            string icon = SkillResearchIconMappings.ResearchNodeIconName(node.id);
            if (string.IsNullOrEmpty(icon)) icon = SkillResearchIconMappings.ResearchBranchIconName(node.branch);
            return new View { Id = node.id, NameKey = NameKey(node.id), EffectKey = EffectKey(node.id), IconName = icon, Prerequisite = node.prerequisite ?? string.Empty, GoldCost = node.goldCost, DurationSeconds = node.durationSeconds, State = state };
        }

        public static string LocalizedName(string id, string fallback) => StringTable.T(NameKey(id), fallback ?? id ?? string.Empty);
        public static string LocalizedEffect(string id, string fallback) => StringTable.T(EffectKey(id), fallback ?? string.Empty);
    }
}
