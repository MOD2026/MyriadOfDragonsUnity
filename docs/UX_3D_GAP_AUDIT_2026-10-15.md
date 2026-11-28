# UX 3D gap audit (CC13, 2026-10-15)

Method: the owner's 63 newest screenshots (14 Oct x30, 15 Oct x33) were extracted from the old CC12 transcript and all 63 were opened on 4 contact sheets. Compared with: Assets/Resources/UI (30 `*3DV1` kit folders + Icons3D), the approved mock-ups (APPROVED_ART\SCREENS_PAINTED\Approved_2026-10-12 and 2026-10-12b), docs/SCREEN_MASTER_PLAN_2026-10-15.md and docs/ART_FINDER_2026-10-15.md. Integration HEAD f4b2767b+. No tests run.

"Bound" = the kit folder name appears in Assets/Scripts/**/*.cs (0 = cut but not wired).

## A. Kits that exist but are NOT bound (0 script references): bind work, NOT UX work
DailyLogin3DV1 (WH-69), EmpireBuildingSheet3DV1 (CR-162), Story3DV1, Tavern3DV1, VeinRelay3DV1, CommandCircuit3DV1, FrontierHub3DV1, ActivitiesHub3DV1 (MS-114), ExpeditionScreens3DV1, MailChat3DV1, LoginOnboarding3DV1, WorldMap3DV1 (CR-162), AcademyResearch3DV1 (0 refs although the UX guide calls it bound: verify). Known GUI-113 defects (owner-visible later): Story3DV1 Ring_Portrait content rect off-centre, Chip_Toggle_On rect overlaps knob, Plate_Name crest overlaps text well.

## B. Screens in the screenshots with NO usable 3D kit (UX work)
| Screenshot # | Screen | Evidence in the build | Mock-up | What is missing in 3D |
|---|---|---|---|---|
| 2, 6, 9, 11, 33, 34, 41, 48, 60 | Shared chrome: Home/Empire HUD, side rail, wallet pills, flat blue tab capsules (Missions / World Map / My Rankings), back arrows | Wallet differs on every screen; flat 2D blue capsules sit on 3D screens (one-kit rule broken) | UX77 (wallet pills with +), UX74, UX81 | wallet pill, back button, top tab capsule, side-rail socket, scrollbar, toast, tooltip, notification dot |
| 15, 54 | Shop and Supplies | Painted ShopV2 chrome, 3D chests only | UX63_ShopPacks, UX72_Supplies, UX77_CardPacks / Featured_Caches | banners, gem price plates, detail panel with odds + pity, Buy button, guarantee bar; Sigil Stone and Scout Bag objects |
| not in build (gated) | Bazaar | BazaarV1 2D only; owner 2026-10-12 says Phases 0-3 are in beta | UX63_Bazaar, UX82, UX84 x3 | listing tile, catalog shell, wallet panel, status ribbons |
| not in build | Battle result (victory/defeat), pack reveal | ResultKit 17 files 2D, PackOpen 5 files 2D | RESULT_DAILY_PASS approved kit (2D) | 3D banners, buttons, reward tiles, reveal frame |
| 17, 18, 32 | Campaign map and stage card | Campaign3DV1 (5 pieces: gothic frame + medallion nodes) does NOT match the mock: UX75 shows a torn-parchment floating stage card on a banner pole, 3 star sockets, ENTER arrow button, black banner nodes on stone pedestals and a "To Stage N+1" arrow | UX75 | parchment stage card, banner node markers (4 states), ENTER button, next-stage arrow |

## C. Screens with a kit and nothing for UX to draw (reuse / bind)
Quests + Daily Login (#1, 5: DailyLogin3DV1 + ActivitiesHub3DV1 Row_/Bar_Progress), Avatar (#3, 42), Spell Library (#4, 43), Guild all (#7-14, 44-50), Cards/Deck/Lineup (#51-53), Settings (#16, 63), Friends/Chat/Mail (#61), Battle Pass (#62), Tavern (#26), Vanguard hub (#23), Command Circuit (#24, 55), Memory Expedition (#25, 56), War Room (#28, 57), Cargo (#29, 58), Vein Relay (#30, 59), World Map/Frontier (#6, 60), Building detail (#22, 35-40; clear upgrade buttons delivered), Landing (#31).

## D. Held / blocked (no UX task yet)
- Empire terrain, NPCs, fog: owner A/B pending (handover 6a); NPC reference renders only after that.
- Dragon beast for Lineup: UX-165 delivered, owner has not judged it.
- Guild rank emblems: UX-164 owner decision pending.
- Tutorial cues: no approved mock-up; a reference is needed first.
- VIP/subscription: commerce lock, no paid items in the first release.
- Events hub (UX63_Events, UX41_Events): ActivitiesHub3DV1 (52 pieces) probably covers it; decide when MS-114 binds it.

## E. UX queue (order)
UX-172 Chrome3DV1, UX-173 Shop3DV1, UX-174 Result + pack reveal 3D, UX-175 Campaign3DV1 to UX75, UX-176 Bazaar3DV1.

## F. Open conflicts the owner must settle
- Shop: UX63 (chests, banners) and UX77 (card caches "Single Sigil / Scout / Warband / Legion Cache") are different designs with different product names. UX-173 follows UX63 for the shelf and uses UX77 only for the odds table, pity box and wallet pills.
- Campaign: owner may prefer the GUI-113 kit (gothic frame, medallions) over the UX75 mock; UX-175 follows the mock.
