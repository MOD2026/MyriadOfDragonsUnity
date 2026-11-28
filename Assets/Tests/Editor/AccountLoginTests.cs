using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>LOGIN-1 (docs/LOGIN_PLAN_2026-10-18.md). Provider policy, link/unlink result mapping and the fail-closed deletion gate. Fakes only: no SDK call, no network.</summary>
    public class AccountLoginTests
    {
        private sealed class FakeClient : IAccountAuthClient
        {
            public int Links, SignIns, Unlinks, Deletes;
            public bool LastForce;
            public Exception Throw;
            public Task LinkAsync(AccountProvider p, string token, bool force) { Links++; LastForce = force; return Throw != null ? Task.FromException(Throw) : Task.CompletedTask; }
            public Task SignInAsync(AccountProvider p, string token) { SignIns++; return Throw != null ? Task.FromException(Throw) : Task.CompletedTask; }
            public Task UnlinkAsync(AccountProvider p) { Unlinks++; return Throw != null ? Task.FromException(Throw) : Task.CompletedTask; }
            public Task DeleteAccountAsync() { Deletes++; return Throw != null ? Task.FromException(Throw) : Task.CompletedTask; }
        }

        private sealed class FakeTokens : IProviderTokenSource
        {
            public ProviderToken Token = ProviderToken.Ok("tok");
            public Task<ProviderToken> GetTokenAsync(AccountProvider p) => Task.FromResult(Token);
        }

        private static ProviderAvailability All => new ProviderAvailability { google = true, apple = true, facebook = true, email = true };

        [Test]
        public void NothingConfigured_NothingOffered_OnEveryPlatform()
        {
            foreach (AccountPlatform p in Enum.GetValues(typeof(AccountPlatform)))
                Assert.IsEmpty(AccountProviderPolicy.Offered(p, default(ProviderAvailability)), "nothing is claimed that is not configured: " + p);
        }

        [Test]
        public void Android_NeverOffersApple()
        {
            Assert.IsFalse(AccountProviderPolicy.Offered(AccountPlatform.Android, All).Contains(AccountProvider.Apple));
        }

        [Test]
        public void Ios_NeverOffersAThirdPartyLoginWithoutApple()
        {
            var noApple = All; noApple.apple = false;
            List<AccountProvider> offered = AccountProviderPolicy.Offered(AccountPlatform.Ios, noApple);
            Assert.IsFalse(offered.Contains(AccountProvider.Facebook), "Facebook is hidden on iOS when Sign in with Apple is not configured");
            Assert.IsFalse(offered.Contains(AccountProvider.Google));
            Assert.IsFalse(AccountProviderPolicy.ViolatesAppleEquivalence(AccountPlatform.Ios, offered));
        }

        [Test]
        public void Ios_WithApple_OffersAppleFirstAndFacebook()
        {
            List<AccountProvider> offered = AccountProviderPolicy.Offered(AccountPlatform.Ios, All);
            Assert.AreEqual(AccountProvider.Apple, offered[0]);
            Assert.IsTrue(offered.Contains(AccountProvider.Facebook));
            Assert.IsFalse(offered.Contains(AccountProvider.Google), "Google is not offered on iOS in the beta");
        }

        [Test]
        public void EveryOfferedSet_NeverViolatesAppleEquivalence()
        {
            for (int mask = 0; mask < 16; mask++)
            {
                var a = new ProviderAvailability { google = (mask & 1) != 0, apple = (mask & 2) != 0, facebook = (mask & 4) != 0, email = (mask & 8) != 0 };
                foreach (AccountPlatform p in Enum.GetValues(typeof(AccountPlatform)))
                    Assert.IsFalse(AccountProviderPolicy.ViolatesAppleEquivalence(p, AccountProviderPolicy.Offered(p, a)), p + " mask " + mask);
            }
        }

        [Test]
        public void Guard_FlagsAHandBuiltIosListWithFacebookOnly()
        {
            Assert.IsTrue(AccountProviderPolicy.ViolatesAppleEquivalence(AccountPlatform.Ios, new List<AccountProvider> { AccountProvider.Facebook }));
            Assert.IsFalse(AccountProviderPolicy.ViolatesAppleEquivalence(AccountPlatform.Android, new List<AccountProvider> { AccountProvider.Facebook }));
        }

        [Test]
        public void ErrorCodes_MapToDistinctPlayerResults()
        {
            Assert.AreEqual(AccountActionResult.AlreadyLinked, AccountLinkService.ResultForErrorCode(AccountLinkService.CodeAlreadyLinked));
            Assert.AreEqual(AccountActionResult.LinkLimit, AccountLinkService.ResultForErrorCode(AccountLinkService.CodeLinkLimit));
            Assert.AreEqual(AccountActionResult.Banned, AccountLinkService.ResultForErrorCode(AccountLinkService.CodeBanned));
            Assert.AreEqual(AccountActionResult.InvalidProvider, AccountLinkService.ResultForErrorCode(AccountLinkService.CodeInvalidProvider));
            Assert.AreEqual(AccountActionResult.Failed, AccountLinkService.ResultForErrorCode(123456));
        }

        [Test]
        public void Exceptions_MapSafely()
        {
            Assert.AreEqual(AccountActionResult.NotConfigured, AccountLinkService.ResultForException(new NotSupportedException()));
            Assert.AreEqual(AccountActionResult.NoConnection, AccountLinkService.ResultForException(new System.Net.WebException("offline")));
            Assert.AreEqual(AccountActionResult.Failed, AccountLinkService.ResultForException(new InvalidOperationException()));
        }

        [Test]
        public void Link_WhenNoSdkIntegrated_FailsClosedAndNeverCallsTheClient()
        {
            var client = new FakeClient();
            AccountActionResult r = AccountLinkService.LinkAsync(client, new UnavailableProviderTokenSource(), AccountProvider.Google, false).GetAwaiter().GetResult();
            Assert.AreEqual(AccountActionResult.NotConfigured, r);
            Assert.AreEqual(0, client.Links);
        }

        [Test]
        public void Link_Cancelled_DoesNotCallTheClient()
        {
            var client = new FakeClient();
            var tokens = new FakeTokens { Token = ProviderToken.Cancelled() };
            Assert.AreEqual(AccountActionResult.Cancelled, AccountLinkService.LinkAsync(client, tokens, AccountProvider.Apple, false).GetAwaiter().GetResult());
            Assert.AreEqual(0, client.Links);
        }

        [Test]
        public void Link_Success_PassesTheForceFlagThrough()
        {
            var client = new FakeClient();
            Assert.AreEqual(AccountActionResult.Success, AccountLinkService.LinkAsync(client, new FakeTokens(), AccountProvider.Facebook, true).GetAwaiter().GetResult());
            Assert.AreEqual(1, client.Links);
            Assert.IsTrue(client.LastForce);
            AccountLinkService.LinkAsync(client, new FakeTokens(), AccountProvider.Facebook, false).GetAwaiter().GetResult();
            Assert.IsFalse(client.LastForce);
        }

        [Test]
        public void Unlink_Success_CallsTheClientOnce()
        {
            var client = new FakeClient();
            Assert.AreEqual(AccountActionResult.Success, AccountLinkService.UnlinkAsync(client, AccountProvider.Google).GetAwaiter().GetResult());
            Assert.AreEqual(1, client.Unlinks);
        }

        [Test]
        public void Deletion_IsFailClosedByDefault_AndCallsNothing()
        {
            Assert.IsFalse(AccountDeletionService.ServerDataDeletionReady, "flip only when BE-09 is deployed and verified");
            var client = new FakeClient(); int server = 0, wipes = 0;
            AccountDeletionResult r = AccountDeletionService.DeleteAsync(client, () => { server++; return Task.FromResult(true); }, () => wipes++).GetAwaiter().GetResult();
            Assert.AreEqual(AccountDeletionResult.NotAvailable, r);
            Assert.AreEqual(0, client.Deletes);
            Assert.AreEqual(0, server);
            Assert.AreEqual(0, wipes);
        }

        [Test]
        public void Deletion_WhenReady_DeletesServerDataBeforeTheAuthAccount_AndWipesLocalLast()
        {
            var order = new List<string>(); var client = new FakeClient();
            AccountDeletionResult r = AccountDeletionService.DeleteAsync(true, client, () => { order.Add("server"); return Task.FromResult(true); }, () => order.Add("local")).GetAwaiter().GetResult();
            Assert.AreEqual(AccountDeletionResult.Deleted, r);
            Assert.AreEqual(1, client.Deletes);
            CollectionAssert.AreEqual(new[] { "server", "local" }, order);
        }

        [Test]
        public void Deletion_WhenServerSideFails_KeepsTheAuthAccountAndLocalData()
        {
            var client = new FakeClient(); int wipes = 0;
            AccountDeletionResult r = AccountDeletionService.DeleteAsync(true, client, () => Task.FromResult(false), () => wipes++).GetAwaiter().GetResult();
            Assert.AreEqual(AccountDeletionResult.Failed, r);
            Assert.AreEqual(0, client.Deletes);
            Assert.AreEqual(0, wipes);
        }
    }
}
