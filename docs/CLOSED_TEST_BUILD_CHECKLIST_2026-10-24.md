# Closed-test build gate checklist

Run in this order. No Unity run is part of the dry-run; the real gate runs only after CU supplies a green signed build.

| Order | Step | Room / owner | Evidence or action |
|---:|---|---|---|
| 1 | CU completes the release Android build and reports a green Unity compile/build, signed AAB path, and build HEAD. | CU | Do not use the measure or demo AAB. Preserve the build log and success marker. |
| 2 | Change the Android package ID in `ProjectSettings/ProjectSettings.asset` to `com.myriadofdragons`; verify the same ID is in the release constants and server configuration. | CU, then FR verifies | The current FR commit updates code/server/docs; CU owns the Unity ProjectSettings line while its Unity queue is active. |
| 3 | Create or use the owner’s upload keystore and configure Play App Signing. | OWNER | Owner creates `C:\Users\zihan\secrets\myriad-upload-keystore.jks`; no key, certificate secret, or password is sent to FR. |
| 4 | Produce the signed release AAB with the final package ID and monotonically valid version code. | CU | Record version code, SHA-256, HEAD, and output path. |
| 5 | Run `powershell -ExecutionPolicy Bypass -File tools/cc13_release_candidate.ps1 -ProjectPath <canonical>` against the signed release output after the script’s release path is configured. | FR | Gate checks target API 36, minSdk 26, ARM64-only, `appCategory=game`, Billing and notification packages, version code, AAB file length, and Play download size via `tools/cc13_play_size.ps1`. 16 KB native alignment is reported `NOT VERIFIED` until APKs are inspected with `zipalign`/`readelf`. |
| 6 | Review the gate output and resolve any FAIL before upload. | FR + CU | The gate must not silently continue past a stale package ID, wrong version code, missing package, or size-check failure. |
| 7 | Upload the signed AAB to Play Console → Testing → Closed testing → the Malaysia-only track → Create new release. | OWNER | Upload only the signed release AAB; never the measure/demo artifact. |
| 8 | Add release notes, review warnings, save, review release, and start rollout to closed testing. | OWNER | Owner confirms the final package ID, version code, signing status, country scope, and declarations. |
| 9 | Add the approved tester group, copy the opt-in link, and verify the first install/launch. | OWNER | Send FR the opt-in URL, tester count, version code, and redacted console status. |

## Dry-run command

This checks an existing AAB without starting Unity:

```powershell
powershell -ExecutionPolicy Bypass -File tools/cc13_release_candidate.ps1 `
  -ProjectPath C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity `
  -ExistingAab C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity\Builds\Android\measure\MyriadOfDragons_MEASURE.aab
```

The older measure artifact is expected to fail the package-ID check until CU updates ProjectSettings. It still reports AAB/file-size checks and explicitly reports native 16 KB alignment as `NOT VERIFIED`.
