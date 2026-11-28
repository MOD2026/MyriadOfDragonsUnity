# Doc conformance audit, 2026-10-13 (CC12). PART 1: BATTLE. Parts 2-4 (Empire/economy/cards, Guild/social/store, Story/campaign/UI-lock) were still running when the usage limit hit; their results are NOT recorded here.
Method: read-only agent audit at HEAD f8c6e8ad; not run in Unity. D-D = doc-vs-doc (needs BS/AD). C-D = code-vs-doc (fixable).
Matches verified: overflow x4/x6/x8, siege 6% from tick 7, 12-clash cap (draw = loss), windows 4/8, Energy max 100 +18 +2/Back card, lane boosts, element +25%, slot rule, spell rules, mirrored enemy spells live.
## Ranked top 10
1. B1 C-D: double match-end when the AI's Avatar Strike kills the player (BattleController.cs L692-695, 919-923, 999-1004). Fix: guard AdvanceCombatTick after TryCastEnemySpell resolves the match.
2. D-D: one Energy pool vs two (Resource + Energy). BATTLE-REMAINING-OWNER-DECISIONS-0.9-SIGNED L14 implies shared Energy; code/CORE/Summary use two pools. Tutorial copy "Cards cost Energy to play" (GameBootstrap.cs L2761, pinned by TutorialGuidanceTests) contradicts the HUD "Resource". BS/AD decision.
3. C-D: enemy spell casts shown as "you cast" (CombatFeedFormatter.cs L71-75; ignores CastByPlayer).
4. C-D: reinforcement window ~0.7 s at x2 (ClashGapSeconds 1.35 s, CombatPresentationTimeline.cs L21); hold the loop open or lengthen the gap after ticks 4 and 8.
5. C-D: tutorial "Back has no lane bonus." (L2768) is wrong (Back +2 Energy per living Back card); approved copy, needs sign-off.
6. D-D: Presentation Standard implies the enemy face-down stack is a reinforcement hand, but the AI never reinforces. Owner decision: AI reinforces, or stack is decorative.
7. C-D: second spell cast in one tick fails with an empty hint (BattleController L821 vs SpellAffordability).
8. C-D: static "next window opens at Clash 4 and Clash 8" (L9710).
9. C-D (doc): CORE/Summary stale (Divine Bolt 150 vs code 100; "AI never casts"; fixed 4 spells); mark Battle_Mechanics_Summary SUPERSEDED.
10. D-D: MOS x6/x9/x12 stale vs code x4/x6/x8 (CORE says MOS stale); signed 4-hotkey split and 7->15 deck curve vs locked 4/5/6 spell slots and 10..20 deck slots. BS/AD amendment pass.
Other: CORE omits siege escalation (9%/12%); SPELL_CATALOG_v1.md is missing from the tree; B2 AI timing symmetry UNVERIFIED (needs BS); B3 LaneBreak kind unreachable, no heal numbers, two-slot enemy tiles; B4 spellbook one-per-type not validated at match start.

# PART 4: STORY, CAMPAIGN, NAVIGATION, UI-LOCK (read-only agent audit; not run in Unity)
Consistent: Chapter 1 = 12 stages (6 big x 2); story choices and result lines per ST-22 + CC12 corrections (1-1 none, 1-2/1-3 one line); hub VANGUARD + MISSIONS (D83/D87); D112 Empire wording; age/report/link/deletion copy per D100/D103.
## Ranked top 10
1. C-D HIGH: CinzelScreenSkin.cs:40-52 forces Cinzel Regular onto every non-bold Text (rescans every 0.25 s), overriding Source Sans 3 on Story dialogue/choices, Campaign and hub (D84 pairing C).
2. C-D HIGH: HowItWorksCopy.cs:22-58 still ships "...follow the current rules" limit/reward lines for all 7 activities; UI_COPY_D113 corrections ("Limit: {limit}", "Reward: {reward}" with icons; hide for Memory/Cargo) not applied.
3. C-D: CampaignMapPresenter.cs:184 titles stage 1-1 "Outer Border Guard"; packet section 5 locks "Border Patrol Encounter" (Story already uses it).
4. C-D: Campaign stage blurbs (CampaignMapPresenter.cs:189-195) contradict authored beats for 1-6, 1-9, 1-10, 1-12.
5. D-D: chapter-clear permit and closing line fire at 1-3 (HomePagePresenter.cs:494, StoryDatabase.cs:109) although Chapter 1 now runs to 1-12; packet documents 1-3 as the permit point. Needs owner/BS/AD.
6. D-D then C-D: UI_VERIFICATION_GATE contradicts itself on whether the 8/10/4 button limits are hard (section 2 vs 4e); hub has ~15 controls (7 tiles + 7 info + Back).
7. C-D: Campaign reward wells use legacy currency icons (CampaignMapPresenter.TwoLevel.cs:730-732), not CurrencyIcons/KIT_CURRENCY_ICONS_V1b.
8. C-D: touch-target tokens 48/44 (UISharedFoundation.cs:13-15) below the lock's 56.
9. C-D: hub subtitles and HOW IT WORKS body use Cinzel (FieldOperationsHubKit.cs:71,167,107-112), not Source Sans 3.
10. C-D: LegacyRuntime.ttf fallbacks remain (CampaignMapPresenter.cs:2444,3200,3276,3306; UISharedFoundation.CreateText default).
Low: hub title 4 px above safe area; Chapter 3 name differs across docs (Gates of Olympus vs THE DEEP ASH); stale NAV_BLUEPRINT_V3 (FIELD OPERATIONS/Empire Expedition); D81 not formally amended by ST-22 doc; stale comments. Not audited: Result flows, UI-gate exception manifest, Ch2-18 dialogue.

# PART 2: EMPIRE, ECONOMY, CARDS, DECK (read-only agent audit; not run in Unity)
Matches verified: level caps 30, Barracks slots 10..20 and Gold costs, Castle/Gate Gold totals, Materials ladder, timer bands, Permit 4/week hoard 8 with no price, pack prices/contents, Stamina ladder, Command Circuit 250+50 and 1,250/day, shared 900 Gold cap, evolution only increments evolutionStep, no purchase code.
## Ranked top 10
1. C-D PLAYER-VISIBLE: Storage, Quarry, Training Grounds, Tree of Knowledge, Prison, Academy, Embassy levels are read by NOTHING (no Quarry production, no Storage cap), yet copy promises effects (EmpireCopyD112.cs:33,35,36,50; EmpireBuildingDetailCopy.cs:288-292) and MOS 11.1 says empty levels are prohibited. Biggest player-facing breach.
2. C-D: Evolution, Burn and Training change nothing in combat; CollectionPlayerCopy.cs:19,28 claims power ("strengthen the cards you choose").
3. C-D / D-D: construction is ONE slot (EmpireConstructionRules.cs:124-129) vs register "two simultaneous slots"; EMPIRE_SCHEMA_LOCK says one account-wide slot: docs disagree (BS/AD).
4. C-D: Battle Pass UNLOCK PREMIUM shows developer text (BattlePassOpenValues.cs:181) and locks the rejected 800 Gems -> 30,000 Gold offer (BattlePassOpenValues.cs:56,64).
5. C-D: deck size hardcoded 10 in three UI places (DeckBuilderPresenter.cs:516, AvatarPresenter.cs:379, HomePagePresenter.cs:2410/DeckBuilderPresenter.cs:65) although Barracks raises it to 20.
6. C-D: Embassy help curve displayed but never applied to construction.
7. C-D (DEMO): EmpireDemoBuildings.cs shows Gate Lv15 "MAX" and Barracks Lv9 (not a milestone).
8. C-D: "Ascension Permit" still in DeckFormationLogic.cs:162 and HomePagePresenter.cs:561,710 (D64: EVOLUTION PERMIT).
9. D-D: Permit finale grants: register says 10, code has 18 finale ids (HomePagePresenter.cs:494-496); stage 1-3 as Chapter 1 finale vs 12 stages.
10. D-D: commerce lock vs Phase 0-3 order and Gold/Gems source rows in the register; Stamina "no free regen" vs Daily Login/quest Stamina grants. UPDATED 2026-10-18: Stamina now regenerates +1 per 180 min (cap 100, offline accrual; StaminaRegen.cs, commit 251ebc38), so "no free regen" is no longer true for Stamina; Gems still have no free source.
Also: C-D DeckBuilderPresenter.cs:870 still "RECOMMENDED DECK" (D118: AUTO-FILL BY STATS); Daily Login uses DateTime.UtcNow with no release flag (D3, store blocker); D-D MOS 5 buildings vs register 11; D-D Constitution "Barracks never raises" stale; D-D "Evolution is the only upgrade" vs training XP to level 100; stale comment "340 at max" (is 430).

# PART 3: GUILD, SOCIAL, ACCOUNT, STORE COMPLIANCE (read-only agent audit; not run in Unity)
Passes: every gateway checks ReleaseFlags before UnityServices init/sign-in (one exception, #10 below); Home rail WORLD MAP/GUILD DEMO-only; Daily Login claim deferred in real builds; donation DEMO numbers per MOS 11.4 and tagged DEMO; no office benefit strings (titles-only holds); no Purchasing/Analytics calls; telemetry default off; placement sends no optimistic mutation.
## Ranked top 10
1. C-D STORE-BLOCKER: nothing calls SettingsLinks.ReleaseLinksComplete (no build step, test or script) and all four URLs in settings_links.json are empty; a real build ships with no deletion path (D103/D109).
2. C-D STORE-BLOCKER when social is on: ReportBlockModal only sets a status string; the block toggle calls nothing although the SocialSafety block gateway exists; copy "Blocked accounts cannot contact you." asserts a non-existent effect (ReportBlockModal.cs ~113-120).
3. C-D: AgeGate treats an unanswered age as open (AgeGate.cs:29-31, comment says closed), uses the device clock and clearable PlayerPrefs (D103 item 4: unknown age unlocks nothing optional).
4. C-D: Log Out is always shown in the anonymous-only build, resets identity against the same local save, and its copy contradicts the guest-progress copy; with the flag off it touches AuthenticationService unguarded (SettingsPresenter.cs:572,725).
5. C-D: AccountLinkPrompt.cs:44 promises "play on more than one device" (contradicts D114/D120 honest limit; latent: provider config absent).
6. D-D/C-D: quest claims, stamina, expedition day and VIP use DateTime.UtcNow in real builds (DailyLoginQuestsOpenValues.cs:85-89, ShopStaminaCatalog.cs:97, EmpireExpeditionDailyReset.cs:18); confirm D3 scope.
7. C-D: link prompt supports Google/Apple only; email-first (D137, LOGIN_SPIKE) has no code path.
8. C-D: Guild Store copy lacks "An officer can restock this item", empty-shelf reasons, treasury/history (GuildHallEntryPresenter.cs:715,727,634).
9. C-D: offices always show LOCKED even with a holder; no expiry/timer DTO (GuildHallManagementPresenter.cs:474-489).
10. C-D latent: UnityCloudCodeSocialSafetyGateway.CallAsync has no ReleaseFlags check (UnityAuthenticationSocialService.cs:708-713).
Lower (DEMO-only/unbuilt/cosmetic): guild research cancel without confirmation; R5 command labels differ from copy doc; breaker/incident panels not built; hash-based NPC spot positions (World Map hidden live); stale DeleteAccountFlow real-build string; "GC" abbreviation. NOTE: GUILD_SYSTEM_COPY has no bottom CC12 corrections section; UI_COPY_D100/D112/D113 corrections not checked for guild strings (UNVERIFIED).
