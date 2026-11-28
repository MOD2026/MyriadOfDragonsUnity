using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1639 (P1639 item 3): a mesh simplifier for the building LODs, plain arrays in and out (no scene, testable). Vertex clustering: the positions are snapped into cubic cells of a given size, vertices that share a cell AND the same UV cell are merged (their position, normal and UV
    /// averaged), triangles that collapse or repeat are dropped. <see cref="ToTarget"/> searches the cell size so the triangle count lands on a target. The UV cell keeps vertices of different texture islands apart, so a seam is not smeared across the atlas.
    /// It blunts fine detail (thin spires, rails) before large forms: judge each LOD on a frame.
    /// </summary>
    public static class MeshClusterSimplifier
    {
        public struct Result { public Vector3[] Positions, Normals; public Vector2[] Uvs; public int[] Triangles; public float Cell; public int TriangleCount => Triangles != null ? Triangles.Length / 3 : 0; }

        public const float DefaultUvCell = 0.04f;

        public static Result Simplify(Vector3[] pos, Vector3[] nrm, Vector2[] uv, int[] tris, float cell, float uvCell = DefaultUvCell)
        {
            int n = pos.Length; var map = new Dictionary<long, int>(n); var remap = new int[n];
            var sumP = new List<Vector3>(); var sumN = new List<Vector3>(); var sumU = new List<Vector2>(); var count = new List<int>();
            float inv = 1f / Mathf.Max(1e-6f, cell), uinv = 1f / Mathf.Max(1e-6f, uvCell);
            for (int i = 0; i < n; i++)
            {
                long kx = Mathf.FloorToInt(pos[i].x * inv) & 0x3FF, ky = Mathf.FloorToInt(pos[i].y * inv) & 0x3FF, kz = Mathf.FloorToInt(pos[i].z * inv) & 0x3FF;
                long ku = (uv != null && i < uv.Length ? Mathf.FloorToInt(uv[i].x * uinv) : 0) & 0x3FF, kv = (uv != null && i < uv.Length ? Mathf.FloorToInt(uv[i].y * uinv) : 0) & 0x3FF;
                long key = (((kx * 1024 + ky) * 1024 + kz) * 1024 + ku) * 1024 + kv;      // 50 bits
                if (!map.TryGetValue(key, out int c))
                {
                    c = sumP.Count; map[key] = c; sumP.Add(Vector3.zero); sumN.Add(Vector3.zero); sumU.Add(Vector2.zero); count.Add(0);
                }
                remap[i] = c; sumP[c] += pos[i]; if (nrm != null && i < nrm.Length) sumN[c] += nrm[i]; if (uv != null && i < uv.Length) sumU[c] += uv[i]; count[c]++;
            }
            var seen = new HashSet<long>(); var outT = new List<int>(tris.Length / 2);
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = remap[tris[t]], b = remap[tris[t + 1]], c = remap[tris[t + 2]];
                if (a == b || b == c || a == c) continue;
                int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)), mid = a + b + c - lo - hi;
                if (!seen.Add(((long)lo << 42) | ((long)mid << 21) | (long)hi)) continue;
                outT.Add(a); outT.Add(b); outT.Add(c);
            }
            // keep only the clusters that a surviving triangle uses
            var used = new int[sumP.Count]; for (int i = 0; i < used.Length; i++) used[i] = -1;
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>();
            for (int i = 0; i < outT.Count; i++)
            {
                int c = outT[i];
                if (used[c] < 0) { used[c] = P.Count; float k = 1f / count[c]; P.Add(sumP[c] * k); Vector3 nn = sumN[c]; N.Add(nn.sqrMagnitude > 1e-8f ? nn.normalized : Vector3.up); U.Add(sumU[c] * k); }
                outT[i] = used[c];
            }
            return new Result { Positions = P.ToArray(), Normals = N.ToArray(), Uvs = U.ToArray(), Triangles = outT.ToArray(), Cell = cell };
        }

        /// <summary>Searches the cell size (geometric bisection) so the triangle count lands as near <paramref name="targetTriangles"/> as it can in <paramref name="iterations"/> steps.</summary>
        public static Result ToTarget(Vector3[] pos, Vector3[] nrm, Vector2[] uv, int[] tris, int targetTriangles, int iterations = 18)
        {
            float lo = 0.0005f, hi = 0.2f; Result best = default; bool have = false;
            for (int it = 0; it < iterations; it++)
            {
                float mid = Mathf.Sqrt(lo * hi);
                Result r = Simplify(pos, nrm, uv, tris, mid);
                if (!have || Mathf.Abs(r.TriangleCount - targetTriangles) < Mathf.Abs(best.TriangleCount - targetTriangles)) { best = r; have = true; }
                if (r.TriangleCount > targetTriangles) lo = mid; else hi = mid;
            }
            return best;
        }
    }
}
