using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public struct PlateField
    {
        public float x0, y0, x1, y1;

        public PlateField(float x0, float y0, float x1, float y1)
        {
            this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1;
        }

        public static PlateField Centre => new PlateField(0.1f, 0.1f, 0.9f, 0.9f);
    }

    /// <summary>Measured plate text placement. Fractions use the plate's local bottom-left anchor space.</summary>
    public static class PlateTextField
    {
        private static readonly Regex FieldRegex = new Regex(
            "\\\"(?<plate>[^\\\"]+)\\\"\\s*:\\s*\\{(?<body>.*?)\\}",
            RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex EntryRegex = new Regex(
            "\\\"(?<name>[^\\\"]+)\\\"\\s*:\\s*\\[(?<values>[^\\]]+)\\]",
            RegexOptions.Compiled | RegexOptions.Singleline);

        public static Rect FractionsToRect(PlateField field, Rect plateRect)
        {
            float x0 = Mathf.Clamp01(Mathf.Min(field.x0, field.x1));
            float x1 = Mathf.Clamp01(Mathf.Max(field.x0, field.x1));
            float y0 = Mathf.Clamp01(Mathf.Min(field.y0, field.y1));
            float y1 = Mathf.Clamp01(Mathf.Max(field.y0, field.y1));
            return Rect.MinMaxRect(
                plateRect.xMin + plateRect.width * x0,
                plateRect.yMin + plateRect.height * y0,
                plateRect.xMin + plateRect.width * x1,
                plateRect.yMin + plateRect.height * y1);
        }

        public static string TruncateWithEllipsis(string value, float measuredWidth, float averageCharacterWidth)
        {
            if (string.IsNullOrEmpty(value) || measuredWidth <= 0f || averageCharacterWidth <= 0f) return string.Empty;
            int capacity = Mathf.Max(1, Mathf.FloorToInt(measuredWidth / averageCharacterWidth));
            if (value.Length <= capacity) return value;
            if (capacity <= 3) return new string('.', capacity);
            return value.Substring(0, capacity - 3).TrimEnd() + "...";
        }

        public static void Place(RectTransform plate, Text label, PlateField field)
        {
            if (plate == null || label == null) return;
            label.rectTransform.anchorMin = new Vector2(Mathf.Clamp01(field.x0), Mathf.Clamp01(field.y0));
            label.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(field.x1), Mathf.Clamp01(field.y1));
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(1, label.fontSize / 2);
            label.resizeTextMaxSize = Mathf.Max(label.resizeTextMinSize, label.fontSize);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public static PlateField Load(string plateName, string fieldName, string resourceName = "UI/plate_text_fields")
        {
            TextAsset asset = Resources.Load<TextAsset>(resourceName);
            if (asset == null || string.IsNullOrEmpty(asset.text)) return PlateField.Centre;
            foreach (Match plate in FieldRegex.Matches(asset.text))
            {
                if (!string.Equals(plate.Groups["plate"].Value, plateName, StringComparison.Ordinal)) continue;
                foreach (Match entry in EntryRegex.Matches(plate.Groups["body"].Value))
                {
                    if (!string.Equals(entry.Groups["name"].Value, fieldName, StringComparison.Ordinal)) continue;
                    string[] parts = entry.Groups["values"].Value.Split(',');
                    if (parts.Length != 4) return PlateField.Centre;
                    float[] values = new float[4];
                    for (int i = 0; i < values.Length; i++)
                        if (!float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out values[i]))
                            return PlateField.Centre;
                    return new PlateField(values[0], values[1], values[2], values[3]);
                }
            }
            return PlateField.Centre;
        }
    }
}
