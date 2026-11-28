using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Idempotent attachment point for the shared interaction-state driver.</summary>
    public static class UIInteractionStateAttachment
    {
        public static InteractionStateController Attach(Button button, UIDesignTokens.FrameTier tier)
        {
            if (button == null) return null;
            var controller = button.GetComponent<InteractionStateController>();
            if (controller == null) controller = button.gameObject.AddComponent<InteractionStateController>();
            controller.Tier = tier;
            return controller;
        }
    }
}
