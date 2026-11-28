using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame.DemoData;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Static, clearly labelled demo snapshot behind ICc10FrontierGateway (compiled only under MOD_DEMO_DATA, owner-review
    /// builds). Uses only the existing Cc10 contract types, in-world names ("Knights of Avalor", Thorne, Aldric, Brienne) and small placeholder
    /// numbers. In memory only: no persistence, no network, no real account ids, no receipts. Reads are served; every other
    /// endpoint (any command) answers success=false with <see cref="ReadOnlyCode"/>, so no preview screen can mutate or "earn" anything.
    /// Guild half: identity, guild state, Guild Hall management. See DemoCc10FrontierGateway.Frontier.cs for the map half.</summary>
    public sealed partial class DemoCc10FrontierGateway : ICc10FrontierGateway, ICc10ModuleGateway, IDemoDataSource
    {
        public const string ReadOnlyCode = "DEMO_READ_ONLY";
        public const string DemoGuildId = "Knights of Avalor";
        private const long Now = DemoDataTag.BaseUtcMs + 3600000L;

        public async Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : Cc10ResultBase
        {
            Cc10ResultBase result = Serve(endpoint, request);
            if (result == null || !(result is T))
            {
                T denied = Activator.CreateInstance<T>();
                denied.success = false;
                denied.errorCode = ReadOnlyCode;
                denied.serverUtcMs = LiveNow;
                return denied;
            }
            result.success = !(result is Cc10CommandResult cr && !string.IsNullOrEmpty(cr.errorCode));      // CR-222: a command may answer a real rejection
            result.serverUtcMs = LiveNow;
            result.utcDayKey = "Day One";
            result.authorityGeneration = 1;
            result.stateVersion = _version;
            return (T)result;
        }

        private Cc10ResultBase Serve(string endpoint, Dictionary<string, object> request)
        {
            switch (endpoint)
            {
                case Cc10Endpoints.GetServerUtc: return new Cc10ServerUtcResult();
                case Cc10Endpoints.GetCallerGuildIdentity:
                    return new Cc10GuildIdentityResult
                    {
                        hasGuild = true, guildId = DemoGuildId, membershipEpoch = 1, membershipExpiresUtcMs = Now + 86400000L,
                    };
                case Cc10Endpoints.GetGuildState:
                    return new Cc10GuildSnapshot
                    {
                        territories = new[]
                        {
                            new Cc10TerritoryDto
                            {
                                territoryId = "Ember Territory 1", windowId = "Weekly Siege Window", windowStartUtcMs = DemoDataTag.BaseUtcMs,
                                windowEndUtcMs = DemoDataTag.BaseUtcMs + 604800000L, ownerGuildPseudonym = "Knights of Avalor",
                                contributedMembers = new[] { "Thorne", "Aldric" },
                            },
                        },
                        membershipEpoch = 1, memberCount = 6,
                    };
                case Cc10Endpoints.GetGuildHallManagement:
                    return new Cc10GuildManagementResult { guild = GuildManagement() };
                case Cc10Endpoints.GetRankingSeasonSource:
                    return new Cc10RankingSeasonSourceResult
                    {
                        season = new Cc10RankingSeasonSourceDto
                        {
                            source = "preview", seasonId = "Season of Embers", state = Cc10SeasonState.Accepting,
                            createdUtcMs = DemoDataTag.BaseUtcMs, serverUtcMs = Now,
                        },
                    };
                case Cc10Endpoints.GetRankingView:
                    return new Cc10RankingResult { view = Ranking(request) };
                default:
                    return ServeFrontier(endpoint, request);
            }
        }

        private static Cc10GuildManagementSnapshotDto GuildManagement()
        {
            string[] names =
            {
                "DemoAster", "DemoBirch", "DemoCinder", "DemoDawn", "DemoEmber", "DemoFable", "DemoGrove", "DemoHarbor", "DemoIris", "DemoJuniper",
                "DemoKite", "DemoLumen", "DemoMoss", "DemoNova", "DemoOak", "DemoPine", "DemoQuill", "DemoReed", "DemoSol",
                "DemoThorn", "DemoUmber", "DemoVale", "DemoWillow", "DemoXylo", "DemoYarrow", "DemoZephyr", "DemoAsh", "DemoBramble", "DemoClover", "DemoDrift"
            };
            int[] ranks = { 5, 4, 4, 4, 3, 3, 3, 3, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
            bool[] online = { true, true, false, true, false, true, true, false, true, false, true, false, true, true, false, true, false, true, false, true, false, true, false, true, false, true, false, true, false, true };
            var members = new Cc10GuildMemberDto[names.Length];
            for (int i = 0; i < members.Length; i++)
                members[i] = new Cc10GuildMemberDto
                {
                    memberId = "Member " + (i + 1), displayName = names[i],
                    positionId = i == 0 ? "Guild Leader" : "Guild Member",
                    rankLevel = ranks[i], joinedUtcMs = DemoDataTag.BaseUtcMs + i * 86400000L, online = online[i],
                };
            return new Cc10GuildManagementSnapshotDto
            {
                members = members,
                memberCap = 30, r4Slots = 3, r4Used = 3, // demo figures (the real numbers are an open owner decision)
                store = new[]
                {
                    new Cc10GuildStoreItemDto { itemId = "Gold Bundle", name = "Gold Bundle", available = true },
                    new Cc10GuildStoreItemDto { itemId = "Materials Bundle", name = "Materials Bundle", available = false },
                    new Cc10GuildStoreItemDto { itemId = "Relocation Writ", name = "Relocation Writ", available = true },
                    new Cc10GuildStoreItemDto { itemId = "Guild Badge", name = "Guild Badge", available = true },
                    new Cc10GuildStoreItemDto { itemId = "Guild Banner", name = "Guild Banner", available = false },
                    new Cc10GuildStoreItemDto { itemId = "Spell Book", name = "Spell Book", available = true },
                },
                // Seven demo offices (one per ring of the Offices wheel); the seventh has no holder so the wheel shows a vacant seat.
                offices = DemoOffices(),
                positions = DemoPositions(),
                research = new[]
                {
                    new Cc10GuildResearchStateDto { nodeId = "Banner Lore", status = Cc10ResearchStatus.InProgress, progress = 2, required = 5, readyUtcMs = Now + 3600000L },
                },
                announcements = new[]
                {
                    new Cc10GuildAnnouncementDto
                    {
                        announcementId = "Announcement 1", authorMemberId = "Guild Member 1",
                        body = "The Knights of Avalor hold the pass this week. Report to Thorne for orders.", publishedUtcMs = DemoDataTag.BaseUtcMs,
                    },
                },
            };
        }

        // The five appointed offices (D68); the fifth has no holder so the screen shows an empty seat.
        private static readonly string[] DemoOfficeNames =
        {
            "Master Builder", "Royal Scholar", "Quartermaster", "First Envoy", "Guild Champion",
        };

        private static Cc10GuildOfficeDto[] DemoOffices()
        {
            var offices = new Cc10GuildOfficeDto[DemoOfficeNames.Length];
            for (int i = 0; i < offices.Length; i++)
                offices[i] = new Cc10GuildOfficeDto
                {
                    officeId = "Office " + (i + 1), positionId = "Post " + (i + 1),
                    holderMemberId = i < 3 ? "Member " + (i + 2) : string.Empty,
                };
            return offices;
        }

        private static Cc10GuildPositionDto[] DemoPositions()
        {
            var positions = new Cc10GuildPositionDto[DemoOfficeNames.Length + 2];
            for (int i = 0; i < DemoOfficeNames.Length; i++)
                positions[i] = new Cc10GuildPositionDto { positionId = "Post " + (i + 1), name = DemoOfficeNames[i], permissions = new[] { "view" } };
            positions[DemoOfficeNames.Length] = new Cc10GuildPositionDto { positionId = "Guild Leader", name = "Guild Leader", permissions = new[] { "view" } };
            positions[DemoOfficeNames.Length + 1] = new Cc10GuildPositionDto { positionId = "Guild Member", name = "Guild Member", permissions = System.Array.Empty<string>() };
            return positions;
        }

        public static Cc10RankingViewDto DemoRanking(string scope) => Ranking(new Dictionary<string, object> { ["scope"] = scope });

        public static Cc10RankingSeasonSourceDto DemoSeason() => new Cc10RankingSeasonSourceDto
        {
            source = "preview", seasonId = "Season of Embers", state = Cc10SeasonState.Accepting,
            createdUtcMs = DemoDataTag.BaseUtcMs, serverUtcMs = Now,
        };
        private static Cc10RankingViewDto Ranking(Dictionary<string, object> request)
        {
            string scope = request != null && request.TryGetValue("scope", out object s) ? s as string : Cc10RankingScope.Individual;
            bool guild = scope == Cc10RankingScope.Guild;
            var entries = new Cc10RankingEntryDto[10];
            for (int i = 0; i < entries.Length; i++)
                entries[i] = new Cc10RankingEntryDto
                {
                    rank = i + 1, subjectPseudonym = guild ? MyriadOfDragons.Metagame.DemoData.DemoNames.Guild(i + 1) : MyriadOfDragons.Metagame.DemoData.DemoNames.Rider(i + 1), points = 100 - i * 8,
                };
            return new Cc10RankingViewDto
            {
                seasonId = "Season of Embers", state = Cc10SeasonState.Accepting, scope = scope ?? string.Empty,
                entries = entries, you = entries[2],
            };
        }
    }
}
