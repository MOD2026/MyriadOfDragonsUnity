using MyriadOfDragons.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-143: the Lineup board shows each placed card as its 3D figure STANDING on its cell (slab base removed, feet on the cell, centred on the cell span), a small rarity gem beside it and a small plate under it with the name and ATK / HP;
    /// the selected one glows. The geometry is a pure function (<see cref="StandingLayout"/>) so it is testable; a card with no figure yet stands as its painting, contained the same way.
    /// </summary>
    public partial class DeckBuilderPresenter
    {
        public const float StandPlateHeight = 44f, StandGem = 20f, StandHeightInCells = 1.55f, StandFeetFraction = 0.5f;

        public struct StandingLayoutRects { public Rect Figure, Plate, Gem, Glow; }

        /// <summary>Canvas px, top-left origin (y down), like the cell rects. The plate fills the lower part of the cell span; the figure rises from the plate's top edge (its feet) up to <see cref="StandHeightInCells"/> cell heights.</summary>
        public static StandingLayoutRects StandingLayout(Rect span)
        {
            float plateH = Mathf.Min(StandPlateHeight, span.height * 0.62f);
            Rect plate = new Rect(span.xMin + 4f, span.yMax - plateH, span.width - 8f, plateH);
            float feetY = plate.yMin;
            float figH = span.height * StandHeightInCells;
            Rect figure = new Rect(span.xMin + 6f, feetY - figH, span.width - 12f, figH);
            Rect gem = new Rect(figure.xMax - StandGem, figure.yMin + 2f, StandGem, StandGem);
            Rect glow = Rect.MinMaxRect(Mathf.Min(plate.xMin, figure.xMin) - 5f, figure.yMin - 5f, Mathf.Max(plate.xMax, figure.xMax) + 5f, plate.yMax + 5f);
            return new StandingLayoutRects { Figure = figure, Plate = plate, Gem = gem, Glow = glow };
        }

        private void BuildStandingFigure(Transform root, Card card, Rect span, bool selected)
        {
            StandingLayoutRects l = StandingLayout(span);
            Sprite sprite = CardFaceArt.StandingSprite(card.Id);
            if (sprite == null && cardDatabase != null) sprite = cardDatabase.GetArt(card);          // the six cards without a figure stand as their painting
            if (selected) AddSelectionRing(root, new Vector4(l.Glow.x, l.Glow.y, l.Glow.width, l.Glow.height));

            Image fig = NewBox(root, "BoardFigure_" + card.Id, new Vector4(l.Figure.x, l.Figure.y, l.Figure.width, l.Figure.height));
            fig.sprite = sprite; fig.enabled = sprite != null; fig.raycastTarget = false;
            fig.preserveAspect = true; fig.rectTransform.pivot = new Vector2(0.5f, 0f);          // contain, feet on the bottom edge (the stand sprite's name is not "_face": the pivot is set here)

            Image gem = NewBox(root, "BoardGem_" + card.Id, new Vector4(l.Gem.x, l.Gem.y, l.Gem.width, l.Gem.height));
            gem.color = CardFaceKitV2.HandFrameTint(card.Rarity); gem.raycastTarget = false; gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image plate = NewBox(root, "BoardPlate_" + card.Id, new Vector4(l.Plate.x, l.Plate.y, l.Plate.width, l.Plate.height));
            plate.color = new Color(0.05f, 0.05f, 0.08f, 0.78f); plate.raycastTarget = false;
            Text name = FormationText(plate.transform, "Name", card.DisplayName, new Vector4(0f, 0f, 0f, 0f), 18, TextAnchor.MiddleCenter, true);
            name.fontSize = 18; name.resizeTextForBestFit = true; name.resizeTextMinSize = 18; name.resizeTextMaxSize = 18; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
            Text stats = FormationText(plate.transform, "Stats", "<color=#7FB2FF>" + card.Attack + "</color> / <color=#FF8C80>" + card.Health + "</color>", new Vector4(0f, 0f, 0f, 0f), 18, TextAnchor.MiddleCenter, true);
            stats.fontSize = 18; stats.supportRichText = true;
            SetFractions(name.rectTransform, 0.5f, 1f); SetFractions(stats.rectTransform, 0f, 0.5f);
        }

        private static Image NewBox(Transform parent, string name, Vector4 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            return go.GetComponent<Image>();
        }

        private static void SetFractions(RectTransform r, float yMin, float yMax)
        {
            r.anchorMin = new Vector2(0f, yMin); r.anchorMax = new Vector2(1f, yMax); r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
