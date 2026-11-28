# Known issues for the Android closed test

This list is based on prior screenshots and source audits. It is not a promise that every item remains in the current build; report whether you still see it.

## Previously visible issues to re-check

- Home: the collapsed Getting Stronger chip could cut its title, and some upgrade plates could appear without visible building labels.
- Chat: an empty dark square could appear left of the message input; QUICK and CLEAR could be cramped.
- World Map: Coordinates could sit outside its plate, and the chat ticker could crowd the legend.
- Cards: the selected-card name banner could be empty even when the preview was visible; some stat labels could be small.
- Quests: Day 5/Day 7 reward clusters and quest-row spacing could look tight.
- Spells: the bottom hint could wrap into two lines.
- Tavern: the room could look too dim behind mission rows.
- Battle Pass: the lower Premium/opens/Claim row could have a large gap.
- Settings: content could use only the upper part of a large panel.

## First-session route

The requested audit `docs/FIRST_SESSION_STUCK_AUDIT_2026-11-15.md` was not present in this checkout, so first-session findings are **[UNVERIFIED]**. If a fresh profile stops, report the exact last button, screen, build and copied diagnostics.

## Device and network caveats

- Android device performance, thermal behaviour and battery use are not established across the six BS-9 classes.
- Some creatures may use simpler animation than hero figures.
- The closed test uses a mix of local/demo content and enabled network-backed social/frontier modules; network outages may show neutral offline states.
- No real-money purchases are intended in the closed-test configuration.
- Malay text may still expose fit or translation issues; report the exact screen and language.

