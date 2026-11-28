using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>GUI-176 pieces (Settings3DV1) for the compliance screens: the consent card frame, the Steps_Dots_4 progress dots, and a switch whose knob slides. Positions are 1920x1080 top-left px.</summary>
    public static class ComplianceKit
    {
        public const string Kit = "Settings3DV1";
        public static string Fields => Guild3D.FieldsPath(Kit);

        /// <summary>Card_Consent_Frame at width w (native 611 x 203). Returns the frame's rect so callers can place text in its measured title and text windows.</summary>
        public static Rect Card(Transform root, string name, float x, float y, float w)
        {
            float h = w * 203f / 611f;
            Guild3D.Piece(root, name, Kit, "Card_Consent_Frame", x, y, w, h);
            return new Rect(x, y, w, h);
        }

        public static Rect Window(Rect card, string window)
        {
            PlateField f = PlateTextField.Load("Card_Consent_Frame", window, Fields);
            return new Rect(card.x + f.x0 * card.width, card.y + f.y0 * card.height, (f.x1 - f.x0) * card.width, (f.y1 - f.y0) * card.height);
        }

        /// <summary>Steps_Dots_4 (the rail of four idle dots) with Step_Dot_Active laid on dot number <paramref name="step"/> (1 to 4), centred on cx.</summary>
        public static void StepDots(Transform root, int step, float cx, float y, float w)
        {
            float h = w * 82f / 455f;
            float x = cx - w * 0.5f;
            Guild3D.Piece(root, "StepDots", Kit, "Steps_Dots_4", x, y, w, h);
            step = Mathf.Clamp(step, 1, 4);
            if (step != 1)
            {
                PlateField d1 = PlateTextField.Load("Steps_Dots_4", "dot_1", Fields);
                Guild3D.Piece(root, "StepDotIdle1", Kit, "Step_Dot_Idle", x + d1.x0 * w, y + d1.y0 * h, (d1.x1 - d1.x0) * w, (d1.y1 - d1.y0) * h);      // the art lights dot 1 by default
            }
            PlateField d = PlateTextField.Load("Steps_Dots_4", "dot_" + step, Fields);
            Guild3D.Piece(root, "StepDotActive", Kit, "Step_Dot_Active", x + d.x0 * w, y + d.y0 * h, (d.x1 - d.x0) * w, (d.y1 - d.y0) * h);
        }
    }

    /// <summary>A switch from two GUI pieces: Switch_Off_Left (knob left) is the base and Switch_On (knob right) is laid over it. Moving between the states cross-fades the two in about 0.18 s; Reduced Motion: instant.
    /// Plain logic in <see cref="StepToward"/>; Update only supplies time.</summary>
    public sealed class ConsentSwitch : MonoBehaviour
    {
        public const float SlideSeconds = 0.18f;
        private Image _track, _onLayer;
        private float _t, _target;
        private bool _on;
        private Action<bool> _onChanged;

        public bool On => _on;
        /// <summary>0 = fully Off (Switch_Off_Left), 1 = fully On (Switch_On).</summary>
        public float KnobPosition => _t;

        public static ConsentSwitch Create(Transform parent, string name, float x, float y, float w, bool on, Action<bool> onChanged)
        {
            float h = w * 85f / 177f;
            Image track = Guild3D.Piece(parent, name, ComplianceKit.Kit, "Switch_Off_Left", x, y, w, h, true);
            var s = track.gameObject.AddComponent<ConsentSwitch>();
            s._track = track; s._onChanged = onChanged;
            Button b = track.gameObject.AddComponent<Button>(); b.targetGraphic = track; b.onClick.AddListener(s.Toggle);
            UiHitArea.Ensure(b);
            var go = new GameObject("OnLayer", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(track.transform, false);
            s._onLayer = go.GetComponent<Image>(); s._onLayer.sprite = Guild3D.Get(ComplianceKit.Kit, "Switch_On"); s._onLayer.raycastTarget = false;
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            s._on = on; s._t = s._target = on ? 1f : 0f;
            s.Apply();
            return s;
        }

        /// <summary>Pure: moves t toward target by at most delta (both 0..1).</summary>
        public static float StepToward(float t, float target, float delta)
            => t < target ? Mathf.Min(target, t + delta) : Mathf.Max(target, t - delta);

        public void SetOn(bool on, bool animate)
        {
            _on = on; _target = on ? 1f : 0f;
            if (!animate || MotionPolicy.ReduceMotion || !Application.isPlaying) _t = _target;
            Apply();
        }

        public void Toggle() { SetOn(!_on, true); _onChanged?.Invoke(_on); }

        private void Update()
        {
            if (Mathf.Approximately(_t, _target)) return;
            _t = StepToward(_t, _target, Time.unscaledDeltaTime / SlideSeconds);
            Apply();
        }

        private void Apply()
        {
            if (_onLayer == null) return;
            Color c = _onLayer.color; c.a = Mathf.SmoothStep(0f, 1f, _t); _onLayer.color = c;
        }
    }
}
