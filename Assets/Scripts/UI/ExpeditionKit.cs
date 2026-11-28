using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The approved EXPEDITION_RUNTIME backdrops and EXPEDITION_SELECTION shells (Assets/Resources/UI/ExpeditionKit), used unchanged for Memory
    /// Expedition, Empire Expedition and Cargo Mission. The Normal or ReducedMotion variant follows MotionPolicy.ReduceMotion. The selection shell is a
    /// transparent 1920x1080 frame (arched windows, title bar, bottom bar) laid over the clean backdrop; the windows' interior rects are measured
    /// from its alpha channel (see the per-screen constants).</summary>
    public static class ExpeditionKit
    {
        public const string Folder = "UI/ExpeditionKit/";
        public const string MemoryBackdrop = "MemoryExpedition_CleanBackdrop", EmpireBackdrop = "EmpireExpedition_Backdrop", CargoBackdrop = "CargoMission_Backdrop";
        public const string MemoryShell = "MemoryExpedition", EmpireShell = "EmpireExpedition", CargoShell = "CargoMission";

        private static string Suffix => MotionPolicy.ReduceMotion ? "ReducedMotion" : "Normal";

        public static Sprite Backdrop(string stem) => Resources.Load<Sprite>(Folder + stem + "_" + Suffix + "_1920x1080");
        public static Sprite Shell(string stem) => Resources.Load<Sprite>(Folder + stem + "_SelectionShell_" + Suffix + "_1920x1080");

        private static Image Layer(Transform canvas, string name, Sprite sprite, int siblingIndex)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull((RectTransform)go.transform);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            if (sprite == null) img.color = Color.clear;
            go.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, canvas.childCount - 1));
            return img;
        }

        /// <summary>Adds the clean backdrop and (when <paramref name="withShell"/>) its selection shell as full-screen, non-raycast layers starting at
        /// <paramref name="firstSibling"/> (so they sit above anything before that index and under everything built after). False when the backdrop
        /// piece could not be loaded (the caller keeps its existing backdrop).</summary>
        public static bool AddFullScreen(Transform canvas, string backdropStem, string shellStem, int firstSibling, bool withShell = true)
        {
            if (canvas == null) return false;
            Sprite back = Backdrop(backdropStem);
            if (back == null) return false;
            Layer(canvas, "ExpeditionBackdrop", back, firstSibling);
            if (withShell) Layer(canvas, "ExpeditionShell", Shell(shellStem), firstSibling + 1);
            return true;
        }

        /// <summary>A rect given in the kit's 1920x1080 pixels (top-left origin) as normalised anchors of a full-screen parent.</summary>
        public static Rect Norm(float x, float y, float w, float h) =>
            Rect.MinMaxRect(x / 1920f, 1f - (y + h) / 1080f, (x + w) / 1920f, 1f - y / 1080f);
    }
}
