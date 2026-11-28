using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class MigrationRunner
{
    private readonly string connectionString;
    private readonly string schemaPath;

    public MigrationRunner(string connectionString, string schemaPath)
    {
        this.connectionString = connectionString;
        this.schemaPath = schemaPath;
    }

    public async Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        var script = await File.ReadAllTextAsync(schemaPath, cancellationToken);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var lockCommand = new NpgsqlCommand("SELECT pg_advisory_xact_lock(918273645)", connection, transaction))
        {
            await lockCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var command = new NpgsqlCommand(script, connection, transaction))
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
