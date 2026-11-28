using System;
using System.Linq;
using MyriadOfDragons.Account;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-43 step 1: every legal and contact link comes from PrivacyUrls: https and non-empty on the real site, valid addresses, the Settings and Legal links and the consent screen read them, and nothing else in Scripts hardcodes them.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class PrivacyUrlsTests
    {
        [Test]
        public void EveryWebLink_IsHttps_NonEmpty_AndOnTheRealSite()
        {
            foreach (string url in PrivacyUrls.WebLinks)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(url));
                Assert.IsTrue(url.StartsWith("https://"), url);
                Assert.IsTrue(Uri.TryCreate(url, UriKind.Absolute, out Uri u), url);
                Assert.AreEqual(new Uri(PrivacyUrls.Site).Host, u.Host, url);      // CR-512: every link is on the one legal site
                Assert.IsFalse(url.Any(char.IsWhiteSpace), url);
                Assert.IsFalse(url.Contains(".html"), url + " has no .html");
            }
            StringAssert.StartsWith(PrivacyUrls.Site + "/", PrivacyUrls.Privacy); StringAssert.EndsWith("/privacy", PrivacyUrls.Privacy);
            StringAssert.StartsWith(PrivacyUrls.Site + "/", PrivacyUrls.Terms); StringAssert.EndsWith("/terms", PrivacyUrls.Terms);
            StringAssert.StartsWith(PrivacyUrls.Site + "/", PrivacyUrls.DeleteAccount); StringAssert.EndsWith("/delete-account", PrivacyUrls.DeleteAccount);
            Assert.AreEqual(3, new[] { PrivacyUrls.Privacy, PrivacyUrls.Terms, PrivacyUrls.DeleteAccount }.Distinct().Count(), "three different pages");
        }

        [Test]
        public void TheAddresses_AreValidMailtoLinks()
        {
            Assert.AreEqual("support@thebridged.co", PrivacyUrls.SupportEmail);
            Assert.AreEqual("privacy@thebridged.co", PrivacyUrls.PrivacyEmail);
            Assert.AreEqual("mailto:support@thebridged.co", PrivacyUrls.SupportLink);
            Assert.AreEqual("mailto:privacy@thebridged.co", PrivacyUrls.PrivacyMailLink);
        }

        [Test]
        public void SettingsAndLegal_ReadTheConstants_WhenTheConfigIsEmpty()
        {
            var links = SettingsLinks.Available();
            Assert.AreEqual(PrivacyUrls.Terms, links.First(l => l.Label == "TERMS OF SERVICE").Url);
            Assert.AreEqual(PrivacyUrls.Privacy, links.First(l => l.Label == "PRIVACY POLICY").Url);
            Assert.AreEqual(PrivacyUrls.SupportLink, links.First(l => l.Label == "SUPPORT").Url);
            Assert.AreEqual(PrivacyUrls.DeleteAccount, links.First(l => l.Label == "DELETE ACCOUNT").Url);
            Assert.AreEqual(PrivacyUrls.DeleteAccount, SettingsLinks.DeletionRequestUrl());
            Assert.AreEqual(PrivacyUrls.Privacy, SettingsLinks.PrivacyUrl());
            Assert.IsTrue(SettingsLinks.HasHelpLink("terms"));
            Assert.IsTrue(SettingsLinks.HasHelpLink("privacy"));
            Assert.IsTrue(SettingsLinks.ReleaseLinksComplete(out var missing), "the release gate: missing " + string.Join(",", missing));
        }

        [Test]
        public void TheConsentScreen_OffersThePrivacyPolicyLink()
        {
            var host = new GameObject("ConsentLinkHost");
            try
            {
                var p = ConsentPresenter.Show(host, () => { }, false, "DE");
                Assert.IsNotNull(GameObject.Find(ConsentPresenter.CanvasName).transform.Find("Btn_Privacy") ?? FindDeep(GameObject.Find(ConsentPresenter.CanvasName).transform, "Btn_Privacy"));
                p.Close();
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        [Test]
        public void NoOtherScriptHardcodes_TheSiteOrTheAddresses()
        {
            string root = System.IO.Path.Combine(Application.dataPath, "Scripts");
            var offenders = new System.Collections.Generic.List<string>();
            foreach (string f in System.IO.Directory.GetFiles(root, "*.cs", System.IO.SearchOption.AllDirectories))
            {
                if (f.EndsWith("PrivacyUrls.cs")) continue;
                string text = System.IO.File.ReadAllText(f);
                if (text.Contains("thebridged.co") || text.Contains("support@") || text.Contains("privacy@")) offenders.Add(System.IO.Path.GetFileName(f));
            }
            Assert.AreEqual(0, offenders.Count, "hardcoded legal or contact addresses in: " + string.Join(", ", offenders));
        }
    
        [Test]
        public void TheBahasaMalaysiaLinks_AreTheSamePagesAsTheEnglishOnes_EachPageHoldsBothLanguages()
        {
            Assert.AreEqual(PrivacyUrls.Privacy, PrivacyUrls.PrivacyMs);
            Assert.AreEqual(PrivacyUrls.Terms, PrivacyUrls.TermsMs);
            Assert.AreEqual(PrivacyUrls.DeleteAccount, PrivacyUrls.DeleteAccountMs);
            foreach (string url in new[] { PrivacyUrls.PrivacyMs, PrivacyUrls.TermsMs, PrivacyUrls.DeleteAccountMs })
            {
                Assert.IsTrue(url.StartsWith("https://"), url); Assert.IsFalse(url.Contains(".html"), url);
                Assert.IsTrue(PrivacyUrls.WebLinks.Contains(url), "covered by the https/non-empty test");
            }
        }

        [Test]
        public void InMalaysia_EachLegalLinkHasItsMalayVersionNextToTheEnglish_ElsewhereNot()
        {
            var my = SettingsLinks.AvailableFor("MY");
            // CR-514: one row per address: no two rows share an address, and each legal page has its row (the English-named one when the Malay address is the same)
            Assert.AreEqual(my.Count, my.Select(l => l.Url).Distinct().Count(), "no two rows share an address");
            Assert.IsTrue(my.Any(l => l.Url == PrivacyUrls.Privacy || l.Url == PrivacyUrls.PrivacyMs), "a privacy row");
            Assert.IsTrue(my.Any(l => l.Url == PrivacyUrls.Terms || l.Url == PrivacyUrls.TermsMs), "a terms row");
            Assert.IsTrue(my.Any(l => l.Url == PrivacyUrls.DeleteAccount || l.Url == PrivacyUrls.DeleteAccountMs), "a delete-account row");
            if (PrivacyUrls.PrivacyMs == PrivacyUrls.Privacy) Assert.IsFalse(my.Any(l => l.Label == "PRIVACY POLICY - BAHASA MALAYSIA"), "same address: no Malay duplicate");
            else Assert.AreEqual(my.FindIndex(l => l.Label == "PRIVACY POLICY") + 1, my.FindIndex(l => l.Label == "PRIVACY POLICY - BAHASA MALAYSIA"), "a different Malay address sits right after the English one");
            Assert.AreEqual(SettingsLinks.AvailableFor("DE").Count, SettingsLinks.AvailableFor("DE").Select(l => l.Url).Distinct().Count(), "no duplicates elsewhere either");
            Assert.IsFalse(SettingsLinks.AvailableFor("DE").Any(l => l.Label.Contains("BAHASA")));
            Assert.IsFalse(SettingsLinks.AvailableFor("US").Any(l => l.Label.Contains("BAHASA")));
            Assert.IsTrue(PrivacyUrls.IsMalaysia("my"));
            Assert.IsFalse(PrivacyUrls.IsMalaysia("SG"));
        }

        [Test]
        public void TheConsentScreen_ShowsTheMalayPolicyLink_OnlyInMalaysia()
        {
            foreach (string region in new[] { "MY", "DE" })
            {
                var host = new GameObject("ConsentMsHost_" + region);
                try
                {
                    var p = ConsentPresenter.Show(host, () => { }, false, region);
                    Transform canvas = GameObject.Find(ConsentPresenter.CanvasName).transform;
                    Assert.AreEqual(region == "MY" && PrivacyUrls.PrivacyMs != SettingsLinks.PrivacyUrl(), FindDeep(canvas, "Btn_PrivacyMs") != null, region + ": the Malay policy button only in Malaysia and only when it is a different page");
                    p.Close();
                }
                finally { UnityEngine.Object.DestroyImmediate(host); }
            }
        }
    }
}
