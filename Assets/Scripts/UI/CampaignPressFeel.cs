using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-76.1: the press feel of the Campaign ENTER button. The kit's Pressed piece is nearly identical to Normal, so a press also darkens the plate and moves the plate and its label down a few px.
    /// The offset and tint are pure functions (<see cref="Offset"/>, <see cref="Tint"/>) so they can be checked without a pointer.</summary>
    public sealed class CampaignPressFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float PressOffsetPx = 3f;
        public const float PressTint = 0.78f;

        public Image Plate;
        public RectTransform Label;
        private Vector2 _plateHome, _labelHome;
        private bool _down, _homeSaved;

        public static Vector2 Offset(bool down) => down ? new Vector2(0f, -PressOffsetPx) : Vector2.zero;
        public static Color Tint(bool down, bool interactable) => interactable ? (down ? new Color(PressTint, PressTint, PressTint, 1f) : Color.white) : new Color(0.55f, 0.55f, 0.58f, 1f);

        private void Save()
        {
            if (_homeSaved) return;
            _homeSaved = true;
            if (Plate != null) _plateHome = Plate.rectTransform.anchoredPosition;
            if (Label != null) _labelHome = Label.anchoredPosition;
        }

        public void Apply(bool down)
        {
            Save();
            _down = down;
            Button b = GetComponent<Button>();
            bool on = b == null || b.interactable;
            if (Plate != null) { Plate.rectTransform.anchoredPosition = _plateHome + Offset(down && on); Plate.color = Tint(down && on, on); }
            if (Label != null) Label.anchoredPosition = _labelHome + Offset(down && on);
        }

        public void OnPointerDown(PointerEventData e) => Apply(true);
        public void OnPointerUp(PointerEventData e) => Apply(false);
        public void OnPointerExit(PointerEventData e) { if (_down) Apply(false); }
        private void OnDisable() { if (_down) Apply(false); }
    }
}
