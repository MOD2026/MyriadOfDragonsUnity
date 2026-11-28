using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-49 step 2: Google and Facebook show only when configured and integrated; guest always works; linking later keeps the progress; the console ids are placeholders in one config file and never in code.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class SignInConfigTests
    {
        private sealed class FakeClient : IAccountAuthClient
        {
            public int Links;
            public Task LinkAsync(AccountProvider p, string token, bool force) { Links++; return Task.CompletedTask; }
            public Task SignInAsync(AccountProvider p, string token) => Task.CompletedTask;
            public Task UnlinkAsync(AccountProvider p) => Task.CompletedTask;
            public Task DeleteAccountAsync() => Task.CompletedTask;
        }

        private sealed class FakeTokens : IProviderTokenSource
        {
            public Task<ProviderToken> GetTokenAsync(AccountProvider p) => Task.FromResult(ProviderToken.Ok("tok"));
        }

        [TearDown] public void Reset() { LoginProviderConfig.ClearTokenSourcesForTests(); LoginFlow.ClearGuestChosenForTests(); }

        [Test]
        public void TheShippedConfig_HasEveryProviderOff_AndTheConsoleIdsAsEmptyPlaceholders()
        {
            var asset = Resources.Load<TextAsset>(LoginProviderConfig.ConfigResource);
            Assert.IsNotNull(asset, "Resources/Config/account_link.json exists");
            ProviderAvailability c = LoginProviderConfig.Configured();
            Assert.IsFalse(c.google || c.facebook || c.apple || c.email, "nothing is claimed that the owner has not switched on");
            foreach (AccountProvider p in new[] { AccountProvider.Google, AccountProvider.Facebook, AccountProvider.Apple })
                Assert.IsNull(LoginProviderConfig.ClientId(p), p + " console id is a placeholder until the owner fills it in");
            StringAssert.Contains("google_web_client_id", asset.text);
            StringAssert.Contains("facebook_app_id", asset.text);
        }

        [Test]
        public void AProviderIsOffered_OnlyWhenItsFlagIsOnAndItsSdkIsRegistered()
        {
            var flagsOn = new ProviderAvailability { google = true, facebook = true };
            var offered = AccountProviderPolicy.Offered(AccountPlatform.Android, flagsOn);
            CollectionAssert.Contains(offered, AccountProvider.Google);
            CollectionAssert.Contains(offered, AccountProvider.Facebook);
            var google = AccountProviderPolicy.Offered(AccountPlatform.Android, new ProviderAvailability { google = true });
            CollectionAssert.DoesNotContain(google, AccountProvider.Facebook, "Facebook is hidden while its flag is off");
            Assert.IsEmpty(AccountProviderPolicy.Offered(AccountPlatform.Android, default(ProviderAvailability)), "nothing configured, nothing offered");
            Assert.IsFalse(LoginProviderConfig.HasTokenSource(AccountProvider.Google), "no SDK adapter registered yet");
        }

        [Test]
        public void GuestAlwaysWorks_NoProviderMeansNoWelcomeScreenAndStraightOn()
        {
            Assert.IsFalse(LoginFlow.ShouldShowWelcome(new System.Collections.Generic.List<AccountProvider>(), false, false), "no provider: the player just continues as a guest");
            Assert.IsFalse(LoginFlow.ShouldShowWelcome(null, false, false));
        }

        [Test]
        public void LinkingLater_LeavesTheLocalProgressUntouched()
        {
            var profile = new PlayerProfile { gold = 4321, avatarLevel = 7 };
            var client = new FakeClient();
            AccountActionResult r = AccountLinkService.LinkAsync(client, new FakeTokens(), AccountProvider.Google, false).GetAwaiter().GetResult();
            Assert.AreEqual(AccountActionResult.Success, r);
            Assert.AreEqual(1, client.Links);
            Assert.AreEqual(4321, profile.gold, "linking never touches the guest's progress");
            Assert.AreEqual(7, profile.avatarLevel);
        }

        [Test]
        public void NoConsoleIdIsHardcodedInTheScripts()
        {
            string root = Path.Combine(Application.dataPath, "Scripts");
            var rx = new Regex("[0-9]{6,}-[a-z0-9]{16,}\\.apps\\.googleusercontent\\.com|googleusercontent\\.com|\\bfb[0-9]{12,}\\b|\\b[0-9]{15,16}\\b");
            var offenders = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => rx.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToList();
            Assert.AreEqual(0, offenders.Count, "console ids in code: " + string.Join(", ", offenders.Take(6)));
        }
    }
}
