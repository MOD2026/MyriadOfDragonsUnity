using MyriadOfDragons.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum CardTileSize { DeckCompact, Deck, Collection, Detail }

    public enum CardTileState { Normal, Selected, Locked }

    /// <summary>The four rarity tiers, mapped from Card.Rarity (1-7) the same way the Battle frames map it.</summary>
    public enum CardRarityTier { Common, Rare, Epic, Legendary }

    /// <summary>
    /// The shared card-tile entry point for Deck Builder, Collection, Cards tab, Card Training and the Battle board and hand. Since CR-26 it is a thin
    /// adapter over <see cref="CardFaceKitV2"/> (KIT_CARD_FACE_V2): ONE renderer serves every card on screen; this class keeps the sizes, the
    /// tier mapping and the original call signature.
    /// </summary>
    public static class CardTileView
    {
        public const string RootName = CardFaceKitV2.RootName;
        public static readonly string[] LayerNames = CardFaceKitV2.LayerNames;

        /// <summary>Size in canvas pixels; every size is exactly 2:3.</summary>
        public static Vector2 SizeFor(CardTileSize size) => size switch
        {
            CardTileSize.DeckCompact => CardTileCompositionV1.DisplaySizeForDeck(true),
            CardTileSize.Deck => CardTileCompositionV1.DisplaySizeForDeck(false),
            CardTileSize.Collection => CardTileCompositionV1.DisplaySizeForCollection(),
            _ => new Vector2(280f, 420f),
        };

        public static CardRarityTier TierFor(int rarity) => rarity switch
        {
            <= 2 => CardRarityTier.Common,
            <= 4 => CardRarityTier.Rare,
            <= 6 => CardRarityTier.Epic,
            _ => CardRarityTier.Legendary,
        };

        /// <summary>Builds one tile under <paramref name="parent"/> and returns its root (already sized for <paramref name="size"/>).
        /// <paramref name="compact"/> = a Battle card (no name band); <paramref name="hand"/> = the small hand frame; otherwise a grid card with the name band.</summary>
        public static RectTransform Build(Transform parent, Card card, string displayName, int cost, int attack, int health,
            Sprite fallbackPortrait, CardTileSize size = CardTileSize.Deck, CardTileState state = CardTileState.Normal,
            bool compact = false, Vector2? sizeOverride = null, bool hand = false, bool faceDown = false, int evolutionStep = 0)
        {
            var rootGo = new GameObject(RootName, typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);
            var root = (RectTransform)rootGo.transform;
            Vector2 px = sizeOverride ?? SizeFor(size);
            root.sizeDelta = px;
            CardFaceKitV2.Build(root, px, new CardFaceSpec
            {
                Card = card,
                Name = displayName,
                Cost = cost,
                Attack = attack,
                Health = health,
                EvolutionStep = evolutionStep,
                Skill = card != null ? CardSkillCopy.Describe(card) : string.Empty,
                Art = fallbackPortrait != null ? fallbackPortrait : CardTileCompositionV1.LoadPortraitTile(card != null ? card.Id : null),
                Style = hand ? CardFaceStyle.Hand : (compact ? CardFaceStyle.Board : CardFaceStyle.Grid),
                Selected = state == CardTileState.Selected,
                Locked = state == CardTileState.Locked,
                FaceDown = faceDown,
            });
            return root;
        }
    }
}
