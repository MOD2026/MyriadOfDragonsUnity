using System;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-69 item 3: tapping a pack opens this popup (the right-hand detail box is gone): the pack art, its odds (the seven rarities for each draw type, the draws, the floor, the effective chances, the pity rule and the account's pity progress, all read from the pack code through
    /// <see cref="PackOddsCopy"/>) and BUY. A tap on the dimmed area or CLOSE dismisses it. BUY dismisses it and hands over to the existing purchase flow.</summary>
    public static class ShopPackPopup
    {
        public const string Name = "ShopPackPopup";
        private static readonly Color Gold = new Color(1f, 0.88f, 0.55f), Ivory = new Color(0.96f, 0.92f, 0.80f), Dim = new Color(0.78f, 0.76f, 0.68f);

        public static GameObject Build(Transform canvasRoot, string packTitle, CollectionPackSku sku, PlayerProfile profile, Sprite art, int gemCost, bool affordable, Action onBuy, Action onClose)
        {
            var root = new GameObject(Name, typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            UISharedFoundation.StretchFull((RectTransform)root.transform);
            var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));      // a sibling of the plate, so a tap inside the popup never bubbles to the dim's close
            dimGo.transform.SetParent(root.transform, false);
            UISharedFoundation.StretchFull((RectTransform)dimGo.transform);
            Image dim = dimGo.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.7f); dim.raycastTarget = true;
            Action close = () => { if (root != null) { AudioService.PlayPopupClose(); if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root); } onClose?.Invoke(); };
            AudioService.PlayPopupOpen();
            Button dimButton = dimGo.AddComponent<Button>(); dimButton.targetGraphic = dim; dimButton.transition = Selectable.Transition.None; dimButton.onClick.AddListener(() => close());
            Transform r = root.transform;

            const float X = 210f, Y = 110f, W = 1500f, H = 860f;      // GUI-1: a landscape modal (the Popups3DV1 gold frame, the same one the odds sheet uses) opaque inside, so the Shop behind never shows through
            Image plate = Guild3D.Piece(r, "Plate", "Popups3DV1", "Modal_Success_Gold", X, Y, W, H, true);      // takes the taps inside the popup, so they never reach the dim
            plate.type = Image.Type.Sliced;
            Guild3D.Label(r, "Title", packTitle.ToUpperInvariant(), X + 130f, Y + 88f, W - 520f, 60f, 38, Gold, true, TextAnchor.MiddleLeft);

            // left: the art, inside the frame
            Image pic = Guild3D.Piece(r, "PackArt", "Shop3DV1", "Plate_Wide_Title", X + 130f, Y + 170f, 330f, 480f);
            pic.sprite = art; pic.color = art != null ? Color.white : Color.clear; pic.preserveAspect = true;
            if (art != null) FigureMotionRig.Attach(pic, "shop_popup_art");

            // middle: the odds, one column per draw type
            float tx = X + 500f, ty = Y + 170f; bool hasHigh = sku.HighDrawCount > 0;
            Guild3D.Label(r, "HdrRarity", StringTable.T("shoppackpopup.rarity", "Rarity"), tx, ty, 150f, 40f, 24, Gold, true, TextAnchor.MiddleLeft);
            Guild3D.Label(r, "HdrStd", PackOddsCopy.StandardHeader(sku), tx + 160f, ty, 170f, 40f, 24, Gold, true, TextAnchor.MiddleRight);
            if (hasHigh) Guild3D.Label(r, "HdrHigh", PackOddsCopy.PremiumHeader(sku), tx + 340f, ty, 170f, 40f, 24, Gold, true, TextAnchor.MiddleRight);
            for (int rar = 1; rar <= PackOddsCopy.RarityCount; rar++)
            {
                float y = ty + 44f * rar;
                Guild3D.Label(r, "Rar" + rar, PackOddsCopy.RarityLabel(rar), tx, y, 150f, 40f, 24, Ivory, false, TextAnchor.MiddleLeft);
                Guild3D.Label(r, "Std" + rar, PackOddsCopy.FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(PackDrawKind.Normal, rar)), tx + 160f, y, 170f, 40f, 24, Ivory, false, TextAnchor.MiddleRight);
                if (hasHigh) Guild3D.Label(r, "High" + rar, PackOddsCopy.FormatChance(CollectionPackReceiptService.RarityChanceBasisPoints(PackDrawKind.High, rar)), tx + 340f, y, 170f, 40f, 24, Ivory, false, TextAnchor.MiddleRight);
            }

            // right: draws, floor, effective chances, pity; each line as tall as its wrapped text
            float cx = X + 1060f, cw = W - 1060f - 130f;
            CollectionPackOdds.EffectiveOdds e = CollectionPackOdds.EffectiveChances(sku);
            string[] lines = { PackOddsCopy.DrawsLine(sku), PackOddsCopy.FloorRule(sku), PackOddsCopy.EffectiveLine(e), PackOddsCopy.PityLine(sku), PackOddsCopy.PityProgressLine(sku, profile) };
            float ly = ty;
            for (int i = 0; i < lines.Length; i++)
            {
                Text t = Guild3D.Label(r, "Line" + i, lines[i], cx, ly, cw, 60f, 22, i == 0 ? Gold : Ivory, i == 0, TextAnchor.UpperLeft);
                t.fontSize = 20; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.resizeTextForBestFit = false;
                float h = Mathf.Max(34f, t.preferredHeight + 4f);
                t.rectTransform.sizeDelta = new Vector2(cw, h);
                ly += h + 8f;
            }
            Text s = Guild3D.Label(r, "Sentence", PackOddsCopy.PreSentence, tx, ty + 44f * 8f + 12f, 520f, 90f, 20, Dim, false, TextAnchor.UpperLeft);
            s.fontSize = 20; s.horizontalOverflow = HorizontalWrapMode.Wrap; s.verticalOverflow = VerticalWrapMode.Overflow; s.resizeTextForBestFit = false;

            // bottom right: BUY with the price; top right: CLOSE
            float bw = 300f, bh = bw * 120f / 363f;
            Button buy = Guild3D.PieceButton(r, "Btn_Buy", "Shop3DV1", affordable ? "Buy_Normal" : "Buy_Disabled", X + W - 140f - bw, Y + H - 130f - bh, bw, bh, () => { if (!affordable) return; close(); onBuy?.Invoke(); });
            buy.interactable = true;      // a tap on a disabled plate does nothing, it does not fall through to the dim
            PlateField lw = PlateTextField.Load("Buy_Normal", "label", "UI/plate_text_fields_shop3dv1");
            Text buyLabel = Guild3D.Label(buy.transform, "Text", StringTable.T("shoppresenter_kit.buy", "BUY") + "   " + gemCost, lw.x0 * bw, lw.y0 * bh, (lw.x1 - lw.x0) * bw, (lw.y1 - lw.y0) * bh, 28, Color.white, true);
            buyLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            float cbw = 220f, cbh = cbw * 120f / 363f;
            Button closeBtn = Guild3D.PieceButton(r, "Btn_Close", "Shop3DV1", "Buy_Normal", X + W - 130f - cbw, Y + 80f, cbw, cbh, () => close());
            Guild3D.Label(closeBtn.transform, "Text", StringTable.T("shopoddsoverlay.close", "CLOSE"), lw.x0 * cbw, lw.y0 * cbh, (lw.x1 - lw.x0) * cbw, (lw.y1 - lw.y0) * cbh, 24, Color.white, true);
            return root;
        }
    }
}
