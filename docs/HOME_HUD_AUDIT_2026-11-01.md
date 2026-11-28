# Home HUD audit — 2026-11-01

Scope: read-only comparison of `artifacts/ui_sweep_2026-10-25/capture_ba1951fd/home_a.png` and `home_b.png` against `docs/HOME_HUD_MAP_2026-10-17.md` and the reference findings. The captures show the current Home as a scenic empire view with a slim HUD; they do not show large painted action cards.

## Slot audit

| HUD-map slot | Capture result | Code source and 1920×1080 rect | Finding |
|---|---|---|---|
| Top-left avatar/profile ring | Present | `HomeArtBoundLayout.Identity` (`HomeArtBoundLayout.cs:45`), source rect `(18,18)-(412,192)`; `HomePagePresenter.BuildHomePageUI` adds live name/level at `HomeArtBoundLayout.NameText` `(200,28,210,36)` and `LevelText` `(142,136,52,46)` | Present and aligned with the HUD map. The capture shows Commander, level, and avatar art. |
| Top resource bar: Gold | Present | `HomeArtBoundLayout.HudGold` `(888,14,1038,78)` and `GoldText` `(940,32,90,30)`; `HomePagePresenter.cs:1017-1023` | Present; live value is visible. |
| Top resource bar: Gems | Present | `HomeArtBoundLayout.HudGems` `(1058,14,1200,78)` and `GemsText` `(1102,32,80,30)`; `HomePagePresenter.cs:1017-1023` | Present; live value is visible. |
| Top resource bar: Stamina | Present | `HomeArtBoundLayout.HudStamina` `(1214,14,1362,78)` and `StaminaText` `(1264,32,80,30)`; `HomePagePresenter.cs:1017-1023` | Present; live `100/100` is visible. |
| Top resource bar: Materials | Present | `HomeArtBoundLayout.HudMaterials` `(1378,22,1526,70)` and `MaterialsText` `(1430,32,72,30)`; `HomePagePresenter.cs:1016-1023` | Present; display-only as specified by the map. |
| Left task rail: Quests | Present | `HomeArtBoundLayout.Quests` `(28,232)-(152,352)`; `AddRailPlate` at `HomeArtBoundLayout.cs:250`; `HomePagePresenter.cs:1042-1052` | Present. The capture shows the QUESTS icon and label, but no visible count bubble in these frames. The real count is computed by `QuestsBadgeCount` (`HomePagePresenter.cs:180-194`) and attached by `AddRailBadge` (`HomeArtBoundLayout.cs:227`); the badge is hidden when zero. |
| Left task rail: Events | Present, incomplete | `HomeArtBoundLayout.Events` `(1512,100)-(1646,296)`; timer plate `EventsTimerPlate` `(1535,261,87,25)`; `HomePagePresenter.cs:1035-1037` | The capture shows EVENTS, but no live countdown. This is intentional when `IHomeBannerSource` has no active event; `NoActiveHomeBannerSource` returns false (`HomePagePresenter.cs:22-30`). |
| Left task rail: Shop | Present | `HomeArtBoundLayout.Shop` `(28,640)-(152,760)`; `HomePagePresenter.cs:1048,1057` | Present and reachable. |
| Left task rail: World Map | Missing in closed-test/release path | `HomeArtBoundLayout.WorldMap` `(28,368)-(152,488)`; guarded by `MOD_DEMO_DATA` and `ReleaseFlags.Module.WorldMap` at `HomePagePresenter.cs:1045,1054` | Correctly absent from the closed-test path; not a defect for this audit. |
| Left task rail: Guild | Missing in closed-test/release path | `HomeArtBoundLayout.Guild` `(28,504)-(152,624)`; guarded by `MOD_DEMO_DATA` and `ReleaseFlags.Module.Guild` at `HomePagePresenter.cs:1046,1056` | Correctly absent from the closed-test path; not a defect for this audit. |
| Left MENU/Settings | Present | `HomeArtBoundLayout.Menu` `(52,812)-(128,888)`; `HomePagePresenter.cs:1060` | Present as the lower-left menu route. |
| Building name chips | Present | Live building labels are created by `BuildEmpireScene`/the Empire presenter, not by the Home HUD slot map; Home calls `BuildPrimaryPillarRail` at `HomePagePresenter.cs:1073`. The capture shows Castle, Academy, Barracks, Storage, Training Grounds, Gate and Quarry labels over the scene. | Present, but they are ordinary name labels rather than the full reference pattern of per-building name chips with upgrade/timer bubbles. |
| Building timer/upgrade bubbles | Missing | No Home-owned rect or builder in `HomePagePresenter.cs`; `BuildPrimaryPillarRail` only builds route controls. | Missing in the captured Home. Fires/scene decorations are visible, but there is no per-building upgrade countdown or actionable bubble. |
| Bottom action row | Present, wrong shape/semantics | `HomePrimaryLayout.PillarRects` in `HomeArtBoundLayout.cs:603-608`, four mapped rects from artwork `(170,592)`, `(520,592)`, `(870,592)`, `(1220,592)`; `HomePagePresenter.cs:1103-1112` routes Story, Cards, Empire, Activities. | Present as four compact icon/label tiles. It is not a set of large illustrated action cards, which is correct for the HUD-map/reference direction. The runtime labels are STORY, CARDS, EMPIRE, VANGUARD; the map's closed-test route model names the fourth slot VANGUARD. |
| Bottom build/done orb | Present | `HomeArtBoundLayout` build control and `HomePagePresenter.BuildHomePageUI`/Empire build route; visible at the lower-right in both captures. | Present and usable. |
| Chat bar | Missing/hidden | `HomePrimaryLayout.ChatBarRect` `(224,366,480,306)` is declared, but the closed-test Home path does not build a social/chat bar; `HOME_HUD_MAP` explicitly says chat is hidden in real builds. | Correctly absent for the closed-test Home. |

## Motion tiers on Home today

| Tier | Status | Code evidence |
|---|---|---|
| Ambient | Partial / present | `HomeAmbientLayer.AddTo` is called by `HomePagePresenter.BuildHomePageUI` (`HomePagePresenter.cs:975`). `HomeAmbientLayer.Update` (`HomeAmbientLayer.cs:49-61`) advances `HomeAmbientLogic`, dragon flight frames, cloud offsets and light-shaft alpha. The cloud and shaft objects are explicitly disabled in `Initialize` (`HomeAmbientLayer.cs:40-41`) because their source art had an opaque matte, so the effective capture-visible ambient is the dragon animation plus the baked scene/fire/weather artwork. |
| Shine | Not found on Home-owned HUD controls | `HomeArtBoundLayout` supplies plates, covers, text, shadows and hit areas, but no Home-specific periodic glare/shimmer driver is attached in `HomePagePresenter.BuildHomePageUI`. The `HomeAmbientLayer` shaft alpha is ambient light modulation, not a package/card shine sweep. |
| Feedback | Partial / generic | Home route buttons receive hit areas through `HomeArtBoundLayout.AddHit` (`HomePagePresenter.cs:1028-1060`; `HomeArtBoundLayout.cs:336-347`). `InteractionStateController` is used for the primary pillar buttons (`HomePagePresenter.cs:1149-1183`), so press/selection feedback exists for those controls. No Home-specific building-tap glow or timer-bubble feedback is present in the Home presenter path. |
| Spectacle | Not found in the Home HUD path | No Home-owned victory/found-item/building-complete spectacle is created by `BuildHomePageUI`; spectacle systems belong to the destination screens or Empire/RewardFx paths. |

## Conclusion

The current Home is already a scenic HUD composition: profile, four resources, Quests/Events/Shop rail, Settings menu, four compact route tiles, building labels, and the build orb are present. World Map, Guild and Chat are intentionally hidden for the closed-test/release path. The notable gaps against the reference-video findings are micro-HUD affordances rather than painted-card content: live per-building timer/upgrade bubbles and a Home-owned shine tier are absent; ambient is only partial because the cloud/light-shaft layers are disabled for matte-art reasons. No large painted action cards are proposed by this audit.

Fresh verification of motion over time was not run; the slot findings are based on the supplied `home_a.png`/`home_b.png` captures and the cited code paths.
