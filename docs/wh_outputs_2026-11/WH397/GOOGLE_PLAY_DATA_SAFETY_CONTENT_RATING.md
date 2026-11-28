# Google Play Data Safety and Content Rating draft

Draft answers only; the publisher must verify them against the release build, Play Console declarations and legal review.

## Data Safety — draft answers

| Play question | Draft answer | Evidence / status |
|---|---|---|
| Does the app collect or share data? | The code contains consent-gated funnel/retention telemetry and optional crash-report consent. In the closed local sandbox, network collection is intended to be off. | `ConsentState`, `ConsentGate`, `FunnelTelemetry`, `TelemetrySwitch`; final release configuration is **[UNVERIFIED]** |
| Is data shared with third parties? | No third-party sharing is claimed for the local demo. Production sink/provider details are **[UNVERIFIED]**. | `RetentionTelemetryGateway` describes a gateway boundary; verify the deployed service |
| App activity collected? | Potentially: app open/session, Home open, Campaign open, Shop open, Formation open/confirm, Battle start, first clash, match result, tutorial steps, pack open, building upgrade, gem spend/IAP start/success/failure, and result choices Retry/Next/Home. | `FunnelSteps` call sites in `BattleController`, `HomePagePresenter`, `ShopPresenter`, `ShopGemsPresenter`, `GameBootstrap`, `CollectionPackReceiptService`, `EmpireConstructionService`, `PurchaseService`; whether enabled in the submitted build is **[UNVERIFIED]** |
| Is app activity linked to identity? | Do not claim unlinkability. Consent copy references an account ID; Unity Authentication/account-link code exists. | Exact production linkage/retention is **[UNVERIFIED]** |
| Is app activity used for advertising? | No ads or advertising SDK use is claimed for the demo. | Final dependency/build scan is **[UNVERIFIED]** |
| Personal info collected? | The visible consent copy references account ID, progress, purchases and chat messages. Do not declare more than the release build proves. | `ComplianceModals`; exact fields and server retention are **[UNVERIFIED]** |
| Device or other identifiers? | Crash-report copy says device model and system version may be recorded when a crash occurs if enabled. | `ComplianceModals`; actual crash sink and retention are **[UNVERIFIED]** |
| Security practices | Draft: encrypt data in transit where network services are used; provide deletion/request handling as supported. | Production implementation and Play disclosure are **[UNVERIFIED]** |
| Data deletion | Settings includes account deletion/request flows in the UI. | Actual backend deletion scope and grace-period enforcement are **[UNVERIFIED]** |
| Data retention | Local progress is described as device-only in the demo. Telemetry/account/chat retention is **[UNVERIFIED]**. | Must be supplied by the service owner |

### Closed-test declaration boundary

The demo has no real-money purchases, ads or production online features as described by the test documents. Do not use those statements to answer the production Play listing unless the submitted Android package has been checked. **[UNVERIFIED]** means the code read here does not prove the final store-build behaviour.

## Content-rating questionnaire — draft

| Topic | Draft answer |
|---|---|
| Violence | Fantasy card-battle violence: attacks, spell effects, impacts and defeated units. No realistic gore is claimed from the available evidence. |
| Blood/gore | No blood or gore is intended in the closed demo. Final rating-build verification: **[UNVERIFIED]**. |
| Weapons | Fantasy weapons, creatures and magical attacks are visible. |
| Fear/horror | Dark-fantasy atmosphere and battle imagery may be present; horror intensity is **[UNVERIFIED]**. |
| Sexual content/nudity | None intended; final asset sweep is **[UNVERIFIED]**. |
| Strong language | None intended in the supplied text; final localisation sweep is **[UNVERIFIED]**. |
| Gambling or simulated gambling | No gambling mechanic is claimed. Pack/reward randomness may appear; classification should be verified against the final store build. |
| Purchases | No real-money purchases in the closed demo. Production billing status: **[UNVERIFIED]**. |
| User interaction | Local/demo social screens exist; production chat, user-generated content and moderation scope are **[UNVERIFIED]**. |
| Data collection | Use the Data Safety answers above only after release-build verification. |
