# Stale asset and document index — 2026-10-20

No folders were moved: every old asset folder below still has at least one loader reference.

## Asset successor pairs

| Old folder | Successor | Loader evidence | Move verdict |
|---|---|---|---|
| `Assets/Resources/UI/BattlePassV1` | `Assets/Resources/UI/BattlePass3DV1` | `Assets/Scripts/UI/BattlePassUiLibrary.cs` | KEEP / owner review required |
| `Assets/Resources/UI/BazaarV1` | `Assets/Resources/UI/Bazaar3DV1` | `Assets/Scripts/UI/BazaarUiLibrary.cs` | KEEP / owner review required |
| `Assets/Resources/UI/FriendsV1` | `Assets/Resources/UI/Friends3DV1` | `Assets/Scripts/UI/FriendsUiLibrary.cs` | KEEP / owner review required |
| `Assets/Resources/UI/GuildLandingV1` | `Assets/Resources/UI/GuildLanding3DV1` | `Assets/Scripts/UI/GuildHallEntryPresenter.cs`, `Assets/Scripts/UI/GuildKit.cs` | KEEP / owner review required |
| `Assets/Resources/UI/ShopV1` | `Assets/Resources/UI/Shop3DV1` | `Assets/Scripts/Save/ShopV1StubCatalog.cs`, `Assets/Scripts/UI/PackOpenOverlayPresenter.cs`, `Assets/Scripts/UI/ShopPresenter.cs` | KEEP / owner review required |
| `Assets/Resources/UI/Shop3DV1` | `Assets/Resources/UI/ShopV2` | `Assets/Scripts/UI/DailyLoginQuestsPresenter.Kit.cs`, `Assets/Scripts/UI/EmpireBasePlates.cs`, `Assets/Scripts/UI/ShopFeaturedKit.cs` | KEEP / owner review required |
| `Assets/Resources/UI/ShopV2` | `Assets/Resources/UI/Shop3DV1` | `Assets/Scripts/UI/CloudSaveUi.cs`, `Assets/Scripts/UI/DailyLoginQuestsPresenter.Kit.cs`, `Assets/Scripts/UI/ShopFeaturedKit.cs` | KEEP / owner review required |
| `Assets/Resources/UI/VipSubscriptionV1` | `Assets/Resources/UI/VipSubscriptionV2` | `Assets/Scripts/UI/VipSubscriptionUiLibrary.cs` | KEEP / owner review required |

## Superseded or stale document candidates

| Document | Reason | First line |
|---|---|---|
| `docs/ARCANEPUNK_TONE_LOCK_2026-10-11.md` | first line/name signals stale status | `# ArcanePunk Tone Lock â€” DRAFT` |
| `docs/AVATAR_PROGRESSION_PACKET.md` | first line/name signals stale status | `# Avatar progression â€” Phase 1 packet (DRAFT)` |
| `docs/CASTLE_GATE_GOLD_CC_ACCEPT_2026-08-22.md` | first line/name signals stale status | `# Castle Gold â€” PUBLISH (2026-08-22)` |
| `docs/Economy_Blueprint.md` | first line/name signals stale status | `# Myriad of Dragons â€” Shop & Currency Blueprint (v0.1, DRAFT FOR ATTACK)` |
| `docs/LEGAL_DRAFTS_2026-10-18.md` | first line/name signals stale status | `# Public beta legal and store text: DRAFT (AD-52, saved by CC13 2026-10-18)` |
| `docs/SINGLE_BIBLE_MASTER_PLAN_2026-08-22.md` | first line/name signals stale status | `> **SUPERSEDED 2026-08-25 â€” see `docs/LOCKED_DECISIONS_REGISTER.md` for all current decisions.**` |
| `docs/STORE_AND_LEGAL_DRAFTS_ST-STORE-01_2026-10-20.md` | first line/name signals stale status | `# ST-STORE-01 result (CC13-checked 2026-10-20)` |
| `docs/TUTORIAL_FLOW_2026-10-17.md` | first line/name signals stale status | `# Tutorial flow, as built vs BS's draft (CR-203, 2026-10-17)` |

Asset pairs requiring owner review: 8.
Document candidates indexed: 8.
No Unity captures or tests were run; FR-owned compare captures remain pending.
