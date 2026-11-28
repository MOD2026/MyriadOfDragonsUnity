# Standing room backlog (CC13, 2026-11-14). Every room works its list top to bottom, reports after each item, and takes the next WITHOUT waiting for CC13. CC13 refills a room when 2 items remain.

## FR (code, own worktree, base = integration HEAD, compile both define sets before reporting)
1. FR-442: figure_facing/size for ANY rigged id without an entry: automatic default (yaw 0, height factor 1.0, log [FIGFACING] default id=<..>); then register butcher, cursed_soldier, cult_devotee explicitly.
2. Spell cinematic art mapping: JSON table spell -> effect sheet (17 sheets in UI/VFX/Sheets) -> school painting -> cast sound; every Phase-1 spell mapped; log [SPELLMAP] unmapped=<n>.
3. Battle feel: per-creature death variants (topple, dissolve, sink), crit hit-stop 40 ms + 6 px shake, damage-number colours per BS target; [COMBATANIM] counts stay.
4. Mobile performance: pooling and a hard cap of simultaneously instantiated rigged prefabs, GPU instancing/batching check for 18 figures, shared materials; report [PERF] before/after (worst frame target < 33 ms on this PC).
5. Home NPC walkers follow the ET_Path_* roads (not straight lines), 16+ walkers, [HOMEAMBIENT] walkers=<n> pathed=<n>.
6. Android pack follow-up after CU-309: fix whatever the first pack build reports.

## CR (UI code, own worktree)
1. CR-649 ms tour Chat step; CR-645 first-session flow; (in progress).
2. After each -mod-lang ms tour: fix every [TEXTFIT] flagged screen and every [LOC-MISSING] key (list for ST).
3. Spell Library polish from WH-388/389 leftovers (names on art, tab abbreviations, selected states).
4. Settings: language picker shows all 15 locales with native names; test switching live without restart; log [LANG].
5. Guild Hall and Vein Relay screens: style B check by eye and by [ASPECT]/[TOUCH] after each build; fix the worst 5 items per screen.
6. Accessibility: font-size floor 18 px audit [TEXTFIT] minFont; contrast check for plate text (log ratio < 4.5).

## WH (hand-off files; base folders in C:\Users\zihan\.codex\WH_IN\; no git)
1. WH-393: second analysis like WH-388 on the NEWEST tour (CC13 names the folder each time); blockers first with owning files.
2. Implement the top 5 fixes from your own list per screen group (CC13 prepares WH_IN base folders on request: ask by file name).
3. Release notes for the closed test ('What's new', en + ms, 5 lines) and a testers' welcome message.
4. Kickstarter page text drafts (short pitch, 5 feature bullets, FAQ of 8 questions) from DEMO_README and the screenshots; mark unverified claims.
5. Windows demo minimum-spec section: measure from [PERF] and ask CC13 for device numbers; leave [UNVERIFIED] otherwise.

## ST (strings)
1. ms keys: ST317 (6 keys), CR-645 FTUE keys ftue.* (ST-313), tutorial.step01..21 (ST-303).
2. The 141 + 8 new keys for the other 15 locales (de, es-419, fr, id, it, ja, ko, nl, pl, pt-BR, ru, th, tr, zh if present).
3. Closed-test store listings for the 14 locales (ST-304), with Bahasa Malaysia first.
4. Survey (ST316 done for ms) in the other locales; store captions (WH-392) in all locales.
5. A glossary of game terms (card, spell, Empire, Avatar, Formation, Clash...) per locale so room strings stay consistent.

## BS (benchmark + diagnosis, real sources, 'no public number' where none)
1. BS-6: Kickstarter campaign benchmark for a card/RPG game with a playable demo (video length, tiers, goal, page structure, demo handling), sources named.
2. BS-7: monetisation benchmark for the public launch (Battle Pass price tiers, VIP, gem packs, first-purchase offer) in SEA mobile, sources named.
3. BS-8: onboarding reward pacing check of CR-645 FTUE against BS-3's script.
4. BS-9: Android device tiers for SEA (RAM/GPU) and what that means for 18 animated figures.

## UX (image room)
1. T-pose batches (UX-B6 monsters first, then B7..: the remaining pose-FIX humanoids in MIXAMO_PACKAGES_2026-11-03\classification.csv), eight at a time, same rules as batches 1-5.
2. Kickstarter key art 1920x1080 landscape from FINAL_BATTLE_SCENE_2026-11-04 (CC13 audits the library first; list what you reused).
3. Alternative Play icon without the rounded frame (full-bleed square) from the approved logo.

## AN (figure line)
1. Follow C:\Users\zihan\.codex\AN_OUT\AN_STATE.md (next: glowing_sword_warrior, protector, arcanemage, then the rest of AN_IN\AN89).

## CU (builds)
1. Builds in order of the queue CC13 sends; then CU-309 Android pack, CU-308 signed AAB, CU-314 Windows demo package.
