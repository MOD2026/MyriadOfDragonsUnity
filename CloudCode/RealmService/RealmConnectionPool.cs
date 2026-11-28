using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class RealmConnectionPool
{
    public const int DefaultMaxPoolSize = 40;

    /// <summary>
    /// Npgsql's default Maximum Pool Size is 100, which equals PostgreSQL's default max_connections: one busy instance can
    /// exhaust the server, and with several Cloud Run instances the sum is far above any Cloud SQL tier. Applies a bounded
    /// default (REALM_PG_MAX_POOL, else 40) unless the connection string already sets a pool size.
    /// </summary>
    public static string WithDefaults(string connection)
    {
        try
        {
            // NpgsqlConnectionStringBuilder.ContainsKey is true for every known keyword, so detect an explicit setting on the raw string.
            var raw = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connection };
            if (raw.ContainsKey("Maximum Pool Size") || raw.ContainsKey("MaxPoolSize")) return connection;
            var builder = new NpgsqlConnectionStringBuilder(connection);
            builder.MaxPoolSize = int.TryParse(Environment.GetEnvironmentVariable("REALM_PG_MAX_POOL"), out var configured) && configured > 0 ? configured : DefaultMaxPoolSize;
            return builder.ConnectionString;
        }
        catch (Exception)
        {
            return connection;
        }
    }
}
