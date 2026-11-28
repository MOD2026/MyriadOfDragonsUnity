# Art generation audit (CC13, 2026-11-11): which approved art is OLD (2D) and which is NEW (3D)

Owner rule (2026-11-04): before asking UX/UI/AN to generate anything, inventory the project and the approved library; generate only what is genuinely missing. Owner direction (2026-10-15): ALL art moves to 3D with in-game animation; old 2D approved art is retired.

## Method
Library = C:\Users\zihan\.codex\UIUX_ART_LIBRARY_CLEAN_2026-10-04\APPROVED_ART. A file is NEW if its path says 3DV#/4DV#/Bound_2026-10-15/FINAL_BATTLE or is dated 2026-10-15 or later; OLD if dated before 2026-10-15 (Oct 11/12 reference mockups, Sep, Aug); UNDATED = content art (card art, icons, NPC animation sheets), not classified.

## Result (library)
- NEW: 2289 files. OLD: 688 files (785 MB). UNDATED: 1012.
- Only 2 library files are newer than 2026-10-15: BATTLE/FINAL_BATTLE_SCENE_2026-11-04.png and FINAL_BATTLE_PLATE_CLEAN_2026-11-04.png (the plate = Assets/Resources/UI/BattlePlate/Plate_Final.png).
- 'Deck builder' and 'RESULT_DAILY_PASS' hold ONLY old 2D mocks; the new Cards/Deck/Formation art is under CARD_UI (358 new files: Cards3DV1, Lineup3DV1). The new Result art is Result3DV1.

## ARCHIVED (done 2026-11-11, nothing deleted)
688 OLD-2D files moved to ...\UIUX_ART_LIBRARY_CLEAN_2026-10-04\ARCHIVE_OLD_2D_APPROVED_2026-11-11\ keeping folder structure; restore list = RESTORE_INDEX.csv in that folder.
Folders affected: AVATAR 24, CARD_UI 29, Camaign 71, Deck builder 97, EMPIRE 65, GUILD 58, HOME 11, RESULT_DAILY_PASS 53, SCREENS_PAINTED 60, SETTINGS 18, SHOP 76, SOCIAL 70, SPELLS 47, STORY 9.
Withdrawn by this audit: the six mock-vs-build boards in ROOM_BRIEFS\mockmatch_2026-11-11 (cards, formation, home, spells, result, quests) compared against OLD Oct 11 mocks; and the five UI clean-plate prompts built on them. Valid comparison: battle_FINAL.png (newest mock vs build).

## What this means for UX
The NEW art already exists as bound 3D kits for nearly every screen (Cards3DV1, Lineup3DV1, Result3DV1, Home3DV1, SpellLibrary3DV1, Settings3DV1, Shop4DV1, Missions4DV1, UtilityPieces4DV1, Guild4DV1, MailChat3DV1, ...). The visible gap is BINDING and LAYOUT in code (CR audit docs/OLD_ART_AUDIT_2026-11-11.md: Home loads RevampV2 and leaves 23 of 36 Home3DV1 pieces unloaded; Quests loads PassKit backdrop although DailyLogin3DV1/Quests_Backdrop exists; Chat uses SocialKit/ChatSocialV1; Settings toggles old; building detail uses EmpireBuildingDetailV1 not EmpireBuildingSheet3DV1; Cards/Deck use DeckBuilderKit arrows). NOTHING goes to UX until the migration list below is closed and a screen still shows a hole.

## Newest battle target (FINAL_BATTLE_SCENE_2026-11-04)
Bright stone arena, dragon statues, three lanes (TOP Mountain / MID Ruins / BOTTOM Forest) with large figures standing on glowing rings, minimal HUD (two avatars with HP, CLASH ring, one BATTLE button). Our build: dim plate (CR-615 overlay, fix CR-617), small figures, stacked HUD.

## Migration list (in-project OLD kit -> NEW kit), closes the gap before any UX request
Home: RevampV2Approved/Home + HomeV3 -> Home3DV1 (+Empire3DV1). Quests: PassKit backdrop + UtilityPieces -> DailyLogin3DV1. Chat: SocialKit/ChatSocialV1 -> MailChat3DV1. Settings: SettingsKit toggles -> SettingsKit3DV1. Building detail: EmpireBuildingDetailV1 -> EmpireBuildingSheet3DV1. Cards/Deck: DeckBuilderKit -> Cards3DV1/Chrome3DV1. Battle HUD: Battle4DV1 is the owner-approved V4 (UX250) kit: keep; older tier loads in GameBootstrap.cs:14632-14637, :8328 and BattleCombatHud.cs:41 still pick Battle3DV1/BattleArenaV3 first: reorder. Then archive the old kits out of Assets/Resources (to Assets/_ArchiveOldArt, outside Resources) once grep shows no load.
