using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-49 step 4: no player-visible string says TODO, lorem, placeholder or sample (whole word, any case). Checks the language tables and the default text of every StringTable.T call in the scripts. "todo" is a normal word in Spanish and Portuguese, so those two tables are checked for the other three words only.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ReviewBuildCleanlinessTests
    {
        private static readonly Regex All = new Regex("\b(todo|lorem|placeholder|sample)\b", RegexOptions.IgnoreCase);
        private static readonly Regex NoTodo = new Regex("\b(lorem|placeholder|sample)\b", RegexOptions.IgnoreCase);

        [Test]
        public void TheSixTables_HaveNoBannedWord()
        {
            string dir = Path.Combine(Application.dataPath, "Resources", "Localization");
            foreach (string f in Directory.GetFiles(dir, "*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                Regex rx = name == "es-419" || name == "pt-BR" ? NoTodo : All;
                var hits = File.ReadAllLines(f).Where(l => l.TrimStart().StartsWith("\"v\"") && rx.IsMatch(l)).Take(5).ToList();
                Assert.AreEqual(0, hits.Count, name + ": " + string.Join(" | ", hits));
            }
        }

        [Test]
        public void TheDefaultTextOfEveryTCall_HasNoBannedWord()
        {
            var call = new Regex(@"StringTable\.T\(\s*""[^""]+""\s*,\s*""((?:[^""\\]|\\.)*)""");
            string root = Path.Combine(Application.dataPath, "Scripts");
            var hits = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => call.Matches(File.ReadAllText(f)).Cast<Match>().Where(m => All.IsMatch(m.Groups[1].Value)).Select(m => Path.GetFileName(f) + ": " + m.Groups[1].Value))
                .Take(8).ToList();
            Assert.AreEqual(0, hits.Count, string.Join(" | ", hits));
        }
    }
}
