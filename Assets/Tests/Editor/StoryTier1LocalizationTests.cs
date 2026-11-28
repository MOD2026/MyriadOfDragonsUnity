using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public class StoryTier1LocalizationTests
    {
        [Test]
        public void Tier1Keys_AreUniqueAndNonEmpty()
        {
            List<StoryLocalizationEntry> entries = StoryDatabase.Tier1LocalizationEntries().ToList();
            Assert.That(entries.Count, Is.GreaterThan(0));
            Assert.That(entries.All(entry => !string.IsNullOrEmpty(entry.Key)), Is.True);
            Assert.That(entries.Select(entry => entry.Key).Distinct().Count(), Is.EqualTo(entries.Count));
        }

        [Test]
        public void Tier1EnglishFallback_IsByteIdentical()
        {
            StringTable.Clear();
            StringTable.SetLanguage("en");
            foreach (StoryLocalizationEntry entry in StoryDatabase.Tier1LocalizationEntries())
                Assert.That(StringTable.T(entry.Key, entry.English), Is.EqualTo(entry.English), entry.Key);
        }

        [Test]
        public void Tier1Export_HasHeaderAndCompleteRows()
        {
            List<StoryLocalizationEntry> entries = StoryDatabase.Tier1LocalizationEntries().ToList();
            string csv = StoryLocalizationExport.BuildTier1Csv();
            string[] rows = csv.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
            Assert.That(rows[0], Is.EqualTo("key,english"));
            Assert.That(rows.Length - 1, Is.EqualTo(entries.Count));
            Assert.That(entries.All(entry => !string.IsNullOrEmpty(entry.English)), Is.True);
            Assert.That(entries.Select(entry => entry.Key).Distinct().Count(), Is.EqualTo(entries.Count));
            Assert.That(rows.Length, Is.EqualTo(83));
        }

        [Test]
        public void Tier1Export_HasCommandLineEntryPoint()
        {
            MethodInfo method = typeof(StoryLocalizationExport).GetMethod("WriteTier1CsvFromCommandLine", BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.GetParameters().Length, Is.EqualTo(0));
        }
    }
}
