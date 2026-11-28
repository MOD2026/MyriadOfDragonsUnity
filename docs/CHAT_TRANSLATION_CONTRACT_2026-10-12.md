# Chat translation — provider-neutral server design

Status: design only. No provider is selected, no provider account is purchased, and no runtime endpoint or implementation is added by this document.

This design follows D65: translation is available only for messages the authenticated caller may already read; the original message remains authoritative; reporting always references the original message; and an unavailable translation service must produce a typed fail-closed result.

## Authority boundary

The route belongs behind the existing Cloud Code contract boundary under `CloudCode/`. The server, not the client, must:

- bind the caller from `IExecutionContext`/authenticated identity;
- authorize access to the original message before requesting translation;
- read the original message from the existing Chat authority rather than accepting client-supplied history or drafts;
- send only the authorized message text plus source/target language codes to the translation adapter;
- apply per-player quota/rate policy;
- preserve and return the original message identity and text;
- mark translated output as machine-translated;
- return a typed unavailable result when the adapter is absent, disabled, offline, over quota, or otherwise unable to complete.

The route must never accept or forward account data, sender profiles, channel history, drafts, receipts, currency, or unrelated message context to a translation provider.

## Proposed Cloud Code route

No translation endpoint currently exists in `CloudCode/`; the following name is **PROPOSED**, not an existing endpoint:

`Chat.TranslateMessage`

The owning module may remain `Chat` if the existing Chat module is approved to own this read-only derivative, or may be assigned to another existing Social module. **DECISION NEEDED: BE/owner**. No new module should be created merely to bypass the existing Chat authority boundary.

### Request shape

The Cloud Code function receives the authenticated execution context and a request body with only:

```json
{
  "messageId": "opaque server message id",
  "targetLanguageCode": "BCP-47 or provider-approved language code",
  "sourceLanguageCode": "optional client display hint"
}
```

Rules:

- `messageId` is an opaque server-issued identifier. The client cannot replace the source text with a draft or arbitrary text.
- `targetLanguageCode` is required and must be validated against the server-approved language policy.
- `sourceLanguageCode`, if accepted, is only a hint. Detection is server-side and the hint must not override detection.
- No `accountId`, sender ID, channel history, draft, receipt, or provider token is accepted from the client.
- **DECISION NEEDED: owner** whether an optional request correlation ID is required by the existing Chat transport. It is not a translation entitlement or receipt.

### Response shape

The response is a typed result using the existing `MonetizationResult<T>` style or the existing Chat result-envelope convention, subject to owner confirmation. The payload should be:

```json
{
  "messageId": "same opaque original message id",
  "originalText": "server-authorized original text",
  "translatedText": "translated text or originalText when translation is not used",
  "sourceLanguageCode": "server-detected code or null when uncertain",
  "targetLanguageCode": "validated target code",
  "translationState": "Translated | Original | Unavailable",
  "machineTranslated": true,
  "serverUtcMs": 0
}
```

The enum spellings above are **PROPOSED** and require owner approval; no production enum currently exists. `machineTranslated` must be false when the response is the untouched original. The original must remain available for display and moderation/reporting.

When detection is uncertain, the source language is unsupported, translation fails, or the provider response is unsafe/unusable, the server returns the original text with an explicit non-translated state if policy permits that fallback. If the capability itself is unavailable or the caller cannot be authorized, return a typed failure and no translated text. **DECISION NEEDED: owner** whether an authorized provider failure returns the original in a successful `Original` payload or a failed `Unavailable` envelope; either choice must never hide the original from reporting.

## Authorization and privacy sequence

1. Authenticate the caller from the Cloud Code execution context.
2. Load the message by opaque `messageId` through the existing Chat read authority.
3. Apply channel, membership, block/mute, moderation, and private-message visibility rules already used for reading the message.
4. Reject unauthorized, missing, expired, or otherwise unreadable messages without calling the translation provider.
5. Enforce the server quota/rate decision for this caller and target-language operation.
6. Detect the source language on the server, retaining the original when confidence or support is insufficient.
7. Pass only the authorized text and language codes to the provider-neutral adapter.
8. Return the original identity and original text alongside any machine output.
9. Ensure report/moderation actions continue to submit the original `messageId` and original content, never a translated string as the source record.

## Error vocabulary

These values align with existing fail-closed result concepts where possible. Exact wire casing and whether each is an `errorCode` or `MonetizationResultState` remain **DECISION NEEDED: owner**.

| Code/state | Meaning |
|---|---|
| `AUTHENTICATION_REQUIRED` | No authenticated caller is available. |
| `INVALID_REQUEST` | Missing/invalid message ID or target language; malformed request. |
| `MESSAGE_NOT_FOUND` | The opaque message does not exist or is no longer available. |
| `MESSAGE_ACCESS_DENIED` | The caller cannot read the original message; do not call the provider. |
| `LANGUAGE_UNSUPPORTED` | Source or target language is outside the approved capability. |
| `DETECTION_UNCERTAIN` | Server detection confidence is insufficient; preserve the original. |
| `RATE_LIMITED` | The caller exceeded the server rate policy. Retry timing must be server-owned and must not be invented client-side. |
| `QUOTA_EXCEEDED` | The caller’s server quota is exhausted for the applicable quota window. |
| `TRANSLATION_UNAVAILABLE` | Provider-neutral adapter is not deployed, disabled, offline, or not configured. |
| `STORAGE_UNAVAILABLE` | Required Chat authorization/read state or server quota state could not be read safely. |
| `PROVIDER_FAILURE` | The selected provider failed or returned an unusable response; no provider-specific details need be exposed to the client. |
| `DISABLED` | Emergency or policy disable is active. |
| `CONFLICT` | Reserved for a future mutation/correlation contract; translation itself is read-only unless an owner approves durable caching. |

No numeric rate, quota, timeout, retry count, retention duration, or price is defined here.

## Idempotency, caching, and abuse rules

Translation is read-only by default and has no receipt or economy settlement. **DECISION NEEDED: owner** whether the service may cache translations. If caching is approved:

- key the cache by a server-defined message revision/hash, source-language result, target language, and translation policy version;
- never use a client draft or client-only message text as a cache key;
- do not make cache presence an authorization bypass;
- invalidate or bypass cached output when the original message is deleted, moderated, edited, or becomes unreadable;
- report and moderation always resolve the original message record.

Abuse controls must be server-owned:

- per-player request rate limiting;
- per-player quota accounting over an owner-defined window;
- maximum text length and supported-language validation;
- concurrent-request control to prevent fan-out abuse;
- provider failure circuit breaker and emergency disable;
- audit metrics that do not log message text or unnecessary personal data.

All limits and windows are **UNSET — DECISION NEEDED: owner/Product/BE**. The client must not assume or display a fabricated limit.

## Provider-neutral adapter interface

The following is a design interface, not code and not a provider commitment:

```text
IChatTranslationAuthority
  TranslateAsync(AuthenticatedCaller caller,
                 AuthorizedMessage message,
                 TranslationLanguageRequest languages,
                 ServerTranslationPolicy policy,
                 CancellationToken cancellationToken)
    -> TranslationAuthorityResult
```

The adapter receives only:

- an internal authorization result proving the caller may read the message;
- the original message text;
- the server-detected source language, or an explicit uncertain/unknown state;
- the validated target language;
- server policy/configuration needed to enforce safety and limits.

The provider-neutral result must distinguish `Translated`, `Original`, `Unavailable`, `RateLimited`, `QuotaExceeded`, `Unsupported`, and `ProviderFailure` outcomes without exposing provider credentials or raw provider exceptions. Provider selection, regional routing, retention, logging, and data-processing terms remain outside the client contract.

## Provider candidates to evaluate

No provider has been selected. The following table lists evaluation candidates only. Every requested fact is **UNVERIFIED** until checked in the provider’s current official documentation and the organization’s legal/privacy review.

| Candidate | Data retention and training use | Regional endpoints/data residency | Language coverage | Price model | Required verification source/decision |
|---|---|---|---|---|---|
| Google Cloud Translation | **UNVERIFIED**: verify whether submitted text is retained, for how long, and whether it is used for training under the selected product/API and account terms. | **UNVERIFIED**: verify supported regions/endpoints, processing location, and any residency controls. | **UNVERIFIED**: verify detection and translation coverage for the exact target languages and quality limitations. | **UNVERIFIED**: verify current billing unit, detection/translation charges, free tier, minimums, and quota pricing. | Official Google Cloud Translation documentation, terms, DPA, regional endpoint documentation, and current pricing page. |
| DeepL API | **UNVERIFIED**: verify retention, training use, deletion controls, and differences between API plans. | **UNVERIFIED**: verify endpoint region, processing location, residency, and enterprise controls. | **UNVERIFIED**: verify language detection/translation coverage and unsupported-language behavior. | **UNVERIFIED**: verify current character/request billing, plan limits, overage behavior, and quota policy. | Official DeepL API documentation, terms/privacy/DPA, regional service documentation, and current pricing page. |
| Microsoft Azure AI Translator | **UNVERIFIED**: verify retention/training terms for the selected resource and account configuration. | **UNVERIFIED**: verify Azure region, endpoint routing, data residency, private networking, and logging controls. | **UNVERIFIED**: verify language detection/translation coverage and model-specific restrictions. | **UNVERIFIED**: verify current character transaction pricing, tiering, quotas, and regional differences. | Official Azure Translator documentation, Microsoft privacy/DPA terms, regional service documentation, and current pricing page. |
| Amazon Translate | **UNVERIFIED**: verify retention, training use, content handling, and account-level logging behavior. | **UNVERIFIED**: verify AWS region support, endpoint routing, residency, and private connectivity. | **UNVERIFIED**: verify supported language pairs and detection behavior. | **UNVERIFIED**: verify current character-based pricing, free tier, quotas, and regional pricing. | Official Amazon Translate documentation, AWS privacy/DPA terms, regional service documentation, and current pricing page. |
| Other approved provider | **UNVERIFIED** until named. | **UNVERIFIED** until named. | **UNVERIFIED** until named. | **UNVERIFIED** until named. | Owner must name the candidate and require the same four checks before approval. |

The provider decision must also verify that the adapter can avoid sending account identifiers, message history, drafts, sender metadata, and unnecessary context, and that provider logs can be controlled or excluded as required by privacy review.

## Store data-safety and privacy disclosures that would change

Before enabling the feature, the owner/legal/privacy review must update the applicable store and privacy disclosures if the selected design or provider means any of the following is true:

- player message text leaves the device and is processed by a third-party translation service;
- translated text, source text, language codes, message IDs, or provider request metadata are retained, logged, or cached;
- content is processed in a region different from the player’s or organization’s declared region;
- data is used for service improvement, model training, abuse detection, or human review;
- the provider receives any identifier, IP-derived metadata, account linkage, channel context, or message timing beyond the minimum contract;
- translation requests are associated with a player account for quota, billing, abuse prevention, or analytics;
- machine translations are stored or displayed alongside the original after the session;
- deletion, moderation, export, correction, or account-closure requests must propagate to provider or cache storage;
- minors, age-gated users, regional consent, or parental controls change whether message text may be processed;
- provider subprocessors, cross-border transfers, DPA/SCC terms, or data-controller/processor roles change;
- the app exposes machine-translated text as if it were authored text, affecting user expectation or reporting workflows.

The store listing and privacy policy must state the actual selected provider, categories of data processed, purpose, retention, regions/transfers, deletion/rights process, and machine-translation nature. These disclosures remain **UNVERIFIED / DECISION NEEDED: owner/legal** until a provider is selected and reviewed.

## Fail-closed deployment gate

Until the owner approves a provider, policy values, privacy disclosures, and a deployed adapter:

- no translation endpoint is enabled;
- the client receives a typed unavailable result rather than a raw provider error;
- no provider request is made;
- no message text is copied to a new persistence store;
- the original Chat read/report path remains authoritative and unchanged.
