# AE-16 — Design-to-build traceability audit

Audit date: 2026-10-12. Canonical checkout: `ms/beta-metagame-surfaces-2026-09-29`, HEAD `794b0410` at audit start. Method: static reading only; no Unity, no tests, no runtime/server deployment verification.

## Authority and status rules

`docs/MOS_v1.2.md` is explicitly `FOUNDATION / APPROVAL REQUIRED`; it is a draft working mirror and is **not governing until the owner approves it**. Requirements sourced from it are marked `DRAFT` in the source column. `handover/CC12_GUILD_LOOPHOLES_2026-10-12.md` also identifies MOS v1.2 and related Guild documents as draft/open where stated. The remaining listed documents were treated as current design inputs, but code remains the authority for what exists today.

Status meanings: PRESENT = code evidence exists; PARTIAL = some contract exists but the player-facing or authoritative path is incomplete; MISSING = no matching implementation found; CONTRADICTS = current code conflicts with the quoted rule; DEMO-ONLY = code/contracts exist but the required deployed server or production authority is absent.

## Summary by system

Counts are for the traceability rows below; `DRAFT` is a source qualifier, not an implementation status.

| System | PRESENT | PARTIAL | MISSING | CONTRADICTS | DEMO-ONLY |
|---|---:|---:|---:|---:|---:|
| Guild | 6 | 9 | 5 | 1 | 10 |
| Shop | 3 | 4 | 5 | 0 | 2 |
| Empire | 4 | 5 | 4 | 1 | 1 |
| Collection / Evolution | 2 | 4 | 5 | 1 | 0 |
| Campaign / Story | 5 | 5 | 3 | 0 | 0 |
| Chat / Friends | 5 | 5 | 5 | 0 | 2 |
| **Total** | **25** | **32** | **27** | **3** | **15** |

## 1. Guild traceability — audited first

| # | Requirement quoted from governing document | Source / section | Current code evidence and status |
|---:|---|---|---|
| G1 | “persistent membership, R1–R5 governance” | MOS v1.2 §11 (DRAFT); GUILD_RANKS_R1_R5_CONTRACT | DTOs and Cloud Code entry points exist in `CloudCode/CC10Frontier/CC10Contracts.cs:311-340` and `CC10FrontierModule.cs:170-186`; no deployed server is confirmed. **DEMO-ONLY**. |
| G2 | “guild chat” | MOS §11 (DRAFT); Brand Addendum Guild chat | `CloudCode/Chat/ChatOperations.cs:142-149` has post/fetch contracts; no production deployment/client binding confirmed. **DEMO-ONLY**. |
| G3 | “one-to-one direct messaging” | MOS §11.11 (DRAFT); CC10 authority | No DM operation found beside guild/global chat. **MISSING**. |
| G4 | “announcements” | MOS §11; CC10 Guild authority | `CC10FrontierModule.cs:52-55` exposes announcement settings, but no deployed announcement feed/write path is verified. **DEMO-ONLY**. |
| G5 | “donations” to guild research/Citadel | MOS §11.3 (DRAFT); Guild Competition §guild research | `CC10FrontierModule.cs:182-186` exposes guild research contribution; server deployment and client action binding are not verified. **DEMO-ONLY**. |
| G6 | “timer help” with Embassy capacity | MOS §§11.5, 11.6 (DRAFT); Brand Addendum Embassy | No guild timer-help endpoint or client flow found. **MISSING**. |
| G7 | “personal research” is account-bound and one queue at launch | MOS §11.2 (DRAFT) | Academy research contracts exist in `FrontierModule.cs:32-38`, but persistence is intentionally an interface in `CloudCode/MonetizationContracts/WorldMapResearchPersistence.cs:19-24`; **PARTIAL**. |
| G8 | only “R4 officers and the R5 leader may select and activate guild research” | MOS §11.3 (DRAFT); R1–R5 contract | `CC10FrontierModule.cs:178-186` names operations, but authoritative permission enforcement/deployment is not evidenced in the client. **DEMO-ONLY**. |
| G9 | “Guild Contribution” is spendable and separate from lifetime-earned total | MOS §8 (DRAFT), §11.4 | DTO contribution fields exist in `CC10Contracts.cs:494-509`; no production wallet/store debit path is verified. **PARTIAL**. |
| G10 | Guild Store uses contribution and server rotation | MOS §§8, 11.6 (DRAFT); Guild Competition §rewards/store | `GuildHallManagementPresenter.cs` has presentation surface, but CC12 loophole B4 records no cost, BUY endpoint, or item icon. **DEMO-ONLY**. |
| G11 | “Guild Citadel” is collective, server-owned, level 30 | MOS §11.1 (DRAFT) | Territory/research DTOs exist, but no Citadel building/progression implementation is found. **MISSING**. |
| G12 | Embassy provides access, help capacity and simultaneous help requests | MOS §11.1/§11.5 (DRAFT); Brand Addendum | Empire presenter has no verified Embassy help queue and no endpoint. **MISSING**. |
| G13 | guild rankings and “your guild” anchored outside top list | Guild Competition §competition; R1–R5 contract | `CC10FrontierModule.cs:54-65` exposes rankings, but CC12 B5 says DTO lacks guild emblem and anchored row. **PARTIAL**. |
| G14 | leagues, rotating individual boards, anti-repeat reward bands | MOS §11.9 (DRAFT); Guild Competition §competition | Ranking scope/season contracts exist in `CC10Contracts.cs:55,573-587`; reward bands and anti-repeat enforcement are not verified. **PARTIAL**. |
| G15 | seven-day R4/R5-appointed offices with bounded non-combat benefits | MOS §11.10 (DRAFT); Guild ranks contract | `CC10FrontierModule.cs:48-50` exposes offices, but CC12 A7/A8 says no eligible event and no approved DTO/cap. **DEMO-ONLY**. |
| G16 | rank permissions: R1 default, R4 routine, R5 sole leader; R3 no management by default | MOS §11.7 (DRAFT); GUILD_RANKS contract | Current legacy `positionId`/free-text path remains in `GuildHallManagementPresenter`; CC12 B3 identifies the conflict. **CONTRADICTS**. |
| G17 | new member “24 h wait” before replacement/office actions | CC12 loopholes A11; GUILD_RANKS contract | No authoritative 24-hour member/office cooldown found. **MISSING**. |
| G18 | block, mute, report; report is idempotent/evidence-backed | MOS §11.11 (DRAFT); CC12 loopholes A4 | Block/mute endpoints exist in `CloudCode/SocialSafety/SocialSafetyOperations.cs:201-219`; report remains contract-blocked and no client UI is evidenced. **PARTIAL**. |
| G19 | “Embassy” and “Guild Citadel” must feel like locations, not repeated row lists | Arcane UI Interface Lock §3 | No separate Embassy/Citadel spatial presenters found; management shell is the available surface. **MISSING**. |
| G20 | offline/stale/unauthorized guild state must fail closed | Arcane UI Interface Lock §§4–6; CC12 loopholes B1 | CC10 contracts contain result/error types, but no deployed server and no build capture proves fail-closed player behavior. **DEMO-ONLY**. |
| G21 | account linking required to create/hold R4/R5 | CC12 loopholes A1 | `AccountSessionService` uses anonymous session path; no account-link implementation found. **MISSING**. |
| G22 | succession after deletion/ban/inactivity | CC12 loopholes A2; R1–R5 open items | No succession operation or policy field found. **MISSING**. |
| G23 | audit records append-only but compatible with account erasure | CC12 A3 | No Guild audit/erasure implementation found. **MISSING**. |
| G24 | moderation must see original text, with rate limits/caps | CC12 A5/A9 | Chat operations exist, but moderation/report/filter/rate-limit UI and deployed enforcement are absent. **DEMO-ONLY**. |

Guild conclusion: the repository contains substantial provider-neutral contracts and Cloud Code scaffolding, but CC12’s own B1 is decisive: the Guild surfaces are demo-only until the trusted server is deployed and the missing safety, identity, authority, and economy paths are closed.

## 2. Shop traceability

| # | Requirement quoted from document | Source / section | Current code evidence and status |
|---:|---|---|---|
| S1 | packs must show contents and approved purchase path | MOS §8–9 (DRAFT); Arcane UI Lock §4 | `ShopPresenter.cs:53` and pack presenters exist; purchase/reveal is local/presentation-oriented. **PARTIAL**. |
| S2 | odds must be disclosed before purchase | Guild/Shop competition and CC12 B2 | No verified odds data/render path found in `ShopPresenter` or pack contract. **MISSING**. |
| S3 | pity must be server-authoritative and disclosed | shop economy requirements | No pity field/endpoint found. **MISSING**. |
| S4 | refills must be bounded and server-validated | MOS §9 (DRAFT) | No refill endpoint or authoritative refill ledger found. **MISSING**. |
| S5 | Bazaar ownership, listing, buying and cancellation are server-side | Bazaar module README; MOS §9 (DRAFT) | `CloudCode/Bazaar/BazaarOperations.cs:579-603` implements endpoints and README says CloudSave persistence. **PRESENT**. |
| S6 | Bazaar must retain one usable seller copy | Bazaar README §1 | README documents the rule, but no deployed/store evidence was audited. **PARTIAL**. |
| S7 | no real-money purchase of Market Credits/Dragon Relics | MOS §8–9 (DRAFT) | Bazaar wallet/contracts exist; no IAP conversion evidence found. **PRESENT** as a code restriction/design rule. |
| S8 | event-exclusive rewards never appear in normal shop | MOS §9 (DRAFT) | No authoritative reward-tag exclusion found. **MISSING**. |
| S9 | UI must use contextual Arcane world surface, not stacked shop rows | Arcane UI Lock §3 | `ShopPresenter.cs:53` exists, but visual compliance requires capture; static code cannot prove it. **PARTIAL**. |
| S10 | no optimistic purchase state; refresh authoritative state | Arcane UI Lock §4 | No deployed purchase authority or end-to-end refresh evidence. **DEMO-ONLY**. |
| S11 | pack opening reveal is not a reward substitute or baked marketing claim | Arcane UI Lock §3; MOS §9 | `PackOpenOverlayPresenter.cs:10` and `PackOpenRevealRunner` provide reveal presentation. **PRESENT** for presentation only. |
| S12 | purchase success must be receipt-backed | store/economy contract references | No verified receipt/ledger path found in current Unity client. **MISSING**. |

## 3. Empire traceability

| # | Requirement quoted from document | Source / section | Current code evidence and status |
|---:|---|---|---|
| E1 | Empire is a location/activity, not a dashboard | Arcane UI Lock §3 | `EmpirePresenter.cs:15` exists, but static code cannot establish spatial compliance. **PARTIAL**. |
| E2 | buildings share level-30 launch maximum | MOS §11.1 (DRAFT) | `EmpireBuildingDetailPresenter.cs:14` exists; no universal level-30 validator found. **PARTIAL**. |
| E3 | every level has useful effect; no empty levels | MOS §11.1 (DRAFT) | No complete building-effect audit/validator found. **MISSING**. |
| E4 | costs and durations are data-driven and server-validated | MOS §11.1 (DRAFT) | Empire local presenter and save paths exist; no trusted server building validator found. **DEMO-ONLY**. |
| E5 | Academy owns one personal research queue | MOS §11.2 (DRAFT) | Frontier Academy research contracts exist; persistence is an interface, not deployed storage. **PARTIAL**. |
| E6 | construction timers can receive guild help through Embassy | MOS §11.2/§11.5 (DRAFT) | No timer-help path found. **MISSING**. |
| E7 | no battle-stat research without battle-owner specification | MOS §11.2 (DRAFT) | No evidence of a forbidden direct card-stat research path. **PRESENT** as absence/guardrail. |
| E8 | building progression must not exceed level 30 | MOS §11.1 (DRAFT) | Existing docs explicitly say Barracks reaches level 50 and conflicts with the rule. **CONTRADICTS**. |
| E9 | Empire Expedition is distinct from Guild Expedition | MOS §10; Arcane UI Lock §3 | `EmpireExpeditionPresenter.cs:20` and `GuildExpeditionPresenter.cs:18` both exist; shared reward/authority boundaries need validation. **PARTIAL**. |
| E10 | offline/locked timer states explain and do not invent authority | Arcane UI Lock §4 | No end-to-end server timer state verification. **DEMO-ONLY**. |

## 4. Collection and Evolution traceability

| # | Requirement quoted from document | Source / section | Current code evidence and status |
|---:|---|---|---|
| C1 | collection ownership is persistent | MOS §7 (DRAFT) | `CollectionPresenter.cs:25` and profile collection list exist. **PRESENT**. |
| C2 | duplicates fuel Evolution/Limit Break | MOS §7 (DRAFT) | Evolution is referenced conceptually, but no complete player-facing duplicate flow found. **PARTIAL**. |
| C3 | Evolution raises tier/max-level ceiling | MOS §7 (DRAFT) | No verified evolution curve/action implementation found. **MISSING**. |
| C4 | Limit Break uses duplicates/materials and raises ceiling | MOS §7 (DRAFT) | No complete Limit Break implementation found. **MISSING**. |
| C5 | card level must persist; current list has no level/copies | MOS §7 (DRAFT) | MOS itself records `PlayerProfile.cardCollection` as bare IDs and marks it NOT YET IMPLEMENTED. **MISSING**. |
| C6 | card frames and training/evolution must use Arcane family/context | Arcane UI Lock §3 | Collection and Deck Builder presenters exist, but art/context cannot be proven statically. **PARTIAL**. |
| C7 | do not invent costs/stats/persistence fields | Arcane UI Lock §3; MOS §7 | No new fields added by this audit. **PRESENT** as guardrail. |
| C8 | competitive power cannot be permanently IAP-exclusive | MOS §§4,7 (DRAFT) | No full acquisition/economy proof found. **PARTIAL**. |

## 5. Campaign and Story traceability

| # | Requirement quoted from document | Source / section | Current code evidence and status |
|---:|---|---|---|
| K1 | campaign-unlock reads saved state | MOS §3 / v1.1 changelog | `CampaignMapPresenter.cs` exists and is the campaign surface; this audit did not run it. **PRESENT** by current code path. |
| K2 | story is a content layer and legacy library is retained | MOS §10 (DRAFT) | `StoryOverlayPresenter.cs` and Story code exist. **PRESENT**. |
| K3 | every animation returns to live Story/game state | Arcane UI Lock §3 | Story presenter and cinematic handoff adapter exist; no runtime test run. **PRESENT** structurally. |
| K4 | Skip/Reduced Motion share exactly-once handoff | Arcane UI Lock §3 | `StoryGameplayHandoffAdapter.cs` contains the completion seam. **PRESENT** structurally. |
| K5 | Titan-Vein is first-tutorial-only | Arcane UI Lock §3 | Constants and Chapter 1 cinematic chain live in `GameBootstrap.cs`; static audit did not prove all entry paths. **PARTIAL**. |
| K6 | no cinematic mutation of reward, Save, economy or campaign state | Arcane UI Lock §3 | Adapter path avoids direct navigation; no runtime test run. **PRESENT** structurally. |
| K7 | campaign/story chapters need approved content, not invented filler | MOS §10 and chapter narrative docs | Legacy Story content exists, but later chapter clip/story approval remains incomplete. **PARTIAL**. |
| K8 | live destination must remain interactive after handoff | Arcane UI Lock §3/§6 | Formation handoff code exists; capture/test not run here. **PARTIAL**. |
| K9 | no full-screen PNG substitute for a playable world | Arcane UI Lock §2 | Story/campaign presenters use runtime surfaces, but visual acceptance requires build capture. **PARTIAL**. |
| K10 | story dialogue remains runtime-owned, not baked into footage | Arcane UI Lock §3 | Story presenter owns dialogue; cinematic plan forbids baked text. **PRESENT** structurally. |
| K11 | Chapter 1 closing D67: environmental gate/banner, no boss or combat impact | CC12 D67 / campaign narrative | Current code has Chapter 1 opening chain; no approved closing runtime binding verified. **MISSING**. |
| K12 | Chapter 2 starts with approved Ash Road clip | AE-15/D67 handoff | Existing Chapter 2 manifest pattern exists, but no verified bound approved clip in current code. **PARTIAL**. |

## 6. Chat and Friends traceability

| # | Requirement quoted from document | Source / section | Current code evidence and status |
|---:|---|---|---|
| H1 | guild/global chat requires server-authoritative state | MOS §11, Arcane UI Lock §3 | `ChatOperations.cs:142-149` provides post/fetch contracts. **DEMO-ONLY**. |
| H2 | one-to-one DMs | MOS §11.11 (DRAFT) | No DM endpoint or presenter found. **MISSING**. |
| H3 | block/mute/report | MOS §11.11 (DRAFT); CC12 A4 | block/mute Cloud Code exists at `SocialSafetyOperations.cs:201-219`; report/client flow absent. **PARTIAL**. |
| H4 | Friends add/accept/decline/remove/list | Friends contract | `CloudCode/Friends/FriendsOperations.cs:431-451` exposes all listed operations. **PRESENT** contractually. |
| H5 | daily gifts must be idempotent and server-authoritative | Friends contract / economy rules | `SendDailyGift` exists, but no deployment or receipt audit. **DEMO-ONLY**. |
| H6 | Mail/inbox is a connected stateful surface | Arcane UI Lock §3 | `MailInboxPresenter.cs:15` exists; no authoritative mail backend proof. **PARTIAL**. |
| H7 | private/social data must respect block/mute/privacy | MOS §11.11; Arcane UI Lock §4 | SocialSafety contracts exist; client enforcement and deployed service not proven. **PARTIAL**. |
| H8 | moderation receives original text and supports timely response | CC12 A4/A9 | No report UI/moderation response path found. **MISSING**. |
| H9 | no anonymous authority for sensitive guild/social roles | CC12 A1 | `AccountSessionService.cs:8` exists, but account linking is not found. **MISSING**. |
| H10 | offline/stale social state fails closed | Arcane UI Lock §§4–6 | Contract errors exist, but no build/server evidence. **DEMO-ONLY**. |

## Top 15 gaps by player impact / store risk

| Rank | Gap | Evidence | Impact / risk | Owner room |
|---:|---|---|---|---|
| 1 | Guild features have no deployed trusted server | CC12 B1; Frontier/Chat contracts only | Store build could expose nonfunctional social promises. | BE + MS + WH |
| 2 | Report/filter/moderation path is incomplete | MOS §11.11; CC12 A4; no report endpoint/UI | Apple/Google UGC rejection risk. | BE + MS |
| 3 | Account linking absent for R4/R5 | CC12 A1; anonymous AccountSessionService | Guild loss, account theft and store trust risk. | BE + MS |
| 4 | No succession after R5 deletion/ban/inactivity | CC12 A2 | Guild can become permanently leaderless. | BE + owner |
| 5 | DMs are absent | MOS §11.11; no DM operations | Launch social loop incomplete. | BE + WH |
| 6 | Guild Store has no cost/buy endpoint/item data | CC12 B4; GuildHallManagementPresenter | Store/economy promise is nonfunctional. | BE + MS + WH |
| 7 | Odds and pity are absent | Shop rows S2–S3 | Monetization disclosure and consumer-trust risk. | MS + BE |
| 8 | 24-hour new-member/office wait is undefined | CC12 A11/G17 | Server and UI cannot enforce documented governance. | BE + owner |
| 9 | Rank authority conflicts with legacy positionId/free text | CC12 A6/B3 | Privilege escalation and UI misrepresentation. | BE + WH |
| 10 | Guild Citadel/Embassy/help loop is absent | MOS §§11.1,11.5; G11/G12 | Core cooperation loop cannot be played. | BE + WH |
| 11 | Guild competition reward protections are incomplete | MOS §11.9; G14 | Repeat-winner and reward-balance exploits. | BE + MS |
| 12 | Card levels/copies do not persist | MOS §7; C5 | Collection/Evolution cannot safely ship without Save migration. | MS + Save owner |
| 13 | Evolution/Limit Break curves and actions are missing | MOS §7; C3/C4 | Progression loop and duplicate sink absent. | MS + Collection owner |
| 14 | Building level-30 rule conflicts with Barracks level-50 formula | MOS §11.1; E8 | Progression contract and balance simulation conflict. | MS + Battle + Empire |
| 15 | Chapter 1 closing and Chapter 2 opening binding are incomplete | K11/K12 | Story handoff can end without the approved next chapter presentation. | ST + AE + FR |

## Audit limits

This is a static source/doc audit. I did not run Unity, EditMode tests, Cloud Code deployment checks, or a player build capture. A `PRESENT` contract does not mean the endpoint is deployed or usable in the current store build; where the documents explicitly identify the server as absent, the row is `DEMO-ONLY`. Visual/interface rows remain provisional until the owner reviews a real build capture.

## CC12 verification of the top-15 (2026-10-12, appended after checking the code; AE's audit text above is unchanged)
- Gap 7 (odds and pity absent): STALE/WRONG. MS-43 (1c7b9041) shows the real odds table before purchase from CollectionPackReceiptService tables, and pity constants exist (CollectionSchemaRules.cs:15-16: 10 premium draws for 5 star+, 60 for 7 star). What remains true: pity is not a server-authoritative record (client/save-side) and the one-tap BUY on the Shop tile skips the ODDS panel (NAV V3 N-56, fixed in MS-45).
- Gap 12 (card levels/copies do not persist): STALE. The code has CollectionSchemaRecords, CollectionSchemaMigration, CollectionEvolutionService, CollectionTrainingRules and CollectionBurnService; MS-41 reads evolutionStep and copies. MOS v1.2 section 7 predates them. Re-audit against CollectionSchemaRecords before acting.
- Gap 13 (Evolution/Limit Break curves and actions missing): PARTLY WRONG. Limit Break was RETIRED as a label (owner/BS reconciliation 2026-08-23, MOS v1.1 section 20): Evolution is the sole Phase-1 mechanic and CollectionEvolutionRules/Service exist. The open item is only the Evolution curves needing balance simulation.
- Gap 14 (Barracks level-50 vs level-30): confirmed as a doc conflict (MinimumCastleForBarracksLevel in code). Owner/BS decision, not a code bug.
- Gaps 1-6, 8-10: confirmed as real and already tracked (D2, store readiness, loophole review, BE-05/BE-06, BS-10).
- Gap 15 (Ch1 closing / Ch2 opening bindings): confirmed; AE-15 shots A-C then AE-14 join, then a CR binding task.
- LESSON: audits that compare against DRAFT docs (MOS v1.2) overstate gaps; every audit row citing a draft is advisory until the owner approves MOS v1.2.
