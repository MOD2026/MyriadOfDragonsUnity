using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2313: the persistent guidance caption is ONE line on the phone (48, 812, 1824 x 30), so every string it can show is at most 100 characters in EVERY locale file, typed and with typical values.
    /// The keys are the ones GameBootstrap writes into the caption (TutorialStepCaption, TutorialReinforceCaption, the formation guidance and the normal-match caption lines). A locale file that does not
    /// carry a key falls back to the English text (checked as en); only keys a locale actually carries are measured for it. The Windows band (880 x 30, 22 px bold) is REPORTED, never asserted:
    /// a string longer than about 80 characters would wrap there.
    /// </summary>
    public class GuidanceCaptionLengthTests
    {
        private const int PhoneLimit = 100;
        private const int WindowsEstimate = 80;      // 880 px / (22 px * ~0.5 em per glyph): a rough single-line capacity, report only

        private static readonly string[] CaptionKeys =
        {
            "tutorial.cards_cost_energy", "tutorial.front_lane", "tutorial.middle_lane", "tutorial.back_lane", "tutorial.begin_battle",
            "tutorial.first_clash_result", "tutorial.spell_lesson", "tutorial.finish_battle", "tutorial.reinforce_done",
            "tutorial.overflow_hint", "tutorial.reserve_before", "tutorial.aid_tooltip", "tutorial.aid_caption",
            "tutorial.formation_caption", "tutorial.formation_hint", "battle.ui.guide_invalid_lane", "battle.ui.guide_choose_lane",
            "gamebootstrap.formation_ready_battle_starting", "gamebootstrap.formation_ready_tap_start_battle", "battle.ui.mode_normal",
        };

        private static readonly Regex EntryPattern = new Regex("\"k\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"v\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Compiled);

        private static string TypicalValues(string text) =>
            text.Replace("{card}", "Novice Knight").Replace("{tick}", "12").Replace("{health}", "240").Replace("{maxHealth}", "240");

        private static Dictionary<string, string> EntriesOf(string localeJson)
        {
            var entries = new Dictionary<string, string>();
            foreach (Match entry in EntryPattern.Matches(localeJson)) entries[entry.Groups[1].Value] = Regex.Unescape(entry.Groups[2].Value);
            return entries;
        }

        [Test]
        public void EveryGuidanceCaptionKey_IsAtMostOneHundredCharacters_InEveryLocaleFile_TypedAndWithTypicalValues()
        {
            string localizationDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Localization"));
            string[] localeFiles = Directory.GetFiles(localizationDirectory, "*.json").OrderBy(path => path, System.StringComparer.Ordinal).ToArray();
            Assert.Greater(localeFiles.Length, 1, "the locale files must be found");

            var tooLong = new List<string>();
            var wouldWrapOnWindows = new List<string>();
            var report = new StringBuilder("[GUIDANCE-CAPTION-LENGTH] keys measured per locale (typed / with typical values), phone limit " + PhoneLimit + ", Windows single-line estimate " + WindowsEstimate + "\n");
            Dictionary<string, string> english = null;

            foreach (string localePath in localeFiles)
            {
                string localeName = Path.GetFileNameWithoutExtension(localePath);
                Dictionary<string, string> entries = EntriesOf(File.ReadAllText(localePath, Encoding.UTF8));
                if (localeName == "en") english = entries;
                int measured = 0;
                foreach (string captionKey in CaptionKeys)
                {
                    if (!entries.TryGetValue(captionKey, out string typedText)) continue;
                    measured++;
                    string valuedText = TypicalValues(typedText);
                    int typedLength = typedText.Length, valuedLength = valuedText.Length;
                    int longest = Mathf.Max(typedLength, valuedLength);
                    report.AppendLine(localeName + "\t" + captionKey + "\t" + typedLength + "\t" + valuedLength);
                    if (longest > PhoneLimit) tooLong.Add(localeName + " " + captionKey + " = " + longest + " characters");
                    if (longest > WindowsEstimate) wouldWrapOnWindows.Add(localeName + " " + captionKey + " = " + longest);
                }
                if (measured < CaptionKeys.Length) report.AppendLine(localeName + "\t(" + (CaptionKeys.Length - measured) + " keys not carried: the English text is shown)");
            }

            Assert.IsNotNull(english, "en.json must be present");
            foreach (string captionKey in CaptionKeys.Where(key => english.ContainsKey(key)))
                Assert.LessOrEqual(TypicalValues(english[captionKey]).Length, PhoneLimit, "en " + captionKey);

            Debug.Log(report.ToString());
            Debug.Log("[GUIDANCE-CAPTION-LENGTH] would wrap on the Windows band (880 x 30, 22 px bold, about " + WindowsEstimate + " characters): " + (wouldWrapOnWindows.Count == 0 ? "none" : string.Join("; ", wouldWrapOnWindows)));
            Assert.AreEqual(0, tooLong.Count, "guidance caption strings over the " + PhoneLimit + "-character phone limit: " + string.Join("; ", tooLong));
        }
    }
}
