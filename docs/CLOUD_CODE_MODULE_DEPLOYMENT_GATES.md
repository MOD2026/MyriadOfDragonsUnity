# Cloud Code module deployment gates (client)

The client calls Cloud Code modules that are absent from `CloudCode/` or have no dated deployment evidence. Each such
module has ONE static flag in its gateway, default **false**. While false, the gateway returns the module's existing
fail-closed unavailable result (`success = false`, `errorCode = "MODULE_NOT_DEPLOYED"`) before any initialization,
sign-in or network call, so nothing is sent and no "NotFound (404) Module could not be found" line is logged. No call
path is removed and nothing is faked (no ids, catalogs, rewards, receipts or versions).

Modules with dated deployment evidence (Bazaar, Chat, Friends, SocialSafety, PermitWeekKey, GuildExpedition) are not gated.

| Module | Flag (static, default false) | File | Covers |
|---|---|---|---|
| Mail | `UnityCloudCodeMailGateway.ModuleDeployed` | `Assets/Scripts/Frontier/MailGateway.cs` | FetchMailInbox, FetchMailDetail, MarkMailRead |
| CC10Frontier | `UnityCloudCodeCc10FrontierGateway.ModuleDeployed` | `Assets/Scripts/Frontier/Cc10FrontierGateway.cs` | every `Cc10FrontierClient` call (frontier state, World Map, Research/Academy, Cargo selection catalog, Guild Hall, rankings, guild/territory, Tavern/mission/minigame commands) |
| Frontier | `UnityCloudCodeFrontierGateway.ModuleDeployed` | `Assets/Scripts/Frontier/Cc10FrontierGateway.cs` | `GetCargoArmyEligibility`, `AcquireCargoParticipantLock` only (any other module/endpoint is refused). While false it returns BE's own Unavailable envelope (`state` Unavailable, `errorCode` CAPABILITY_UNAVAILABLE, `unavailableReason` MODULE_NOT_DEPLOYED) and Cargo shows its unavailable state; Confirm stays closed regardless |
| Telemetry | `UnityCloudCodeRetentionTelemetryGateway.ModuleDeployed` | `Assets/Scripts/Metagame/RetentionTelemetryGateway.cs` | SendEvent (existing gate) |

## How to flip a gate

1. Confirm the module is deployed to the target UGS environment and its functions answer (owner's check).
2. Change that flag's initializer from `false` to `true` in the file above (one line), or set it from a bootstrap before the
   first call. The project has no deployment-settings system; none is added here.
3. Rebuild. Keep the flag `false` until deployment is confirmed.

Tests: `MailDeploymentGateTests`, `Cc10DeploymentGateTests`, `FrontierDeploymentGateTests` assert that a false flag means zero Cloud Code invocations and
that a true flag takes the normal call path.
