using System;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-38 item 2: the Daily Login screens follow the server's day. A fake gateway answers with a server time a day ahead of a wrong device clock: the day the screens use is the server's, the claim is credited for the server's day, and offline keeps the device clock.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ServerClockTests
    {
        private DateTime _device;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _device = new DateTime(2026, 10, 20, 23, 30, 0, DateTimeKind.Utc);
            ServerClock.ResetForTests();
            ServerClock.SetDeviceClockForTests(() => _device);
            RealmRequestIds.ClearForTests();
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsServerClock_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            ServerClock.ResetForTests();
            SaveSystem.ClearRootDirectoryOverride();
            if (System.IO.Directory.Exists(_dir)) System.IO.Directory.Delete(_dir, true);
        }

        [Test]
        public void BeforeTheFirstServerAnswer_ItIsTheDeviceClock()
        {
            Assert.IsFalse(ServerClock.Known);
            Assert.AreEqual(_device, ServerClock.UtcNow);
        }

        [Test]
        public void AfterAServerAnswer_ItIsTheServersDay_EvenWhenTheDeviceClockIsWrong()
        {
            DateTime server = _device.AddHours(5);      // the device is 5 hours behind: the server is already on the next UTC day
            ServerClock.Learn(new DateTimeOffset(server).ToUnixTimeMilliseconds());
            Assert.IsTrue(ServerClock.Known);
            Assert.AreEqual(server.Date, ServerClock.UtcNow.Date, "the server's day, not the device's");
            _device = _device.AddMinutes(10);
            Assert.AreEqual(server.AddMinutes(10), ServerClock.UtcNow, "the offset keeps following the device clock's passage");
        }

        [Test]
        public void AZeroServerTime_IsIgnored()
        {
            ServerClock.Learn(0);
            Assert.IsFalse(ServerClock.Known);
        }

        [Test]
        public void ADailyLoginClaim_LearnsTheServerDay_AndCreditsThatDay()
        {
            var profile = new PlayerProfile();
            DateTime server = new DateTime(2026, 10, 21, 1, 0, 0, DateTimeKind.Utc);      // the device says the 20th, the server the 21st
            var gw = new FakeDailyLoginGateway { Clock = () => server };
            var result = DailyLoginClaimFlow.ClaimAsync(gw, profile, persist: false).GetAwaiter().GetResult();
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, result.Status);
            Assert.IsTrue(ServerClock.Known);
            Assert.AreEqual(server.Date, ServerClock.UtcNow.Date);
            Assert.IsTrue(DailyLoginQuestsService.IsLoginClaimedToday(profile, ServerClock.UtcNow), "claimed today on the server's day");
        }

        [Test]
        public void Offline_KeepsTheDeviceClock_AndCreditsNothing()
        {
            var profile = new PlayerProfile();
            var gw = new FakeDailyLoginGateway { Fail = RealmCode.Offline };
            var result = DailyLoginClaimFlow.ClaimAsync(gw, profile, persist: false).GetAwaiter().GetResult();
            Assert.AreEqual(DailyLoginQuestClaimStatus.NotComplete, result.Status);
            Assert.IsFalse(ServerClock.Known);
            Assert.AreEqual(_device, ServerClock.UtcNow);
            Assert.AreEqual(RealmCopy.Neutral, result.Message);
        }
    }
}
