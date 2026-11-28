# Privacy policy and terms outline

**NOT LEGAL ADVICE. Draft for legal and publisher review.**

## Privacy policy outline

### 1. Who operates the service

Operator and legal contact: **[UNVERIFIED — owner/legal must supply legal entity, address and privacy email]**. Product support is `support@thebridged.co`; this is not proof of the legal privacy contact.

### 2. What data is processed

- An anonymous Unity/UGS authentication identifier is created for network features (`Assets/Scripts/Metagame/ChatSocialGateway.cs:73-87`; `Assets/Scripts/Realm/RealmGateway.cs:96-111`).
- Chat channel history and player-entered chat text are sent to Chat (`ChatSocialGateway.cs:53-76`). This is user-generated content.
- Guild membership and operation data include account IDs, guild IDs, names/ranks, contribution, target IDs, roles, amounts and request IDs (`Assets/Scripts/Realm/GuildGateway.cs:207-255`).
- Friends actions include target account IDs (`Assets/Scripts/Metagame/FriendsGateway.cs:74-106`).
- Safety actions include reported/blocked account IDs, report reason, optional note and request ID (`Assets/Scripts/Social/SafetyGateway.cs:54-64`; `Assets/Scripts/Social/UnityAuthenticationSocialService.cs:710-718`).
- Mail and world-map operations send service identifiers and request/state fields (`Assets/Scripts/Frontier/MailGateway.cs:74-109`; `Assets/Scripts/Metagame/WorldMapGateway.cs:157-190,222-237`).
- SEND FEEDBACK can share app version, device model, OS, language and a short salted player hash with the configured form (`Assets/Scripts/Metagame/FeedbackLink.cs:132-153,202-223`).
- Crash diagnostics may be enabled in the Android release path and are consent-gated (`Assets/Editor/AndroidReleaseBuild.cs:167`; `Assets/Scripts/Diagnostics/ReleaseDiagnosticsBootstrap.cs:15-23`). Exact SDK fields are **[UNVERIFIED]**.

### 3. Why and how long

Purposes are authentication, network gameplay/social features, chat delivery, guild/friend functionality, safety reports, service state, support and crash diagnosis. Retention periods, deletion propagation, backups, processors, international transfers and legal bases are **[UNVERIFIED]** and must be supplied by the operator/UGS configuration.

### 4. Consent and controls

Analytics/crash consent is stored locally and analytics is allowed only when the saved choice is affirmative (`Assets/Scripts/Account/ConsentState.cs:79-91`). Chat has a community-rules gate (`Assets/Scripts/Social/CommunityRulesGate.cs:8-40`). Players can report/block through the safety interface; the exact UI entry points and staffing are **[UNVERIFIED]**.

### 5. Children and age

The age gate and purchase gate exist in code, but the operator's target age, parental-consent process and jurisdictional treatment are **[UNVERIFIED]**. Legal must approve the final age statement.

### 6. Rights, deletion and contact

Describe access, correction, deletion, objection and complaint rights only after legal review. Account deletion/export code exists, but account is false in the current closed-test config and deployment/fulfilment are **[UNVERIFIED]**. Provide the legal privacy contact and response times before publication.

## Terms outline

- Access is a closed test and may change or end; final eligibility and territory rules are **[UNVERIFIED]**.
- The player receives a limited licence to use the build; IP, AI-assisted-art disclosure and third-party notices require owner/legal wording.
- No real-money purchases are enabled by the current config (`wallet:false`, `store_iap:false`), but final AAB verification is **[UNVERIFIED]**.
- Chat is UGC. Prohibit unlawful, abusive, hateful, sexual, personal-data and infringing content; explain report/block actions and moderation limits. Staffing, response times and appeal route are **[UNVERIFIED]**.
- Do not share passwords, payment data or unnecessary personal information in chat or support forms.
- Availability, saves, network outages, suspension/termination, warranty, liability, governing law and dispute terms are **[UNVERIFIED]** and require legal drafting.

