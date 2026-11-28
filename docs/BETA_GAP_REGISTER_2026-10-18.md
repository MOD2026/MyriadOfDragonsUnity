# Beta gap register (CC13, 2026-10-18): current build vs public beta, from docs and code

Source: read-only audit of HEAD 97afeb91 (docs + grep of Assets/Scripts, ProjectSettings, CloudCode). Items marked (doc) were not re-checked in code. Build 2 = review build (MOD_DEMO_DATA). Public = real beta and store.

## Ranked holes
1. Real-money IAP missing: no purchasing package in Packages/manifest.json, no UnityEngine.Purchasing use, no products or receipt validation. Needs an owner decision first (commerce lock).
2. No server deployed: all four Cloud Code module gates default false, release_flags.json absent, so a real build is mostly offline.
3. AAB about 277-290 MB vs the 200 MB limit (last measured 2026-10-07).
4. Account deletion/export, privacy and terms URLs, Data safety and rating forms missing.
5. Shared realm: service builds locally only; no host chosen; no client gateway; Build 2 ships the static map only.
6. Login: Email/Facebook (owner) vs Apple rule 4.8 and Google rules, unvetted (BS-16 never closed).
7. Release keystore and final package id (owner).
8. Daily Login and quests depend on the device clock (D3).
9. Empire building levels with no effect but promised copy (MOS 11.1).
10. Guild: no membership server, offices always LOCKED, screens not at mock.
11. Mail has no server module and no real-build entry; Chat and Friends deployment unproven.
12. Cinematics exist for chapter 1 only.
13. No device-to-device save sync (PlayerProfile frozen).
14. Report/block calls nothing; age gate is device-clock based.
15. About 30 of 58 mocked screens were not rebuilt at the audit date; Build 2 not built since FR-71.

## Holes with no owner (assigned 2026-10-18)
IAP and store SDK -> owner decision then BE+CR. Crash reporting -> FR. Localisation policy -> owner. Realm hosting -> owner + BE. Mail module -> BE. Guild membership authority -> BE. Login vetting -> BS + AD. CI/release gating -> FR. Cinematics ch 2-18 -> owner decision (AE). Real-phone test -> owner.

## Doc contradictions to fix
SDK_INVENTORY says purchasing 4.15.1 is installed (it is not); SS_FIX_TRACKER audio rows are stale (9 UI clips + home theme are bound); DOC_CONFORMANCE says no stamina regen (StaminaRegen.cs exists); NAV_BLUEPRINT_V4 says AUTO BATTLE does nothing (it is wired); BETA_BLOCKERS Daily Login 6 cells vs the 7-cell mock; CC10_BETA_AUTHORITY world map (private, 0 cost) vs the shared realm decision; MOS v1.2 test baseline vs the no-test-run order; chapter 1 has 12 stages but the permit fires at 1-3; CC12_STORE_READINESS AAB size vs a build after 10-07 that does not exist.
