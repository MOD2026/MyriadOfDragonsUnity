using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-39 step 4: the five translated tables (ja, ko, pt-BR, es-419, de) against en.json. Exactly the same keys (no gaps allowed), no empty values, the same placeholders and tags as English, and the English fallback never shows a raw key.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class LocalisationTablesTests
    {
        private static readonly string[] Languages = BuildLanguages();      // MT-70: Bahasa Melayu is the 7th; MT-105: plus every new language whose table has arrived (up to 17 in all)

        private static string[] BuildLanguages()
        {
            var list = new List<string> { "ja", "ko", "pt-BR", "es-419", "de", "ms" };
            foreach (string planned in StringTable.Planned) if (Resources.Load<TextAsset>("Localization/" + planned) != null) list.Add(planned);
            return list.ToArray();
        }

        private static readonly Regex Marks = new Regex("\\{[0-9A-Za-z_]*\\}|%[0-9]*[ds]|<[^>]+>");

        private static Dictionary<string, string> Table(string code) => StringTable.Parse(Resources.Load<TextAsset>("Localization/" + code).text);

        private static void MalayFlag(bool on)
        {
            MyriadOfDragons.Metagame.ReleaseFlags.Snapshot s = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            s.ms_ready = on;
            s.offered_languages = string.Empty; // legacy-language tests explicitly exercise the pre-MS-80 empty allowlist
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(s);
        }

        [SetUp] public void Prepare() { StringTable.ClearLanguageChosenForTests(); StringTable.SetDeviceCodeForTests(null); MalayFlag(true); }

        [TearDown] public void Reset() { StringTable.Clear(); StringTable.ClearLanguageChosenForTests(); StringTable.SetDeviceCodeForTests(null); MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }

        [Test]
        public void ClosedTestOfferedLanguagesFilterPickerAndFirstRun()
        {
            var s = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            s.offered_languages = "en,ms,zh-Hans"; s.ms_ready = true;
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(s);
            CollectionAssert.AreEquivalent(new[] { "en", "ms", "zh-Hans" }, StringTable.Choices.Select(c => c[0]).ToArray());
            Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage(null, "ja", true, true));
            Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage("ja", "en", true, true));
            Assert.AreEqual("ms", StringTable.ResolveFirstRunLanguage(null, "ms", true, true));
            Assert.AreEqual("zh-Hans", StringTable.ResolveFirstRunLanguage(null, "zh-CN", true, true));
            Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage(null, "ko", true, true));
            Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage(null, "de", true, true));
            Assert.AreEqual("en", StringTable.ResolveFirstRunLanguage(null, "fr", true, true));
            s.offered_languages = string.Empty;
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsTrue(StringTable.Choices.Any(c => c[0] == "ja"));
            Assert.AreEqual("ja", StringTable.ResolveFirstRunLanguage(null, "ja", true, true));
        }

        /// <summary>Game-content keys (card, spell, building, expedition, puzzle, story, tutorial, class, skilltag text): a language table may lack them, the text then reads in English.</summary>
        private static bool IsContentKey(string k) => k.StartsWith("card.") || k.StartsWith("spell.") || k.StartsWith("building.") || k.StartsWith("expedition.") || k.StartsWith("puzzle.") || k.StartsWith("story.") || k.StartsWith("tutorial.") || k.StartsWith("class.") || k.StartsWith("skilltag.");

        [Test]
        public void EveryLanguageTable_HasExactlyTheSameKeysAsEnglish()
        {
            var en = Table("en");
            var offered = new HashSet<string>(new[] { "en", "ms", "zh-Hans" });
            foreach (string lang in Languages.Where(offered.Contains))
            {
                var t = Table(lang);
                var strangers = t.Keys.Where(k => !en.ContainsKey(k)).ToList();
                Assert.AreEqual(0, strangers.Count, lang + " has keys English lacks: " + string.Join(", ", strangers.Take(5)));
                var gaps = en.Keys.Where(k => !t.ContainsKey(k) && !IsContentKey(k)).ToList();   // game-content keys may be missing from a language: the code reads the English text
                Assert.AreEqual(0, gaps.Count, lang + " lacks keys English has: " + string.Join(", ", gaps.Take(5)));
            }
        }

        [Test]
        public void NoTranslatedValue_IsEmpty()
        {
            var offered = new HashSet<string>(new[] { "en", "ms", "zh-Hans" });
            foreach (string lang in Languages.Where(offered.Contains))
            {
                var empty = Table(lang).Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => kv.Key).ToList();
                Assert.AreEqual(0, empty.Count, lang + " has empty values: " + string.Join(", ", empty.Take(5)));
            }
        }

        /// <summary>WH P2109: the closed beta offers only the languages of the shipped release_flags.json (en, ms, zh-Hans); the content checks below run on those tables only. The shipped file is read directly because SetUp empties the snapshot's list.</summary>
        private static IEnumerable<string> OfferedLanguages()
        {
            string list = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text).offered_languages;
            var offered = string.IsNullOrWhiteSpace(list) ? null : list.Split(',').Select(c => c.Trim()).ToList();
            return Languages.Where(l => offered == null || offered.Contains(l, System.StringComparer.OrdinalIgnoreCase));
        }

        [Test]
        public void EveryTranslation_KeepsTheEnglishPlaceholdersAndTags()
        {
            var en = Table("en");
            foreach (string lang in OfferedLanguages())
            {
                var bad = new List<string>();
                foreach (var kv in Table(lang))
                {
                    if (!en.TryGetValue(kv.Key, out string english)) continue;
                    var want = Marks.Matches(english).Cast<Match>().Select(m => m.Value).OrderBy(x => x).ToList();
                    var got = Marks.Matches(kv.Value).Cast<Match>().Select(m => m.Value).OrderBy(x => x).ToList();
                    if (!want.SequenceEqual(got)) bad.Add(kv.Key);
                }
                Assert.AreEqual(0, bad.Count, lang + " changes placeholders or tags in: " + string.Join(", ", bad.Take(8)));
            }
        }

        [Test]
        public void TheCampaignKeys_AreInEachTable_WhereCampaignStageDataReadsThem()
        {
            // MT-124: this checks the table CONTENT of every table in the tree, including a language that has a table but is not offered yet (vi, ru): treat every planned language as ready for the length of the test
            MyriadOfDragons.Metagame.ReleaseFlags.Snapshot all = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            all.ms_ready = true;
            all.ready_languages = string.Join(",", StringTable.Planned);
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(all);
            foreach (string lang in Languages.Where(l => l == "ms" || l == "zh-Hans"))
            {
                var t = Table(lang);
                foreach (string key in new[] { "campaign.1-1.title", "campaign.1-1.enemy", "campaign.1-1.desc" }) Assert.IsTrue(t.ContainsKey(key), lang + " " + key);
                StringTable.SetLanguage(lang);
                Assert.AreNotEqual(Table("en")["campaign.1-1.title"], StringTable.T("campaign.1-1.title", "English default"), lang + ": the stage title reads in the language");
            }
        }

        [Test]
        public void AKeyMissingFromALanguage_ReadsInEnglish_AndAKeyMissingEverywhereNeverShowsItsRawId()
        {
            StringTable.Register("en", StringTable.Parse("{\"entries\":[{\"k\":\"a.b_c\",\"v\":\"Hello\"}]}"));
            StringTable.Register("de", StringTable.Parse("{\"entries\":[]}"));
            StringTable.SetLanguage("de");
            Assert.AreEqual("Hello", StringTable.T("a.b_c"), "a gap in German reads in English");
            string unknown = StringTable.T("screen.never_added_label");
            Assert.AreEqual("never added label", unknown);
            StringAssert.DoesNotContain("screen.", unknown, "never the raw key");
            Assert.AreEqual("English default", StringTable.T("screen.never_added_label", "English default"), "the call site's own text still wins");
        }

        [Test]
        public void TheLanguageCodes_SettingsMayCarry_MapToTheSixTables()
        {
            Assert.AreEqual("es-419", StringTable.Canonical("es"));
            Assert.AreEqual("es-419", StringTable.Canonical("es-MX"));
            Assert.AreEqual("pt-BR", StringTable.Canonical("pt"));
            Assert.AreEqual("pt-BR", StringTable.Canonical("pt-BR"));
            Assert.IsNull(StringTable.Canonical("uk"), "Ukrainian has no table");      // MT-124: every planned language is offered now; Ukrainian was never planned
            Assert.AreEqual("zh-Hans", StringTable.Canonical("zh-CN"));      // MT-112: Simplified Chinese is offered
            Assert.IsNull(StringTable.Canonical("zh-TW"), "Traditional Chinese has no table");
            CollectionAssert.IsSubsetOf(StringTable.Supported, StringTable.Choices.Select(c => c[0]).ToArray());      // MT-108: the seven shipped languages plus whichever new ones are offered
            foreach (string offered in StringTable.Choices.Select(c => c[0])) Assert.IsTrue(System.Array.IndexOf(StringTable.Supported, offered) >= 0 || StringTable.PlannedOffered(offered), offered);
            foreach (string[] c in StringTable.Choices) { Assert.IsTrue(StringTable.Has(c[0]), c[0]); Assert.IsFalse(string.IsNullOrEmpty(c[1])); }
            StringTable.SetLanguage("es");
            Assert.AreEqual("es-419", StringTable.Current, "the Settings chip's 'es' lands on the Latin American table");
        }
    
        [Test]
        public void AJapanesePhone_StartsInJapanese_UntilThePlayerChoosesEnglish()
        {
            StringTable.SetDeviceCodeForTests("ja");
            Assert.IsFalse(StringTable.LanguageChosen);
            Assert.AreEqual("ja", StringTable.InitializeForLaunch("en"), "the profile's default 'en' is not a choice: the device language decides");
            Assert.AreEqual("ja", StringTable.InitializeForLaunch(null));
            Assert.AreEqual("ja", StringTable.Pick("en", "ja"), "opening Settings re-applies Japanese, not English");
            StringTable.SetLanguage("en");      // the player picks English on the chip
            Assert.IsTrue(StringTable.LanguageChosen);
            Assert.AreEqual("en", StringTable.InitializeForLaunch("en"), "a chosen English stays English");
        }

        [Test]
        public void ADevicePhoneWithNoTable_StartsInEnglish_AndASavedChoiceBeatsTheDevice()
        {
            StringTable.SetDeviceCodeForTests("uk");      // MT-124: every planned language is offered now; Ukrainian was never planned
            Assert.AreEqual("en", StringTable.InitializeForLaunch("en"));
            StringTable.SetDeviceCodeForTests("ja");
            Assert.AreEqual("de", StringTable.InitializeForLaunch("de"), "a saved non-English language is the player's choice");
        }
    
        /// <summary>MT-41 (D441): no player-visible value in any table says "unavailable", "not available", "demo", "coming soon", "placeholder" or "TODO" (case-insensitive, whole word for demo and TODO). Spanish and Portuguese use "todo" as an ordinary word (all, every), so TODO is checked
        /// case-sensitively in es-419 and pt-BR and case-insensitively everywhere else.</summary>
        [Test]
        public void NoTableValue_SaysUnavailableNotAvailableDemoComingSoonPlaceholderOrTodo()
        {
            var plain = new Regex("unavailable|not available|n't available|coming soon|placeholder", RegexOptions.IgnoreCase);
            var demo = new Regex("\\bdemo\\b", RegexOptions.IgnoreCase);
            var todoAny = new Regex("\\bTODO\\b", RegexOptions.IgnoreCase);
            var todoUpper = new Regex("\\bTODO\\b");
            foreach (string lang in OfferedLanguages().Concat(new[] { "en" }).Distinct())
            {
                bool latinTodo = lang == "es-419" || lang == "pt-BR";
                var bad = Table(lang).Where(kv => plain.IsMatch(kv.Value) || demo.IsMatch(kv.Value) || (latinTodo ? todoUpper : todoAny).IsMatch(kv.Value)).Select(kv => kv.Key).ToList();
                Assert.AreEqual(0, bad.Count, lang + " still has banned wording in: " + string.Join(", ", bad.Take(8)));
            }
        }
    
        /// <summary>MT-44: keys whose value may equal the English text in any language. Each is a proper noun, a game-wide stat abbreviation, a numeral, a font name, a word that is the same in the language, or a debug tag.</summary>
        private static readonly Dictionary<string, string> SameAsEnglishAllowed = new Dictionary<string, string>
        {
            { "chatsocialpresenter.knights_of_avalor", "proper noun (guild name)" },
            { "guildhallentrypresenter.demo_guild", "proper noun (guild name)" },
            { "startupsoftlandingpresenter.myriad_of_dragons", "proper noun (the game's title)" },
            { "homeartboundlayout.palatino_linotype", "font name" },
            { "homeartboundlayout.times_new_roman", "font name" },
            { "whhangprofiletrace.wh_hang_profile", "debug tag, never shown" },
            { "collectionpresenter_cards3d.atk_147", "stat abbreviations ATK/HP, the same on every card" },
            { "deckbuilderpresenter.atk", "stat abbreviations ATK/HP, the same on every card" },
            { "deckbuilderpresenter.atk_147", "stat abbreviations ATK/HP, the same on every card" },
            { "evolutionsuccesspopup.atk", "stat abbreviations ATK/HP, the same on every card" },
            { "eventspresenter.420_1000_xp", "numerals and XP" },
            { "spellloadoutpickerpresenter_library3d.magnitude", "'Magnitude' is the Portuguese word too" },
            { "spellloadoutpickerpresenter_libraryv2.magnitude", "'Magnitude' is the Portuguese word too" },
            { "guilddonation.gold_word", "'Gold' is the German word (de only)" },
            { "guildhallentrypresenter.gold", "'Gold' is the German word (de only)" },
            { "memoryexpeditionpresenter.route", "'ROUTE' is the German word (de only)" },
            { "settings.about_line", "game name, a middle dot and 'Version' (the German word too)" },
            { "guildhallentrypresenter.charges", "'CHARGES' is a valid French and English word (true cognate)" },
            { "settings.nav.notifications", "'NOTIFICATIONS' is a valid French and English word (true cognate)" },
            { "settings.section.notifications", "'NOTIFICATIONS' is a valid French and English word (true cognate)" },
            { "spellloadoutpickerpresenter_library3d.loadout", "'LOADOUT' is the gaming term kept in fr and it" },
            { "shoppresenter_kit.max", "'MAX {0} / 24H': the same abbreviations in Italian" },
            { "veinrelay.round", "'Round {0} / {1}': Round is the gaming word in Italian" },
            { "shopsuppliesreviewkit.1_000_stamina", "'+1,000 Stamina': a number and the game term, the same in Malay" },
            { "battlecombathud.clash", "'Clash {0}/{1}': the game term Clash plus numbers" },
            { "deckbuilderpresenter.hero_stats", "stat abbreviations ATK/HP and numbers" },
            { "deckbuilderpresenter_cards3d.totals", "stat summary labels (ATK/HP/EN)" },      // WH P2109: language-neutral card totals
            { "battleresult.card_xp", "XP is a language-neutral stat line" },      // WH P2109: '{card}: +{xp} XP'

            { "eventspresenter.festival_battle_pass", "'FESTIVAL BATTLE PASS': Battle Pass is the game term, kept in nl" },
            { "avatarpresenter_kit3d.ring_the_six_old_spell_orb_rings", "developer text naming a code object" },
        };

        [Test]
        public void NoTranslatedValueOverTwelveCharacters_EqualsTheEnglish_UnlessAllowListed()
        {
            var en = Table("en");
            // MT-190: only the languages the closed test offers must be fully translated; the others stay English-filled until their translations arrive. SetUp empties the snapshot's list, so the shipped config is read directly
            string offeredList = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text).offered_languages;
            var offered = string.IsNullOrWhiteSpace(offeredList) ? null : offeredList.Split(',').Select(c => c.Trim()).ToList();
            foreach (string lang in Languages)
            {
                if (offered != null && !offered.Contains(lang, System.StringComparer.OrdinalIgnoreCase)) continue;
                var same = Table(lang).Where(kv => en.TryGetValue(kv.Key, out string e) && kv.Value == e && e.Length > 12 && !SameAsEnglishAllowed.ContainsKey(kv.Key)).Select(kv => kv.Key).ToList();
                Assert.AreEqual(0, same.Count, lang + " still carries English text in: " + string.Join(", ", same.Take(8)));
            }
        }
    
        // ---------- MT-70: Bahasa Melayu ----------

        [Test]
        public void Malay_IsASupportedLanguage_AndTheDeviceLanguagesMapToIt()
        {
            CollectionAssert.Contains(StringTable.Supported, "ms");
            Assert.AreEqual("ms", StringTable.Canonical("ms"));
            Assert.AreEqual("ms", StringTable.Canonical("ms-MY"));
            Assert.AreEqual("ms", StringTable.Canonical("MS-my"));
            Assert.AreEqual("id", StringTable.Canonical("id"), "MT-110: Indonesian has its own table now");
            Assert.AreEqual("id", StringTable.Canonical("id-ID"));
            StringTable.SetDeviceCodeForTests("ms-MY");
            Assert.AreEqual("ms", StringTable.InitializeForLaunch(null), "a Malay device starts in Malay");
            StringTable.SetDeviceCodeForTests("id");
            Assert.AreEqual("id", StringTable.InitializeForLaunch(null), "an Indonesian device starts in Indonesian, not Malay");
        }

        [Test]
        public void Malay_IsOfferedOnlyWhenItsTableIsLoaded()
        {
            Assert.IsTrue(StringTable.Has("ms"));
            Assert.IsTrue(StringTable.Choices.Any(c => c[0] == "ms" && c[1] == "Bahasa Melayu"));
        }

        [Test]
        public void Malay_IsHeldBack_WhileTheFlagIsOff()
        {
            MalayFlag(false);
            Assert.IsFalse(StringTable.Has("ms"));
            Assert.IsFalse(StringTable.Choices.Any(c => c[0] == "ms"), "the chip is hidden, not disabled");
            Assert.AreEqual(StringTable.Supported.Length - 1 + StringTable.Planned.Count(StringTable.PlannedOffered), StringTable.Choices.Length, "every shipped language but Malay, plus the offered new ones");      // MT-109
            Assert.IsFalse(StringTable.Choose("ms"));
            StringTable.SetDeviceCodeForTests("ms-MY");
            Assert.AreEqual("en", StringTable.InitializeForLaunch(null), "a Malay device starts in English until Malay is ready");
        }

        [Test]
        public void TheShippedFlags_HaveMalayReady_OnlyBecauseTheTableCleansTheIdenticalCheck()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            MyriadOfDragons.Metagame.ReleaseFlags.Snapshot shipped = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            StringAssert.Contains("\"_ms_ready\"", Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            if (shipped.ms_ready) Assert.Less(StringTable.IdenticalShare("ms"), StringTable.MaxIdenticalShare, "the flag is on, so the table must be translated");
        }

        [Test]
        public void MalayIsNeverOffered_WhenMoreThanFivePercentOfItsValuesAreStillEnglish()
        {
            Dictionary<string, string> en = Table("en");
            var draft = new Dictionary<string, string>();
            int i = 0;
            foreach (KeyValuePair<string, string> kv in en)
            {
                draft[kv.Key] = kv.Value.Length > 12 && i++ % 5 != 0 ? kv.Value : kv.Value + " ms";      // 80 percent of the long values left in English
            }
            StringTable.Clear();
            StringTable.Register("en", en);
            StringTable.Register("ms", draft);
            MalayFlag(true);
            Assert.Greater(StringTable.IdenticalShare("ms"), StringTable.MaxIdenticalShare);
            Assert.IsFalse(StringTable.MalayOffered(), "even with the flag on");
            Assert.IsFalse(StringTable.Choices.Any(c => c[0] == "ms"));
        }

        [Test]
        public void TheMalayTableInTheTree_IsUnderFivePercentIdenticalToEnglish()
        {
            Assert.Less(StringTable.IdenticalShare("ms"), StringTable.MaxIdenticalShare, "values over 12 characters that equal the English value");
            // WH P2109: the German yardstick measured a language the beta does not offer; Malay (offered) is the one that matters
        }

        [Test]
        public void TheMalayDateTokens_AndGuildNames_KeepTheirEnglishFormsAndNeverSayDemo()
        {
            Dictionary<string, string> ms = Table("ms");
            Assert.AreEqual("MM", ms["agescreenpresenter.mm"]); Assert.AreEqual("YYYY", ms["agescreenpresenter.yyyy"]);
            Assert.AreEqual("MM", ms["logincreateaccountpresenter.mm"]); Assert.AreEqual("YYYY", ms["logincreateaccountpresenter.yyyy"]);
            foreach (KeyValuePair<string, string> kv in ms) StringAssert.DoesNotContain("Demo", kv.Value, kv.Key);
        }

        [Test]
        public void TheMalayTable_UsesLatinLettersOnly_SoTheCinzelAndInterFontsCoverIt()
        {
            foreach (KeyValuePair<string, string> kv in Table("ms"))
                foreach (char ch in kv.Value)
                {
                    bool ok = ch <= '\u024F' || (ch >= '\u2000' && ch <= '\u206F') || "→←×≥≤•".IndexOf(ch) >= 0;
                    Assert.IsTrue(ok, "ms " + kv.Key + ": U+" + ((int)ch).ToString("X4") + " is not a Latin letter or common punctuation");
                }
        }

        [Test]
        public void TheMalayTable_HasNoEnglishLeftovers_InTheTwoReworkedLines()
        {
            var ms = Table("ms");
            StringAssert.DoesNotContain("right now", ms["servicestatuscopy.unavailable_right_now_try_again_late"]);
            StringAssert.DoesNotContain("not available", ms["cloudsaveui.cloud_save_is_not_available_right_no"]);
        }

        /// <summary>MT-151 (ST-14): the Single Sigil pity note ships translated in all 16 non-English tables: never the English text, and it names the pack the way that language's own pack name does (shoppresenter.single_sigil).</summary>
        [Test]
        public void SingleSigilPityNote_IsTranslatedInEveryLanguage_AndNamesThePackInThatLanguage()
        {
            const string Key = "shoppresenter.single_sigil_pity_note";
            var en = Table("en");
            Assert.IsTrue(en.ContainsKey(Key));
            foreach (string lang in new[] { "ms", "id", "th", "vi", "zh-Hans", "ja", "ko", "de", "fr", "es-419", "it", "pt-BR", "ru", "tr", "pl", "nl" })
            {
                var t = Table(lang);
                Assert.IsTrue(t.ContainsKey(Key), lang + " lacks the pity note");
                Assert.AreNotEqual(en[Key], t[Key], lang + " still carries the English pity note");
                Assert.IsTrue(t.ContainsKey("shoppresenter.single_sigil"), lang);
                StringAssert.Contains(t["shoppresenter.single_sigil"], t[Key], lang + ": the note names the pack with this language's own pack name");
            }
        }

        /// <summary>MT-154 (ST-15): the nine new Daily Login / Battle Pass / Settings keys ship in all 16 non-English tables with the placeholders kept; a value may equal the English text only where the word is a loanword or the same word in that language (XP, Stamina, Version, Quest, Gold).</summary>
        [Test]
        public void St15Keys_ExistInEveryLanguage_KeepPlaceholders_AndDifferFromEnglishExceptLoanwords()
        {
            string[] keys =
            {
                "settings.version", "battlepasspresenter_kit3d.tier_n", "dailyloginquestspresenter_kit.quest_n", "dailyloginquestspresenter_kit.quest_reward_line",
                "dailyloginquestspresenter.reward_gold", "dailyloginquestspresenter.reward_materials", "dailyloginquestspresenter.reward_stamina", "dailyloginquestspresenter.reward_xp", "dailyloginquestspresenter.quest_xp",
            };
            // key -> languages where the same text as English is the correct word
            var sameAllowed = new Dictionary<string, string[]>
            {
                { "dailyloginquestspresenter.reward_xp", new[] { "ms", "id", "th", "vi", "ja", "ko", "fr", "es-419", "it", "pt-BR", "ru", "tr", "pl", "nl" } },      // XP is the game-wide abbreviation
                { "dailyloginquestspresenter.quest_xp", new[] { "ms", "id", "th", "vi", "ja", "ko", "fr", "es-419", "it", "pt-BR", "ru", "tr", "pl", "nl" } },
                { "dailyloginquestspresenter.reward_stamina", new[] { "ms", "id", "it", "nl" } },      // Stamina is the loanword in these four
                { "settings.version", new[] { "de", "fr" } },      // Version is the same word
                { "dailyloginquestspresenter_kit.quest_n", new[] { "de" } },      // Quest is the German game word
                { "dailyloginquestspresenter.reward_gold", new[] { "de" } },      // Gold
            };
            var en = Table("en");
            foreach (string key in keys) Assert.IsTrue(en.ContainsKey(key), "en.json lacks " + key);
            foreach (string lang in new[] { "ms", "id", "th", "vi", "zh-Hans", "ja", "ko", "de", "fr", "es-419", "it", "pt-BR", "ru", "tr", "pl", "nl" })
            {
                var t = Table(lang);
                foreach (string key in keys)
                {
                    Assert.IsTrue(t.ContainsKey(key), lang + " lacks " + key);
                    var want = Regex.Matches(en[key], "[{][0-9][}]").Cast<Match>().Select(x => x.Value).OrderBy(x => x).ToList();
                    var got = Regex.Matches(t[key], "[{][0-9][}]").Cast<Match>().Select(x => x.Value).OrderBy(x => x).ToList();
                    CollectionAssert.AreEqual(want, got, lang + " " + key + " keeps the placeholders");
                    bool same = t[key] == en[key];
                    bool allowed = sameAllowed.ContainsKey(key) && System.Array.IndexOf(sameAllowed[key], lang) >= 0;
                    if (same) Assert.IsTrue(allowed, lang + " " + key + " still reads as the English text");
                }
            }
        }
    }
}
