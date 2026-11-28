using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-FRONTIER-UNIQUE-GAPS-093: every participant-lock state projects to its own plain text, from the
    /// server's lock record only.</summary>
    public sealed class CargoLockProjectorTests
    {
        private static Cc10CargoParticipantLockDto L(string state, string owner = "me", long expires = 9_000)
            => new Cc10CargoParticipantLockDto { lockId = "L", ownerAccountId = owner, cargoId = "c", armyId = "a", formationId = "f", state = state, expiresUtcMs = expires };

        private static Cc10CargoLockProjection D(Cc10CargoParticipantLockDto l, bool processing = false, string caller = "me") =>
            Cc10CargoLockProjector.Describe(l, processing, 5_000, caller, "2m");

        [Test]
        public void Processing_WinsOverEverything_EvenWithNoLock()
        {
            Assert.AreEqual(Cc10CargoLockView.Processing, D(null, true).View);
            Assert.AreEqual(Cc10CargoLockView.Processing, D(L(Cc10ParticipantLockState.Held), true).View);
        }

        [Test]
        public void NoLock_ShowsNothing() => Assert.AreEqual(Cc10CargoLockView.None, D(null).View);

        [Test]
        public void Held_ByYou_ShowsTheServerCountdown()
        {
            Cc10CargoLockProjection p = D(L(Cc10ParticipantLockState.Held));
            Assert.AreEqual(Cc10CargoLockView.HeldByYou, p.View);
            StringAssert.Contains("2m", p.Text);
        }

        [Test]
        public void Held_ByAnother_OrByAnUnprovableOwner_IsNotYours()
        {
            Assert.AreEqual(Cc10CargoLockView.HeldByOther, D(L(Cc10ParticipantLockState.Held, owner: "other")).View);
            Assert.AreEqual(Cc10CargoLockView.HeldByOther, D(L(Cc10ParticipantLockState.Held), caller: null).View);
        }

        [Test]
        public void Held_PastItsExpiry_IsExpired_NotHeld()
        {
            Assert.AreEqual(Cc10CargoLockView.Expired, D(L(Cc10ParticipantLockState.Held, expires: 5_000)).View);
            Assert.AreEqual(Cc10CargoLockView.Expired, D(L(Cc10ParticipantLockState.Expired)).View);
        }

        [Test]
        public void ReleasedAvailableAndUnknown_AreEachDistinct()
        {
            Assert.AreEqual(Cc10CargoLockView.Released, D(L(Cc10ParticipantLockState.Released)).View);
            Assert.AreEqual(Cc10CargoLockView.Available, D(L(Cc10ParticipantLockState.Available)).View);
            Assert.AreEqual(Cc10CargoLockView.Unknown, D(L(Cc10ParticipantLockState.Unknown)).View);
            Assert.AreEqual(Cc10CargoLockView.Unknown, D(L("SomethingNew")).View);
        }

        [Test]
        public void Gate_UnknownLockState_FailsClosed_AndReleasedOrAvailableDoNotBlock()
        {
            var snap = new Cc10CargoArmyEligibilitySnapshotDto { cargoId = "c", armyId = "a", formationId = "f", state = Cc10CargoEligibilityState.Eligible };
            Assert.AreEqual(Cc10CargoGate.Unavailable, Cc10CargoEligibilityGate.Evaluate("c", "a", "f", snap, L(Cc10ParticipantLockState.Unknown), 5_000, "me").Gate);
            Assert.AreEqual(Cc10CargoGate.Unavailable, Cc10CargoEligibilityGate.Evaluate("c", "a", "f", snap, L("SomethingNew"), 5_000, "me").Gate);
            Assert.IsTrue(Cc10CargoEligibilityGate.Evaluate("c", "a", "f", snap, L(Cc10ParticipantLockState.Released), 5_000, "me").Allowed);
            Assert.IsTrue(Cc10CargoEligibilityGate.Evaluate("c", "a", "f", snap, L(Cc10ParticipantLockState.Available), 5_000, "me").Allowed);
        }
    }
}
