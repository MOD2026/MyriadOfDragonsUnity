# Home blueprint — owner decisions (2026-10-06)

Source: owner (Zihan) answers in the CC12 coordination chat, 2026-10-06. Recorded by CC12 so they survive context loss.
Status of this file: owner-approved direction; implementation tasks follow. Landscape 1920x1080. Visual acceptance is by the owner's eye on a real build.
Approved visual reference for Home: `C:\Users\zihan\.codex\UIUX_ART_LIBRARY_CLEAN_2026-10-04\APPROVED_ART\HOME\Home_ChatBox_ApprovedReference.png`
(SHA-256 `1E8174118F8F66899DB83CD7FF732415233868DF7DCE99CECD31EB3D4B92B75E`, = `02_home.png`, APPROVED_PRODUCTION 2026-09-02; repo copy
`Assets/Resources/UI/RevampV2Approved/Home/home_v2.png`). The chat-bar variant reference is
`ARCHIVE\ORIGINAL_VISUALIZATIONS\03_OTHER_REFERENCE_PACKAGES\home_02_chat_box_mockup.png`.
Defect being fixed: `HomePagePresenter.cs:527` binds `UI/Beta113/Home_Shell_Reworked_NoDragons_1920x1080` (commit `e9ae406f`), an unapproved backdrop.

## Decisions
1. **Story = Battle** (both opened the Campaign). The Battle tile is replaced by **ACTIVITIES**: a hub listing Command Circuit, Memory Expedition, Empire Expedition, Guild Expedition, War Room (Cargo Mission only once its route exists). The word "minigame" is not used (the authority doc defines Minigame as a zero-reward optional side activity). Existing Expedition/Mission/Circuit/War Room names are NOT renamed.
2. **Home tiles (left to right):** STORY (Campaign), CARDS (Collection, Deck Builder inside), EMPIRE (replaces the Shop tile), ACTIVITIES.
3. **Left rail:** QUESTS (Daily Login, 3 daily quests, Battle Pass, Permit), WORLD MAP (replaces the Inbox chest slot; owner reason: players go in and out to relocate their base, and to venture with NPC hotspots), GUILD (renamed from "Alliance"; opens Guild Hall), SHOP (the freed Profile slot). Menu button: Friends, Settings, Mail (Mail also stays as a tab inside the chat drawer).
4. **Avatar (top-left dragon) opens Profile**; the rail Profile item is removed.
5. **Currency strip:** Gold, Gems, Stamina, **Materials** (4th pill; Event Medals leave Home). "+" keeps opening the same Shop.
6. **Top banner:** shows only an active Event or Season name with a SERVER countdown; hidden when none is active. No purchase offers and no time-limited commerce while the 2026-10-02 commerce lock stands (it needs a server-authoritative catalogue, receipts, server expiry first).
7. **Chat bar (lower-left, clipped to its own region, must not block the rail):** four tabs GLOBAL, GUILD, FRIENDS (friends list entry, not a new chat channel), PM (visible but disabled/unavailable; no composer while DM is unavailable). 3-5 visible message lines.
8. **Startup:** hide the Facebook and Google "coming soon" buttons; one Continue plays as a guest. No new copy until ST approves it.
9. **Daily Login:** keep the one-tap Claim inside the popup that already auto-opens on Home for a returning player. No silent auto-credit while the claim validates on the device clock (server is the only time authority).
10. **Opening cinematic Skip:** one Skip tap from any clip goes straight to Formation through the existing exactly-once handoff (`StoryGameplayHandoffAdapter`).
11. **Housekeeping approved:** create one lightweight tag on commit `d793702a`; commit the primary checkout's edited `docs/DOCUMENT_AUTHORITY_AND_STATUS_2026-09-16.md` and `docs/CC8_ROOM_ROLES_AND_SHOWCASE_PLAN_2026-09-14.md` to canonical; owner approved redeploying the PermitWeekKey module to `nonprod-validation` (owner performs the deploy).

## World Map caveat (facts at 2026-10-06)
Base placement/relocation is APPROVED-BETA but DEFERRED (not enabled; no shared-occupancy authority). Attacking other players is NOT approved ("other-player base visibility is not approved"). NPC hotspots inherit the bound mission row (no independent reward faucet). The Frontier/CC10Frontier Cloud Code modules have no deployment evidence and are gated off in the client (`ModuleDeployed=false`), so the World Map screen shows its deliberate unavailable/discovery-only states until those authorities exist.

## Still open
- Owner Dashboard check: is `CC10Frontier` deployed to `nonprod-validation`? (Cloud Code, Modules.)
- Owner capture of the `ea010be2` beta build and its `Player.log` (shows whether the red "Module could not be found" overlay remains).
- Final art for: EMPIRE and ACTIVITIES tiles, SHOP/WORLD MAP/GUILD rail labels, empty banner shell, four-tab chat bar shell, Social drawer header (UI/UX, following the art library protocol; nothing integrates until the owner approves each item).
- Contract alignment (parked): 8 client calls with no server endpoint; see `handover/CC12_CONTRACT_ALIGNMENT_MAP_2026-10-06.md` when written.
