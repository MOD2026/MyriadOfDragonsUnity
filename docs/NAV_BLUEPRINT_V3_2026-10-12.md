# NAV BLUEPRINT V3 (CR-48, decision D50), 2026-10-12

Static analysis only: regenerated from the CURRENT code at HEAD of the fr-integration worktree (`ms/beta-metagame-surfaces-2026-09-29`), not from V2. Nothing was run, no Unity, no capture.
Five parts of the code were read by four parallel read-only audits (A Home / Quests / Shop, B Campaign / Battle, C Cards / Avatar / Empire, D Field Operations / Frontier / Guild), merged here.
Paths are under `Assets/Scripts/UI/` unless a prefix says otherwise. HP = HomePagePresenter.cs, CMP / CMP2 = CampaignMapPresenter(.TwoLevel).cs, GB = GameBootstrap.cs, EMP / EP = EmpirePresenter.cs, EBD = EmpireBuildingDetailPresenter.cs, DB = DeckBuilderPresenter.cs, GL = GuildHallEntryPresenter.cs, GM = GuildHallManagementPresenter.cs, FP = Frontier/Cc10FrontierPresenter.cs.

Authority: D50 (one button = one destination; every tile opens a real screen or does not exist; Back returns to the opener, Home is the root; hubs list distinct destinations; every screen is listed here), D56 as amended by D61, D60 (Menu hub dropped, Settings direct), D62 (Avatar = deck summary), D64, D66 (Territory is a World Map layer; Guild Management = MEMBERS + OFFICES only).
Flags: DUPLICATE, DEAD, TAB-SAME-PAGE, MISSING, BACK, DEAD END. One extra bucket, OTHER, for defects that are not navigation flags (badge mismatch, stale code, one-tap buy skipping odds).
Build assumption: `ProjectSettings.asset` has no scripting defines, so a default build is NON-demo (`MOD_DEMO_DATA` unset). Every "non-demo" flag assumes that. Checkout note: this doc is written in the fr-integration worktree because that is where the code it describes lives; the main checkout (`cr/battle-result-art-binding`) does not contain the CR-22..CR-47 work.

## 1. Counts (unique flags after merging the four audits; IDs in section 4)

| Flag | Count | IDs |
|---|---|---|
| DUPLICATE | 14 | N-01 .. N-14 |
| DEAD | 23 | N-15 .. N-37 |
| TAB-SAME-PAGE | 4 | N-38 .. N-41 |
| MISSING | 7 | N-42 .. N-48 |
| BACK | 6 | N-49 .. N-54 |
| DEAD END | 0 | every screen read has a Back or an exit (Pack Open exits through CONTINUE / OPEN COLLECTION, the Battle Result through its three buttons) |
| OTHER (not a nav flag) | 6 | N-55 .. N-60 |

V2 had 18 / 21 / 8 / 0 / 9 / 10 (DUPLICATE / DEAD / TAB / DEAD END / MISSING / BACK). The big drops are TAB-SAME-PAGE (Frontier cut to six tabs, WH-18) and BACK (the one opener stack, MS-35/37). DEAD went up because V3 counts hidden-but-wired code and non-demo gates that V2 did not.

## 2. Screen-by-screen

Home is the root. Home pillar tiles: STORY, CARDS, EMPIRE, FIELD OPERATIONS. Left rail (non-demo): QUESTS, SHOP, Menu (opens Settings directly); WORLD MAP and GUILD are demo only. Pills: Gold, Gems (Shop Packs), Stamina and "+" (Shop Stamina), Materials (display). Chat tabs GLOBAL / GUILD / FRIENDS / PM (PM visible, disabled, D61).
Each audit below keeps its own table format: Element | Label | Destination | Back target | Flags | file:line.

### 2.A nav_A: Home / Quests / Events / Battle Pass / VIP / Settings / Social / Shop / Story / Opener stack (static audit)

Repo: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity, Assets/Scripts/UI unless noted. HP = HomePagePresenter.cs. SP = SettingsPresenter.cs.
Method: read current code only, nothing run. ProjectSettings.asset has NO scripting define symbols (scriptingDefineSymbols is empty), so a default build/editor is the NON-demo (#else) path unless MOD_DEMO_DATA is set externally. Tables describe the non-demo path first and mark demo-only items.
Flags: DUPLICATE, DEAD, TAB-SAME-PAGE, MISSING, BACK, none.

#### Opener stack (HP:182-213)
- Stack<Action> _openers. PushOpener(reopen) HP:186, PopOpener() HP:192, LeaveToOpenerOrHome() HP:210 (pop else ShowHomeFromScreen, which clears the stack HP:202-207). No code outside HP calls PushOpener/PopOpener (grep over Assets: zero external callers). The comment at HP:184 says the Frontier host pushes (BACK-10), but no Frontier code does.
- Pushers (HP line): Events -> Battle Pass pushes OpenEvents (1527); Guild Hall -> Events / Chat drawer / Mail drawer / Quests / Settings push OpenGuildHallEntry (1530-1540); Quests -> Permit pushes OpenDailyLoginQuests (2235); Shop -> Collection and Shop -> Bazaar push OpenShop(staminaRefills) (2573, 2580).
- Poppers: Events Back (1515), Battle Pass Back (2214), Quests Back (2230), Permit Back (2147), VIP Back (2137), Bazaar Back (2093), Settings Back (2181), Shop Back (2566), Collection Back (2529), Deck Builder Back (2500), Social drawer close (1479), HandleReturnToCityRequested non-campaign branch (452).
- Not stack based (hard-wired Back to Home): Avatar, Empire (except returnToCampaign/returnToAvatar flags), Activities leaves (Circuit, Memory, Empire Expedition, Guild Expedition, War Room), full-screen Chat (OpenChatSocial), Guild Hall (OpenGuildHallEntry), Spell loadout, Campaign (onExit or Home).
- Battle started from Campaign (HP:2375-2445 TryLaunchCampaignStage -> OnToBattleClicked 2623): no push. Return to City (HP:439) with _returnToCampaignAfterBattle/currentActiveStage -> _openers.Clear() + OpenStoryCampaign() (onExit = null), so Campaign Back -> Home.
- Battle started from Deck Builder: DOES NOT EXIST. DeckBuilderPresenter has no battle launcher (DeckBuilderPresenter.cs:85 "MS-41 (D64): FORMATION is an embedded preview, onOpenFormation accepted and unused"; HP:2509). The BACK-8 branch at HP:452 (if (!PopOpener())) only fires if something already pushed an opener, and nothing pushes before a battle. The only "normal battle" caller is OnToBattleClicked() from TryLaunchCampaignStage; the Home TO BATTLE tile no longer exists (OnToBattleClickedForTests only).

#### Home (HomePagePresenter BuildHomePageUI HP:766-892)
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Identity hit (name/level) | player name, "Avatar L{n}" | OpenAvatar() | Home (HP:1279) | none | HP:850,1260 |
| Gold pill | gold value | OpenShop(false) = Shop PACKS | opener or Home (Shop Back) | DUPLICATE (Gold, Gems and SHOP rail all open Shop PACKS) | HP:852 |
| Gems pill | gems value | OpenShop(false) = Shop PACKS | Home | DUPLICATE | HP:853 |
| Stamina pill | "x/max" | OpenShop(true) = Shop STAMINA REFILLS | Home | DUPLICATE (same destination as the "+" button) | HP:854 |
| "+" button | (art "+") | OpenShop(true) | Home | DUPLICATE | HP:856 |
| Materials pill | materials value | none (display only, no hit region) | n/a | none | HP:839,855 |
| Events badge | EVENTS (baked art) + timer plate (blank unless banner source) | OpenQuestsEventsHub(1) -> OpenEvents() | Home (opener-aware) | MISSING (non-demo: label implies events, screen only shows a Battle Pass card because NoActiveHomeBannerSource has no event); DUPLICATE with banner | HP:857,1503 |
| Top banner | event/season name + "Ends in {t}" | OpenQuestsEventsHub(1) = Events | Home | DEAD (non-demo: hidden permanently, NoActiveHomeBannerSource); DUPLICATE of Events badge | HP:240,116,266-287 |
| Rail QUESTS | QUESTS + count badge | OpenQuestsEventsHub(0) -> OpenDailyLoginQuests() | Home | none (badge undercounts, see Quests) | HP:865,873,127-150 |
| Rail WORLD MAP (demo only) | WORLD MAP | OpenWorldMapFromHome -> OpenEmpire + OpenWorldMapReturningTo | Home via callback (HP:937) | DEAD in non-demo (plate and hit not built, #if MOD_DEMO_DATA) | HP:867,875,932 |
| Rail GUILD (demo only) | GUILD | OpenGuildHallEntry | Home | DEAD in non-demo (no Home route; Guild Hall only via Empire marker EmpirePresenter.cs:1361/1184) | HP:868,876,2039 |
| Rail SHOP | SHOP | OpenShop() = OpenShop(false) | Home | DUPLICATE (Gold/Gems pills) | HP:870,878,2547 |
| Rail MENU | MENU (baked art, no runtime label) | OpenSettings() directly (hub removed, MS-37) | Home, or opener if pushed | none (label MENU, arrival title "SETTINGS & OPTIONS") | HP:880,2168 |
| Tile 0 | STORY | OpenCampaignFromHome: onboarding incomplete -> OnStartTutorialClicked (Story), else OpenStoryCampaign | Campaign Back -> Home (HP:2275) | none | HP:917,1044 |
| Tile 1 | CARDS | OpenCollection | LeaveToOpenerOrHome -> Home | none | HP:917,2514 |
| Tile 2 | Empire | OpenEmpire() | Home (HP:1246) | none | HP:917,1217 |
| Tile 3 | Field Operations (route name ACTIVITIES) | OpenActivitiesHub -> BuildTabHub("ActivitiesHub") | Home via CloseTabHub (HP:2015) | none | HP:917,1787 |
| Chat tab GLOBAL | GLOBAL | SelectHomeChatTab("Global") + OpenSocialDrawer(Chat,"Global") | Home (CloseSocialDrawer) | TAB-SAME-PAGE (GLOBAL, GUILD and the lines area all open the same drawer Chat tab; only the channel differs) | HP:1723-1727 |
| Chat tab GUILD | GUILD | SelectHomeChatTab("Guild") + OpenSocialDrawer(Chat,"Guild") | Home | TAB-SAME-PAGE | HP:1725 |
| Chat tab FRIENDS | FRIENDS | OpenSocialDrawer(Friends) (not a chat channel) | Home | none | HP:1728 |
| Chat tab PM | PM | none, interactable=false, greyed, note "Private messages are unavailable." | n/a | DEAD (intentional, disabled) | HP:1729,1769 |
| Chat lines area | latest 3 lines / "Chat is offline." / "No messages yet." | OpenSocialDrawer(Chat, current tab, focusComposer) | Home | DUPLICATE (same page as GLOBAL/GUILD tabs, plus composer focus) | HP:1753 |
| Auto hub return | n/a | ReturnToHubIfLeafClosed reopens ActivitiesHub when an Activities leaf returns Home | n/a | none | HP:166-178 |

Field Operations hub (BuildTabHub -> FieldOperationsHubKit; PickHubTab HP:1936). Back from hub = Home (CloseTabHub HP:2015). A leaf's Back shows Home, then Update() reopens the hub (_hubReturnName/_hubReturnArmed).
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Card | COMMAND CIRCUIT | OpenSoloCircuit | Home -> hub reopened (HP:2033, 166) | DUPLICATE (Empire Chip_Circuit per HP:1489 comment; Back differs) | HP:1792,2028 |
| Card | MEMORY EXPEDITION | OpenMemoryExpedition | Home -> hub reopened | DUPLICATE (Empire Chip_Memory) | HP:1793,2120 |
| Card | EMPIRE EXPEDITION | OpenEmpireExpeditionFromHome | Home -> hub | DUPLICATE (Empire "EXPEDITION" button EmpirePresenter.cs:286-293 opens EmpireExpeditionPresenter, Back to Empire) | HP:1794,1826 |
| Card | GUILD EXPEDITION | OpenGuildExpeditionFromHome | Home -> hub | DUPLICATE (Guild Hall "GUILD EXPEDITION" button, same label) | HP:1795,1843 |
| Card | WAR ROOM | OpenWarRoomFromHome | Home -> hub | none | HP:1796,1854 |
| Card | CARGO | OpenCargoFromHome -> FrontierSectionLauncher.OpenCargo(.., OpenActivitiesHub) | hub (explicit) | none | HP:1797,1804 |
| Card | VEIN RELAY | OpenVeinRelayFromHome -> FrontierSectionLauncher.OpenVeinRelay | hub (explicit) | none | HP:1798,1810 |
Stale code: BuildTabHubCards/TabHubSubtitle plate-hub path has no live caller (only ActivitiesHub uses BuildTabHub and it takes the fieldOps branch at HP:1913), so HP:1921 onward is dead.

#### Menu rail button -> Settings
Rail MENU hit -> OpenSettings() (HP:880). No hub remains. Guild Hall nav "More" also -> OpenSettings via OpenMenuHubFromGuildHall (HP:1540); the method name is stale.

#### Settings (SettingsPresenter.cs; opened by HP:2168)
| Element | Label | Destination / effect | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Back | BACK (shared UiBackButton) | fade then onBackToHome -> LeaveToOpenerOrHome | opener (Guild Hall) or Home | none | SP:210, HP:2178 |
| Audio toggle | AUDIO ON/OFF | SetAudioEnabled + AudioListener.volume + music mute, saved | stays | none | SP:318, PlayerSettingsService.cs:64 |
| Notifications toggle | NOTIFICATIONS ON/OFF | stores flag only (no consumer found) | stays | none (effect unverified) | SP:319 |
| Reduced Motion toggle | REDUCED MOTION ON/OFF | sets profile flag and MotionPolicy.ReduceMotion (read by Story, Pack Open, Settings fade etc.) | stays | none | SP:320, PlayerSettingsService.cs:83 |
| Language chips x8 | LANGUAGE PREFERENCE, "Selected: X (code)" | SetPreferredLanguageCode + RealtimeTranslationPreferences.NotifyLanguageChanged; no subscriber of LanguageChanged found; all UI strings are hard-coded English | stays | DEAD (no visible effect; MISSING too if the label implies localisation) | SP:376-435, PlayerSettingsService.cs:57 |
| Restore Defaults | RESTORE DEFAULTS | audio on, notifications on, reduce motion off, language en | stays | none | SP:446,567 |
| Log Out | LOG OUT | AccountSessionService.TryLogout (saves, Unity Auth SignOut) then onLogoutCompleted -> SafeDestroy(settings) + ShowHomeFromScreen. Player lands on Home with the same profile loaded; the status text is set then the canvas is destroyed, so "Signed out..." is never seen | Home (clears opener stack) | DEAD (no sign-in/startup screen, no visible effect) and BACK (ignores opener, e.g. Guild Hall) | SP:445,576, HP:2183 |
| Replay Tutorial (Home always passes the callback) | REPLAY TUTORIAL | TeardownUI, ShowHomeFromScreen, OnStartTutorialClicked -> Story "intro_prologue" over Home; on completion TutorialStoryCompleted -> GameBootstrap.ConsumeTutorialStoryCompleted -> StartApprovedTutorialBattle + SetBattleCanvasVisible(true); after the battle Return to City -> Home | Home (clears stack) | DEAD after first use: GameBootstrap _storyCompletionConsumed (GameBootstrap.cs:1129,1148-1149) is set once and never reset, so a second Replay (or Replay after a new player's auto-tutorial) plays the Story then does nothing | SP:447, HP:2188-2196, 2683-2708, GameBootstrap.cs:1146-1153 |

#### Quests (kit screen "QUESTS": DailyLoginQuestsPresenter.cs + .Kit.cs; opened by HP:2218)
Title text: "QUESTS" (Kit.cs:52). Sections: "DAILY LOGIN" (Kit.cs:63), "DAILY QUESTS" (Kit.cs:186), "EXPEDITION PERMIT" (Kit.cs:188). Fallback (no PassKit) shows "DAILY LOGIN"/"DAILY QUESTS" headings with no QUESTS title.
| Element | Label | Destination / effect | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Back | BACK | _onBackToHome -> LeaveToOpenerOrHome | opener (Guild Hall) or Home | none | Kit.cs:44 |
| Login day cards x14 (scroll window) | DAY n / TODAY / CLAIMED / LOCKED + "{g} Gold" | only today's card is live; click -> TryClaimLogin(i) (ignores i) -> ClaimFromButton. Single login claim path confirmed (Kit.cs:85). Non-demo: TryClaimLogin returns NotComplete "Unavailable right now" and credits nothing (release gate D3) | stays; when nothing claimable remains the screen auto-closes to opener/Home (DailyLoginQuestsPresenter.cs:84-91) | DEAD (non-demo: login can never be claimed) | Kit.cs:100, DailyLoginQuestsOpenValues.cs:55-71 |
| Quest row 0 CLAIM | "Claim today's login" (slot 0) | TryClaimQuest(0): pays the quest reward once login is claimed | stays / auto-close | DUPLICATE (second claim tied to the login claim; slot 0 is always "Claim today's login", DailyLoginQuestsService.cs:136-146); DEAD non-demo (never completes without a login claim) | Kit.cs:224, Service.cs:21,140 |
| Quest rows 1-2 CLAIM | "Play 1 battle" / "Win 1 battle" / "Play 2 battles" / "Win 2 battles" (pool by UTC day) | TryClaimQuest(i), enabled only if not claimed | stays / auto-close | none | Kit.cs:224, Service.cs:258-265 |
| PERMIT button | VIEW PERMIT (kit) / PERMIT (fallback) | TeardownUI, then PushOpener(OpenDailyLoginQuests) + OpenPermitClaimEntry -> OpenPermitWeekKey | Permit Back -> Quests (BACK-1 works) | none | DailyLoginQuestsPresenter.cs:48-66, HP:2231-2237 |
| Home Quests badge | numeric | counts login unclaimed + slots 1..2 only (for slot=1; slot<=2); slot 0 (claimable after login claim) is not counted although HasClaimableRewards counts it | n/a | none (inconsistency) | HP:135-139, DailyLoginQuestsPresenter.cs:94-104 |
Count check: exactly 3 daily quest rows (QuestSlotCount = 3) + 1 login claim + Permit entry. The login claim has one path; quest 0 is the second claim linked to it. On login (Startup Continue) a returning player with an unclaimed login is auto-sent here (HP:318-336); non-demo this repeats every launch because the claim is unavailable.

Permit screen (PermitWeekKeyPresenter.cs, opened HP:2141): title "PERMIT WEEK KEY" (line 108); buttons REFRESH STATUS (150), CLAIM WEEKLY (152), Back (102) -> opener (Quests) or Home.
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Permit claim paths | CLAIM WEEKLY (server) plus silent local grant on every Home build | TryAutoClaimWeeklyPermitsOnHomeOpen (HP:1022,891) grants locally with no UI; CLAIM WEEKLY is the visible one | Quests | DUPLICATE (two weekly permit claim paths; one feature is named VIEW PERMIT / EXPEDITION PERMIT / PERMIT WEEK KEY) | HP:891,1022; PermitWeekKeyPresenter.cs:152 |

#### Events (EventsPresenter.cs; opened HP:1503 from Events badge, banner, Guild Hall nav Events)
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Title | EVENTS | none | n/a | none | EventsPresenter.cs:44 |
| Event card | event name + "Ends in {t}" | built only if the banner source reports an event; non-demo never | n/a | DEAD (non-demo: never built) | EventsPresenter.cs:61-67 |
| Battle Pass card + OPEN BATTLE PASS | BATTLE PASS / "Tiers, quests and rewards" | TeardownUI, PushOpener(OpenEvents), OpenBattlePass | Battle Pass Back -> Events (BACK-2 works) | none | EventsPresenter.cs:71-85, HP:1527 |
| Back | BACK | LeaveToOpenerOrHome | Home or Guild Hall | none | EventsPresenter.cs:52, HP:1515 |
Battle Pass is reachable ONLY through Events.

#### Battle Pass (BattlePassPresenter.cs + .Kit.cs; opened HP:2202)
| Element | Label | Destination / effect | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Back | BACK | LeaveToOpenerOrHome | Events (pushed) | none | Kit.cs:39, HP:2211 |
| Free tier wells x8 | TIER n / "{g} GOLD" / NEXT / CLAIMED | AttemptClaim(tier,false): ascending claim, real gold | stays | none | Kit.cs:131 |
| Premium tier wells x8 | TIER n / GOLD / LOCKED | AttemptClaim(tier,true) always refuses (BattlePassOpenValues.cs:137-141) | stays | DEAD (always refuses) | Kit.cs:131 |
| UNLOCK PREMIUM | UNLOCK PREMIUM, "Premium track · 800 Gems" | TryUnlockPremium always refuses (BattlePassOpenValues.cs:164-181) | stays | DEAD | Kit.cs:70-77 |

#### VIP (VipSubscriptionPresenter.cs; HP:2131)
OpenVipSubscription has NO caller except OpenVipSubscriptionForTests (HP:2072). ShopPresenter.cs:453 says VIP has no control in this build. Buttons inside (Back 114, SUBSCRIBE 332, RESTORE PURCHASE 346, plan sockets 212) exist but the screen is unreachable.
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| VIP screen | VIP | no entry point anywhere | LeaveToOpenerOrHome | DEAD (unreachable) | HP:2131, VipSubscriptionPresenter.cs:135 |
| Comment "pack open > Collection, Bazaar, VIP" | n/a | stale (VIP never wired) | n/a | none | HP:2568 |

#### Social drawer (HP:1297-1482)
Opened by chat tabs/lines (HP:1726-1753), Guild Hall chat/mail (1534, 1536), OpenMailInbox/OpenFriends (2108-2118). Canvas "SocialDrawer" sorting 20, tab bar sorting 30.
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Tab 0 | CHAT | SwitchSocialDrawerTab(Chat): ChatSocialPresenter in drawer (channels Guild, Global, Trading, Event, Broadcast, System, DM; DM unavailable) | n/a | none | HP:1351,1424, ChatSocialOpenValues.cs:35 |
| Tab 1 | INBOX (code name MAIL; hosted screen header MAIL) | MailInboxPresenter | n/a | none (label differs from MAIL elsewhere) | HP:1352,1373,1432 |
| Tab 2 | FRIENDS | FriendsPresenter | n/a | none | HP:1353,1437 |
| Hosted-screen Back (each of 3, shared UiBackButton) | BACK | CloseSocialDrawer: destroys all three, PopOpener else Home + RefreshHomeChatLines | Guild Hall if opened from there, else Home | none | HP:1472-1482, ChatSocialPresenter.cs:322, MailInboxPresenter.cs:104, FriendsPresenter.cs:139 |
| Friends GIFT | GIFT | SendGiftAsync (gateway, fail-closed note) | stays | none | FriendsPresenter.cs:433 |
Re-clicking the active tab destroys and re-adds the same presenter (HP:1414-1441) and does not re-apply a chat channel. Separate path: OpenChatSocial (HP:2097) is a full-screen Chat without the drawer header; no production caller found (OpenChatSocialForTests only).

#### Shop (ShopPresenter.cs + .Kit.cs; opened HP:2550)
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Back | BACK | SaveManager.Save, teardown, LeaveToOpenerOrHome | Home (or caller) | none | ShopPresenter.cs:442, HP:2561-2567 |
| Tab | PACKS | SetCategory(false), same screen | stays | none | ShopPresenter.cs:451 |
| Tab | STAMINA REFILLS | SetCategory(true), same screen; Home Stamina pill and "+" select it on open (HP:2584) | stays | none | ShopPresenter.cs:452 |
| Nav | BAZAAR | onOpenBazaar -> PushOpener(OpenShop(staminaRefills)) + OpenBazaar | Bazaar Back -> Shop (BACK-7 works) | none | ShopPresenter.cs:455, HP:2576-2582 |
| Pack tile body | pack card | SelectItem: fills detail panel and ODDS section | stays | none | ShopPresenter.cs:854,799 |
| ODDS section | ODDS (rarity, standard, premium columns, pity footnote) | shown in the detail panel above the BUY plate once a random pack is selected | n/a | none (see note) | ShopPresenter.cs:707-760, PackOddsCopy.cs |
| Detail BUY | BUY | AttemptPurchase(selectedItem); disabled until a product is selected | stays or Pack Open overlay | none | ShopPresenter.cs:704 |
| Tile BUY slot | BUY (price above) | SelectItem(item); if (selectedItem == item) AttemptPurchase(item): the condition is always true, so one tap buys with no confirm; odds were filled in the same frame and cannot be read first | stays or Pack Open overlay | DUPLICATE (second BUY path to the same destination; bypasses "odds before purchase") | ShopPresenter.cs:1043-1052 |
Odds note: ODDS shows BEFORE purchase only on the tile-body-then-detail-BUY route; the tile BUY slot buys immediately. Whether a pack is auto-selected on open (which would show odds first) was not verified.

Pack Open overlay (PackOpenOverlayPresenter.cs; modal inside the Shop canvas, shown from ShopPresenter.cs:1295):
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| SKIP | SKIP | runner.Skip(): jump to final reveal (automatic under Reduced Motion) | stays on overlay | none | PackOpenOverlayPresenter.cs:147-150 |
| CONTINUE | CONTINUE (disabled until reveal completes) | Dismiss overlay, onDismiss (refresh wallet), stay on Shop | Shop | none | PackOpenOverlayPresenter.cs:94-110 |
| OPEN COLLECTION | OPEN COLLECTION (only if success and callback) | Dismiss, Shop TeardownUI, Home pushes OpenShop and opens Collection | Collection Back -> Shop (BACK-3 works) | none | PackOpenOverlayPresenter.cs:118-130, HP:2569-2575 |
| (no Back control) | n/a | exit is CONTINUE or OPEN COLLECTION only | n/a | none | PackOpenOverlayPresenter.cs:26-160 |

#### Story overlay (Story/StoryOverlayPresenter.cs)
| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Advance region / Continue plate | tap / CONTINUE | next line; after the last line EndSequence | n/a | none | StoryOverlayPresenter.cs:247,563-570 |
| Skip | SKIP > | EndSequence(): ends the WHOLE sequence (not one line), fires onCompleted exactly once (same as natural end), destroys host | Tutorial: TutorialStoryCompleted -> tutorial battle; Campaign pre-story: launches the stage; post-victory story: back to the result screen | none (label "SKIP >" reads like next-line) | StoryOverlayPresenter.cs:504-526,900-914 |
| (no Back control) | n/a | Skip is the only exit | n/a | none | n/a |
Entry points: Home STORY tile when onboarding incomplete (HP:1046), auto-start on Startup Continue (HP:318-322), Settings Replay Tutorial (HP:2195), per-stage pre/post stories (HP:753). Home stays ACTIVE under the tutorial Story (OnStartTutorialClicked does not hide it).

#### Campaign / battle Back landings (requested checks)
| Path | Result | Flags | file:line |
|---|---|---|---|
| Campaign Back | Home (or onExit if given); OpenCampaignWithReturnTo has no non-test callers so onExit is always null | none | HP:2252-2278,2250 |
| Campaign -> Launch -> battle -> Return to City | reopens Campaign (openers cleared) | none | HP:439-450 |
| Campaign -> Launch with no deck -> Deck Builder (returnToCampaignOnBack) -> Collection tab -> Back | Collection Back = LeaveToOpenerOrHome -> Home, NOT Campaign (returnToCampaignOnBack is lost on the Deck -> Collection hop) | BACK | HP:2423,2503-2508,2529 |
| Any Deck Builder Back while campaignOnboardingActive | forced to Campaign (clears the stack) even when opened via Home CARDS or Shop -> Collection | BACK | HP:2490-2499 |
| Deck Builder opened from Collection (DECK / FORMATION tab) -> Back | Home or Shop opener, not Collection (peer tabs by design, BACK-9) | none | HP:2531-2543,2500 |
| Battle from Deck Builder | does not exist (see opener section); BACK-8 branch inert | DEAD (HP:452 branch and comment) | HP:452, DeckBuilderPresenter.cs:85 |
| Empire -> Guild Hall marker -> nav bar Quests/Events/Mail/More | LeaveThen runs Guild Hall's Back (to Empire) then Home pushes ITS OpenGuildHallEntry; Back from the opened screen reopens a Home-hosted Guild Hall (Back = Home), not Empire | BACK | GuildHallEntryPresenter.cs:361-376, EmpirePresenter.cs:1184-1224, HP:1530-1540 |
| Gate-blocked Campaign launch -> Empire (returnToCampaignOnBack) -> Back | Campaign | none | HP:2292,1228 |

#### Flag list with one-line fix and owner
1. DUPLICATE Gold pill, Gems pill, SHOP rail all open Shop PACKS (HP:852,853,878): keep one currency door or give Gold a gold-specific landing; MS (Home).
2. DUPLICATE Stamina pill and "+" both -> Shop STAMINA REFILLS (HP:854,856): drop one hit region; MS (Home).
3. DUPLICATE/DEAD top banner vs Events badge, banner permanently hidden non-demo (HP:240,116): remove it or wire a real event source; MS (Home).
4. MISSING Events badge in non-demo: Events screen only holds a Battle Pass card (HP:857, EventsPresenter.cs:61): rename badge BATTLE PASS or hide until an event source exists; MS (Home/Quests).
5. DEAD Guild and World Map rail items absent non-demo, Guild Hall only reachable from Empire (HP:867-877): decide the release rail or add a non-demo Guild entry; WH (Guild/Frontier) with MS (Home).
6. TAB-SAME-PAGE Home chat tabs GLOBAL/GUILD plus lines area all open drawer Chat (HP:1723-1753): one chat target with channel pre-select; MS (Home/Social).
7. DUPLICATE chat lines area vs GLOBAL tab (HP:1753): same fix as 6; MS (Social).
8. DEAD PM chat tab disabled by design (HP:1729): hide it or label "Soon"; MS (Home/Social).
9. DEAD Language chips store a code nobody reads (SP:376, PlayerSettingsService.cs:57): hide until localisation or chat translation is wired; MS (Home/Settings).
10. DEAD/BACK Log Out ends on Home, message never visible, ignores opener (SP:576, HP:2183): route to Startup/sign-in and show the result there; MS (Home/Settings).
11. DEAD Replay Tutorial works once per session: _storyCompletionConsumed never reset (GameBootstrap.cs:1129,1148): reset it when Replay starts or the tutorial battle ends; CR (Battle/GameBootstrap) with MS (Home).
12. DEAD (non-demo) login claim unavailable, quest row 0 never completes, auto-open every launch, Home badge stuck (DailyLoginQuestsOpenValues.cs:55-71, HP:318-336,127-142): ship a server claim or stop auto-opening and badging; MS (Quests).
13. DUPLICATE Quest row 0 "Claim today's login" duplicates the login claim (DailyLoginQuestsService.cs:136-146): replace slot 0 with a play/win quest; MS (Quests).
14. Badge mismatch: Home counts slots 1..2, screen counts 0..2 (HP:135, DailyLoginQuestsPresenter.cs:98): count all 3 slots; MS (Home/Quests).
15. DUPLICATE Permit: silent local weekly grant plus CLAIM WEEKLY, three names VIEW PERMIT / EXPEDITION PERMIT / PERMIT WEEK KEY (HP:891,1022; Kit.cs:188; PermitWeekKeyPresenter.cs:108): one claim, one name; MS (Quests).
16. DEAD Battle Pass premium wells and UNLOCK PREMIUM always refuse (BattlePassOpenValues.cs:137,164): disable/hide or label "Coming soon"; MS (Quests).
17. DEAD VIP screen unreachable (HP:2131): add a Shop/Menu entry or delete the presenter; MS (Shop).
18. DUPLICATE tile BUY slot buys with one tap and skips the odds read (ShopPresenter.cs:1052): make the tile BUY select only, or require the ODDS panel first; MS (Shop).
19. BACK Deck Builder Back forced to Campaign whenever campaignOnboardingActive (HP:2490): force it only when launched from Campaign (returnToCampaignOnBack); MS (Deck) with CR (Campaign).
20. BACK Campaign -> no deck -> Deck Builder -> Collection tab -> Back goes Home (HP:2503-2508): carry returnToCampaignOnBack through onOpenCollection or push an opener; MS (Deck).
21. BACK Guild Hall opened from Empire: nav-bar screens return to a Home-hosted Guild Hall, not Empire (GuildHallEntryPresenter.cs:369-376): pass the real caller as the opener; WH (Guild) with CR (Empire).
22. DUPLICATE Empire "EXPEDITION" vs Field Operations "EMPIRE EXPEDITION" (EmpirePresenter.cs:286, HP:1794) and Circuit/Memory chips: keep both only if the different Back targets are intended; CR (Empire) / WH (Activities).
23. DEAD stale BACK-8 branch and comment for battle-from-Deck-Builder (HP:452, DeckBuilderPresenter.cs:85): delete the branch/comment or restore the launcher; MS (Deck).
24. Stale code: Frontier push comment (HP:184), BuildTabHubCards (HP:1921), OpenChatSocial (HP:2097), OpenCampaignWithReturnTo (HP:2250), OpenMenuHubFromGuildHall name (HP:1540): delete or wire; MS (Home) / WH (Frontier).

#### Not verifiable statically
- Which defines the real build uses (MOD_DEMO_DATA is not in ProjectSettings); every "non-demo" flag assumes it is unset.
- Runtime ordering: ReturnToHubIfLeafClosed (Update-driven), deferred Destroy on same-frame presenter swap in SwitchSocialDrawerTab, GameObject.Find(canvasName) while the old presenter is dying.
- Whether the Empire canvas is destroyed by CleanupStaleMetagameCanvases when Quests/Settings open from a Guild Hall that was opened from Empire (flag 21 depends on it).
- Whether a pack is auto-selected on Shop open (affects flag 18) and whether PackOpenRevealRunner enables CONTINUE on every path including Skip.
- Whether GameBootstrap resets _storyCompletionConsumed through code I did not grep (only three references found in GameBootstrap.cs).
- CampaignMapPresenter internals, Avatar, Empire internals and Frontier (CR/WH areas) were only sampled for their Back wiring.
- The Notifications toggle has no consumer found; effect not verified.
- Art-baked labels (MENU, EVENTS, STORY, CARDS) cannot be read from code.

﻿# nav_B - Campaign navigation audit (static, read-only)

Repo: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity (Assets/Scripts/UI/).
Abbreviations: CMP = CampaignMapPresenter.cs, CMP2 = CampaignMapPresenter.TwoLevel.cs, HP = HomePagePresenter.cs, GB = GameBootstrap.cs.
Flags used exactly: DUPLICATE, DEAD, TAB-SAME-PAGE, MISSING, BACK, none. Findings that fit no flag are listed under "Other defects". No TAB-SAME-PAGE was found in the Campaign area (the NORMAL/HARD tabs were already removed at CMP2:298).

#### Flow map (Back landing per step)

Home STORY tile -> (onboarding incomplete ? Tutorial Story : Campaign) -> L1 chapter map -> big-stage node -> L2 (full-screen map for Ch1; plain right panel for Ch2+) -> spot -> docked stage sheet -> PLAY -> [Gate / pre-Story / deck / stamina gates] -> Battle Formation -> START BATTLE -> Combat -> Result -> Replay / Next Stage / Campaign Map.

| Step | Back / exit lands on | Opener? |
|---|---|---|
| L1 Back (shared Btn_Back) | Home (HP:2265-2277) | yes |
| L2 map view Btn_Level2Back | L1 (CloseBigStagePanel) | yes |
| L2 plain view shared Back or X | L1 | yes (two controls, see DUPLICATE) |
| PLAY blocked: no deck | Deck Builder; its Back -> Campaign, rebuilt on L1 then auto-opens L2 of ReturnStageId | yes |
| PLAY blocked: Gate (UPGRADE GATE) | Empire; its Back -> Campaign L1 (ReturnStageId never set on this path) | NO (BACK) |
| PLAY blocked: stamina / locked / invalid config | stays on L2; message written to statusText (hidden under the L2 map) | n/a (DEAD message) |
| Battle LEAVE (confirm Leave) | Campaign map, L2 of ReturnStageId (HandleReturnToCityRequested -> OpenStoryCampaign) | yes |
| Result "Campaign Map" | same as LEAVE | yes |
| Result "Next Stage" OK | next stage Battle; its Result "Campaign Map" later returns to the STALE ReturnStageId | NO (BACK) |
| Result "Next Stage" fails (locked/gate/deck/stamina/no next) | Campaign map silently (HP:433-437) | label vs destination |
| Tutorial battle win ("Home") / SKIP TUTORIAL | Home | yes |
| Tutorial defeat ("Retry Battle") | restarts tutorial battle | n/a |

There is no hardware/Esc Back handler anywhere in Assets/Scripts (grep for KeyCode.Escape returns nothing). Not verifiable whether a platform layer handles it.

#### 1. Home STORY tile and tutorial path

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Pillar_0_STORY tile | STORY | OpenCampaignFromHome: if IsOnboardingIncomplete() -> OnStartTutorialClicked (opening Story) else OpenStoryCampaign | Story overlay -> Home; Campaign L1 Back -> Home | DEAD (tutorial loop, see below) | HP:917, HP:1044-1048, HP:103-111 |
| IsOnboardingIncomplete gate | n/a | true while totalMatches==0 and no claimed stage reward | n/a | DEAD | HP:103-111; totalMatches only changes in PlayerProfile.cs:602,621 (RecordMatchResult), which GB:10753-10760 skips for tutorial matches |
| Startup auto-start | n/a | on Home Start, if onboarding incomplete -> tutorial Story, else Daily Login | Home | none | HP:318-323 |
| Opening Story -> Formation | n/a | TutorialStoryCompleted -> GB.ConsumeTutorialStoryCompleted -> StartApprovedTutorialBattle + show Battle | n/a | DEAD on 2nd run (_storyCompletionConsumed never reset) | GB:1146-1153, GB:1129 (only 3 references) |
| Settings REPLAY TUTORIAL | (Settings label) | OnStartTutorialClicked | Home | DEAD after first consume (Story plays, no battle follows) | HP:2188-2196 |
| BeginCampaignOnboarding / OpenCampaignWithReturnTo | n/a | public seams with no non-test caller in Assets/Scripts | n/a | DEAD (unreachable) | HP:2729-2739, HP:2250 |
| Tutorial guided controls: Continue, SKIP TUTORIAL | Continue / SKIP TUTORIAL | step advance / OnReturnToCityPressed -> Home | Home | none | GB:6475, GB:3468-3480, GB:2475, GB:2549, GB:7815 |
| Tutorial result | Home (win) / Retry Battle (loss) | Home / restart tutorial | Home | none | GB:10779-10786 |

Tutorial loop (high confidence, static): a tutorial win does not record a match or claim a stage, so after "Home" the STORY tile still sees onboarding incomplete and replays the Story forever; the second Story ends with no battle because _storyCompletionConsumed stays true. No other production route into Campaign exists (Activities hub has no Campaign entry, HP:1790-1798; the World Map seam OpenCampaignWithReturnTo has no caller). A fresh profile can therefore never reach the Campaign map via Home. Verify in Play before treating as certain.

#### 2. Level 1 (chapter map) - CMP.BuildCampaignMapUI + CMP2.BuildLevelOneMap

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Shared Back Btn_Back | icon only ("< BACK" text disabled) | L2 open -> CloseBigStagePanel; else Home (onBackToHomeAction, destroys presenter) | Home | none | CMP:2362-2371 |
| Header TitleText / ProgressHint / StatusText | CHAPTER n: NAME / next battle hint / Stamina line | none (text) | n/a | none | CMP:2390-2394, CMP:2428-2448 |
| Wallet strip (compact) | Gold, Stamina pills | non-interactive | n/a | none | CMP:2452 |
| ChapterCrest, ChapterBanner, banner text | CHAPTER n / name | none (decor) | n/a | none | CMP2:145-152 |
| BigStage_1..6 node buttons | medal + "STAGE n" + CLEARED/PLAYABLE/LOCKED plate | OpenBigStagePanel(g,null) -> L2 | L1 | none (Locked: interactable=false, tap gives no feedback; by design) | CMP2:172-193 |
| Route / connectors, Track bar + 6 milestones + start/end medallions | none | decor, raycast off | n/a | none | CMP2:155-160, CMP2:296-310 |
| NORMAL / HARD tabs | removed | n/a | n/a | none (already removed; art Campaign_Tab_* still in Resources, unused) | CMP2:298 |
| Chapter select / chapter tabs | ABSENT | display chapter is computed (highest Gate-allowed chapter with an unlocked stage); no control switches chapter | n/a | MISSING | CMP:2136-2151, CMP:2384-2387 |
| Return/onboarding auto-open | n/a | initialCampaignStageId or static ReturnStageId opens the L2 for that stage on build | L1 | none | CMP2:199-205 |
| Legacy StageScrollView (StageNode_*, StageConnectors) | stage id + title labels | OpenStageDetails (legacy modal) | n/a | DEAD (hidden: CanvasGroup alpha 0, blocksRaycasts false, interactable false from OpenChapterView; never re-shown) | CMP:2456-2532, CMP:2733-2796 (onClick 2752), CMP:2925, CMP:2949-2957 |

#### 3. Level 2 (full-screen map for Ch1; plain right panel for Ch2-18) - CMP2.BuildLevel2Map / OpenBigStagePanel

The L2 map view is built only when the sub-stage ids start with "1-" and an approved map plus spot table exists (all 6 Ch1 maps are present in Resources/UI/Campaign/Level2). Chapters 2-18 get the plain 544x845 panel with rows.

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Level2Map root image | (map art) | swallows taps (raycast on); host of spots, header, sheet, toggle | n/a | none | CMP2:409-414 |
| Spot_{stageId} (2-5 per big stage) | ring + number "1-1" | OpenBigStagePanel(big, id) re-renders the sheet with that stage selected (does NOT launch) | L1 | none | CMP2:424-431 |
| Level2Header | CHAPTER n - STAGE m | none | n/a | none | CMP2:449-459 |
| Btn_Level2Back | icon | CloseBigStagePanel -> L1 | L1 | none (the shared Back at the same rect is covered by the map) | CMP2:462 |
| Btn_SheetToggle | > / < | show/hide docked sheet | n/a | none | CMP2:566-578 |
| Btn_SheetClose | close icon | CloseBigStagePanel, but object SetActive(false) in map view | L1 | DEAD (hidden but wired) | CMP2:511-522 |
| Btn_BigStageClose (plain view only) | X icon | CloseBigStagePanel -> L1 | L1 | DUPLICATE (shared Back, label BACK, same destination) | CMP2:511-522 |
| ChapterStage_{id} rows (plain view) | "1-1 Title" with medal | OpenBigStagePanel(big,id) select | L1 | none (equivalent of the spots) | CMP2:526-544 |
| Stage sheet: PanelTitle/State, StageInfo, Enemy, Reward slots | text | none | n/a | none | CMP2:506-508, CMP2:619-642 |
| Btn_Launch (sheet) | PLAY / UPGRADE GATE / CHAPTER LOCKED | PressLaunchFromPanel (section 4) | see section 4 | DUPLICATE (legacy modal Btn_Launch "LAUNCH BATTLE" runs the same path, but it is DEAD) | CMP2:648-662 |

#### 4. PLAY -> launch path (CMP2.PressLaunchFromPanel -> CMP.AttemptLaunch -> HP.TryLaunchCampaignStage)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Gate check | UPGRADE GATE (label) | ShowGateBlocked -> teardown Campaign, OpenEmpire(returnToCampaignOnBack:true) | Empire Back -> OpenStoryCampaign -> L1 (ReturnStageId is only set after the Gate return, CMP2:676-682) | BACK | CMP2:676-682, CMP:2833-2842, HP:2280-2293, HP:1230-1236 |
| Pre-story {id}_pre | (Story overlay) | StoryOverlayPresenter.PlaySequence then AttemptLaunch (Skip also launches; callback fires once) | n/a | none | CMP2:683-686 |
| No confirmed deck | none | Deck Builder with message; returnToCampaignOnBack | Deck Builder Back -> Campaign L1 -> auto-opens L2 of ReturnStageId | none | HP:2403-2425, HP:2488-2500 |
| Blocked: stamina / locked / invalid config | status line | writes statusText (header) only | stays on L2 | DEAD (message invisible in map view: header sits under the opaque full-screen Level2Map; visible only in plain view) | CMP:2861-2869, CMP:2337-2448, CMP2:409-414 |
| Launch OK | n/a | spends 1 stamina, destroys Campaign, OnToBattleClicked -> Battle Formation | LEAVE / Result return to Campaign | none | HP:2430-2444, HP:2623-2642 |

#### 5. Battle (GameBootstrap) - Formation and Combat

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Start button | START BATTLE | OnPrimaryActionPressed -> ConfirmFormation, Combat | none (no Back during combat) | none | GB:6440, GB:9431-9498 |
| Reset | Reset | OnLineupButtonPressed(false) -> StartNewMatch(allowSavedDeck:false): random player deck AND random enemy deck, even in a Campaign stage | n/a | MISSING (label promises a lineup reset; it re-rolls the match, dropping the stage enemy and the confirmed deck while _pendingCampaignStage stays set) | GB:6091, GB:11306-11316, GB:1546-1547 |
| Auto Formation | AUTO FORMATION | OnAutoFormationPressed -> PerformAutoFormation | n/a | none | GB:6119, GB:9577-9626 |
| Auto Battle | AUTO BATTLE / "Unlocks at Avatar Level 12" | confirm flow; locked below level 12 | n/a | none (locked plate states the reason) | GB:6509, GB:6568-6621 |
| Auto Battle CONFIRM / CANCEL / outside catcher | CONFIRM / CANCEL | ConfirmAutoBattle / CancelAutoBattleConfirmation (CHECKED 2026-10-18: CONFIRM only sets _autoBattleActive and relabels; no code reads it to play for the player, see V4 Part B) | n/a | none | GB:6537-6552 |
| Speed toggle | SPEED x1 / x2 | ToggleBattleSpeed | n/a | none | GB:9689, GB:9702 |
| LEAVE | built as "LEAVE"; relabelled "Campaign Map" in a Campaign match, else "Home" | RequestLeaveBattle -> confirm "Leave this battle?" -> Leave -> OnReturnToCityPressed -> Campaign map, L2 of ReturnStageId | Campaign map | none (stamina already spent; confirm shows no consequence text) | GB:6494, GB:9111-9171, GB:11637-11641, GB:11141-11150 |
| Leave confirm Leave / Stay | Leave / Stay | exit / close | Battle | none | GB:9135-9136 |
| Spell orbs (up to 4) | icon + cost badge | quick tap -> OnSpellTapped (cast or arm lane targeting); hold -> tooltip | n/a | none | GB:7308-7345, GB:9969-10039 |
| Spell target CANCEL + enemy lane buttons | CANCEL | CancelSpellTargeting / OnSpellTargetLanePressed | Battle | none | GB:10299-10305, GB:10088 |
| Reinforcement orb ("+" plate) | none (rail caption OPEN / Next window: Clash n) | OnReinforcementOrbPressed only shows a hint line; does not deploy | n/a | DEAD (plate reads as an action, tap is informational only) | GB:7541-7564, GB:7631-7637 |
| Reinforcement pips CLASH 4 / CLASH 8 | CLASH 4/8 | none (raycast off) | n/a | none | GB:7596-7617 |
| Hand cards | card | Formation: select/deselect; Combat: card detail | n/a | none | GB:12129, GB:9222-9237 |
| Hand tray arrows | < > | ScrollHandTray | n/a | none | GB:4179-4204 |
| Lane buttons | FRONT / MIDDLE / BACK LINE | OnLanePressed: lane picker, deploy, reinforce or spell target | n/a | none | GB:4768, GB:9286-9343 |
| Lane picker Done / occupied / available cards | Done | CloseLanePicker, recall, deploy | Battle | none | GB:8303, GB:8381, GB:8407 |
| Card detail action / Close | (dynamic) / Close | select card / CloseCardDetail | Battle | none | GB:8518, GB:8526 |

#### 6. Battle Result

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Play-again button | "Replay" (win), "Retry" (loss), "Retry Battle" (tutorial loss) | OnPlayAgainOrRetryPressed: loss = new attempt, costs 1 stamina, stage kept. Win = ordinary random-enemy match, no stamina, no stage (Home clears _pendingCampaignStage on every campaign win) | Result | MISSING ("Replay" implies replaying the stage; a stage replay does not exist) | GB:8722, GB:10830-10831, GB:10978-11017, HP:631-642 |
| Next Stage (win and a next stage exists) | Next Stage | OnNextStagePressed -> HandleNextStageRequested -> TryLaunchNextCampaignStage; any failure falls back to the Campaign map with no message | next battle's Result/LEAVE returns to the stale ReturnStageId (not updated) | BACK | GB:8741, GB:10834-10836, GB:11038-11045, HP:433-437, HP:2451-2466, CMP2:682 |
| Return button | "Campaign Map" (campaign), "Home" (non-campaign / tutorial win) | OnReturnToCityPressed -> OnReturnToCityRequested -> HandleReturnToCityRequested -> Campaign map (L2 of ReturnStageId) or opener/Home | Campaign L2 sheet / Home | none (label already matches the destination, DUP-13) | GB:8731, GB:10830, GB:11050-11110, HP:439-465 |
| Reward tiles (3) | Gold / Materials / first-clear | none | n/a | none | GB:8773-8790 |
| Dedicated Back | none exists | exits are the buttons above only | n/a | none | n/a |

#### 7. Legacy modal / stage nodes still in code

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| StageNode_{id} buttons | id + title | OpenStageDetails | n/a | DEAD (layer hidden, see Level 1) | CMP:2733-2796 |
| StageDetailModal Btn_Launch | LAUNCH BATTLE / UPGRADE GATE / CHAPTER LOCKED | same gate/story/AttemptLaunch path as PLAY | n/a | DEAD + DUPLICATE (PLAY) | CMP:3039-3073 |
| StageDetailModal Btn_Close | X (art) | destroy modal | n/a | DEAD | CMP:3090-3115 |
| Test seams ClickStageNodeForTests, ClickLaunchButtonForTests, OpenStageDetailsForTests | n/a | exercise the legacy path only | n/a | DEAD in production | CMP:2018, CMP:2081-2104 |
| AttemptLaunch branch for detailModalObj | n/a | destroys a modal that production never creates | n/a | DEAD | CMP:2855-2859 |
| Campaign_Tab_Normal/Hard, Campaign_BackButton_Empty, Campaign_MailButton, Campaign_MenuButton art | n/a | not referenced by the Level 1/2 code read | n/a | none (orphan art; callers outside the files read not grepped) | Resources/UI/CampaignKit |

#### Every flag found: recommended fix and owner

| # | Flag | Item | One-line fix | Owner |
|---|---|---|---|---|
| 1 | DEAD | Fresh profile can never reach Campaign: tutorial win records nothing, STORY tile re-routes to the tutorial forever | Persist an onboarding-complete flag on tutorial victory/skip and make STORY open Campaign afterwards | Home (MS) for STORY routing; Battle (CR) for the completion signal |
| 2 | DEAD | _storyCompletionConsumed never reset: Settings REPLAY TUTORIAL and any 2nd Story run end with no battle | Reset it when the tutorial starts/exits (or consume per Story run) | Battle (CR) |
| 3 | DEAD | OpenCampaignWithReturnTo and BeginCampaignOnboarding have no production caller | Delete, or wire to a real entry (World Map Campaign button) | Home (MS) |
| 4 | MISSING | No chapter select: map always shows the highest allowed chapter, earlier chapters unreachable for replay | Add a chapter selector (arrows or list) on L1 that sets the displayed chapter | Campaign (CR) |
| 5 | DEAD | Legacy StageScrollView nodes, StageDetailModal (LAUNCH BATTLE, Btn_Close), AttemptLaunch modal branch | Remove after retargeting tests to the L1/L2 seams | Campaign (CR) |
| 6 | DUPLICATE | PLAY vs legacy LAUNCH BATTLE (same path, different label) | Falls away with #5 | Campaign (CR) |
| 7 | DUPLICATE | Plain-view X (Btn_BigStageClose) and shared BACK both go to L1 | Drop the X in plain view, keep the shared Back | Campaign (CR) |
| 8 | DEAD | Btn_SheetClose hidden but wired in map view | Do not create it when mapView | Campaign (CR) |
| 9 | DEAD | Stamina/locked/invalid-config/Gate messages written to statusText, hidden under the opaque L2 map | Show the message inside the L2 sheet or as a toast above the map | Campaign (CR) |
| 10 | BACK | UPGRADE GATE -> Empire -> Back lands on L1, not the L2 sheet that opened it | Set ReturnStageId = stage.stageId before the Gate branch in PressLaunchFromPanel | Campaign (CR) |
| 11 | BACK | Next Stage launches without updating ReturnStageId; Campaign Map afterwards re-opens the old stage's sheet | Set CampaignMapPresenter.ReturnStageId = nextId in the Next Stage handler | Campaign (CR) with Home (MS) seam |
| 12 | MISSING | "Replay" on a campaign win starts a random non-stage match for free | Relabel (e.g. Free Match) or re-arm the same stage at 1 stamina | Battle (CR) |
| 13 | MISSING | Battle "Reset" re-rolls player and enemy decks inside a Campaign stage | Hide Reset when _pendingCampaignStage != null, or reset only the formation | Battle (CR) |
| 14 | DEAD | Reinforcement "+" orb tap is a hint only | Make it act (open hand prompt in an OPEN window) or remove the "+" affordance | Battle (CR) |

#### Other defects (flag none)

- Next Stage failure falls back to the Campaign map with no explanation (locked/gate/no deck/no stamina look identical). Fix: show the reason or disable the button with the reason. Owner Battle/Campaign (CR).
- LEAVE forfeits the already-spent stamina; the confirm deliberately shows no consequence text (GB:9111). Product call. Owner Battle (CR).
- Chapters 2-18 have no L2 map art/spot tables (StartsWith("1-"), Level2MapPathFor has 6 entries), so L2 differs by chapter (plain panel). Owner Campaign (CR), art-gated.
- LEAVE is built with label "LEAVE" but always relabelled by RefreshPhaseControls (GB:6494 vs GB:11640); tests or captures reading the built name may disagree.

#### Not verifiable statically

- Runtime z-order and hit-testing (chapterViewObj set last sibling at CMP2:580; header and shared Back under Level2Map), and that the shared Back is truly unreachable in L2 map view.
- Whether the status text is really occluded in L2 map view (depends on map sprite alpha and canvas order).
- The tutorial dead-end (#1, #2): confirmed from code paths and greps but not run; a profile migration, dev seed or StartupSoftLanding flow could set stage claims elsewhere.
- Hardware/Esc Back handling and any platform layer outside Assets/Scripts.
- Story overlay behaviour for pre/post stage sequences (own Skip/Back, owned by Story) and the Deck Builder / Empire screens beyond their Back callbacks.
- Whether the orphan CampaignKit art (tabs, mail, menu buttons) is referenced from outside the files read.
- Whether SetBattleCanvasVisible(true) after the tutorial Story hides the Home canvas (not seen in ConsumeTutorialStoryCompleted; Battle canvas order presumably covers it).


﻿# Navigation audit C - Deck Builder / Collection / Avatar / Empire (static, current code)

Repo: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity, Assets/Scripts/UI/. Nothing run, nothing edited.
Short names: DB = DeckBuilderPresenter.cs, DSK = DeckShellKit.cs, COL = CollectionPresenter.cs, AV = AvatarPresenter.cs, SLP = SpellLoadoutPickerPresenter.cs,
EMP = EmpirePresenter.cs, EBD = EmpireBuildingDetailPresenter.cs, HP = HomePagePresenter.cs.
Opener plumbing: HP has ONE opener stack (HP:182-213). LeaveToOpenerOrHome() pops the stack, else clears it and shows Home.

#### Headline facts requested
- Deck Builder has NO EVOLVE panel. EVOLVE (and the Burn buttons) live only on the CARDS tab, i.e. CollectionPresenter (COL:853, 894-923).
- Deck Builder has NO Start / To Battle / Play button. Its only buttons are tabs, card taps, RECOMMENDED DECK, CONFIRM / SAVE DECK, Back (+ formation-board controls).
- The embedded FORMATION board launches NO battle: DB has zero references to GameBootstrap / SetBattleCanvasVisible / StartNewMatch / OnToBattle (grep verified).
  It is a local FormationPreview (DeckFormationLogic.cs:13) that is not saved and not read by battle. onOpenFormation is accepted and ignored (DB:80-85). Board note says "Preview only." (DB:416).
- The only path that starts a battle from the Deck area is indirect: Campaign map -> Launch -> HP.TryLaunchCampaignStage -> HP.OnToBattleClicked(stage) (HP:2443/2623). If the deck is invalid that path opens Deck Builder with returnToCampaignOnBack (HP:2423); Back returns to Campaign (HP:2494-2498). There is no Home "To Battle" tile in the current build (OnToBattleClicked is reached only from Campaign launch and tests).

#### 1. Deck Builder (DeckBuilderPresenter + DeckShellKit) - opened by Collection DECK / FORMATION tabs, Campaign deck-blocked launch (HP:2423), HP:2629

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Shared Back | < BACK (Btn_Back_Rail) | Leaves Deck Builder (saves profile) | returnToCampaign/onboarding -> Campaign map; else LeaveToOpenerOrHome (Shop or Home) | none (but see BACK finding B1 for the CARDS-tab detour) | DB:828-832; HP:2488-2501 |
| Tab CARDS | CARDS | CollectionPresenter (tears DB down, OpenCollection) | Collection's Back = opener-or-Home (the Campaign-return context is dropped) | BACK | DSK:168; DB:341-342; HP:2503-2508 |
| Tab FORMATION | FORMATION | In-page: ShowFormationTab swaps panels, builds embedded preview board | same screen; shared Back as above | none (in-page view, launches nothing) | DSK:170; DB:343, 380-394 |
| Tab DECK | DECK (enum name Collection) | In-page: ShowCollectionTab; non-interactive while selected | same screen | none | DSK:172-174, 203; DB:344, 362-370 |
| Owned-card tile | (card face) | Adds card to active deck (no nav) | - | none | DB:871-874 |
| Active-deck tile | (card face) | Removes card from deck (no nav) | - | none | DB:896-897 |
| RECOMMENDED DECK | RECOMMENDED DECK | Stages top ATK+HP deck (no nav, unsaved) | - | none | DB:836-840, 939-953 |
| CONFIRM / SAVE DECK | CONFIRM / SAVE DECK | ConfirmDeck: writes activeDeckCardIds, SaveManager.Save(); stays on screen. No battle start. | - | none | DB:842-847, 955-976 |
| Formation tray card | (card face) | Selects card for the preview board (no nav) | - | none | DB:524-529 |
| Formation tile | (slot tile, drop target) | Places selected card in lane, or selects occupant (no nav) | - | none | DB:533-554, 557-564 |
| Formation card drag | (drag) | FormationCardDrag -> DropFormationCard | - | none | DB:528-529, 1378-1428 |
| REMOVE FROM BOARD | REMOVE FROM BOARD | Removes selected card from preview board | - | none | DB:479 |
| Wallet strip | Gold/Gems/Stamina/Materials | Display only (no Button; raycastTarget false) | - | none | DB:319; MetagameWalletStrip.cs:162 |
| Title / deck counter text | DECK BUILDER / Deck n/10 | Both enabled=false (hidden) | - | none | DB:299, 308 |
| Status line copy | "...before Campaign or To Battle" / "ready for Campaign / To Battle" | Text only | - | MISSING (copy names a "To Battle" action; no such Home tile exists in the current build) | DB:62-68, 1115, 1118 |
| onOpenFormation parameter | (none) | Accepted and ignored; HP no longer passes it | - | DEAD (dead parameter, not a UI element) | DB:80, 85 |

Deck Builder notes
- DSK header comment (DSK:10-12) and DB:310, 333 still describe FORMATION as the "existing pre-battle formation entry / launcher". Stale since MS-41 (D64); code is the in-page preview. Comment-only.
- After CONFIRM / SAVE there is no forward CTA; the player must tap Back (to Campaign when opened from a blocked launch, else Home/opener).
- Back from the FORMATION tab is the same shared Back (leaves the Deck Builder, not "back to DECK tab").

#### 2. Collection (CollectionPresenter) - opened by Home CARDS tile, Shop pack-open, and the DB CARDS tab

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Home pillar tile | CARDS | OpenCollection() (Collection = Cards tab; Deck Builder is a peer tab inside it) | Back -> Home | none | HP:917 (action[1]), HomeArtBoundLayout.cs:540; HP:2514-2545 |
| Shared Back | < BACK (BackButton) | _onBackToHomeAction -> save, LeaveToOpenerOrHome | Shop when opened from Shop (opener pushed HP:2573), else Home | none | COL:460; HP:2524-2530 |
| Tab CARDS | CARDS | Selected; non-interactive | - | none | COL:162; DSK:168, 203 |
| Tab FORMATION | FORMATION | onOpenFormation -> destroys Collection, OpenDeckBuilder(startOnFormation:true) (embedded preview board, not battle) | Deck Builder's Back = opener-or-Home (not back to Collection) | none (lands in the same DeckBuilderPresenter as the DECK button, differing only by starting tab) | COL:163; HP:2537-2543 |
| Tab DECK | DECK (object OpenDeckBuilderButton, text overridden from "OPEN DECK BUILDER") | OpenDeckBuilder() | Deck Builder Back = opener-or-Home | none | COL:462-482; HP:2531-2536 |
| Card tile | (card face) | ShowDetail in-page | - | none | COL:646 |
| Search field / class chips / sort cycle | Search owned cards... / All, <class> / Sort: ... | In-page filter/sort | - | none | COL:256-260, 1268-1288, 1330 |
| EVOLVE button | Evolve (<gold>g + ...) / Evolve (max step) | AttemptEvolve -> CollectionEvolutionService.TryEvolve; disabled with reason line when not allowed. Only built when profile.UsesCollectionV1 && record != null | - | none (conditional: legacy profiles get EVOLUTION text but no button) | COL:853-866, 839-842, 1034-1057 |
| Burn -> XP / Sacrifice / Forge / Dust | four Burn buttons | AttemptBurn(path); only when CopyCount >= 2 | - | none | COL:890-923, 1012-1032 |
| Permit pill / wallet strip | Permits n/cap; Gold... | Display only | - | none | COL:209-215 |
| Header title | CARD COLLECTION | enabled=false | - | none | COL:153-154 |

#### 3. Avatar (AvatarPresenter) - opened by Home identity block and by Empire AVATAR button

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Home identity hit area | (player name / avatar block, no label) | OpenAvatar() | Avatar Back -> Home | none | HP:850 |
| Empire header button | AVATAR | OpenAvatar(returnToEmpireOnBack:true) | Avatar Back -> OpenEmpire() (default Empire) | BACK (loses Campaign-return context, see B2) | EMP:254-283; HP:1251-1257, 1272-1277 |
| Shared Back | < BACK (Btn_Back) | NavigateAway(_onBackToHome) (fade-out then callback) | Home, or Empire if opened from Empire | none | AV:122; HP:1270-1282 |
| SPELL LOADOUT button (only action besides Back) | SPELL LOADOUT | NavigateAway(_onOpenSpellLoadout) -> OpenSpellLoadoutPicker(returnToAvatar:true, avatarReturnsToEmpire) | Spell Loadout Back -> OpenAvatar(...) (the opener), preserving the Empire flag | none | AV:253-277; HP:1290-1293, 2151-2166 |
| Deck summary: BATTLE DECK strip (10 slots) | BATTLE DECK n | Display only, no handler | - | none (see note) | AV:342-359 |
| Deck summary: DECK BONUSES | DECK BONUSES | Display only | - | none | AV:362-380 |
| Spell orbs row (6 slots) + header text | SPELL LOADOUT (26pt text header) | Display only (raycastTarget=false); same words as the button | - | none (see note) | AV:322-341 |
| Level bar / portrait well / name / featured card | AVATAR LEVEL n / name | Display only | - | none | AV:209-234, 281-287 |
| onOpenEmpire parameter | (none) | Ignored by Avatar (D60); HP still wires a handler that is therefore unreachable | - | DEAD (dead callback + dead OpenEmpire(returnToAvatarOnBack:true) branch) | AV:44-47; HP:1283-1289, 1238-1245, 1255 |

Spell Loadout picker (SpellLoadoutPickerPresenter), reached only from Avatar in production (OpenSpellLoadoutPicker() with no args exists only as a test seam, HP:2074)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Shared Back | < BACK (Btn_Back) | Tear down, _onBack | Avatar (OpenAvatar(avatarReturnsToEmpire)); unconfirmed picks are discarded without a prompt | none | SLP:227-231; HP:2154-2162 |
| Spell tile | (spell name/icon) | SelectSpell in-page | - | none | SLP:466, 505-538 |
| CONFIRM LOADOUT | CONFIRM LOADOUT | ConfirmSelection -> SpellLoadoutSelection.TryApply, saves; stays on screen | - | none | SLP:490-503, 552-579 |

Avatar notes
- Avatar deck summary is read-only. No tap path from Avatar to the Deck Builder (BATTLE DECK strip) and none from the spell orbs to the picker (only the SPELL LOADOUT button). Not flagged (no label implies a destination), but players may expect them to be tappable.
- The Empire button on Avatar was removed (D60); the Avatar has no route to Empire any more.

#### 4. Empire (EmpirePresenter + EmpireBuildingDetailPresenter) - opened by Home EMPIRE pillar and by the Campaign Gate-blocked launch (HP:2292)

Entry/back context (HP:1217-1258): Home EMPIRE tile (HP:917) -> Back = Home. Campaign gate-blocked (HP:2292) -> Back = Campaign map. The "from Avatar" return branch is unreachable now (see D5).

##### 4a. Header and chrome

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Shared Back | < BACK (Btn_Back) | HandleBackToHome (fade, teardown, _onBackToHome) | Home / Campaign (returnToCampaignOnBack) | none | EMP:222, 158-175; HP:1228-1250 |
| Title | EMPIRE | text | - | none | EMP:224 |
| Avatar summary | Avatar Lx . Cap . Start HP | text | - | none | EMP:235-252, 1036 |
| AVATAR button (when _onOpenAvatar != null; Home passes it) | AVATAR | Avatar screen | Avatar Back -> Empire (plain OpenEmpire()) | BACK | EMP:254-283; HP:1251-1257 |
| EXPEDITION button | EXPEDITION | OpenExpedition (EmpireExpeditionPresenter, tears Empire down) | Back rebuilds Empire (BuildUI; zoom/pan reset) | DUPLICATE | EMP:286-310, 90-109 |
| Gold / Materials pills | Gold n / Materials n | display only | - | none | EMP:334-339 |
| Well texts on terrain | Materials n / Gold n | display only | - | none | EMP:1825-1826 |

##### 4b. Building markers/plates on the terrain (10 markers, one tap area each)

| Element | Label (plate) | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Castle marker | CASTLE Lv n | OpenBuildingDetail(Castle) popup | popup Back -> Empire | none | EMP:1718, 1936 |
| Barracks marker | BARRACKS Lv n | detail popup | Empire | none | EMP:1721, 1936 |
| Gate marker | GATE Lv n | detail popup | Empire | none | EMP:1727, 1936 |
| Storage marker | STORAGE Lv n | detail popup | Empire | none | EMP:1723, 1936 |
| Quarry marker | QUARRY Lv n | detail popup | Empire | none | EMP:1719, 1936 |
| Embassy marker | EMBASSY Lv n | detail popup | Empire | none | EMP:1724, 1936 |
| Prison marker | PRISON Lv n | detail popup | Empire | none | EMP:1725, 1936 |
| Training Grounds marker | TRAINING Lv n (popup title "TRAINING GROUNDS") | detail popup | Empire | none (short plate label vs full popup title) | EMP:1722, 2168 |
| Tree of Knowledge marker | KNOWLEDGE Lv n (popup title "TREE OF KNOWLEDGE") | detail popup | Empire | none (short plate label vs full popup title) | EMP:1726, 2169 |
| Academy marker | RESEARCH Lv n | NOT the Academy detail popup: OpenCc10FrontierOnResearch (Frontier shell, Individual Research section) | Frontier Back -> Empire | DEAD (Academy has an upgrade ladder, HasUpgradeLadder:true, but its detail/UPGRADE popup is unreachable from the UI; no other caller of OpenBuildingDetail(Academy)) | EMP:1719, 1933-1934, 2167; EmpireBuildingRoster.cs:148 |
| Plate state overlays (medallion badge, progress bar, timer) | lock / hammer / arrow / COLLECT / MAX | Display only (non-raycast) | - | none | EMP:2019-2131 |
| Hidden CastleRow / BarracksRow / GateRow (row button + UPGRADE button each) | UPGRADE (button label) | Handlers OnUpgradeCastle/Barracks/Gate. Rows are SetActive(false) in ApplyEmpireShellLayout and re-hidden in SelectBuilding, so the buttons are never on screen. The same handlers are reached only indirectly through the popup's onV1Upgrade | - | DEAD | EMP:473-478, 617-624, 712-716, 2190-2218 |
| CreateVariantChip | (chip) | Method has no callers | - | DEAD (dead code) | EMP:1665-1702 |
| RemainingStructuresStrip lookup | (none) | root.Find returns null (strip no longer built) | - | DEAD (dead code) | EMP:634-636 |

##### 4c. Activity markers on the terrain (EmpireActivityMarkers EMP:1337-1345, routes EMP:1355-1367)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Marker Frontier | FRONTIER | OpenCc10Frontier (Cc10FrontierPresenter popup, default section) | Frontier Back -> Empire (or returnOverride when opened from Home World Map) | none (World Map and Research are sections of this same shell, also reached from other entries) | EMP:1339, 1359, 1546-1577 |
| Marker Expedition | EXPEDITION | OpenExpedition (same as header EXPEDITION button) | Empire rebuilt | DUPLICATE | EMP:1340, 1360 |
| Marker GuildHall | GUILD HALL | OpenGuildHallEntry (GuildHallEntryPresenter popup over Empire) | Guild Hall Back -> Empire (and Frontier section if it came from Frontier) | BACK (Guild Hall bottom-nav "Home" slot calls the same _onBack, so from Empire it lands on Empire, not Home) | EMP:1341, 1361, 1184-1231; GuildHallEntryPresenter.cs:358 |
| Marker WarRoom | WAR ROOM | OpenWarRoomReconstructions (TacticalPuzzlePresenter, title "WAR-ROOM RECONSTRUCTIONS") | Back -> Empire (SetEmpireInputBlocked(false)) | DUPLICATE (Home Activities hub also has WAR ROOM, HP:1796/1854; same label, same destination) | EMP:1342, 1362, 1488-1494; TacticalPuzzleSlate.cs:23 |
| Marker CommandCircuit | COMMAND CIRCUIT | OpenSoloCircuit (popup, onBack:null) | Close -> Empire stays underneath | DUPLICATE (Home Activities hub COMMAND CIRCUIT, HP:1792/2028; same label) | EMP:1343, 1363, 1510-1515 |
| Marker MemoryExpedition | MEMORY | OpenMemoryExpeditionFromEmpire (MemoryExpeditionPresenter, title "MEMORY EXPEDITION") | Back -> Empire (input unblocked) | DUPLICATE (Home Activities hub label is "MEMORY EXPEDITION", HP:1793/2120) | EMP:1344, 1364, 1465-1471 |

##### 4d. Zoom control (bottom right)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Zoom out | minus glyph | SetEmpireZoom(Overview); disabled at Overview | - | none | EMP:1255, 1283 |
| Zoom in | + | SetEmpireZoom(Detail); disabled at Detail | - | none | EMP:1256, 1282 |
| Wheel / pinch / double-tap | (gesture) | same two stops | - | none | EMP:1843-1845, 1319-1331 |

##### 4e. Building detail popup (EmpireBuildingDetailPresenter, kit shell path BuildShellBody)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| UPGRADE (Btn_Upgrade; shown only when HasUpgradeLadder) | UPGRADE + sub-label (Lv a > Lv b, BUSY, NEED GOLD, CASTLE Ln FIRST, EARN MATERIALS) | OnUpgradePressed: if not startable, prints the reason in the STATUS panel and stays; else onV1Upgrade -> TryStartUpgrade, then Close() | Closes popup -> Empire | DEAD for the EARN MATERIALS state (label promises a route; the press only prints text. The Expedition auto-route is in TryStartUpgrade EMP:1092-1096, which the popup never reaches because it pre-checks Startable) | EBD:737-746, 802-847; EMP:1163-1170, 1082-1099; EmpireUpgradeQuote.cs:176 |
| CLAIM (Btn_Claim; replaces UPGRADE when state is ReadyToCollect) | CLAIM + "Level n" | OnClaimPressed -> TryClaimComplete, OnStateChanged, rebuilds popup (stays open) | stays in popup; Back returns to Empire | DUPLICATE (same action as Empire's COLLECT UPGRADE button and the plate suffix "COLLECT") | EBD:731-739, 771-783 |
| Requirements | REQUIREMENTS (static panel, no button in this shell) | Display only | - | none (no "View Requirements" control in the kit shell) | EBD:716-722 |
| Back | < BACK (Btn_Return) | Close() -> _onClose (destroys popup, restores Empire raycasts) | Empire | none | EBD:749, 849-855; EMP:1155-1162 |
| Btn_ViewRequirements hit area (generic/fallback shell only, built only if the kit shell sprite is missing) | (transparent, over baked art) | Prints EmpireCastleInterlock.PlayerStatus for every building | - | DEAD (fallback-only, wrong text for non-Castle buildings; unreachable in a normal build) | EBD:501-502 |
| Non-ladder building (GuildHall kind) | - | UPGRADE root inactive | - | none (GuildHall is not a terrain marker; reached via the GUILD HALL activity marker) | EBD:746 |

##### 4f. Collect / construction

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| CollectConstructionButton (bottom-left; visible only when ready) | COLLECT UPGRADE | OnCollectConstruction -> TryClaimComplete, message, refresh | - | DUPLICATE (CLAIM in popup, COLLECT on plate, "Collect to apply" / "Claim it." in status copy) | EMP:556-557, 650-651, 890-891, 1116-1137 |
| Status / project detail / message lines | QUEUE ... | Hidden holders (SetActive(false)); text still written | - | none | EMP:625-632 |

#### Flags found (every one) - recommended fix and owner

| # | Flag | Where | One-line fix | Owner |
|---|---|---|---|---|
| B1 | BACK | Deck Builder (opened from a Campaign deck-blocked launch or onboarding) -> CARDS tab -> Collection Back goes Home, not Campaign (OpenCollection has no return-to-campaign context; the campaign return is only in the DB closure). DB:341-342, HP:2503-2508, 2524-2530 | Carry the campaign return through the tab hop: push a "reopen Campaign" opener (PushOpener) when Deck Builder is opened for a blocked launch so Collection's LeaveToOpenerOrHome pops to Campaign | MS seat (Deck) |
| B2 | BACK | Empire opened from a Gate-blocked Campaign launch -> AVATAR -> Back -> plain OpenEmpire(); Empire Back then goes Home, not Campaign. HP:1256, 1275 | Use the opener stack in OpenAvatar/OpenEmpire (push "reopen Empire with returnToCampaignOnBack") instead of booleans | CR (Empire/Avatar) |
| B3 | BACK | Guild Hall opened from Empire: bottom-nav Home slot (and Quests/Events/Mail/More via LeaveThen) call _onBack, which only closes the popup and shows Empire. GuildHallEntryPresenter.cs:358-372, EMP:1210-1230 | When opened from Empire, hide/relabel the Home nav slot, or make Empire's callback also close Empire and show Home before LeaveThen opens a Home hub | WH (Guild) |
| D1 | DEAD | Academy upgrade unreachable: marker opens Research, nothing opens Academy detail. EMP:1933-1934 | Add an Academy detail route (e.g. a BUILDING/UPGRADE entry inside the Research section) so the ladder is reachable, or set HasUpgradeLadder:false | CR (Empire) |
| D2 | DEAD | Castle/Barracks/Gate row + UPGRADE buttons are permanently SetActive(false). EMP:617-624, 712-716, 2190-2218 | Delete the row Button/UPGRADE UI; keep OnUpgradeX/TryStartUpgrade for the popup; migrate tests | CR (Empire) |
| D3 | DEAD | "EARN MATERIALS" UPGRADE sub-label in the popup only prints text; the Expedition route lives in TryStartUpgrade, which the popup bypasses. EBD:802-847, EMP:1092-1096 | In OnUpgradePressed, on NeedMaterials call a new onEarnMaterials that closes the popup and runs OpenExpedition; else rename the label to the plain reason | CR (Empire) |
| D4 | DEAD | CreateVariantChip (EMP:1665) and the RemainingStructuresStrip lookup (EMP:634) are dead code | Delete both | CR (Empire) |
| D5 | DEAD | onOpenEmpire on Avatar is ignored (D60) but HP still wires OpenEmpire(returnToAvatarOnBack:true) and Empire has the matching returnToAvatarOnBack paths. AV:44-47, HP:1238-1245, 1255, 1283-1289 | Remove the unreachable callback and the returnToAvatarOnBack parameter chain | CR (Avatar) |
| D6 | DEAD | Btn_ViewRequirements in the generic fallback shell shows the Castle interlock text for every building. EBD:501-502 | Remove the fallback hit region (requirements are a static panel in the kit shell) | CR (Empire) |
| D7 | DEAD | onOpenFormation parameter on DeckBuilderPresenter.Initialize is accepted and ignored. DB:80, 85 | Drop the parameter | MS seat (Deck) |
| M1 | MISSING | Deck Builder status copy says confirm "before Campaign or To Battle" and "ready for Campaign / To Battle"; there is no To Battle button in the current build. DB:62-68, 1115, 1118 | Reword to "before launching a Campaign stage" (update the Soft EditMode asserts that pin the literal) | MS seat (Deck) |
| DUP1 | DUPLICATE | Empire Expedition opens from the header EXPEDITION button AND the EXPEDITION terrain marker (same label); the Home Activities hub calls the same screen "EMPIRE EXPEDITION" (HP:1794). EMP:293, 1360 | Keep one Empire entry (drop the header button, keep the marker) and use one label ("EMPIRE EXPEDITION") in both places | CR (Empire), coordinate with WH (Activities hub) |
| DUP2 | DUPLICATE | Memory Expedition: marker "MEMORY" vs hub "MEMORY EXPEDITION" vs screen title "MEMORY EXPEDITION". EMP:1344, HP:1793 | Rename the marker to "MEMORY EXPEDITION" | CR (Empire) / WH (Activities) |
| DUP3 | DUPLICATE | War Room and Command Circuit are reachable from both Empire markers and the Home Activities hub (same labels). Back differs: Empire marker -> Empire, hub -> Home (not the hub). EMP:1342-1343, HP:1792-1796 | Keep both (intentional) but document it and make hub Back return to the hub | WH (Activities) |
| DUP4 | DUPLICATE | Collect verb is inconsistent: COLLECT UPGRADE (button), CLAIM (popup), COLLECT (plate), "Collect to apply" / "Claim it." (status). EMP:557, EBD:733, EMP:2105 | Standardise on one word ("COLLECT") in all places | CR (Empire) |

Soft overlaps (not flagged)
- FRONTIER marker, Academy RESEARCH plate, and Home's WORLD MAP rail hit all open the one Cc10Frontier shell (different sections), under three labels. Fine if intentional (HP:875/932, EMP:1359, 1934).
- COL FORMATION tab and COL DECK tab both land in DeckBuilderPresenter (starting tab differs). Not a TAB-SAME-PAGE defect, but both use Back = opener-or-Home, so Collection -> Deck -> Back skips Collection (design BACK-9 "peer tabs").
- No TAB-SAME-PAGE flag found: Deck Builder FORMATION/DECK are distinct in-page views; CARDS leaves to Collection.

#### Not verifiable statically
1. Whether tactical_puzzles.json (Assets/Resources/Data) holds playable puzzles, i.e. whether WAR ROOM shows content or the empty state.
2. Runtime layering: whether the Command Circuit popup (onBack:null, no SetEmpireInputBlocked) fully blocks taps on the Empire terrain beneath it (it has its own _popupBlocker, SoloCircuitPresenter.cs:593), and whether Guild Hall LeaveThen hubs leave an Empire canvas alive underneath (B3).
3. Actual on-screen hit regions/overlaps on the terrain at the two zoom stops; plate text hidden in OVERVIEW; marker hit areas use alpha 0.004 images.
4. Whether Cc10Frontier opens the correct section at runtime (depends on SelectSection timing after async RefreshAsync) and what its internal Guild jump does to Back (Cc10FrontierPresenter.cs:742, EMP:1563-1569).
5. That the kit sprites (ES_Upgrade_Shell_StoneGreen, DeckBuilderKit pieces) exist; the fallback shell (with the dead Btn_ViewRequirements) only appears if they do not.
6. Whether SpellLoadoutSelection.TryApply can reject a legitimate loadout at the current avatar level (status messages only visible at runtime).
7. EditMode tests that pin stale literals ("To Battle" copy, Btn_Back_Rail, hidden row buttons) which a fix would have to update.


### 2.D nav_D: Field Operations, Frontier, World Map / Territory, Guild, other activities (static audit)

Prefixes: HP = HomePagePresenter.cs, FK = FieldOperationsHubKit.cs, FSL = Frontier/FrontierSectionLauncher.cs, FP = Frontier/Cc10FrontierPresenter.cs, FVM = Frontier/Cc10ViewModels.cs,
GL = GuildHallEntryPresenter.cs, GM = GuildHallManagementPresenter.cs, EP = EmpirePresenter.cs.

#### Field Operations hub (HP:1787 OpenActivitiesHub; kit FK:24-33; built HP:1871-1918)
Home pillar tile "FIELD OPERATIONS" (HomeArtBoundLayout.cs:540) calls OpenActivitiesHub (HP:917). Shared Back = CloseTabHub (HP:2015) -> Home. A tile with no route is not drawn (FK:100).

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Tile_CommandCircuit | COMMAND CIRCUIT | SoloCircuitPresenter | Hub | DUPLICATE (Empire marker, same label) | HP:1792, 2028 |
| Tile_MemoryExpedition | MEMORY EXPEDITION | MemoryExpeditionPresenter | Hub | DUPLICATE (Empire marker "MEMORY") | HP:1793, 2120 |
| Tile_EmpireExpedition | EMPIRE EXPEDITION | EmpireExpeditionPresenter | Hub | DUPLICATE (Empire "EXPEDITION" button and marker) | HP:1794, 1826 |
| Tile_GuildExpedition | GUILD EXPEDITION | GuildExpeditionPresenter | Hub | none (same label/destination at GL:310) | HP:1795, 1843 |
| Tile_WarRoom | WAR ROOM | TacticalPuzzlePresenter | Hub | DUPLICATE (Empire marker, same label) | HP:1796, 1854 |
| Tile_Cargo | CARGO | Frontier shell on Cargo via FSL.OpenCargo | Hub | none | HP:1797, 1804, 1816-1821; FSL:32 |
| Tile_VeinRelay | VEIN RELAY | Frontier shell on Minigame via FSL.OpenVeinRelay | Hub | none | HP:1798, 1810; FSL:33 |
| Btn_Back | Back | Home | Home | none | HP:1911, 2015 |

Notes: leaf screens return to the hub through the polled `ReturnToHubIfLeafClosed` (HP:166-178, Update HP:217) - not verifiable statically. Cargo / Vein Relay have exactly one entry point; their subtitles are blank on purpose (HP:1945-1963). HP:1784-1786 comment lists five destinations (stale, code has seven).

#### Frontier (FP): six tabs (FP:31-35 SectionOrder), Back = HandleBack (FP:733-743) -> opener unless the Territory exception applies
Opened from the Empire FRONTIER marker (EP:1359, 1546) or the Home WORLD MAP rail (demo only).

| Element (tab) | Label | Shows | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Tab_Tavern | Tavern | one Tavern upgrade/complete row | Opener | none | FP:33; FVM:137 |
| Tab_Missions | Missions | mission rows + assign rows | Opener | none | FVM:173-228 |
| Tab_WorldMap | World Map | phase ladder, nodes, server markers, base placement, Territory + Map View buttons | Opener | none | FVM:94, 248-317; FP:1097-1115 |
| Tab_NpcSpots | NPC Spots | read-only hotspot list | Opener | none | FVM:322 |
| Tab_IndividualRankings | My Rankings | podium + list | Opener | none | FP:747; FVM:721 |
| Tab_Journal | Journal | read-only settled entries | Opener | none | FVM:640 |

No TAB-SAME-PAGE inside Frontier. The header always reads "Frontier" (FP:585) even on Cargo, Vein Relay, Guild Research, Guild Rankings, Territory or My Research (reachable, unlisted sections; no tab highlighted).

#### World Map and Territory layer

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Btn_TerritoryLayer | Territory | GuildTerritory section | World Map (_territoryFromWorldMap) | none | FP:726-743, 1099-1100 |
| Btn_OpenMap | Open Map View | WorldMapSpatialView (backdrop + phase layers only; markers disabled) | Btn_MapClose closes view; header Back leaves shell | DEAD | FP:1103-1106, 2105-2148 |
| Btn_Back (World Map) | Back | opener | Home / Empire / hub | none | FP:587, 742; HP:932-946 |
| Home rail WORLD MAP | WORLD MAP | Empire then World Map | Home | demo only | HP:867, 875, 932 |

Territory appears only on the World Map tab; no other entry point. Stale comments HP:906/930 cite a non-existent Empire Chip_WorldMap.

#### Guild Landing (GL; MOD_DEMO_DATA branches GL:103, 276, 281, 290, 295)

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Btn_Back | Back | caller (_onBack) | Home or Empire | none | GL:222 |
| Tile_Management | MANAGEMENT | GuildHallManagementPresenter at LastTab | Landing | none | GL:272-273, 574-589 |
| Tile_Research | GUILD RESEARCH | Frontier GuildResearch | Landing | none | GL:274-275, 549-568 |
| Tile_Donations | DONATIONS | info modal of demo rows | modal Close | MISSING (demo only, hidden live) | GL:276-278, 379-423 |
| Tile_GuildStore | GUILD STORE | own store view (no BUY: no endpoint) | Landing (Btn_StoreBack) | none | GL:279-280, 441-466 |
| Tile_EmbassyHelp | EMBASSY HELP | info modal of demo rows | modal Close | MISSING (demo only, hidden live) | GL:281-283 |
| Tile_Rankings | RANKINGS | Frontier GuildRankings (guild scope; Frontier's tab is My scope) | Landing | none | GL:284-285 |
| Btn_OfficeInfo | baked "i" | GUILD INFO modal | modal Close | none (demo only) | GL:295-296 |
| Btn_GuildChat | icon | Social drawer Guild chat | Landing via PushOpener | BACK | GL:298-304; HP:1534 |
| Btn_EntryAction | GUILD EXPEDITION | GuildExpeditionPresenter | Landing | none | GL:309-314, 594-609 |
| Btn_Nav_Home | icon only | _onBack | caller | DUPLICATE (same as Back), BACK | GL:358 |
| Btn_Nav_Quests/Events/Mail/More | icon only | Quests / Events / Mail drawer / Settings | Landing via PushOpener | BACK | GL:361-364; HP:1530-1540 |

BACK (static inference): when the Landing is opened from Empire, LeaveThen (GL:369-376) runs Empire's restore then opens a Home screen; a Quests/Events/Mail/More/Chat detour ends at Home, not Empire.

#### Guild Management (GM)
Four bottom tabs (OFFICES, ANNOUNCEMENTS, MEMBER DETAIL, ROLES; GM:85, 304, 325), not MEMBERS + OFFICES only (D56/D66 spec). Territory row removed: confirmed (no "Territory" in GM or Landing).

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Btn_Tab_OFFICES | OFFICES | every section: Members, Offices, Positions, Research, Announcements | Landing | DUPLICATE (read-only Research list repeats Landing GUILD RESEARCH) | GM:478-494 |
| Btn_Tab_ANNOUNCEMENTS | ANNOUNCEMENTS | announcements section only | Landing | TAB-SAME-PAGE | GM:492 |
| Btn_Tab_MEMBERDETAIL | MEMBER DETAIL | member names only | Landing | TAB-SAME-PAGE, MISSING (no per-member detail) | GM:479-481 |
| Btn_Tab_ROLES | ROLES | positions section only | Landing | TAB-SAME-PAGE | GM:487-489 |
| Seat_n | office seat | selects an office in the side panel | n/a | none | GM:396 |
| Btn_Back | Back | _onBack | Landing | none | GM:283 |

#### Other activities

| Element | Label | Destination | Back target | Flags | file:line |
|---|---|---|---|---|---|
| Command Circuit | COMMAND CIRCUIT | SoloCircuitPresenter | Hub; from Empire onBack null (just closes) | none | HP:2028; EP:1510-1515 |
| Memory Expedition | MEMORY EXPEDITION | MemoryExpeditionPresenter (fails closed via MemoryExpeditionOpenValues) | Hub | none | HP:2120 |
| Empire Expedition | EMPIRE EXPEDITION | EmpireExpeditionPresenter; stage tap shows "Not available yet." when not locked | Hub | none | EmpireExpeditionPresenter.cs:299-300 |
| Empire header button | EXPEDITION | OpenExpedition | Empire | DUPLICATE | EP:286-293, 1340 |
| Guild Expedition | GUILD EXPEDITION | live gateway, gated by AreActionsConfigured | Hub, or Landing | none | GuildExpeditionPresenter.cs:165-169 |
| War Room | WAR ROOM | puzzle records list; Back from list leaves, from puzzle returns to list | Hub | none | TacticalPuzzlePresenter.cs:411-413 |
| Bazaar | BAZAAR (Shop tab) | BazaarPresenter | Shop (opener pop) | none | HP:2086-2094; ShopPresenter.cs:455 |

DEMO vs live: Home rail WORLD MAP and GUILD are demo only (HP:866-877); Empire FRONTIER and GUILD HALL markers are NOT gated (EP:1832-1833), so a live build still reaches Frontier, World Map, Territory and the Guild Landing through Empire. Landing DONATIONS, EMBASSY HELP, Btn_OfficeInfo and header values are demo-only data.

#### Flags (fix, owner)
- DUPLICATE Empire EXPEDITION marker vs header button: keep one, label "EMPIRE EXPEDITION" (EP:286, 1340) - CR
- DUPLICATE Empire MEMORY marker: rename "MEMORY EXPEDITION" (EP:1344) - CR
- DUPLICATE Empire WAR ROOM / COMMAND CIRCUIT markers vs hub: keep one canonical route or document both - CR with WH
- DUPLICATE Landing Btn_Nav_Home equals Back: remove or make explicit Home (GL:358) - WH
- DUPLICATE Management OFFICES shows all sections incl. read-only Research (GM:478-494) - WH
- TAB-SAME-PAGE Management ANNOUNCEMENTS / MEMBER DETAIL / ROLES: cut to MEMBERS + OFFICES per spec (GM:304, 478-494) - WH
- MISSING Management MEMBER DETAIL has no detail: rename MEMBERS or add panel (GM:304) - WH
- MISSING Landing DONATIONS / EMBASSY HELP (demo only): keep hidden in live (GL:276-283) - WH
- DEAD Frontier Btn_OpenMap: remove or restore markers (FP:1103-1106, 2147) - WH
- BACK Landing nav items / Guild Chat opened from Empire: pass the real opener (GL:369-376; HP:1530-1540) - WH with CR
- Other: Frontier header never reflects the section (FP:585); Empire markers bypass the demo gate (EP:1832-1833); stale comments HP:906, 930, 1784-1786, EP:1483.

#### Not verifiable statically
ReturnToHubIfLeafClosed in a real frame sequence; kit sprites under Resources/UI/FieldOperations, GuildLandingV1, GuildOfficesV1; hit-rect overlap on the Landing; whether the *OpenValues are locked in the shipping build; server behaviour for guild identity, store, territory contribution; whether CleanupStaleMetagameCanvases destroys the Empire canvas during a Landing detour; which build configs define MOD_DEMO_DATA; whether all 6 puzzles in tactical_puzzles.json pass validation.



## 3. Changes since V2 (V2 = ef327d31, 2026-10-12 morning)

| Change | Commit |
|---|---|
| Opener stack in the Home host (PushOpener / PopOpener), Menu hub removed, V2 flag fixes | 27c67a02 (MS-35/37) |
| Frontier hub reduced to six tabs | 72b459e0 (WH-18) |
| V2 fixes in Guild / Frontier / Activities | 6854f39c (WH-17) |
| V2 fixes in CR screens | e6936b63 (CR-28) |
| Avatar: OPEN EMPIRE removed, SPELL LOADOUT only | 6c481cc6 (CR-29); deck summary 015753b0 (CR-31); UX44 layout 1f635714 (CR-34) |
| Cargo and Vein Relay tiles in the Activities hub (through FrontierSectionLauncher) | 75c7c640 (MS-38) |
| Revert of D56 items cancelled by D61 (QUESTS label, PM tab, "+" hit area) | 81b50c98 (MS-39) |
| Quests screen: title QUESTS, approved sections, no duplicate login CLAIM | f927d1c1 (MS-40) |
| Activities renamed FIELD OPERATIONS, kit-skinned destinations; KIT_FIELD_OPERATIONS_V1 bound to the hub | 5867b551 (WH-22), 118b0e9e (WH-23) |
| Guild secondary screens on the Guild kits | 3e3483f3 (WH-21) |
| Deck Builder: bigger Cards grid, EVOLVE panel, Deck tab, embedded Formation preview board (no battle launch) | ee28d18d (MS-41); UX60 restyle 7ce0dfb3 (MS-44) |
| Shop pack ODDS section before purchase | 1c7b9041 (MS-43) |
| Territory moved to the World Map (Btn_TerritoryLayer), Guild Store and Rankings follow UX59 | 8487ca72 (WH-24, D66) |
| Campaign: Level 2 as a full-screen view with its own Back, spots and docked sheet; maps CH1_01..CH1_06 | 73aff0da (CR-43); 914931eb, 981c815a, 405c8db6, 138168ab, 68103602, e42b4fae |
| Battle Result kit (Replay / Next Stage / Campaign Map) | 678bc084 (CR-27) |
| Battle Formation: cards inside tiles, START BATTLE tint-only hover, reinforcement rule text | d86c908a (CR-44) |
| Empire: UPGRADE on every building, state badges, activity markers, zoom, wallet icons | 0a644f9b, 41313143, 89a7ed63 (CR-22/23/45) |
| Pack Open kit | 82b3b607 (MS-34) |

## 4. FLAGS (owner room, recommended fix)

Rooms: MS = Home / Social / Deck / Shop / Quests; WH = Guild / Frontier / Activities; CR = Campaign / Battle / Empire / Avatar.

### DUPLICATE (14)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-01 | Gold pill, Gems pill and rail SHOP all open Shop Packs (HP:852,853,878) | one currency door, or a gold-specific landing | MS |
| N-02 | Stamina pill and "+" both open Stamina Refills (HP:854,856) | drop one hit region (D61 keeps the "+", so drop the pill's) | MS |
| N-03 | Top banner vs Events badge, banner permanently hidden non-demo (HP:240,116) | remove it or wire a real event source | MS |
| N-04 | Chat lines area vs GLOBAL tab (HP:1753) | one chat target with channel pre-select | MS |
| N-05 | Quest row 0 "Claim today's login" duplicates the login claim (DailyLoginQuestsService.cs:136-146) | replace slot 0 with a play/win quest | MS |
| N-06 | Permit: silent local weekly grant plus CLAIM WEEKLY; names VIEW PERMIT / EXPEDITION PERMIT / PERMIT WEEK KEY | one claim, one name | MS |
| N-07 | PLAY vs legacy LAUNCH BATTLE (same path) | falls away with N-17 | CR |
| N-08 | Plain-view X (Btn_BigStageClose) and shared Back both go to Level 1 | drop the X in plain view | CR |
| N-09 | Empire Expedition from the header EXPEDITION button AND the EXPEDITION marker (EP:293, 1360); hub calls it EMPIRE EXPEDITION | keep the marker, one label | CR with WH |
| N-10 | Memory marker "MEMORY" vs hub/screen "MEMORY EXPEDITION" (EP:1344) | rename the marker | CR |
| N-11 | War Room and Command Circuit reachable from Empire markers and the Field Operations hub; Back differs (EP:1342-1343, HP:1792-1796) | keep both, document, hub Back returns to the hub | WH |
| N-12 | Collect verb inconsistent: COLLECT UPGRADE / CLAIM / COLLECT (EP:557, EBD:733, EP:2105) | one word, COLLECT | CR |
| N-13 | Guild Landing Btn_Nav_Home equals Back (GL:358) | remove or make explicit Home | WH |
| N-14 | Management OFFICES shows every section incl. a read-only Research list (GM:478-494) | OFFICES shows Offices only | WH |

### DEAD (23)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-15 | Fresh profile can never reach Campaign: a tutorial win records nothing, STORY keeps replaying the tutorial (HP:103-111, 1044) | persist onboarding-complete on tutorial victory/skip | MS + CR |
| N-16 | `_storyCompletionConsumed` never reset: Settings REPLAY TUTORIAL / 2nd Story run ends with no battle (GB:1129,1148) | reset when the tutorial starts | CR |
| N-17 | Legacy StageScrollView nodes, StageDetailModal (LAUNCH BATTLE, Btn_Close) unreachable | remove after the post-freeze test rewrite (D56) | CR |
| N-18 | `Btn_SheetClose` hidden but wired in map view | do not create it when mapView | CR |
| N-19 | Stamina / locked / invalid / Gate messages written to statusText, hidden under the opaque Level 2 map (CMP:2861-2869) | show them in the sheet or as a toast above the map | CR |
| N-20 | Reinforcement "+" orb tap is a hint only | make it act or drop the "+" | CR |
| N-21 | OpenCampaignWithReturnTo, BeginCampaignOnboarding: no production caller | delete or wire | MS |
| N-22 | PM chat tab disabled (D61: stays visible) | label "Soon" | MS |
| N-23 | Language chips store a code nothing reads | hide until localisation | MS |
| N-24 | Log Out ends on Home, message destroyed before it shows (SP:576, HP:2183) | route to sign-in and show it there | MS |
| N-25 | Non-demo login claim unavailable: quest row 0 never completes, Quests auto-opens each launch, badge stuck | ship a server claim or stop auto-opening | MS |
| N-26 | Battle Pass premium wells and UNLOCK PREMIUM always refuse (BattlePassOpenValues.cs:137,164) | label "Coming soon" or hide | MS |
| N-27 | VIP screen has no entry point (HP:2131) | add an entry or delete | MS |
| N-28 | Guild and World Map rail items absent non-demo; Guild Hall only through Empire | decide the release rail | WH + MS |
| N-29 | Stale BACK-8 branch for battle-from-Deck-Builder (HP:452, DB:85) | delete (no launcher exists) | MS |
| N-30 | Academy upgrade unreachable: marker opens Research (EMP:1933-1934) | add an Academy detail route or HasUpgradeLadder false | CR |
| N-31 | Castle / Barracks / Gate rows and UPGRADE buttons permanently hidden (EMP:617-624, 712-716, 2190-2218) | delete, migrate tests (post-freeze) | CR |
| N-32 | "EARN MATERIALS" sub-label in the popup only prints text (EBD:802-847) | wire to Expedition or rename | CR |
| N-33 | CreateVariantChip and RemainingStructuresStrip lookup are dead code (EMP:634, 1665) | delete | CR |
| N-34 | Avatar ignores onOpenEmpire (D60) but Home/Empire keep the returnToAvatarOnBack chain | remove the chain | CR |
| N-35 | Fallback-shell Btn_ViewRequirements unreachable (EBD:501-502) | remove | CR |
| N-36 | DB.Initialize onOpenFormation parameter accepted and ignored (DB:80,85) | drop it | MS |
| N-37 | Frontier Btn_OpenMap "Open Map View": markers disabled, view shows only backdrop (FP:1103-1106, 2147) | remove or restore markers | WH |

### TAB-SAME-PAGE (4)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-38 | Home chat tabs GLOBAL / GUILD plus the lines area all open the drawer Chat | one target, channel pre-select | MS |
| N-39 | Management ANNOUNCEMENTS tab shows one section of the OFFICES page (GM:492) | cut Management to MEMBERS + OFFICES (D66) | WH |
| N-40 | Management MEMBER DETAIL tab shows member names only (GM:479-481) | same | WH |
| N-41 | Management ROLES tab shows positions only (GM:487-489) | same | WH |

### MISSING (7)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-42 | Events badge non-demo opens a screen holding only a Battle Pass card | rename BATTLE PASS or hide | MS |
| N-43 | No chapter select: the map shows the highest allowed chapter, earlier chapters cannot be replayed (CMP:2136-2151) | add a selector on Level 1 | CR |
| N-44 | Result "Replay" on a campaign win starts a free random-enemy match | relabel or re-arm the same stage | CR |
| N-45 | Battle "Reset" re-rolls both decks inside a Campaign stage (GB:11316,1546) | hide Reset in Campaign or reset the formation only | CR |
| N-46 | Deck Builder copy says "To Battle" but no such button exists (DB:62-68, 1115, 1118) | reword | MS |
| N-47 | Management MEMBER DETAIL has no per-member detail | rename MEMBERS or add a panel | WH |
| N-48 | Landing DONATIONS / EMBASSY HELP tiles only open demo info modals (hidden live) | keep hidden live | WH |

### BACK (6)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-49 | Gate-blocked launch -> Empire -> Back lands on Level 1, not the Level 2 sheet | set ReturnStageId before the Gate branch | CR |
| N-50 | Next Stage never updates ReturnStageId: Campaign Map afterwards reopens the old stage's sheet | set it in the Next Stage handler | CR |
| N-51 | Deck Builder Back forced to Campaign whenever campaignOnboardingActive (HP:2490); Deck Builder -> CARDS -> Collection -> Back goes Home (HP:2503-2508) | carry the return through the tab hop or push an opener | MS |
| N-52 | Empire opened from a Gate-blocked launch -> AVATAR -> Back -> Empire, whose Back goes Home (HP:1256, 1275) | use the opener stack | CR |
| N-53 | Guild Landing opened from Empire: nav items and Guild Chat detour ends at Home, not Empire (GL:369-376) | pass the real opener | WH + CR |
| N-54 | Guild Landing Btn_Nav_Home from Empire returns to Empire, not Home (GL:358) | same fix | WH |

### OTHER (6, not nav flags)
| ID | Item | Fix | Owner |
|---|---|---|---|
| N-55 | Home quest badge counts slots 1..2, the screen counts 0..2 (HP:135) | count all 3 | MS |
| N-56 | Shop tile BUY buys with one tap, so ODDS cannot be read first on that path (ShopPresenter.cs:1052) | BUY only selects, or require the ODDS panel | MS |
| N-57 | Frontier header always "Frontier", no tab highlight on Cargo / Vein Relay / Guild sections (FP:585) | set the title from the section | WH |
| N-58 | Empire FRONTIER and GUILD HALL markers bypass the demo gate (EP:1832-1833) | gate like the Home rail or lift the rail gate | CR + WH |
| N-59 | Stale code and comments: HP:184, 906, 930, 1540, 1784-1786, 1921, 2097; EP:1483 | delete | MS / WH |
| N-60 | Next Stage failure falls back to the map with no reason (locked / gate / no deck / no stamina look identical) | show the reason | CR |

### Top 10 (player impact)
N-15 (fresh profile cannot reach Campaign), N-16 (tutorial replay dead-ends), N-19 (blocked-launch messages invisible), N-49 / N-50 (Back lands on the wrong stage), N-44 (Replay is not a replay), N-45 (Reset re-rolls the stage enemy), N-25 (login claim unavailable non-demo), N-39..N-41 (Management has four tabs, spec says two), N-30 (Academy upgrade unreachable), N-58 (live build reaches Guild / Frontier through Empire).

## 5. Flow map (Home is the root; Back returns one level)

```
HOME
|-- identity plate ................. AVATAR (deck summary, SPELL LOADOUT) -- Back -> HOME
|                                      |-- SPELL LOADOUT picker -- Back -> AVATAR
|-- pills: Gold/Gems ............... SHOP Packs   Stamina/+ ....... SHOP Stamina Refills   (Back -> HOME)
|-- rail QUESTS .................... QUESTS (login track, 3 daily, Permit) -- Permit -> Permit screen -- Back -> opener
|-- rail Menu ...................... SETTINGS (language, Reduced Motion, Log Out, Replay Tutorial) -- Back -> HOME
|-- rail SHOP / tile ............... SHOP (Packs + ODDS -> PACK OPEN -> CONTINUE / OPEN COLLECTION; Bazaar tab) -- Back -> HOME
|-- Events badge ................... EVENTS (Battle Pass card) -> BATTLE PASS -- Back -> opener
|-- chat tabs / lines .............. SOCIAL DRAWER (Chat / Mail / Friends) -- Back -> HOME
|-- tile STORY ..................... tutorial Story (Skip) -> tutorial battle -> ... or CAMPAIGN
|       CAMPAIGN L1 (chapter map) -> big stage -> LEVEL 2 full-screen map (Back -> L1) -> spot -> STAGE SHEET -> PLAY
|            |-- no deck -> DECK BUILDER (Back -> CAMPAIGN)        |-- Gate -> EMPIRE (Back -> CAMPAIGN L1)
|            \-- PLAY -> BATTLE: Formation (START BATTLE) -> Combat (reinforcement windows Clash 4 / 8) -> RESULT
|                      RESULT: Replay (free match) / Next Stage / Campaign Map -> CAMPAIGN L2 of ReturnStageId; LEAVE (forfeit) -> same
|-- tile CARDS ..................... COLLECTION (Cards grid, EVOLVE, Burn) -- DECK / FORMATION tabs -> DECK BUILDER
|            DECK BUILDER: Cards (-> COLLECTION) / Formation (preview board, no battle) / Deck (CONFIRM / SAVE) -- Back -> opener or HOME
|-- tile EMPIRE .................... EMPIRE terrain (zoom -/+, header, 10 building markers -> detail popup UPGRADE / COLLECT)
|            |-- Academy marker -> FRONTIER on Research     |-- FRONTIER marker -> FRONTIER shell
|            |-- GUILD HALL marker -> GUILD LANDING          |-- EXPEDITION / MEMORY / WAR ROOM / COMMAND CIRCUIT markers
|            \-- AVATAR button -> AVATAR (Back -> EMPIRE)                           (Back -> EMPIRE)
|-- tile FIELD OPERATIONS .......... HUB (7 tiles, Back -> HOME)
|            COMMAND CIRCUIT | MEMORY EXPEDITION | EMPIRE EXPEDITION | GUILD EXPEDITION | WAR ROOM    (Back -> HUB)
|            CARGO / VEIN RELAY -> FRONTIER shell on Cargo / Minigame (Back -> HUB)
\-- (demo only) rail WORLD MAP -> EMPIRE -> FRONTIER World Map; rail GUILD -> GUILD LANDING

FRONTIER shell: Tavern | Missions | World Map (-> Territory layer, Back -> World Map; Open Map View) | NPC Spots | My Rankings | Journal   (Back -> opener)
GUILD LANDING: Management (Members + Offices, 4 tabs today) | Guild Research (-> FRONTIER) | Store | Rankings (-> FRONTIER) | Donations / Embassy Help (demo) | Guild Expedition | nav bar   (Back -> caller)
```

## 6. OWNER WALKTHROUGH SCRIPT (DEMO build, 25 steps)

Rule for the whole walk: after every step, press Back (or the screen's exit) and write down where you land. A tap that does nothing, a tile that shows a blank or an error, or a Back that lands somewhere surprising is a finding.

1. Launch, reach Home. Expect: four pillar tiles (STORY, CARDS, EMPIRE, FIELD OPERATIONS), rail QUESTS / SHOP / Menu (demo also WORLD MAP, GUILD), pills, chat tabs.
2. Tap the identity plate. Expect AVATAR deck summary with deck strip and spell row; the only button is SPELL LOADOUT (no OPEN EMPIRE). Open SPELL LOADOUT, Back -> Avatar, Back -> Home.
3. Tap the Gold pill, Back. Tap Gems, Back. Tap Stamina (expect Stamina Refills), Back. Tap "+" (expect Stamina Refills), Back. Every Back lands on Home.
4. Rail QUESTS. Expect title QUESTS with the login track, three daily quests and Permit. Tap CLAIM once (one claim path only). Open Permit, Back -> Quests, Back -> Home.
5. Rail Menu. Expect SETTINGS directly (no hub). Change language, toggle Reduced Motion, Back -> Home.
6. Settings -> Replay Tutorial. Expect the tutorial Story to start and a battle after it. Leave it (Skip), confirm where you land.
7. Settings -> Log Out. Note where you land and whether a message shows.
8. Rail SHOP. Expect Packs with an ODDS section before any purchase. Open ODDS, buy one pack, watch PACK OPEN, press CONTINUE, then OPEN COLLECTION, Back -> Shop, Back -> Home.
9. Shop Bazaar tab, Back -> Shop.
10. Events badge. Expect EVENTS; open Battle Pass from it, Back -> Events, Back -> Home.
11. Chat tabs GLOBAL, GUILD, FRIENDS, PM (PM visible but disabled), then a chat line. Each opens the Social drawer on the right channel; Back -> Home.
12. Tile CARDS. Expect Collection: Cards grid, EVOLVE panel, Burn. Tap DECK tab -> Deck Builder, tap Cards tab -> Collection, Back -> Home.
13. Deck Builder: Cards / Formation / Deck tabs. On Formation confirm the preview board exists and there is NO battle launch. On Deck tap RECOMMENDED DECK then CONFIRM / SAVE DECK, Back -> expected opener.
14. Tile EMPIRE. Tap each of the 10 building markers (9 open a detail popup, Academy opens Research). In a popup: UPGRADE, Requirements, COLLECT when ready, Back -> Empire.
15. Empire zoom -/+ (DETAIL / OVERVIEW), check markers still tap in both stops. Tap AVATAR (Back -> Empire).
16. Empire activity markers: FRONTIER, GUILD HALL, EXPEDITION, MEMORY, WAR ROOM, COMMAND CIRCUIT. Each opens a real screen; Back -> Empire. Note the duplicate labels against Field Operations.
17. Tile FIELD OPERATIONS. Expect 7 tiles: Command Circuit, Memory Expedition, Empire Expedition, Guild Expedition, War Room, Cargo, Vein Relay. Open each; Back must land on the hub, and hub Back -> Home. Cargo and Vein Relay must show the Frontier shell on the right section.
18. Frontier shell: tap all six tabs (Tavern, Missions, World Map, NPC Spots, My Rankings, Journal); each shows a different page. On World Map tap Territory (Btn_TerritoryLayer), Back -> World Map, Back -> opener. Tap Open Map View and Close.
19. Guild Landing (Empire GUILD HALL marker, or demo rail GUILD): tap Management (check tabs), Guild Research, Guild Store, Rankings, Donations and Embassy Help (demo), Guild Expedition, the chat icon and the nav bar. Back at each level. Repeat the nav bar when the Landing was opened from Empire and note where you land.
20. Tile STORY on a fresh profile. Expect the tutorial Story; press Skip once and confirm exactly one sequence ends (note whether Campaign is reachable afterwards).
21. Campaign Level 1: tap a big stage. Expect the Level 2 full-screen map with the header strip, numbered spots and its own Back at top left. Tap a spot, expect the docked stage sheet with PLAY; collapse and expand the sheet with its tab.
22. From the stage sheet, PLAY with stamina 0 / a locked stage / no deck, and note where the message shows (it may be hidden under the map). With no deck expect the Deck Builder and Back -> Campaign.
23. PLAY a normal stage -> Battle Formation: START BATTLE (hover shows a tint, no strikethrough), cards sit inside their tiles, spell orbs low-left, reinforcement "+" at Clash 4 and Clash 8. LEAVE once and confirm where you land.
24. Win a stage. Result: tap Replay (note it is a free match), play again, tap Next Stage, then Campaign Map and confirm which stage sheet reopens; press Back from Level 2 -> Level 1 -> Home.
25. Sweep: from Home visit every tile and every tab once more and press Back from every screen; confirm each lands one level up (or on the opener), no tap is dead, no tile opens a blank page, and no screen has two buttons with different labels for the same destination.

## 7. Not verified (static analysis only)

- Which scripting defines the real build uses; every "non-demo" flag assumes `MOD_DEMO_DATA` is unset.
- Runtime ordering and layering: `ReturnToHubIfLeafClosed` (Update-driven), deferred Destroy on same-frame presenter swaps, z-order and hit-testing of the Level 2 map under the header and shared Back, whether status text is occluded, input blocking under popups, terrain hit regions at both Empire zoom stops.
- Whether the Empire canvas is destroyed by `CleanupStaleMetagameCanvases` when screens open from a Guild Hall that was opened from Empire (N-53 depends on it).
- The tutorial dead-ends (N-15, N-16): confirmed from code paths and greps, not run; a migration, dev seed or StartupSoftLanding flow could set stage claims elsewhere.
- Hardware / Esc Back handling and any platform layer outside Assets/Scripts; Story overlay pre/post-stage sequences beyond Skip.
- Kit sprite presence and slicing (Resources/UI/FieldOperations, GuildLandingV1, GuildOfficesV1, DeckBuilderKit, EmpireStatesKit); `*OpenValues` locks in the shipping build; server behaviour for guild identity, store and territory contribution.
- Whether `tactical_puzzles.json` has playable puzzles (6 PuzzleIds exist; validation not checked); whether the Shop auto-selects a pack on open (decides N-56).
- EditMode tests that pin stale literals ("To Battle" copy, hidden row buttons) which a fix would have to update.
