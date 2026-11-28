using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-31 job 2: the one neutral offline state for every network-dependent screen (Shop Gems, Mail, Guild, Friends, World Map, Cloud Save). It says what happened in plain words and offers TRY AGAIN; it never says "unavailable", never mentions demo or fake data.
    /// Each screen shows it when its gateway cannot be reached and draws the real screen again when TRY AGAIN finds the gateway back.</summary>
    public static class OfflineRetryState
    {
        public static string Title => StringTable.T("offlineretry.title", "We can't connect right now");
        public static string Body => StringTable.T("offlineretry.body", "Check your connection and try again.");
        public static string Line => StringTable.T("offlineretry.line", "We can't connect right now. Check your connection and try again.");
        public static string Retry => StringTable.T("offlineretry.retry", "RETRY");

        /// <summary>The words that must never reach a player on an offline screen.</summary>
        public static readonly string[] BannedWords = { "unavailable", "demo", "fake", "not live", "mock" };

        public static bool IsClean(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            string lower = text.ToLowerInvariant();
            foreach (string w in BannedWords) if (lower.Contains(w)) return false;
            return true;
        }

        /// <summary>The shared empty state with a TRY AGAIN action inside <paramref name="region"/>.</summary>
        public static void Build(RectTransform region, Action onRetry)
            => UIEmptyState.Build(region, EmptyStateKind.Actionable, Title, Body, null, Retry, onRetry);

        /// <summary>A TRY AGAIN plate button (Friends3DV1) at a pixel position, for screens whose layout is a fixed set of panels.</summary>
        public static Button AddRetryButton(Transform parent, float x, float y, float w, Action onRetry)
        {
            float h = w * 227f / 472f;
            Button b = Guild3D.PieceButton(parent, "Btn_Retry", Guild3D.Friends, "Button_Add_Normal", x, y, w, h, () => onRetry?.Invoke());
            PlateField lw = PlateTextField.Load("Button_Add_Normal", "label", Guild3D.FieldsPath(Guild3D.Friends));
            Text t = Guild3D.Label(b.transform, "Text", Retry, lw.x0 * w - 12f, lw.y0 * h, (lw.x1 - lw.x0) * w + 24f, (lw.y1 - lw.y0) * h, 20, Color.white, true);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 20; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return b;
        }
    }
}
