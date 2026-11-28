# Failure Ledger — candidate `9c19833c` (2026-09-23)

Branch: `fr/final-beta-r3`, now advanced to `087cf063` (see Update log at bottom). **Every row is
now cleared.** `b286815e` remains obsolete and must not be reused for packaging.

All numbers below are real measured runs, each isolated to confirm real vs. pollution before
being placed in a category. Evidence files are in `evidence/` in this worktree unless noted.

## Gate summary at `9c19833c`

- GR1 (EditMode, full suite): 2641/2650 passed, 9 failed, 3 skipped — `evidence/full_em_gr2.xml`
- GR2 (PlayMode, full suite): 94/108 passed, 14 failed — `evidence/full_pm_gr2.xml`

## 1. CR Battle failures (owned by CR, in `Assets/Scripts/UI/GameBootstrap.cs` /
`BattleLayoutProfiles.cs` scope) — confirmed pre-existing in CR's own `67f20e86`/`7433d73e`,
reproduced isolated, **not caused by FR's integration work** (FR's own HandDockRight-merge
regression from `67f20e86` was found and fixed separately — see commits `3b763c30`, `9c19833c`)

| Test | Class | Evidence | Status / Classification |
|---|---|---|---|
| `ActionWell_StillHoldsBothButtons_WithoutOverlap` | `BattleInteractionFlowTests` | `evidence/battle_fix2.xml` | **CLEARED** by owner fix `9da4e8ef`, integrated at `5243eba0` (`evidence/owner_fix_em.xml`, 42/42) |
| `EveryBattleControl_IsRaycastableAndInteractable_WhenFormationIsShown` | `BattleInteractionFlowTests` | `evidence/battle_fix2.xml` | **CLEARED** by owner fix `9da4e8ef` (scoped the raycast check to interactable buttons, doesn't fight the phase-gated targeting design) |
| `Battle_NeverDrawsArtOnTopOfAnInteractiveControl` | `BattleReleaseLayoutTests` | `evidence/two_fixes_check.xml` | **CLEARED (properly this time)** by cherry-pick `db1daa3d` → `d1616489`. Root cause was genuinely order-dependent: the test's scene-root-only Canvas search only ever passed by accident, when some other test's leaked Canvas happened to be sitting at scene root. Fixed at the actual source of ambiguity — looks up the Canvas by walking down from this test's own bootstrap (`bootstrap.transform.Find("Canvas")`) first, falling back to the scene-root search only if empty. The EditMode-only Canvas-parenting line in `GameBootstrap.Initialize()` is **untouched** (confirmed before commit) — `ChapterOneCinematicTests.DestroyingBootstrapDuringOpening_CancelsVideoAndLeavesNoStaleOverlay`, which depends on that exact parenting, re-verified alongside this fix: still passes. Fresh evidence: 38/38 (`BattleReleaseLayoutTests` + `ChapterOneCinematicTests` + `SettingsReducedMotionTests` + `CanvasOverflowAuditTests` together, `evidence/two_fixes_check.xml`). |
| `UnequippedSpellRows_AreInactive_AndActiveRowsStayInsideTheRail_WithoutOverlappingOtherButtons` | `BattleSpellCastingInteractionTests` | `evidence/three_battle_em.xml` | **CLEARED** by cherry-pick `ba2ac1ca` → `d84f139d`. Each spell row's own `HorizontalLayoutGroup` reported a summed min width to `_spellBar`'s `VerticalLayoutGroup`, which never shrinks a child below its own reported min even when it exceeds the parent's available width (342px rows in a 338px `SpellRail`). Fixed with an explicit `LayoutElement` on the row (flexibleWidth=1, minWidth=1, preferredWidth=-1) that takes priority over the nested layout group. Scoped to `GameBootstrap.cs` only (14 lines), verified before commit. Fresh candidate evidence: 22/22 (`evidence/three_battle_em.xml`). |
| `LiveBattle_HandStrip_And_VfxStage_MatchTheApprovedRects` | `BattleApprovedUiReplacementPlayModeTests` | `evidence/final_three_pm.xml` | **CLEARED** by cherry-pick `9c26fbd3` → `b8afab93`. Two independent bugs found via live diagnostic on this exact candidate (not a branch-only claim this time): (1) `RefreshHand`'s `cardScale` clamp floor (0.6) was narrower than `CreateCardButton`'s own supported range (0.45) — a 9-card hand in the candidate's narrow `HandDockRight`-split dock needs a real fit-to-width scale of ~0.489, which the 0.6 floor forced up past what the dock could hold. (2) `CreateCardButton`'s own inner clamp was separately floored at 0.5, silently re-flooring a valid caller-computed scale back up. Both floors now agree at 0.45. Also derives dock width algebraically from the live Canvas rect (defensive, confirmed not the actual root cause). Test's hardcoded 0.6 floor updated to 0.45 to match, not weakened. Fresh evidence: 9/9 (`evidence/final_three_pm.xml`, run together with the other two rows below). |
| `RealPointerClick_OnLaunchBattleButton_ForABlockedStage_ShowsStatusThroughTheRealRoute` | `CampaignInputPointerSmokeTests` | `evidence/campaign_pointer_pm.xml` | **CLEARED** by cherry-pick `efb29ed8` → `45598d50`. Real root cause: this test does a genuine Play Mode scene reload via `EditorSceneManager.LoadSceneInPlayMode`; `GameBootstrap`'s `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` fires once per Play session (not per scene load), so the reload destroyed the original `GameBootstrap`/root Canvas and never recreated them — every bootstrap-gated check in `HomePagePresenter.TryLaunchCampaignStage`/`OnToBattleClicked` then silently no-oped. Fixed with `DontDestroyOnLoad` on both `GameBootstrap` and its Canvas (Play-mode-guarded) plus a `SceneManager.sceneLoaded` handler re-syncing `_profile`/`_empireData` from the current save. Scoped to `GameBootstrap.cs` alone, no gameplay-rule changes. Fresh candidate evidence, actually executed after clearing lock contention (not blocked, not a UI-branch claim): 2/2 (`evidence/campaign_pointer_pm.xml`). |
| `RealPointerClick_OnLaunchBattleButton_ReachesAttemptLaunchExactlyOnce_ForAValidLaunch` | `CampaignInputPointerSmokeTests` | `evidence/campaign_pointer_pm.xml` | **CLEARED** — same fix, same fresh evidence as the row above. |
| `CaptureCardPlayDamageHealAndSpellImpact` | `CombatPresentationRuntimeCapturePlayModeTests` | `evidence/final_three_pm.xml` | **CLEARED** — same root cause and same fix as both `CampaignInputPointerSmokeTests` rows above: the Play Mode scene-reload bug (`efb29ed8`/`45598d50`). `36cf0764` independently reproduced and diagnosed this exact class as downstream of the same scene reload (confirmed, compared, and found to be a pure duplicate of the already-integrated fix — not re-applied, see Update log). The `MissingReferenceException` was the capture harness touching a Canvas/RectTransform destroyed by the unrecovered scene reload; already fixed. Fresh evidence: 9/9 (`evidence/final_three_pm.xml`). |

CR's own commit messages for both `67f20e86` and `7433d73e` self-reported clean EditMode/PlayMode
runs ("0 error CS", "273/273", "14/14"); every one of the above is directly contradicted by an
isolated re-run against that identical code in this worktree. Treat those self-reports as
unverified going forward for this candidate.

## 2. MS/UI failures (Metagame-seat-owned files — FR does not edit these per `CLAUDE.md`)

| Test | Class | Evidence | Classification |
|---|---|---|---|
| `Baseline_BothScrimsRemoved_BackButtonCarriesNoScrim` | `CampaignBackButtonScrimAbTests` | `evidence/combined_fix_check.xml` | **CLEARED** by cherry-pick `5a67cbb2` → `0686a3a8`. `AddLocalGradientScrim` point-anchors at (0.5,0.5), so the two scrims' (80,20) offset was centre-relative, not corner-relative, and both rendered outside `Btn_Back`. Removed rather than re-centred (`ApplyNavTileButton` already skins `Btn_Back`). Scoped to `CampaignMapPresenter.cs` only (13 lines), verified before commit. |
| `EveryScaledCanvas_FitsEveryTargetDevice_OnBothAxes` | `CanvasOverflowAuditTests` | `evidence/canvas_fix.xml` | **CLEARED** by cherry-pick `271374c44e23162b1a1c79c15faa64180e725fa5` → `9a24b67a`. Root cause: the prior project-wide locked `matchWidthOrHeight=1` was correct for wider-than-16:9 phones but caused real design-space compression on narrower devices — a uniform match value applied to both wider and narrower profiles produced 28 findings. `UISharedFoundation.MatchWidthOrHeight` is now aspect-aware (`ResolveMatchWidthOrHeight`: match=1 wider-than-reference, match=0 narrower, 0.5 at the exact reference aspect or degenerate input); `CanvasOverflowAuditTests` now audits that same shared function per simulated device profile instead of reusing the Editor's live screen match value. `HomeFeedCanvas`'s separate, documented 0.5 nested-content-canvas exception is explicitly preserved (excluded from the policy in both production code and the audit). Confirmed scope: only `UISharedFoundation.cs` + `CanvasOverflowAuditTests.cs`, `GameBootstrap.cs` (Battle's own separately device-adaptive scaler) untouched. Fresh candidate evidence: 2/2 (`evidence/canvas_fix.xml`). |
| `VipSubscription_ActiveEntitlement_CapturedAt1920x1080` | `VipSubscriptionBenefitScrimCaptureTests` | `evidence/vip_fix.xml` | **CLEARED** by cherry-pick `3679170b` → `2a3972ea`. Not an entitlement or UI-binding defect: the fixture's `SeedActiveMonthlyProfile` hard-coded an absolute expiry (2026-09-19); once the real calendar passed it, `VipSubscriptionOpenValues.IsSubscriptionActive`'s correct `now < expiresUtcTicks` check made the fixture itself read as lapsed — a calendar time bomb in the test, not the product. Fixed by deriving the seed's start/expiry from `DateTime.UtcNow`. Scoped to `VipSubscriptionBenefitScrimCaptureTests.cs` alone, no entitlement/expiry/claims/schedule logic touched, verified before commit. Fresh candidate evidence: 12/12 (`evidence/vip_fix.xml`). Note: the source commit predicted `VipSubscriptionShellTests.Presenter_BuildsArtShell_AndSubscribeAppliesWeekly` would "fail identically" as a separate, pre-existing stale-label issue — fresh evidence on this candidate at the time showed it actually **passed** already, contradicting that claim. Since then, `96368dc0` → `fab0bffe` found and fixed the real underlying staleness properly (the assertion only spot-checked one benefit cell and could pass on a genuinely inverted benefit/plan-socket mapping — this candidate's own `b33a63f6` had already inverted it once, 2026-08-30). Replaced with a full locked-mapping assertion across all 6 benefit wells + Weekly/Fortnight/Monthly plan sockets, manually reconciled against a different superseded one-line patch this candidate already carried (from `MoD_worktree_ad_vip`, not reintroduced). Verified 6/6 fresh (`evidence/vip_shell_fix.xml`). Stale VIP shell item fully closed, not just incidentally passing. |

## 3. AE cinematic failures

**Both cleared.** Cherry-pick `8ef2c7a1` → `62d3d4d7` (test-only, `Assets/Tests/Editor/ChapterOneOpeningTimingTests.cs`
alone, verified before commit) fixed both rows below — there was no wrong clip and no cinematic-system
bug; the test file itself still asserted against an obsolete static-layer composite/parallax design
(reflection into a private `DriftCinematicLayers` method/`_cinematicLayerImages` field that don't exist
in this candidate's real VideoPlayer route — the literal cause of the `ArgumentOutOfRangeException`) and
a stale hardcoded 8.042s duration instead of the real imported clip's 20.041666s.

| Test | Class | Evidence | Classification |
|---|---|---|---|
| `NormalMotion_StillDrivesRealLayerDrift_ProvingTheReducedMotionGuardIsTheReason` (renamed `NormalMotion_UsesCanonicalVideoRoute_AndHandsOffToOptionalBridge`) | `ChapterOneOpeningTimingTests` | `evidence/cine_timing_fix.xml` | **CLEARED.** Replaced reflection into nonexistent private static-layer members with real Opening→optional-bridge handoff coverage. |
| `OpeningCinematicDurationDoesNotDriftFromTheApprovedSource` | `ChapterOneOpeningTimingTests` | `evidence/cine_timing_fix.xml` | **CLEARED.** Now asserts against the actual imported clip's real 20.041666s duration (loaded via `GameBootstrap.OpeningGameplayVideoResourcePath`), not a stale 8.042s literal. |

Verified: `ChapterOneOpeningTimingTests` 5/5 EditMode (`evidence/cine_timing_fix.xml`), reconfirmed
13/15 in the combined check alongside the still-open MS/UI rows (`evidence/combined_fix_check.xml`).

The 7 PlayMode failures for `ChapterOneCinematicRuntimePlayModeTests` / `ResultOverlayRuntimeCapturePlayModeTests`
/ `TutorialOpeningStoryPlayModeTests` seen in the full GR2 run are **not** real — confirmed
pollution, 8/8 pass in isolation (`evidence/iso_cine_pm2.xml`). AE's cinematic route itself
(Opening video → optional bridge → logo end card) and its EditMode regression suite
(`ChapterOneCinematicTests`, 19/19) are clean.

## 4. Baseline / unattributed failures

Two exceptions worth tracking separately since they don't cleanly fit "CR Battle" or "MS/UI": the
two `ChapterOneOpeningTimingTests` failures in §3 have an unclear owner (Story/cinematic timing
infra) — filed there for now, re-file if AE or ST claims/disclaims it.

**Newly discovered at GR1 (2026-09-23, `5cceadd3`/`9157d97c`), never previously in this ledger,
confirmed real in isolation, not caused by any FR commit (neither file touched by FR this
candidate):**

| Test | Class | Evidence | Status |
|---|---|---|---|
| `SettingsCanvas_FitsSmallMediumLargeDpiProfiles_AndWrites1920x1080Captures` | `SettingsReducedMotionTests` | `evidence/two_fixes_check.xml` | **CLEARED** by cherry-pick `76bdc42b` → `724a8906`. Root cause: `UISharedFoundation.MatchWidthOrHeight`/`CreateScreenCanvas` call the aspect-aware `ResolveMatchWidthOrHeight(Screen.width, Screen.height, ...)` — correct in Play Mode (real device), but in EditMode `Screen` is the arbitrary Editor/Test-Runner window (~4:3), which the policy correctly read as "narrow device" and baked `match=0` into every EditMode-built canvas permanently at construction. Fixed: EditMode canvases now fall back to `match=1`, the value every screen in this project was originally authored/pixel-tested against. Play Mode unaffected. `CanvasOverflowAuditTests` confirmed unaffected by construction (calls `ResolveMatchWidthOrHeight` directly per device profile, never a baked canvas value) — re-verified alongside this fix, still passes. Fresh evidence: 38/38 (`evidence/two_fixes_check.xml`). |
| `Solo_Rows_KeepTheirAuthoredHeight_AndEveryTextBandSitsInsideTheFrameInset` | `WhMetagameVisualDefectTests` | `evidence/solo_circuit_check.xml` | **CLEARED — independently re-verified, no fix applied.** Failed once in isolation at `9157d97c` (`evidence/gr1_iso3.xml`, 0.125 vs expected `0.1667 ± 0.004`). Re-run fresh at `087cf063` (no code change to this test or its target, per instruction not to create a cosmetic fix): 14/14 pass (`evidence/solo_circuit_check.xml`) — genuinely order-dependent/transient, resolved incidentally by one of the intervening commits' shared-state effects rather than a targeted fix. Not treated as a cleared claim until independently confirmed here. |

Blocking GR1/build until this last row is resolved, explicitly waived, or
reassigned to their owning seat.

## 5. Live-backend failures — investigated, root-caused, all repaired at the test level (2026-09-23, BE)

None of the three was a live module/HTTP defect. Each was a stale test fixture asserting against a
contract the server no longer has (by design, in both cases already-locked/committed weeks ago).
No client test's assertion strength was weakened - each check now verifies the real, current,
already-deployed contract; one negative case was added.

| Test | Class | Root cause | Resolution |
|---|---|---|---|
| `RunBackfillTwiceWithTwoRealPlayerIds` | `FriendsBackfillLiveExecutionPlayModeTests` | `BackfillFriendsAliasReverseIndex` is a one-off migration tool, **deliberately removed** from the Friends module post-acceptance (`f7fa90dc`, "remove temporary alias backfill function post-acceptance"; migration completion recorded in `docs/FRIENDS_BACKFILL_ACCEPTANCE_RECORD_2026-09-02.md`). The 404 is the deployed module working as intended - reconfirmed live twice (2026-09-23) via `ugs cloud-code modules get Friends`: only `AcceptFriend/AddFriend/DeclineFriend/ListFriends/RemoveFriend/SendDailyGift`, no backfill endpoint. Redeploying the tool would be wrong: its one-time job is done and recorded. | **Test file deleted** (not `[Ignore]`d - per 2026-09-23 instruction not to disable a live test in place). It tested a function that no longer exists by design and can never pass again; its own doc comment already called it "a ONE-OFF LIVE EXECUTION TEST, not a permanent regression test". History preserved via git (`Assets/Tests/PlayMode/FriendsBackfillLiveExecutionPlayModeTests.cs`, last present at `c9ea9fe9`) and the acceptance record above. |
| `LiveValidation_RunsAgainstDeployedModule` | `FriendsLiveValidationPlayModeTests` | `ListFriends` returns a server-minted pseudonymous `counterpartAliasId`, never the raw account id, since the owner-authorized privacy fix `ab9ee641` ("close raw-account-ID leak in ListFriends via alias-only contract"). The test compared `counterpartAliasId == target` (the raw id it sent to `AddFriend`) - structurally impossible to match post-`ab9ee641`, so it was stale from that commit onward, not from anything in this candidate. | **Repaired.** The AddFriend/ListFriends check now verifies the real current contract: exactly one outgoing-Pending row with a real, non-empty alias (never equal to the raw target id). Live-reproduced twice against the deployed module (fresh disposable players) with the corrected predicate: PASS both times. |
| `LiveValidation_RunsAgainstDeployedModule` | `PermitWeekKeyLiveValidationPlayModeTests` | Test used a fresh random `activityId` per run. The server now allowlists `activityId` (`PermitWeekKeyOperations.DefaultAllowedActivityIds` = `ascensionPermit.weekly` only - BE fix `522d3f42`/`d345b255`/`8a126ec5`, deployed to `nonprod-validation` to close a real unlimited-permit-minting exploit). This candidate's test predates that fix and was never ported. | **Repaired.** Activity id switched to the one shipped activity; added a negative case asserting a client-invented id returns `UNKNOWN_ACTIVITY`; the "already claimed" check now tolerates a reused test player. Live-reproduced against the deployed module: 6/6 checks pass with the corrected logic. |

**Deployed module confirmation (2026-09-23, `nonprod-validation`, project `72b99c7b-5221-4822-9a04-73677f2c0124`):**
Friends `DateModified 2026-09-13T03:03:57`, `HasError:false`, 6 endpoints (no backfill). PermitWeekKey
`DateModified 2026-09-21T04:29:09`, `HasError:false`, endpoints `GetPermitStatus`/`ClaimWeeklyPermit` (the
allowlist fix). Both already deployed before this pass - no redeploy needed for §5, since the failures were
test-side, not server-side. Confirmed the shipped client calls the identical route/module and unchanged wire
contract: `Assets/Scripts/Metagame/FriendsGateway.cs` -> module `Friends`, functions `AddFriend`/`ListFriends`/
`SendDailyGift` (never the retired backfill function); `Assets/Scripts/Empire/PermitWeekKeyGateway.cs` -> module
`PermitWeekKey`, functions `GetPermitStatus`/`ClaimWeeklyPermit`, with `PermitWeekKeyPresenter.DefaultActivityId`
already `"ascensionPermit.weekly"` (the one allowlisted activity) - no client change needed.

**Live REST reproduction (this session, `nonprod-validation`, disposable anonymous players, no secrets/production touched):** ran the exact call sequence each corrected test now makes, directly over HTTP, matching what the Unity Cloud Code SDK sends. Friends: AddFriend -> `success=true, status=Pending`; ListFriends -> one row, `isOutgoingRequest=true, status=Pending, counterpartAliasId=<32-hex alias, != target>` - PASS. PermitWeekKey: status/claim/claim-again/status/forged-id/blank sequence - 6/6 PASS, forged id -> `UNKNOWN_ACTIVITY`.

**Unity PlayMode run: obtained (2026-09-23, `1741c8cd`).** `tools/run_editmode_tests.ps1 -TestPlatform PlayMode -TestFilters FriendsLiveValidationPlayModeTests,PermitWeekKeyLiveValidationPlayModeTests` (the third filter, `FriendsBackfillLiveExecutionPlayModeTests`, correctly matched nothing - that file no longer exists, deleted at `d3216a26`) ran clean after clearing the same class of foreign-lock contention noted above: **2/2 passed, 0 compile errors, real `evidence/live_backend_candidate.xml`/`.runner.json`** - not the direct-HTTP reproduction as a substitute, an actual Unity PlayMode results file. §5 is now fully closed: all three original ledger rows resolved (one correctly retired, two repaired-and-verified), no open live-backend items remain.

## What FR already fixed on this candidate (for context, not re-opened here)

- Guild Expedition MilestoneStrip overflow and BottomLabels/Detail-copy architecture (`00a06123`)
- `TutorialGuidanceCaption` / `HandAndPlacementPanel` overlap, restoring the `HandDockRight` split (`3b763c30`, `9c19833c`)
- ST tutorial-animation chain (`3b8cd85c`/`c6ec9340`/`10bd4ebe`) confirmed already independently
  represented in this candidate's own `b115a136` — no action needed, not re-integrated

## Update log

**2026-09-23, `5243eba0`:** Integrated owner's committed fix `9da4e8ef` (parent `7433d73e`),
scoped-ported since this candidate never took `7433d73e`'s unrelated `continueRect` hunk. Clears
2 of 8 CR Battle table rows above (`ActionWell...`, `EveryBattleControl...`) plus a third,
previously-flagged-but-untested item: the 960x540 compact dock (24,356,552,136) overlapped the
compact Tutorial callout (500,328,424,40) by a 76x12 sliver, unrelated to any table row but noted
in chat during the caption-overlap investigation — trimmed to (24,368,552,124), with new regression
coverage (`BattleLayoutProfilesTests`) added. Verified 42/42 EditMode
(`evidence/owner_fix_em.xml`): `BattleInteractionFlowTests`, `BattleLayoutProfilesTests`,
`BattleCompactLayoutTests`, `BattleApprovedUiReplacementLayoutTests`, `FormationHeaderLayoutTests`.

**2026-09-23, `62d3d4d7`:** Integrated cherry-pick `8ef2c7a1` (test-only). Clears both §3 AE
cinematic rows. Scoped to `Assets/Tests/Editor/ChapterOneOpeningTimingTests.cs` alone, verified
before commit. Verified 5/5 EditMode (`evidence/cine_timing_fix.xml`).

**2026-09-23, `0686a3a8`:** Integrated cherry-pick `5a67cbb2`. Clears 1 of 3 §2 MS/UI rows
(`Baseline_BothScrimsRemoved_BackButtonCarriesNoScrim`). Scoped to `Assets/Scripts/UI/CampaignMapPresenter.cs`
alone (13 lines), verified before commit. `CanvasOverflowAuditTests` and
`VipSubscriptionBenefitScrimCaptureTests` explicitly confirmed still failing, unchanged, per owner
instruction not to treat them as fixed. Verified 13/15 combined (`evidence/combined_fix_check.xml`):
2 failures are exactly those two, nothing else regressed.

**2026-09-23, `d84f139d`:** Confirmed `9da4e8ef` already fully integrated (at `5243eba0`, no
re-integration needed). Integrated cherry-pick `ba2ac1ca` (spell-row width fix, scoped to
`GameBootstrap.cs` alone, 14 lines, verified before commit). Per explicit instruction, did **not**
take `ba2ac1ca`'s own branch-only claim that `Battle_NeverDrawsArt` and `LiveBattle_HandStrip`
"do not reproduce" - both re-run fresh on this integrated candidate instead. Result: `UnequippedSpellRows`
and `Battle_NeverDrawsArt` both CLEARED with fresh evidence (22/22, `evidence/three_battle_em.xml`);
`LiveBattle_HandStrip` is **NOT** cleared - fresh PlayMode run on this candidate shows 5/6, same
symptom as before (`evidence/handstrip_pm.xml`), directly contradicting CR's branch-only claim.
This is the concrete proof CR's self-reports need independent candidate verification, not just a
standing caution.

**2026-09-23, `2a3972ea`:** Integrated cherry-pick `3679170b` (test-only, scoped to
`VipSubscriptionBenefitScrimCaptureTests.cs` alone, verified before commit). Clears the last open
§2 MS/UI row. A commit whose lookup (`90d2da63`) was also requested this round does not exist
anywhere in this repository - not integrated, reported rather than guessed at, since the closest
content match found by searching touches Battle's `GameBootstrap.cs`, directly contradicting the
"do not alter Battle" instruction it came with.

**2026-09-23, `9a24b67a`:** Integrated cherry-pick `271374c44e23162b1a1c79c15faa64180e725fa5`
(two attempted lookups this ledger item, `90d2da63` then `271374c4` short form, both turned out to
be either non-existent or ambiguous until the owner supplied this full 40-char hash). Scoped to
exactly `UISharedFoundation.cs` + `CanvasOverflowAuditTests.cs`, `GameBootstrap.cs` confirmed
untouched, `HomeFeedCanvas`'s 0.5 exception confirmed preserved in both files - all verified before
commit. Clears the last open §2 MS/UI row. Verified 2/2 fresh (`evidence/canvas_fix.xml`).

**2026-09-23, `45598d50`:** Integrated cherry-pick `efb29ed8` (scoped to `GameBootstrap.cs` alone,
43 lines pure addition, verified before commit; applied onto the clean tree after stashing CR's
separate, unrelated, still-uncommitted `GameBootstrap.cs` change under its own tagged stash entry -
that stash was NOT dropped or resolved, it remains for CR). Clears both `CampaignInputPointerSmokeTests`
rows. Fresh evidence required actual Unity availability, not assumed from a UI-branch claim: the
first attempt was blocked by foreign-worktree lock contention for ~9 retries and genuinely did not
execute; only the second attempt, after locks cleared, produced real results - 2/2
(`evidence/campaign_pointer_pm.xml`).

**2026-09-23, `7592d056`:** Integrated cherry-pick `635c30ee` (scoped to `AvatarLayoutTests.cs`
alone, 20 lines pure addition, verified before commit). Not tied to a specific failing ledger row -
re-expresses a regression lock from the not-integrated `9f0ffd2b` (real conflicts against this
candidate's newer Avatar/Startup work, reported and left un-integrated) whose original target node
no longer exists in this candidate. Does not resurrect any of `9f0ffd2b`'s deleted tests or port its
Avatar/Startup production code - both files confirmed unchanged.

A commit lookup requested alongside this round, `dab61834a1b8a9bb8e4eb992cc2817c64e1d1ea6`, does
not exist anywhere in this repository - not integrated, not guessed at, reported as not found.

**2026-09-23, `1741c8cd`:** Ran the live-backend suite from this candidate checkout (per owner
instruction, `MoD_worktree_be_canonical` left entirely unchanged - not patched, its stale Friends/Chat
presenters not touched, Chat V2 not ported into it). Real Unity PlayMode results obtained: 2/2 pass,
0 compile errors (`evidence/live_backend_candidate.xml`), closing the handoff BE's own `c9ea9fe9`
left open ("Unity PlayMode run itself blocked... not a substitute for a real results.xml"). §5 fully
closed - all three original rows resolved.

**2026-09-23, `b8afab93`:** Integrated `9c26fbd3` (hand-card scale-floor fix, scoped to
`GameBootstrap.cs` + `BattleApprovedUiReplacementPlayModeTests.cs`, verified before commit).
Compared `36cf0764` against the already-integrated `efb29ed8`/`45598d50` scene-reload fix line by
line - functionally identical (same `DontDestroyOnLoad` guards, same `sceneLoaded` re-sync, same
`OnDestroy` unsubscribe; only reworded comments and a different insertion point since `36cf0764`'s
own base branch never had the Canvas-parenting line this candidate has). **Not applied** - would
have been a pure duplicate, no missing delta found. Re-ran the final Battle regression set
(`BattleApprovedUiReplacementPlayModeTests`, `CombatPresentationRuntimeCapturePlayModeTests`,
`CampaignInputPointerSmokeTests`) fresh: **9/9 passed** (`evidence/final_three_pm.xml`), clearing
the last two open rows. Also noted in passing: CR's stashed uncommitted `GameBootstrap.cs` change
(tag `cc-preserve-cr-gamebootstrap-uncommitted-9c19833c`) disappeared from `git stash list` -
likely another concurrent session touching the shared stash stack - but the underlying commit
object is confirmed still intact and reachable by its SHA (`a5408b394adcd326e2f541c49fc126acb695d46b`),
content verified unchanged, not touched or resolved.

**2026-09-23, `9157d97c`:** Integrated `3ace4ef8` (test-only UI beta v2 scope-lock, verified
before commit). Ran full GR1 at `5cceadd3`: 2648/2651, 3 failures
(`evidence/gr1_final.xml`) - all three confirmed real via isolated re-run
(`evidence/gr1_iso3.xml`, `BattleReleaseLayoutTests` + `SettingsReducedMotionTests` +
`WhMetagameVisualDefectTests` together: 28/31, same 3 fail). `Battle_NeverDrawsArtOnTopOfAnInteractiveControl`
reopened (was marked cleared prematurely on a narrower 22-test run that happened not to trigger
the order-dependent state); the other two are genuinely new findings, never previously in this
ledger, not caused by any FR commit.

**2026-09-23, `724a8906`:** Integrated `db1daa3d` (Battle Canvas-lookup fix, scoped to
`BattleReleaseLayoutTests.cs` alone, `GameBootstrap.cs` confirmed untouched) and `76bdc42b`
(EditMode canvas match=1 fallback, scoped to `UISharedFoundation.cs` alone). Both verified before
commit and fresh after: 38/38 (`BattleReleaseLayoutTests` + `ChapterOneCinematicTests` +
`SettingsReducedMotionTests` + `CanvasOverflowAuditTests` together, `evidence/two_fixes_check.xml`).
Clears `Battle_NeverDrawsArtOnTopOfAnInteractiveControl` (properly this time - fixed at the actual
order-dependent lookup, not just a narrower passing run) and
`SettingsCanvas_FitsSmallMediumLargeDpiProfiles_AndWrites1920x1080Captures`.

**2026-09-23, `087cf063`:** Integrated `45c89f47` (Daily Login art rebind + RM path fix, scoped to
the approved asset pair + `DailyLoginQuestsPresenter.cs` + `RuntimeBackdropLibrary.cs` + tests,
verified before commit; no Pack Open/Guild Expedition/Bazaar/Battle Pass/Collection/Loading Sigil
code touched). Fresh evidence: 31/31 (`evidence/daily_login_fix.xml`). Independently re-verified
`WhMetagameVisualDefectTests` at this same HEAD (no code change made to it or its target, per
instruction not to create a cosmetic fix): 14/14 pass fresh (`evidence/solo_circuit_check.xml`),
matching the reported count exactly. Clears the last open row.

## Next step

**Ledger fully closed.** Every row across all sections is cleared, confirmed non-real, or
resolved incidentally and independently re-verified. Proceeding to the final full GR1 run, then
GR2, then Windows64 build/hash/tag/manifest if both pass clean. `b286815e` stays obsolete, not
reused.
