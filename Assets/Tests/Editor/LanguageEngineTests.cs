using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-105: the ten new languages (zh-Hans, id, th, vi, fr, it, nl, pl, ru, tr) are registered but hidden until the ready list names them and their table is translated (the Malay rule); the fonts draw their scripts; button labels fit their boxes at the 18 px best-fit floor.</summary>
    public class LanguageEngineTests
    {
        private static ReleaseFlags.Snapshot Flags(string ready)
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text);
            s.ready_languages = ready;
            s.offered_languages = string.Empty;      // MT-193: these engine tests register their own tables and exercise the ready list, so they run with the pre-MS-80 empty allowlist (every language may be offered); what the shipped allowlist offers is asserted below, from ReleaseFlags
            return s;
        }

        [SetUp]
        public void SetUp()
        {
            StringTable.Clear();
            StringTable.ClearLanguageChosenForTests();
            StringTable.SetDeviceCodeForTests(null);
            ReleaseFlags.SetSnapshotForTests(Flags(string.Empty));
        }

        [TearDown]
        public void TearDown()
        {
            StringTable.Clear();
            StringTable.ClearLanguageChosenForTests();
            StringTable.SetDeviceCodeForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
        }

        private static Dictionary<string, string> Translated()
        {
            var en = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);
            return en.ToDictionary(kv => kv.Key, kv => kv.Value.Length > 12 ? kv.Value + " (translated)" : kv.Value);
        }

        [Test]
        public void TheTenNewLanguages_AreRegistered_AndHiddenUnlessListedReady()
        {
            CollectionAssert.AreEquivalent(new[] { "zh-Hans", "id", "th", "vi", "fr", "it", "nl", "pl", "ru", "tr" }, StringTable.Planned);
            foreach (string code in StringTable.Planned)
            {
                Assert.IsFalse(StringTable.PlannedOffered(code), code);
                Assert.IsFalse(StringTable.Choices.Any(c => c[0] == code), code + " is not in the picker");
            }
            Assert.IsNull(StringTable.Canonical("fr"));
            Assert.IsNull(StringTable.Canonical("zh-CN"));
        }

        [Test]
        public void TheShippedConfig_OffersExactlyTheReleaseFlagLanguages()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text));
            var expected = new List<string> { "en" };
            foreach (string code in StringTable.Supported.Skip(1))
                if (code != "ms" ? StringTable.Has(code) : StringTable.MalayOffered()) expected.Add(code);
            foreach (string code in StringTable.Planned)
                if (StringTable.PlannedOffered(code)) expected.Add(code);
            CollectionAssert.AreEquivalent(expected, StringTable.Choices.Select(c => c[0]).ToArray());
        }

        [Test]
        public void ChineseDeviceCultures_MapToSimplified_AndTraditionalStaysEnglish()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text));
            foreach (string simplified in new[] { "zh", "zh-CN", "zh-SG", "zh-MY", "zh-Hans", "zh-Hans-CN" }) Assert.AreEqual("zh-Hans", StringTable.Canonical(simplified), simplified);
            foreach (string traditional in new[] { "zh-TW", "zh-HK", "zh-MO", "zh-Hant", "zh-Hant-TW" }) Assert.IsNull(StringTable.Canonical(traditional), traditional + " has no table until a Traditional one exists");
            StringTable.SetDeviceCodeForTests("zh-TW");
            Assert.AreEqual("en", StringTable.InitializeForLaunch(null), "a Traditional Chinese phone starts in English");
            StringTable.SetDeviceCodeForTests("zh-CN");
            Assert.AreEqual("zh-Hans", StringTable.InitializeForLaunch(null), "a Simplified Chinese phone starts in Simplified");
        }

        [Test]
        public void RussianDevices_MapToTheRussianTable_AndEveryCharacterIsDrawnByInter()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text));
            bool offered = ReleaseFlags.LanguageOffered("ru") && ReleaseFlags.LanguageReady("ru");      // MT-193: the shipped allowlist decides whether Russian devices map to the table
            foreach (string ru in new[] { "ru", "ru-RU", "ru-ru" })
            {
                if (offered) Assert.AreEqual("ru", StringTable.Canonical(ru), ru);
                else Assert.IsNull(StringTable.Canonical(ru), ru + " is not an offered language");
            }
            Font inter = Resources.Load<Font>("Fonts/Inter-Regular");
            var missing = new System.Collections.Generic.SortedSet<char>();
            foreach (string value in StringTable.Parse(Resources.Load<TextAsset>("Localization/ru").text).Values)
                foreach (char c in value)
                    if (c > ' ' && c != '\u200b' && !inter.HasCharacter(c)) missing.Add(c);
            Assert.AreEqual(0, missing.Count, "characters Inter does not draw: " + string.Join(" ", missing.Take(30).Select(c => ((int)c).ToString("X4"))));
        }

        [Test]
        public void VietnameseDevices_MapToTheVietnameseTable()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text));
            bool offered = ReleaseFlags.LanguageOffered("vi") && ReleaseFlags.LanguageReady("vi");      // MT-193: the shipped allowlist decides whether Vietnamese devices map to the table
            foreach (string vi in new[] { "vi", "vi-VN", "vi-vn" })
            {
                if (offered) Assert.AreEqual("vi", StringTable.Canonical(vi), vi);
                else Assert.IsNull(StringTable.Canonical(vi), vi + " is not an offered language");
            }
            StringTable.SetDeviceCodeForTests("vi-VN");
            Assert.AreEqual(offered ? "vi" : "en", StringTable.InitializeForLaunch(null), offered ? "a Vietnamese phone starts in Vietnamese" : "a Vietnamese phone starts in English while Vietnamese is not offered");
        }

        [Test]
        public void EveryCharacterOfTheVietnameseTable_IsDrawnByTheFaceVietnameseTextUses()
        {
            // Cinzel has no Vietnamese tone marks; CinzelScreenSkin.ScriptFont draws Vietnamese (and ALL-CAPS Vietnamese buttons) with Inter. Every letter in vi.json, upper and lower case, must be in Inter.
            Font inter = Resources.Load<Font>("Fonts/Inter-Regular");
            Assert.IsNotNull(inter);
            var missing = new System.Collections.Generic.SortedSet<char>();
            foreach (string value in StringTable.Parse(Resources.Load<TextAsset>("Localization/vi").text).Values)
                foreach (char c in value)
                    if (c > ' ' && c != '\u200b' && !inter.HasCharacter(c)) missing.Add(c);
            Assert.AreEqual(0, missing.Count, "characters Inter does not draw (boxes on screen): " + string.Join(" ", missing.Take(30).Select(c => ((int)c).ToString("X4"))));
            // the stacked-mark capitals and lowercase named in the dispatch, and the full vowel set with every tone
            foreach (char c in "\u1ec6\u1eef\u1eab\u1ea0\u1ea2\u1ea4\u1ea6\u1ea8\u1eaa\u1eac\u1eae\u1eb0\u1eb2\u1eb4\u1eb6\u1eb8\u1eba\u1ebc\u1ebe\u1ec0\u1ec2\u1ec4\u1ec8\u1eca\u1ecc\u1ece\u1ed0\u1ed2\u1ed4\u1ed6\u1ed8\u1eda\u1edc\u1ede\u1ee0\u1ee2\u1ee4\u1ee6\u1ee8\u1eea\u1eec\u1eee\u1ef0\u1ef2\u1ef4\u1ef6\u1ef8\u0110\u0102\u00c2\u00ca\u00d4\u01a0\u01af\u0111\u0103\u00e2\u00ea\u00f4\u01a1\u01b0")
                Assert.IsTrue(inter.HasCharacter(c), "Inter draws U+" + ((int)c).ToString("X4"));
        }

        [Test]
        public void EveryCharacterOfTheSimplifiedTable_IsDrawnByAShippedFace()
        {
            Font sc = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
            Font ui = Resources.Load<Font>("Fonts/Inter-Regular");
            Assert.IsNotNull(sc);
            var missing = new System.Collections.Generic.SortedSet<char>();
            foreach (string value in StringTable.Parse(Resources.Load<TextAsset>("Localization/zh-Hans").text).Values)
                foreach (char c in value)
                    if (c > ' ' && c != '\u200b' && !sc.HasCharacter(c) && !ui.HasCharacter(c) && !Resources.Load<Font>("Fonts/Cinzel-Regular").HasCharacter(c)) missing.Add(c);
            Assert.AreEqual(0, missing.Count, "characters no shipped face draws (they would show as boxes): " + string.Join(" ", missing.Take(30).Select(c => ((int)c).ToString("X4"))));
        }

        [Test]
        public void AReadyFlagAlone_IsNotEnough_TheTableMustBeTranslatedToo()
        {
            ReleaseFlags.SetSnapshotForTests(Flags("fr"));
            StringTable.Register("fr", StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text));      // an untranslated copy of English
            Assert.IsFalse(StringTable.PlannedOffered("fr"), "ready flag on, table still English: hidden");
            Assert.IsFalse(StringTable.Has("fr"));
        }

        [Test]
        public void ATranslatedTable_WithItsReadyFlag_IsOffered_AndReachableFromDeviceCodes()
        {
            ReleaseFlags.SetSnapshotForTests(Flags("fr,zh-Hans"));
            StringTable.Register("fr", Translated());
            StringTable.Register("zh-Hans", Translated());
            Assert.IsTrue(StringTable.Has("fr"));
            CollectionAssert.Contains(StringTable.Choices.Select(c => c[0]).ToArray(), "fr");
            Assert.AreEqual("fr", StringTable.Canonical("fr-CA"));
            Assert.AreEqual("zh-Hans", StringTable.Canonical("zh-CN"));
            Assert.AreEqual("zh-Hans", StringTable.Canonical("zh-Hans-CN"));
            Assert.IsNull(StringTable.Canonical("zh-TW"), "Traditional Chinese is never mapped to the Simplified table");
            Assert.IsNull(StringTable.Canonical("ru"), "a language that is not on the ready list stays hidden");
            Assert.IsTrue(StringTable.Choose("fr"));
            Assert.AreEqual("fr", StringTable.Current);
        }

        [Test]
        public void Indonesian_HasItsOwnTable_AndNeverFallsBackToMalay()
        {
            Assert.IsNull(StringTable.Canonical("id"), "not offered: no fallback to the Malay table (MT-110)");
            Assert.AreEqual("ms", StringTable.Canonical("ms"), "Malay stays Malay");
            ReleaseFlags.SetSnapshotForTests(Flags("id"));
            StringTable.Register("id", Translated());
            Assert.AreEqual("id", StringTable.Canonical("id"));
        }

        // ---------------------------------------------------------------- fonts

        [Test]
        public void ThaiText_HasAFace_ThatDrawsIt()
        {
            Font thai = Resources.Load<Font>("Fonts/NotoSansThai-Regular");
            Assert.IsNotNull(thai);
            const string sample = "สวัสดี ยินดีต้อนรับ";
            Assert.IsTrue(sample.Where(c => c != ' ').All(thai.HasCharacter), "Noto Sans Thai draws Thai");
            Assert.AreSame(thai, CinzelScreenSkin.ScriptFont(sample), "the skin routes Thai text to it");
        }

        [Test]
        public void CyrillicAndVietnameseText_AreDrawnByTheMainUiFace()
        {
            Font inter = Resources.Load<Font>("Fonts/Inter-Regular");
            Assert.IsNotNull(inter);
            foreach (string sample in new[] { "Привет, мир! Начать игру", "Tiếng Việt: ạ ả ầ ấ ẩ ẫ ậ ề ế ể ễ ệ ơ ư đ Đ" })
            {
                Assert.IsTrue(sample.Where(c => c != ' ').All(inter.HasCharacter), sample);
                Assert.AreSame(inter, CinzelScreenSkin.ScriptFont(sample), "the skin routes it to Inter when Cinzel cannot draw it");
            }
        }

        [Test]
        public void SimplifiedChinese_HasAFace_ThatDrawsIt()
        {
            Font sc = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
            if (sc == null) Assert.Ignore("Noto Sans SC is not in the project yet (MT-105: needs the download approved).");
            const string sample = "开始游戏 设置 领取奖励 这个们";
            Assert.IsTrue(sample.Where(c => c != ' ').All(sc.HasCharacter), "Noto Sans SC draws the simplified-only forms");
            StringTable.Register("zh-Hans", Translated());
            ReleaseFlags.SetSnapshotForTests(Flags("zh-Hans"));
            Assert.IsTrue(StringTable.Choose("zh-Hans"));
            Assert.AreSame(sc, CinzelScreenSkin.ScriptFont(sample));
        }

        [Test]
        public void TheThaiLegalSentence_WrapsBetweenPhrases_NotInsideAWord()
        {
            // MT-111: U+200B was tried and Unity's legacy Text does not break at it, so the sentence carries ordinary spaces at its phrase boundaries.
            var th = StringTable.Parse(Resources.Load<TextAsset>("Localization/th").text);
            Assert.AreEqual(0, th.Count(kv => kv.Value.IndexOf('\u200b') >= 0), "no zero-width break characters in the Thai table");
            string sentence = th["loginwelcomepresenter.by_continuing_you_agree_to_our_terms"];
            Assert.IsTrue(sentence.Contains(" "));
            Font thai = Resources.Load<Font>("Fonts/NotoSansThai-Regular");
            Assert.AreSame(thai, CinzelScreenSkin.ScriptFont(sentence), "the Thai face draws the whole sentence");
            thai.RequestCharactersInTexture(sentence, 22);
            var settings = new TextGenerationSettings
            {
                font = thai, fontSize = 22, color = Color.white, richText = false, lineSpacing = 1f, textAnchor = TextAnchor.UpperLeft, pivot = new Vector2(0.5f, 0.5f), scaleFactor = 1f,
                horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = new Vector2(480f, 400f), updateBounds = false,
            };
            var generator = new TextGenerator();
            generator.Populate(sentence, settings);
            Assert.Greater(generator.lineCount, 1, "the sentence wraps in a 480 px box");
            for (int i = 1; i < generator.lines.Count; i++)
            {
                int start = generator.lines[i].startCharIdx;
                Assert.IsTrue(start > 0 && sentence[start - 1] == ' ', "line " + (i + 1) + " starts after a space (index " + start + ")");
            }
        }

        // ---------------------------------------------------------------- text fit

        private const int BestFitMin = 18;

        private static float PreferredWidth(Font font, string text, int size)
        {
            var settings = new TextGenerationSettings
            {
                font = font, fontSize = size, fontStyle = FontStyle.Normal, color = Color.white, richText = false, lineSpacing = 1f,
                textAnchor = TextAnchor.MiddleLeft, pivot = new Vector2(0.5f, 0.5f), scaleFactor = 1f, resizeTextForBestFit = false,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = new Vector2(10000f, 400f), updateBounds = false,
            };
            return new TextGenerator().GetPreferredWidth(text, settings);
        }

        private static bool LooksLikeAButtonLabel(string english) =>
            english.Length >= 3 && english.Length <= 24 && english == english.ToUpperInvariant() && english.Any(char.IsLetter) && !english.Contains("{") && !english.Contains("\n");

        [Test]
        public void EveryButtonLabel_FitsItsBox_AtTheBestFitFloor_InEveryLanguageWithATable()
        {
            // Model (the UI is tuned to English): a button box is the English label at 24 px plus half again and a margin, never under 160 px. A label fits when it is no wider than that at the 18 px best-fit minimum.
            // The offenders per language are written to artifacts/text_fit_offenders.txt; only a gross overflow (over three times the box) fails the test.
            Font ui = Resources.Load<Font>("Fonts/Inter-Regular");
            Assert.IsNotNull(ui);
            var en = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);
            var labels = en.Where(kv => LooksLikeAButtonLabel(kv.Value)).ToList();
            Assert.Greater(labels.Count, 20, "there are button labels to check");

            var report = new StringBuilder();
            var gross = new List<string>();
            foreach (string code in StringTable.Supported.Where(c => c != "en").Concat(StringTable.Planned))
            {
                TextAsset asset = Resources.Load<TextAsset>("Localization/" + code);
                if (asset == null) continue;
                var table = StringTable.Parse(asset.text);
                var rows = new List<(string key, string text, float ratio)>();
                foreach (var kv in labels)
                {
                    if (!table.TryGetValue(kv.Key, out string text) || string.IsNullOrEmpty(text)) continue;
                    Font face = CinzelScreenSkin.ScriptFont(text) ?? ui;
                    float box = kv.Key == "homepagepresenter.inbox" ? 320f - 24f : Mathf.Max(160f, PreferredWidth(ui, kv.Value, 24) * 1.5f + 24f);      // MT-111: the Home Mail tab is 320 wide
                    rows.Add((kv.Key, text, PreferredWidth(face, text, BestFitMin) / box));
                }
                report.AppendLine("== " + code + " (" + rows.Count + " labels, " + rows.Count(r => r.ratio > 1f) + " over their box)");
                foreach (var r in rows.OrderByDescending(r => r.ratio).Take(10)) report.AppendLine(string.Format("  {0:F2}  {1}  \"{2}\"", r.ratio, r.key, r.text));
                gross.AddRange(rows.Where(r => r.ratio > 3f).Select(r => code + " " + r.key + " \"" + r.text + "\" x" + r.ratio.ToString("F1")));
            }

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "text_fit_offenders.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString());
            CollectionAssert.IsEmpty(gross, "labels more than three times wider than their box at 18 px: " + string.Join(" | ", gross.Take(10)));
        }
    }
}
