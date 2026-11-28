using System.IO;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>COMPLIANCE logic: region policy, the consent gate, the consent file, the purchase gate, the typed phrase. Relationships only. NOT RUN (owner order 2026-10-06).</summary>
    public class AccountComplianceTests
    {
        [Test]
        public void OptInRegions_CollectNothingBeforeAChoice()
        {
            foreach (string r in new[] { "DE", "fr", "GB", "BR", "KR", "NO", "" })
            {
                Assert.IsFalse(ConsentGate.AnalyticsAllowed(r, null), r);
                Assert.IsFalse(ConsentGate.CrashReportingAllowed(r, null), r);
                Assert.IsTrue(ConsentGate.NeedsPrompt(null));
            }
        }

        [Test]
        public void EveryOtherRegion_IsOffToo_UntilTheyAnswer()
        {
            // MT-118 (owner decision): the region no longer changes the default; nothing is collected until the player opts in.
            foreach (string r in new[] { "US", "MY", "SG", "JP", "ID", "TH", "AU" })
            {
                Assert.IsFalse(ConsentGate.AnalyticsAllowed(r, null), r);
                Assert.IsFalse(ConsentGate.CrashReportingAllowed(r, null), r);
                Assert.IsFalse(ConsentGate.DefaultOn(r), r + " switches start off");
            }
            Assert.IsFalse(ConsentGate.AnalyticsAllowed("US", new ConsentChoices { version = 1, analytics = false, crash = true }));
            Assert.IsTrue(ConsentGate.CrashReportingAllowed("US", new ConsentChoices { version = 1, analytics = false, crash = true }));
        }

        [Test]
        public void ASavedChoice_BeatsTheRegionDefault_EitherWay()
        {
            var yes = new ConsentChoices { version = 1, analytics = true, crash = true };
            Assert.IsTrue(ConsentGate.AnalyticsAllowed("DE", yes));
            var no = new ConsentChoices { version = 1, analytics = false, crash = false };
            Assert.IsFalse(ConsentGate.CrashReportingAllowed("US", no));
        }

        [Test]
        public void ConsentFile_RoundTrips_AndAnOlderVersionIsAskedAgain()
        {
            string path = Path.Combine(Path.GetTempPath(), "mod_consent_" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ConsentStore.OverridePathForTests(path);
                Assert.IsNull(ConsentStore.Load());
                Assert.IsTrue(ConsentStore.Save(true, false));
                ConsentChoices c = ConsentStore.Load();
                Assert.IsTrue(c.analytics); Assert.IsFalse(c.crash);
                File.WriteAllText(path, "{\"version\":0,\"analytics\":true,\"crash\":true}");
                Assert.IsNull(ConsentStore.Load(), "a file older than the current wording is ignored");
            }
            finally { ConsentStore.OverridePathForTests(null); if (File.Exists(path)) File.Delete(path); }
        }

        [Test]
        public void PurchaseGate_NeedsAnAnswerAndAnAdult()
        {
            Assert.AreEqual(PurchaseDecision.AgeRequired, PurchaseGate.Evaluate(false, false));
            Assert.AreEqual(PurchaseDecision.AgeRequired, PurchaseGate.Evaluate(false, true));
            Assert.AreEqual(PurchaseDecision.UnderAge, PurchaseGate.Evaluate(true, true));
            Assert.AreEqual(PurchaseDecision.Allowed, PurchaseGate.Evaluate(true, false));
        }

        [Test]
        public void Grace_IsThirtyDays_ButTheUiStaysOffUntilTheServerCanCancel()
        {
            Assert.AreEqual(30, AccountCompliancePolicy.GraceDays);
            Assert.IsTrue(AccountCompliancePolicy.CancelSupported, "the BE has CancelAccountDeletion (MT-24)");
            Assert.IsTrue(AccountCompliancePolicy.GraceActive);
        }

        [Test]
        public void DeletePhrase_IsExactButTrimmed()
        {
            Assert.IsTrue(AccountDeletionPresenter.IsPhrase("DELETE"));
            Assert.IsTrue(AccountDeletionPresenter.IsPhrase("  DELETE "));
            Assert.IsFalse(AccountDeletionPresenter.IsPhrase("delete"));
            Assert.IsFalse(AccountDeletionPresenter.IsPhrase(null));
        }

        [Test]
        public void ServerCopy_NeverSaysUnavailable_AndOnlyASuccessIsAccepted()
        {
            StringAssert.DoesNotContain("navailable", AccountServerCopy.Neutral);
            Assert.IsFalse(AccountServerCopy.IsAccepted(AccountServerResult.Offline()));
            Assert.IsFalse(AccountServerCopy.IsAccepted(null));
            Assert.IsTrue(AccountServerCopy.IsExportReady(new AccountServerResult { success = true, state = "Ready" }));
            Assert.IsFalse(AccountServerCopy.IsExportReady(new AccountServerResult { success = true, state = "Queued" }));
        }

        [Test]
        public void Identities_MapOnlyTheLinkableProviders_InStableOrder()
        {
            var linked = AccountIdentities.FromTypeIds(new[] { "facebook.com", "steam", "apple.com", "facebook.com" });
            CollectionAssert.AreEqual(new[] { AccountProvider.Apple, AccountProvider.Facebook }, linked);
        }
    }
}
