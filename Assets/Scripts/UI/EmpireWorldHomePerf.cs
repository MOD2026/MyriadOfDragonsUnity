using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-409: the performance budget of the 3D Home on a mid-range Android phone, as plain rules (no Unity objects except the stats counter):
    /// real-time shadows from at most ONE building on Mid (the player's castle), the rest a soft blob shadow quad; Low never shows the world (it keeps the sprite Home);
    /// the level-of-detail model (&lt;Building&gt;_lod1) takes over beyond a camera distance, with a hysteresis band so a building never flickers between the two.
    /// </summary>
    public static class HomePerf
    {
        /// <summary>How many buildings may cast real-time shadows: all on High, one (the player's castle) on Mid, none on Low.</summary>
        public static int ShadowCasterBudget(DeviceTier t) { int c = DeviceTiers.ShadowCasters(t); return c < 0 ? int.MaxValue : c; }      // CR-1605: from Config/device_tiers.json (High all, Mid the Castle, Lite and Low none)

        /// <summary>Whether the building at <paramref name="index"/> in the draw order casts a real-time shadow: the budget goes to the castle first, then the rest in order.</summary>
        public static bool CastsRealShadow(DeviceTier t, bool isPlayersCastle, int orderedIndexAmongNonCastles)
        {
            int budget = ShadowCasterBudget(t);
            if (budget == int.MaxValue) return true;
            if (budget <= 0) return false;
            return isPlayersCastle || orderedIndexAmongNonCastles < budget - 1;
        }

        /// <summary>Camera distance (world units) beyond which a building swaps to its _lod1 model. The pilot camera is 50 to 70 units away: the far half of the zoom range uses the light model.</summary>
        public const float LodDistance = 60f, LodHysteresis = 3f;

        /// <summary>The LOD to show: lod1 beyond the threshold, hero inside it, and the current choice kept inside the hysteresis band.</summary>
        public static bool UseLod1(float cameraDistance, bool currentlyLod1, bool lodAvailable)
        {
            if (!lodAvailable) return false;
            if (currentlyLod1) return cameraDistance > LodDistance - LodHysteresis;
            return cameraDistance > LodDistance + LodHysteresis;
        }

        public static bool IsLodName(string modelName) => !string.IsNullOrEmpty(modelName) && modelName.ToLowerInvariant().Contains("_lod1");

        /// <summary>The _lod1 model that goes with a hero model of a building (same building prefix, "_lod1" in its name), or null.</summary>
        public static GameObject FindLodFor(IEnumerable<GameObject> models, string building)
        {
            foreach (GameObject m in models) if (m != null && m.name.StartsWith(building) && IsLodName(m.name)) return m;
            return null;
        }

        /// <summary>Triangles of a renderer's mesh (all sub-meshes) without copying it.</summary>
        public static int Triangles(MeshFilter mf)
        {
            Mesh m = mf != null ? mf.sharedMesh : null; if (m == null) return 0;
            int n = 0; for (int s = 0; s < m.subMeshCount; s++) n += (int)(m.GetIndexCount(s) / 3u);
            return n;
        }
    }

    /// <summary>The debug counter shown in the five-tap overlay: triangles of the building meshes drawn and shadow casters shown in the 3D Home. Zero when the world is not up.</summary>
    public static class HomePerfStats
    {
        public static int Triangles, ShadowCasters, Buildings, Lod1;

        public static void Reset() { Triangles = 0; ShadowCasters = 0; Buildings = 0; Lod1 = 0; }
        public static bool Active => Buildings > 0;

        /// <summary>The overlay suffix ("" when the world is not up): "  Tris 123456  Casters 1  Lod1 2/3".</summary>
        public static string Suffix() => Active ? "   Tris " + Triangles + "   Casters " + ShadowCasters + "   Lod1 " + Lod1 + "/" + Buildings : string.Empty;
    }
}
