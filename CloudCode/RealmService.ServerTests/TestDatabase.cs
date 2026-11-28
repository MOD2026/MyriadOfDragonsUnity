using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

internal static class TestDatabase
{
    private static readonly object Gate = new();
    private static string? _connection;
    private static string? _databaseName;

    public static string Connection
    {
        get
        {
            lock (Gate)
            {
                if (_connection is not null) return _connection;
                var source = File.ReadAllText(@"C:\Users\zihan\.codex\realm_pg_conn.txt").Trim();
                var configured = Environment.GetEnvironmentVariable("REALM_TEST_DB");
                if (!string.IsNullOrWhiteSpace(configured) && !string.Equals(configured, "realm_be", StringComparison.OrdinalIgnoreCase))
                {
                    _connection = configured;
                    return _connection;
                }

                using var admin = new NpgsqlConnection(ReplaceDatabase(source, "postgres"));
                admin.Open();
                DropExpiredRunDatabases(admin);
                _databaseName = "realm_be_" + Guid.NewGuid().ToString("N")[..8];
                using var create = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\" TEMPLATE \"realm_be\"", admin);
                create.ExecuteNonQuery();
                using var comment = new NpgsqlCommand($"COMMENT ON DATABASE \"{_databaseName}\" IS 'realm-test-created:{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}'", admin);
                comment.ExecuteNonQuery();
                _connection = ReplaceDatabase(source, _databaseName);
                return _connection;
            }
        }
    }

    public static void Cleanup()
    {
        lock (Gate)
        {
            if (_databaseName is null) return;
            var source = File.ReadAllText(@"C:\Users\zihan\.codex\realm_pg_conn.txt").Trim();
            using var admin = new NpgsqlConnection(ReplaceDatabase(source, "postgres"));
            admin.Open();
            using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", admin);
            drop.ExecuteNonQuery();
            _databaseName = null;
            _connection = null;
        }
    }

    private static void DropExpiredRunDatabases(NpgsqlConnection admin)
    {
        var names = new List<string>();
        using (var query = new NpgsqlCommand("SELECT datname FROM pg_database WHERE datname LIKE 'realm_be_%' AND obj_description(oid, 'pg_database') LIKE 'realm-test-created:%'", admin))
        using (var reader = query.ExecuteReader())
        {
            while (reader.Read()) names.Add(reader.GetString(0));
        }

        foreach (var name in names)
        {
            using var age = new NpgsqlCommand("SELECT EXTRACT(EPOCH FROM (now() - to_timestamp(substring(obj_description(oid, 'pg_database') from 'realm-test-created:([0-9]+)')::double precision))) FROM pg_database WHERE datname=$1", admin);
            age.Parameters.AddWithValue(name);
            if (Convert.ToDouble(age.ExecuteScalar()) > 3600)
            {
                using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", admin);
                drop.ExecuteNonQuery();
            }
        }
    }

    private static string ReplaceDatabase(string connection, string database)
    {
        return System.Text.RegularExpressions.Regex.Replace(connection, "Database=[^;]+", "Database=" + database, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}
