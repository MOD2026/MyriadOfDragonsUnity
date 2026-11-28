# Interaction-state coverage audit

**Checkout:** `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`  
**HEAD:** `f401de0bf48eef4e735d96fa37c538aa6e5608c0`  
**Mode:** read-only source inspection; no Unity run and no code changes.

## Findings

`InteractionStateController` is not a global Button policy. It is attached explicitly at selected call sites. The controller applies a pressed scale and brightness response: Tier1 `0.96` / darken `0.125` / **80 ms**, Tier2 `0.97` / `0.09` / **70 ms**, Tier3 `0.98` / `0.065` / **60 ms** (`Assets/Scripts/UI/UIInteractionStates.cs:66-80`). This differs from BS-29's proposed 80 ms down / 120 ms return: the code has no separate 120 ms return duration in the inspected controller.

Reduced Motion is read through `MotionPolicy.ReduceMotion` at `UIInteractionStates.cs:420`; `ApplyAt` passes it into `InteractionStateEvaluator.Evaluate` (`114-199`). Reduced motion bypasses interpolation/reveal/flash paths, but does not cause uncovered Buttons to acquire a controller.

## Runtime Button/tappable-control inventory

The following is the complete static inventory of `typeof(Button)`, `AddComponent<Button>`, and known pointer/tappable-image construction sites under `Assets/Scripts`. Counts are creation sites, not runtime instances. “Controller” means an explicit `InteractionStateController` attachment/use in the same presenter; “uncovered” means no such attachment at the creation site. Images used only as backgrounds, masks, ornaments or non-raycast art are excluded.

| Presenter/file | Creation lines / control sites | Controller | Other pressed mechanism | Uncovered |
|---|---|---:|---|---:|
| `Cc10FrontierBoards.cs` | 49-78, 189-203, 310, 483, 575-580 | 0 | `Transition.None`, custom tint/ring | 2+ |
| `Cc10FrontierPresenter.cs` | Button helpers and panel actions | 0 | `Transition.None`/custom | 3 |
| `StoryOverlayPresenter.cs` | 202-220 choice buttons; pointer images around 171-220 | 0 | `SpriteSwap` for choices | 5 |
| `AvatarPresenter.cs` | runtime card/avatar controls; controller refs at explicit setup sites | 2 refs | `Transition.None` plus controller | 1 |
| `BattlePassPresenter.cs` / `.Kit.cs` | reward/action controls | 0 | default/custom Button state | 4 |
| `BazaarPresenter.cs` | listing/action controls | 0 | `Transition.None` | 3 |
| `CampaignMapPresenter.cs` / `.TwoLevel.cs` | stage/navigation/action controls | 0 | default or `Transition.None` | 9 |
| `ChatSocialPresenter.cs` | chat/social controls | 2 refs | `Transition.None` plus selected controller sites | 3 |
| `CollectionPresenter.cs` | cards, tabs, detail actions | 6 refs | `Transition.None` plus selected controller sites | 6 |
| `DailyLoginQuestsPresenter.cs` / `.Kit.cs` | claim/day/quest controls | 0 | `Transition.None`/custom | 6 |
| `DeckBuilderPresenter.cs` / `DeckShellKit.cs` | formation/card/deck controls | 0 | `Transition.None`/shell skin | 5 |
| `EmpireBuildingDetailPresenter.cs` | hit regions and kit buttons | 0 | default/custom | 3 |
| `EmpireExpeditionPresenter.cs` | stage node | 0 | default/custom | 1 |
| `EmpirePresenter.cs` | avatar, zoom, markers, building rows | 5 refs | `Transition.None` plus controller sites | 8 |
| `EventsPresenter.cs` | Battle Pass open | 0 | `Transition.None`/custom | 1 |
| `FieldOperationsHubKit.cs` | tile/info controls | 0 | `Transition.None` | 2 |
| `FriendsPresenter.cs` | friend rows, menu, gift | 0 | `Transition.None`/custom | 3 |
| `GameBootstrap.cs` | shared navigation and modal controls | 21 refs | shared controller at selected helpers | 18 creation sites remain without local attachment |
| `GuildHallEntryPresenter.cs` | entry/navigation | 1 ref | custom plus controller | 2 |
| `GuildHallManagementPresenter.cs` | office/action controls | 0 | `Transition.None` | 4 |
| `HomePagePresenter.cs` | home navigation/actions | 2 refs | shared skin/controller at selected sites | 8 creation sites |
| `MailInboxPresenter.cs` | mail action | 0 | `Transition.None` | 1 |
| `MemoryExpeditionPresenter.cs` | expedition actions | 3 refs | selected controller plus custom | 2 |
| `PackOpenOverlayPresenter.cs` | close/action | 0 | `Transition.None` | 1 |
| `SettingsPresenter.cs` | settings/toggle/button controls | 6 refs | selected controller/custom | 3 |
| `ShopPresenter.cs` / `.Kit.cs` | shop tabs/products/actions | 0 | `Transition.None`/custom | 8 |
| `SpellLoadoutPickerPresenter.cs` | spell cells/confirm | 2 refs | selected controller/custom | 3 |
| `TacticalPuzzlePresenter.cs` | puzzle controls | 0 | default/custom | 5 |
| `VipSubscriptionPresenter.cs` | plan/subscribe/restore | 0 | library button skins | 4 |
| `MailMockComposerPresenter.cs` | mock composer controls | 0 | `Transition.None` | 4 |

The inventory includes factory-created Buttons whose exact instance count is data-dependent. A Button created by a shared helper is counted at the helper callsite and not duplicated for each caller.

## Coverage totals

At the static creation-site level, explicit controller coverage is concentrated in `AvatarPresenter`, `ChatSocialPresenter`, `CollectionPresenter`, `EmpirePresenter`, `GameBootstrap`, `GuildHallEntryPresenter`, `HomePagePresenter`, `MemoryExpeditionPresenter`, `SettingsPresenter`, `SpellLoadoutPickerPresenter`, and `UiBackButton`. Most other presenters use Unity transition settings, custom tint/ring code, or no explicit pressed treatment. Exact per-presenter creation counts are in the table above; uncovered counts are conservative where helpers fan out to data-driven instances.

## Ten screens with the most uncovered controls

1. GameBootstrap/shared navigation (18 creation sites; shared helpers are mixed coverage).
2. Empire/world and building detail (at least 11 across `EmpirePresenter` and `EmpireBuildingDetailPresenter`).
3. Campaign map/two-level stage detail (at least 9).
4. Shop (8).
5. Deck Builder and formation shell (5+).
6. Cc10 Frontier boards/presenter (5+).
7. Daily Login/Quests (6).
8. Collection (6 creation sites, with controller only at selected paths).
9. Story choices (5, SpriteSwap but no controller).
10. Battle Pass (4).

## Mechanism classification

- `InteractionStateController`: explicit component/usage only at the presenter sites named above.
- `Selectable.Transition.SpriteSwap`: Story choice buttons (`StoryOverlayPresenter.cs:215-220`) and selected shared/art button helpers.
- `Selectable.Transition.ColorTint`: used by some Unity Button helpers where configured; this is Unity's built-in transition, not the project controller.
- `Selectable.Transition.None`: common in Frontier, Campaign, Shop, Empire markers and other custom-rim controls; these rely on custom visual updates or have no pressed look in the creation site.
- Custom handlers: `SpellIconPointerHandler` and pointer-based story/interaction handlers provide behavior but are not equivalent to the controller's scale/brightness response.
- Nothing/unknown: factory-created Buttons where neither a transition nor controller is set at the creation site; runtime skin helpers may affect the final result and are called out as mixed/uncertain rather than counted as controller coverage.

No fixes are proposed by this audit.
