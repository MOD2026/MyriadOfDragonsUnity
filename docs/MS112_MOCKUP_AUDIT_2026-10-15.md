# MS-112 approved mock-up audit — 2026-10-15

Scope: code and resource audit only; no visual claim is an owner-build acceptance claim.
`2D` means the installed kit is a painted/flat kit. `3D` means a `3DV1`, Standees, Empire, or
Icons3D kit. `Unreachable` means the release gate or current route prevents opening it from Home.

| Mock-up | Presenter | Kits loaded | 2D/3D | Visible code difference / missing piece | Home beta reachability |
|---|---|---|---|---|---|
| UX62 MailInbox | `MailInboxPresenter` | `UI/MailInboxV1`, `UI/ChatSocialV1` | 2D | Mail shell and inbox controls exist; approved mock-up details are not fully verified here. | Reachable through Social drawer when enabled |
| UX81 ChatDrawer | `ChatSocialPresenter` / Social drawer | `UI/ChatSocialV1`, `UI/SocialKit` | 2D | Shared drawer is present; live chat/network routes remain policy-gated. | Route exists; real social gate may refuse |
| UX63 Bazaar | `BazaarPresenter` | `UI/BazaarV1`, `UI/ShopV1` | 2D | Browse shell exists; full approved Bazaar surface is not bound pixel-for-pixel. | Reachable only when Bazaar route/gate is enabled |
| UX82 Bazaar Browse | `BazaarPresenter` | `UI/BazaarV1` | 2D | Listings are fail-closed until trusted service data exists. | Route exists, service gate may refuse |
| UX84 Bazaar My Listings/Sell/Wallet | `BazaarPresenter` | `UI/BazaarV1` | 2D | Trusted listing/sell/wallet actions are not client-authoritative. | Route exists, trusted-service gate |
| UX79 StoryDialogue Normal | `StoryPresenter` | `UI/Story`, `UI/StoryKit`, `UI/StoryBackdrops` | 2D | Dialogue route exists; approved reference comparison remains outstanding. | Reachable from campaign/story flow |
| UX85 StoryChoices | `StoryPresenter` | `UI/Story`, `UI/StoryKit` | 2D | Choice presentation is runtime-driven; full approved composition not audited. | Reachable where story data provides choices |
| UX91 LoginOnboarding | `StartupSoftLandingPresenter` / login flow | `UI/StartupSoftLanding` | 2D | Email/Facebook login gate is unresolved; do not add age-screen behavior. | Demo may skip; real login route is gated |
| UX83 AgeScreen + LinkAccount | login/account presenters | `UI/StartupSoftLanding`, account UI | 2D | Owner standing order says email/Facebook login, not a standalone age screen; no new screen added. | Unreachable / intentionally held |
| UX85 DeleteAccountFlow + ReportBlockModal | `DeleteAccountFlow`, `ReportBlockModal` | `UI/Popups`, shared UI | 2D | Existing gates and service availability control actions; approved reference comparison outstanding. | Reachable from Settings/Friends when routes are enabled |
| UX92 AccountRestricted Neutral | account restriction flow | shared popup/account UI | 2D | No separate approved presenter binding was identified in the current UI tree. | Not independently reachable from Home |
| UX90 HowItWorks Info RewardLimit | `HowItWorksPresenter` / popup route | shared popup UI | 2D | Existing informational route must be checked against the approved text/art; no new numbers invented. | Reachability depends on current opener |
| UX77 Featured Caches | `ShopPresenter` | `UI/ShopV2`, `UI/ShopV1` legacy paths | 2D | ShopV2 is the approved direction; legacy overlay cleanup remains an owner-build verification item. | Reachable from Home Shop |
| UX77 CardPacks | `ShopPresenter` | `UI/ShopV2`, `UI/ShopV1` legacy paths | 2D | Live odds and prices are data-backed; visual duplicate-layer audit remains outstanding. | Reachable from Home Shop |

## Counts

- 2D mock-ups: 14
- 3D mock-ups: 0
- Unreachable or gate-dependent: 4 (UX82/UX84 service-gated, UX83 held, UX92 not independently routed)

No new art, URLs, prices, odds, or lore were introduced. This audit does not claim that any screen
matches its approved mock-up until an owner screenshot is compared side-by-side.
