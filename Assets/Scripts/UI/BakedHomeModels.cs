using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-443 (plan: docs/ANDROID_3D_LOADER_PLAN_2026-10-24.md): where the 3D Home gets its models on Android and in any build that has no <c>Pilot3D</c> folder: BAKED prefabs under <c>Resources/Baked3D</c> (CU-131), instead of GLBs parsed at runtime.
    /// It feeds the SAME seam the Windows dev path feeds, <see cref="PilotModelRuntime.Provider"/>, so the 3D Home, the live castle and the diorama props change nothing. Mid and High tiers only; the Low tier loads nothing and keeps the sprite Home.
    /// A model that is missing is simply absent from the list: the Home already stands a sprite billboard for any building it has no model for, and if NOTHING loads no provider is registered and the whole Home stays the sprite Home.
    /// No glTFast (the Showcase assembly that has it stays Windows-only).
    ///
    /// Shader: the Home rebuilds every building and prop material from the source material's FIRST TEXTURE with <c>MyriadOfDragons/PilotBuilding</c> (a shader under <c>Resources/Shaders</c>, so it is in every build) and its alpha-cut sibling <c>MyriadOfDragons/PilotSway</c> for foliage.
    /// A prefab imported from a GLB references the glTFast shader, which a player build can strip: the material then falls to the error shader and loses its texture list. So this loader gives every baked renderer a new <see cref="HomeShaderName"/> material that carries the baked
    /// base texture and its tiling and offset, before anything else reads it.
    /// </summary>
    public static class BakedHomeModels
    {
        public const string ResourceFolder = "Baked3D";
        /// <summary>The shader the Home's buildings and props already use in every build (Assets/Resources/Shaders/PilotBuilding.shader).</summary>
        public const string HomeShaderName = "MyriadOfDragons/PilotBuilding";

        /// <summary>The prefab names CU-131 delivers under Resources/Baked3D.</summary>
        public static readonly string[] BakedNames = { "Castle_S1", "Castle_S2", "Castle_S3", "Barracks_T1", "Barracks_T2", "Gate_T1", "Gate_T2", "Well", "WagonCrates", "TreeAutumn", "TreeDead",
            "Castle_S4", "Barracks_T3", "Academy_T1", "Storage_T1", "TrainingGrounds_T1", "Quarry_T1", "GuildHall_T1", "Embassy_T1", "Prison_T1", "TreeOfKnowledge_T1", "BannerPole", "TrainingDummy", "pine_1", "rock_1", "rock_2", "rock_3" };      // FR-373: all hero prefabs except Quarry are 3D; MarketStall is dropped

        /// <summary>The name the Home looks a model up by. The pilot picks castles by <c>Castle_S&lt;n&gt;_hero</c> and buildings by name prefix (<c>Barracks</c>, <c>Gate</c>), and treats a name with "tencent" or <c>Castle_S&lt;n&gt;_hero</c> as a clean UV-mapped model;
        /// the props are looked up by their own name. The baked names are mapped to those.</summary>
        public static string CanonicalName(string baked)
        {
            if (string.IsNullOrEmpty(baked)) return baked;
            if (baked.StartsWith("Castle_S")) return baked + "_hero";
            if (HomeModelCatalog.IsTieredName(baked)) return baked + "_tencent_hero";
            return baked;
        }

        /// <summary>
        /// CR-444: among the baked, tiered models of one building (<c>&lt;building&gt;_T&lt;n&gt;_...</c>, e.g. <c>Barracks_T2_tencent_hero</c>) the one for <paramref name="tier"/>: the exact tier, else the nearest LOWER baked tier, else (nothing lower is baked) the lowest tier that is.
        /// Returns null when the building has no tiered model at all (the Windows <c>Pilot3D</c> models, and any building the baked set does not cover): the caller then keeps the existing triangle-budget pick, so that path is unchanged.
        /// </summary>
        public static GameObject PickByTier(IEnumerable<GameObject> models, string building, int tier)
        {
            if (models == null || string.IsNullOrEmpty(building)) return null;
            var rx = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(building) + "_T(\\d+)_");
            GameObject exact = null, lower = null, lowest = null; int lowerTier = int.MinValue, lowestTier = int.MaxValue;
            foreach (GameObject m in models)
            {
                if (m == null) continue;
                System.Text.RegularExpressions.Match mt = rx.Match(m.name); if (!mt.Success) continue;
                int t = int.Parse(mt.Groups[1].Value);
                if (t == tier) exact = m;
                else if (t < tier && t > lowerTier) { lower = m; lowerTier = t; }
                if (t < lowestTier) { lowest = m; lowestTier = t; }
            }
            return exact != null ? exact : lower != null ? lower : lowest;
        }

        /// <summary>Mid and High load the baked models; Low never does.</summary>
        public static bool TierLoads(DeviceTier tier) => tier != DeviceTier.Low;

        /// <summary>
        /// Builds the template list: one inactive instance per baked prefab that exists (<paramref name="load"/> returns null for a missing one), renamed to its <see cref="CanonicalName"/>, parented to <paramref name="holder"/> (an inactive object).
        /// Returns null when the tier does not load (<paramref name="load"/> is never called) or nothing was found. <paramref name="missing"/> lists the baked names that were not there.
        /// </summary>
        public static GameObject[] BuildTemplates(Func<string, GameObject> load, DeviceTier tier, Transform holder, out string[] missing)
        {
            var gone = new List<string>();
            missing = gone.ToArray();
            if (load == null || !TierLoads(tier)) return null;
            var made = new List<GameObject>();
            Shader home = Shader.Find(HomeShaderName);
            foreach (string name in BakedNames)
            {
                GameObject src = load(name);
                if (src == null) { gone.Add(name); continue; }
                GameObject inst = UnityEngine.Object.Instantiate(src, holder);
                inst.name = CanonicalName(name);
                ApplyHomeMaterials(inst, home);
                made.Add(inst);
            }
            missing = gone.ToArray();
            return made.Count > 0 ? made.ToArray() : null;
        }

        /// <summary>Replaces every renderer material with a <see cref="HomeShaderName"/> material that keeps the baked base texture and its tiling and offset. A null shader (a stripped or renamed one) leaves the materials as they are.</summary>
        public static void ApplyHomeMaterials(GameObject model, Shader home)
        {
            if (model == null || home == null) return;
            var cache = new Dictionary<Material, Material>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] src = r.sharedMaterials; var fresh = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    Material m = src[i];
                    if (m == null) { fresh[i] = null; continue; }
                    if (!cache.TryGetValue(m, out Material made))
                    {
                        made = new Material(home) { name = m.name };
                        Texture t = FirstTexture(m);
                        if (t != null) { made.mainTexture = t; made.mainTextureScale = m.mainTextureScale; made.mainTextureOffset = m.mainTextureOffset; }
                        else made.mainTexture = EmpireWorldPilot.FallbackStoneTexture();      // CR-507: a baked material with no texture is weathered stone, not white
                        cache[m] = made;
                    }
                    fresh[i] = made;
                }
                r.sharedMaterials = fresh;
            }
        }

        private static Texture FirstTexture(Material m)
        {
            Texture main = m.mainTexture; if (main != null) return main;
            foreach (string n in m.GetTexturePropertyNames()) { Texture t = m.GetTexture(n); if (t != null) return t; }
            return null;
        }

        /// <summary>Registers the templates as the Home's model source unless another provider (the Windows dev loader with a Pilot3D folder) already did. Returns whether it registered.</summary>
        public static bool Register(GameObject[] templates)
        {
            if (templates == null || templates.Length == 0 || PilotModelRuntime.Provider != null) return false;
            PilotModelRuntime.Provider = () => templates;
            return true;
        }

        private static GameObject _holder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Auto()
        {
            if (PilotModelRuntime.Provider != null || _holder != null) return;      // the Windows dev loader (Pilot3D folder) won, or this already ran
            DeviceTier tier = DeviceTiers.Current;
            if (!TierLoads(tier)) return;
            var go = new GameObject("BakedHomeModelTemplates"); go.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(go); _holder = go;
            GameObject[] templates = BuildTemplates(n => Resources.Load<GameObject>(ResourceFolder + "/" + n), tier, go.transform, out string[] missing);
            if (templates == null) { UnityEngine.Object.Destroy(go); _holder = null; Debug.Log("[BakedHomeModels] no baked models under Resources/" + ResourceFolder + ": the sprite Home stays"); return; }
            Register(templates);
            Debug.Log("[BakedHomeModels] " + templates.Length + " baked models" + (missing.Length > 0 ? ", missing: " + string.Join(", ", missing) : string.Empty));
        }
    }
}
