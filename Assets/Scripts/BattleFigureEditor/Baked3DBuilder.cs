using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>
    /// CR-460: makes the Home's baked 3D models SMALL in the Android build. A GLB imported by glTFast keeps its textures as sub-assets of the GLB that are NOT compressed (glTFast never compresses them, and a sub-asset texture has no TextureImporter an AssetPostprocessor could reach):
    /// at 1024 px that is about 5.6 MB of RGBA32 with mipmaps per texture. This builder takes the GLBs from <see cref="SourceFolder"/> (OUTSIDE Resources, so the GLB and its raw textures are not in the build), and writes into Resources/Baked3D:
    /// one PNG per texture with a TextureImporter set to ASTC (6x6 for buildings at most 1024 px, 8x8 for props at most 512 px, not readable), one Material per texture (the Home's own shader, which BakedHomeModels then replaces anyway), one compressed Mesh asset per mesh, and a PREFAB named like the GLB.
    /// BakedHomeModels keeps loading <c>Resources/Baked3D/&lt;name&gt;</c> unchanged. Editor only; nothing runs at play time. Menu: Myriad of Dragons > Home > Build Baked3D prefabs. Not compiled or run by CR (no Unity Library in cr-440).
    /// </summary>
    public static class Baked3DBuilder
    {
        public const string SourceFolder = "Assets/Baked3DSource/";
        public const string OutputFolder = "Assets/Resources/Baked3D/";
        public const string TextureFolder = OutputFolder + "Textures/", MaterialFolder = OutputFolder + "Materials/", MeshFolder = OutputFolder + "Meshes/";

        // CR-481b: the 3D card figures (static meshes, whole-body motion only): GLBs named by card id in FiguresSource, prefabs in Resources/Baked3D/Figures/<cardId>.prefab
        public const string FiguresSource = SourceFolder + "Figures/", FiguresPremiumSource = SourceFolder + "FiguresPremium/", FiguresOutput = OutputFolder + "Figures/";
        public const string StaticFigureSource = "Assets/BattleFigureSource/static/";
        public static readonly string[] StaticHumanoidFigureIds = { "abyssal_horror_v3", "ancient_dragon_v3", "archer_dragon_v3", "centaur_v3", "castle_lady", "dragon_v3", "dragonling_v3", "fire_worm_v3", "giant_worms_v3", "griffin_v3", "iron_dragon_v3", "ladyinlake", "mountain_harpy_v3", "owl_keeper", "phoenix_v3", "sea_serpent_v3", "snake_archer_v3" };
        public const string FigureTextureFolder = FiguresOutput + "Textures/", FigureMaterialFolder = FiguresOutput + "Materials/", FigureMeshFolder = FiguresOutput + "Meshes/";
        public const int FigureTriangleBudget = 4000;

        public enum Kind { Building, Prop, Figure, Avatar, AvatarProp }      // CR-490: Avatar = the Lady body (ASTC 6x6, 1024, the Animator kept), AvatarProp = her staff (ASTC 6x6, 512, the origin stays at the grip)
        public readonly struct TexturePlan { public readonly TextureImporterFormat Format; public readonly int MaxSize; public TexturePlan(TextureImporterFormat f, int m) { Format = f; MaxSize = m; } }

        /// <summary>Castle, Barracks and Gate are buildings (ASTC 6x6, 1024); everything else (Well, WagonCrates, trees, rocks, stalls) is a prop (ASTC 8x8, 512).</summary>
        public static Kind KindOf(string name) => !string.IsNullOrEmpty(name) && (name.StartsWith("Castle") || HomeModelCatalog.IsTieredName(name)) ? Kind.Building : Kind.Prop;

        public static TexturePlan PlanFor(Kind kind) => kind == Kind.Avatar ? new TexturePlan(TextureImporterFormat.ASTC_6x6, 1024) : kind == Kind.AvatarProp ? new TexturePlan(TextureImporterFormat.ASTC_6x6, 512) : kind == Kind.Building ? new TexturePlan(TextureImporterFormat.ASTC_8x8, 1024) : kind == Kind.Figure ? new TexturePlan(TextureImporterFormat.ASTC_8x8, 256) : new TexturePlan(TextureImporterFormat.ASTC_8x8, 256);

        /// <summary>The import settings of one baked texture for Android (and the default platform): compressed, capped, not readable, with mipmaps (the Home camera zooms out; without mips the roofs shimmer).</summary>
        public static void ApplyImportSettings(TextureImporter ti, Kind kind)
        {
            TexturePlan plan = PlanFor(kind);
            ti.textureType = TextureImporterType.Default; ti.textureShape = TextureImporterShape.Texture2D;
            ti.isReadable = false; ti.mipmapEnabled = true; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.maxTextureSize = plan.MaxSize;
            var android = new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = plan.MaxSize, format = plan.Format, compressionQuality = 50, textureCompression = TextureImporterCompression.Compressed };
            ti.SetPlatformTextureSettings(android);
        }

        /// <summary>Every GLB name in the source folder that BakedHomeModels lists, and the ones that are missing.</summary>
        public static List<string> MissingSources(System.Func<string, bool> exists)
        {
            var missing = new List<string>();
            foreach (string n in BakedHomeModels.BakedNames) if (!exists(SourceFolder + n + ".glb")) missing.Add(SourceFolder + n + ".glb");
            return missing;
        }

        [MenuItem("Myriad of Dragons/Home/Build Baked3D prefabs")]
        public static void BuildFromMenu() { Build(); }

        public static void Build()
        {
            List<string> missing = MissingSources(p => File.Exists(p));
            if (missing.Count > 0) throw new FileNotFoundException("Baked3DBuilder: move the GLBs from Assets/Resources/Baked3D to " + SourceFolder + " first. Missing:\n" + string.Join("\n", missing));
            foreach (string dir in new[] { TextureFolder, MaterialFolder, MeshFolder }) Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            Shader home = Shader.Find(BakedHomeModels.HomeShaderName) ?? Shader.Find("Standard");
            foreach (string name in BakedHomeModels.BakedNames) BuildOne(name, home);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[Baked3D] built " + BakedHomeModels.BakedNames.Length + " prefabs with compressed textures and meshes");
        }

        // ------------------------------------------------------------------ CR-481b: the card figures
        /// <summary>The card ids to bake: the file names (without .glb) of the base GLBs in <see cref="FiguresSource"/>; a "_premium" file is never baked in this pass.</summary>
        public static List<string> FigureNames(System.Collections.Generic.IEnumerable<string> fileNames)
        {
            var names = new List<string>();
            foreach (string f in fileNames)
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (string.IsNullOrEmpty(n) || n.EndsWith("_premium") || !f.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase)) continue;
                names.Add(n);
            }
            names.Sort(System.StringComparer.Ordinal);
            return names;
        }

        /// <summary>How far to move a figure so its pivot sits at the sole: x and z at the centre of its bounds, y at the lowest point.</summary>
        public static Vector3 SoleOffset(Bounds b) => new Vector3(-b.center.x, -b.min.y, -b.center.z);

        [MenuItem("Myriad of Dragons/Battle/Build 3D card figures")]
        public static void BuildFiguresFromMenu() { BuildFigures(); }

        /// <summary>For batch mode: <c>Unity.exe -batchmode -projectPath ... -executeMethod MyriadOfDragons.BattleFigureEditor.Baked3DBuilder.BuildFiguresBatch</c> (no -quit needed: it exits itself, 0 = ok, 1 = failed).</summary>
        public static void BuildFiguresBatch()
        {
            try { int n = BuildFigures(); Debug.Log("[Baked3D] figures batch done: " + n); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[Baked3D] figures batch failed: " + ex); EditorApplication.Exit(1); }
        }

        /// <summary>Bakes every base GLB in Assets/Baked3DSource/Figures into Resources/Baked3D/Figures/&lt;cardId&gt;.prefab. Returns how many were baked.</summary>
        public static int BuildFigures()
        {
            if (!Directory.Exists(FiguresSource)) throw new DirectoryNotFoundException("Baked3DBuilder: " + FiguresSource + " does not exist. Copy the base GLBs of BETA_FIGURES there first.");
            List<string> names = FigureNames(Directory.GetFiles(FiguresSource, "*.glb"));
            foreach (string dir in new[] { FigureTextureFolder, FigureMaterialFolder, FigureMeshFolder }) Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            Shader home = Shader.Find(BakedHomeModels.HomeShaderName) ?? Shader.Find("Standard");
            foreach (string name in names) BuildOne(name, home, FiguresSource, FiguresOutput, FigureTextureFolder, FigureMaterialFolder, FigureMeshFolder, Kind.Figure);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[Baked3D] built " + names.Count + " figure prefabs (ASTC 6x6, 512 px, mesh compression, one material, pivot at the sole)");
            return names.Count;
        }

        /// <summary>Builds non-rigged OBJ figures for BattleFigure3D's transform-motion fallback.</summary>
        public static int BuildStaticHumanoidFigures()
        {
            Directory.CreateDirectory(StaticFigureSource); Directory.CreateDirectory(FigureMaterialFolder);
            AssetDatabase.Refresh();
            Shader shader = Shader.Find(BakedHomeModels.HomeShaderName) ?? Shader.Find("Standard");
            int built = 0;
            foreach (string id in StaticHumanoidFigureIds)
            {
                string sourceId = (id == "fire_worm_v3" || id == "giant_worms_v3") ? id.Substring(0, id.Length - 3) : id;
                string objPath = StaticFigureSource + sourceId + ".obj", texPath = StaticFigureSource + sourceId + "_tex.png";
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (source == null || texture == null) throw new System.InvalidOperationException("Static figure input missing: " + objPath + " and/or " + texPath);
                Material material = new Material(shader) { name = id + "_static", mainTexture = texture };
                string materialPath = FigureMaterialFolder + id + "_static.mat";
                AssetDatabase.DeleteAsset(materialPath); AssetDatabase.CreateAsset(material, materialPath);
                GameObject inst = Object.Instantiate(source); inst.name = id;
                if (id == "iron_dragon_v3") { inst.transform.localScale = Vector3.one * 1.5f; inst.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); }
                try
                {
                    Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0) throw new System.InvalidOperationException("Static figure has no renderer: " + id);
                    Bounds bounds = renderers[0].bounds;
                    foreach (Renderer renderer in renderers) { bounds.Encapsulate(renderer.bounds); renderer.sharedMaterials = new[] { material }; }
                    inst.transform.position += SoleOffset(bounds);
                    string prefabPath = FiguresOutput + id + ".prefab";
                    AssetDatabase.DeleteAsset(prefabPath); PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                    Debug.Log("[STATICFIGURE] " + id + " prefab=" + prefabPath + " material=" + material.name + " texture=" + texture.name);
                    built++;
                }
                finally { Object.DestroyImmediate(inst); }
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); return built;
        }

        /// <summary>Batch entry: Unity -executeMethod MyriadOfDragons.BattleFigureEditor.Baked3DBuilder.BuildStaticHumanoidFiguresBatch.</summary>
        public static void BuildStaticHumanoidFiguresBatch()
        {
            try { Debug.Log("[STATICFIGURE] built=" + BuildStaticHumanoidFigures()); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[STATICFIGURE] failed: " + ex); EditorApplication.Exit(1); }
        }

        private static void BuildOne(string name, Shader home) { BuildOne(name, home, SourceFolder, OutputFolder, TextureFolder, MaterialFolder, MeshFolder, KindOf(name)); }

        internal static void BuildOne(string name, Shader home, string srcFolder, string outFolder, string textureFolder, string materialFolder, string meshFolder, Kind kind, string ext = ".glb", string outName = null)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(srcFolder + name + ext);
            if (src == null) throw new System.InvalidOperationException("Baked3DBuilder: cannot load " + srcFolder + name + ext);
            GameObject inst = Object.Instantiate(src); inst.name = name;
            try
            {
                var textures = new Dictionary<Texture, Texture2D>(); var materials = new Dictionary<Material, Material>(); var meshes = new Dictionary<Mesh, Mesh>();
                int ti = 0, mi = 0;
                foreach (MeshFilter f in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null) continue;
                    if (!meshes.TryGetValue(f.sharedMesh, out Mesh copy))
                    {
                        copy = Object.Instantiate(f.sharedMesh); copy.name = name + "_mesh" + mi++;
                        MeshUtility.Optimize(copy); MeshUtility.SetMeshCompression(copy, ModelImporterMeshCompression.Medium);
                        string mp = meshFolder + copy.name + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(copy, mp);
                        meshes[f.sharedMesh] = copy;
                    }
                    f.sharedMesh = copy;
                }
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] srcMats = r.sharedMaterials; var fresh = new Material[srcMats.Length];
                    for (int i = 0; i < srcMats.Length; i++)
                    {
                        Material sm = srcMats[i]; if (sm == null) continue;
                        if (!materials.TryGetValue(sm, out Material made))
                        {
                            Texture first = FirstTexture(sm);
                            Texture2D tex = null;
                            if (first != null && !textures.TryGetValue(first, out tex)) { tex = ExtractCompressed(first, textureFolder + name + "_tex" + ti++ + ".png", kind); textures[first] = tex; }
                            if (first == null) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(textureFolder + name + "_tex0.png");      // CR-535: a body whose model file carries no texture (the Mixamo-rigged Lady) keeps the texture placed next to its prefab instead of baking a white one
                            made = new Material(home) { name = name + "_mat" + materials.Count };
                            if (tex != null) { made.mainTexture = tex; made.mainTextureScale = sm.mainTextureScale; made.mainTextureOffset = sm.mainTextureOffset; }
                            string matPath = materialFolder + made.name + ".mat"; AssetDatabase.DeleteAsset(matPath); AssetDatabase.CreateAsset(made, matPath);
                            materials[sm] = made;
                        }
                        fresh[i] = made;
                    }
                    r.sharedMaterials = fresh;
                }
                GameObject toSave = inst;
                if (kind == Kind.Figure) toSave = FinishFigure(inst, name, materials);
                else if (kind == Kind.Avatar) toSave = FinishAvatar(inst, outName ?? name);
                string prefab = outFolder + (outName ?? name) + ".prefab"; AssetDatabase.DeleteAsset(prefab);
                PrefabUtility.SaveAsPrefabAsset(toSave, prefab);
                if (toSave != inst) Object.DestroyImmediate(toSave);
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>A figure: no animations, one material, and a root whose pivot is at the sole (the model is a child moved so its feet are at the origin).</summary>
        /// <summary>CR-490: the Lady: the pivot at the sole (x and z at the centre of her bounds, y at her feet) under a root named <paramref name="rootName"/>; her Animator stays.</summary>
        private static GameObject FinishAvatar(GameObject inst, string rootName)
        {
            Renderer[] rs = inst.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) throw new System.InvalidOperationException("Baked3DBuilder: " + rootName + " has no renderer");
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            var root = new GameObject(rootName);
            inst.transform.SetParent(root.transform, false);
            inst.transform.position += SoleOffset(b);
            return root;
        }

        private static GameObject FinishFigure(GameObject inst, string name, Dictionary<Material, Material> made)
        {
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            Material one = null; foreach (Material m in made.Values) { one = m; break; }
            if (one != null)
            {
                if (made.Count > 1) Debug.LogWarning("[Baked3D] " + name + " has " + made.Count + " materials; the figure uses the first (the GLB should be one atlas)");
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true)) { var one3 = new Material[r.sharedMaterials.Length]; for (int i = 0; i < one3.Length; i++) one3[i] = one; r.sharedMaterials = one3; }
            }
            Renderer[] rs = inst.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) throw new System.InvalidOperationException("Baked3DBuilder: " + name + " has no renderer");
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            int tris = 0; foreach (MeshFilter f in inst.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
            if (tris > FigureTriangleBudget) Debug.LogWarning("[Baked3D] " + name + " has " + tris + " triangles (budget " + FigureTriangleBudget + ")");
            var root = new GameObject(name);
            inst.transform.SetParent(root.transform, false);
            inst.transform.position += SoleOffset(b);
            return root;
        }

        private static Texture FirstTexture(Material m)
        {
            if (m.mainTexture != null) return m.mainTexture;
            foreach (string n in m.GetTexturePropertyNames()) { Texture t = m.GetTexture(n); if (t != null) return t; }
            return null;
        }

        /// <summary>Copies a (non-readable) texture through a RenderTexture to a PNG file, imports it with the compressed Android settings and returns the imported asset.</summary>
        private static Texture2D ExtractCompressed(Texture source, string pngPath, Kind kind)
        {
            // CR-535: Graphics.Blit does nothing without a graphics device (Unity -nographics): the RenderTexture is uninitialised memory (0xCD), ReadPixels returns it, and every baked texture became a flat grey (205,205,205) that shows as WHITE in the build (108 files were written that way). Fail loudly instead.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) throw new System.InvalidOperationException("Baked3DBuilder: no graphics device (the editor was started with -nographics): the textures would be baked as flat grey. Start Unity with graphics for this bake.");
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), prev = RenderTexture.active;
            Graphics.Blit(source, rt); RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); copy.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(pngPath, copy.EncodeToPNG()); Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(pngPath); ApplyImportSettings(ti, kind); ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
        }
    }
}
