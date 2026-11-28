using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-495: the 2D standee animation sheets are not packed any more; nothing breaks without them. Not compiled or run here.</summary>
    public class StandeeAnimUnpackedTests
    {
        [Test]
        public void WithoutThePackedSheets_TryGetIsFalse_ForEveryCardThatHadOne_AndNothingThrows()
        {
            foreach (string id in new[] { "archer_elf", "goblin", "goblin_caster", "warrior", "necromancer", "medusa", "", null })
            {
                StandeeAnimPlayer p = null;
                Assert.DoesNotThrow(() => StandeeAnimLibrary.TryGet(id, out p), id);
                Assert.IsNull(p, "no packed sheet for " + id);
                Assert.IsFalse(StandeeAnimLibrary.TryGet(id, out _));
            }
        }

        [Test]
        public void TheSheetsLiveOutsideResources_SoTheyAreNotPacked()
        {
            Assert.IsFalse(Directory.Exists(Path.Combine(Application.dataPath, "Resources", "UI", "Standees", "Anim")), "the Anim folder must not be under Resources");
            Assert.IsTrue(Directory.Exists(Path.Combine(Application.dataPath, "_ArchiveNotInBuild", "StandeeAnim")), "archived, GUIDs kept");
            Assert.IsNull(Resources.Load<Texture2D>(StandeeAnimLibrary.Root + "idle_warrior"));
        }
    }
}
