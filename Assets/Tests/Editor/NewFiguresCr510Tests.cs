using System.IO;
using System.Linq;
using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-510: the six new 3D card figures are in the bake source under their card ids, so the bake list names them and the game looks for their prefabs where every other figure lives. Written, NOT run (the bake itself is CU's).</summary>
    public class NewFiguresCr510Tests
    {
        private static readonly string[] Ids = { "griffin", "sea_serpent", "iron_dragon", "giant_worms", "haroth", "headhunter" };
        private const long MaxBytes = 600000;      // 0.6 MB per figure

        [Test]
        public void EachNewCardId_HasABaseGlbInTheBakeSource_UnderTheBudget()
        {
            foreach (string id in Ids)
            {
                string path = Path.Combine(Application.dataPath, "Baked3DSource", "Figures", id + ".glb");
                Assert.IsTrue(File.Exists(path), id + ".glb is in Assets/Baked3DSource/Figures");
                Assert.LessOrEqual(new FileInfo(path).Length, MaxBytes, id + " is at most 0.6 MB");
            }
        }

        [Test]
        public void EachNewCardId_IsInTheBakeList_AndResolvesToTheFigureFolderPrefab()
        {
            var names = Baked3DBuilder.FigureNames(Directory.GetFiles(Path.Combine(Application.dataPath, "Baked3DSource", "Figures"), "*.glb"));
            foreach (string id in Ids)
            {
                CollectionAssert.Contains(names, id, id + " is baked");
                Assert.AreEqual("Baked3D/Figures/" + id, BattleFigure3D.BakedRoot + id, "the game loads its prefab from the figure folder");
                StringAssert.StartsWith(Baked3DBuilder.FiguresOutput, "Assets/Resources/" + BattleFigure3D.BakedRoot, "the bake writes where the game loads");
            }
            Assert.AreEqual(Ids.Length, Ids.Distinct().Count());
        }
    }
}
