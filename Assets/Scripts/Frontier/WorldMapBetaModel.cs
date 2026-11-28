using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>The screen a World Map node opens.</summary>
    public enum WorldMapBetaTarget { None, Empire, Campaign, Cargo, Missions, VeinRelay, EmpireDefense, MemoryExpedition, Guild }

    /// <summary>Locked: a requirement is open. Available: playable now. Battle: the campaign chapter the player is on. Cleared: done / owned.</summary>
    public enum WorldMapBetaState { Locked, Available, Battle, Cleared }

    public sealed class WorldMapBetaRequirement
    {
        public string Text;
        public bool Met;
    }

    /// <summary>A reward well: the kind of reward the screen pays out (no amounts: the amounts live on the target screen).</summary>
    public sealed class WorldMapBetaReward
    {
        public string Kind;
        public string Label;
    }

    public sealed class WorldMapBetaNode
    {
        public string Key;
        public string Title;
        public string Subtitle;
        public string Region;
        public int Level;
        public float X, Y;      // world px of the 1920x1080 realm
        public WorldMapBetaState State;
        public WorldMapBetaTarget Target;
        public int Chapter;
        public string Description;
        public List<WorldMapBetaRequirement> Requirements = new List<WorldMapBetaRequirement>();
        public List<WorldMapBetaReward> Rewards = new List<WorldMapBetaReward>();
        public string[] Neighbors = new string[0];

        public bool Owned => State == WorldMapBetaState.Cleared;
        public bool Locked => State == WorldMapBetaState.Locked;
    }

    /// <summary>What the player has reached, read from the real save and the release flags (a plain value so a test can build any player).</summary>
    public sealed class WorldMapBetaProgress
    {
        public bool UnlockAll;
        public int GateLevel = 1;
        public int MaxChapter = 3;
        public HashSet<string> UnlockedStages = new HashSet<string>();
        public bool TavernOpen;
        public bool GuildOn, EmpireDefenseOn, MemoryOn, VeinRelayOn;
        public int MemoryHighestRound;

        public static WorldMapBetaProgress FromProfile(PlayerProfile p)
        {
            var r = new WorldMapBetaProgress
            {
                UnlockAll = MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled,
                MaxChapter = MyriadOfDragons.Metagame.ReleaseFlags.MaxCampaignChapter,
                GuildOn = MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Guild) || MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled,
                EmpireDefenseOn = MyriadOfDragons.Metagame.ReleaseFlags.EmpireDefenseVisible,
                MemoryOn = MyriadOfDragons.Metagame.ReleaseFlags.MemoryExpeditionVisible,
                VeinRelayOn = MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible,
                TavernOpen = !MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Tavern),
            };
            if (p != null)
            {
                r.GateLevel = Math.Max(1, p.gateLevel);
                r.MemoryHighestRound = p.memoryExpeditionHighestRoundCleared;
                if (p.unlockedStageIds != null) foreach (string s in p.unlockedStageIds) r.UnlockedStages.Add(s);
                if (p.claimedStageRewardIds != null) foreach (string s in p.claimedStageRewardIds) r.UnlockedStages.Add(s);
            }
            return r;
        }
    }

    /// <summary>The closed-beta World Map: nodes derived from what the player has really reached (campaign chapters, Cargo and Missions, Vein Relay, Empire Defense, Memory Expedition, Guild). Pure: no Unity API and no network.
    /// Positions are the UX74 painting's own spots (node_positions_ux74.json, fractions of 1920x1080).</summary>
    public static class WorldMapBetaModel
    {
        private sealed class Spot { public string Region; public float Fx, Fy; public Spot(string r, float x, float y) { Region = r; Fx = x; Fy = y; } }

        // UX74 spots, in the order chapters take them
        private static readonly Spot Castle = new Spot("Stormcoast", 0.139f, 0.303f);
        private static readonly Spot[] ChapterSpots =
        {
            new Spot("Emberwood", 0.274f, 0.368f), new Spot("Emberwood", 0.355f, 0.305f), new Spot("Stonefields", 0.578f, 0.352f),
            new Spot("Frostpeak Range", 0.515f, 0.183f), new Spot("Frostpeak Range", 0.610f, 0.180f), new Spot("Stonefields", 0.548f, 0.527f),
        };
        private static readonly Spot CargoSpot = new Spot("Stonefields", 0.506f, 0.456f);
        private static readonly Spot MissionsSpot = new Spot("Stonefields", 0.668f, 0.408f);
        private static readonly Spot VeinSpot = new Spot("Ashen Wastes", 0.634f, 0.627f);
        private static readonly Spot DefenseSpot = new Spot("Sunscar Desert", 0.235f, 0.660f);
        private static readonly Spot MemorySpot = new Spot("Sunscar Desert", 0.385f, 0.708f);
        private static readonly Spot GuildSpot = new Spot("Verdant Reach", 0.610f, 0.764f);

        public const string KeyCastle = "castle", KeyCargo = "cargo", KeyMissions = "missions", KeyVein = "vein", KeyDefense = "defense", KeyMemory = "memory", KeyGuild = "guild";
        public static string ChapterKey(int chapter) => "chapter" + chapter;

        /// <summary>The short chapter names (the Campaign map banner uses the same ones).</summary>
        public static string ChapterName(int chapter)
        {
            switch (chapter)
            {
                case 1: return StringTable.T("worldmapbeta.chapter1", "The Orc Invasion");
                case 2: return StringTable.T("worldmapbeta.chapter2", "Ashes of Boiotia");
                case 3: return StringTable.T("worldmapbeta.chapter3", "The Deep Ash");
                default: return StringTable.F("worldmapbeta.chapter_n", "Chapter {0}", chapter);
            }
        }

        private static WorldMapBetaNode Make(string key, string title, Spot s, int level, WorldMapBetaTarget target, string description)
        {
            return new WorldMapBetaNode { Key = key, Title = title, Region = s.Region, Level = level, X = s.Fx * 1920f, Y = s.Fy * 1080f, Target = target, Description = description };
        }

        private static void Req(WorldMapBetaNode n, string text, bool met) => n.Requirements.Add(new WorldMapBetaRequirement { Text = text, Met = met });
        private static void Reward(WorldMapBetaNode n, string kind, string label) => n.Rewards.Add(new WorldMapBetaReward { Kind = kind, Label = label });

        /// <summary>The first gate level that lets a chapter be played (the campaign's own table).</summary>
        public static int GateLevelFor(int chapter) => chapter <= 1 ? 1 : PlayerEmpireData.MinimumGateLevelForChapter(chapter);

        public static bool ChapterReached(WorldMapBetaProgress p, int chapter) => p.UnlockAll || chapter <= 1 || p.UnlockedStages.Contains(chapter + "-1");
        public static bool ChapterCleared(WorldMapBetaProgress p, int chapter) => p.UnlockedStages.Contains((chapter + 1) + "-1");

        public static List<WorldMapBetaNode> Build(WorldMapBetaProgress p)
        {
            var nodes = new List<WorldMapBetaNode>();

            var castle = Make(KeyCastle, StringTable.T("worldmapbeta.castle", "Your Castle"), Castle, 1, WorldMapBetaTarget.Empire,
                StringTable.T("worldmapbeta.castle_desc", "The seat of your empire. Build, upgrade and plan from here."));
            castle.State = WorldMapBetaState.Cleared;
            Req(castle, StringTable.T("worldmapbeta.req_castle", "Your castle stands."), true);
            Reward(castle, "BUILD", StringTable.T("worldmapbeta.rw_buildings", "Build"));
            Reward(castle, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold"));
            nodes.Add(castle);

            int chapters = Math.Max(1, Math.Min(p.MaxChapter, ChapterSpots.Length));
            WorldMapBetaNode previous = castle;
            bool currentTaken = false;      // only the first chapter not yet cleared is the CURRENT one; later open chapters are plain OPEN
            for (int c = 1; c <= chapters; c++)
            {
                bool reached = ChapterReached(p, c);
                bool gate = p.UnlockAll || c <= 1 || p.GateLevel >= GateLevelFor(c);
                bool cleared = ChapterCleared(p, c) && !p.UnlockAll;
                WorldMapBetaNode n = Make(ChapterKey(c), StringTable.F("worldmapbeta.chapter_title", "Chapter {0}", c), ChapterSpots[c - 1], c, WorldMapBetaTarget.Campaign,
                    StringTable.F("worldmapbeta.chapter_desc", "Campaign chapter {0}. Win its stages to open the next road.", c));
                n.Chapter = c;
                n.Subtitle = ChapterName(c);
                if (c > 1) Req(n, StringTable.F("worldmapbeta.req_prev_chapter", "Clear Chapter {0}", c - 1), reached);
                if (c > 1) Req(n, StringTable.F("worldmapbeta.req_gate", "Gate Lv {0}", GateLevelFor(c)), gate);
                if (c == 1) Req(n, StringTable.T("worldmapbeta.req_stage_11", "Open to every commander"), true);
                bool playable = reached && gate;
                n.State = cleared ? WorldMapBetaState.Cleared : !playable ? WorldMapBetaState.Locked : currentTaken ? WorldMapBetaState.Available : WorldMapBetaState.Battle;
                if (n.State == WorldMapBetaState.Battle) currentTaken = true;
                Reward(n, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold"));
                Reward(n, "MAT", StringTable.T("worldmapbeta.rw_materials", "Mats"));
                Reward(n, "XP", StringTable.T("worldmapbeta.rw_card_xp", "XP"));
                n.Neighbors = new[] { previous.Key };
                nodes.Add(n);
                previous = n;
            }

            {
                string stage13 = StringTable.F("worldmapbeta.req_win_stage", "Win Stage {0}", "1-3");
                var cargo = Make(KeyCargo, StringTable.T("worldmapbeta.cargo", "Cargo Depot"), CargoSpot, 1, WorldMapBetaTarget.Cargo,
                    StringTable.T("worldmapbeta.cargo_desc", "Send convoys down the roads and bring the haul home."));
                Req(cargo, stage13, p.TavernOpen);
                cargo.State = p.TavernOpen ? WorldMapBetaState.Available : WorldMapBetaState.Locked;
                Reward(cargo, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold")); Reward(cargo, "MAT", StringTable.T("worldmapbeta.rw_materials", "Mats"));
                cargo.Neighbors = new[] { KeyCastle };
                nodes.Add(cargo);

                var missions = Make(KeyMissions, StringTable.T("worldmapbeta.missions", "Tavern Post"), MissionsSpot, 1, WorldMapBetaTarget.Missions,
                    StringTable.T("worldmapbeta.missions_desc", "Take on patrols and rescues from the Tavern's mission board."));
                Req(missions, stage13, p.TavernOpen);
                missions.State = p.TavernOpen ? WorldMapBetaState.Available : WorldMapBetaState.Locked;
                Reward(missions, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold")); Reward(missions, "MAT", StringTable.T("worldmapbeta.rw_materials", "Mats")); Reward(missions, "STA", StringTable.T("worldmapbeta.rw_stamina", "Stamina"));
                missions.Neighbors = new[] { KeyCargo };
                nodes.Add(missions);
            }

            if (p.VeinRelayOn)
            {
                var vein = Make(KeyVein, StringTable.T("worldmapbeta.vein", "Vein Relay"), VeinSpot, 1, WorldMapBetaTarget.VeinRelay,
                    StringTable.T("worldmapbeta.vein_desc", "Keep the vein relay lit: a quick relay run for rewards."));
                Req(vein, StringTable.T("worldmapbeta.req_open_road", "The road is open"), true);
                vein.State = WorldMapBetaState.Available;
                Reward(vein, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold")); Reward(vein, "MAT", StringTable.T("worldmapbeta.rw_materials", "Mats"));
                vein.Neighbors = new[] { KeyMissions };
                nodes.Add(vein);
            }

            if (p.EmpireDefenseOn)
            {
                var ed = Make(KeyDefense, StringTable.T("worldmapbeta.defense", "Empire Defense"), DefenseSpot, 1, WorldMapBetaTarget.EmpireDefense,
                    StringTable.T("worldmapbeta.defense_desc", "Hold three lanes against five waves. First clears pay a reward."));
                Req(ed, StringTable.T("worldmapbeta.req_open_road", "The road is open"), true);
                ed.State = WorldMapBetaState.Available;
                Reward(ed, "GOLD", StringTable.T("worldmapbeta.rw_gold", "Gold")); Reward(ed, "GEM", StringTable.T("worldmapbeta.rw_first_clear", "Prize"));
                ed.Neighbors = new[] { KeyCastle };
                nodes.Add(ed);
            }

            if (p.MemoryOn)
            {
                bool reached = p.MemoryHighestRound > 0;
                var mem = Make(KeyMemory, StringTable.T("worldmapbeta.memory", "Memory Expedition"), MemorySpot, 1, WorldMapBetaTarget.MemoryExpedition,
                    StringTable.T("worldmapbeta.memory_desc", "A daily memory puzzle from the Tree of Knowledge."));
                Req(mem, StringTable.T("worldmapbeta.req_open_road", "The road is open"), true);
                mem.State = reached ? WorldMapBetaState.Cleared : WorldMapBetaState.Available;
                Reward(mem, "XP", StringTable.T("worldmapbeta.rw_research", "Study"));
                mem.Neighbors = new[] { KeyDefense };
                nodes.Add(mem);
            }

            if (p.GuildOn)
            {
                var guild = Make(KeyGuild, StringTable.T("worldmapbeta.guild", "Guild Hall"), GuildSpot, 1, WorldMapBetaTarget.Guild,
                    StringTable.T("worldmapbeta.guild_desc", "Your guild: members, donations, research and the store."));
                Req(guild, StringTable.T("worldmapbeta.req_open_road", "The road is open"), true);
                guild.State = WorldMapBetaState.Available;
                Reward(guild, "GOLD", StringTable.T("worldmapbeta.rw_donations", "Gifts")); Reward(guild, "XP", StringTable.T("worldmapbeta.rw_research", "Study"));
                guild.Neighbors = new[] { KeyVein };
                nodes.Add(guild);
            }
            return nodes;
        }

        /// <summary>The node the map selects first: the chapter the player is on, else the first node that can be opened.</summary>
        public static string DefaultSelection(List<WorldMapBetaNode> nodes)
        {
            foreach (WorldMapBetaNode n in nodes) if (n.State == WorldMapBetaState.Battle) return n.Key;
            foreach (WorldMapBetaNode n in nodes) if (n.State == WorldMapBetaState.Available) return n.Key;
            return nodes.Count > 0 ? nodes[0].Key : null;
        }

        public static string StateLabel(WorldMapBetaState s)
        {
            switch (s)
            {
                case WorldMapBetaState.Cleared: return StringTable.T("worldmapbeta.state_cleared", "CLEARED");
                case WorldMapBetaState.Battle: return StringTable.T("worldmapbeta.state_current", "CURRENT");
                case WorldMapBetaState.Available: return StringTable.T("worldmapbeta.state_open", "OPEN");
                default: return StringTable.T("worldmapbeta.state_locked", "LOCKED");
            }
        }

        /// <summary>The same nodes as the shell's own node records (position, ownership, phase gate) so the minimap, the marker pieces and the node list read them as they read a server node.</summary>
        public static Cc10MapNodeDto[] ToDtos(List<WorldMapBetaNode> nodes)
        {
            var dtos = new Cc10MapNodeDto[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                WorldMapBetaNode n = nodes[i];
                dtos[i] = new Cc10MapNodeDto
                {
                    nodeId = n.Key, regionId = n.Region, phase = Cc10MapPhase.HomeOutpost, discovered = true,
                    phaseUnlocked = !n.Locked, available = !n.Locked, owned = n.Owned, expanded = n.Owned,
                    isContestDistrict = n.State == WorldMapBetaState.Battle, neighbors = n.Neighbors,
                    layoutX = (int)n.X, layoutY = (int)n.Y,
                };
            }
            return dtos;
        }
    }
}
