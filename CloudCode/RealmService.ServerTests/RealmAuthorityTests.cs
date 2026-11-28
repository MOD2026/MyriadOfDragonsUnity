using NUnit.Framework; using MyriadOfDragons.CloudCode.RealmService;
namespace MyriadOfDragons.CloudCode.RealmService.Tests;
public sealed class RealmAuthorityTests { [Test] public void ContractContainsCasAndReplayFields(){var r=new PlaceOrRelocateRequest{AccountId="a",TargetLocationId="cell-0-200",CatalogVersion="local-v1",RequestId="r",PayloadHash="h"};Assert.That(r.ExpectedMapVersion,Is.EqualTo(0));Assert.That(r.ExpectedOccupancyVersion,Is.EqualTo(0));} }
