using System.Collections.Generic;
using System.IO;
using System.Text;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.EditorTools
{
    /// <summary>
    /// CR-1639 (P1639 item 3): bakes LOD1 (about 8000 triangles) and LOD2 (about 3000) mesh assets for each of the 16 baked building prefabs under Resources/Baked3D, from their existing meshes (<see cref="MeshClusterSimplifier"/>). Output:
    /// <c>Resources/Baked3D/Meshes/&lt;prefab&gt;_lod1.asset</c> and <c>_lod2.asset</c> (single submesh, positions, normals, one UV set, 16 bit indices) and a report <c>docs/BUILDING_LOD_BAKE_REPORT.txt</c> with the real counts.
    /// Run it from the menu <i>MoD / Bake building LODs</i>, or in batch mode with <c>-executeMethod MyriadOfDragons.EditorTools.BuildingLodBake.BakeAll</c>. It only writes new assets: the prefabs and the Home are untouched.
    /// </summary>
    public static class BuildingLodBake
    {
        public static readonly string[] Prefabs =
        {
            "Castle_S1", "Castle_S2", "Castle_S3", "Castle_S4", "Barracks_T1", "Barracks_T2", "Barracks_T3", "Gate_T1", "Gate_T2",
            "Academy_T1", "Embassy_T1", "GuildHall_T1", "Prison_T1", "Quarry_T1", "Storage_T1", "TrainingGrounds_T1", "TreeOfKnowledge_T1",
        };
        public const int Lod1Triangles = 8000, Lod2Triangles = 3000;
        private const string Folder = "Assets/Resources/Baked3D";

        [MenuItem("MoD/Bake building LODs")]
        public static void BakeAll()
        {
            var sb = new StringBuilder("CR-1639 building LOD bake (vertex clustering; targets " + Lod1Triangles + " / " + Lod2Triangles + " triangles)\n");
            int done = 0;
            foreach (string name in Prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".prefab");
                MeshFilter mf = prefab != null ? prefab.GetComponent<MeshFilter>() : null;
                Mesh src = mf != null ? mf.sharedMesh : null;
                if (src == null) { sb.AppendLine(name + ": no mesh (skipped)"); continue; }
                Vector3[] pos = src.vertices, nrm = src.normals; Vector2[] uv = src.uv; int[] tris = src.triangles;
                sb.Append(name).Append(": source ").Append(tris.Length / 3).Append(" tris ").Append(pos.Length).Append(" verts");
                foreach (var (target, suffix) in new[] { (Lod1Triangles, "_lod1"), (Lod2Triangles, "_lod2") })
                {
                    MeshClusterSimplifier.Result r = MeshClusterSimplifier.ToTarget(pos, nrm, uv, tris, target);
                    var m = new Mesh { name = name + suffix };
                    if (r.Positions.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    m.vertices = r.Positions; m.normals = r.Normals; m.uv = r.Uvs; m.triangles = r.Triangles; m.RecalculateBounds();
                    string path = Folder + "/Meshes/" + name + suffix + ".asset";
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(m, path);
                    sb.Append(" | ").Append(suffix).Append(' ').Append(r.TriangleCount).Append(" tris ").Append(r.Positions.Length).Append(" verts cell ").Append(r.Cell.ToString("0.0000"));
                }
                sb.AppendLine(); done++;
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            sb.AppendLine("baked " + done + " of " + Prefabs.Length);
            string report = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "BUILDING_LOD_BAKE_REPORT.txt"));
            File.WriteAllText(report, sb.ToString());
            Debug.Log("[LODBAKE] " + sb.ToString().Replace("\n", " ; ") + " report=" + report);
        }
    }
}
