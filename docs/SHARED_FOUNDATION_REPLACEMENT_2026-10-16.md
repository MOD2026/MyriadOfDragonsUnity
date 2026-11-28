# SharedFoundation replacement inventory — 2026-10-16

Read-only inventory. No assets or source files were changed. Replacement names are existing kits only; this document does not authorize implementation.

| Group/screen | .cs files loading or invoking SharedFoundation generic chrome | Generic roles observed | Replacement kit | Count |
|---|---|---|---|---:|
| Shared foundation / cross-screen | Assets/Scripts/UI/UISharedFoundation.cs; Assets/Scripts/UI/UIDesignTokens.cs | ui_button_primary_*, ui_content_panel*, ui_list_row*, ui_modal_dialog* | Chrome3DV1 shared chrome | 2 |
| Home / bootstrap | Assets/Scripts/UI/GameBootstrap.cs; Assets/Scripts/UI/HomeArtBoundLayout.cs; Assets/Scripts/UI/HomeV3UiLibrary.cs | generic buttons/panels used by bootstrap/home helpers | Home screen kit, with Chrome3DV1 only for shared controls | 3 |
| Story | Assets/Scripts/Story/StoryOverlayPresenter.cs | generic modal/dialog and navigation chrome | Story3DV1 | 1 |
| Avatar | Assets/Scripts/UI/AvatarPresenter.cs | framed panels and generic buttons | Avatar3DV1 | 1 |
| Campaign | Assets/Scripts/UI/CampaignMapPresenter.cs | status panels, node labels and generic chrome | Campaign3DV1 | 1 |
| Social / chat | Assets/Scripts/UI/ChatSocialPresenter.cs | rows, panels, modal/dialog chrome | Social/Friends 3DV1 | 1 |
| Collection | Assets/Scripts/UI/CollectionPresenter.cs | card/list rows and panels | DeckBuilder3DV1 / Collection kit | 1 |
| Daily login / quests | Assets/Scripts/UI/DailyLoginQuestsPresenter.cs | rows, panels, buttons | DailyLogin3DV1 | 1 |
| Deck builder | Assets/Scripts/UI/DeckBuilderPresenter.cs | card/list rows and modal chrome | DeckBuilder3DV1 | 1 |
| Empire | Assets/Scripts/UI/EmpirePresenter.cs | content panels, list rows, buttons | Empire 3DV1 | 1 |
| Empire expedition | Assets/Scripts/UI/EmpireExpeditionPresenter.cs | rows, modal/dialog and buttons | ExpeditionScreens3DV1 | 1 |
| Guild | Assets/Scripts/UI/GuildHallEntryPresenter.cs | panels, rows, buttons | GuildLanding3DV1 / GuildOffices3DV1 | 1 |
| Memory expedition | Assets/Scripts/UI/MemoryExpeditionPresenter.cs | cards, rows and modal chrome | ExpeditionScreens3DV1 | 1 |
| Shop | Assets/Scripts/UI/ShopPresenter.cs | buttons, panels and modal chrome | Shop3DV1 | 1 |
| Solo circuit | Assets/Scripts/UI/SoloCircuitPresenter.cs | rows, panels and buttons | SoloCircuit3DV1 | 1 |
| Tactical puzzle | Assets/Scripts/UI/TacticalPuzzlePresenter.cs | buttons, panels and result modal | TacticalPuzzle3DV1 or Chrome3DV1 shared result | 1 |
| VIP subscription | Assets/Scripts/UI/VipSubscriptionPresenter.cs | panels, rows, modal and buttons | Shop3DV1 / Chrome3DV1 shared controls | 1 |
| Tests | Assets/Tests/Editor/SharedChromeSpriteIntegrityTests.cs; Assets/Tests/Editor/SlicedBorderFitTests.cs; Assets/Tests/Editor/UISharedFoundationTests.cs | test-only sprite/path assertions | N/A — tests are not runtime screens | 3 |

## Notes
- Concrete generic resource paths are centralized in `UISharedFoundation.cs`; most presenters invoke its factories rather than loading the sprite path directly.
- `Chrome3DV1` is the generic shared replacement. Where a screen-specific 3D kit exists, it should replace the screen-specific plate/button/modal first.
- No runtime replacement was made in this task.
