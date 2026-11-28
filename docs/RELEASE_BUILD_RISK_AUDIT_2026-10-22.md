# Release Build Risk Audit — 2026-10-22

Audit target: canonical integration HEAD `1eb5a92000b56812de27fcd9a8d780d9e225d391`. This is a static audit; Unity, builds, and tests were not run.

## Executive result

| Area | Result | Evidence / conclusion |
|---|---|---|
| Managed stripping configuration | **RISK** | `ProjectSettings/ProjectSettings.asset:710,716` contain empty `scriptingBackend: {}` and `managedStrippingLevel: {}` mappings; no `Assets/**/link.xml` was found and no preserve attribute was evidenced in the audit search. The effective player setting therefore remains unproven. |
| Dynamic code and asset discovery | **RISK** | Runtime uses dynamic `Resources.Load` paths, `Activator.CreateInstance<T>()`, JSON deserialization, and runtime-created components. These require a release build/linker verification and, where reflection is involved, explicit preservation. |
| Release-vs-demo coverage | **RISK** | `WhWindowsPlayerBuild.BuildWindows64ReleaseDemo` adds `MOD_DEMO_DATA` at `Assets/Editor/WhWindowsPlayerBuild.cs:172`; `BuildWindows64Release` does not. `tools/cc13_build_smoke.ps1` invokes the demo method, so the existing smoke does not exercise the clean release define set. |
| Packages | **RISK** | Purchasing, Authentication, Cloud Save, Diagnostics, glTFast, and KTX packages are present, but no package-specific preservation audit or release player proof was found. |
| JSON/save model preservation | **RISK** | Save, cloud, consent, receipt, wallet, telemetry, and server response models are deserialized at runtime; no link metadata was found. |

## 1. Stripping and preservation

The serialized project settings do not prove a configured managed stripping level or scripting backend: `ProjectSettings/ProjectSettings.asset:710,716`. No `link.xml` exists under `Assets`, and no `[Preserve]` declaration was evidenced by the static search. This is a **RISK**, not proof that the eventual player is stripped incorrectly: the release PlayerSettings and generated player configuration still need an actual Unity release build inspection.

The proposed preservation file below is intentionally a proposal only. Assembly and namespace names must be checked against the generated player/package assemblies before landing it:

```xml
<linker>
  <assembly fullname="MyriadOfDragons.Runtime">
    <type fullname="MyriadOfDragons.Save.PlayerProfile" preserve="all" />
    <type fullname="MyriadOfDragons.Save.SaveSystem" preserve="all" />
    <type fullname="MyriadOfDragons.Purchasing.UnityIapProvider" preserve="all" />
    <type fullname="MyriadOfDragons.Purchasing.GooglePlayReceipt" preserve="all" />
    <type fullname="MyriadOfDragons.Account.CloudSnapshot" preserve="all" />
    <type fullname="MyriadOfDragons.Account.ConsentChoices" preserve="all" />
    <type fullname="MyriadOfDragons.Realm.*" preserve="all" />
    <type fullname="MyriadOfDragons.Social.*" preserve="all" />
  </assembly>
  <assembly fullname="Unity.Services.Authentication" />
  <assembly fullname="Unity.Services.CloudSave" />
  <assembly fullname="Unity.Purchasing" />
</linker>
```

## 2. Runtime discovery inventory

Risk means the code is reached by a string, reflection, serialization, or runtime component path that should be checked in a stripped release. Ordinary direct generic calls may be retained by the linker, but their dynamically selected asset names still need asset-presence coverage.

| File and lines | Mechanism | Result |
|---|---|---|
| `Assets/Scripts/Frontier/Cc10FrontierGateway.cs:67`; `Assets/Scripts/Frontier/MailGateway.cs:154`; `Assets/Scripts/Frontier/DemoCc10FrontierGateway.Guild.cs:28` | `Activator.CreateInstance<T>()` | **RISK** for dynamically selected gateway/model types; demo gateway is additionally demo-gated. |
| `Assets/Scripts/Account/AccountServerGateway.cs:159`; `Assets/Scripts/Account/CloudSaveProviders.cs:47-48,63,69,93,139,188,200`; `Assets/Scripts/Account/CloudSaveService.cs:75`; `Assets/Scripts/Account/ConsentState.cs:55,69` | Runtime JSON models and overwrite | **RISK** for model members/types not otherwise statically retained. |
| `Assets/Scripts/Save/SaveSystem.cs:143,179,340`; `Assets/Scripts/Save/PackReceiptStore.cs:34,73`; `Assets/Scripts/Save/StageStars.cs:43,63`; `Assets/Scripts/Save/EmpireBuildingPlacements.cs:72-73` | Save JSON and dynamic text assets | **RISK**, especially frozen save model compatibility. |
| `Assets/Scripts/Purchasing/PurchaseLedger.cs:45,56`; `GooglePlayReceipt.cs:41,43,45`; `WalletModels.cs:77-79,94-95,102` | Purchase/receipt JSON | **RISK** in the release IAP path; preserve and verify receipt callbacks/models. |
| `Assets/Scripts/Season/ServerClock.cs:63,68-69`; `Assets/Scripts/Metagame/ReleaseFlags.cs:52,69`; `FeedbackLink.cs:30,36`; `Notifications/LocalNotifications.cs:65,70`; `Realm/GuildDonationFlow.cs:43,54`; `GrantGateway.cs:195,208,228`; `Social/SafetyGateway.cs:94,101`; `FunnelTelemetry.cs:55,58` | Config/service JSON | **RISK** where config or callbacks are selected only by data. |
| `Assets/Scripts/Battle/TacticalPuzzleLibrary.cs:63,69`; `Assets/Scripts/Empire/CastleStages.cs:33,36,65,79,132` | JSON definitions plus resource-selected art | **RISK** for definition types and dynamically named assets. |
| `Assets/Scripts/Cards/CardDatabase.cs:77,86,127,146` | JSON card catalog and `Resources.Load<Sprite>` by catalog path | **RISK** for catalog/resource completeness; direct generic calls are not by themselves proof of stripping safety. |
| `Assets/Scripts/WorldMap/WorldMapRealmView.cs:193,236,272,295-296,394-395,436,684`; `Assets/Scripts/Frontier/Cc10FrontierWorldMap.cs:128-129`; `Cc10FrontierBoards.cs:272,457,748,956,970-973,1093,1100,1158,1170` | Dynamic sprite, shader, prop, building, NPC and manifest paths | **RISK**: string-selected assets/shaders can be omitted or misnamed in a release. |
| `Assets/Scripts/Combat/CombatPresentationBindings.cs:101,141` | Dynamic audio and GameObject resources | **RISK** for resource names and component dependencies. |
| `Assets/Scripts/Story/StoryOverlayPresenter.cs:216-218,831,990,993,1083-1084,1116,1228,1276`; `StoryKit3D.cs:12` | Story sprites/video and runtime `VideoPlayer`/component creation | **RISK** for dynamic portrait/kit/video paths and serialized component dependencies. |
| `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:25,73,87,92,108`; `AvatarPresenter.cs:60,373,395,631`; `AvatarPresenter.Kit3D.cs:79`; `AvatarPresenter.SummaryV2.cs:68,111,131`; `BodyFont.cs:14-16` | UI kit/font resources and runtime component addition | **RISK** for dynamically named art and `AddComponent<CardDatabase>()`. |
| `Assets/Scripts/UI/BattleArenaV3View.cs:196,222,428,430,456-457,480,491-492,505,525,559,572,724` | Dynamic/fixed battle art resource loads | **RISK** for stage/location names and dynamically selected art. |
| `Assets/Scripts/UI/CampaignMapPresenter.TwoLevel.cs:112,487,511,834`; `CampaignMapPresenter.FlatMap.cs:84-85,123,161,167,212,224`; `CampaignMapUiLibrary.cs:40,64` | Campaign art and runtime UI component creation | **RISK** for dynamic stage assets and component types. |
| `Assets/Editor/AndroidReleaseBuild.cs:328,342,354,367`; `BattleRulesetLockTool.cs:45,66` | Editor-only reflection/JSON | **PASS for player stripping**: these are editor build tooling, not runtime player code. |

No `Newtonsoft.Json` use was evidenced in `Assets` or the package manifest. No `Type.GetType` or non-generic `Activator.CreateInstance` runtime use was evidenced in the audit search; the generic Activator uses above remain relevant because the selected types/models are runtime-created.

## 3. Package preservation review

| Package | Version/evidence | Result |
|---|---|---|
| Unity Purchasing | `Packages/manifest.json:12`, `5.4.4` | **RISK**: provider callbacks, product/receipt types and catalog-driven behavior need release verification; preserve provider/receipt entry points if reflection or package callbacks are not statically visible. |
| Authentication | `Packages/manifest.json:13` | **RISK**: service registration/callback and serialized response types need package-recommended linker metadata if release stripping removes them. |
| Cloud Save / Cloud Code / Diagnostics | `Packages/manifest.json:14-16` | **RISK**: gateway callbacks and serialization paths are release-only-sensitive; verify package assemblies and generated link metadata. |
| Newtonsoft | No package or source reference found | **PASS (not present)**; no Newtonsoft preserve entry is currently justified. |
| glTFast / KTX | `Packages/manifest.json:17-18`, KTX `3.7.1`, glTFast `6.14.1` | **RISK** if runtime GLB/KTX loading is shipped: importer, shader/material and reflection/serialization entry points require package guidance or a real release load check. |

## 4. Release behavior differences

`Assets/Editor/WhWindowsPlayerBuild.cs:142-172` shows the demo method adding `MOD_DEMO_DATA`; the release method does not add it. `Assets/Scripts/UI/BattlePassPresenter.cs:106,347,355` and `BattlePassPresenter.Kit.cs:113` contain demo/release branches. `BazaarPresenter.cs:51,57,327,333,373` also contains `MOD_DEMO_DATA` conditionals. `BuildReleaseApk` uses release-specific defines such as `ENABLE_UNITY_CLOUD_DIAGNOSTICS` and `MOD_CLOUD_SAVE`, not `MOD_DEMO_DATA`.

`tools/cc13_build_smoke.ps1` invokes `MyriadOfDragons.Editor.WhWindowsPlayerBuild.BuildWindows64ReleaseDemo` and then launches the resulting player with `-smoke`; it therefore exercises demo data, not a clean release player. It does not establish that release-only branches, package stripping, or the no-demo gateways work. This is a **RISK**.

The static search found no `Debug.isDebugBuild` usage. `#if UNITY_EDITOR` code found in the audit is editor-only (for example `Assets/Editor/AndroidIconSetup.cs:1`), but a release build still needs the generated player compile as the final proof.

## 5. Smoke coverage and required follow-up

The existing smoke route covers only the screens/actions scripted by `SmokeRoute` through the demo player: startup/Home navigation and its listed smoke transitions, with Battle logging from the demo runtime where reached. It does not cover a clean no-`MOD_DEMO_DATA` player, managed stripping of reflection/JSON-only types, IAP callbacks, Authentication/Cloud Save package callbacks, runtime glTFast/KTX loading, or every dynamic `Resources.Load` path listed above. **RISK.**

Before store release:

1. Make the managed stripping level, scripting backend, and release defines explicit in the generated release build evidence.
2. Verify proposed link entries against actual assembly/type names and add only the minimum required preservation metadata.
3. Run the smoke route against a non-demo release player and include a save/load, account/cloud, receipt, dynamic World Map/Frontier, Story video, and glTFast/KTX load case.
4. Inspect the release player log and linker report for stripped-type warnings; then repeat the six highest-risk routes above.

Top five risks are: absent/unproven link preservation; dynamic string-based Resources/shader/component loading; smoke using `MOD_DEMO_DATA`; unverified package callback/importer preservation; and runtime JSON save/cloud/receipt models with no release-player proof.
