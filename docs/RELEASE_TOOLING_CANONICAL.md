# Release tooling on the canonical beta line

Documentation only. No game source, asset or release-candidate behavior is touched.

## Lines and pins

| Item | Value |
|---|---|
| Source line | `codex/canonical-integration-2026-09-20` at `9fe124ed` (canonical HEAD when this was written; committed 2 hours earlier, unchanged while rebuilding) |
| Tooling branch | `lk/canonical-release-tooling-001`: canonical `9fe124ed` + one tooling commit (the seven paths below) |
| Tooling source | `lk/release-packaging-tool` at `b17057c9` (doc) / `9c71fd19` (manifest runner-status) |
| Hardened runner blob | `16ce968c` (`tools/run_editmode_tests.ps1`; canonical had the old `47f247eb`) |
| Manifest tool blob | `package_release_manifest.ps1` from `9c71fd19` (new on canonical) |
| Common base of the two lines | `b33a63f6` |

The two lines diverged (canonical 157 commits at `9fe124ed`, tooling lane 164). They were NOT merged. Only
the tooling files below were ported, byte-for-byte from the tooling lane.

## Branch relationship

- The tooling branch is exactly one commit on canonical `9fe124ed`, so while canonical is still at that
  commit it is a plain fast-forward: canonical -> tooling branch. Canonical's game branch itself has not been
  moved by this work.
- History of the port: first built on `8aa44900`, then rebuilt on `51c3c15c`, `2234fe4d`, `6c5cf008`, and
  finally `9fe124ed`, each time after canonical moved. None of the commits canonical gained in between touch
  the tooling paths (checked for `6c5cf008..9fe124ed`: 34 commits, 0 overlap).
- If canonical moves again before the fast-forward, rebuild the tooling commit on the new HEAD (the seven
  tooling paths do not overlap game files) rather than merging.

## Known environment issue: antivirus deletes the hardened runner

On the development machine, Reason Security (ReasonLabs EPP, `rsEngineSvc`) flags `tools/run_editmode_tests.ps1`
as `Risk.Powershell.Script.Gen.D!YST` (source FILE_ON_ACCESS, remediation OBJECT_DELETED) the moment it is
written, in any folder, in both its LF form (SHA1 `93ada1ba...`) and its CRLF working-tree form (SHA1
`d423a611...`). It is a generic heuristic, not Bitdefender (whose quarantine database stays empty). Bitdefender
exceptions have no effect; the fix is a Reason exclusion for each checkout's `tools\` folder, or a file/hash
allow. Symptom before that: `git checkout` or a merge reports success or "unable to stat just-written file", then
the file is gone and `git status` shows it deleted. The git object store keeps blob `16ce968c` intact.
- If canonical moves again before the fast-forward, rebuild the tooling commit on the new HEAD (the seven
  tooling paths do not overlap game files) rather than merging.

## Ported

- `tools/run_editmode_tests.ps1` (hardened runner, lineage `de31acc7` -> `5033729b`)
- `tools/tests/fake_unity.cmd`, `fake_unity.ps1`, `test_run_editmode_tests.ps1` (fake-Unity integration harness)
- `tools/package_release_manifest.ps1` (release manifest incl. `runnerStatus`)
- `.gitignore`: adds `*.runner.json` and `runner_status.json` (runner status files are machine-local)

## Not ported (canonical keeps its own versions)

Canonical and the tooling lane each added different versions of these since the common base. They are left
exactly as canonical has them; the manifest tool runs against canonical's `CandidateAcceptanceLib.ps1`:

`CandidateAcceptanceLib.ps1`, `validate_release_candidate.ps1`, `run_release_capture.ps1`,
`generate_candidate_acceptance_report.ps1`, `generate_candidate_dashboard_summary.ps1`, `capture_native_window.ps1`.

Reconciling them is a separate decision.

## What the manifest records

`powershell -File tools/package_release_manifest.ps1 -CandidateRoot <checkout> -OutDir <outside> -ExpectedHead <canonical sha> ...`

- Canonical commit: `git.head`, `git.headMatches` (against `-ExpectedHead`), branch, tags, tracked dirt.
- Runner status (from `<results>.runner.json` / `runner_status.json` next to `-TestResultsXml`, or `-RunnerStatus`):
  `runnerStatus.verdict`, `runnerExitCode`, `unityExitCode`, `executionState` (executed / not-executed),
  `executed`, `passed`, `failed`, `skipped`, `refused` + `refusalExitCode` (10), `blockers`, `reason`, `sha256`.
- Test counts also come from the results XML (`testResults`); a status that contradicts it is a finding.
- Any verdict other than PASSED is a finding (manifest INVALID). No status file: manifest unchanged,
  `runnerStatus.present = false`. The tool never runs the runner.

## Runner verdict exit codes

0 PASSED, 1 TESTS_FAILED, 3 RESULTS_INVALID, 5 COMPILE_OR_BATCH_ABORT, 6 LOCK_STARVED,
7 UNITY_LICENSING_FAILURE, 8 UNITY_EXIT_INCONSISTENT, 9 UNITY_LAUNCH_FAILED, 10 PREFLIGHT_REFUSED
(was 1 in the old runner), 124 TIMEOUT_OR_STALL. Callers that treated 1 as "refused" must be updated.

## Verified when this was prepared

- Manifest self-test 60/60 against canonical's own `CandidateAcceptanceLib.ps1` (scratch copy).
- Runner self-test 54/54 and fake-Unity integration 34/34 (identical runner blob `16ce968c`).
- Not yet run: a real Unity smoke from a canonical checkout carrying this commit.
