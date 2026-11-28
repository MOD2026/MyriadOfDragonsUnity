using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.Monetization;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Apis;
namespace MyriadOfDragons.CloudCode.Frontier.Tests;
public sealed class FrontierContractTests
{
    [Test] public void ModuleRegistersAllAuthorityEntryPoints()
    { var names = typeof(FrontierModule).GetMethods().SelectMany(m => m.GetCustomAttributes(typeof(CloudCodeFunctionAttribute), false).Cast<CloudCodeFunctionAttribute>()).Select(a => a.Name).ToArray(); Assert.That(names, Is.EquivalentTo(new[] { "InspectWorldMapLocation", "PlaceWorldMapBase", "RelocateWorldMapBase", "GetAcademyResearch", "CommitAcademyResearch", "CompleteAcademyResearch", "CancelAcademyResearch", "GetTavernProjects", "StartTavernProject", "CollectTavernProject", "SearchGuildMembers", "GetGuildOffices", "GetGuildResearch", "GetGuildAnnouncementSettings", "GetGuildRankings", "GetGuildMembership", "GetGuildTerritory", "ContributeGuildTerritory", "GetRankingSeason", "GetRankingEvents", "GetCargoArmyEligibility", "AcquireCargoParticipantLock" })); }
    [Test] public void StateCarriesPlayerPrivateVersionsReceiptsAndResearch()
    { var state = new FrontierState(); Assert.That(state.MapVersion, Is.Not.Null); Assert.That(state.OccupancyVersion, Is.Zero); Assert.That(state.Receipts, Is.Empty); Assert.That(state.Research.StateVersion, Is.Zero); }
    [Test] public void DefaultMutationGateIsFailClosed()
    { Assert.That(FrontierOperations.DefaultMutationsEnabled, Is.False, "player-scoped FrontierState must never enable production placement by default"); }
    [Test] public void GuildAndCargoBoundaryDefaultsToUnavailableAuthority()
    {
        Assert.That(typeof(IGuildManagementAuthority).IsAssignableFrom(typeof(UnavailableMonetizationAuthority)), Is.True);
        Assert.That(typeof(IGuildTerritoryAuthority).IsAssignableFrom(typeof(UnavailableMonetizationAuthority)), Is.True);
        Assert.That(typeof(IRankingAuthority).IsAssignableFrom(typeof(UnavailableMonetizationAuthority)), Is.True);
        Assert.That(typeof(ICargoEligibilityAuthority).IsAssignableFrom(typeof(UnavailableMonetizationAuthority)), Is.True);
    }
    [Test]
    public void CargoWireContractUsesStableEndpointNamesCamelCaseAndStringStates()
    {
        var methods = typeof(FrontierModule).GetMethods();
        var eligibility = methods.Single(method => method.Name == nameof(FrontierModule.GetCargoArmyEligibility));
        var lockAcquisition = methods.Single(method => method.Name == nameof(FrontierModule.AcquireCargoParticipantLock));
        Assert.That(eligibility.GetCustomAttributes(typeof(CloudCodeFunctionAttribute), false).Cast<CloudCodeFunctionAttribute>().Single().Name, Is.EqualTo("GetCargoArmyEligibility"));
        Assert.That(lockAcquisition.GetCustomAttributes(typeof(CloudCodeFunctionAttribute), false).Cast<CloudCodeFunctionAttribute>().Single().Name, Is.EqualTo("AcquireCargoParticipantLock"));

        var requestJson = JObject.Parse(JsonConvert.SerializeObject(new CargoArmyEligibilityRequest
        {
            AccountId = "account",
            CargoId = "cargo",
            ArmyId = "army",
            FormationId = "formation",
            RequestId = "request",
            ExpectedStateVersion = 7,
            DisableGeneration = 3,
        }));
        Assert.That(requestJson["accountId"]?.Value<string>(), Is.EqualTo("account"));
        Assert.That(requestJson["expectedStateVersion"]?.Value<long>(), Is.EqualTo(7));
        Assert.That(requestJson["disableGeneration"]?.Value<long>(), Is.EqualTo(3));
        Assert.That(requestJson["AccountId"], Is.Null);

        var snapshot = JObject.Parse(JsonConvert.SerializeObject(new CargoArmyEligibilitySnapshotDto
        {
            CargoId = "cargo",
            ArmyId = "army",
            FormationId = "formation",
            State = CargoEligibilityState.Ineligible,
            CatalogVersion = "catalog",
            StateVersion = 7,
            DisableGeneration = 3,
        }));
        Assert.That(snapshot["state"]?.Value<string>(), Is.EqualTo("Ineligible"));

        var lockDto = JObject.Parse(JsonConvert.SerializeObject(new CargoParticipantLockDto
        {
            LockId = "lock",
            OwnerAccountId = "account",
            CargoId = "cargo",
            ArmyId = "army",
            FormationId = "formation",
            State = FrontierParticipantLockState.Held,
            ExpiresUtcMs = 900,
            StateVersion = 8,
        }));
        Assert.That(lockDto["ownerAccountId"]?.Value<string>(), Is.EqualTo("account"));
        Assert.That(lockDto["expiresUtcMs"]?.Value<long>(), Is.EqualTo(900));
        Assert.That(lockDto["state"]?.Value<string>(), Is.EqualTo("Held"));
    }

    [Test]
    public void CargoWireContractExposesFailClosedEnvelopeStates()
    {
        var unavailable = JObject.Parse(JsonConvert.SerializeObject(MonetizationResult<CargoArmyEligibilitySnapshotDto>.Unavailable("cargo_eligibility_gateway")));
        Assert.That(unavailable["state"]?.Value<string>(), Is.EqualTo("Unavailable"));
        Assert.That(unavailable["errorCode"]?.Value<string>(), Is.EqualTo("CAPABILITY_UNAVAILABLE"));
        Assert.That(unavailable["unavailableReason"]?.Value<string>(), Is.EqualTo("cargo_eligibility_gateway"));
        Assert.That(unavailable["data"], Is.Null);

        var replay = JObject.Parse(JsonConvert.SerializeObject(MonetizationResult<CargoParticipantLockResultDto>.Replay(new CargoParticipantLockResultDto { RequestId = "request" })));
        Assert.That(replay["state"]?.Value<string>(), Is.EqualTo("Replay"));
        Assert.That(replay["data"]?["requestId"]?.Value<string>(), Is.EqualTo("request"));
    }
}
