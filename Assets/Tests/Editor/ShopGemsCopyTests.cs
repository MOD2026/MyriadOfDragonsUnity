using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-86 item 1: every line the Shop Gems tab can show for a purchase is plain wording (no demo, unavailable or not available), and a failed purchase says what to do next. Compile-checked only; NOT RUN (Unity freeze).</summary>
    public class ShopGemsCopyTests
    {
        private static readonly Regex Banned = new Regex(@"\b(demo|unavailable|not available)\b", RegexOptions.IgnoreCase);

        private static IEnumerable<string> AllLines()
        {
            foreach (ShopGemsKit.PurchaseState s in System.Enum.GetValues(typeof(ShopGemsKit.PurchaseState))) yield return ShopGemsKit.StateCopy(s);
            yield return ShopGemsPresenter.AgeRequiredCopy;
            yield return ShopGemsPresenter.UnderAgeCopy;
            yield return ShopGemsPresenter.RefundedCopy;
            yield return ShopGemsPresenter.OfflineCopy;
            yield return ShopGemsKit.RestorePurchasesCopy;
            foreach (PurchaseOutcome o in System.Enum.GetValues(typeof(PurchaseOutcome))) yield return PurchaseCopy.RestoreLine(o);
        }

        [Test]
        public void NoLineUsesABannedWord()
        {
            foreach (string line in AllLines()) StringAssert.DoesNotMatch(Banned.ToString(), line ?? string.Empty, line);
        }

        [Test]
        public void AFailedPurchase_SaysNothingWasChargedAndHowToTryAgain()
        {
            string failed = ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.Failed);
            StringAssert.Contains("Nothing was charged", failed);
            StringAssert.Contains("try again", failed);
            string offline = ShopGemsPresenter.OfflineCopy;
            StringAssert.Contains("Nothing was charged", offline);
            StringAssert.Contains("try again", offline);
        }

        [Test]
        public void ThePendingLine_SaysWhatHappensNext()
        {
            string pending = ShopGemsKit.StateCopy(ShopGemsKit.PurchaseState.Pending);
            StringAssert.Contains("pending", pending.ToLowerInvariant());
            StringAssert.Contains("add Gems", pending);
        }

        [Test]
        public void EveryVisibleDefaultInThePurchaseAndGemsCode_IsFreeOfBannedWords()
        {
            var site = new Regex("StringTable\\.[TF]\\(\\s*\"[^\"]+\"\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            var offenders = new List<string>();
            foreach (string dir in new[] { "Purchasing", "UI" })
                foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts", dir), dir == "UI" ? "ShopGems*.cs" : "*.cs"))
                {
                    string text = File.ReadAllText(file);
                    foreach (Match m in site.Matches(text)) if (Banned.IsMatch(m.Groups[1].Value)) offenders.Add(Path.GetFileName(file) + ": " + m.Groups[1].Value);
                }
            CollectionAssert.IsEmpty(offenders, string.Join("\n", offenders));
        }
    }
}
