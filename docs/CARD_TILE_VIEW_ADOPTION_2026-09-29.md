# CardTileView - shared card tile (for the Metagame/GUI owner to adopt)

Authority: `Deck_Builder_Card_Tile_Composition_V1` (400x600 frame + authored portrait tiles), as runtime-imported under `Resources/UI/CardTiles/V1`.
CR built the widget and its tests only; **DeckBuilderPresenter, CollectionPresenter and the Training/Evolution screens are unchanged** and switch to it when their owner adopts it.

```csharp
RectTransform tile = CardTileView.Build(parent, card, displayName, cost, attack, health, fallbackPortrait,
                                        CardTileSize.Deck /* DeckCompact | Deck | Collection | Detail */,
                                        CardTileState.Normal /* Selected | Locked */);
```

- One frame family for every card, **including** `dragon_tamer`, `ancient_dragon`, `forest_fairy` (portrait seated in the frame window instead of a legacy `*_Card_Frame`).
- Stat placement is the V1 Layout at every size: cost top-left, ATK bottom-left, HP bottom-right, name/class band above.
- Rarity = material on the one frame: four tints (Common/Rare/Epic/Legendary, same mapping as Battle), soft rune glow for Epic/Legendary. No different frame per rarity.
- Selected = soft rune ring; Locked = dimmed layers + soft veil. Every layer is non-raycast (the caller's Button owns input). No filled background rectangle.
- Reads only the values passed in; card data, deck rules, progression, SaveSystem and PlayerProfile are untouched.
- Tests: `CardTileViewLayoutTests` (EditMode, 23) and `CardTileViewPlayModeTests` (PlayMode, 3).
- Depends on `ArcaneUiSprites` (procedural rune ring / soft surface), included in this change.
