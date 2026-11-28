# DEEP AUDIT: beta screens vs 3D art, pieces and animation (read-only, 2026-10-16)

Tree: `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`, branch ms/beta-metagame-surfaces-2026-09-29, HEAD cb123b1a (verified with git rev-parse). Newest full capture set = `artifacts\mock_*_4207b72e\` (2026-10-16 09:29; 4207b72e is an ancestor of HEAD). Owner screenshots = `C:\Users\zihan\Pictures\Screenshots\Screenshot 2026-10-14*/2026-10-15*` (71 files, 63 game shots + 8 unrelated); the owner folder is NOT in Downloads. I opened all of them on 8 contact sheets, 24 newest captures on 3 sheets, 42 approved mocks on 4 sheets, plus Battle3DV1 and VeinRelay3DV1 piece sheets (scratchpad `owner_sheet_*.png`, `new_sheet_*.png`, `mock_sheet_*.png`, `kit_*.png`).

Reading rules used:
- "Bound" = kit folder name appears in `Assets/Scripts/**/*.cs`. "Pieces named" = a literal piece name appears in those files. Pieces built from format strings (Result3DV1 `Button_Retry/NextStage/CampaignMap`, DailyLogin3DV1 `Medallion_Day_*`) are false negatives of the grep; I re-checked those by prefix. Everything marked "unnamed" is a suspect, not a proof, unless I say "prefix grep: 0".
- Docs in the task list are stale in places (they predate HEAD): BUILD_GAP_REGISTER says "no Battle capture exists" and "Result3DV1 0 references": both now FALSE (Battle captures exist in `artifacts\mock_battle_*_4207b72e`; Result3DV1 is bound in `Assets/Scripts/UI/GameBootstrap.cs:9309`). CARD_3D_FIGURE_PLAN/D386 says "none of the 85 card figures delivered": FALSE now (`Assets/Resources/UI/Standees/Figures3D` holds 93 PNG = 85 + 8 `_premium`).
- Standing order (docs/LOCKED_DECISIONS_REGISTER.md:26, 2026-10-16): NO animation/effect generation without explicit owner approval. Section 4 is a PROPOSAL list only.
- Rule from register (one kit per screen / all 3D / no 2D stopgaps) used to judge "gap".

---------------------------------------------------------------------
## 1. EVERY reachable screen / popup / state

Legend: Mock = approved mock path (under `APPROVED_ART\SCREENS_PAINTED\` unless stated). Kit = `Assets/Resources/UI/<name>`. Bound = yes/partial/no + file. "Seen" = what I saw in a capture or owner shot (id = owner sheet index or capture file).
Rooms: UX = draws magenta boards, GUI = cuts, CR/WH = binds code, AN = animation, OWNER = decision.

### 1A. Entry, shell, Home, Empire

| # | Screen / state | Mock | 3D kit | Bound in code | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 1 | Landing / Welcome Back | `mock_landing_0f150da4\mock_UX91_LoginOnboarding_1920x1080.png` (artifacts) | LoginOnboarding3DV1 (20) | partial: StartupSoftLandingPresenter.cs (7/20 named) | `mock_landing_4207b72e\landing.png`: parchment 3D plate on sunset, checkbox, Continue label wraps to 2 lines ("CONTINUE (REVIEW BUILD)") | nothing to draw. Bind: Button_Provider_*, Field_Input_*, Rule_Or exist unbound. Facebook/Google/Apple glyphs are brand art (not drawn, C5 decision) | dragons fly in backdrop only; no panel shine/ambient | WH/CR bind; OWNER (providers) |
| 2 | Age gate | UX83_AgeScreen_1920x1080 | LoginOnboarding3DV1 Field_Input_*, Button_Primary_* | NO: AgeScreenPresenter.cs uses DeckShellKit (flat) | no capture (UNVERIFIED) | none (pieces exist) | none | CR bind |
| 3 | Link account / provider prompt | UX83_LinkAccount | LoginOnboarding3DV1 Button_Provider_* | NO: AccountLinkPrompt.cs DeckShellKit | no capture | provider logos (Google, Apple, Email glyph) = missing icons | none | CR bind; UX icons if owner OKs |
| 4 | Home = Empire hub (wallet, rail, chat bar, event tag, chapter card, bottom nav) | `HOME\Home_Approved_02_home.png`, UX107 Empire scene | HomeV3 (2D, 23 files), Chrome3DV1 SideRail/Wallet_Pill/Dot_Notification (cut, 0 refs) | partial: HomePagePresenter.cs, EmpireHomeChrome.cs, HomeArtBoundLayout.cs (2D HomeV3) | `mock_home_4207b72e\home.png`: scene ok; wallet pills, side rail icons, chapter-progress box and bottom STORY/CARDS/VANGUARD/BUILD pills are flat dark 2D; shot 36/37 earlier showed chat + event boxes flat grey | 3D wallet pill (Chrome3DV1 Wallet_Pill_* exists unbound), 3D side-rail socket (SideRail/Socket_* unbound), 3D bottom nav buttons (NO piece: UX needed), 3D chapter-progress/quest card (NO piece), chat-bar shell + event-timer tag (NO 3D piece; HomeV3 2D only), notification dot (Dot_Notification unbound) | tiers 2-4 missing on Home: no shine sweep, no tile hover glow; dragons/clouds/light shafts exist (Home/Ambient) | UX (nav buttons, chapter card, chat bar), WH bind Chrome3D |
| 5 | Empire map (11 buildings, plates, collect, build mode) | `EMPIRE\Empire_BuildingPlateStates_SAMPLE`, UX107, `Empire_Terrain_Approved...5760x3240` | Buildings3D (11), Props3D (13), BareLandBase3D, EmpireStatesKit (2D, 60 pieces, 7 files) | yes (EmpirePresenter, EmpireLivingSceneView, EmpireBasePlates) but plates/HUD are 2D EmpireStatesKit | owner shots 24/38/45: dark-bar tags, label plates over buildings, tiny text; `home.png` 4207b72e: cleaner 3D buildings with flat label plates | building state plates (idle/upgrade/ready/construction/maxed/insufficient) + resource HUD + timer + collect badge + BUILD button: 2D only, NO 3D version (2D->3D audit B3) | construction scaffold glow/completion flash exist (An12); NO crane/work-site loop, NO upgrade-complete burst on the plate, East walker re-check, NPC >=80 px not verified | UX (state plates 3D), AN |
| 6 | Building detail x11 | UX75_EmpireBuildingSideSheet_1920x1080 | EmpireBuildingSheet3DV1 (15) | partial: EmpireBuildingDetailPresenter.cs (7/15) | `mock_building_4207b72e\building.png`: Castle on near-black, 3D sheet with UPGRADE; owner 25/39-44 old green flat panel fixed | per-building palace/stage backdrop (mock has a lit backdrop; build is black void): NO clean backdrop file. Unbound: Button_Upgrade_*, Chip_Gold/Gems/Materials/Book, Badge_Level | upgrade press, level-up pillar exists (An7b), nothing on sheet open | UX backdrop, WH bind |
| 7 | Empire Expedition (send workers) | `EXPEDITION_SELECTION\EmpireExpedition_SelectionShell_Normal_1920x1080.png` (backdrop only) | ExpeditionKit (2D 12), EmpireExpedition (2D 2), ExpeditionScreens3DV1 (unbound for this) | no: EmpireExpeditionPresenter.cs 2D | no capture (UNVERIFIED) | row/card pieces (ExpeditionScreens3DV1 Round_Frame_*, Row_Progress_Wide exist, unbound) | none | WH bind |
| 8 | Avatar | `AVATAR\01_Avatar_ApprovedReference`, UX44 | Avatar3DV1 (32) + Figures3D | yes AvatarPresenter(.Kit3D).cs (10/32 named) | `mock_avatar_4207b72e\avatar.png`: finished 3D screen, ring + figure; `premiumavatar.png` OK | none proven. Unbound: SideTab_*, TabSocket_*, Socket_Round_*, Ring_* (22) | figure is a static sprite; only warrior + elf archer have select clips (Standees/Anim) | CR bind remaining |
| 9 | Spell Library / Loadout | UX73_SpellLibrary, UX86_SpellLibraryV2 | SpellLibrary3DV1 (29), SpellObjects3DV1 (72), SpellLoadoutKit (2D 46) | yes SpellLoadoutPickerPresenter(.Library3D).cs | `mock_spells_4207b72e\spells.png`: 3D library hall, pedestals, EQUIP/REPLACE/REMOVE; mock UX86 is a different design (left loadout list, icon grid, detail panel) | DESIGN CONFLICT not art: docs/UX197 says "none missing", BUILD_GAP visual re-judgement says "far from mock". OWNER must pick hall vs grid. Warning bubble "Unlocked pool cannot yet fill 5 distinct effect types" is a flat text bubble | spell orb loops via SheetLoopDriver (bound); no cast preview of the spell effect in the detail panel | OWNER decision, then CR |
| 10 | Spell tooltip (Battle hover) | none | none | GameBootstrap.cs, SpellIconPointerHandler.cs | not captured (UNVERIFIED) | Chrome3DV1 Tooltip_Frame exists, unbound | none | CR bind |
| 11 | Quests + Daily Login (reward row, 3 quests, resets) | UX73_Quests, UX41_QuestsHub_Revised | DailyLogin3DV1 (30) | yes DailyLoginQuestsPresenter.Kit.cs (16 named) | `mock_quests_4207b72e\quests.png`: gold frame + parchment rows bound; day row has 6 dim medallions, empty round reward ring on right of each row, grey CLAIM; mock has 7 day medallions with coloured gems, laurel day-7 chest, GO buttons, EXPEDITION PERMIT card | Reward ring contents (Cards3DV1 Medallion_Socket_1..4 exist, unbound), Row_Quest_A/B, Button_Go_Blue unbound; day-7 chest/laurel (Medallion_Day7_* exist) not shown (design C1 keeps 6 cells); PERMIT side panel (UX41 mock) has NO piece | claim: DailyLoginClaimMoment.cs exists; quest-complete tick pop, progress-bar fill, claim-to-wallet fly = none; ShineSweep wired here (DailyLoginQuestsPresenter.Kit.cs) | WH/CR bind; UX (permit card) |
| 12 | Battle Pass | UX17_BattlePass_SAMPLE, `SHOP\exec-a194ea41` (28-day, Free/Premium) | BattlePass3DV1 (12) | yes BattlePassPresenter.Kit3D.cs (10/12) | NOT captured (UNVERIFIED); owner shot 67 = old flat "DEMO EVENT / BATTLE PASS" boxes | 28-tier horizontal track art: only Tier_Free_*/Tier_Premium_* cells + Banner_Premium; no season header, no reward-preview icons | claim burst, XP bar fill, tier unlock sparkle: none | WH capture + AN |
| 13 | Events hub (festival hero, 6-day reward row, festival pass, leaderboard) | UX63_Events, UX41_EventsHub_Revised | ActivitiesHub3DV1 (52) | NO: EventsPresenter.cs uses DeckShellKit (flat); ActivitiesHub3DV1 0 refs | owner 67: two flat dark panels + dev text; no newer capture | hero banner/event art (NO piece; backdrop 09_EventBackground exists in `EVENT\`), 6-day medallion row (reuse DailyLogin3DV1 Medallion_Day_*), leaderboard rows (reuse GuildRankings3DV1 Row_Rank_*), festival-pass strip. Mostly BIND; hero banner/medallion art is NEW if the owner wants festival theming | event shine/glow, claim burst none | WH bind; UX hero banner |

### 1B. Cards, deck, lineup

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 14 | Cards / Collection grid + detail | UX60_DeckBuilder_Cards, UX89_CardsEvolutionDeckLineup | Cards3DV1 (99), CardTiles (2D 86), CardKitV2 (2D 27) | partial CollectionPresenter(.Cards3D).cs (12/99) | `mock_cards_4207b72e\cards.png`: big 3D detail card left OK; grid still small 2D tiles; chips flat; right evolution panel dim | Card_Tile_1A..3B, Chip_Filter_*, Class_*, Frame_Rarity1..7 (prefix grep: 0 refs), Stars_*_Row all cut and unbound. Card frames/tiles in grid + HAND are still 2D CardKitV2/CardTiles (2D->3D audit B1 priority 1) | ShineSweep wired; no rarity glow loop on grid, no hover lift sheet | CR bind; UX 3D card frame set if Frame_Rarity* judged unusable |
| 15 | Evolution panel + reveal | UX89 (EVOLUTION panel right) | Cards3DV1 Evolution_* (9) | partial (Evolution_Panel_Baked only) | cards.png: "Owned 24", EVOLVE button grey, NeedHave rows not drawn | Evolution_NeedHave_Row_1..4, Evolution_Step_Track, Evolution_Arrow unbound | NO evolve-success reveal sheet (card swap flash, star fill, burst). reveal_rare/epic could be reused: not wired | CR bind; AN (evolve burst) |
| 16 | Deck (owned grid + deck panel + cost spread) | UX60_DeckBuilder_Deck | Cards3DV1 Deck_*, Panel_CostSpread | partial DeckBuilderPresenter.Cards3D.cs | `deck.png`: dark owned grid, red DECK tab, tan deck panel; much improved, empty slots bare | Deck_Slot_01..12, Deck_Tab_*, Tab_Deck_* (prefix grep: 0 refs; Deck_Grid_Baked used instead), Panel_Recommended unbound | card drop-in/remove motion none | CR |
| 17 | Lineup (3x3 board, figures, totals, tray) | UX60_Formation, UX89 | Lineup3DV1 (24) + Figures3D | partial DeckBuilderPresenter.cs, DeckShellKit.cs (11/24) | `lineup.png`/`lineupdeck.png`: stone board with gold corner ornaments, bright daylight hall, right panel plain prompt text; Cell_Frame_1..9, Banner_* unbound | mock = torch-lit arena: backdrop mismatch (OWNER D404/415); Dragon figure rejected by owner (UX-165 pending) | placed card figure idle none, drop thud none | CR bind; UX dragon |
| 18 | Card detail popup (hold/tap) | none | Cards3DV1 Card_Detail_Frame | partial | UNVERIFIED | none | none | CR |
| 19 | Pack open / purchase reveal / card reveal | `SHOP\09_CardReveal_ApprovedReference`, `CORE\PackOpen_*` | PackOpenKit (2D 22), PackOpen (2D 5), Result3DV1 Reveal_Card_Frame (unbound), Cards3DV1 Frame_Rarity* (unbound) | yes but 2D: PackOpenOverlayPresenter.cs, PackOpenKitView.cs, PurchaseSuccessRevealPresenter.cs (0 sprites) | NEVER captured (UNVERIFIED) | 3D card back, 3D reveal frame per rarity (Frame_Rarity1..7 and Reveal_Card_Frame exist), high-pull tag, counter strip: NO 3D versions of PO_* set | chest open = 3 stills (PackOpen_ClosedChest/Opening/BurstReveal); NO chest-open or card-flip sheet. Rarity bursts exist (An7b/An17/RewardFx) | CR bind; UX/AN |

### 1C. Battle

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 20 | Battle placing (3x3 per side, hand rail, spell/status rail, HUD, buttons) | UX80_BattleFormationV3 (+`BATTLE\03_BattleScene_ApprovedReference`, `05_BattleBackground_Clean`) | Battle3DV1 (12) vs BattleArenaV3 (2D 24), BattleKit/V2 (2D) | Battle3DV1: NO (0 refs). 2D BattleArenaV3Layout/View + GameBootstrap | `mock_battle_placing_4207b72e\battle_placing.png`: dark backdrop bound (good); flat blue/red slot frames; flat orange HOME / gold RESET/AUTO / red AUTO BATTLE / green START plates; dark HUD bar; hand rail with small flat tiles; left rail shows status icons (BURN/REGEN/RAGE) not spells; "Drag a card onto a row" sits on the button row | tiered 3-lane board (Board_Tiered_3Lane exists, single-side), CANCEL red + CONFIRM green (exist), lane plates + Rail_Reserve (exist) all UNBOUND. MISSING pieces: player/enemy AVATAR RING 3D (BA_AvatarRing is 2D), HP bar frame 3D, energy orb ("8/10") and spell-button row, left 4-socket SPELL rail 3D (Rail_Reserve is a card rail), HOME/RESET/AUTO/SPEED/START 3D small buttons, hand-card tile frame 3D, ATK/HP chips 3D (BA_Chip 2D) | no placement drop thud / lane highlight pulse sheet; start-battle transition (curtain/horn) none | UX (spell rail, ring, orb, small buttons, chips), WH/CR bind Battle3DV1 |
| 21 | Battle combat / clash (units, damage plates, timeline, overflow) | UX80_BattleInfightHUD, UX97 overflow cue | same + Standees/Figures3D, VFX sheets | 2D | `battle_combat.png`: empty grid (no units in harness), timeline orbs, HAND rail; harness cannot play effects | combat lane unit plate (name + HP bar + dots), ATK-chip/ overflow chip, "clash N" diamond timeline (Marker_Reinforcements + Bar_Timeline exist unbound), reinforcement preview tray: no 3D | units = static Standee sprites + code lunge/flash; NO attack/hit/death/cast sheets for 85 figures; damage numbers, kill/hit burst exist; clash beam bespoke exists | UX pieces, AN figures |
| 22 | Battle spell cast / targeting | UX80_BattleEffectsSheet | SpellVfx (10 families) | yes SpellVfxCatalog/GameBootstrap | not seen (effects not playable in EditMode) | spell target reticle / lane highlight 3D: none | 36 spells map to 10 families + Generic_Magic_Impact; Ice_Explosion, Poison_Cloud, Resurrection_Glow unmapped; status-effect auras none | AN (proposal), CR |
| 23 | Victory | UX17_BattleResultVictory_SAMPLE | Result3DV1 (18) | yes GameBootstrap.cs:9309 | `battle_victory.png`: green banner, wings, chest, 3 reward tiles, RETRY / NEXT STAGE / CAMPAIGN MAP: GOOD. Chest is part of the backdrop | none proven | confetti bound (AN-17, 0.45 one-shot); no banner drop/pop, no reward-tile reveal stagger sheet, no chest open | AN (proposal) |
| 24 | Defeat | UX17_BattleResultDefeat_SAMPLE | Result3DV1 Banner_Defeat | yes | `battle_result.png`: red ruins backdrop, banner, text bar, RETRY/HOME good | none | NO defeat effect (embers/ash/banner crack) | AN (proposal) |
| 25 | Match-end rewards / level-up / avatar XP | none | none | UNVERIFIED | none seen | avatar XP bar + level-up plate: NO piece | levelup_pillar exists (An7b), wiring to battle result UNVERIFIED | UX/CR |
| 26 | Battle loading / start transition | none | LoadingSigilV1 (8, unused) / RevampV2Approved LoadingSigil | LoadingSigilOverlay.cs (RevampV2 frames) | UNVERIFIED | no 3D loading piece (Icons3D Icon_Loading is an icon) | sigil spin exists | low |

### 1D. Campaign, story, world

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 27 | Campaign Level 1 / Level 2 map (stage cards, nodes, ENTER) | UX75_CampaignLevel2_FloatingStageCard, `Camaign\*` | Campaign3DV1 (21), CampaignKit/MapV1 (2D 38) | yes CampaignMapPresenter.TwoLevel.cs (14 named) | owner shot 17/18, `artifacts\campaign_5a4ef092`: parchment stage card, stars, ENTER good | Level-2 painted maps approved ONLY for Chapter 1 (six CH1_0x); Chapter 2+ Level-2 maps/spot layouts UNVERIFIED. Next_Stage_Arrow_*, Node_Open unbound | SpotPulse only; no stage-clear star pop, no path-draw to next stage | WH/CR; UX if chapters >1 in beta |
| 28 | Story dialogue + choices | UX79_StoryDialogue, UX85_StoryChoices | Story3DV1 (8) | yes StoryKit3D.cs / StoryOverlayPresenter.cs (7/8) | `story_wh83\choices.png`: portrait card + two blue plate choices + AUTO/SKIP good | Backdrops: only UX37 Ch1 S1, Ch1 S2, Ch2 approved (`STORY\`); other stages use Backdrops/*.png generic. Portraits: 7 busts. Ring_Portrait unbound | portrait idle/blink none; text reveal exists | UX if more stage backdrops needed |
| 29 | World Map (nodes, detail panel, territory, minimap) | UX74_WorldMap | WorldMap3DV1 (24) | yes Cc10FrontierWorldMap.cs / WorldMap3D.cs (9/24) | `worldmap.png`: map + NODES 5 pill + right panel "Select a node" + legend; selected-node state never captured; 2 node names visible | Row_Rewards_Blank just added (f8bb1162) unbound; Plate_Wide_Title, Frame_Minimap, Compass_Rose, Button_Expand_* unnamed in code | territory ring pulse, fog lift (Fog_Veil piece), node-claim burst: none | WH bind + capture selected state |
| 30 | Chapter cinematics (Ch1 opening clips) | `CINEMATICS\` | video (Resources/Cinematics) | ChapterCinematicManifest.cs | UNVERIFIED | n/a (video) | Ch2+ opening: only Ch2 shot approved | AN |

### 1E. Shop, economy

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 31 | Shop > Featured | UX77_Featured_Caches | Shop3DV1 (34), ShopV2 3D objects | NO Shop3DV1 (0 refs; ShopV2 chosen); ShopPresenter(.Kit).cs | `mock_shop_d6b9aede\featured.png`: 3 caches + right panel with empty wells and BUY | Shop3DV1 Detail_Panel/Rewards_Row/Well_1..7/Guarantee_Bar/Pity_Box/Buy_* (incl. Buy_Pressed/Glow added 02f6079f) exist; unbound. Possible rewards icons/odds rows empty = bind | shine sweep wired; no cache lid glow loop | WH bind |
| 32 | Shop > Card Packs + detail | UX63_ShopPacks, UX77_CardPacks | same | same | `shop_packs.png`: shelf OK; right detail panel EMPTY frame (no reward icons/odds/pity) | none (pieces exist) | no purchase-confirm effect (PurchaseSuccessRevealPresenter has no art) | WH |
| 33 | Shop > Supplies (stamina refill, Evolution Permit) | UX72_Supplies | Shop3DV1 Flask_Stamina_*, Plaque_Permit, Frame_WeeklyClaim, Frame_Merchant | NO | `mock_shop_d6b9aede\supplies.png`: stamina rows with flask icon ok; permit block flat | Shop3DV1 pieces unbound; merchant portrait (Frame_Merchant) empty = needs a merchant figure (UX72 shows a woman) | none | WH + UX portrait |
| 34 | Purchase confirm / insufficient popup | none | Chrome3DV1 Toast_Plate | partial | UNVERIFIED | no 3D confirm modal (Settings Frame_Modal exists in Tavern/VeinRelay kits) | none | CR |
| 35 | Permit / Week Key screen | UX72 side panel | Shop3DV1 Plaque_Permit | no: PermitWeekKeyPresenter.cs + PermitWeekKeyV1 (2D) | UNVERIFIED | bind | seal overlay still | WH |
| 36 | VIP / subscription | none approved for beta (commerce lock) | none | VipSubscriptionPresenter.cs (2D) | not reachable? UNVERIFIED | out of beta per UX_3D_GAP_AUDIT D | none | OWNER |
| 37 | Bazaar (browse / sell / my listings / wallet / credit store) | UX63_Bazaar, UX82_Bazaar_Browse, UX84 x3 | Bazaar3DV1 (9) | NO (0 refs): BazaarPresenter.cs DeckShellKit + BazaarV1 (2D) | gated in release; owner 16-era shot only | Browse TABLE row (rarity/class/ask/sparkline), filter dropdown, pagination, sell form, credit-store item tile, transaction history row, wallet coin hero: Bazaar3DV1 has only Catalog_Shell, Listing_Tile_*, Price_Tag, Ribbon_*, Wallet_Panel. Gating decision first | none | OWNER gate, then UX |

### 1F. Social

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 38 | Friends (list, requests, add, gift) | UX81_Friends | Friends3DV1 (11) | yes FriendsPresenter.cs (6/11) | not captured (UNVERIFIED); owner 66 = old ring rows | ACCEPT/DECLINE small buttons (green check/red x), status dot, gift-box panel, kebab menu: NO 3D pieces (FriendsV1 2D status dots exist). Row_Request/Row_Friend_Online/Search_Field unbound | none | WH capture; UX small buttons |
| 39 | Chat (channels, bubbles, report menu) | UX81_ChatDrawer, UX85_ReportBlockModal | MailChat3DV1 (29), SocialKit (2D 60) | partial MailInboxUiLibrary.cs/SocialKit.cs (6/29) | `chatmail_cd972ec3\chat.png`: ornate blue frame, 7 channels, "Messages could not be loaded", SEND; mock = dark drawer with avatars, bubbles, unread badges, popover | MailChat3DV1 Row_Channel_Dark, Row_Message_Dark, Bar_Input_Dark unbound. MISSING: 3D channel icon set (World/Guild/Party/System/Trade/Recruit; only 2D Chat_ChannelIcon_* in SOCIAL), chat avatar socket (reuse Friends3DV1), unread badge (reuse Chrome3DV1 Dot_Notification), report popover menu frame | new-message pulse none | WH bind; UX channel icons |
| 40 | Mail inbox + letter | UX62_MailInbox | MailChat3DV1 Row_Parchment_*, Panel_Letter, Slot_Attachment_1..4, Button_Delete_* | partial | `chatmail_cd972ec3\mail.png`: blue stone frames, 5 rows, reading pane text; mock = parchment letters, 4 attachment slots, CLAIM + DELETE | Parchment rows, Panel_Letter, attachment slots, Button_Delete_Red, CLAIM gold: all exist, UNBOUND (23 unnamed) | claim burst none | WH bind |
| 41 | Report / Block modal, Delete account flow | UX85_ReportBlockModal, UX85_DeleteAccountFlow | Settings3DV1 Button_DeleteAccount_*, Toggle_*; LoginOnboarding3DV1 Checkbox_* | NO: ReportBlockModal.cs / DeleteAccountFlow.cs DeckShellKit (flat) | no capture | radio-row piece missing (use Checkbox); 4-step progress header: no piece | none | CR/WH bind |

### 1G. Guild

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 42 | Guild landing / hub | `GUILD\02_GuildLanding_ApprovedReference` | GuildLanding3DV1 (11) | yes 11/11 GuildHallEntryPresenter.cs | `mock_guild_wh73d\landing.png`: finished | none | blue flame in hall backdrop; tile hover none | done |
| 43 | Guild Members + Offices | `GUILD\04_GuildMembers_ApprovedReference`, UX65 | GuildMembers3DV1 (22) | yes 17/22 (Seat_Office_* unbound) | `mock_guild_wh82\members.png` (WH-82): ring grid on dark; mock = portrait grid + thrones | portrait frames per member + office throne seat bound? Seat_Office_1..5 exist unbound | office appoint ceremony (docs/UI_Animation_Readiness) none | WH |
| 44 | Guild Research (tree) | UX62_GuildResearch | GuildResearchExpedition3DV1 (58) | yes 22/58 | `mock_guild_wh73d\research.png`: library backdrop + 7 node plates + START; owner 54 earlier: tree medallions | Research_Icon_*, Research_Badge_Tier_* unbound (36 unnamed in this kit) | node unlock, completion pop none | WH |
| 45 | Guild Store | UX59_GuildStore, UX87_GuildStoreScale | GuildStore3DV1 (29) | yes 11/29 | `store.png` (release): shield frame + "unavailable" text; demo shows item tiles (owner 53) | Tile_Available/Locked unbound, currency icons unbound | purchase pop none | WH |
| 46 | Guild Rankings (guild + player) | UX59_GuildRankings, UX74_Rankings | GuildRankings3DV1 (28) | yes 11/28 | owner 52 | Row_Rank_*_Glow, Badge_* unbound | rank-up ceremony none | WH |
| 47 | Donations + Embassy Help modals | UX62_EmbassyHelpDonations | GuildDonationsEmbassy3DV1 (24) | yes 10/24 | `donations.png`, `embassy.png`: good | Bar_Charge_Segments, Row_Help_Empty unbound | charge fill none | WH |
| 48 | Guild Management R1-R5 / officer panel | UX65_GuildManagement_R1R5 | GuildMembers3DV1 | yes | in members | rank emblems R1-R5 REJECTED twice (D413b); UX-164 dragon-head glyphs pending owner | none | OWNER/UX |
| 49 | Guild Expedition | UX76_GuildExpedition | ExpeditionScreens3DV1 (14), GuildResearchExpedition Expedition_* | partial; screen PARKED/hidden in review build (D438) | `guildexpedition.png`: tile text on backdrop; mock = destination list + big map + ASSIGN/ENTER | destination list rows with thumbnails, tabletop map, ASSIGN/ENTER buttons: ExpeditionScreens3DV1 has arch/round frames not destination rows | none | OWNER (parked) |
| 50 | Guild chat / invite / empty guild (no guild) state | none | Chrome3DV1 Toast_Plate | yes | empty states OK ("Guild data is unavailable") | none | none | done |

### 1H. Vanguard / Frontier

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 51 | Vanguard hub (7 tiles) | UX55_FieldOperations_Hub | FieldOperations (11, 3D hub) | yes | `vanguard.png`: finished | none | tile shine none | done |
| 52 | Frontier tab strip (Missions / World Map / My Rankings) | UX41_FrontierHub_Revised | Chrome3DV1 TabTrio_* (unbound) | NO: flat blue capsules (owner 6/9/11/30/33/34/52/54/65) | still flat 2D capsules on 3D screens | none (TabTrio_Normal/Selected/Disabled exist) | none | WH bind |
| 53 | Command Circuit | UX76_CommandCircuit | CommandCircuit3DV1 (25) + FeatureCircuit backdrop | yes SoloCircuitPresenter.cs (10/25) | `circuit.png` (4207b72e): 3 trial cards START/LOCKED/LOCKED, node track, CLAIM; large improvement; mock cards have per-trial painted scenes + gold/green/red icon heads | trial scene images (Broken Causeway, Silent Gardens, Forgotten Sanctum): reused Vanguard thumbnails; reward chips unbound; CLEARED laurel unbound | trial clear stamp / seal break none | WH capture polish |
| 54 | Memory Expedition (match tiles) | `EXPEDITION_SELECTION\MemoryExpedition_SelectionShell_*` only | ExpeditionScreens3DV1 Arch_Frame_*, Plate_Name_Arch_* | yes partial: MemoryExpeditionPresenter.cs (ExpeditionKit 2D + MemoryExpeditionV1 2D) | `memory.png`: gold arch frames over tree backdrop, round pips; 3 arches EMPTY: no tiles | memory TILE: back, front frame, matched glow, mismatch shake: NO piece anywhere (grep: no tile art). Round portrait + status plate flat | tile flip, match glow, mismatch shake: none | UX (tile set), AN |
| 55 | War Room (record picker) | UX41_WarRoom_Revised | none (TacticalPuzzleV1 2D) | no: TacticalPuzzlePresenter.cs (GuildKit/TacticalPuzzleV1 2D) | owner 32/62: transparent frames "OPEN/LOCKED" on round table | 5 painted record frames (locked/solved/open), progress-dot strip: NO 3D pieces | solved checkmark none | UX board |
| 56 | War Room puzzle board | UX78_WarRoom_TacticalPuzzle | none | TacticalPuzzlePresenter.cs 2D | no capture | board tiles (green/blue highlight), unit tokens, move arrows, objective checklist panel, HINT/RESET/COMPLETE buttons: NO 3D set | token move, solved flash none | UX board |
| 57 | Cargo (route/mission, dispatch) | `EXPEDITION_SELECTION\CargoMission_SelectionShell_*` (backdrop) | none specific | Cc10FrontierBoards.cs (MissionsV2 2D) | owner 33/63: flat list rows, titles over frame, CONFIRM misaligned | rows/buttons: reuse Tavern3DV1/FrontierHub3DV1 Row_*, Button_Primary (unbound) | caravan marker move none | WH bind |
| 58 | Vein Relay | UX76_VeinRelay | VeinRelay3DV1 (31) | NO (0 refs) | owner 34/64: huge empty dark panel + START | MISSING: relay-hall backdrop with 3 pedestals (UX76 mock only; no clean plate), 3 lane conduit/pedestal pieces, "GOOD FLOW" plate, lane meters (Bar_Progress_* exist), timer plate (Row_Timer_Hourglass exists), orb sockets (Badge_Orb_* exist) | energy beam between lane pedestals, orb charge, GOOD FLOW burst: none | UX (backdrop + pedestals), WH bind |
| 59 | Missions / Tavern (3 mission cards, tavern level, recent results) | UX64_Tavern, UX74_Missions, UX64_Missions | Tavern3DV1 (40), MissionsV2 (2D 26) | NO Tavern3DV1 (0 refs); Cc10FrontierBoards.cs 2D | owner 30: parchment cards with 2D plates and a barmaid portrait; capture none | Tavern3DV1 incl. Backdrop_Tavern_Clean (eeb49529) unbound. MISSING: barmaid figure (3D) if portrait must be 3D; mission thumbnail frames | barmaid idle/blink, mission start/claim none | WH bind (CR-172.2) |
| 60 | Journal | UX64_Journal | none | only Cc10Contracts.cs mentions; UNVERIFIED if reachable | no capture | open book spread: NO kit | page turn none | OWNER (beta scope?) |
| 61 | Academy individual research | none found | AcademyResearch3DV1 (35) | NO (0 refs); panel inside Cc10FrontierPresenter.cs (`RenderAcademyResearchPanel`) 2D | no capture | pieces exist (pedestals, connectors, armillary, backdrop) unbound | node unlock none | WH/CR bind (blocked on research design D-AD-23) |
| 62 | Activities hub (old 7 tiles) | UX41_ActivitiesHub_Revised | ActivitiesHub3DV1 (52) | NO | superseded by Vanguard (FieldOperations) | n/a | n/a | retire |

### 1I. System, onboarding, global states

| # | Screen / state | Mock | 3D kit | Bound | Latest visual state | ART GAP | ANIM / EFFECT GAP | Room |
|---|---|---|---|---|---|---|---|---|
| 63 | Settings (audio, display/a11y, notifications, language, account, help/legal, about) | UX73_Settings, `09_Settings_ApprovedReference` | Settings3DV1 (35), SettingsKit/QuestsSettingsV1 (2D) | partial SettingsPresenter.cs (9/35) | `settings.png`: floating rail buttons + rows over sunset, toggles; mock = left rail with icons, panels, sliders, profile card, help block | Panel_Section_*, Icon_Section_*_64/128 (14), Pill_Linked, Slider_Track_With_Knob, Block_NeedHelp, Button_DeleteAccount_*: all cut, unbound; owner shots 16/68 old overlap defects | toggle click, slider none | WH bind |
| 64 | Tutorial / guided cues (arrows, callouts, advisor) | none approved (UX_3D_GAP_AUDIT D: "need a reference first") | none | GuidedTutorial/*.cs, TutorialCalloutView.cs (UI/Story 2D) | no capture (UNVERIFIED) | callout frame, pointer arrow, highlight ring, advisor portrait: NO 3D piece, no mock | pointer pulse/focus code-driven (TutorialPresentationMotionAdapter) | UX needs mock first |
| 65 | Loading / splash | none | LoadingSigilV1 (2D 8 unused) | LoadingSigilOverlay.cs | UNVERIFIED | 3D sigil absent | sigil frames exist | low |
| 66 | Toasts, tooltips, scrollbars, back button, close X | UX `Chrome3DV1` | Chrome3DV1 (16) | only Toast_Plate + Scrollbar_* bound; Back_Normal/Pressed prefix grep 0; Icons3D Icon_Back used instead | back arrow in captures = plain dark hex (not 3D plate) | exists, unbound: Back_*, Tooltip_Frame, Dot_Notification, Button_Plus, Socket_* | toast slide-in exists? UNVERIFIED | WH/CR bind |
| 67 | Empty / error / offline states | `EMPTY` none; EmptyStatesV1 (2D 6) | Chrome3DV1 Toast_Plate | UIEmptyState.cs (2D EmptyStatesV1), Guild uses Toast_Plate | chat.png "Messages could not be loaded" + RETRY SAFELY = text in frame | 3D empty-state illustration set: NO (only 2D EmptyStatesV1) | none | UX (optional) |
| 68 | Account restricted / maintenance / update-required | UX91 "Account Restricted" REJECTED -> UX-92 | none | UNVERIFIED | none | no approved mock | none | OWNER |
| 69 | Debug / DEMO DATA badge | n/a | n/a | review build only | badge overlaps header in old shots (G2/G3) | n/a | n/a | CR |

---------------------------------------------------------------------
## 2. PROVEN-MISSING UX art pieces (deduplicated; mock region compared with kit piece names)

"Proven" = I compared the mock region to the kit's piece list (and, for Battle3DV1/VeinRelay3DV1, to a contact sheet of the pieces). Pieces that already exist but are unbound are in section 3, not here.

| # | Missing piece | Mock evidence | Checked in (no match) |
|---|---|---|---|
| M1 | Battle left SPELL rail frame (4 vertical spell sockets, glow) | UX80_BattleFormationV3 left column | Battle3DV1 Rail_Reserve is a card rail; BattleArenaV3 BA_SpellRail is 2D; live capture shows status icons not spells |
| M2 | Battle player/enemy AVATAR RING + HP bar frame, 3D | UX80_BattleInfightHUD top corners | Battle3DV1 Plate_Lane_* only; BA_AvatarRing_* are 2D |
| M3 | Energy orb with value ("8 / 10") + spell button row (4 tiles with cost pips) | UX80_BattleInfightHUD bottom | Battle3DV1 (12 pieces) has none; BattleArenaV3 BA_Orb_* are timeline orbs |
| M4 | Battle small buttons 3D: HOME, RESET, AUTO, SPEED xN, START BATTLE (green large), AUTO BATTLE toggle | UX80_BattleFormationV3 bottom bar | Battle3DV1 has only Cancel/Confirm; live shows 2D orange/gold/green plates |
| M5 | Combat lane unit plate (name, HP bar, dots) + ATK/OVF chip + hand-card tile frame, 3D | UX80_BattleInfightHUD left/right lane strips | BA_Chip_*, B2_HandCard_* are 2D |
| M6 | Right hand/reserve rail with scroll track + "Hand N" tab, 3D | UX80 right rail | Rail_Reserve has no scroll track / count tab |
| M7 | Home bottom navigation buttons (STORY / CARDS / VANGUARD / BUILD) 3D | `HOME\Home_Approved_02_home.png`, owner shot 2/37 | Chrome3DV1 has no nav button; Icons3D are glyph icons |
| M8 | Home chapter-progress / quest card and chat-bar shell, 3D | owner shots 36/37 | HomeV3 2D only; Quests parchment panel is a different shape |
| M9 | Empire building state plates (6 states), medallions, timer, collect badge, resource HUD, BUILD button, 3D | `EMPIRE\Empire_BuildingPlateStates_SAMPLE_1920x1080.png`, `Empire_ResourceHUD_SAMPLE` | EmpireStatesKit is 2D (60 pieces); no 3D counterpart in any *3DV1 |
| M10 | Per-building clean backdrop for building detail (palace/lit) | UX75_EmpireBuildingSideSheet | EmpireBuildingSheet3DV1 has no backdrop piece; capture is black |
| M11 | Memory Expedition TILE set (back, front frame, matched glow) | none approved; MemoryExpedition_SelectionShell only shows empty arches | ExpeditionScreens3DV1, MemoryExpeditionV1 have arches/round frames only |
| M12 | War Room: 5 record frames (locked/solved/open), progress dots; puzzle board tiles, unit tokens, move arrows, objective checklist panel, HINT/RESET/COMPLETE | UX41_WarRoom_Revised, UX78_WarRoom_TacticalPuzzle | no WarRoom3DV1 exists; TacticalPuzzleV1 is 2D |
| M13 | Vein Relay hall backdrop (3 pedestals/conduits) + "GOOD FLOW" plate | UX76_VeinRelay | VeinRelay3DV1 sheet: orbs, bars, cards, buttons, arrows; no backdrop, no pedestal, no flow plate |
| M14 | Bazaar table row, filter dropdown, pagination, sell form, credit-store tile, transaction row, coin hero | UX82_Bazaar_Browse, UX84_Bazaar_Wallet | Bazaar3DV1 (9) only shell/tile/ribbons/wallet |
| M15 | Events hero banner + festival pass strip + 6-day medallion variants with event art | UX63_Events, UX41_EventsHub_Revised | ActivitiesHub3DV1 has rows/badges/buttons; no hero or festival strip |
| M16 | Friends ACCEPT / DECLINE small buttons, gift-box panel, kebab menu | UX81_Friends | Friends3DV1 (11): rows, tabs, avatar rings, Add button, search |
| M17 | Chat channel icon set 3D (World, Guild, Party, System, Trade, Recruit) + report popover frame | UX81_ChatDrawer | MailChat3DV1 has rows/bars/send; only 2D Chat_ChannelIcon_* in `SOCIAL\` |
| M18 | Pack-open 3D set: card back, rarity reveal frame (check Cards3DV1 Frame_Rarity first), high-pull tag, revealed counter | `SHOP\09_CardReveal_ApprovedReference`, `CORE\PackOpen_*` | PackOpenKit is 2D; Result3DV1 has one Reveal_Card_Frame |
| M19 | Quests PERMIT side card + 7th-day laurel chest panel (if owner reverses C1) | UX73_Quests, UX41_QuestsHub | DailyLogin3DV1 has Medallion_Day7_* only |
| M20 | Tutorial callout frame / pointer / highlight ring / advisor | none (no mock) | no kit; mock needed first |
| M21 | Per-trial painted scenes for Command Circuit cards (3 trials) | UX76_CommandCircuit | capture reuses Vanguard thumbnails |
| M22 | Merchant / barmaid 3D portrait if portraits must be 3D | UX72_Supplies, UX64_Tavern | Shop3DV1 Frame_Merchant empty; Tavern backdrop has none |
| M23 | Evolution success reveal card-swap plate (post-evolve) | UX89 evolve panel | none; Cards3DV1 Evolution_* are the pre-evolve panel only |
| M24 | Level-2 campaign maps + spot layouts for chapters beyond 1; extra story-stage backdrops | `Camaign\Level2_Maps\` has CH1_01..06 only | UNVERIFIED how many chapters the beta ships |
| M25 | Spell target reticle / lane highlight 3D (Battle spell cast) | UX80_BattleEffectsSheet | none |
| M26 | Dragon (four-legged feral) Lineup figure, R1-R5 rank emblems | owner D415/D413b | pending UX-165 / UX-164 owner decisions |

NOT missing (CC13 UX-197 confirmed; I agree): Spell Library pieces (SpellLibrary3DV1/SpellLoadoutKit/SpellObjects3DV1 cover the mock list), Guild Members pieces, Shop pack detail pieces (BUY states added), World Map reward row (added). Missing there is design choice (Spell Library hall vs grid), not art.

---------------------------------------------------------------------
## 3. Existing kits that are UNBOUND or mostly unbound (CR/WH work, no new art)

Zero references in `Assets/Scripts` (verified by grep of the folder name):

| Kit | Pieces | Intended screen | Notes |
|---|---|---|---|
| Battle3DV1 | 12 | Battle placing/combat | Board_Tiered_3Lane, Button_Cancel/Confirm, Plate_Lane_*, Rail_Reserve, Bar_Timeline, Marker_Reinforcements. CR |
| Tavern3DV1 | 40 | Tavern / Missions | incl. Backdrop_Tavern_Clean. CR-172.2 |
| VeinRelay3DV1 | 31 | Vein Relay | needs backdrop + pedestals first (M13) |
| ActivitiesHub3DV1 | 52 | Events hub (rows, bars, badges) and retired Activities | bind to EventsPresenter |
| AcademyResearch3DV1 | 35 | Academy research panel | blocked by research design |
| Bazaar3DV1 | 9 | Bazaar | gated |
| Shop3DV1 | 34 | Shop detail panels, Buy, wells, odds, permit | ShopV2 chosen earlier; Detail_Panel/Rewards_*/Well_*/Buy_* all unbound |

Bound but with many pieces unbound (suspects; some are dynamic names, see Reading rules):

| Kit | Bound / total pieces named | Unbound pieces that matter |
|---|---|---|
| Chrome3DV1 | 3/16 | Back_*, Wallet_Pill_*, SideRail, Socket_*, TabTrio_*, Tooltip_Frame, Dot_Notification, Button_Plus |
| Cards3DV1 | ~12/99 | Card_Tile_*, Frame_Rarity1..7, Chip_*, Class_*, Deck_Slot_*, Deck_Tab_*, Evolution_NeedHave_*, Evolution_Step_Track, Stars_*, Medallion_Socket_1..4 |
| MailChat3DV1 | 6/29 | all Row_Parchment_*, Panel_Letter, Slot_Attachment_*, Button_Delete_*, Row_Channel_Dark, Row_Message_Dark, Bar_Input_Dark, Seal_Frame_* |
| Settings3DV1 | 9/35 | Panel_Section_*, Icon_Section_*, Slider_Track_With_Knob, Pill_Linked, Button_DeleteAccount_*, Block_NeedHelp |
| LoginOnboarding3DV1 | 7/20 | Button_Provider_*, Field_Input_*, Rule_Or (Age gate + Link account) |
| FrontierHub3DV1 | 1/37 | everything (Frontier tab strip, rows, cards, icons) |
| ExpeditionScreens3DV1 | 2/14 | Arch_Frame_*, Round_Frame_*, Plate_Name_Arch_*, Panel_Objective (Memory/Empire/Guild Expedition) |
| GuildResearchExpedition3DV1 | 22/58 | Research_Icon_*, Research_Badge_Tier_*, Expedition_Icon_*, Expedition_Row_* |
| Avatar3DV1 | 10/32 | SideTab_*, TabSocket_*, Socket_Round_*, Ring_* |
| WorldMap3DV1 | 9/24 | Button_Expand_*, Button_Discover_*, Compass_Rose, Frame_Minimap, Fog_Veil, Plate_Wide_Title, Row_Rewards_Blank |
| CommandCircuit3DV1 | 10/25 | Bar_Progress_*, Icon_*_Gold/Blue, Row_* |
| DailyLogin3DV1 | 16/30 | Row_Quest_A/B, Button_Go_Blue, Plate_DayName |
| Lineup3DV1 | 11/24 | Cell_Frame_1..9, Banner_Left/Right, NamePlate_Selected |
| EmpireBuildingSheet3DV1 | 7/15 | Button_Upgrade_*, Chip_*, Badge_Level |
| GuildRankings/Store/DonationsEmbassy/Members | 11/28, 11/29, 10/24, 17/22 | glow rows, tiles, seat pieces |
| Result3DV1 | bound dynamically (Style(...,"Button_Retry")) | Reveal_Card_Frame unbound |
| Campaign3DV1 | 14/21 | Next_Stage_Arrow_*, Node_Open |

Still-loaded 2D kits with NO 3D replacement (counts from grep of `UI/<Kit>/`): CardKitV2 + CardTiles (cards everywhere + hand), BattleArenaV3 + BattleKit + BattleKitV2 (Battle), EmpireStatesKit (7 files), HomeV3 (23 files), PackOpenKit + PackOpen (reveal), TacticalPuzzleV1 (War Room), MissionsV2 + Slots (Tavern/Cargo/Vein), MemoryExpeditionV1 (Memory), SocialKit (Chat), EmptyStatesV1, StatusIcons, EnemyCrestsV1, SharedFoundation (5 files, defaults). Source: `docs/2D_TO_3D_AUDIT_2026-10-16.md` section B, re-checked by grep.

---------------------------------------------------------------------
## 4. Animation / effect gaps NOT covered by the existing sheets

Existing supply (verified present in `Assets/Resources`): UI/VFX/Sheets (20 spell/battle 8-frame sheets), UI/RewardFx (coin/gem/material bursts, 7 rarity stills, runes, shafts, confetti/sparkle unwired), UI/Effects An7b (rain, snow, leaves, fog, shimmer, tap ripple, found item, level-up pillar, upgrade dust, reveal rare/legendary), An12 (scaffold glow, completion flash), An17 (victory confetti, reveal epic), Empire/Fx (banner, chimney, forge glow, sparks, torch), Empire/Ambient (birds, banner, quarry, west walker, torch, sparring), Empire/Living NPC strips, Home/Ambient (2 cloud layers, 3 dragons, light shafts), Standees/Anim (idle warrior/goblin/archer_elf, select warrior/archer_elf). Engine only: ShineSweepDriver (wired in CollectionPresenter, DailyLoginQuests.Kit, ShopPresenter only), AmbientParticlesDriver (via ShineSweep), PressFeedback, RewardEffectDriver (PackOpenOverlay only), SheetLoopDriver (Spell Library). MOTION_COVERAGE_AUDIT rows 1-9 remain MISSING for ambient/shine/spectacle (only Collection/Daily/Shop got shine since).

PROPOSAL list (no generation without owner approval, register 2026-10-16):

| # | Gap | Where seen | Not covered because |
|---|---|---|---|
| A1 | Card-figure unit animation: attack lunge, hit, death, cast (85 figures; Figures3D are stills, 5 clips exist) | Battle combat, Lineup, Avatar | Standees/Anim = 3 idle + 2 select clips; combat motion is code transform (CombatFx/StandeeMotion) |
| A2 | Enemy / boss figure animation + Enemy HUD "animation not text" (register 2026-08-27) | Battle top-right | none exist |
| A3 | Defeat sequence (embers/ash fall, banner crack) and Victory banner drop + reward-tile stagger | Result | only victory_confetti exists |
| A4 | Chest open (closed -> opening -> burst) and card flip; Evolution success burst | Pack reveal, Daily day-7, Cards | PackOpen_* are 3 stills; no flip/evolve sheet |
| A5 | Claim-to-wallet fly (coin/gem/material trail), quest tick pop, claim stamp | Quests, Mail, Battle Pass, Guild | bursts exist, trails do not |
| A6 | Per-spell cast effects for 36 spells (10 families + generic today); wire Ice_Explosion, Poison_Cloud, Resurrection_Glow only with a spell design | Battle | docs/EFFECTS_WIRING_AUDIT |
| A7 | Status-effect aura loops (burn, regen, rage, shield) on units | Battle | StatusIcons are static; Shield_Bubble only |
| A8 | Ambient loops for hall/study backdrops: candle flicker, dust motes, banner flutter, crystal glow (Quests lion study, Guild halls, Settings sunset, Spell Library, Vanguard, Lineup hall, Story, World Map clouds/ships) | all non-Empire screens | Empire/Home only have ambient |
| A9 | Screen shine / tier-2 sweep and tile hover on Home, Vanguard, Guild, Avatar, Settings, Events, Battle Pass, Deck | listed screens | ShineSweepDriver bound on 3 presenters |
| A10 | Memory tile flip/match/mismatch; Vein Relay energy beams + orb charge + GOOD FLOW burst; Command Circuit clear stamp; War Room token move + solved flash; Cargo caravan move | Frontier | no sheets; needs M11-M13 art first |
| A11 | Tavern barmaid idle/blink; Avatar figure idle for the other ~83 figures; Story portrait blink | Tavern, Avatar, Story | only 2 select clips exist |
| A12 | World Map: node capture burst, fog lift, territory ring pulse; Campaign stage-clear star pop and path-draw to next stage | World Map, Campaign | SpotPulse only |
| A13 | Guild ceremonies: office appoint, rank promotion, donation charge fill, research complete (UI_Animation_Readiness addition) | Guild | none |
| A14 | Empire: crane/work-site loop on constructing buildings; upgrade-complete burst on the plate; East walker re-check; 3 NPC roles at >=80 px (D420) | Empire | An12 glow only |
| A15 | Tutorial pointer/hand and advisor idle | Tutorial | code-driven pulse only; no art |
| A16 | Chapter 2+ opening cinematics | Story | only Ch2 shot approved |

---------------------------------------------------------------------
## 5. The 15 most player-visible gaps (ranked)

| Rank | Gap | Why it is first | Evidence | Fix owner |
|---|---|---|---|---|
| 1 | Battle board + HUD are 2D (flat slot frames, 5 flat button plates, flat avatar rings/HP bar, status rail instead of spell rail) while Battle3DV1 sits unbound | the core loop is every minute of play | `artifacts\mock_battle_placing_4207b72e\battle_placing.png` vs UX80_BattleFormationV3 | UX M1-M6, then CR bind Battle3DV1 |
| 2 | Combat has no unit animation (static figure sprites, code lunge only) and no defeat/victory spectacle beyond confetti | the first thing a new player watches | `Assets/Resources/UI/Standees/Anim` (5 clips); A1-A3 | AN (approval), CR |
| 3 | Card frames/tiles everywhere (grid, hand, deck, reveal) are 2D CardKitV2/CardTiles; Cards3DV1 frames/tiles/chips unbound | seen on every card screen | `mock_cards_4207b72e\cards.png`; prefix grep Frame_Rarity/Card_Tile = 0 | CR bind |
| 4 | Pack open / chest reveal is 2D and never captured; no chest-open or flip animation | the purchase/gacha payoff moment | `PackOpenKitView.cs`, `UI/PackOpen` stills | CR bind, UX M18, AN A4 |
| 5 | Home bottom nav / wallet / side rail / chapter card / chat bar are flat 2D (Chrome3DV1 wallet+rail unbound) | first screen after landing | `mock_home_4207b72e\home.png`; M7, M8 | UX M7/M8, WH bind |
| 6 | Quests/Daily: empty reward rings, grey CLAIM, 6 dim medallions, no Permit card | daily loop screen | `mock_quests_4207b72e\quests.png` vs UX73_Quests | WH bind (Medallion_Socket, Row_Quest, Button_Go) |
| 7 | Shop right detail panel EMPTY (no rewards/odds/pity/BUY) although Shop3DV1 has it | monetisation | `mock_shop_packs_4207b72e\shop_packs.png`; Shop3DV1 0 refs | WH bind |
| 8 | Empire map plates/HUD still 2D EmpireStatesKit; building detail on a black void | the home world | owner 24/38; M9, M10 | UX M9/M10 |
| 9 | Settings: floating rows over backdrop, kit panels/icons/sliders unbound | every player opens it | `mock_settings_4207b72e\settings.png` | WH bind |
| 10 | Frontier: flat blue tab capsules (TabTrio unbound), Vein Relay empty panel, Cargo flat rows, Tavern 2D, War Room transparent frames | whole Frontier feels unfinished | owner 6/30/33/34/32; M11-M13 | WH bind + UX M12/M13 |
| 11 | Chat and Mail are blue-stone frames, not the parchment/dark-drawer mocks | social retention | `chatmail_cd972ec3\chat.png`, `mail.png` | WH bind (pieces exist), UX M17 |
| 12 | Events hub / Battle Pass: flat dev-text boxes, ActivitiesHub3DV1 + no hero banner | live-ops surface | owner 67 | WH bind, UX M15 |
| 13 | No ambient/shine/spectacle on 9 of 16 screens (motion audit) | "whole game feels alive" owner directive | `docs/MOTION_COVERAGE_AUDIT_2026-10-14.md` | AN (approval) |
| 14 | Age gate, Link account, Delete account, Report/Block modals still flat DeckShellKit | first-run and policy flows | AgeScreenPresenter.cs etc.; pieces exist | CR bind |
| 15 | Memory Expedition arches have no tiles; War Room puzzle board and records have no 3D set | whole features without core art | `memory.png`; M11, M12 | UX M11/M12 |

## 6. Unverified / open
- No capture exists for: Friends, Battle Pass, Events, Tavern (new), Vein Relay (new), Cargo (new), War Room, Academy, Empire Expedition, Bazaar, Permit, Age/Link/Delete/Report, tutorial, pack reveal, spell cast, World Map selected-node state. Harness cannot play effects (EditMode).
- Chapter count shipped in beta and whether chapters >1 have Level-2 maps/story backdrops: not verified.
- "Unnamed piece" lists use a text grep; dynamic names produce false negatives (Result3DV1 buttons, DailyLogin medallions). Prefix greps for Frame_Rarity, Deck_Slot, Tab_Deck, Card_Tile, Wallet_Pill, Back_Normal, TabTrio, SideRail returned 0.
- Spell Library (hall vs grid) and Landing providers are owner decisions, not art tasks.
