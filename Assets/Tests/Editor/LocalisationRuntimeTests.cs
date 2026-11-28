using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-28 job 1: the six language tables load, every missing key reads in English, the Settings chip API picks only supported languages, the CJK faces cover Japanese and Korean, and no key the code asks for is missing from en.json.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class LocalisationRuntimeTests
    {
        [TearDown] public void Reset() { StringTable.Clear(); }

        [Test]
        public void EverySupportedLanguage_HasATable_AndAnEmptyOneReadsInEnglish()
        {
            foreach (string code in StringTable.Supported) Assert.IsTrue(StringTable.Has(code), code);
            Assert.IsTrue(StringTable.Choose("ja"));
            Assert.AreEqual("ja", StringTable.Current);
            // MT-87: ja is a full table now, so "stub" no longer means "reads like English". The relationship that must hold: a key a table lacks reads as the English default the code passes.
            Assert.AreEqual("English default", StringTable.T("zz.key_in_no_table", "English default"), "a key missing from the chosen table falls back per key");
        }

        [Test]
        public void TheChipApi_AcceptsOnlySupportedCodes()
        {
            Assert.IsFalse(StringTable.Choose("fr"));
            Assert.AreEqual("en", StringTable.Current);
            Assert.IsTrue(StringTable.Choose("pt-BR"));
            Assert.IsTrue(StringTable.Choose("es-419"));
            Assert.IsTrue(StringTable.Choose("de"));
        }

        [Test]
        public void Launch_UsesASupportedSavedLanguage_ElseEnglishOrTheDevice()
        {
            Assert.AreEqual("ko", StringTable.InitializeForLaunch("ko"));
            Assert.AreEqual("en", StringTable.InitializeForLaunch("xx") == StringTable.DeviceCode() ? "en" : StringTable.Current, "an unknown saved code falls to the device language or English");
            Assert.IsTrue(System.Array.IndexOf(StringTable.Supported, StringTable.Current) >= 0);
        }

        [Test]
        public void TheCjkFaces_DrawJapaneseAndKorean_AndLatinAccentsAreInTheMainFaces()
        {
            // WH P2109: the beta offers en, ms and zh-Hans only; the Japanese and Korean faces are checked when those languages are offered
            var shipped = MyriadOfDragons.Metagame.ReleaseFlags.Parse(Resources.Load<TextAsset>(MyriadOfDragons.Metagame.ReleaseFlags.ConfigResource).text);
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(shipped);
            try
            {
                if (MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ja")) Assert.IsNotNull(CinzelScreenSkin.ScriptFont("\u30db\u30fc\u30e0"), "Japanese kana");
                if (MyriadOfDragons.Metagame.ReleaseFlags.LanguageOffered("ko")) Assert.IsNotNull(CinzelScreenSkin.ScriptFont("\ud648"), "Korean hangul");
            }
            finally { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }
            Assert.IsNull(CinzelScreenSkin.ScriptFont("Home"), "Latin stays on Cinzel");
            Font cinzel = Resources.Load<Font>("Fonts/Cinzel-Regular");
            Font body = Resources.Load<Font>("Fonts/SourceSans3-Regular");
            foreach (char c in "\u00e1\u00e9\u00ed\u00f3\u00fa\u00f1\u00e3\u00f5\u00e7\u00fc\u00f6\u00e4\u00df") Assert.IsTrue(body.HasCharacter(c), "Source Sans 3 has " + c);
            Assert.IsNotNull(cinzel);
        }

        [Test]
        public void EveryKeyTheCodeAsksFor_IsInEnJson()
        {
            var en = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);
            string root = Path.Combine(Application.dataPath, "Scripts");
            var rx = new Regex("StringTable\\.(?:T|F)\\(\"([A-Za-z0-9_.]+)\"\\s*,");
            var missing = new System.Collections.Generic.SortedSet<string>();
            foreach (string f in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                foreach (Match m in rx.Matches(File.ReadAllText(f)))
                    if (!en.ContainsKey(m.Groups[1].Value)) missing.Add(m.Groups[1].Value);
            Assert.AreEqual(0, missing.Count, "keys missing from en.json: " + string.Join(", ", missing.Take(20)));
        }
    }
}
