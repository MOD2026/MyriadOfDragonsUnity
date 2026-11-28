using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Discards a UI branch that a presenter is about to replace. In Play Mode <c>Destroy()</c> only lands at the
    /// end of the frame, so until then the old branch is still live: layout groups count it, it keeps its raycast
    /// targets, and <c>Transform.Find(name)</c> can return it instead of its replacement. Discard hides it and
    /// renames it out of the way first, so the replacement is the only branch of that name for the rest of the frame.
    /// Edit Mode has no deferred destroy, so it uses DestroyImmediate as the project's own rule requires.
    /// </summary>
    public static class TransientUiDestroy
    {
        public static string ClosingSuffix => " (closing)";

        /// <summary>CR-503a: Destroy in Play Mode (optionally after <paramref name="delay"/> seconds), DestroyImmediate in Edit Mode, where Destroy logs "Destroy may not be called from edit mode". For any Object (a component, a RenderTexture, a GameObject) that code reachable from an EditMode test releases.</summary>
        public static void Now(Object o, float delay = 0f)
        {
            if (o == null) return;
            if (Application.isPlaying) { if (delay > 0f) Object.Destroy(o, delay); else Object.Destroy(o); }
            else Object.DestroyImmediate(o);
        }

        public static void Discard(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying)
            {
                go.SetActive(false);
                go.name += ClosingSuffix;
                Object.Destroy(go);
            }
            else
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
