using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Presentation-only enable/disable for a control whose handler would already do nothing in the
    /// current state. Gates the tap (interactable) and dims the whole control (CanvasGroup alpha) so a
    /// disabled control never looks live. It adds no rule, copy, reward or Save field.
    /// </summary>
    public static class PresentationControlState
    {
        public const float DisabledAlpha = 0.5f;

        public static void Apply(Button button, bool enabled)
        {
            if (button == null) return;
            button.interactable = enabled;
            SetDimmed(button.gameObject, !enabled);
        }

        /// <summary>Dims/undims without touching interactability (a control whose tap is a designed
        /// refusal, e.g. a locked slot, stays tappable but must not look live).</summary>
        public static void SetDimmed(GameObject go, bool dimmed)
        {
            if (go == null) return;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            group.alpha = dimmed ? DisabledAlpha : 1f;
        }

        public static bool IsDimmed(GameObject go)
        {
            if (go == null) return false;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            return group != null && group.alpha < 1f;
        }
    }
}
