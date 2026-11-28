using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using MyriadOfDragons.UI.GuidedTutorial;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2219): the first-session route strings (tutorial captions and hints, the battle HUD clash line, the start banner, the auto-battle lock, the result lines) go through StringTable. The record of the old English literals is
    /// docs/LOC_KEYS_FIRST_SESSION_2026-11-22.csv (key,english), written from the literals before they were replaced. The tests assert (1) the code calls StringTable.T with exactly that key and exactly that English default,
    /// (2) with the English table the call resolves to that text, (3) the two keyed HUD helpers fill their placeholders after T, and (4) every caption that has a placeholder resolves to the old text when it is filled.
    /// </summary>
    public sealed class FirstSessionStringKeysTests
    {
        private static string Root => Directory.GetParent(Application.dataPath).FullName;

        /// <summary>CR-1988 (P2280): every key file of the first session found in docs (the first batch, B2, B3, ... as they exist): a batch file that does not exist yet is simply not counted, and a new batch is picked up without an edit here.</summary>
        private static string[] CsvFiles() =>
            Directory.Exists(Path.Combine(Root, "docs")) ? Directory.GetFiles(Path.Combine(Root, "docs"), "LOC_KEYS_FIRST_SESSION*.csv").OrderBy(f => f, System.StringComparer.Ordinal).Select(f => "docs/" + Path.GetFileName(f)).ToArray() : new string[0];

        private static List<KeyValuePair<string, string>> Rows() { var all = new List<KeyValuePair<string, string>>(); foreach (string csvFile in CsvFiles()) all.AddRange(Rows(csvFile)); return all; }

        private static List<KeyValuePair<string, string>> Rows(string csvPath)
        {
            var rows = new List<KeyValuePair<string, string>>();
            string[] lines = File.ReadAllText(Path.Combine(Root, csvPath)).Replace("\r\n", "\n").Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                List<string> cells = ParseLine(lines[i]);
                Assert.GreaterOrEqual(cells.Count, 2, "row " + i + " must be key,english[,placeholders]: " + lines[i]);
                rows.Add(new KeyValuePair<string, string>(cells[0], cells[1]));
            }
            return rows;
        }

        private static List<string> ParseLine(string line)
        {
            var cells = new List<string>(); var sb = new StringBuilder(); bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted) { if (c == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else quoted = false; } else sb.Append(c); }
                else if (c == '"') quoted = true;
                else if (c == ',') { cells.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(c);
            }
            cells.Add(sb.ToString());
            return cells;
        }

        [SetUp] public void English() { StringTable.Clear(); StringTable.SetLanguage("en"); }
        [TearDown] public void Reset() { StringTable.Clear(); }

        /// <summary>
        /// The keys a key file may repeat (a key listed in two batches). None today: battleresult.draw and battleresult.defeat are listed once, in B2; they are called twice in the code (the result kit title and the result title) with the same English, which is not a repeat of a key file row.
        /// </summary>
        private static readonly HashSet<string> RepeatAllowList = new HashSet<string>();

        [Test]
        public void TheKeyFiles_HaveNoRepeatedKeyOutsideTheAllowList_AndTheDistinctCountIsTheRowsMinusTheAllowedRepeats()
        {
            string[] files = CsvFiles();
            Assert.IsNotEmpty(files, "at least the first batch file exists");
            int totalRows = 0; var occurrences = new Dictionary<string, int>(); var englishOf = new Dictionary<string, string>();
            foreach (string csvFile in files)
            {
                List<KeyValuePair<string, string>> fileRows = Rows(csvFile);
                totalRows += fileRows.Count;
                foreach (var row in fileRows)
                {
                    Assert.IsNotEmpty(row.Value, csvFile + ": " + row.Key + " has English text");
                    occurrences[row.Key] = occurrences.TryGetValue(row.Key, out int seenBefore) ? seenBefore + 1 : 1;
                    if (englishOf.TryGetValue(row.Key, out string firstEnglish)) Assert.AreEqual(firstEnglish, row.Value, row.Key + " is listed twice with two different English texts");
                    else englishOf[row.Key] = row.Value;
                }
            }
            int allowedExtraOccurrences = 0;
            foreach (var pair in occurrences)
            {
                if (pair.Value <= 1) continue;
                Assert.IsTrue(RepeatAllowList.Contains(pair.Key), "the key " + pair.Key + " is listed in " + pair.Value + " places and is not on the allow-list");
                allowedExtraOccurrences += pair.Value - 1;
            }
            TestContext.WriteLine("key files: " + files.Length + ", rows: " + totalRows + ", distinct keys: " + occurrences.Count + ", allow-listed repeats: [" + string.Join(", ", RepeatAllowList) + "]");
            Assert.AreEqual(totalRows - allowedExtraOccurrences, occurrences.Count, "the distinct keys are the rows minus the allowed repeats: no hard-coded total");
        }

        [Test]
        public void TheFormationCaptionAndTheShortHintAreTwoKeys()
        {
            var rows = Rows().ToDictionary(r => r.Key, r => r.Value);
            Assert.AreEqual("Front +1 Attack, Middle +1 Health, Back is safest. Tap Start Battle.", rows["tutorial.formation_caption"]);
            Assert.AreEqual("Tap a card, then a lane.", rows["tutorial.formation_hint"]);
        }

        [Test]
        public void TheVictoryCinematicCopy_AndTheTutorialResultText_ShareOneKey()
        {
            string source = File.ReadAllText(Path.Combine(Root, "Assets/Scripts/UI/GameBootstrap.cs"));
            string call = "StringTable.T(\"tutorial.result_victory\", \"Victory. The first threat has been driven back.\")";
            Assert.AreEqual(2, source.Split(new[] { call }, System.StringSplitOptions.None).Length - 1, "VictoryCinematicCopy and the tutorial result line");
        }

        [Test]
        public void EveryKeyIsWiredInTheCodeWithItsExactEnglishDefault()
        {
            string source = "";
            foreach (string f in new[] { "Assets/Scripts/UI/GameBootstrap.cs", "Assets/Scripts/UI/BattleResultRewards.cs", "Assets/Scripts/UI/GuidedTutorial/GuidedTutorialFlow.cs", "Assets/Scripts/UI/GuidedTutorial/GuidedTutorialOverlay.cs" }) source += File.ReadAllText(Path.Combine(Root, f));
            foreach (var r in Rows())
                Assert.IsTrue(source.Contains("StringTable.T(\"" + r.Key + "\", \"" + r.Value + "\")"), "GameBootstrap.cs must call StringTable.T(\"" + r.Key + "\", \"" + r.Value + "\")");
        }

        [Test]
        public void WithTheEnglishTable_EachKeyResolvesToTheOldLiteral()
        {
            foreach (var r in Rows()) { string english = r.Value.Replace("\\n", "\n"); Assert.AreEqual(english, StringTable.T(r.Key, english), r.Key); }
        }

        [Test]
        public void ThePlaceholderColumn_OfEveryKeyFileThatHasOne_ListsExactlyThePlaceholdersOfTheEnglishText()
        {
            foreach (string csvFile in CsvFiles())
            {
                string[] lines = File.ReadAllText(Path.Combine(Root, csvFile)).Replace("\r\n", "\n").Split('\n');
                if (lines.Length == 0 || !lines[0].Contains("placeholders")) continue;
                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    List<string> cells = ParseLine(lines[i]);
                    Assert.AreEqual(3, cells.Count, csvFile + ": " + lines[i]);
                    var found = new SortedSet<string>(System.Text.RegularExpressions.Regex.Matches(cells[1], "\\{[a-zA-Z]+\\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value));
                    Assert.AreEqual(string.Join(" ", found), cells[2], csvFile + ": " + cells[0]);
                }
            }
        }

        [Test]
        public void Batch4_TheFormerConstantsStillReadTheOldEnglish()
        {
            Assert.AreEqual("Replay", GameBootstrap.ReplayLabel); Assert.AreEqual("Retry", GameBootstrap.RetryLabel); Assert.AreEqual("Home", GameBootstrap.HomeLabel);
            Assert.AreEqual("Home", GameBootstrap.ReturnToEmpireLabel); Assert.AreEqual("RETURN TO STAGE", GameBootstrap.CampaignMapLabel);
            Assert.AreEqual("Not enough Stamina to retry this stage.", GameBootstrap.RetryBlockedStaminaMessage);
            Assert.AreEqual("Normal Battle", GameBootstrap.NormalBattleModeLabel);
            Assert.AreEqual("Campaign", GameBootstrap.FormatCampaignModeLabel(null));
            Assert.AreEqual("Campaign \u00b7 Stage 1-4", GameBootstrap.FormatCampaignModeLabel("1-4"));
            Assert.AreEqual("Tutorial complete! Your first victory is recorded.", MyriadOfDragons.UI.GuidedTutorial.TutorialRoute.FinalSuccessFeedback);
            Assert.AreEqual("Tutorial complete!", GuidedTutorialOverlay.CompletionFallbackFeedback);
            var step = new GuidedTutorialStep();
            Assert.AreEqual("Nice!", step.SuccessFeedback); Assert.AreEqual("That didn't work yet - try again.", step.FailureFeedback); Assert.AreEqual("Tap the highlighted control.", step.WrongActionFeedback);
            var rewards = BattleResultRewards.Compute(true, false, null, false, false);
            Assert.AreEqual("GOLD", rewards.Tile(0).label); Assert.AreEqual("MATERIALS", rewards.Tile(1).label);
        }

        [Test]
        public void Batch3_TheKeyedCountersAndLaneTotals_MatchTheOldText()
        {
            Assert.AreEqual("ATK 7\nOVF 3", GameBootstrap.LaneTotalsText(7, 3));
            Assert.AreEqual("ATK 0\nOVF 0", GameBootstrap.LaneTotalsText(0, 0));
        }

        [Test]
        public void TheHudClashLine_FillsItsPlaceholdersAfterT_AndMatchesTheOldInterpolation()
        {
            Assert.AreEqual("Clash 4/" + BattleController.MaxCombatTicks, GameBootstrap.HudClashText(4));
            Assert.AreEqual("REINFORCE! 8/" + BattleController.MaxCombatTicks, GameBootstrap.HudReinforceText(8));
            Assert.AreEqual("BATTLE START", GameBootstrap.StartBattleBannerText);
        }

        [Test]
        public void ATranslatedTable_ChangesTheText_AndStillFillsThePlaceholders()
        {
            StringTable.Register("en", StringTable.Parse("{\"entries\":[{\"k\":\"battle.hud.clash\",\"v\":\"Bentrok {tick}/{maxTicks}\"}]}"));
            Assert.AreEqual("Bentrok 3/" + BattleController.MaxCombatTicks, GameBootstrap.HudClashText(3));
        }
    }
}
