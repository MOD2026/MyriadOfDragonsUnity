using System.IO;
using System.Linq;
using MyriadOfDragons.BattleFigureEditor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-460 guards: no Baked3D texture may be stored uncompressed on Android. Written without a Unity run (cr-440 has no Library): NOT compiled or run here. The two folder tests FAIL on a tree that still has raw GLBs in Resources/Baked3D: that is the point, run Baked3DBuilder (docs/HOME_BAKED3D_ASSEMBLY_2026-10-25.md section 6).</summary>
    public class Baked3DCompressionTests
    {
        private static bool IsAstc(TextureImporterFormat f) => f.ToString().StartsWith("ASTC_");

        [Test]
        public void TheTexturePlans_AreAstc_AndPropsAreSmallerThanBuildings()
        {
            Baked3DBuilder.TexturePlan b = Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.Building), p = Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.Prop);
            Assert.IsTrue(IsAstc(b.Format)); Assert.IsTrue(IsAstc(p.Format));
            Assert.LessOrEqual(b.MaxSize, 1024); Assert.Less(p.MaxSize, b.MaxSize);
            Assert.AreEqual(Baked3DBuilder.Kind.Building, Baked3DBuilder.KindOf("Castle_S2"));
            Assert.AreEqual(Baked3DBuilder.Kind.Building, Baked3DBuilder.KindOf("Gate_T1"));
            Assert.AreEqual(Baked3DBuilder.Kind.Prop, Baked3DBuilder.KindOf("TreeAutumn"));
        }

        [Test]
        public void NoBakedGlb_StaysInResources_WhereItsRawTexturesWouldShipUncompressed()
        {
            string[] glbs = Directory.Exists(Baked3DBuilder.OutputFolder) ? Directory.GetFiles(Baked3DBuilder.OutputFolder, "*.glb", SearchOption.AllDirectories) : new string[0];
            Assert.IsEmpty(glbs, "a GLB in Resources puts its uncompressed sub-asset textures (about 5.6 MB each at 1024) in the build: keep them in " + Baked3DBuilder.SourceFolder + " and build the prefabs");
        }

        [Test]
        public void EveryBakedTexture_IsAstcCappedAndNotReadable_OnAndroid()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Baked3DBuilder.OutputFolder.TrimEnd('/') });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Assert.IsFalse(path.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase), path + " is a sub-asset of a GLB: it cannot be compressed");
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.IsNotNull(ti, path);
                TextureImporterPlatformSettings a = ti.GetPlatformTextureSettings("Android");
                Assert.IsTrue(a.overridden, path + ": Android override");
                Assert.IsTrue(IsAstc(a.format), path + ": " + a.format);
                Assert.LessOrEqual(a.maxTextureSize, 1024, path);
                Assert.IsFalse(ti.isReadable, path);
            }
        }

        [Test]
        public void EveryListedModel_HasASourceGlb_OrAPrefab()
        {
            var missingSource = Baked3DBuilder.MissingSources(p => File.Exists(p));
            var prefabs = MyriadOfDragons.UI.BakedHomeModels.BakedNames.Where(n => !File.Exists(Baked3DBuilder.OutputFolder + n + ".prefab")).ToList();
            Assert.IsTrue(missingSource.Count == 0 || prefabs.Count == 0, "either the GLB sources are in " + Baked3DBuilder.SourceFolder + " or every prefab is built");
        }
    }
}
