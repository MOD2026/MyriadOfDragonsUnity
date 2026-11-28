using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Binds the finished, guide-free cinematic backdrops from UI_BETA Runtime_Reexport_0920 to the
    /// metagame presenters that own them (Empire Expedition, Memory Expedition, Solo Circuit,
    /// Tactical Puzzle, Permit Week Key, Startup). Art only: nothing here adds copy, controls,
    /// mechanics, Save or economy behavior. Both layers are non-raycast; every control stays a
    /// presenter-owned sibling drawn above them.
    ///
    /// Reduced motion selects the "_ReducedMotion" raster when one is imported and otherwise the
    /// same master (the supplied static rasters are byte-identical to their masters, so only the
    /// selection rule is carried, not a duplicate file).
    /// </summary>
    public static class RuntimeBackdropLibrary
    {
        public const string AtmosphereLayerName = "RuntimeAtmosphere";

        /// <summary>
        /// Whether the supplied "Atmosphere_Overlay" rasters are drawn over the finished backdrops. They are
        /// NOT: all six packaged overlays are byte-identical - one flat grey studio gradient with a hard
        /// horizon band at y=720, not per-surface atmosphere - and stacked on a finished scene they wash it
        /// out and draw a visible seam across the screen (measured by rendering Memory, Solo, Empire Expedition
        /// and Permit). The finished backdrops are complete scenes on their own. The overlay files stay
        /// imported and <see cref="OverlayPath"/> stays valid, so a genuinely per-surface overlay can be
        /// switched on later by flipping this constant (and the tests that pin it).
        /// </summary>
        public const bool BindAtmosphereOverlay = false;
        public const string BackdropLayerName = "RuntimeBackdrop";

        public static string MasterPath(string folder, string surface) =>
            $"UI/{folder}/Runtime/{surface}_Finished_Backdrop_1920x1080";

        // "_ReducedMotion" is inserted before the trailing "_1920x1080", matching every packaged reduced-motion
        // filename ("<Surface>_Finished_Backdrop_ReducedMotion_1920x1080"), not appended after it. A plain suffix
        // append would silently never match any real RM asset - harmless while every RM raster was byte-identical
        // to its master (the fallback masked it), but wrong the moment a surface ships a genuinely different one.
        public static string ReducedMotionPath(string folder, string surface) =>
            InsertReducedMotion(MasterPath(folder, surface));

        private static string InsertReducedMotion(string path) =>
            path.EndsWith("_1920x1080") ? path.Substring(0, path.Length - "_1920x1080".Length) + "_ReducedMotion_1920x1080"
                                         : path + "_ReducedMotion";

        public static string OverlayPath(string folder, string surface) =>
            $"UI/{folder}/Runtime/{surface}_Atmosphere_Overlay_RGBA_1920x1080";

        /// <summary>Pure selection rule: paths to try, in order, for the current motion setting.</summary>
        public static string[] ResolveBackdropPaths(string folder, string surface, bool reduceMotion) =>
            reduceMotion
                ? new[] { ReducedMotionPath(folder, surface), MasterPath(folder, surface) }
                : new[] { MasterPath(folder, surface) };

        /// <summary>Paths for the owner-approved "<Surface>_Backdrop_Normal_1920x1080" / "_ReducedMotion_1920x1080"
        /// packages (GUILD and FEATURES, 2026-10-04): reduced motion tries its own raster first, then the Normal master
        /// (the approved pairs are byte-identical, so only the Normal master is imported).</summary>
        public static string[] ResolveApprovedBackdropPaths(string folder, string surface, bool reduceMotion)
        {
            string normal = $"UI/{folder}/Runtime/{surface}_Backdrop_Normal_1920x1080";
            string reduced = $"UI/{folder}/Runtime/{surface}_Backdrop_ReducedMotion_1920x1080";
            return reduceMotion ? new[] { reduced, normal } : new[] { normal };
        }

        public static Sprite LoadApprovedBackdrop(string folder, string surface) =>
            LoadFirst(ResolveApprovedBackdropPaths(folder, surface, MotionPolicy.ReduceMotion));

        /// <summary>Binds an approved backdrop onto an existing opaque full-screen background. Returns false - and leaves the
        /// presenter's existing art untouched - when that approved backdrop is not imported. Non-raycast; no overlay.</summary>
        public static bool TryBindApprovedBackdrop(Image background, string folder, string surface)
        {
            if (background == null) return false;
            Sprite sprite = LoadApprovedBackdrop(folder, surface);
            if (sprite == null) return false;
            background.sprite = sprite;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = Color.white;
            background.raycastTarget = false;
            return true;
        }

        public static Sprite LoadBackdrop(string folder, string surface, string backdropName = null)
        {
            if (backdropName == null)
                return LoadFirst(ResolveBackdropPaths(folder, surface, MotionPolicy.ReduceMotion));

            // Packages whose file names do not follow "<Surface>_Finished_Backdrop_1920x1080" name the
            // backdrop explicitly; the same reduced-motion-first rule applies.
            string master = $"UI/{folder}/Runtime/{backdropName}";
            return LoadFirst(MotionPolicy.ReduceMotion
                ? new[] { InsertReducedMotion(master), master }
                : new[] { master });
        }

        private static Sprite LoadFirst(string[] paths)
        {
            foreach (string path in paths)
            {
                Sprite sprite = Resources.Load<Sprite>(path);
                if (sprite != null) return sprite;
            }

            return null;
        }

        /// <summary>
        /// Replaces an existing opaque full-screen background's art with the finished backdrop when it
        /// is imported (otherwise leaves the presenter's existing art untouched), and inserts the
        /// non-raycast atmosphere overlay immediately above it when <see cref="BindAtmosphereOverlay"/> is on.
        /// Returns true when the new art bound.
        /// </summary>
        public static bool TryBindOpaqueBackground(Image background, string folder, string surface,
            string backdropName = null, string overlayName = null, string overlayReducedMotionName = null, float overlayAlpha = 1f)
        {
            if (background == null) return false;
            Sprite sprite = LoadBackdrop(folder, surface, backdropName);
            if (sprite == null) return false;

            background.sprite = sprite;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = Color.white;
            background.raycastTarget = false;
            AddAtmosphere(background.transform.parent, folder, surface, background.transform.GetSiblingIndex() + 1,
                overlayName, overlayReducedMotionName, overlayAlpha);
            return true;
        }

        /// <summary>
        /// For presenters whose approved shell is a transparent FRAME (Memory Expedition): the finished
        /// backdrop is inserted BEHIND that frame, so the existing shell art is neither replaced nor
        /// duplicated. The atmosphere overlay sits between the backdrop and the frame.
        /// </summary>
        public static bool TryInsertBehind(Transform canvasRoot, Transform frame, string folder, string surface,
            string backdropName = null, string overlayName = null, string overlayReducedMotionName = null, float overlayAlpha = 1f)
        {
            if (canvasRoot == null || frame == null) return false;
            Sprite sprite = LoadBackdrop(folder, surface, backdropName);
            if (sprite == null) return false;

            int index = frame.GetSiblingIndex();
            GameObject go = new GameObject(BackdropLayerName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            UISharedFoundation.StretchFull(go.GetComponent<RectTransform>());
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.color = Color.white;
            img.raycastTarget = false;
            go.transform.SetSiblingIndex(index);
            AddAtmosphere(canvasRoot, folder, surface, index + 1, overlayName, overlayReducedMotionName, overlayAlpha);
            return true;
        }

        private static void AddAtmosphere(Transform parent, string folder, string surface, int siblingIndex,
            string overlayName = null, string overlayReducedMotionName = null, float overlayAlpha = 1f)
        {
            Sprite overlay = null;
            if (overlayName == null)
            {
                // The default (Reexport 0920) atmosphere follows the canonical BindAtmosphereOverlay switch.
                if (!BindAtmosphereOverlay) return;
                overlay = Resources.Load<Sprite>(OverlayPath(folder, surface));
            }
            else
            {
                // Explicit overlay names are accepted per-surface packages (Startup v2 contrast, gap-fill
                // atmospheres), not the grey studio-gradient; reduced motion prefers the static equivalent.
                if (MotionPolicy.ReduceMotion && overlayReducedMotionName != null)
                    overlay = Resources.Load<Sprite>($"UI/{folder}/Runtime/{overlayReducedMotionName}");
                if (overlay == null) overlay = Resources.Load<Sprite>($"UI/{folder}/Runtime/{overlayName}");
            }
            if (overlay == null || parent == null) return;

            GameObject go = new GameObject(AtmosphereLayerName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull(go.GetComponent<RectTransform>());
            Image img = go.GetComponent<Image>();
            img.sprite = overlay;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.color = new Color(1f, 1f, 1f, overlayAlpha);
            img.raycastTarget = false;
            go.transform.SetSiblingIndex(siblingIndex);
        }
    }
}
