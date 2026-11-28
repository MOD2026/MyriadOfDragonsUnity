using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.Empire
{
    public enum GuildResearchEffectType
    {
        HelpCapacity, ConstructionDurationMultiplier, ResearchDurationMultiplier
    }

    [Serializable]
    public sealed class GuildResearchNode
    {
        public string id;
        public string branch;
        public int citadelLevelGate;
        public string prerequisite;
        public int contributionCostPerRank;
        public int rankCap;
        public GuildResearchEffectType effectType;
        public int effectValuePerRank;
        public bool sandboxVisible;
    }

    [Serializable]
    public sealed class GuildResearchRank
    {
        public string nodeId;
        public int rank;
    }

    [Serializable]
    public sealed class GuildResearchSession
    {
        public int citadelLevel = 1;
        public int viewerRank = 1;
        public int contribution;
        public List<GuildResearchRank> ranks = new List<GuildResearchRank>();
    }

    public static class GuildResearchSandbox
    {
        public static string DataLabel => MyriadOfDragons.UI.StringTable.T("closedtest.data_tag", "CLOSED TEST DATA");
        public const int MaxSocialSpeedReductionPercent = 20;
        /// <summary>P2676 (CC14): closed-beta sandbox balance rules: a one-time starter grant when the sandbox guild is first used, and a fixed credit for every donated charge.</summary>
        public const int StarterContribution = 200, DonationCredit = 10;
        private const int MaxConstructionReductionPercent = 5;
        private const int MaxResearchReductionPercent = 5;

        public static bool Enabled => ReleaseFlags.GuildResearchSandboxEnabled;

        public static IReadOnlyList<GuildResearchNode> DefaultNodes => new List<GuildResearchNode>
        {
            Node("COOP-01", "COOP", 1, "", 5, GuildResearchEffectType.HelpCapacity, 1, true),
            Node("COOP-02", "COOP", 1, "COOP-01", 5, GuildResearchEffectType.ConstructionDurationMultiplier, -1, true),
            Node("DEV-01", "DEV", 5, "", 5, GuildResearchEffectType.ResearchDurationMultiplier, -1, true)
        };

        public static GuildResearchSession LoadSession()
        {
            LocalSandboxState state = LocalSandboxState.Load();
            if (state.guildResearch == null) state.guildResearch = new GuildResearchSession();
            if (!state.guildStarterGranted)
            {      // P2676: first use of the sandbox guild: the one-time starter Guild Contribution (never granted twice; any explicit SaveSession also marks it granted)
                state.guildResearch.contribution += StarterContribution;
                state.guildStarterGranted = true;
                state.Save();
            }
            return state.guildResearch;
        }

        /// <summary>The one Guild Contribution balance every sandbox screen reads (Research header, Guild Store pill, landing counter).</summary>
        public static int Balance() => LoadSession().contribution;

        /// <summary>P2676: credits Guild Contribution at once (the sandbox has no service to confirm it) and returns the new balance.</summary>
        public static int Credit(int amount)
        {
            GuildResearchSession session = LoadSession();
            session.contribution = Math.Max(0, session.contribution + amount);
            SaveSession(session);
            return session.contribution;
        }

        public static void SaveSession(GuildResearchSession session)
        {
            LocalSandboxState state = LocalSandboxState.Load();
            state.guildResearch = session ?? new GuildResearchSession();
            state.guildStarterGranted = true;
            state.Save();
        }

        public static int RankCost(GuildResearchNode node, int rank)
        {
            if (node == null || rank < 1) return 0;
            return node.contributionCostPerRank * rank;
        }

        public static bool CanContribute(GuildResearchSession session, GuildResearchNode node, int actorRank)
        {
            if (!CanBuyRank(session, node, actorRank)) return false;
            return session.contribution >= RankCost(node, CurrentRank(session, node.id) + 1);
        }

        public static bool CanBuyRank(GuildResearchSession session, GuildResearchNode node, int actorRank)
        {
            if (!Enabled || session == null || node == null || actorRank < 4) return false;
            int current = CurrentRank(session, node.id);
            if (current >= node.rankCap || session.citadelLevel < node.citadelLevelGate) return false;
            if (!string.IsNullOrEmpty(node.prerequisite) && CurrentRank(session, node.prerequisite) < 1) return false;
            return true;
        }

        public static bool BuyRank(GuildResearchSession session, GuildResearchNode node, int actorRank)
        {
            if (!CanContribute(session, node, actorRank)) return false;
            int next = CurrentRank(session, node.id) + 1;
            session.contribution -= RankCost(node, next);
            GuildResearchRank rank = session.ranks.FirstOrDefault(x => x != null && x.nodeId == node.id);
            if (rank == null) session.ranks.Add(new GuildResearchRank { nodeId = node.id, rank = next });
            else rank.rank = next;
            return true;
        }

        public static int CurrentRank(GuildResearchSession session, string nodeId)
        {
            if (session == null || string.IsNullOrEmpty(nodeId) || session.ranks == null) return 0;
            GuildResearchRank rank = session.ranks.FirstOrDefault(x => x != null && x.nodeId == nodeId);
            return rank == null ? 0 : Math.Max(0, rank.rank);
        }

        public static int HelpCapacityBonus(GuildResearchSession s) => Enabled ? EffectTotal(s, GuildResearchEffectType.HelpCapacity, 5) : 0;
        public static int ConstructionMultiplierPercent(GuildResearchSession s) => Enabled ? -Math.Min(MaxConstructionReductionPercent, Math.Abs(EffectTotal(s, GuildResearchEffectType.ConstructionDurationMultiplier, MaxConstructionReductionPercent))) : 0;
        public static int ResearchMultiplierPercent(GuildResearchSession s) => Enabled ? -Math.Min(MaxResearchReductionPercent, Math.Abs(EffectTotal(s, GuildResearchEffectType.ResearchDurationMultiplier, MaxResearchReductionPercent))) : 0;

        public static int CombinedDurationReductionPercent(int personalPercent, int guildPercent)
        {
            int total = Math.Max(0, -personalPercent) + Math.Max(0, -guildPercent);
            return -Math.Min(MaxSocialSpeedReductionPercent, total);
        }

        private static GuildResearchNode Node(string id, string branch, int gate, string prerequisite, int cap, GuildResearchEffectType type, int value, bool visible)
        {
            return new GuildResearchNode { id = id, branch = branch, citadelLevelGate = gate, prerequisite = prerequisite, contributionCostPerRank = 25, rankCap = cap, effectType = type, effectValuePerRank = value, sandboxVisible = visible };
        }

        private static int EffectTotal(GuildResearchSession s, GuildResearchEffectType type, int cap)
        {
            if (s == null || s.ranks == null) return 0;
            int total = 0;
            foreach (GuildResearchRank rank in s.ranks)
            {
                GuildResearchNode node = DefaultNodes.FirstOrDefault(x => x.id == rank.nodeId && x.effectType == type);
                if (node != null) total += Math.Min(node.rankCap, Math.Max(0, rank.rank)) * node.effectValuePerRank;
            }
            return Math.Max(-cap, Math.Min(cap, total));
        }
    }
}
