# Closed-test tester instructions

## Opt in

1. Use the official invitation or testing link supplied by the project owner.
2. Sign in with the invited Google Play account if the Android test requires it.
3. Accept the closed-test invitation, install/update the app from Google Play, and launch it.
4. Start with a fresh guest profile if you are testing first-run onboarding; tell us if you use an existing save.
5. Use landscape 1920x1080 where possible for the intended layout. Other device behaviour is useful feedback too.

The invitation URL, tester limit, supported countries and exact release-track name are **[UNVERIFIED]** and must be supplied by the owner.

## What to test first

Try Home, Chapter 1, a three-lane battle and Result, then Cards, Deck, Formation, Quests, Events, Battle Pass, Tavern, Command Circuit, World Map, Avatar and Settings. Local/demo data is expected; the closed test has no real-money purchases and no production online feature guarantee.

## How to report a bug

Email `support@thebridged.co` with:

- screen and exact label tapped;
- numbered reproduction steps;
- expected result and actual result;
- device model, Android version, app build and language;
- online/offline state and fresh/returning profile;
- reproduction count;
- screenshot/video and Player.log if available;
- whether personal data was visible.

Do not send passwords, payment details, private identifiers or another player's personal data.

## Known visual issues to check honestly

- Home: the collapsed Getting Stronger chip may clip its title; this is a known screenshot finding.
- Chat: an empty dark square may appear left of the message input.
- World Map: Coordinates may sit outside its plate; the chat ticker may crowd the legend.
- Cards: the selected-card name banner may be empty even when the warrior preview is visible.
- Quests: day reward cells and row spacing may look tight on some builds.
- Spells: the bottom hint may wrap into two lines.
- Tavern: the room may look too dim behind its mission rows.
- Battle Pass: the lower Premium/opens/Claim row may be separated by a large gap.

These are visual observations from existing test evidence, not a promise that every current build still has them. Report if a listed issue is fixed or if a new regression appears.

## Final feedback and telemetry note

The closed-test release configuration sets `closed_test_sandbox` to true and `telemetry` to false. The Android release builder does not add `MOD_DEMO_DATA`; the telemetry module is therefore disabled by the shipped JSON, and the funnel also requires analytics consent. Feedback is manual: use Settings > Help > SEND FEEDBACK, or email support@thebridged.co if the form cannot open. COPY DIAGNOSTICS can provide app version, device, OS, language, save size and recent local log lines. The code does not prove that an offline feedback queue exists, so report immediately when the form or email path is unavailable.
