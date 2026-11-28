using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-BETA-CLOSE-084: Cargo against BE 9ec86a37. A selection needs a real armyId and formationId, the
    /// server's own Eligible answer for exactly that selection, and a participant lock that is the caller's own and
    /// unexpired. Everything else fails closed with no request sent.</summary>
    public sealed class CargoEligibilityGateTests
    {
        private const long Now = 5_000;

        private static Cc10CargoArmyEligibilitySnapshotDto Snap(string state = Cc10CargoEligibilityState.Eligible,
            string cargo = "c1", string army = "army1", string formation = "f1") =>
            new Cc10CargoArmyEligibilitySnapshotDto { cargoId = cargo, armyId = army, formationId = formation, state = state, stateVersion = 4, disableGeneration = 1 };

        private static Cc10CargoParticipantLockDto Lock(string state = Cc10ParticipantLockState.Held, string owner = "me", long expires = 9_000,
            string cargo = "c1", string army = "army1", string formation = "f1") =>
            new Cc10CargoParticipantLockDto { lockId = "L1", ownerAccountId = owner, cargoId = cargo, armyId = army, formationId = formation, state = state, expiresUtcMs = expires, stateVersion = 2 };

        private static Cc10CargoGateVerdict Eval(Cc10CargoArmyEligibilitySnapshotDto s, Cc10CargoParticipantLockDto l = null,
            string cargo = "c1", string army = "army1", string formation = "f1", string caller = "me") =>
            Cc10CargoEligibilityGate.Evaluate(cargo, army, formation, s, l, Now, caller);

        [Test]
        public void EligibleForTheExactSelection_IsAllowed()
        {
            Assert.IsTrue(Eval(Snap()).Allowed);
        }

        [TestCase(null, "army1", "f1")]
        [TestCase("c1", null, "f1")]
        [TestCase("c1", "", "f1")]
        [TestCase("c1", "army1", null)]
        [TestCase("c1", "army1", "  ")]
        public void BlankCargoArmyOrFormation_IsMissing_NeverDefaulted(string cargo, string army, string formation)
        {
            Cc10CargoGateVerdict v = Eval(Snap(), null, cargo, army, formation);
            Assert.AreEqual(Cc10CargoGate.Missing, v.Gate);
            Assert.AreEqual(Cc10CargoEligibilityGate.ChooseArmy, v.Message);
        }

        [Test]
        public void NoServerEligibilityAnswer_IsMissing_AndConfirmStaysUnavailable()
        {
            Cc10CargoGateVerdict v = Eval(null);
            Assert.AreEqual(Cc10CargoGate.Missing, v.Gate);
            Assert.AreEqual(Cc10CargoEligibilityGate.EligibilityUnavailable, v.Message);
        }

        [TestCase("other", "army1", "f1")]
        [TestCase("c1", "other", "f1")]
        [TestCase("c1", "army1", "other")]
        public void EligibilityForADifferentSelection_IsStale(string cargo, string army, string formation)
        {
            Assert.AreEqual(Cc10CargoGate.Stale, Eval(Snap(cargo: cargo, army: army, formation: formation)).Gate);
        }

        [Test]
        public void IneligibleLockedExpiredDisabledAndUnknown_AreEachRefused()
        {
            Assert.AreEqual(Cc10CargoGate.Ineligible, Eval(Snap(Cc10CargoEligibilityState.Ineligible)).Gate);
            Assert.AreEqual(Cc10CargoGate.Locked, Eval(Snap(Cc10CargoEligibilityState.Locked)).Gate);
            Assert.AreEqual(Cc10CargoGate.Expired, Eval(Snap(Cc10CargoEligibilityState.Expired)).Gate);
            Assert.AreEqual(Cc10CargoGate.Unavailable, Eval(Snap(Cc10CargoEligibilityState.Disabled)).Gate);
            Assert.AreEqual(Cc10CargoGate.Unavailable, Eval(Snap(Cc10CargoEligibilityState.Unknown)).Gate);
            Assert.AreEqual(Cc10CargoGate.Unavailable, Eval(Snap("SomethingNew")).Gate, "An unrecognised server state is never treated as Eligible.");
        }

        [Test]
        public void ParticipantLock_OwnUnexpiredLock_IsAllowed_ButAnotherOwnersOrExpiredOrUnprovableOneIsNot()
        {
            Assert.IsTrue(Eval(Snap(), Lock()).Allowed, "The caller's own live lock does not block.");
            Assert.AreEqual(Cc10CargoGate.Locked, Eval(Snap(), Lock(owner: "someone-else")).Gate);
            Assert.AreEqual(Cc10CargoGate.Locked, Eval(Snap(), Lock(), caller: null).Gate, "Ownership that cannot be proven is not assumed.");
            Assert.AreEqual(Cc10CargoGate.Locked, Eval(Snap(), Lock(owner: "")).Gate);
            Assert.AreEqual(Cc10CargoGate.Expired, Eval(Snap(), Lock(expires: Now)).Gate, "Expiry at or before now is expired.");
            Assert.AreEqual(Cc10CargoGate.Expired, Eval(Snap(), Lock(Cc10ParticipantLockState.Expired)).Gate);
            Assert.AreEqual(Cc10CargoGate.Stale, Eval(Snap(), Lock(army: "other")).Gate, "A lock for another selection is stale.");
        }
    }
}
