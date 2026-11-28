using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record HotspotEconomyRow(int Tier, long Gold, long Materials, int DurationMinutes, int WeeklyEventMedalLimit);
public sealed record GuildDonationRow(long Gold, long Contribution);
public sealed record GuildStoreRow(string ItemId, long ContributionCost, string Limit);
public sealed record HotspotSpawnRow(int Tier, string Zone, int MinRadius, int MaxRadius, int BaseCount, int ClearanceCells);

public sealed class EconomyConfig
{
    public required HotspotEconomyRow[] HotspotRewards { get; init; }
    public required GuildDonationRow[] GuildDonations { get; init; }
    public required GuildStoreRow[] GuildStore { get; init; }
    public required long[] ResearchTierCosts { get; init; }
    public required HotspotSpawnRow[] HotspotSpawns { get; init; }
}

public static class EconomyConfigProvider
{
    private static readonly Lazy<EconomyConfig> CurrentConfig = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    public static EconomyConfig Current => CurrentConfig.Value;

    private static EconomyConfig Load()
    {
        var configured = Environment.GetEnvironmentVariable("REALM_ECONOMY_CONFIG");
        var path = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "economy.json")
            : configured;
        if (!File.Exists(path))
        {
            throw new InvalidOperationException("ECONOMY_CONFIG_UNAVAILABLE");
        }

        var config = JsonSerializer.Deserialize<EconomyConfig>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return config ?? throw new InvalidOperationException("ECONOMY_CONFIG_INVALID");
    }

    public static HotspotEconomyRow? HotspotForTier(int tier) => Current.HotspotRewards.SingleOrDefault(row => row.Tier == tier);
    public static GuildDonationRow? DonationForGold(long gold) => Current.GuildDonations.SingleOrDefault(row => row.Gold == gold);
    public static HotspotSpawnRow? HotspotSpawnForTier(int tier) => Current.HotspotSpawns.SingleOrDefault(row => row.Tier == tier);
}
