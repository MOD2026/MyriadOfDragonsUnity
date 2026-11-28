# Approved-art coverage audit

**Repo:** `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`  
**Audited HEAD:** `76e3611416171068674ee472801b5c26fb7c16c8`  
**Sources:** `docs/NAV_BLUEPRINT_V4_2026-10-14.md`, `docs/OWNER_SS_GAP_LIST_2026-10-14.md`, approved library `C:\Users\zihan\.codex\UIUX_ART_LIBRARY_CLEAN_2026-10-04\APPROVED_ART`.  
**Method:** filename/path inventory plus code/resource-path comparison. No Unity run, visual claim, code edit, asset edit, deletion, or lock-file operation.

Contact sheets were generated under `C:\Users\zihan\.codex\UIUX_ART_LIBRARY_CLEAN_2026-10-04\TO_REVIEW\AUDIT_CONTACT_SHEETS\`, one 640px-wide PNG per non-empty approved-art folder. The suffix printed in each thumbnail is the source file basename truncated for legibility.

## Screen coverage, sorted by approved art not currently bound first

“Installed” means a matching cut piece or kit file exists under `Assets/Resources/UI`; “used” means a matching runtime resource path or presenter binding was found. A painted reference or mockup is not counted as a runtime binding.

| Priority | Screen / route from NAV V4 | Approved reference folder(s) / example full path | Full-screen baked vs pieces | Cut pieces installed | Game currently uses approved art? | Result |
|---:|---|---|---|---|---|---|
| 1 | Guild Store | `...\APPROVED_ART\GUILD\` and `...\APPROVED_ART\SHIPPING_SHELLS_V1\` | mostly painted/reference pieces | no confirmed matching runtime store kit | no store route in current real build | APPROVED REF, UNUSED |
| 2 | Academy / Empire Research | `...\APPROVED_ART\EMPIRE\` | painted panels and research references | no authored research-node runtime set; NAV says no nodes | no | APPROVED REF, UNUSED |
| 3 | Guild Research | `...\APPROVED_ART\GUILD\` | painted tree/panel pieces | placeholder runtime exists, approved tree not bound | no usable content | APPROVED REF, UNUSED |
| 4 | Rankings / Social board | `...\APPROVED_ART\SOCIAL\` | screen/reference pieces | partial `ChatSocialV1`/`CC10` runtime assets | no real-build route | APPROVED REF, UNUSED IN REAL |
| 5 | Frontier World Map / Territory | `...\APPROVED_ART\WORLDMAP_HOTSPOT\` | painted map/hotspot pieces | partial `CC10/WorldMap` assets | demo/SN only | APPROVED REF, DEMO-ONLY |
| 6 | Frontier Missions | `...\APPROVED_ART\EXPEDITION_RUNTIME\`, `...\APPROVED_ART\EMPIRE\` | painted shells plus cut panels | partial `ExpeditionKit`/`CC10` | demo/SN only | APPROVED REF, DEMO-ONLY |
| 7 | Guild Expedition | `...\APPROVED_ART\EXPEDITION_RUNTIME\`, `...\APPROVED_ART\GUILD\` | painted/reference pieces | partial `GuildExpeditionV1` | demo/SN only | APPROVED REF, DEMO-ONLY |
| 8 | Vein Relay | `...\APPROVED_ART\EXPEDITION_SELECTION\` | shell/reference | partial Frontier/Cc10 resources | demo/SN only; route may clip | APPROVED REF, DEMO-ONLY |
| 9 | War Room / Tactical Puzzle | `...\APPROVED_ART\SCREENS_PAINTED\`, `...\APPROVED_ART\FEATURES\` | painted cards/panels | `TacticalPuzzle`/`TacticalPuzzleV1` exists, approved plates not confirmed bound | demo/SN only | APPROVED REF, PARTIAL |
| 10 | Command Circuit | `...\APPROVED_ART\FEATURES\` | painted circuit panels | `FeatureCircuit`/`SoloCircuitV1` exists | real hub route exists | APPROVED REF, PARTIAL |
| 11 | Memory Expedition | `...\APPROVED_ART\EXPEDITION_RUNTIME\` | painted screen/background pieces | `MemoryExpedition`/`MemoryExpeditionV1` exists | real hub route exists | APPROVED REF, PARTIAL |
| 12 | Guild Landing | `...\APPROVED_ART\GUILD\` | painted shell and cut panels | `GuildLandingV1` exists | SN-gated | APPROVED REF, DEMO/SN |
| 13 | Guild Offices / Management | `...\APPROVED_ART\GUILD\` | painted shell/pieces | `GuildOfficesV1`, `GuildMembersOffices` exist | SN-gated | APPROVED REF, DEMO/SN |
| 14 | Shop Packs | `...\APPROVED_ART\SHOP\`, `...\APPROVED_ART\SHIPPING_SHELLS_V1\` | painted shop/package pieces | `ShopV1`, `ShopKit`, `ShopV2`, `PackOpen` exist | yes, but exact approved-piece binding is mixed | APPROVED REF, PARTIAL |
| 15 | Shop Supplies/Stamina | `...\APPROVED_ART\SHOP\` | painted status/empty wells | `ShopV1` and shared icons exist | yes | APPROVED REF, PARTIAL |
| 16 | Events | `...\APPROVED_ART\RESULT_DAILY_PASS\`, `...\APPROVED_ART\SCREENS_PAINTED\` | painted event/pass panels | `EVENT`, `PassKit`, `BattlePassV1` exist | yes | APPROVED REF, PARTIAL |
| 17 | Battle Pass | `...\APPROVED_ART\RESULT_DAILY_PASS\` | painted reward/pass pieces | `PassKit`, `BattlePassV1`, `RewardFx` exist | yes | APPROVED REF, PARTIAL |
| 18 | Daily Login / Quests | `...\APPROVED_ART\RESULT_DAILY_PASS\` | painted wells/plates | `DailyLoginQuestsV1`, `DailyLoginQuests` exist | yes | APPROVED REF, PARTIAL |
| 19 | Result / reward settlement | `...\APPROVED_ART\RESULT_DAILY_PASS\`, `...\APPROVED_ART\VFX\` | painted result plus cut VFX | `ResultKit`, `RewardFx` exist | result code uses result assets | APPROVED REF, PARTIAL |
| 20 | Campaign map | `...\APPROVED_ART\Camaign\` (library spelling), `...\APPROVED_ART\WORLDMAP_HOTSPOT\` | large painted map plus cut nodes/connectors | `CampaignKit`, `CampaignMapV1` and connectors exist | yes | APPROVED REF, USED/PARTIAL |
| 21 | Campaign stage detail | `...\APPROVED_ART\Camaign\` | painted modal/panel pieces | `Campaign_StagePanel_FrameRing`, stage info and reward slots installed | yes | APPROVED REF, USED |
| 22 | Story dialogue | `...\APPROVED_ART\STORY\` | painted story frames/backgrounds and portraits | `StoryKit`, `StoryBackdrops`, `AvatarStory` exist | yes | APPROVED REF, USED |
| 23 | Battle formation | `...\APPROVED_ART\BATTLE\`, `...\APPROVED_ART\CARD_UI\` | cut battle frame/card pieces | `BattleKit`, `BattleArenaV3`, `CardKitV2` exist | yes | APPROVED REF, USED |
| 24 | Battle combat | `...\APPROVED_ART\BATTLE\`, `...\APPROVED_ART\VFX\` | cut frame/VFX pieces | `Battle`, `BattleKit`, `BattleArenaV3`, `VFX` exist | yes | APPROVED REF, USED/PARTIAL |
| 25 | Battle result | `...\APPROVED_ART\RESULT_DAILY_PASS\`, `...\APPROVED_ART\BATTLE\` | painted result shell plus VFX | `ResultKit` and battle result assets exist | yes | APPROVED REF, USED |
| 26 | Collection / Cards | `...\APPROVED_ART\CARD_ART\`, `...\APPROVED_ART\CARD_UI\`, `...\APPROVED_ART\Deck builder\` | card art plus cut frames/UI | `CardKitV2`, `CardTiles`, `CardArt` exist | yes | APPROVED REF, USED/PARTIAL |
| 27 | Deck Builder / Formation | `...\APPROVED_ART\Deck builder\`, `...\APPROVED_ART\CARD_UI\` | cut shells/frames and card pieces | `DeckBuilderKit`, `CardKitV2` exist | yes | APPROVED REF, USED |
| 28 | Evolution | `...\APPROVED_ART\CARD_UI\`, `...\APPROVED_ART\VFX\` | cut card/evolution controls | CC10 evolution atlases/runtime cells exist | yes through Collection | APPROVED REF, PARTIAL |
| 29 | Avatar | `...\APPROVED_ART\AVATAR\`, `...\APPROVED_ART\STORY\` | painted backdrop plus cut kit pieces | `AvatarKit`, `AvatarStory`, portraits exist | yes | APPROVED REF, USED |
| 30 | Spell Loadout | `...\APPROVED_ART\SPELLS\`, `...\APPROVED_ART\AVATAR\` | painted/cut orb and loadout pieces | `SpellLoadoutKit`, `SpellLoadoutV1`, `SpellLoadout` exist | yes | APPROVED REF, USED/PARTIAL |
| 31 | Empire living scene | `...\APPROVED_ART\EMPIRE\`, `...\APPROVED_ART\SCREENS_PAINTED\` | large painted terrain plus separate state pieces | `Empire`, `EmpireStatesKit`, terrain exist | yes, current living-scene path | APPROVED REF, USED/PARTIAL |
| 32 | Empire building detail | `...\APPROVED_ART\EMPIRE\` | painted shell plus cut panels | `EmpireBuildingDetailV1` exists | yes | APPROVED REF, USED |
| 33 | Home | `...\APPROVED_ART\HOME\`, `...\APPROVED_ART\SCREENS_PAINTED\` | large painted home plus tiles | `Home`, `HomeV3`, shared UI exist | yes | APPROVED REF, USED/PARTIAL |
| 34 | Startup / loading | `...\APPROVED_ART\CORE\`, `...\APPROVED_ART\SCREENS_PAINTED\` | full-screen/loading art | `StartupSoftLanding`, `LoadingSigilV1` exist | yes | APPROVED REF, USED |
| 35 | Settings | `...\APPROVED_ART\SETTINGS\` | painted shell and cut settings controls | `SettingsKit`, `QuestsSettingsV1` exist | yes | APPROVED REF, USED/PARTIAL |
| 36 | Social drawer / Chat / Friends / Mail | `...\APPROVED_ART\SOCIAL\` | painted social panels and cut tabs | `SocialKit`, `ChatSocialV1`, `FriendsV1`, `MailInboxV1` exist | only SN/age-gated; not real default | APPROVED REF, DEMO/SN |
| 37 | VIP | `...\APPROVED_ART\SHOP\`, `...\APPROVED_ART\SCREENS_PAINTED\` | painted/reference | `VipSubscriptionV1/V2` exists | no real route | APPROVED REF, UNUSED REAL |
| 38 | Bazaar | `...\APPROVED_ART\SHOP\`, `...\APPROVED_ART\SOCIAL\` | painted/reference | `BazaarV1` exists | no real route | APPROVED REF, UNUSED REAL |
| 39 | Age gate | no dedicated approved folder identified; possible `SCREENS_PAINTED` references only | unknown/full panel | `AgeScreenPresenter` runtime exists | yes, but no dedicated approved reference located | NO DEDICATED APPROVED REF |
| 40 | Academy content screen | `...\APPROVED_ART\EMPIRE\` only general references | painted/reference | no research nodes or final Academy tree runtime | no | NO SPECIFIC APPROVED REF |

## Top unused approved references

These are approved-library references for routes that NAV V4 says are unreachable in a real build, or for which no matching runtime binding was found. They are not deletion candidates.

1. Guild Store kit/panel references (`APPROVED_ART/GUILD`)
2. Academy/Empire Research tree references (`APPROVED_ART/EMPIRE`)
3. Guild Research tree references (`APPROVED_ART/GUILD`)
4. Rankings table references (`APPROVED_ART/SOCIAL`)
5. World Map hotspot references (`APPROVED_ART/WORLDMAP_HOTSPOT`)
6. Territory layer references (`APPROVED_ART/WORLDMAP_HOTSPOT`)
7. Frontier Missions shell references (`APPROVED_ART/EXPEDITION_RUNTIME`)
8. Guild Expedition shell references (`APPROVED_ART/EXPEDITION_RUNTIME`)
9. Vein Relay selection/runtime references (`APPROVED_ART/EXPEDITION_SELECTION`)
10. War Room plate references (`APPROVED_ART/FEATURES`)
11. Command Circuit alternate painted panels (`APPROVED_ART/FEATURES`)
12. VIP subscription screen references (`APPROVED_ART/SHOP`)
13. Bazaar screen references (`APPROVED_ART/SHOP`)
14. Guild Management white-circle replacement references (`APPROVED_ART/GUILD`)
15. Guild Store repeated-cart replacement references (`APPROVED_ART/GUILD`)
16. Frontier Tavern/NPC/Journal references (`APPROVED_ART/NPC`, `EXPEDITION_RUNTIME`)
17. Permit finale screen references (`APPROVED_ART/SCREENS_PAINTED`)
18. Academy individual-node references (`APPROVED_ART/EMPIRE`)
19. Unbound Battle Pass premium/status references (`APPROVED_ART/RESULT_DAILY_PASS`)
20. Unbound purchase/pack spectacle references (`APPROVED_ART/SHOP`, `VFX`)

## Library inventory and contact sheets

| Approved folder | Files | Contact sheet |
|---|---:|---|
| SCREENS_PAINTED | 204 | `TO_REVIEW/AUDIT_CONTACT_SHEETS/SCREENS_PAINTED_contact_sheet.png` |
| ICONS | 113 | `.../ICONS_contact_sheet.png` |
| Deck builder | 98 | `.../Deck_builder_contact_sheet.png` |
| EMPIRE | 95 | `.../EMPIRE_contact_sheet.png` |
| SHOP | 93 | `.../SHOP_contact_sheet.png` |
| GUILD | 91 | `.../GUILD_contact_sheet.png` |
| Camaign | 72 | `.../Camaign_contact_sheet.png` |
| CARD_ART | 72 | `.../CARD_ART_contact_sheet.png` |
| SOCIAL | 72 | `.../SOCIAL_contact_sheet.png` |
| RESULT_DAILY_PASS | 53 | `.../RESULT_DAILY_PASS_contact_sheet.png` |
| SPELLS | 47 | `.../SPELLS_contact_sheet.png` |
| WORLDMAP_HOTSPOT | 41 | `.../WORLDMAP_HOTSPOT_contact_sheet.png` |
| SHIPPING_SHELLS_V1 | 34 | `.../SHIPPING_SHELLS_V1_contact_sheet.png` |
| BATTLE | 34 | `.../BATTLE_contact_sheet.png` |
| AVATAR | 33 | `.../AVATAR_contact_sheet.png` |
| CARD_UI | 29 | `.../CARD_UI_contact_sheet.png` |
| SETTINGS | 18 | `.../SETTINGS_contact_sheet.png` |
| VFX | 17 | `.../VFX_contact_sheet.png` |
| STORY | 15 | `.../STORY_contact_sheet.png` |
| HOME | 13 | `.../HOME_contact_sheet.png` |
| Other small folders | 1–6 each | same audit directory; see generated filenames |

The approved reference library contains both full-screen flattened images and separable pieces. A full-screen reference is never treated as a runtime binding merely because its screen name matches. Exact per-piece promotion/binding still requires the UIUX visual acceptance gate and runtime composition review.
