using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class MigrationRunnerTests
{
    [Test]
    public async Task EmptyDatabaseScriptCreatesSchema()
    {
        var path = await WriteScriptAsync("CREATE TABLE IF NOT EXISTS migration_probe(id integer PRIMARY KEY);");
        await new MigrationRunner(TestDatabase.Connection, path).ApplyAsync();
        Assert.That(await ScalarAsync("SELECT to_regclass('migration_probe')::text"), Is.EqualTo("migration_probe"));
        File.Delete(path);
    }

    [Test]
    public async Task AlreadyMigratedScriptIsIdempotent()
    {
        var path = await WriteScriptAsync("CREATE TABLE IF NOT EXISTS migration_probe(id integer PRIMARY KEY);");
        var runner = new MigrationRunner(TestDatabase.Connection, path);
        await runner.ApplyAsync();
        await runner.ApplyAsync();
        Assert.That(await ScalarAsync("SELECT count(*) FROM pg_class WHERE relname='migration_probe'"), Is.EqualTo(1L));
        File.Delete(path);
    }

    [Test]
    public async Task ConcurrentMigrationInstancesSerializeOnAdvisoryLock()
    {
        var path = await WriteScriptAsync("CREATE TABLE IF NOT EXISTS migration_probe(id integer PRIMARY KEY);");
        var runner = new MigrationRunner(TestDatabase.Connection, path);
        await Task.WhenAll(runner.ApplyAsync(), runner.ApplyAsync());
        Assert.That(await ScalarAsync("SELECT count(*) FROM pg_class WHERE relname='migration_probe'"), Is.EqualTo(1L));
        File.Delete(path);
    }

    [Test]
    public void FailedMigrationDoesNotClaimSuccess()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "CREATE TABLE migration_probe_broken(id integer); SELECT * FROM missing_migration_table;");
        Assert.ThrowsAsync<PostgresException>(async () => await new MigrationRunner(TestDatabase.Connection, path).ApplyAsync());
        File.Delete(path);
    }

    private static async Task<string> WriteScriptAsync(string text)
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, text);
        return path;
    }

    private static async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(TestDatabase.Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
