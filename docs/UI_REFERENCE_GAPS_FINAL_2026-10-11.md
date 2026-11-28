# UI reference gaps — final sweep 2026-10-11

Scope: presenter-owned screens and major panels under `Assets/Scripts/UI`, plus the Home/GameBootstrap/Frontier/Guild entry surfaces. Approved-art source is `APPROVED_ART` only. This is an audit and mockup-planning document; it does not authorize binding.

| Runtime presenter / panel | Approved reference in `APPROVED_ART` | State |
|---|---|---|
| HomePagePresenter / Home | `HOME/Home_Approved_02_home.png` | PRESENT |
| CampaignMapPresenter / Campaign map | `Camaign/09_CampaignStage_ApprovedReference.png` | PRESENT |
| GameBootstrap / Battle | `BATTLE/03_BattleScene_ApprovedReference.png` | PRESENT |
| GameBootstrap / Battle result | `Border/09_BattleRevealChrome_Approved.png` | PRESENT |
| EmpirePresenter / Empire overview | `EMPIRE/Empire_Overview_Navigable_3x_ReferenceCandidate.png` | PRESENT |
| EmpireBuildingDetailPresenter / Embassy detail | `EMPIRE/Embassy_DetailShell_CropSafe_1920x1080.png` | PRESENT |
| CollectionPresenter / Collection | MISSING | MISSING — mockup must show the existing card grid, filters, selected-card detail and owned-card count using current card data only. |
| DeckBuilderPresenter / Deck Builder | MISSING | MISSING — mockup must show the CARDS/FORMATION/COLLECTION shell and current deck/formation data only. |
| AvatarPresenter / Avatar | `AVATAR/01_Avatar_ApprovedReference.png` | PRESENT |
| ShopPresenter / Shop | `SHIPPING_SHELLS_V1/Shop_Shell_ApprovedWarmGold_OpenWells.png` | PRESENT |
| BazaarPresenter / Bazaar | `SHIPPING_SHELLS_V1/bazaar_catalog_shell_v2_rgba.png` | PRESENT |
| ChatSocialPresenter / Chat | `SOCIAL/exec-01fd9be5-ccba-477d-b6f5-d8a6c164f25b.png` | PRESENT — opaque exec reference requires owner confirmation of exact variant. |
| FriendsPresenter / Friends | `SOCIAL/exec-2350fec3-6d98-4fa2-8005-b839d4e5a654.png` | PRESENT |
| MailInboxPresenter / Mail | `SHIPPING_SHELLS_V1/mail_inbox_shell_v1_rgba.png` | PRESENT |
| GuildHallEntryPresenter / Guild Landing | `GUILD/02_GuildLanding_ApprovedReference.png` | PRESENT |
| GuildHallManagementPresenter / Guild Offices | `GUILD/04_GuildMembers_ApprovedReference.png` | PRESENT |
| SettingsPresenter / Settings | `09_Settings_ApprovedReference.png` | PRESENT |
| StoryGameplayHandoffAdapter / Story dialogue | `STORY/Story_UIFree_Backdrop_1920x1080.png` | PRESENT — dialogue remains runtime-owned. |
| SpellLoadoutPickerPresenter / Spell Loadout | `CORE/SPELL_LOADOUT/SpellLoadout_Backdrop_Normal_1920x1080.png` | PRESENT |
| EmpireWorldMapPresenter / Frontier / World Map | MISSING | MISSING — mockup must show the actual deployed map state, markers, placement/enter-base context and honest loading/offline states. |
| EmpireExpeditionPresenter / Empire Expedition | `EXPEDITION_REFERENCES/EMPIRE_EXPEDITION/EmpireExpedition_ApprovedReference.png` | PRESENT |
| MemoryExpeditionPresenter / Memory Expedition | `EXPEDITION_REFERENCES/MEMORY_EXPEDITION/MemoryExpedition_ApprovedReference.png` | PRESENT |
| GuildExpeditionPresenter / Guild Expedition | MISSING | MISSING — mockup must show only the deployed expedition entry/state fields; no invented rewards or mechanics. |
| BattlePassPresenter / Battle Pass | `SHIPPING_SHELLS_V1/battle_pass_dual_track_landscape_v1.png` | PRESENT — shell reference; data remains runtime-owned. |
| DailyLoginQuestsPresenter / Daily Login | MISSING | MISSING — mockup must show the existing login reward track, claimed/today/locked states and one claim action. |
| PackOpenOverlayPresenter / Pack Open | `SHOP/09_CardReveal_ApprovedReference.png` | PRESENT |
| PurchaseSuccessRevealPresenter / Purchase success | MISSING | MISSING — mockup must show the existing purchase-result state and data-driven receipt region only. |
| PermitWeekKeyPresenter / Permit Week Key | `CORE/PERMIT_WEEK_KEY/PermitWeekKey_Backdrop_Normal_1920x1080.png` | PRESENT |
| StartupSoftLandingPresenter / Startup | MISSING | MISSING — mockup must show only Continue/tutorial/reconnect states already exposed by the presenter. |
| SoloCircuitPresenter / Command Circuit | `FEATURES/FeatureCircuit_Backdrop_Normal_1920x1080.png` | PRESENT |
| TacticalPuzzlePresenter / War Room | MISSING | MISSING — mockup must show current puzzle board, objective/move panel and records only. |
| VipSubscriptionPresenter / VIP | `SHIPPING_SHELLS_V1/vip_subscription_screen_shell_v1_rgba.png` | PRESENT — shell only. |
| GuildHallUiLibrary / Guild destination panels | `GUILD/02_GuildLanding_ApprovedReference.png`, `GUILD/04_GuildMembers_ApprovedReference.png` | PARTIAL — management/research/rankings/expedition subviews need explicit screen references. |
| HomePagePresenter menu / notifications | MISSING | MISSING — mockup must show only code-confirmed Settings/Mail/notification entries and empty/loading/error states. |
| Battle HUD clash window / spell orbs | `BATTLE/KIT_BATTLE_V1_Approved_2026-10-11/pieces/Battle_NextDots_Active.png`, `Battle_SpellOrb_Small_1.png` | PRESENT — pieces only, not a full clash screen. |
| Empire building detail set | `EMPIRE/Embassy_DetailShell_CropSafe_1920x1080.png` | PARTIAL — Embassy is the approved detail reference; other building-specific details need owner-approved visual references. |
| Card faces / rarity frames | `CARD_ART/` and `Deck builder/09_Evolution_ApprovedReference.png` | PARTIAL — card faces exist, but no complete Collection/Deck Builder reference. |
| Currency/resource icons | `Camaign/KIT_CAMPAIGN_V1_Approved_2026-10-11/pieces/Campaign_Icon_Gold.png`, `Campaign_Icon_Gems.png`, `Campaign_Icon_Energy.png` | PRESENT |
| Confirm/error/loading modals | MISSING | MISSING — mockup must use shared existing state treatment and presenter-owned copy; no new mechanics or data. |

## Missing count

There are **13 MISSING runtime-reference items** in this sweep: Collection, Deck Builder, Frontier/World Map, Guild Expedition, Daily Login, Purchase Success, Startup Soft Landing, War Room, Home menu/notifications, Guild destination subviews, Empire non-Embassy building details, and shared confirm/error/loading modals. The card-face/rarity entry is PARTIAL rather than missing because approved card art exists.

No files in `APPROVED_ART` were modified. No Unity code, routes, contracts, tests or runtime bindings were changed.
