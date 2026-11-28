using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GLTFast;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-101: a GLB with KTX2 (Basis) textures loads through glTFast now that com.unity.cloud.ktx is installed. The sample is the HERO Castle from the GLB tools output, kept under Assets/Pilot3D_Dev (outside Resources, so it is not in the build).</summary>
    public class Ktx2GlbLoadTests
    {
        private const string SamplePath = "Assets/Pilot3D_Dev/Castle_hero_ktx2.glb";

        [Test]
        public async Task TheKtx2Castle_Loads_WithOver40kVertices_AndATextureNoWiderThan2048()
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", SamplePath));
            Assert.IsTrue(File.Exists(full), "the KTX2 sample GLB is in the project: " + SamplePath);

            var gltf = new GltfImport(null, new UninterruptedDeferAgent());      // the default agent creates a DontDestroyOnLoad object, which EditMode refuses
            bool loaded = await gltf.LoadGltfBinary(File.ReadAllBytes(full), new Uri(full));
            Assert.IsTrue(loaded, "glTFast loads the KTX2 GLB (this needs com.unity.cloud.ktx)");

            var root = new GameObject("Ktx2CastleUnderTest");
            try
            {
                Assert.IsTrue(await gltf.InstantiateMainSceneAsync(root.transform), "the main scene instantiates");

                int vertices = root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.vertexCount)
                             + root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).Sum(r => r.sharedMesh.vertexCount);
                Assert.Greater(vertices, 40000, "the hero Castle keeps its detail");

                Texture main = root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.mainTexture).FirstOrDefault(t => t != null);
                Assert.IsNotNull(main, "a material has a non-null main texture");
                Assert.LessOrEqual(main.width, 2048, "the KTX2 texture is at most 2048 wide");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                gltf.Dispose();
            }
        }
    }
}
