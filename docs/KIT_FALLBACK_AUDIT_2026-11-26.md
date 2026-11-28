# Kit fallback audit, 2026-11-26 (P2541, FR)

Scope: the reachable social and guild screens that ship under the shipped flags (Friends, Chat, Inbox, Guild Expedition, Guild Members/Offices, Embassy/Donations). Method: grep of every `Resources.Load` and kit-piece binding in the presenters plus the Owner_ capture PNGs. **No runtime path logging was added**: "bound to" is read from code and the PNG, not from a logged resolved path.
Kit authority: `docs/SCREEN_KIT_MAP_2026-11-25.md` section AD-81 (the Guild screens' winning kit is GuildPieces4DV2; Mail/Chat = MailChat3DV1; Friends = Friends3DV1; shared controls = Chrome3DV1).

## Audited screens

| screen | element | bound to | approved kit piece | exists? |
|---|---|---|---|---|
| Guild Expedition | panels, rows, pills, buttons | `GuildPieces4DV2/Expedition/GE_*` | same (AD-81 winner) | yes, compliant |
| Guild Expedition | dark plate under every objective and milestone text | procedural flat colour (`TextPlate`, added 2026-11-26 for readability) | `GE_Row_Normal` / `GE_Ladder_Row_*` carry baked grey art that made the text unreadable; no text-safe variant | piece exists, **unusable as a text plate**: needs a clean-well variant (art gap) |
| Guild Expedition | fallback sprite | `GuildResearchExpedition3DV1/pieces/` (one `Resources.Load`) | losing kit under AD-81, kept as fallback for missing pieces | n/a |
| Guild Members/Offices | frames, rank tabs, roster tiles, throne cards, strips, buttons | `GuildPieces4DV2/Members/GM_*` | same (winner) | yes, compliant |
| Guild Members/Offices | dark plates under rank, name, role, selected-office name | procedural flat colour (`Backing`) | `GM_Roster_Tile_*` and `GM_Selected_Strip` bake swirls and empty pills across the text area | art gap: clean-well tile variants |
| Guild Members/Offices | backdrop | `Guild4DV1/backdrops/` | `GuildMembers3DV1` backdrop (losing kit under AD-81) | n/a, keep |
| Embassy Help / Donations | frame, title plate, HELP ALL, HELP and DONATE buttons, gauge, plates | `GuildPieces4DV2/Embassy/GE2_*` | same (winner) | yes, compliant |
| Embassy Help | each request row: four cells | procedural flat plates (`RowBar`) | `GE2_Row_Active` / `GE2_Row_Done` carry baked building and ring icons over the text cells | art gap: an empty four-cell row |
| Embassy Help | backdrop | `GuildDonationsEmbassy3DV1/pieces/Embassy_Backdrop_Hall_1920x1080` | AD-81 winner is GuildPieces4DV2 (no backdrop there), so this stays | n/a |
| Chat | backdrop, channel rows, message rows, input bar, SEND, frame ring | `MailChat3DV1/pieces/*` via `SocialKit` map | same | yes, compliant |
| Chat | language chips | flat tinted rectangles | `MailChat3DV1/Tab_Normal`, `Tab_Selected` | **yes: rebound (commit "P2541 chat")** |
| Chat | some SocialKit names with no map entry (`Chat_ChannelRow_Arrow`, `Chat_Input_AddButton`, `Friends_*`) | legacy `UI/SocialKit/` folder | none in MailChat3DV1 | art gap or unused under shipped flags (not confirmed) |
| Chat | panel body fill | `SocialKit.PanelFill` procedural | `Frame_MessagePanel` already draws the panel | n/a |
| Friends | backdrop | `MailChat3DV1/Backdrop_Chat_1920x1080` (falls back to `Friends3DV1/Backdrop_Friends_1920x1080`) | `Friends3DV1/Backdrop_Friends` | exists; MailChat backdrop chosen on purpose so Friends matches Chat and Inbox |
| Friends | rows, GIFT chip, action buttons, avatar rings, request rows | `Friends3DV1/pieces/*` | same | yes, compliant |
| Friends | tab row (Friends / Requests / You) | `Chrome3DV1/TabTrio_*` | `Friends3DV1/Tab_Normal`, `Tab_Selected` exist | yes, but the shared drawer strip is a design decision (left as is) |
| Friends | search field | flat default input plate | `Friends3DV1/Search_Field` | **yes: rebound (commit "P2541 friends")** |
| Friends | list panel, request panel, friend detail card, gift panel | procedural dark rectangles | none in Friends3DV1 (no panel or frame piece) | **art gap: a Friends panel frame** |
| Inbox | backdrop, row plate, frames, medallions | `MailChat3DV1/*` | same | yes, compliant |
| Inbox | patch over the row plate's empty round socket | procedural flat colour | a `Row_Message_Dark` variant without the socket | **art gap** |
| Inbox | attachment box | beige procedural panel | `Slot_Attachment_1..4` exist | yes, not rebound (box is an empty-state, left for the Inbox owner) |

## Other shipped screens (not audited in depth, other rooms' files)

Legacy-folder bindings found by grep: Deck/Formation `Lineup3DV1/*` and `Settings3DV1/Panel_Section_Grey` (DeckBuilderPresenter, DeckShellKit); Battle `Battle3DV1/*` and `Backdrops/Arenas/*` (GameBootstrap); Empire `ShopKit/*`, `Icons3D/*`, `HomeV3/*` (EmpirePresenter, EmpireHomeChrome, EmpireBasePlates); Gems back button `ShopKit/Shop_BackButton_Empty` (ShopGemsPresenter); Pack reveal `Backdrops/Celestial_Palace` (PackOpenOverlayPresenter); War Room puzzle `Backdrops/Underground_Cavern` (TacticalPuzzlePresenter). Under AD-81 several of these are allowed fallbacks. Their rebinding belongs to their owners.

## Summary: screen | rebound | still missing (art)

| screen | rebound | still missing (art) |
|---|---|---|
| Guild Expedition | none needed (already on the winning kit) | clean-well objective and milestone row variants (text currently on procedural plates) |
| Guild Members/Offices | none needed | clean-well roster tile and selected-office strip variants |
| Embassy Help / Donations | none needed | empty four-cell request row |
| Chat | language chips -> `Tab_Normal` / `Tab_Selected` | none confirmed |
| Friends | search field -> `Search_Field` | panel frame for the list, request, detail and gift panels |
| Inbox | none | row plate without the baked socket |

---

# Part 2: the other shipped screens (runtime-resolved, 2026-11-26)

Method: `MockProofSpriteAudit.cs` (new test file, reads only) builds each screen through its existing `Owner_` capture and records, for every enabled Image, the asset path its sprite resolved to (`AssetDatabase.GetAssetPath`), or "procedural" when there is no sprite or the sprite is generated at runtime. Raw output: `artifacts/sprite_audit_run1/sprite_audit_<screen>.txt`.
Limits of run 1: canvases of earlier screens leaked into later screens' lists (Events and ShopGems rows appear everywhere; I removed them below); the Tavern, Deck, Formation, Battle and Shop Gems screens recorded **no own canvas** in run 1 (their roots are nested canvases and my scan skipped them: fixed in the test, **re-run pending, see "Not yet resolved"**). Every row below is a fallback, i.e. NOT in the approved kit for that screen per AD-81; rows that resolve to approved kits (Home3DV1, Cards3DV1, Chrome3DV1, Shop4DV1, Avatar3DV1, EmpireBuildingSheet3DV1, SpellObjects3DV1, CurrencyIcons, Icons3D, Standees) are left out.
Legend: **LEGACY** = older kit folder (CardKitV2, Settings3DV1, Avatar/Runtime, PackOpen, PackOpenKit, SharedFoundation, SkillResearchIcons, Effects, Empire/Fx, ArtLibrary/Parked); **PROC** = procedural (flat colour or generated sprite).

| screen | element | bound to | approved piece (AD-81 / SCREEN_KIT_MAP) | exists? | class |
|---|---|---|---|---|---|
| Home | HomeChrome/GradientTop, 2 gradients | generated sprite | Home3DV1 top-bar piece | unknown (not looked up) | PROC |
| Home | HomeChrome/AvatarFace and 6 more discs | generated `ArcaneDisc` sprite | Home3DV1 avatar ring | unknown | PROC |
| Home | ChapterPanel/Underline x2 | flat colour | none needed | n/a | PROC |
| Home | HUD pill icons (Gold, Materials, Stamina) | `ArtLibrary/Parked/Resources/UI/CurrencyIcons/CI_*_64` | `Resources/UI/CurrencyIcons/CI_*_64` (the Gems icon resolves there; the other three load from the Parked copy) | **yes, the same files exist outside Parked for Gems; Gold, Materials, Stamina only in Parked** | LEGACY (Parked) |
| Avatar tabs | Background | `UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080` | Avatar3DV1 backdrop | **no `Backdrop` piece in Avatar3DV1/pieces (checked); art gap** | LEGACY |
| Avatar tabs | AmbientParticles Mote_0..22 | generated sprites | none needed (ambient fx) | n/a | PROC |
| Avatar deck tab | 10 deck slot frames | `CardKitV2/CF2_HandCard_Frame_Small` | Cards3DV1 frame (`Frame_Rarity1_Iron`.. family) | yes in Cards3DV1 (checked) | LEGACY |
| Avatar deck tab | OverviewCover3D | flat colour | none needed | n/a | PROC |
| Cards | 85 card tiles: HeartPlate / SwordPlate | `CardKitV2/CF2_HeartPlate_Empty`, `CF2_SwordPlate_Empty` | Cards3DV1 stat plates | Cards3DV1 has stat chips; exact piece not confirmed | LEGACY |
| Cards | CardInfoColumn/KitRing x2 | `Settings3DV1/pieces/Panel_Section_Grey` | Cards3DV1 panel piece | not confirmed | LEGACY |
| Cards | CardSkillPanel SkillIcon x3 | `SkillResearchIcons/Hexspark`, `Training_Action`, `BattlePass3DV1/Badge_XP` | Cards3DV1 or SpellObjects3DV1 skill icon | not confirmed; the XP badge is a wrong-kit stand-in | LEGACY |
| Cards | AmbientParticles x191 | generated | none needed | n/a | PROC |
| Pack reveal | PO_Vignette and 14 more | generated sprites | none needed (procedural burst / glow by design) | n/a | PROC |
| Pack reveal | card faces HeartPlate / SwordPlate | `CardKitV2/CF2_*Plate_Empty` | Cards3DV1 | as in Cards | LEGACY |
| Pack reveal | chest | `UI/PackOpen/PackOpen_ClosedChest` | Shop4DV1 / Progress3DV1 chest | not confirmed | LEGACY |
| Pack reveal | Continue plate, crest | `UI/PackOpenKit/PO_Button_Primary_Empty`, `PO_TitleOrnament_DragonCrest` | pack-open pieces in Cards3DV1 / Chrome3DV1 | PackOpenKit is the dedicated kit for this screen; Cards3DV1 `Frame_Reveal_Glow` and `Counter_Revealed` are already used | LEGACY (own kit) |
| Pack reveal | Skip button | `SharedFoundation/ui_button_secondary_normal_v1` | `Chrome3DV1` secondary button | **no: Chrome3DV1/pieces holds only `Button_Plus` (checked); art gap** | LEGACY |
| Pack reveal | reveal sheets | `Effects/An7b/reveal_rare_sheet`, `ArtLibrary/Parked/.../An17/reveal_epic_sheet` | effects, not kit pieces | n/a | LEGACY (fx, one in Parked) |
| Shop Featured / Packs / Supplies | AmbientParticles x26 | generated | none needed | n/a | PROC |
| Shop Supplies | Background | flat colour | Shop4DV1 supplies plate (drawn as a layer above it) | yes | PROC |
| Shop Supplies | PermitClaimPlate | `Settings3DV1/pieces/Header_Primary` | `Shop4DV1` / `Chrome3DV1` button | **no: no matching button piece found in Chrome3DV1 (checked); art gap** | LEGACY |
| Shop Supplies | SupplyIcon x4 (Stamina) | `ArtLibrary/Parked/.../CurrencyIcons/CI_Stamina_64` | `Resources/UI/CurrencyIcons` | Stamina icon lives only in Parked | LEGACY (Parked) |
| Shop Featured / Packs / Supplies | wallet pill Gold icon | `ArtLibrary/Parked/.../CurrencyIcons/CI_Gold_64` | `Resources/UI/CurrencyIcons` | Gold icon only in Parked | LEGACY (Parked) |
| Building detail (Training Grounds, Academy) | WindowStage WindowBackdrop and 6 more | generated sprites | Empire3DV1 / EmpireBuildingDetailV1 window art | window uses a procedural gradient by design (P2534) | PROC |
| Building detail | Dimmer and 47 more | flat colour | none needed | n/a | PROC |
| Building detail | CloseUpFx torch / banner | `Empire/Fx/Fx_torch_flame`, `ArtLibrary/Parked/.../Fx_banner` | fx | n/a | LEGACY (fx) |
| Building detail | cost icons (Gold, Materials) | `ArtLibrary/Parked/.../CurrencyIcons/CI_Gold_64`, `CI_Materials_32` | `Resources/UI/CurrencyIcons` | only in Parked | LEGACY (Parked) |
| Events | ClaimGlow x4 | generated `CombatFxGlow` | fx | n/a | PROC |
| Events | reward art | `SpellObjects3DV1/*` | approved | yes | OK |

## Cross-screen findings to hand to the owners

- **Currency icons**: `CI_Gold_64`, `CI_Materials_64/32` and `CI_Stamina_64` resolve from `Assets/ArtLibrary/Parked/Resources/UI/CurrencyIcons`, Gems from `Assets/Resources/UI/CurrencyIcons`. The owner's rule says the game's existing CurrencyIcons are THE icons: the Parked copies work only because `ArtLibrary/Parked/Resources` is on the Resources path. Moving those four files into `Assets/Resources/UI/CurrencyIcons` is a file move, no code change (art owner / CC14).
- **Cards family** (Cards, Pack reveal, Avatar deck tab): all three use `CardKitV2` plates and frames, not Cards3DV1. One rebinding in the shared card-face builder (`CardFaceKitV2`) would fix all three; it belongs to the Cards owner.
- **Shop Supplies / Pack reveal buttons** load `Settings3DV1/Header_Primary` and `SharedFoundation/ui_button_secondary_normal_v1`: Chrome3DV1 has no matching button piece (only `Button_Plus`), so these two are art gaps, not rebinds.
- Procedural ambient particles and glows are by design and not a defect.

## Part 2b: the five screens that were pending (run 2, same method, own canvases found)

| screen | element | bound to | approved piece (AD-81 / SCREEN_KIT_MAP) | exists? | class |
|---|---|---|---|---|---|
| Tavern | whole board: background plate | `UI/Missions4DV1/Missions_CleanPlate_1920x1080` | no Tavern entry in the kit map; `Tavern3DV1` exists and already supplies `Icon_Scroll` | Tavern3DV1 folder exists; a replacement clean plate not confirmed | LEGACY (own kit, Missions4DV1) |
| Tavern | ASSIGN / CLAIM / UPGRADE buttons | `UI/MissionsV2/pieces/MV2_Assign_*`, `MV2_Upgrade_Blue_Normal` | Chrome3DV1 / Tavern3DV1 button | Chrome3DV1 has only `Button_Plus`; Tavern3DV1 button not checked | LEGACY |
| Tavern | mission pictures | `UI/FieldOperations/FO_Tile_*_Picture` (Cargo, GuildExpedition, MemoryExpedition) | Tavern3DV1 mission art | not confirmed; the pictures are other features' tiles reused | LEGACY |
| Tavern | stat icons (duration) | `GuildResearchExpedition3DV1/Research_Icon_Hourglass` | Tavern3DV1 / Chrome3DV1 hourglass | `Icon_Hourglass` exists in `GuildDonationsEmbassy3DV1` (used by Battle) | wrong-kit icon |
| Tavern | result row icons | `DailyLogin3DV1/Check_Gold`, `WarRoom3DV1/Token_Unit_Crossed` | Chrome3DV1 / Badges3DV1 check and cross | not confirmed | wrong-kit icons |
| Tavern | Backdrop, ambient motes | flat colour, generated | n/a | n/a | PROC |
| Deck | 95 card tiles, HeartPlate / SwordPlate | `CardKitV2/CF2_HeartPlate_Empty`, `CF2_SwordPlate_Empty` | Cards3DV1 stat plates (AD-81: Cards, Deck = Cards3DV1) | Cards3DV1 piece list has `Frame_Rarity*` and chips; a stat plate not found by name | LEGACY |
| Deck | KitRing x2 | `Settings3DV1/Panel_Section_Grey` | Cards3DV1 panel | not confirmed | LEGACY |
| Deck | 102 flat shapes (tab highlight, panels) | flat colour | n/a | n/a | PROC |
| Formation | plaques, side panel, totals panel, hand tray, lane bonus hex, class socket | `Lineup3DV1/pieces/*` | `Battle3DV1` / `Battle4DV1` per the kit map ("Formation: Battle3DV1 / Battle4DV1") | Battle4DV1 and Battle3DV1 exist, no equivalent plaque / tray piece confirmed | LEGACY |
| Formation | backdrop | `Battle3DV1/pieces/Backdrop_Arena_Dark_NoGrid` | Battle4DV1 backdrop | the same Battle3DV1 piece is what Battle itself loads | OK (allowed Battle3DV1 fallback) |
| Formation | 19 card tiles | `CardKitV2/CF2_*Plate_Empty` | Cards3DV1 | as in Deck | LEGACY |
| Formation | lane bands (26 flat shapes) | flat colour | n/a (replaced the baked board by design) | n/a | PROC |
| Battle | arena floor | `UI/BattlePlate/Plate_Final` | Battle4DV1 arena plate | not confirmed | LEGACY |
| Battle | spell rail orbs and counter plates | `UI/SpellLoadoutKit/SL_Orb_Filled_GlowRing`, `SL_CounterPlate_Empty` | `Chrome3DV1` controls + `SpellObjects3DV1` art (AD-81); kit map says `SpellLibrary3DV1` | `SpellLibrary3DV1` folder not checked; `SpellObjects3DV1` exists | LEGACY (SpellLoadoutKit) |
| Battle | status icons | `UI/StatusIcons/Burn, Lightning, Rage, Regeneration` | Battle4DV1 / SpellObjects3DV1 status art | not confirmed | LEGACY |
| Battle | hit effect | `UI/VFX/Blood_Splash` | fx | n/a | LEGACY (fx) |
| Battle | player and enemy portraits | `UI/Portraits/Paladin`, `Demon_Queen` | Avatar3DV1 / `Battle4DV1` portrait ring window | Avatar3DV1 portraits not checked | LEGACY |
| Battle | mini standee | `UI/Standees/Standee_warrior` | `Standees/Figures3D` (what Cards and Avatar use) | the Figures3D set exists | LEGACY |
| Battle | cooldown clock | `GuildDonationsEmbassy3DV1/Icon_Hourglass` | Battle4DV1 / Chrome3DV1 clock | not confirmed | wrong-kit icon |
| Battle | state atmosphere | `ArtLibrary/Parked/.../Battle/States/Battle_AutoClash_Atmosphere_Overlay` | Battle4DV1 | n/a | LEGACY (Parked) |
| Battle | avatar rings, speed and reset buttons, reticle | `Battle3DV1/pieces/*` | Battle4DV1 (AD-81: Battle3DV1 compatible art kept) | allowed | OK |
| Battle | glows, vignettes, ArcaneDisc (about 50 generated) | generated | n/a | n/a | PROC |
| Shop Gems | panel, cards, overlays, tab plates (44 flat shapes) | flat colour | Shop4DV1 gems tab: the three gem illustrations are Shop4DV1 art; no frame piece for the cards | the illustrations exist; no card frame piece | PROC |
| Home (run 2) | HomeTags bubbles (9) | `ArtLibrary/Parked/.../EmpireStatesKit/ES_Plate_UpgradeAvailable_Empty` | Home3DV1 / Empire3DV1 tag plate | not confirmed | LEGACY (Parked) |
| Home (run 2) | HomeTags weather and progress rings (78 generated) | generated | n/a | n/a | PROC |

## Not yet resolved

- Where a row says "not confirmed" I did not look the replacement piece up; I only checked piece lists for Chrome3DV1, Cards3DV1, Avatar3DV1, CurrencyIcons and (earlier) MailChat3DV1, Friends3DV1 and the Guild folders.
- The Home scene is largely 3D, so its sprite list is short by nature.
