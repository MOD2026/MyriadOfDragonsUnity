# Closed-test in-game feedback plan

This plan uses the existing Settings > Help controls only. It does not add telemetry, a new server, or a new feedback screen.

## What the tester sees

1. Open **Settings** and choose **Help**.
2. Use **SEND FEEDBACK** to open the configured support form. The current source reads `Resources/Config/feedback_url.json`; its URL is an HTTPS Google Form (`Assets/Scripts/Metagame/FeedbackLink.cs:91-119`, `Assets/Resources/Config/feedback_url.json`).
3. Use **COPY DIAGNOSTICS** when a report needs technical context. The clipboard text includes app version, device model, OS, language, save size, frame-time placeholder, and the last 40 local log lines (`FeedbackLink.cs:171-226`).

## Required report fields

Ask testers to provide:

- screen and exact route;
- steps and tap/click target;
- expected result and actual result;
- build number/version, device model, OS and language;
- whether the profile was fresh or returning and whether the issue reproduced;
- screenshot or screen recording if safe;
- copied diagnostics only when requested.

Do not ask for passwords, payment details, full account IDs, names, or unrelated personal data. `FeedbackLink.Build` appends app, device, OS, language and a short player hash when the form is opened (`FeedbackLink.cs:132-150`); this is a privacy disclosure gap for the final form wording and needs owner/legal confirmation.

## No-telemetry fallback

The closed-test `release_flags.json` has `closed_test_sandbox: true` and `telemetry: false`. `ReleaseFlags.ClosedTestSandboxEnabled` and `Module.Telemetry` are defined in `Assets/Scripts/Metagame/ReleaseFlags.cs:119-120,138-139`; the shipped JSON values are in `Assets/Resources/Config/release_flags.json`. The Android release builder adds only `ENABLE_UNITY_CLOUD_DIAGNOSTICS` and `MOD_CLOUD_SAVE`, not `MOD_DEMO_DATA` (`Assets/Editor/AndroidReleaseBuild.cs:167`). The live funnel also requires saved analytics consent (`Assets/Scripts/Metagame/FunnelTelemetry.cs:172-173`).

If the form cannot open, the tester should use the support address `support@thebridged.co` and include the fields above. The source confirms the button and form URL, but does not prove that the mailbox is staffed or that a local queue/retry exists: **[UNVERIFIED GAP]**. There is no in-game offline feedback draft or outbox in the inspected Settings/Support path: **[UNVERIFIED GAP]**.

## Ratings without telemetry

The closed test should request a rating only through the owner-provided tester message or Play testing flow, not by silently recording a rating event. The inspected code contains no rating submission control or rating telemetry call: **[UNVERIFIED]**. If a rating prompt is required, owner/product must provide the approved Play mechanism and copy.

