using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-211 (9): the small set of LoginOnboarding3DV1 pieces the four account modals share (Age screen, Link account, Delete account flow, Report and Block): the framed panel, the primary
    /// button with its disabled plate, the input field, the checkbox and the OR rule. Positions are 1920x1080 top-left px; every text sits in the piece's measured field.</summary>
    public static class Login3D
    {
        public const string Kit = "LoginOnboarding3DV1";
        public static readonly Color Gold = new Color(0.96f, 0.80f, 0.42f), Ivory = new Color(0.96f, 0.92f, 0.82f), Dim = new Color(0.80f, 0.78f, 0.70f), Red = new Color(1f, 0.45f, 0.40f);

        public const float FrameAspect = 886f / 861f;

        /// <summary>The Frame_Panel at (x, y) of width w; h defaults to the piece's own aspect.</summary>
        public static Image Frame(Transform parent, string name, float x, float y, float w, float h = 0f)
            => Guild3D.Piece(parent, name, Kit, "Frame_Panel", x, y, w, h > 0f ? h : w * FrameAspect);

        /// <summary>The measured content window of a Frame_Panel placed at (x, y, w, h).</summary>
        public static Rect FrameContent(float x, float y, float w, float h)
        {
            PlateField f = PlateTextField.Load("Frame_Panel", "content", Guild3D.FieldsPath(Kit));
            return new Rect(x + f.x0 * w, y + f.y0 * h, (f.x1 - f.x0) * w, (f.y1 - f.y0) * h);
        }

        /// <summary>The usable window of a Frame_Panel at (x, y, w, h): the measured content window minus the winged crests at its top and bottom (about 25 percent to 78 percent of the height, 15 to 85 percent of the width).</summary>
        public static Rect Usable(float x, float y, float w, float h) => new Rect(x + 0.19f * w, y + 0.25f * h, 0.62f * w, 0.53f * h);

        public static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            Text t = Guild3D.Label(parent, name, text, x, y, w, h, Mathf.Max(24, size), color, bold, anchor);      // CR-211 (13): modal copy is 24 px and fits down to 22, never smaller
            t.resizeTextMinSize = 22; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>A title bar: Header_Primary with its label in the measured field.</summary>
        public static Image Header(Transform parent, string name, string label, float x, float y, float w)
        {
            Image bar = Guild3D.Piece(parent, name, Kit, "Header_Primary", x, y, w, w * 190f / 747f);
            Guild3D.Field(bar, Kit, "Header_Primary", "label", label, 28, Gold, true, TextAnchor.MiddleCenter, "Label");
            return bar;
        }

        /// <summary>The primary button: Button_Primary_Normal, or the Disabled plate while not interactable (see <see cref="SetEnabled"/>).</summary>
        public static Button Primary(Transform parent, string name, string label, float x, float y, float w, UnityAction onClick, bool enabled = true)
        {
            Button b = Guild3D.PieceButton(parent, name, Kit, "Button_Primary_Normal", x, y, w, w * 176f / 733f, onClick);
            Guild3D.Field(b.GetComponent<Image>(), Kit, "Button_Primary_Normal", "label", label, 28, Ivory, true, TextAnchor.MiddleCenter, "Text");
            SetEnabled(b, enabled);
            return b;
        }

        public static void SetEnabled(Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            Image im = b.GetComponent<Image>();
            im.sprite = Guild3D.Get(Kit, on ? "Button_Primary_Normal" : "Button_Primary_Disabled");
            Text t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = on ? Ivory : new Color(0.6f, 0.6f, 0.62f, 1f);
        }

        /// <summary>An input field on Field_Input_Normal (Focus when selected is not tracked in EditMode); the text and placeholder share the measured label field.</summary>
        public static InputField Field(Transform parent, string name, string placeholder, float x, float y, float w, int limit, InputField.ContentType type = InputField.ContentType.Standard)
        {
            Image plate = Guild3D.Piece(parent, name, Kit, "Field_Input_Normal", x, y, w, w * 124f / 543f, true);
            PlateField f = PlateTextField.Load("Field_Input_Normal", "label", Guild3D.FieldsPath(Kit));
            Text ph = Guild3D.FieldIn(plate.transform, f, "Placeholder", placeholder, 24, Dim, false, TextAnchor.MiddleLeft);
            Text tx = Guild3D.FieldIn(plate.transform, f, "Text", string.Empty, 28, Ivory, false, TextAnchor.MiddleLeft);
            tx.resizeTextForBestFit = false; tx.fontSize = 28; ph.resizeTextForBestFit = false; ph.fontSize = 24;
            InputField input = plate.gameObject.AddComponent<InputField>();
            input.targetGraphic = plate; input.textComponent = tx; input.placeholder = ph; input.characterLimit = limit; input.contentType = type;
            return input;
        }

        /// <summary>A checkbox with its label to the right; the returned button toggles <paramref name="state"/> through <paramref name="onChanged"/>.</summary>
        public static Button Checkbox(Transform parent, string name, string label, float x, float y, float w, bool on, System.Action<bool> onChanged)
        {
            Button b = Guild3D.PieceButton(parent, name, Kit, on ? "Checkbox_On" : "Checkbox_Off", x, y, 50f, 50f, null);
            bool state = on;
            b.onClick.AddListener(() => { state = !state; b.GetComponent<Image>().sprite = Guild3D.Get(Kit, state ? "Checkbox_On" : "Checkbox_Off"); onChanged?.Invoke(state); });
            Label(b.transform.parent, name + "Label", label, x + 64f, y - 6f, w - 64f, 56f, 22, Ivory, false, TextAnchor.MiddleLeft);
            return b;
        }

        public static Image Rule(Transform parent, string name, float x, float y, float w)
            => Guild3D.Piece(parent, name, Kit, "Rule_Or", x, y, w, w * 134f / 1119f);

        /// <summary>A provider button (Google / Apple / Email): the kit plate for the provider type with its label in the measured field.</summary>
        public static Button Provider(Transform parent, string name, string piece, string label, float x, float y, float w, UnityAction onClick)
        {
            Button b = Guild3D.PieceButton(parent, name, Kit, piece, x, y, w, w * 182f / 543f, onClick);
            Guild3D.Field(b.GetComponent<Image>(), Kit, piece, "label", label, 26, Ivory, true, TextAnchor.MiddleCenter, "Text");
            return b;
        }
    }
}
