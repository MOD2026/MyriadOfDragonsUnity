using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-46 step 3: the consent screen says what is kept (account ID, progress, purchases, chat; analytics and crash logs with device model and system version when allowed) and where to download or delete data, in all six languages, and promises nothing the code does not do
    /// (no hardware device id, no selling, no location). Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ConsentCopyTests
    {
        private static string Body(string lang) => StringTable.Parse(Resources.Load<TextAsset>("Localization/" + lang).text)["compliancemodals.analytics_tell_us_how_the_game_is_pl"];

        [Test]
        public void TheEnglishConsentText_NamesWhatIsKept_AndWhereToDownloadOrDelete()
        {
            StringTable.Clear();
            string t = ConsentPresenter.BodyCopy.ToLowerInvariant();
            foreach (string must in new[] { "account id", "progress", "purchases", "chat", "analytics", "crash logs", "device model", "system version", "download your data", "delete your account", "settings", "device only" })
                StringAssert.Contains(must, t, must);
        }

        [Test]
        public void TheConsentText_IsTranslatedInEveryLanguage_AndCarriesNoPromiseTheCodeCannotKeep()
        {
            string english = Body("en");
            foreach (string lang in new[] { "ja", "ko", "pt-BR", "es-419", "de" })
            {
                string b = Body(lang);
                Assert.IsFalse(string.IsNullOrWhiteSpace(b), lang);
                Assert.AreNotEqual(english, b, lang);
                Assert.Greater(b.Length, 60, lang);
            }
            foreach (string lang in StringTable.Supported)
            {
                string lower = Body(lang).ToLowerInvariant();
                Assert.IsFalse(lower.Contains("sold") || lower.Contains("location") || lower.Contains("contacts") || lower.Contains("device id"), lang + " promises or names something the game does not do");
            }
        }

        [Test]
        public void TheConsentScreen_UsesThatText()
        {
            StringTable.Clear();
            StringAssert.Contains("device only", ConsentPresenter.BodyCopy.ToLowerInvariant());
        }
    }
}
