# Room roster (CC13, 2026-10-15): who can work in parallel

Source: docs/CC8_ROOM_ROLES_AND_SHOWCASE_PLAN_2026-09-14.md (roles), each seat's handover/*_HANDOVER_2026-10-15.md, git worktree list (4 worktrees only: main checkout (stale), 5037 (MS), f206 (UX), fr-integration (everyone else)).

Constraint: every room that edits C# shares ONE tree (fr-integration): two code rooms at a time (CR, WH); more code rooms = more broken compiles. Rooms that do not edit the Unity tree scale freely.

| Room | Role (CC8 + handover) | State 2026-10-15 | Parallel with code rooms? | Next work |
|---|---|---|---|---|
| CR | Battle + Empire code; now also Cards/Deck/Result/Landing/World Map binds | active | IS a code room | CR-171, CR-168.2/.3, CR-170 |
| WH | metagame client binds (new Codex room) | active | IS a code room | WH-73b, WH-74, WH-75, WH-76 |
| MS | metagame presenters owner (Home, Settings, Shop, Quests, Cards, Campaign, Story) | BLOCKED: sandbox cannot write integration or the main .git; its own handover shows Settings (MS-109) and Friends (MS-110) unfinished | would be a 3rd code room | OUT until restarted with repo write access; Settings profile card and Friends are its open items (D426) |
| GUI | cuts kits from UX boards, overlay proofs (asset folders only) | active | yes (assets only) | GUI-119 + addendum |
| UX | art boards, TO_REVIEW only | idle | yes | none queued (Empire ground v3 not seamless) |
| AN | Higgsfield generation | on hold (D433) | yes | resume after the phone pilot |
| AE | animation exports and Story presentation seams (art exports in TO_REVIEW) | idle: AE-27/30/32/35 measured sheet exports pending; AE-33 video not done | yes (TO_REVIEW only) | AE-37 |
| ST | story, tutorial and UI copy | idle: 5 copy docs now on integration, RESEARCH_COPY_CC12 untracked | yes (docs only) | ST-26 |
| BE | Cloud Code, server contracts | idle: Account / SocialSafety fail-closed, D3 server day key still design-only | yes (CloudCode is its own project) | BE-13 |
| FR | builds | idle (last build FR-71, stale) | needs Unity closed: NOT parallel with captures | FR-74 audit read-only; build after the UI binds |
| CU | cleanup, indexes | active | read-only parts yes | none now |
| BS / AD | design and art vetting | active | yes | on request |
| MT | marketing (no code) | idle: MT-01 tester recruitment done | yes | wait for approved footage and links |
| VE / LK | native capture evidence / release gate | dormant: need a build and AN-style evidence | after the beta build | none until a signed AAB path exists |
| VS | VIP / Friends | no concrete task | - | none |
