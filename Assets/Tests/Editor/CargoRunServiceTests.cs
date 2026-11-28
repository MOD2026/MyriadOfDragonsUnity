using System;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2612: relationships of the local Cargo run rules (no balance magnitudes asserted beyond the seeded starters the task names).</summary>
    public sealed class CargoRunServiceTests
    {
        private long _now;
        private int _paidGold, _paidMaterials, _payCalls;

        private CargoRunService Make()
        {
            _now = 1_700_000_000_000L; _paidGold = _paidMaterials = _payCalls = 0;
            return new CargoRunService(new CargoRunData(), () => _now, null);
        }

        private void Pay(int g, int m) { _paidGold += g; _paidMaterials += m; _payCalls++; }

        [Test]
        public void Seeds_three_starters_on_first_open()
        {
            CargoRunService s = Make();
            Assert.AreEqual(3, s.Active.Count);
            Assert.AreEqual(150, s.Find("cargo_alpha").rewardGold); Assert.AreEqual(12, s.Find("cargo_alpha").crates); Assert.AreEqual(150, s.Find("cargo_alpha").durationMinutes);
            Assert.AreEqual(25, s.Find("cargo_beta").rewardMaterials); Assert.AreEqual(60, s.Find("cargo_beta").durationMinutes);
            Assert.AreEqual(100, s.Find("cargo_gamma").rewardMaterials); Assert.AreEqual(240, s.Find("cargo_gamma").durationMinutes);
            Assert.Greater(s.Find("cargo_gamma").risk, s.Find("cargo_beta").risk);
            Assert.Greater(s.Find("cargo_gamma").durationMinutes, s.Find("cargo_beta").durationMinutes, "a higher risk is a longer trip");
        }

        [Test]
        public void Scout_works_once_and_dispatch_needs_a_scout()
        {
            CargoRunService s = Make();
            Assert.IsFalse(s.Dispatch("cargo_beta"), "an unscouted convoy cannot be dispatched");
            Assert.IsTrue(s.Scout("cargo_beta"));
            Assert.IsFalse(s.Scout("cargo_beta"), "SCOUT is once per convoy");
            Assert.IsTrue(s.Dispatch("cargo_beta"));
            Assert.AreEqual(CargoState.EnRoute, s.StateOf(s.Find("cargo_beta")));
        }

        [Test]
        public void Claim_never_pays_before_delivered_and_pays_only_once()
        {
            CargoRunService s = Make();
            s.Scout("cargo_beta"); s.Dispatch("cargo_beta");
            Assert.IsFalse(s.Claim("cargo_beta", Pay));
            Assert.AreEqual(0, _payCalls);
            _now += 30L * 60000L;
            Assert.IsFalse(s.Claim("cargo_beta", Pay), "still en route");
            _now += 31L * 60000L;
            Assert.AreEqual(CargoState.Delivered, s.StateOf(s.Find("cargo_beta")));
            Assert.IsTrue(s.Claim("cargo_beta", Pay));
            Assert.IsFalse(s.Claim("cargo_beta", Pay), "a second claim pays nothing");
            Assert.AreEqual(1, _payCalls);
            Assert.AreEqual(200, _paidGold); Assert.AreEqual(25, _paidMaterials);
            Assert.IsNull(s.Find("cargo_beta"), "a claimed convoy is removed");
        }

        [Test]
        public void Timers_follow_the_device_clock()
        {
            CargoRunService s = Make();
            s.Scout("cargo_alpha"); s.Dispatch("cargo_alpha");
            CargoConvoy c = s.Find("cargo_alpha");
            Assert.AreEqual(150L * 60000L, s.RemainingMs(c));
            _now += 10L * 60000L;
            Assert.AreEqual(140L * 60000L, s.RemainingMs(c));
            Assert.Less(s.Progress(c), 1f); Assert.Greater(s.Progress(c), 0f);
            _now += 140L * 60000L;
            Assert.AreEqual(0L, s.RemainingMs(c));
            Assert.AreEqual(CargoState.Delivered, s.StateOf(c));
        }

        [Test]
        public void At_most_three_active_and_new_runs_wait_six_hours()
        {
            CargoRunService s = Make();
            Assert.AreEqual(CargoNewRunResult.AtCap, s.NewRun(out _), "three starters are three active");
            s.Scout("cargo_beta"); s.Dispatch("cargo_beta"); _now += 61L * 60000L; s.Claim("cargo_beta", Pay);
            Assert.AreEqual(2, s.Active.Count);
            Assert.AreEqual(CargoNewRunResult.Added, s.NewRun(out CargoConvoy added)); Assert.IsNotNull(added);
            Assert.AreEqual(3, s.Active.Count);
            s.Scout(added.id); s.Dispatch(added.id); _now += 24L * 3600000L; s.Claim(added.id, Pay);
            Assert.AreEqual(2, s.Active.Count);
            _now = s.Data.lastNewRunUtcMs + 5L * 3600000L;
            Assert.AreEqual(CargoNewRunResult.TooSoon, s.NewRun(out _));
            Assert.Greater(s.NewRunRemainingMs(), 0L); Assert.LessOrEqual(s.NewRunRemainingMs(), 3600000L);
            _now = s.Data.lastNewRunUtcMs + 6L * 3600000L;
            Assert.AreEqual(CargoNewRunResult.Added, s.NewRun(out _));
        }
    }
}
