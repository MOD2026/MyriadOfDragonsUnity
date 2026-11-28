namespace MyriadOfDragons.CloudCode.RealmService;

public static class StartupConfiguration
{
    public static IReadOnlyList<string> RequiredProductionVariables { get; } = new[]
    {
        "REALM_SERVICE_KEY",
        "REALM_PG_CONN",
        "REALM_SERVICE_URL",
        "REALM_PLAY_SERVICE_ACCOUNT_JSON",
        "REALM_PLAY_PACKAGE"
    };

    public static IReadOnlyList<string> MissingProductionVariables(IConfiguration configuration, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        return RequiredProductionVariables
            .Where(name => string.IsNullOrWhiteSpace(configuration[name]) && string.IsNullOrWhiteSpace(environment(name)))
            .ToArray();
    }

    public static void ValidateProduction(IConfiguration configuration, Func<string, string?>? environment = null)
    {
        var missing = MissingProductionVariables(configuration, environment);
        if (missing.Count != 0)
        {
            throw new InvalidOperationException($"Missing required production configuration: {string.Join(", ", missing)}");
        }
    }
}
