using System;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-271/272: the Shop's ODDS &amp; CONTENTS sheet for one cache: the seven rarities with their exact per-draw chance for each draw type, the draw counts, the floor rule in plain words, the effective chance of a
    /// 5-star or better and of a 7-star per purchase (<see cref="CollectionPackOdds"/>), the pity rule and the account's pity progress, what a duplicate does, and the pre-purchase sentence. Every number is read from the pack code
    /// (<see cref="PackOddsCopy"/>); nothing here is hand-written. Presentation only; no Resources / Speed Up / Shard rows because the pack code grants none.</summary>
    public static class ShopOddsOverlay
    {
        public const string Name = "ShopOddsOverlay";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f), Dim = new Color(0.78f, 0.76f, 0.68f);

        public static GameObject Build(Transform canvasRoot, string packTitle, CollectionPackSku sku, PlayerProfile profile, Action onClose)
        {
            AudioService.PlayPopupOpen();
            var root = new GameObject(Name, typeof(RectTransform), typeof(Image)); root.transform.SetParent(canvasRoot, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            Image dim = root.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.72f); dim.raycastTarget = true;
            Transform r = root.transform;
            const float X = 300f, Y = 110f, W = 1320f, H = 860f;
            Image plate = Guild3D.Piece(r, "Plate", "Popups3DV1", "Modal_Success_Gold", X, Y, W, H); plate.type = Image.Type.Sliced;      // the Popups gold frame, 9-slice 110
            Image top = Guild3D.Piece(r, "Rule", "Shop3DV1", "Plate_Wide_Title", X + 120f, Y + 150f, W - 240f, 3f); top.sprite = null; top.color = new Color(0.96f, 0.80f, 0.42f, 0.7f);
            Guild3D.Label(r, "Title", StringTable.F("shopoddsoverlay.odds_contents", "{0}  -  ODDS & CONTENTS", packTitle.ToUpperInvariant()), X + 120f, Y + 88f, W - 520f, 60f, 34, Gold, true, TextAnchor.MiddleLeft);      // GUI-1: ends left of the CLOSE plate (x from X+970), so the title never runs under it

            // left: the seven rarities, one column per draw type
            float tx = X + 130f, ty = Y + 170f; bool hasHigh = sku.HighDrawCount > 0;
            Guild3D.Label(r, "HdrRarity", "Rarity", tx, ty, 150f, 40f, 24, Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(r, "HdrStd", PackOddsCopy.StandardHeader(sku), tx + 170f, ty, 200f, 40f, 24, Gold, true, TextAnchor.MiddleRight);
            if (hasHigh) Guild3D.Label(r, "HdrHigh", PackOddsCopy.PremiumHeader(sku), tx + 380f, ty, 200f, 40f, 24, Gold, true, TextAnchor.MiddleRight);
            for (int rar = 1; rar <= PackOddsCopy.RarityCount; rar++)
            {
                float y = ty + 44f * rar;
                Guild3D.Label(r, "Rar" + rar, PackOddsCopy.RarityLabel(rar), tx, y, 150f, 40f, 24, Ivory, false, TextAnchor.MiddleLeft);
                Guild3D.Label(r, "Std" + rar, PackOddsCopy.FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(PackDrawKind.Normal, rar)), tx + 170f, y, 200f, 40f, 24, Ivory, false, TextAnchor.MiddleRight);
                if (hasHigh) Guild3D.Label(r, "High" + rar, PackOddsCopy.FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(PackDrawKind.High, rar)), tx + 380f, y, 200f, 40f, 24, Ivory, false, TextAnchor.MiddleRight);
            }
            Guild3D.Label(r, "PerDraw", StringTable.T("shopoddsoverlay.chance_of_each_rarity_on_one_draw", "Chance of each rarity on one draw."), tx, ty + 44f * 8f + 4f, 580f, 34f, 20, Dim, false, TextAnchor.MiddleLeft);

            // right: draws, floor, effective chances, pity, duplicates
            float cx = X + 760f, cw = W - 890f;
            CollectionPackOdds.EffectiveOdds e = CollectionPackOdds.EffectiveChances(sku);
            string[] lines =
            {
                PackOddsCopy.DrawsLine(sku),
                PackOddsCopy.FloorRule(sku),
                PackOddsCopy.EffectiveLine(e),
                PackOddsCopy.PityLine(sku),
                PackOddsCopy.PityProgressLine(sku, profile),
                PackOddsCopy.DuplicateLine,
            };
            float y0 = ty;
            for (int i = 0; i < lines.Length; i++)
            {
                Text t = Guild3D.Label(r, "Line" + i, lines[i], cx, y0, cw, 60f, 22, i == 0 ? Gold : Ivory, i == 0, TextAnchor.UpperLeft); t.fontSize = 20;
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.resizeTextForBestFit = false;
                float h = Mathf.Max(34f, t.preferredHeight + 4f);      // GUI-1: each line is as tall as its wrapped text, the next one starts under it (no fixed 60 / 140 boxes that overlapped)
                t.rectTransform.sizeDelta = new Vector2(cw, h);
                y0 += h + 8f;
            }

            Text s = Guild3D.Label(r, "Sentence", PackOddsCopy.PreSentence, X + 130f, Y + 684f, W - 260f, 66f, 20, Ivory, false, TextAnchor.UpperLeft);
            s.horizontalOverflow = HorizontalWrapMode.Wrap; s.verticalOverflow = VerticalWrapMode.Overflow; s.resizeTextForBestFit = false;

            float bw = 220f, bh = bw * 120f / 363f;
            Button close = Guild3D.PieceButton(r, "Btn_Close", "Shop3DV1", "Buy_Normal", X + W - 130f - bw, Y + 80f, bw, bh, () => { AudioService.PlayPopupClose(); UnityEngine.Object.DestroyImmediate(root); onClose?.Invoke(); });
            PlateField lw = PlateTextField.Load("Buy_Normal", "label", "UI/plate_text_fields_shop3dv1");
            Guild3D.Label(close.transform, "Text", StringTable.T("shopoddsoverlay.close", "CLOSE"), lw.x0 * bw, lw.y0 * bh, (lw.x1 - lw.x0) * bw, (lw.y1 - lw.y0) * bh, 24, Color.white, true);
            return root;
        }
    }
}
