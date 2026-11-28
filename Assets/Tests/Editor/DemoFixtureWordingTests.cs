using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Metagame.DemoData;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-42: no string the demo gateways display contains the word "demo" (case-insensitive, whole word). The gateways compile only under MOD_DEMO_DATA, so this reads their source: every string literal outside comments is checked, and the id-style codes that begin "demo-" (ids, never shown) are set aside.
    /// Also: the fixture riders and guilds are in-world names. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class DemoFixtureWordingTests
    {
        private static readonly string[] Files =
        {
            "Scripts/Frontier/DemoCc10FrontierGateway.Frontier.cs", "Scripts/Frontier/DemoCc10FrontierGateway.Guild.cs", "Scripts/Frontier/DemoCc10FrontierGateway.Missions.cs",
            "Scripts/Frontier/DemoMailGateway.cs", "Scripts/Metagame/DemoData/DemoBazaarGateway.cs", "Scripts/Metagame/DemoData/DemoGuildHallSummary.cs",
            "Scripts/Metagame/DemoData/DemoFriendsGateway.cs", "Scripts/Metagame/DemoData/DemoChatSocialGateway.cs", "Scripts/Metagame/DemoData/DemoNames.cs",
        };

        private static readonly Regex Literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
        private static readonly Regex IdCode = new Regex("demo-[a-z0-9-]*", RegexOptions.IgnoreCase);
        private static readonly Regex DemoWord = new Regex("\\bdemo\\b", RegexOptions.IgnoreCase);

        [Test]
        public void NoDisplayedStringInTheDemoGateways_ContainsTheWordDemo()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (string rel in Files)
            {
                string path = Path.Combine(Application.dataPath, rel);
                if (!File.Exists(path)) continue;
                int n = 0;
                foreach (string raw in File.ReadAllLines(path))
                {
                    n++;
                    string line = raw.TrimStart();
                    if (line.StartsWith("//") || line.StartsWith("*")) continue;
                    foreach (Match m in Literal.Matches(raw))
                    {
                        string text = IdCode.Replace(m.Value, string.Empty);
                        if (DemoWord.IsMatch(text)) bad.Add(rel + ":" + n + " " + m.Value);
                    }
                }
            }
            Assert.AreEqual(0, bad.Count, "demo wording in: " + string.Join(" | ", bad.Take(6)));
        }

        [Test]
        public void TheFixtureNames_AreInWorldNames()
        {
            string[] first = { "Thorne", "Aldric", "Brienne", "Dara", "Edmund" };
            for (int i = 0; i < first.Length; i++) Assert.AreEqual(first[i], DemoNames.Rider(i + 1));
            Assert.AreEqual("Knights of Avalor", DemoNames.Guild(1));
            for (int i = 1; i <= 30; i++)
            {
                Assert.IsFalse(DemoWord.IsMatch(DemoNames.Rider(i)), "rider " + i);
                Assert.IsFalse(DemoWord.IsMatch(DemoNames.Guild(i)), "guild " + i);
            }
        }
    }
}
