using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-213: the capture harness's Guild data (15 members across R5..R1, five offices with three held, a store of eight, a ranking of twelve): the same shape the demo gateway serves under
    /// MOD_DEMO_DATA, available in EditMode. Everything else is answered by the Wh62 gateway.</summary>
    internal sealed class MockProofGuildGateway : ICc10FrontierGateway
    {
        private readonly Wh62GuildKitsLayoutTests.Wh62Gateway _inner = new Wh62GuildKitsLayoutTests.Wh62Gateway();
        private static readonly string[] Names = { "Aldric", "Brienne", "Cassian", "Dara", "Edmund", "Freya", "Gareth", "Helena", "Ivor", "Jora", "Kael", "Lira", "Marek", "Nyra", "Orin" };
        private static readonly int[] Ranks = { 5, 4, 4, 4, 3, 3, 3, 2, 2, 2, 2, 1, 1, 1, 1 };

        public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
        {
            if (endpoint == Cc10Endpoints.GetGuildHallManagement) return Task.FromResult((T)(object)new Cc10GuildManagementResult { success = true, guild = Snapshot() });
            if (endpoint == Cc10Endpoints.GetRankingView) return Task.FromResult((T)(object)new Cc10RankingResult { success = true, view = Ranking() });
            if (endpoint == Cc10Endpoints.GetResearchCatalog) return Task.FromResult((T)(object)Catalog());
            return _inner.CallAsync<T>(endpoint, request, ct);
        }

        private static Cc10ResearchCatalogResult Catalog()
        {
            string[] ids = { "GUILD_TERRITORY_01", "GUILD_RESEARCH_01", "GUILD_CHRONICLE_01", "GUILD_FORGE_01", "GUILD_BANNER_01", "GUILD_VAULT_01", "GUILD_SCOUT_01", "GUILD_WARD_01", "GUILD_LEGACY_01" };
            var nodes = new Cc10ResearchNodeDefinitionDto[ids.Length];
            for (int i = 0; i < ids.Length; i++)
                nodes[i] = new Cc10ResearchNodeDefinitionDto { nodeId = ids[i], scope = Cc10ResearchScope.Guild, prerequisites = i == 0 ? System.Array.Empty<string>() : new[] { ids[(i - 1) / 2] }, goldCost = 500 + i * 200, materialsCost = 300 + i * 100, durationMs = 3_600_000L * (i + 1) };
            return new Cc10ResearchCatalogResult { success = true, serverUtcMs = 1_000_000, nodes = nodes };
        }

        private static Cc10GuildManagementSnapshotDto Snapshot()
        {
            var members = new Cc10GuildMemberDto[15];
            for (int i = 0; i < members.Length; i++)
                members[i] = new Cc10GuildMemberDto { memberId = "m" + (i + 1), displayName = Names[i], positionId = i == 0 ? "Leader" : "Member", rankLevel = Ranks[i], online = i % 3 != 2, joinedUtcMs = 1_700_000_000_000 + i * 86_400_000L };
            string[] office = { "Master Builder", "Royal Scholar", "Quartermaster", "First Envoy", "Guild Champion" };
            var offices = new Cc10GuildOfficeDto[5];
            var positions = new Cc10GuildPositionDto[5];
            for (int i = 0; i < 5; i++)
            {
                offices[i] = new Cc10GuildOfficeDto { officeId = "o" + (i + 1), positionId = "p" + (i + 1), holderMemberId = i < 3 ? "m" + (i + 2) : string.Empty };
                positions[i] = new Cc10GuildPositionDto { positionId = "p" + (i + 1), name = office[i] };
            }
            var store = new Cc10GuildStoreItemDto[8];
            string[] items = { "Stellar Elixir", "Dragon Banner", "War Drum", "Rune Satchel", "Iron Crest", "Guild Tome", "Silver Chalice", "Siege Kit" };
            for (int i = 0; i < store.Length; i++) store[i] = new Cc10GuildStoreItemDto { itemId = "i" + (i + 1), name = items[i], available = i % 3 != 2 };
            return new Cc10GuildManagementSnapshotDto { members = members, offices = offices, positions = positions, store = store, memberCap = 30, r4Slots = 3, r4Used = 3 };
        }

        private static Cc10RankingViewDto Ranking()
        {
            var e = new Cc10RankingEntryDto[12];
            for (int i = 0; i < e.Length; i++) e[i] = new Cc10RankingEntryDto { rank = i + 1, subjectPseudonym = Names[i], points = 9000 - i * 650 };
            return new Cc10RankingViewDto { seasonId = "S1", state = Cc10SeasonState.Published, entries = e };
        }
    }
}
