# Owner art finder — 2026-10-15

This is a locator, not an art approval or binding change. Current choices follow `handover/UX_ART_INDEX_2026-10-15.md` and the locked register's one-kit-per-screen and APPROVED_ART-first rules. No art was moved, renamed, deleted, or edited.

| Screen | One current approved folder | Source board / reference location | Bound runtime kit |
|---|---|---|---|
| Home / Empire | `APPROVED_ART/HOME` for Home; `APPROVED_ART/EMPIRE` for Empire | `TO_REVIEW/UIUX_REWORK/HOME_KIT_V7` and `NEW_REFERENCES/EMPIRE_SCENE_UX109` | `Assets/Resources/UI/HomeV3`, `Home`, `Empire`, `EmpireStatesKit` |
| Avatar | `APPROVED_ART/AVATAR` | `TO_REVIEW/UIUX_REWORK/AVATAR_SPELLS_NATIVE_UX121` | `Assets/Resources/UI/AvatarKit`, `Avatar3DV1`, `AvatarStory` |
| Spell Library | `APPROVED_ART/SPELLS` | `TO_REVIEW/UIUX_REWORK/SPELL_LIBRARY_3D` | `Assets/Resources/UI/SpellLibrary3DV1`, `SpellLoadoutKit`, `SpellLoadoutV1` |
| Guild | `APPROVED_ART/GUILD` | Approved manifests: `APPROVED_ART/GUILD`; pending board `TO_REVIEW/UIUX_REWORK/ROOM_UX_155_Item02_MembersOffices_3D` | `Assets/Resources/UI/GuildLandingV1`, `GuildOfficesV1`, `GuildHallV1`, `GuildResearchV2` |
| Shop | `APPROVED_ART/SHOP` | `TO_REVIEW/UIUX_REWORK/SHOP_NATIVE_UX113` | `Assets/Resources/UI/ShopV1`, `ShopKit`, `ShopV2`, `PackOpenKit` |
| Lineup / Battle | `APPROVED_ART/BATTLE` | `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/BATTLE_ARENA_V3_LAYERS` | `Assets/Resources/UI/BattleKit`, `BattleKitV2`, `BattleArenaV3`, `BattleLaunchV1` |
| World Map | `APPROVED_ART/WORLDMAP_HOTSPOT` | `TO_REVIEW/UIUX_REWORK/EMPIRE_ZOOM` and `SCREENS_REVISED` | `Assets/Resources/UI/CC10/WorldMap`, `FrontierV2` (demo/SN-gated) |
| Cards / Figures | `APPROVED_ART/CARD_ART` for card art; `APPROVED_ART/CARD_UI` for frames | `TO_REVIEW/UIUX_REWORK/CARDS`, `CARDS_V3`, `NEW_REFERENCES/FIGURES3D_BATCH1` | `Assets/Resources/CardArt`, `Assets/Resources/UI/CardKitV2`, `CardTiles`, `Cards3DV1` |
| Buildings | `APPROVED_ART/EMPIRE/BUILDINGS_V2` | `APPROVED_ART/EMPIRE/BUILDINGS_V2` contact sheet; pending `TO_REVIEW/UIUX_REWORK/EMPIRE_BUILDINGS_PAINTED_V3` | `Assets/Resources/UI/Empire/Buildings3D`, `EmpireBuildingDetailV1` |
| Effects | `APPROVED_ART/VFX` for effects; `APPROVED_ART/BATTLE` for battle presentation | `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/BATTLE_EFFECTS`, `SPELL_OBJECTS_3D` | `Assets/Resources/UI/RewardFx`, `VFX`, `SpellObjects3DV1`, `Battle` |
| Cinematics | `APPROVED_ART/CINEMATICS` if populated; otherwise no approved-art folder | `Assets/Resources/Cinematics` plus `proof/animation_provenance` | `Assets/Resources/Cinematics/Chapter1` and `proof/animation_provenance`; cinematic masters remain separate from UI art |

## Important routing notes

- `APPROVED_ART` is the owner-approved reference source; `TO_REVIEW` boards are source/review material, not approval.
- The register requires one coherent 2D or 3D kit per screen. Do not mix a 2D painted backdrop with 3D figures or promote flat plates as stopgaps.
- The current real-build route does not expose every listed screen: World Map, Guild, Frontier, Bazaar, VIP, Guild Expedition and related social surfaces are gated or unreachable in the real configuration. Their runtime folders are retained and not treated as unused art.
- The Battle kit is already bound and is not a redo queue item.

## Proposal-only duplicate / old-version folders

These are not cleanup actions. Sizes are current directory totals and are listed for owner review only.

| Folder | Size | Why it looks old/duplicate |
|---|---:|---|
| `TO_REVIEW/UIUX_REWORK/HOME_KIT_V7` | 9.61 MB | UX index marks Home kit iterations superseded; preserve until owner confirms replacement |
| `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/FULLSCREEN_V2` | 12.89 MB | Spell Library painted V2 marked superseded by 3D direction |
| `TO_REVIEW/UIUX_REWORK/EMPIRE_BASE_UX128B` | 2.89 MB | Bare-land candidate; current Empire direction is living 3D scene |
| `TO_REVIEW/UIUX_REWORK/SCREENS_REVISED` | 70.07 MB | Mixed older revised-screen exports; contains multiple screens, so per-file review required |
| `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/SCREENS_REVISED` | 106.13 MB | Duplicate-named revised-screen export family; mixed ownership/content |
| `TO_REVIEW/UIUX_REWORK/SHOP_NATIVE_UX113` | 6.74 MB | Earlier shop-native delivery versus later UX129c pieces; still the indexed source board |
| `TO_REVIEW/UIUX_REWORK/SHOP_NATIVE_UX129C` | 4.34 MB | Later shop-piece variant; approval/binding must be checked piece-by-piece |
| `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/CARDS` | 2.46 MB | Card reference board, while approved card pieces live in CARD_ART/CARD_UI |
| `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/CARDS_V3` | 2.15 MB | Older card-frame iteration; approved runtime frames are CARD_UI/CardKitV2 |
| `TO_REVIEW/UIUX_REWORK/NEW_REFERENCES/EMPIRE_BUILDINGS_PAINTED_V3` | 11.77 MB | Later review buildings versus approved `EMPIRE/BUILDINGS_V2`; pending owner review |
| `TO_REVIEW/UIUX_REWORK/GUILD_MARKS_SHEET` | 2.72 MB | Review sheet, not the approved/bound Guild kit |

No proposal authorizes deletion or archival. Preserve all uncertain folders and all approved-art roots.
