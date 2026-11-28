using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-493: <c>StaticBatchingUtility.Combine</c> can crash Unity natively (a try/catch cannot stop that): it did in the EditMode full-suite run, where no player loop is running and meshes can be unreadable. The Home combines its props only when it is safe:
    /// the game is playing, there are at least two meshes to merge, and every one of them is readable. The player build, where all three hold, behaves exactly as before.
    /// </summary>
    public static class StaticBatchGuard
    {
        /// <summary>The plain rule. <paramref name="reason"/> says why it is not safe (empty when it is).</summary>
        public static bool ShouldCombine(bool isPlaying, int meshCount, int unreadableMeshes, out string reason)
        {
            reason = string.Empty;
            if (!isPlaying) { reason = "not playing"; return false; }
            if (meshCount < 2) { reason = "fewer than two meshes (" + meshCount + ")"; return false; }
            if (unreadableMeshes > 0) { reason = unreadableMeshes + " unreadable mesh(es)"; return false; }
            return true;
        }

        /// <summary>Combines the static meshes under <paramref name="root"/> when it is safe; otherwise logs one line and does nothing. Returns whether it combined.</summary>
        public static bool TryCombine(GameObject root, string label)
        {
            if (root == null) return false;
            int meshes = 0, unreadable = 0;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f == null || f.sharedMesh == null) continue;
                meshes++; if (!f.sharedMesh.isReadable) unreadable++;
            }
            if (!ShouldCombine(Application.isPlaying, meshes, unreadable, out string reason)) { Debug.Log("[StaticBatch] " + label + ": Combine skipped (" + reason + ")"); return false; }
            try { StaticBatchingUtility.Combine(root); return true; } catch (System.Exception) { return false; }
        }
    }
}
