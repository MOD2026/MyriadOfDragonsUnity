using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class GuildReadAuthority
{
    private readonly string connectionString;

    public GuildReadAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<object> GetMineAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        const string membershipSql = "SELECT g.guild_id,g.name_key,g.emblem_key,g.enclave_region_id,g.leader_account_id,g.state_version,m.rank,m.joined_utc,COALESCE(c.balance,0),COALESCE(r.balance,0) FROM guild_member m JOIN guild g ON g.guild_id=m.guild_id LEFT JOIN guild_contribution c ON c.guild_id=m.guild_id AND c.account_id=m.account_id LEFT JOIN guild_research_bank r ON r.guild_id=m.guild_id WHERE m.account_id=$1 ORDER BY g.guild_id LIMIT 1";
        await using var membership = new NpgsqlCommand(membershipSql, db);
        membership.Parameters.AddWithValue(accountId);
        await using var reader = await membership.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new { code = "Success", guild = (object?)null, members = Array.Empty<object>(), offices = Array.Empty<object>(), storeLimits = EconomyConfigProvider.Current.GuildStore, serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        }

        var guildId = reader.GetString(0);
        var guild = new
        {
            guildId,
            nameKey = reader.GetString(1),
            emblemKey = reader.GetString(2),
            enclaveRegionId = reader.IsDBNull(3) ? null : reader.GetString(3),
            leaderAccountId = reader.IsDBNull(4) ? null : reader.GetString(4),
            stateVersion = reader.GetInt64(5),
            myRank = reader.GetString(6),
            joinedUtcMs = new DateTimeOffset(reader.GetDateTime(7)).ToUnixTimeMilliseconds(),
            contribution = reader.GetInt64(8),
            researchBankBalance = reader.GetInt64(9)
        };
        await reader.CloseAsync();

        var members = new List<object>();
        await using var memberQuery = new NpgsqlCommand("SELECT account_id,rank,joined_utc,state_version FROM guild_member WHERE guild_id=$1 ORDER BY joined_utc,account_id", db);
        memberQuery.Parameters.AddWithValue(guildId);
        await using var memberReader = await memberQuery.ExecuteReaderAsync(cancellationToken);
        while (await memberReader.ReadAsync(cancellationToken))
        {
            members.Add(new { accountId = memberReader.GetString(0), rank = memberReader.GetString(1), joinedUtcMs = new DateTimeOffset(memberReader.GetDateTime(2)).ToUnixTimeMilliseconds(), stateVersion = memberReader.GetInt64(3) });
        }

        return new { code = "Success", guild, members, offices = Array.Empty<object>(), storeLimits = EconomyConfigProvider.Current.GuildStore, serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }

    public async Task<object> ListAsync(int page, int pageSize, string? query, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        query = query?.Trim() ?? string.Empty;
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        const string countSql = "SELECT count(*) FROM guild WHERE name_key ILIKE $1";
        await using var count = new NpgsqlCommand(countSql, db);
        count.Parameters.AddWithValue($"%{query}%");
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(cancellationToken));
        var rows = new List<object>();
        await using var command = new NpgsqlCommand("SELECT g.guild_id,g.name_key,g.emblem_key,g.leader_account_id,g.state_version,(SELECT count(*) FROM guild_member m WHERE m.guild_id=g.guild_id) FROM guild g WHERE g.name_key ILIKE $1 ORDER BY g.name_key,g.guild_id OFFSET $2 LIMIT $3", db);
        command.Parameters.AddWithValue($"%{query}%");
        command.Parameters.AddWithValue((page - 1) * pageSize);
        command.Parameters.AddWithValue(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new { guildId = reader.GetString(0), nameKey = reader.GetString(1), emblemKey = reader.GetString(2), leaderAccountId = reader.IsDBNull(3) ? null : reader.GetString(3), stateVersion = reader.GetInt64(4), memberCount = reader.GetInt32(5) });
        }

        return new { code = "Success", page, pageSize, query, total, guilds = rows, serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }
}
