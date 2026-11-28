using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class WhBatch17BannedTextTests
    {
        [Test]
        public void ChangedPlayerFacingLiteralsDoNotContainBannedWording()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string[] files =
            {
                "Assets/Scripts/Empire/EmpireFreeSlotLine.cs",
                "Assets/Scripts/Empire/EmpireUpgradeQuote.cs",
                "Assets/Scripts/Battle/SpellUnlockResolver.cs",
                "Assets/Scripts/Social/UnityAuthenticationSocialService.cs"
            };
            string[] banned = { "ART UNAVAILABLE", "Card identity unavailable", "Chat unavailable", "Effect details unavailable", "Rank unavailable", "Private messages are unavailable.", "Social safety service is unavailable.", "not available yet", "later update", "coming soon" };
            foreach (string file in files)
            {
                string source = string.Join("\n", File.ReadAllLines(Path.Combine(root, file))
                    .Where(line => !line.TrimStart().StartsWith("//") && !line.TrimStart().StartsWith("*")));
                foreach (string phrase in banned)
                    StringAssert.DoesNotContain(phrase, source, file + " still contains player-facing banned wording.");
            }
        }
    }
}
