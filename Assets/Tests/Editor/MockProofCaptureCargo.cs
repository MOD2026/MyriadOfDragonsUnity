using System;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2612: Owner_CargoBoard before a dispatch (the three seeded starters), with a convoy en route 10 minutes in, and with one delivered. Each uses an in-memory service: nothing is read from or written to the device slot.</summary>
    public partial class MockProofCapture
    {
        private void CargoCapture(string name, int w, int h, Action<CargoRunService, Func<long>> setup)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var svc = new CargoRunService(new CargoRunData(), () => now, null);
            setup?.Invoke(svc, () => now);
            CargoRuns.SetForTests(svc);
            try { OwnerRun(name, w, h, false, () => OwnerCanvasOf(BuildWhFrontier("OwnerCargo", Cc10SystemId.Cargo).Root)); }
            finally { CargoRuns.ResetForTests(); }
        }

        [TestCase(1257, 707)] [TestCase(1920, 1080)]
        public void Owner_CargoFresh(int w, int h) => CargoCapture("cargo_fresh", w, h, null);

        [TestCase(1257, 707)] [TestCase(1920, 1080)]
        public void Owner_CargoEnRoute(int w, int h) => CargoCapture("cargo_enroute", w, h, (s, now) =>
        {
            s.Scout("cargo_alpha");
            s.Scout("cargo_beta"); s.Dispatch("cargo_beta"); s.Find("cargo_beta").startUtcMs = now() - 10L * 60000L;
        });

        [TestCase(1257, 707)] [TestCase(1920, 1080)]
        public void Owner_CargoDelivered(int w, int h) => CargoCapture("cargo_delivered", w, h, (s, now) =>
        {
            s.Scout("cargo_beta"); s.Dispatch("cargo_beta"); s.Find("cargo_beta").startUtcMs = now() - 90L * 60000L;
            s.Scout("cargo_gamma"); s.Dispatch("cargo_gamma"); s.Find("cargo_gamma").startUtcMs = now() - 10L * 60000L;
        });
    }
}
