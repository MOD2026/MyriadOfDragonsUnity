using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-309: the English table is what a translator sees. No value starts or ends with a space (a fragment of a concatenation), none has an '=' without a space around it (diagnostic text), none carries the word DEMO, "V1 stub", a literal backslash-u sequence or a broken character.</summary>
    public class EnJsonHygieneTests
    {
        private static System.Collections.Generic.Dictionary<string, string> Table()
        {
            string path = Path.Combine(Application.dataPath, "Resources/Localization/en.json");
            return StringTable.Parse(File.ReadAllText(path));
        }

        [Test]
        public void EnglishTable_HasNoFragmentsAndNoDeveloperText()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (var kv in Table())
            {
                string v = kv.Value;
                if (v != v.Trim(' ')) bad.Add(kv.Key + ": starts or ends with a space");
                if (Regex.IsMatch(v, "(?<! )=|=(?! )")) bad.Add(kv.Key + ": '=' without spaces");
                if (Regex.IsMatch(v, @"\bDEMO\b")) bad.Add(kv.Key + ": DEMO");
                if (v.Contains("V1 stub")) bad.Add(kv.Key + ": V1 stub");
                if (v.Contains(@"\u")) bad.Add(kv.Key + ": literal backslash-u");
                if (v.IndexOf((char)0xFFFD) >= 0) bad.Add(kv.Key + ": broken character");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
