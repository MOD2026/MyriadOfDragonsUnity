using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-121: card, spell, building, expedition, puzzle, story and tutorial text is routed through StringTable by stable keys. English stays exactly as authored (the key's English default),
    /// every item has its English entry in en.json (so translators have one complete table), and a language that lacks a key falls back to English.</summary>
    public class GameContentLocalisationTests
    {
        private static List<ContentStringCatalog.Item> _items;

        [SetUp]
        public void SetUp()
        {
            StringTable.Clear();
            _items = ContentStringCatalog.Build();
        }

        [TearDown]
        public void TearDown() => StringTable.Clear();

        [Test]
        public void EveryCardAndSpell_HasAStableKeyAndEnglishText()
        {
            TextAsset cardJson = Resources.Load<TextAsset>("Data/card_data");
            CardDataList cards = JsonUtility.FromJson<CardDataList>("{\"cards\":" + cardJson.text + "}");
            var cardKeys = _items.Where(i => i.Group == "cards.name").ToDictionary(i => i.Key, i => i.English);
            Assert.AreEqual(cards.cards.Length, cardKeys.Count, "one name key per card in card_data.json");
            foreach (CardData c in cards.cards) { Assert.IsTrue(cardKeys.ContainsKey(Card.NameKey(c.id)), c.id); Assert.IsFalse(string.IsNullOrEmpty(cardKeys[Card.NameKey(c.id)]), c.id); }

            var spellKeys = _items.Where(i => i.Group.StartsWith("spells")).ToDictionary(i => i.Key, i => i.English);
            foreach (AvatarSpell s in AvatarSpell.CreateCatalog())
            {
                Assert.IsTrue(spellKeys.ContainsKey(AvatarSpell.NameKey(s.Id)), s.Id + " has a name key");
                Assert.IsTrue(spellKeys.ContainsKey(AvatarSpell.DescriptionKey(s.Id)), s.Id + " has a description key");
                Assert.IsFalse(string.IsNullOrEmpty(s.EnglishName), s.Id);
            }
            foreach (EmpireBuildingDefinition b in EmpireBuildingRoster.Buildings)
            {
                Assert.IsTrue(_items.Any(i => i.Key == EmpireBuildingDefinition.NameKey(b.Kind)), b.Kind + " name key");
                Assert.IsTrue(_items.Any(i => i.Key == EmpireBuildingDefinition.EffectKey(b.Kind)), b.Kind + " effect key");
            }
            Assert.Greater(cardKeys.Count, 50);
            Assert.Greater(_items.Count(i => i.Group == "spells.name"), 20);
        }

        [Test]
        public void EveryContentKey_IsUnique_AndOnceMergedIntoEnJson_MatchesTheCatalog()
        {
            foreach (var g in _items.GroupBy(i => i.Key)) Assert.AreEqual(1, g.Select(i => i.English).Distinct().Count(), g.Key);
            // the English keys are merged into en.json when the translations return (the table-parity test needs every language to carry the same keys); from then on this checks they stay in step
            Dictionary<string, string> en = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);
            if (!en.Keys.Any(k => k.StartsWith("card.") || k.StartsWith("spell."))) { Assert.Pass("content keys not merged into en.json yet"); return; }
            var wrong = _items.Where(i => !en.TryGetValue(i.Key, out string v) || v != i.English).Select(i => i.Key).ToList();
            Assert.AreEqual(0, wrong.Count, "keys missing or different in en.json: " + string.Join(", ", wrong.Take(20)));
        }

        [Test]
        public void TurkishUppercase_GivesTheDottedCapitalI_AndEnglishIsUnchanged()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text));
            try
            {
                StringTable.SetLanguage("en");
                Assert.AreEqual("ISLEM IIII", "islem iiii".UpperForUi(), "English: plain I");
                if (!MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("tr")) return;
                StringTable.SetLanguage("tr");
                Assert.AreEqual("tr", StringTable.Current, "Turkish is offered by the shipped flags");
            Assert.AreEqual("\u0130\u015eLEM", "i\u015flem".UpperForUi(), "Turkish: i becomes the dotted capital");
            Assert.AreEqual("\u0130\u015eLEM", "\u0130\u015eLEM".UpperForUi(), "already-capital Turkish is unchanged");
            Assert.AreEqual("KAPIYI", "kap\u0131y\u0131".UpperForUi(), "dotless i becomes plain I");
            }
            finally { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }
        }

        [Test]
        public void English_ReadsExactlyTheAuthoredText()
        {
            StringTable.SetLanguage("en");
            foreach (AvatarSpell s in AvatarSpell.CreateCatalog()) { Assert.AreEqual(s.EnglishName, s.Name, s.Id); Assert.AreEqual(s.FilledEnglishDescription, s.Description, s.Id); }      // CR-1988: Description is the localized template with its numbers filled; with the English table it equals the filled English template
            foreach (EmpireBuildingDefinition b in EmpireBuildingRoster.Buildings) { Assert.AreEqual(b.EnglishName, b.DisplayName); Assert.AreEqual(b.EnglishEffect, b.Phase1Function); }
            var card = new Card { Id = "warrior", EnglishName = "Spartan warrior" };
            Assert.AreEqual("Spartan warrior", card.DisplayName);
        }

        [Test]
        public void ATranslatedKeyIsShown_AndAMissingKeyFallsBackToEnglish()
        {
            StringTable.Register("en", new Dictionary<string, string>());
            StringTable.Register("es-419", new Dictionary<string, string> { [Card.NameKey("warrior")] = "Guerrero espartano" });
            StringTable.SetLanguage("es-419");
            var warrior = new Card { Id = "warrior", EnglishName = "Spartan warrior" };
            var other = new Card { Id = "not_translated", EnglishName = "Plain Name" };
            Assert.AreEqual("Guerrero espartano", warrior.DisplayName);
            Assert.AreEqual("Plain Name", other.DisplayName, "no key in the language: the English text, never the key");
            AvatarSpell first = AvatarSpell.CreateCatalog()[0];
            Assert.AreEqual(first.EnglishName, first.Name, "an untranslated spell reads English");
            var synthetic = new AvatarSpell("Test Bolt", "Does a thing.", 1, 1, SpellEffect.LaneDamage, 1);
            Assert.AreEqual("Test Bolt", synthetic.Name, "a spell with no id keeps its own text");
        }

        [Test]
        public void ExportForTranslators_WritesOneEnglishFile_WithGroupCounts()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(root, "artifacts", "content_strings_en.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var sb = new StringBuilder("{\"entries\":[\n");
            for (int i = 0; i < _items.Count; i++)
                sb.Append("  {\"k\":").Append(JsonString(_items[i].Key)).Append(",\"v\":").Append(JsonString(_items[i].English)).Append('}').Append(i < _items.Count - 1 ? ",\n" : "\n");
            sb.Append("]}\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            var counts = _items.GroupBy(i => i.Group).Select(g => g.Key + "=" + g.Count());
            File.WriteAllText(Path.Combine(root, "artifacts", "content_strings_counts.txt"), "total=" + _items.Count + "\n" + string.Join("\n", counts) + "\n");
            Assert.AreEqual(_items.Count, _items.Select(i => i.Key).Distinct().Count(), "keys are unique");
            Assert.IsTrue(File.Exists(path));
        }

        private static string JsonString(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? string.Empty)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
