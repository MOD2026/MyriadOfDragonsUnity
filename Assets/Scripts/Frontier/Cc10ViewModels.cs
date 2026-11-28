using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Frontier
{
    public sealed class Cc10Row
    {
        public string Title = string.Empty;
        public string Detail = string.Empty;
        public string ActionLabel = string.Empty; // empty = read-only row
        public bool ActionEnabled;
        public string DisabledReason = string.Empty;
        public string Endpoint = string.Empty;
        public Dictionary<string, object> Payload = new Dictionary<string, object>();
        public string EntityKey = string.Empty;
        /// <summary>Opaque "GC01".."GC12" presentation token for a guild-coloured row (contest districts); null = no chip.</summary>
        public string GuildColorToken;
        public bool HasAction => !string.IsNullOrEmpty(ActionLabel);
    }

    public sealed class Cc10SectionVm
    {
        public string SystemId = string.Empty;
        public string Title = string.Empty;
        public string Banner = string.Empty; // offline / paused / unavailable notice, empty when live
        public bool ReadOnly;
        public List<Cc10Row> Rows = new List<Cc10Row>();
    }

    /// <summary>Pure mapping from the real FrontierSnapshotResult to what a screen shows and which
    /// commands it may offer. No timers of its own beyond the display clock, no reward maths, no
    /// writes, and no invented map phases/threat bands/guild-contest scoping - those concepts do
    /// not exist in the published contract (see Cc10Contracts.cs header).</summary>
    public static class Cc10ViewModels
    {
        public static string SectionTitle(string systemId)
        {
            switch (systemId)
            {
                case Cc10SystemId.Tavern: return MyriadOfDragons.UI.StringTable.T("frontier.section.tavern", "Tavern");
                case Cc10SystemId.Missions: return MyriadOfDragons.UI.StringTable.T("frontier.section.missions", "Missions");
                case Cc10SystemId.WorldMap: return MyriadOfDragons.UI.StringTable.T("frontier.section.world_map", "World Map");
                case Cc10SystemId.NpcSpots: return MyriadOfDragons.UI.StringTable.T("frontier.section.npc_spots", "NPC Spots");
                case Cc10SystemId.GuildTerritory: return MyriadOfDragons.UI.StringTable.T("frontier.section.territory", "Territory");
                case Cc10SystemId.IndividualResearch: return MyriadOfDragons.UI.StringTable.T("frontier.section.my_research", "My Research");
                case Cc10SystemId.GuildResearch: return MyriadOfDragons.UI.StringTable.T("frontier.section.guild_research", "Guild Research");
                case Cc10SystemId.IndividualRankings: return MyriadOfDragons.UI.StringTable.T("frontier.section.my_rankings", "My Rankings");
                case Cc10SystemId.GuildRankings: return MyriadOfDragons.UI.StringTable.T("frontier.section.guild_rankings", "Guild Rankings");
                case Cc10SystemId.Minigame: return MyriadOfDragons.UI.StringTable.T("frontier.section.vein_relay", "Vein Relay");
                case Cc10SystemId.Journal: return MyriadOfDragons.UI.StringTable.T("frontier.section.journal", "Journal");
                case Cc10SystemId.GuildHallManagement: return MyriadOfDragons.UI.StringTable.T("frontier.section.guild_hall", "Guild Hall");
                default: return MyriadOfDragons.UI.StringTable.T("frontier.section.cargo", "Cargo");
            }
        }

        /// <summary>Systems GetFrontierState actually returns data for. GuildTerritory now has
        /// PARTIAL support: the Central Realm's three contest districts are queryable
        /// (FrontierSnapshotResult.ContestDistricts), but the per-guild TerritoryDto contribution
        /// ledger (Ashen Ridge/Ember Hollow/Iron Quarry) still has no query endpoint. GuildRankings
        /// and IndividualRankings still need a chosen season id the shell has no source for.</summary>
        public static bool HasQuerySupport(string systemId) =>
            systemId != Cc10SystemId.GuildRankings
            && systemId != Cc10SystemId.IndividualRankings;

        public static Cc10SectionVm Build(Cc10FrontierClient client, string systemId,
            IEnumerable<CardProgressionRecord> cards = null)
        {
            var vm = new Cc10SectionVm { SystemId = systemId, Title = SectionTitle(systemId) };
            vm.ReadOnly = client.IsReadOnly(systemId);

            if (!client.HasState)
            {
                vm.Banner = client.Connection == Cc10Connection.Offline ? Cc10Copy.Offline : Cc10Copy.InFlight;
                vm.ReadOnly = true;
                return vm;
            }

            if (!HasQuerySupport(systemId))
            {
                vm.Banner = "Opens later.";
                vm.ReadOnly = true;
                return vm;
            }

            if (client.IsSystemDisabled(systemId)) vm.Banner = Cc10Copy.SystemDisabled;
            else if (client.Connection != Cc10Connection.Online) vm.Banner = Cc10Copy.Offline;

            Cc10FrontierSnapshot s = client.Snapshot;
            switch (systemId)
            {
                case Cc10SystemId.Tavern: AddTavern(vm, s); break;
                case Cc10SystemId.Missions: AddMissions(vm, client, s); break;
                case Cc10SystemId.WorldMap: AddPhases(vm, s); AddNodes(vm, s); break;
                case Cc10SystemId.NpcSpots: AddSpots(vm, s); break;
                case Cc10SystemId.GuildTerritory: AddContestDistricts(vm, client, s); break;
                case Cc10SystemId.IndividualResearch: AddResearch(vm, client, s, Cc10ResearchScope.Individual); break;
                case Cc10SystemId.GuildResearch: AddResearch(vm, client, s, Cc10ResearchScope.Guild); break;
                case Cc10SystemId.Minigame: AddMinigame(vm, client, s); break;
                case Cc10SystemId.Cargo: AddCargo(vm, client, s); break;
                case Cc10SystemId.Journal: AddJournal(vm, s); break;
            }

            if (systemId == "CardTraining") AddCards(vm, cards);

            if (vm.ReadOnly)
            {
                foreach (Cc10Row row in vm.Rows)
                {
                    if (!row.HasAction) continue;
                    row.ActionEnabled = false;
                    if (string.IsNullOrEmpty(row.DisabledReason)) row.DisabledReason = vm.Banner;
                }
            }
            return vm;
        }

        private static void AddCards(Cc10SectionVm vm, IEnumerable<CardProgressionRecord> cards)
        {
            if (cards == null) return;
            foreach (CardProgressionRecord rec in cards)
            {
                if (rec == null || string.IsNullOrEmpty(rec.cardId)) continue;
                bool max = rec.cardLevel >= Cc10Rules.CardLevelCap;
                int cost = Cc10Rules.CardTrainingCost(rec.cardLevel);
                var row = new Cc10Row
                {
                    Title = rec.cardId + "  Lv " + rec.cardLevel,
                    Detail = max ? "Max level" : "Training XP " + rec.trainingXp + " / " + cost,
                    EntityKey = rec.cardId,
                    ActionEnabled = false, // no CC10 endpoint owns card training; existing Collection flow does
                };
                vm.Rows.Add(row);
            }
        }

        private static void AddTavern(Cc10SectionVm vm, Cc10FrontierSnapshot s)
        {
            Cc10TavernDto t = s.tavern ?? new Cc10TavernDto();
            bool max = t.level >= Cc10Rules.TavernMaxLevel;
            var project = t.activeProject;
            // Server-derived (never client-computed): the caller's own current active-mission cap
            // and how many of their missions are actually Active right now.
            int activeCount = s.missions.Count(m => m.status == Cc10MissionStatus.Active);
            string slots = " - " + activeCount + "/" + t.activeMissionSlots + " active missions";

            if (project != null)
            {
                vm.Rows.Add(new Cc10Row
                {
                    Title = "Tavern  Lv " + t.level + " -> " + project.toLevel,
                    Detail = project.goldCost + " Gold + " + project.materialsCost + " Materials" + slots,
                    ActionLabel = "Complete",
                    Endpoint = Cc10Endpoints.CompleteTavernUpgrade,
                    EntityKey = "tavern",
                    ActionEnabled = true, // server rejects with NOT_READY if readyUtcMs hasn't passed
                });
                return;
            }

            vm.Rows.Add(new Cc10Row
            {
                Title = "Tavern  Lv " + t.level,
                Detail = (max ? "Fully upgraded" : "Start the next upgrade") + slots,
                ActionLabel = "Upgrade",
                Endpoint = Cc10Endpoints.StartTavernUpgrade,
                EntityKey = "tavern",
                ActionEnabled = !max,
                DisabledReason = "Fully upgraded",
            });
        }

        private static void AddMissions(Cc10SectionVm vm, Cc10FrontierClient client, Cc10FrontierSnapshot s)
        {
            foreach (Cc10MissionDto m in s.missions)
            {
                var row = new Cc10Row { Title = MissionTitle(m.type) + PoolSuffix(m.npcPool), EntityKey = m.missionId };
                row.Payload["missionId"] = m.missionId;
                string reward = Cc10Rules.MissionGoldReward + " Gold + " + Cc10Rules.MissionMaterialReward + " Materials";
                string pool = m.npcPool != null ? " (" + m.npcPool.poolName + ")" : string.Empty;
                switch (m.status)
                {
                    case Cc10MissionStatus.Active:
                        row.Detail = "Active - " + Cc10ServerClock.FormatRemaining(client.Clock.RemainingMs(m.readyUtcMs)) + pool;
                        row.ActionLabel = "Abandon";
                        row.Endpoint = Cc10Endpoints.AbandonMission;
                        row.ActionEnabled = true;
                        break;
                    case Cc10MissionStatus.Completed:
                        row.Detail = "Completed - " + reward;
                        row.ActionLabel = "Claim";
                        row.Endpoint = Cc10Endpoints.ClaimMission;
                        row.ActionEnabled = true;
                        break;
                    default: // Claimed / Failed / Abandoned / Expired - terminal, read-only
                        row.Detail = m.status;
                        break;
                }
                vm.Rows.Add(row);
            }

            // Assignable slots: one row per unlocked mission type with a free spot this UTC day,
            // derived from the spots list (server-owned; spots are mission sources, not faucets).
            // Slot-full preview uses only two server-provided numbers - no per-level cap table is
            // reimplemented here; the server alone enforces the real limit (MissionSlotsFull).
            int assignActiveCount = s.missions.Count(m => m.status == Cc10MissionStatus.Active);
            int assignActiveSlots = s.tavern != null ? s.tavern.activeMissionSlots : 0;
            bool slotsFull = assignActiveSlots > 0 && assignActiveCount >= assignActiveSlots;
            foreach (Cc10Rules.MissionRule rule in Cc10Rules.MissionRules)
            {
                Cc10NpcSpotDto spot = s.spots.FirstOrDefault(sp => sp.missionType == rule.Type && sp.status == Cc10SpotStatus.Available);
                if (spot == null) continue;
                var row = new Cc10Row
                {
                    Title = MissionTitle(rule.Type) + " (assign)",
                    Detail = Cc10Rules.MissionGoldReward + " Gold + " + Cc10Rules.MissionMaterialReward
                        + " Materials - " + Cc10Rules.MissionStaminaCost + " Stamina - " + rule.Minutes + "m",
                    ActionLabel = "Start",
                    Endpoint = Cc10Endpoints.AssignMission,
                    EntityKey = "assign:" + spot.spotId,
                    ActionEnabled = !slotsFull,
                    DisabledReason = Cc10Copy.MissionSlotsFull,
                };
                row.Payload["missionType"] = rule.Type;
                row.Payload["spotId"] = spot.spotId;
                vm.Rows.Add(row);
            }
        }

        /// <summary>Display-only suffix naming the mission's deterministically-selected NPC pool
        /// (server-computed from the mission's own EncounterSeed) - never client-chosen.</summary>
        private static string PoolSuffix(Cc10NpcPoolDto pool) =>
            pool != null && !string.IsNullOrEmpty(pool.poolName) ? " (" + pool.poolName + ")" : string.Empty;

        public static string MissionTitle(string type)
        {
            switch (type)
            {
                case Cc10MissionType.NpcPatrol: return "NPC Patrol";
                case Cc10MissionType.RelicRescue: return "Relic Rescue";
                case Cc10MissionType.VeinConvoy: return "Vein Convoy";
                default: return type;
            }
        }

        /// <summary>Read-only phase ladder at the top of World Map (server-evaluated Tavern level +
        /// reported Campaign chapter; never computed client-side).</summary>
        private static void AddPhases(Cc10SectionVm vm, Cc10FrontierSnapshot s)
        {
            foreach (Cc10PhaseDto p in s.phases)
            {
                bool current = p.phase == s.phase;
                vm.Rows.Add(new Cc10Row
                {
                    Title = PhaseTitle(p.phase) + (current ? " (current)" : string.Empty),
                    Detail = p.unlocked
                        ? "Unlocked"
                        : "Locked - Tavern Lv " + p.requiredTavernLevel + (p.requiredCampaignChapter > 0
                            ? " + Campaign ch. " + p.requiredCampaignChapter : string.Empty),
                    EntityKey = "phase:" + p.phase,
                });
            }
        }

        public static string PhaseTitle(string phase)
        {
            switch (phase)
            {
                case Cc10MapPhase.HomeOutpost: return "Home Outpost";
                case Cc10MapPhase.OuterMarches: return "Outer Marches";
                case Cc10MapPhase.InnerReach: return "Inner Reach";
                case Cc10MapPhase.CentralRealm: return "Central Realm";
                default: return phase;
            }
        }

        private static void AddNodes(Cc10SectionVm vm, Cc10FrontierSnapshot s)
        {
            foreach (Cc10MapNodeDto n in s.nodes)
            {
                var row = new Cc10Row
                {
                    Title = n.regionId + " / " + n.nodeId + " [" + PhaseTitle(n.phase) + ", " + n.encounterBand + "]"
                        + (n.isContestDistrict ? " (contest district)" : string.Empty),
                    EntityKey = n.nodeId,
                };
                row.Payload["nodeId"] = n.nodeId;

                if (n.owned)
                {
                    row.Detail = "Owned" + (n.expanded ? " - expanded" : string.Empty);
                }
                else if (n.discovered)
                {
                    // Adjacency + phase gated ownership. The server enforces both; this preview
                    // only explains why the button is disabled, never decides it.
                    bool adjacentToOwned = s.nodes.Any(other => other.owned
                        && other.neighbors != null && other.neighbors.Contains(n.nodeId));
                    row.Detail = "Discovered, not yet owned";
                    row.ActionLabel = "Expand";
                    row.Endpoint = Cc10Endpoints.ExpandNode;
                    row.ActionEnabled = n.phaseUnlocked && adjacentToOwned;
                    row.DisabledReason = !n.phaseUnlocked ? "Phase not unlocked yet" : "Not adjacent to an owned location";
                }
                else
                {
                    bool adjacentToDiscovered = s.nodes.Any(other => other.discovered
                        && other.neighbors != null && other.neighbors.Contains(n.nodeId));
                    row.Detail = "Undiscovered";
                    row.ActionLabel = "Discover";
                    row.Endpoint = Cc10Endpoints.DiscoverNode;
                    row.ActionEnabled = adjacentToDiscovered;
                    row.DisabledReason = "Not adjacent to a discovered location yet";
                }
                vm.Rows.Add(row);
            }
        }

        /// <summary>NPC hotspots scattered across discovered nodes - read-only; a hotspot only ever
        /// binds to the mission the server already generated for it (spots are mission sources,
        /// never independent faucets).</summary>
        private static void AddSpots(Cc10SectionVm vm, Cc10FrontierSnapshot s)
        {
            foreach (Cc10NpcSpotDto p in s.spots)
                vm.Rows.Add(new Cc10Row
                {
                    Title = MissionTitle(p.missionType) + " hotspot @ " + p.nodeId,
                    Detail = p.status,
                    EntityKey = p.spotId,
                });
        }

        /// <summary>Central Realm's three fixed contest districts - a genuine cross-guild race.
        /// Enroll is offered only when the server says the caller's own guild is presently top-3
        /// eligible and no district is enrolled yet; resolution is operator-gated, never a player
        /// action, so it is shown as status only.</summary>
        private static void AddContestDistricts(Cc10SectionVm vm, Cc10FrontierClient client, Cc10FrontierSnapshot s)
        {
            Cc10WorldMapContestDto[] canonical = client != null && client.WorldMap != null ? client.WorldMap.centralContest : null;
            foreach (Cc10ContestDistrictDto d in s.contestDistricts)
            {
                var row = new Cc10Row { Title = "Contest: " + d.districtId, EntityKey = d.districtId };
                // Colour token, verbatim from the server: the canonical snapshot's GuildOwned row wins; otherwise
                // the frontier district's own token. ExplicitlyUnowned never carries one.
                Cc10WorldMapContestDto held = canonical == null ? null : System.Array.Find(canonical, c => c != null && c.districtId == d.districtId);
                if (d.status == "ExplicitlyUnowned") row.GuildColorToken = null;
                else if (held != null && held.ownershipState == Cc10ContestOwnershipState.GuildOwned) row.GuildColorToken = held.guildColorToken;
                else row.GuildColorToken = d.status == Cc10ContestStatus.Owned ? d.ownerGuildColorToken : d.enrolledGuildColorToken;
                row.Payload["districtId"] = d.districtId;
                switch (d.status)
                {
                    case Cc10ContestStatus.NotEnrolled:
                        row.Detail = d.callerGuildEligible ? "Eligible - top 3 this season" : "Not eligible this season";
                        row.ActionLabel = "Enroll";
                        row.Endpoint = Cc10Endpoints.EnrollContestDistrict;
                        row.ActionEnabled = d.callerGuildEligible;
                        row.DisabledReason = "Your guild is not currently top-3";
                        break;
                    case Cc10ContestStatus.Owned:
                        row.Detail = "Owned by " + (d.ownerGuildPseudonym ?? "another guild");
                        break;
                    default:
                        row.Detail = d.status + (d.enrolledGuildPseudonym != null ? " - " + d.enrolledGuildPseudonym : string.Empty);
                        break;
                }
                vm.Rows.Add(row);
            }
        }

        /// <summary>Research rows: started/completed instances come straight from the server
        /// (<paramref name="s"/>.research); a catalog node not yet started has NO server instance
        /// at all (GetFrontierState only ever returns instances), so an "Available"/"Locked" row is
        /// built from the real, server-authoritative <see cref="Cc10FrontierClient.ResearchCatalog"/>
        /// (GetResearchCatalog, BE baac6c8b) - purely to offer the Start button and explain a lock;
        /// the server independently re-validates cost, prerequisite, phase and top-three-guild
        /// eligibility on every real Start/Contribute call regardless of what this shows.
        /// CC11-MS-RESEARCH-005: no name/description/effect field exists on the real catalog DTO -
        /// shown as "Effect details unavailable" rather than invented.</summary>
        private static void AddResearch(Cc10SectionVm vm, Cc10FrontierClient client, Cc10FrontierSnapshot s, string scope)
        {
            var started = new HashSet<string>();
            foreach (Cc10ResearchDto n in s.research)
            {
                if (n.scope != scope) continue;
                started.Add(n.nodeId);
                var row = new Cc10Row { Title = n.nodeId, EntityKey = n.nodeId };
                row.Payload["nodeId"] = n.nodeId;
                if (n.status == Cc10ResearchStatus.Completed)
                {
                    row.Detail = "Completed";
                }
                else
                {
                    long left = client.Clock.RemainingMs(n.readyUtcMs);
                    row.Detail = "Researching - " + Cc10ServerClock.FormatRemaining(left);
                    if (left <= 0)
                    {
                        row.ActionLabel = "Complete";
                        row.Endpoint = scope == Cc10ResearchScope.Guild
                            ? Cc10Endpoints.CompleteGuildResearch : Cc10Endpoints.CompleteResearch;
                        row.ActionEnabled = true;
                    }
                    else
                    {
                        row.ActionLabel = "Cancel";
                        row.Endpoint = scope == Cc10ResearchScope.Guild
                            ? Cc10Endpoints.CancelGuildResearch : Cc10Endpoints.CancelResearch;
                        row.ActionEnabled = true;
                    }
                }
                vm.Rows.Add(row);
            }

            if (client.LastResearchCatalogRefresh == Cc10ReadRefresh.NotAttempted)
            {
                vm.Rows.Add(new Cc10Row { Title = "Catalog", Detail = "Loading research catalog...", EntityKey = "research-catalog-loading" });
                return;
            }
            if (client.LastResearchCatalogRefresh != Cc10ReadRefresh.Accepted)
            {
                    vm.Rows.Add(new Cc10Row { Title = "Catalog", Detail = "Open Academy Research to begin.", EntityKey = "research-catalog-empty" });
                return;
            }

            foreach (Cc10ResearchNodeDefinitionDto cat in client.ResearchCatalog)
            {
                if (cat.scope != scope || started.Contains(cat.nodeId)) continue;
                bool prereqsMet = cat.prerequisites.All(p => s.research.Any(r => r.nodeId == p && r.status == Cc10ResearchStatus.Completed));
                var row = new Cc10Row { Title = cat.nodeId, EntityKey = cat.nodeId };
                row.Payload["nodeId"] = cat.nodeId;

                var gate = new System.Text.StringBuilder();
                if (cat.requiredTavernLevel > 0) gate.Append("Tavern Lv." + cat.requiredTavernLevel + "; ");
                if (!string.IsNullOrEmpty(cat.requiredPhase)) gate.Append("Realm phase " + cat.requiredPhase + "; ");
                if (!string.IsNullOrEmpty(cat.requiredPlayerPhase)) gate.Append("Player phase " + cat.requiredPlayerPhase + "; ");
                if (cat.requiredContributionPoints > 0) gate.Append(cat.requiredContributionPoints + " guild contribution pts; ");
                if (scope == Cc10ResearchScope.Guild && cat.requiresTopThreeGuild) gate.Append("Guild must be top-3; ");
                if (!prereqsMet) gate.Append("Prerequisite not met; ");
                row.DisabledReason = gate.Length > 0 ? gate.ToString().TrimEnd(' ', ';') : null;

                row.Detail = "Available - " + cat.goldCost + " Gold + " + cat.materialsCost + " Materials - "
                    + Cc10ServerClock.FormatRemaining(cat.durationMs) + " - View effect details in Academy";
                row.ActionLabel = scope == Cc10ResearchScope.Guild ? "Start (guild)" : "Start";
                row.Endpoint = scope == Cc10ResearchScope.Guild ? Cc10Endpoints.StartGuildResearch : Cc10Endpoints.StartResearch;
                row.ActionEnabled = prereqsMet; // server independently re-checks phase/top-three/cost
                vm.Rows.Add(row);
            }
        }

        /// <summary>Per-node research detail (hub -> specialty domain -> THIS). Read-only requirement rows built only
        /// from the real, server-authoritative catalog node (GetResearchCatalog) plus the player's own snapshot, then the
        /// node's EXISTING action row exactly as AddResearch built it (same label, endpoint, enabled state and
        /// DisabledReason) - nothing here decides eligibility, a cost or an effect; the server re-validates every gate
        /// on the real Start call. Tavern level and prerequisites show met/not met because the snapshot carries them;
        /// phase, contribution and top-three requirements are shown as the server states them, with no verdict.</summary>
        /// <summary>The visible cue on a research node row that its title area opens the node detail.</summary>
        public const string ResearchNodeDetailsLabel = "Details >";

        public static List<Cc10Row> BuildResearchNodeDetail(Cc10FrontierClient client, Cc10Row actionRow, string scope)
        {
            var rows = new List<Cc10Row>();
            Cc10ResearchNodeDefinitionDto def = client.ResearchCatalog?.FirstOrDefault(c => c.nodeId == actionRow.EntityKey && c.scope == scope);
            Cc10FrontierSnapshot s = client.Snapshot;
            if (def != null)
            {
                rows.Add(new Cc10Row { Title = "Cost", Detail = def.goldCost + " Gold + " + def.materialsCost + " Materials", EntityKey = "req-cost" });
                rows.Add(new Cc10Row { Title = "Duration", Detail = Cc10ServerClock.FormatRemaining(def.durationMs), EntityKey = "req-duration" });
                if (def.requiredTavernLevel > 0)
                {
                    string state = s == null ? string.Empty : s.tavern.level >= def.requiredTavernLevel ? " - met" : " - not met";
                    rows.Add(new Cc10Row { Title = "Tavern level", Detail = "Lv." + def.requiredTavernLevel + state, EntityKey = "req-tavern" });
                }
                if (!string.IsNullOrEmpty(def.requiredPhase))
                    rows.Add(new Cc10Row { Title = "Realm phase", Detail = def.requiredPhase, EntityKey = "req-phase" });
                if (!string.IsNullOrEmpty(def.requiredPlayerPhase))
                    rows.Add(new Cc10Row { Title = "Player phase", Detail = def.requiredPlayerPhase, EntityKey = "req-player-phase" });
                if (def.requiredContributionPoints > 0)
                    rows.Add(new Cc10Row { Title = "Guild contribution", Detail = def.requiredContributionPoints + " pts", EntityKey = "req-contribution" });
                if (scope == Cc10ResearchScope.Guild && def.requiresTopThreeGuild)
                    rows.Add(new Cc10Row { Title = "Guild standing", Detail = "Guild must be top-3", EntityKey = "req-top3" });
                foreach (string p in def.prerequisites ?? System.Array.Empty<string>())
                {
                    bool done = s != null && s.research.Any(r => r.nodeId == p && r.status == Cc10ResearchStatus.Completed);
                    rows.Add(new Cc10Row { Title = "Prerequisite", Detail = p + (done ? " - completed" : " - not completed"), EntityKey = "req-prereq-" + p });
                }
                rows.Add(new Cc10Row { Title = "Effect", Detail = "Effect details will appear here.", EntityKey = "req-effect" });
            }
            rows.Add(actionRow);
            return rows;
        }

        /// <summary>Derives a research row's specialty-domain label purely from its own EXISTING
        /// NodeId (e.g. "IND_CAPACITY_01" -&gt; "Capacity", "GUILD_TERRITORY_01" -&gt; "Territory") -
        /// no new domain data, name or grouping scheme is invented here; MOS_v1.2 §11.2's own
        /// "Economy, Construction, Research, Collection/Crafting, Empire Utility" domain list is a
        /// DRAFT (not owner-approved per docs/DOCUMENT_AUTHORITY_AND_STATUS_2026-09-16.md) and is
        /// deliberately NOT used here - this reads only the real, already-shipped
        /// Cc10Rules.ResearchCatalog NodeId strings the server/catalog already define. Falls back
        /// to the whole NodeId when it does not follow the "SCOPE_DOMAIN_NN" convention.</summary>
        public static string ResearchDomainOf(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return string.Empty;
            string[] parts = nodeId.Split('_');
            if (parts.Length < 2) return nodeId;
            string mid = parts[1];
            return mid.Length == 0 ? mid : char.ToUpperInvariant(mid[0]) + mid.Substring(1).ToLowerInvariant();
        }

        /// <summary>Vein Relay session row (BE 6e93d10d). Available and Active are BOTH real
        /// server statuses - a created session (Play -> CreateMinigameSession) is Available until
        /// the player explicitly Starts it (StartMinigameSession, a distinct call), which begins
        /// the real 30-second deadline from startedUtcMs. Cost/reward stay 0
        /// (CC10_ECONOMY_NEUTRAL_0_0) unless a receipt says otherwise; this layer never computes
        /// either. The actual 12-round lane play happens on the presenter's dedicated play surface
        /// once Active; this row only ever shows Start/Abandon/Claim/Play-again.</summary>
        /// <summary>The locked, server-validated retry cooldown (CC10Rows.cs, 10 minutes / 600
        /// seconds) - a fixed rule, not a live countdown (BE exposes no cooldown-remaining field on
        /// the session DTO to derive one from). The real enforcement is always the server's own
        /// MINIGAME_COOLING_DOWN rejection on an actual too-soon retry, never this copy.</summary>
        private static readonly string CooldownCopy = "Retry allowed after " + Cc10Rules.MinigameCooldownMinutes + " minutes.";

        private static void AddMinigame(Cc10SectionVm vm, Cc10FrontierClient client, Cc10FrontierSnapshot s)
        {
            Cc10MinigameSessionDto g = s.minigame;
            var row = new Cc10Row { Title = "Vein Relay", EntityKey = "minigame" };
            if (g == null)
            {
                row.Detail = "12 rounds in 30 s. Hit " + VeinRelayRules.PassMark + " to win " + VeinRelayRules.RewardGold + " Gold + " + VeinRelayRules.RewardMaterials + " Materials. " + VeinRelayRules.StaminaCost + " Stamina to start, " + VeinRelayRules.MaxClaimsPerDay + " claims a day.";      // MT-71
                row.ActionLabel = "Play";
                row.Endpoint = Cc10Endpoints.CreateMinigameSession;
                row.ActionEnabled = true;
                vm.Rows.Add(row);
                return;
            }

            row.Payload["sessionId"] = g.sessionId;
            switch (g.status)
            {
                case Cc10MinigameStatus.Available:
                case Cc10MinigameStatus.Started: // wire-compat alias; server never produces this
                    row.Detail = "Ready - not started yet";
                    row.ActionLabel = "Start";
                    row.Endpoint = Cc10Endpoints.StartMinigameSession;
                    row.ActionEnabled = true;
                    break;
                case Cc10MinigameStatus.Active:
                    row.Detail = "In progress - " + Cc10ServerClock.FormatRemaining(client.Clock.RemainingMs(g.expiresUtcMs));
                    row.ActionLabel = "Abandon";
                    row.Endpoint = Cc10Endpoints.AbandonMinigameSession;
                    row.ActionEnabled = true;
                    break;
                case Cc10MinigameStatus.Submitted: // wire-compat alias; server never produces this
                    row.Detail = "Result submitted - awaiting verification";
                    break;
                case Cc10MinigameStatus.Verified:
                    row.Detail = "Verified" + (g.verifiedScore.HasValue ? " - score " + g.verifiedScore.Value : string.Empty);
                    row.ActionLabel = "Claim";
                    row.Endpoint = Cc10Endpoints.ClaimMinigameResult;
                    row.ActionEnabled = true;
                    break;
                case Cc10MinigameStatus.Claimed:
                    row.Detail = "Claimed";
                    break;
                case Cc10MinigameStatus.Failed:
                    row.Detail = "Failed - nothing claimed. " + CooldownCopy;
                    row.ActionLabel = "Play again";
                    row.Endpoint = Cc10Endpoints.CreateMinigameSession;
                    row.ActionEnabled = true; // server enforces the real cooldown (MINIGAME_COOLING_DOWN), not this row
                    break;
                case Cc10MinigameStatus.Expired:
                    row.Detail = "Expired. " + CooldownCopy;
                    row.ActionLabel = "Play again";
                    row.Endpoint = Cc10Endpoints.CreateMinigameSession;
                    row.ActionEnabled = true;
                    break;
                case Cc10MinigameStatus.Abandoned:
                    row.Detail = "Abandoned. " + CooldownCopy;
                    row.ActionLabel = "Play again";
                    row.Endpoint = Cc10Endpoints.CreateMinigameSession;
                    row.ActionEnabled = true;
                    break;
                default:
                    row.Detail = g.status;
                    break;
            }
            vm.Rows.Add(row);
        }

        private static void AddCargo(Cc10SectionVm vm, Cc10FrontierClient client, Cc10FrontierSnapshot s)
        {
            foreach (Cc10CargoDto c in s.cargo)
            {
                var row = new Cc10Row { Title = c.cargoId, EntityKey = c.cargoId };
                row.Payload["cargoId"] = c.cargoId;
                switch (c.status)
                {
                    case Cc10CargoStatus.Accepted:
                        row.Detail = "Accepted - ready to scout";
                        row.ActionLabel = "Scout";
                        row.Endpoint = Cc10Endpoints.ScoutCargo;
                        row.ActionEnabled = true;
                        break;
                    case Cc10CargoStatus.Scouting:
                        row.Detail = "Scouting - route: " + string.Join(" -> ", c.routeNodeIds ?? System.Array.Empty<string>());
                        row.ActionLabel = "Dispatch";
                        row.Endpoint = Cc10Endpoints.DispatchCargo;
                        row.ActionEnabled = true;
                        break;
                    case Cc10CargoStatus.Active:
                        row.Detail = "En route - " + Cc10ServerClock.FormatRemaining(client.Clock.RemainingMs(c.arriveUtcMs))
                            + (c.encounterRequired ? " (encounter required)" : "");
                        row.ActionLabel = "Deliver";
                        row.Endpoint = Cc10Endpoints.DeliverCargo;
                        row.ActionEnabled = !c.encounterRequired; // an encounter needs a Battle attestation first
                        row.DisabledReason = c.encounterRequired ? "Resolve the encounter first" : string.Empty;
                        break;
                    case Cc10CargoStatus.Delivered:
                        row.Detail = "Delivered - " + c.haulGold + " Gold + " + c.haulMaterials + " Materials (not yet claimed)";
                        row.ActionLabel = "Claim";
                        row.Endpoint = Cc10Endpoints.ClaimMission; // claim settles via the bound mission's claim
                        row.ActionEnabled = true;
                        break;
                    case Cc10CargoStatus.Intercepted:
                        row.Detail = "Intercepted by an NPC patrol" + (c.terminalReason != null ? " (" + c.terminalReason + ")" : string.Empty)
                            + " - the haul was lost, permanent progression untouched";
                        break;
                    default: // Abandoned / Expired / Failed - terminal, read-only
                        row.Detail = c.status + (c.terminalReason != null ? " (" + c.terminalReason + ")" : string.Empty);
                        break;
                }
                vm.Rows.Add(row);
            }
        }

        /// <summary>A read-only settled-activity log from the snapshot's own journal[] - server fields only
        /// (serverUtcMs, kind, entityId, receiptId), newest first. Nothing here is actionable: a journal entry
        /// already records something settled (a claim, a delivery, an evolution...); re-claiming happens, if at
        /// all, from that system's own row, never from here. No currency, reward or outcome text is invented -
        /// the raw server "kind" string is shown verbatim.</summary>
        private static void AddJournal(Cc10SectionVm vm, Cc10FrontierSnapshot s)
        {
            vm.ReadOnly = true;
            foreach (Cc10JournalEntryDto e in (s.journal ?? System.Array.Empty<Cc10JournalEntryDto>())
                .OrderByDescending(e => e.serverUtcMs))
            {
                var row = new Cc10Row
                {
                    Title = e.kind,
                    Detail = (string.IsNullOrEmpty(e.entityId) ? string.Empty : e.entityId)
                        + (string.IsNullOrEmpty(e.receiptId) ? string.Empty : " - receipt " + e.receiptId),
                    EntityKey = e.receiptId,
                };
                row.Payload["serverUtcMs"] = e.serverUtcMs;
                vm.Rows.Add(row);
            }
            if (vm.Rows.Count == 0) vm.Banner = "No journal entries yet.";
        }

        /// <summary>Guild territory contribution ledger, from a separately-loaded GetGuildState
        /// (<see cref="Cc10FrontierClient.GuildSnapshot"/> - the frontier snapshot itself has no
        /// per-guild territory rows). Contribution is a single command per member per window; the
        /// server decides eligibility/window/points, never this layer.</summary>
        public static Cc10SectionVm BuildGuildTerritory(Cc10FrontierClient client, string callerPseudonym)
        {
            var vm = new Cc10SectionVm { SystemId = Cc10SystemId.GuildTerritory, Title = "Territory" };
            if (client.GuildSnapshot == null)
            {
                vm.Banner = TerritoryUnloadedCopy(client);
                vm.ReadOnly = true;
                return vm;
            }

            // Independent of the main FrontierSnapshot load (GetGuildState is its own query); only
            // gates on live connectivity and the disabled-systems list when that snapshot exists.
            vm.ReadOnly = client.Connection != Cc10Connection.Online || client.IsSystemDisabled(Cc10SystemId.GuildTerritory);
            if (vm.ReadOnly) vm.Banner = client.Connection != Cc10Connection.Online ? TerritoryStaleNote : Cc10Copy.SystemDisabled;
            else if (client.LastGuildStateRefresh == Cc10ReadRefresh.Malformed)
                vm.Banner = IsConflictCode(client.LastGuildStateErrorCode) ? StaleConflictCopy : "Territory data could not be refreshed. Showing the last known data.";
            if (client.GuildSnapshot.territories == null || client.GuildSnapshot.territories.Length == 0)
            {
                if (string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No territories reported.";
                return vm;
            }
            foreach (Cc10TerritoryDto t in client.GuildSnapshot.territories)
            {
                bool alreadyContributed = t.contributedMembers != null && t.contributedMembers.Contains(callerPseudonym);
                var row = new Cc10Row
                {
                    Title = t.territoryId,
                    Detail = (string.IsNullOrEmpty(t.ownerGuildPseudonym) ? "Unclaimed" : "Held by " + t.ownerGuildPseudonym)
                        + " - window ends " + Cc10ServerClock.FormatRemaining(client.Clock.RemainingMs(t.windowEndUtcMs)),
                    EntityKey = t.territoryId,
                    ActionLabel = MyriadOfDragons.UI.StringTable.T("cc10viewmodels.contribute", "Contribute"),
                    Endpoint = Cc10Endpoints.ContributeTerritory,
                    ActionEnabled = !alreadyContributed,
                    DisabledReason = "Already contributed this window",
                };
                row.Payload["territoryId"] = t.territoryId;
                if (vm.ReadOnly) { row.ActionEnabled = false; row.DisabledReason = vm.Banner; }
                vm.Rows.Add(row);
            }
            return vm;
        }

        public const string TerritoryStaleNote = "Offline - showing the last known territory data.";
        public const string StaleConflictCopy = "That data changed on the server. Showing the last known data - refresh to update.";
        public const string RankingStaleNote = "Offline - showing the last known ranking.";

        private static bool IsConflictCode(string code) => code == Cc10Errors.Conflict || code == Cc10Errors.AuthorityStale;

        private static string TerritoryUnloadedCopy(Cc10FrontierClient client)
        {
            if (client.Connection == Cc10Connection.Offline || client.LastGuildStateRefresh == Cc10ReadRefresh.Offline) return Cc10Copy.Offline;
            if (client.LastGuildStateRefresh == Cc10ReadRefresh.Malformed)
                return IsConflictCode(client.LastGuildStateErrorCode) ? StaleConflictCopy : "Open Guild Hall to refresh territory.";
            return "Loading...";
        }

        /// <summary>Ranking with its truthful read state: accepted-empty, unavailable, offline-stale and
        /// stale/conflict are each said plainly; rows are only ever the server's own last answer.</summary>
        public static Cc10SectionVm BuildRanking(Cc10FrontierClient client, string systemId, Cc10RankingViewDto view)
        {
            Cc10SectionVm vm = BuildRanking(systemId, view);
            bool offline = client.Connection == Cc10Connection.Offline || client.LastRankingViewRefresh == Cc10ReadRefresh.Offline;
            if (view == null)
            {
                if (offline) vm.Banner = Cc10Copy.Offline;
                else if (client.LastRankingViewRefresh == Cc10ReadRefresh.Malformed)
                    vm.Banner = IsConflictCode(client.LastRankingViewErrorCode) ? StaleConflictCopy : "Ranking entries will appear here.";
                return vm;
            }
            if (offline) vm.Banner = RankingStaleNote;
            else if (client.LastRankingViewRefresh == Cc10ReadRefresh.Malformed)
                vm.Banner = IsConflictCode(client.LastRankingViewErrorCode) ? StaleConflictCopy : "Rankings could not be refreshed. Showing the last known ranking.";
            else if ((view.entries == null || view.entries.Length == 0) && view.you == null)
                vm.Banner = "No ranking entries yet.";
            return vm;
        }

        /// <summary>Rendering only for a ranking view the host already fetched (a season id source
        /// - e.g. the active season from a Home/Season UI - is outside this shell's scope). Entries
        /// are shown in exactly the order the server returned them: tie order is the server's own
        /// deterministic rule (points desc, then earliest LastScoredUtcMs, then pseudonym), never
        /// re-sorted here.</summary>
        public static Cc10SectionVm BuildRanking(string systemId, Cc10RankingViewDto view)
        {
            var vm = new Cc10SectionVm { SystemId = systemId, Title = SectionTitle(systemId), ReadOnly = true };
            if (view == null)
            {
                vm.Banner = "Opens later.";
                return vm;
            }

            vm.Rows.Add(new Cc10Row { Title = "Season " + view.seasonId, Detail = view.state, EntityKey = "season:" + view.seasonId });
            foreach (Cc10RankingEntryDto e in view.entries)
                vm.Rows.Add(new Cc10Row { Title = "#" + e.rank + "  " + e.subjectPseudonym, Detail = e.points + " pts", EntityKey = "rank:" + e.rank });
            if (view.you != null)
                vm.Rows.Add(new Cc10Row { Title = "You: #" + view.you.rank, Detail = view.you.points + " pts", EntityKey = "rank:you" });
            return vm;
        }

        // ---- Guild Hall sub-sections (GUI-CC11-095: ported from 72ba8b39 onto this integration base) ----
        // Members, Offices, Positions, Store, Research, Announcements: real Cc10GuildManagementSnapshotDto
        // data only. Search/Discover, Settings and Rankings entry: no BE/WH endpoint exists for any of the
        // three, so each is its own real, reachable section showing an honest "not available" banner -
        // never a missing tab, never placeholder search/settings/ranking content. Independent of the main
        // FrontierSnapshot (GetGuildHallManagement is its own query), like BuildGuildTerritory above.

        public static class Cc10GuildHallSection
        {
            public const string Members = "Members";
            public const string Offices = "Offices";
            public const string Positions = "Positions";
            public const string Store = "Store";
            public const string Research = "Research";
            public const string Announcements = "Announcements";
            public const string SearchDiscover = "SearchDiscover";
            public const string GuildSettings = "GuildSettings";
            public const string RankingsEntry = "RankingsEntry";
            public static readonly string[] Order =
            {
                Members, Offices, Positions, Store, Research, Announcements, SearchDiscover, GuildSettings, RankingsEntry,
            };
            public static readonly string[] Blocked = { SearchDiscover, GuildSettings, RankingsEntry };
            public static string TabLabel(string section) => section switch
            {
                SearchDiscover => "Search",
                GuildSettings => "Settings",
                RankingsEntry => "Rankings",
                _ => section,
            };
        }

        /// <summary>Truthful state of the caller's guild read, derived only from what the server last answered.
        /// NoGuild is claimed only after an ACCEPTED identity read said so; a failed or pending read is Unavailable or
        /// Loading, never "no guild".</summary>
        public enum GuildLoad { Loading, Offline, Unavailable, NoGuild, Ready, ReadyStale }

        public static GuildLoad ClassifyGuild(Cc10FrontierClient client)
        {
            bool online = client.Connection == Cc10Connection.Online;
            if (string.IsNullOrEmpty(client.GuildId))
            {
                switch (client.LastGuildIdentityRefresh)
                {
                    case Cc10GuildIdentityRefresh.Accepted: return GuildLoad.NoGuild;
                    case Cc10GuildIdentityRefresh.NotAttempted: return client.Connection == Cc10Connection.Offline ? GuildLoad.Offline : GuildLoad.Loading;
                    case Cc10GuildIdentityRefresh.Offline: return GuildLoad.Offline;
                    default: return GuildLoad.Unavailable;
                }
            }
            if (client.GuildManagement != null) return online ? GuildLoad.Ready : GuildLoad.ReadyStale;
            if (client.LastGuildManagementRefresh == Cc10ReadRefresh.NotAttempted) return client.Connection == Cc10Connection.Offline ? GuildLoad.Offline : GuildLoad.Loading;
            return online ? GuildLoad.Unavailable : GuildLoad.Offline;
        }

        public const string GuildStaleNote = "Offline - showing the last data the server sent.";

        public static string GuildLoadMessage(GuildLoad state)
        {
            switch (state)
            {
                case GuildLoad.Loading: return "Loading...";
                case GuildLoad.Offline: return Cc10Copy.Offline;
                case GuildLoad.Unavailable: return "Open Guild Hall to refresh guild data.";
                case GuildLoad.NoGuild: return "No guild yet.";
                case GuildLoad.ReadyStale: return GuildStaleNote;
                default: return string.Empty;
            }
        }

        private static Cc10SectionVm GuildHallSectionShell(Cc10FrontierClient client, string title, out Cc10GuildManagementSnapshotDto snapshot)
        {
            var vm = new Cc10SectionVm { SystemId = Cc10SystemId.GuildHallManagement, Title = title, ReadOnly = true };
            snapshot = null;
            GuildLoad state = ClassifyGuild(client);
            if (state == GuildLoad.Ready || state == GuildLoad.ReadyStale)
            {
                snapshot = client.GuildManagement;
                if (state == GuildLoad.ReadyStale) vm.Banner = GuildStaleNote;
                return vm;
            }
            vm.Banner = state == GuildLoad.NoGuild ? "Join a guild to see its Hall." : GuildLoadMessage(state);
            return vm;
        }

        /// <summary>Real member roster only - display name, position (if any), online status. No permission
        /// text: that lives on Cc10GuildPositionDto, its own section below - never invented here.</summary>
        public static Cc10SectionVm BuildGuildMembers(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Members", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildMemberDto m in s.members)
                vm.Rows.Add(new Cc10Row
                {
                    Title = m.displayName, EntityKey = "member:" + m.memberId,
                    Detail = (string.IsNullOrEmpty(m.positionId) ? "Member" : m.positionId) + (m.online ? " - online" : " - offline"),
                });
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No members reported.";
            return vm;
        }

        /// <summary>Office holder/vacant, from the real Cc10GuildOfficeDto[] only - no term/benefit/
        /// appointing-authority text, since the real DTO carries none of that.</summary>
        public static Cc10SectionVm BuildGuildOffices(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Offices", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildOfficeDto o in s.offices)
                vm.Rows.Add(new Cc10Row
                {
                    Title = o.officeId, EntityKey = "office:" + o.officeId,
                    Detail = string.IsNullOrEmpty(o.holderMemberId) ? "Vacant" : "Held by " + o.holderMemberId,
                });
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No offices reported.";
            return vm;
        }

        /// <summary>Real position name + permission list, verbatim from Cc10GuildPositionDto.</summary>
        public static Cc10SectionVm BuildGuildPositions(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Positions", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildPositionDto p in s.positions)
                vm.Rows.Add(new Cc10Row { Title = p.name, EntityKey = "position:" + p.positionId, Detail = string.Join(", ", p.permissions ?? System.Array.Empty<string>()) });
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No positions reported.";
            return vm;
        }

        /// <summary>Item name/availability only, from the real Cc10GuildStoreItemDto[] - no price or
        /// purchase limit, since the real DTO carries neither - never invented here.</summary>
        public static Cc10SectionVm BuildGuildStore(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Store", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildStoreItemDto i in s.store)
                vm.Rows.Add(new Cc10Row { Title = i.name, EntityKey = "store:" + i.itemId, Detail = i.available ? "Available" : "Locked" });
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No store items reported.";
            return vm;
        }

        /// <summary>Node/status/progress from the real Cc10GuildResearchStateDto[] - the server's own
        /// Cc10ResearchStatus vocabulary verbatim. CC11-MS-RESEARCH-004: readyUtcMs exists on this
        /// DTO but was never read here - added the same active-countdown format AddResearch already
        /// uses for the interactive Individual/Guild Research sections, for a not-yet-ready node.
        /// (CompleteResearch/CancelResearch actions themselves stay on the interactive
        /// IndividualResearch/GuildResearch sections - this Guild Hall Management row is a read-only
        /// summary, not a duplicate of that action surface.)</summary>
        public static Cc10SectionVm BuildGuildResearch(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Research", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildResearchStateDto r in s.research)
            {
                string detail;
                if (r.status == Cc10ResearchStatus.Completed) detail = "Completed";
                else
                {
                    long left = client.Clock.RemainingMs(r.readyUtcMs);
                    detail = r.status + " " + r.progress + "/" + r.required
                        + (left > 0 ? " - " + Cc10ServerClock.FormatRemaining(left) : " - ready to complete");
                }
                vm.Rows.Add(new Cc10Row { Title = r.nodeId, EntityKey = "research:" + r.nodeId, Detail = detail });
            }
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No guild research reported.";
            return vm;
        }

        /// <summary>Real announcement body + author, verbatim from Cc10GuildAnnouncementDto.</summary>
        public static Cc10SectionVm BuildGuildAnnouncements(Cc10FrontierClient client)
        {
            Cc10SectionVm vm = GuildHallSectionShell(client, "Guild Announcements", out Cc10GuildManagementSnapshotDto s);
            if (s == null) return vm;
            foreach (Cc10GuildAnnouncementDto a in s.announcements)
                vm.Rows.Add(new Cc10Row { Title = "By " + a.authorMemberId, EntityKey = "announcement:" + a.announcementId, Detail = a.body });
            if (vm.Rows.Count == 0 && string.IsNullOrEmpty(vm.Banner)) vm.Banner = "No announcements reported.";
            return vm;
        }

        /// <summary>Search/Discover, Settings and the Rankings entry have no BE/WH endpoint at all - an
        /// honest "not available" state, never placeholder search results, settings fields or a ranking
        /// placement.</summary>
        public static Cc10SectionVm BuildGuildHallBlockedSection(string section)
        {
            return new Cc10SectionVm
            {
                SystemId = Cc10SystemId.GuildHallManagement,
                Title = "Guild " + Cc10GuildHallSection.TabLabel(section),
                ReadOnly = true,
                Banner = "Opens later.",
            };
        }

        public static Cc10SectionVm BuildGuildHallSection(Cc10FrontierClient client, string section)
        {
            if (System.Array.IndexOf(Cc10GuildHallSection.Blocked, section) >= 0)
                return BuildGuildHallBlockedSection(section);
            switch (section)
            {
                case var s when s == Cc10GuildHallSection.Offices: return BuildGuildOffices(client);
                case var s when s == Cc10GuildHallSection.Positions: return BuildGuildPositions(client);
                case var s when s == Cc10GuildHallSection.Store: return BuildGuildStore(client);
                case var s when s == Cc10GuildHallSection.Research: return BuildGuildResearch(client);
                case var s when s == Cc10GuildHallSection.Announcements: return BuildGuildAnnouncements(client);
                default: return BuildGuildMembers(client);
            }
        }
    }
}
