# UI defect register — 2026-10-24

Scope: landscape 1920×1080. This desk audit uses the latest available audit/capture evidence in `artifacts/` and the current presenters. Unity was not run; CU must recapture after these edits. Text fixes below preserve a 22 px minimum.

## Home

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Review-build badge is a release-visible developer label | `Assets/Scripts/UI/HomePagePresenter.cs:1003` | Keep behind `MOD_DEMO_DATA`; verify release build. |
| 2 | Gate LV 7 caption crowds Barracks label | `Assets/Scripts/UI/HomePagePresenter.cs` gate/barracks layout | Separate caption bands; owner Home/CR. |
| 3 | Header labels compete with the scene | `HomePagePresenter.cs` home chrome construction | Give title and resource pills fixed safe-area bands. |
| 4 | Small home icon targets are difficult to hit | home button construction | Enforce ≥48 px hit rect without enlarging art. |
| 5 | Scene-backed panels can expose the 16:9 edge on wide devices | home canvas construction | Apply shared safe-area layout; owner Home/MT. |
| 6 | Busy art reduces contrast behind labels | Home mock/capture audit | Requires approved clean scene treatment; UX/art. |
| 7 | Bottom navigation can show through overlay hubs | navigation stack paths | Hide home chrome while a child hub is active. |
| 8 | Empty panels read as unfinished when no demo payload is present | review-build captures | Fill through demo gateway; owner Home/CR. |
| 9 | Currency strip competes with title hierarchy | home header | Move strip into its own header band. |
| 10 | No current Home reference capture is available in this checkout | `artifacts/` inventory | CU capture required; no speculative code change. |

## Cards

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Collection still exposes evolution/ownership chrome that belongs in detail popup | `DeckBuilderPresenter.cs` and Cards presenter collection build | Remove from collection root; keep in popup. |
| 2 | Heavy card frames conflict with Clean v2 | Cards capture/audit | Use clean tile and rarity glow/gem; existing art only. |
| 3 | Card portrait can be stretched instead of cropped to 5:7 | `Assets/Scripts/UI/CollectionPresenter.cs` tile art | Preserve aspect and crop to tile window. |
| 4 | Evolution stars can collide with ATK/HP badges | Cards evolution tile layout | Reserve a lower name/star band. |
| 5 | Detail status may leave the safe area | Cards detail layout | Keep status at y≤1030. |
| 6 | Detail popup needs a single figure/stat/skill hierarchy | Cards detail presenter | One popup with FigureMotionRig; no second panel. |
| 7 | Rarity frame variant must match approved V1 frame | card tile binding | Use the approved rarity sprite consistently. |
| 8 | Long card names can clip | card tile text windows | Best-fit ≥22 px, ellipsis, no mid-word wrap. |
| 9 | Search/sort labels have had null-backed controls | Cards/search presenter | Ensure labels are created before refresh. |
| 10 | Clean scene backdrop is an art/binding gap, not a text fix | Cards mock | Needs approved clean scene plate if absent. |

## Deck

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | COST SPREAD heading was clipped/under its plate | `Assets/Scripts/UI/DeckBuilderPresenter.cs:868` | Widened title rect to 411×36 and fixed font to 22 px. |
| 2 | Deck builder has too much competing chrome | `DeckBuilderPresenter.cs` summary build | Clean v2: 2×5 deck above collection, slim cost bar. |
| 3 | Status sentence reads as a permanent panel | deck capture/audit | Replace with compact toast. |
| 4 | Cost curve plate is heavier than the mock | `DeckBuilderPresenter.cs` cost spread build | Keep only thin bar chart in header; art review if plate must change. |
| 5 | Collection tiles can mismatch Cards aspect | deck tile construction | Share 5:7 tile sizing and art crop. |
| 6 | Presets are too prominent | deck preset controls | Small tabs only. |
| 7 | AUTO-FILL/CONFIRM hierarchy is unclear | deck controls | Keep exactly two primary actions. |
| 8 | Long deck explanation can collide with header | deck header | One-line 22 px window. |
| 9 | Bench/slot labels need safe-area containment | deck grid | Fit labels to their windows. |
| 10 | Wide aspect safe-area behavior is unverified | no fresh deck capture here | CU capture required. |

## Shop packs and Gems

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Pack detail rewards must be six plate rows, not bare text | Shop capture/audit | CR owns ShopPresenter; route fix to CR. |
| 2 | Guarantee bar belongs below the shelf with compass medallion | Shop audit | CR owns ShopPresenter; route. |
| 3 | Selection sparkle must sit behind tab labels | `Assets/Scripts/UI/ShopPresenter.cs:603` | Current code places featured layer first; verify in capture. |
| 4 | Pack art well must not contain instructional copy | Shop kit binding | CR owns ShopPresenter; remove loose hint from art. |
| 5 | BUY label/cost must be inside the gold plate | Shop kit binding | CR owns ShopPresenter; use kit text window. |
| 6 | Featured caches need real reward contents, not placeholders | ShopFeaturedKit | CR owns Shop feature binding; use PackOddsCopy. |
| 7 | Gems tab needs five cards and separate odds panel | ShopGemsPresenter | CR owns ShopGems; no edit here. |
| 8 | Odds panel must open above cards without covering price | ShopGemsKit | CR owns ShopGems; route. |
| 9 | Supplies uses warm cream/gold reference rather than dark blue | UX72 audit | Requires approved warm kit binding; route to CR/UX. |
| 10 | Missing clean shop backdrop/plates are art/binding gaps | Shop mocks | Need existing approved kit or UX art; no redraw. |

## Campaign map

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Chapter 1 map plates must follow stage selection | `Assets/Scripts/UI/CampaignMapPresenter.TwoLevel.cs` | Bind six approved plates, two stages each. |
| 2 | Stage card uses parchment/stars while mock calls for stone card | Campaign audit | Needs Campaign3DV1 stone card/pedestal art; UX/GUI. |
| 3 | Stage titles can sit outside their plate window | `CampaignMapPresenter.TwoLevel.cs:783` | Fit title inside title window; CU verify. |
| 4 | Chapter arrows must update title and progress hint together | Campaign presenter chapter navigation | Recompute header on chapter change. |
| 5 | Stage nodes must follow the approved trail clearings | campaign path data | Use UX48 spot/path data. |
| 6 | ENTER pressed state needs visible press tint/offset | Campaign button binding | Existing kit state; code-only. |
| 7 | Map background must remain full 16:9 | campaign canvas | Stretch backdrop, clamp controls to safe area. |
| 8 | To Stage N+1 arrow can be visually detached | campaign stage card | Anchor to selected node/path. |
| 9 | Node labels can crowd connectors | campaign node layout | Reserve label band and hide lower-priority overlap. |
| 10 | Level 1/2 captures are required for final judgement | capture inventory | CU capture required. |

## Battle result

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | No fresh result capture is available in this checkout | artifacts inventory | CU capture required. |
| 2 | Victory reward hierarchy must keep title, rewards and CTA separate | `Assets/Scripts/UI/BattleResultRewards.cs` | Verify windows in capture. |
| 3 | Reward icons and amounts must not overlap | Battle result builder | Use separate icon/value bands. |
| 4 | Victory confetti must not cover result text | result FX path | Existing FX; sort behind text. |
| 5 | Defeat/retry CTA must remain inside safe area | result overlay | Clamp to safe area. |
| 6 | Long result copy needs 22 px fit | result text fields | Best-fit/ellipsis, no wrap in buttons. |
| 7 | Empty reward rows should be hidden | result rewards list | Hide absent data. |
| 8 | Back/continue controls need ≥48 px hit targets | result buttons | Expand invisible hit rect. |
| 9 | Modal close state must not leave battle canvas active | result navigation | Reconcile navigation stack. |
| 10 | Any new audio/FX evidence is not a layout defect | result pipeline | Keep with CR audio/FX owner. |

## Quests

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Quest rows lack subtitle and reward amounts vs mock | `Assets/Scripts/UI/DailyLoginQuestsPresenter.Kit.cs:358,365` | Raised subtitle/reward text to 22 px; keep separate windows. |
| 2 | Reward amount can collide with reward icon | quest row field layout | Reserve distinct icon and value bands; CU verify. |
| 3 | Quest progress copy must be centred in groove | quest kit row build | Keep N/M in track window. |
| 4 | GO/CLAIM must stay at row right edge | quest kit row build | Existing right-edge button well; verify. |
| 5 | Four-row mock vs three service rows must not invent data | quest service | Render service rows only. |
| 6 | Header title must stay in blue band | quest kit | Use measured header window. |
| 7 | Reset pill must remain in safe top-right | quest presenter | Safe-area clamp. |
| 8 | Day strip must show six service cells, not seven mock cells | daily login service | Keep six; document mismatch. |
| 9 | Chest contents caption was below the text floor | `DailyLoginQuestsPresenter.Kit.cs:80` | Raised to 22 px and widened to 620 px. |
| 10 | Missing clean reward art is an art gap only if kit lookup fails | DailyLogin3DV1 | Reuse kit; no redraw. |

## Daily login

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | Login subtitle was 18 px | `DailyLoginQuestsPresenter.Kit.cs:79` | Raised to 22 px with a 34 px band. |
| 2 | Chest contents caption was 16 px and too narrow | `DailyLoginQuestsPresenter.Kit.cs:80` | Raised to 22 px and widened. |
| 3 | Day content must stay within medallion windows | daily login kit | Use manifest fields; verify capture. |
| 4 | State words need readable locked/claimed hierarchy | daily login row build | Keep 22 px minimum. |
| 5 | Claim moment modal must be hidden by default | claim flow | Open only on claim. |
| 6 | Progress bars must clip fill, not stretch art | row progress build | RectMask2D with normalized fill. |
| 7 | Reward amount must be clear of icon | row reward fields | Separate value window. |
| 8 | Six-cell service data differs from seven-cell mock | service contract | Keep six and note mock gap. |
| 9 | Reset/status copy must not occupy the body | kit status bar | Existing status hidden; verify. |
| 10 | Missing day-specific capture evidence | artifacts inventory | CU capture required. |

## Settings

| Priority | Defect | Evidence | Fix / owner |
|---|---|---|---|
| 1 | BACK label can duplicate/overflow its plate | `Assets/Scripts/UI/SettingsPresenter.cs` back construction | One centred label inside plate window. |
| 2 | Section captions can cross frame borders | settings row construction | Separate title/caption bands with 4 px gap. |
| 3 | Language chips wrap long labels | Settings language picker | One-line short labels; full names only when fitting. |
| 4 | Example email must never ship | settings profile card | Real email or Guest, ellipsis. |
| 5 | Delete icon must sit left of label | settings account row | Separate icon/label windows. |
| 6 | Help heading/body spacing is tight | settings help panel | Add vertical gap and keep footer inside panel. |
| 7 | Cloud-save status touches frame edge | settings account row | Right-align with 20 px inset. |
| 8 | Side-nav labels need 12 px inset | `Assets/Scripts/UI/SettingsPresenter.cs` rail layout | Prior width adjustment exists; CU verify. |
| 9 | Heavy blue plate mismatch is a kit decision, not a code recolour | Settings audit | No new art requested; keep approved blue kit. |
| 10 | German/ja/pt-BR captures required for fit | localization audit | CU capture; no Unity run here. |

## Art/UX gaps to route

Needs new or newly approved art/binding rather than a safe layout-only patch: Cards clean scene backdrop if the source-library plate is not copied; Campaign stone stage cards/pedestals; Shop warm Supplies plates/clean detail art if the existing kit does not contain the approved warm treatment; any Battle Result art/FX mismatch not evidenced by a fresh capture. All other listed defects are code/layout or capture-verification work.
