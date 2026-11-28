# Android release runbook

Project: Myriad of Dragons. Unity: `6000.5.6f1` (`0e0577a1a2ac`). These commands are recorded
as **RUN** only where this checkout has run the same command before; all other commands are
**UNTESTED**.

## Clean checkout and environment

```powershell
git status --short                         # RUN
git rev-parse HEAD                         # RUN
Get-Process Unity*,UnityPackageManager*    # RUN
```

Unity must be fully closed before the build. Do not delete a lock file. Use the project folder as
the working directory:

```powershell
Set-Location C:\path\to\MyriadOfDragonsUnity  # UNTESTED placeholder path
```

## Android release settings

The checked-in settings currently specify Android target API 36, minSdk 26, ARM64 only,
IL2CPP, and `androidAppCategory: 3` with `useAndroidAppCategory: 1`.

Owner must provide the upload keystore and final Play package/signing configuration. Do not put
keystore passwords or private keys in Git. With Play App Signing, upload the AAB signed by the
upload key; Google holds the app-signing key.

## Build commands

Release store AAB; this command has been run in this project, but the release-link gate can stop
it when required URLs are empty:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe' -batchmode `
  -projectPath (Get-Location) `
  -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildReleaseApk `
  -logFile artifacts\android_release.log  # RUN; no invented URLs
```

Measure-only AAB; this command has been run. It is not a store artifact:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe' -batchmode `
  -projectPath (Get-Location) `
  -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildMeasureAab `
  -logFile artifacts\measure_aab.log  # RUN
```

The only valid size is the AAB file length:

```powershell
Get-Item Builds\Android\measure\MyriadOfDragons_MEASURE.aab | Select-Object Length,LastWriteTime  # RUN
```

The Unity log's `summary.totalSize` is an uncompressed BuildReport value and must not be reported
as the Play AAB size.

## Smoke run

The repository smoke wrapper has been run before, but its current result depends on the build:

```powershell
powershell -ExecutionPolicy Bypass -File tools\cc13_build_smoke.ps1 -Tag release-check  # RUN
```

For a manually launched Windows review player:

```powershell
& .\Builds\Windows64Demo\MyriadOfDragons.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080  # RUN
```

Player log:
`C:\Users\zihan\AppData\LocalLow\DefaultCompany\Myriad of Dragons\Player.log`.

## Release gate checklist

Before submission, record target API 36, minSdk 26, ARM64, IL2CPP, package id, versionCode,
keystore/Play App Signing state, AAB file length, and smoke result. Confirm the release build does
not include `MOD_DEMO_DATA`, and that the release-link gate has owner-approved URLs.

## Static permission audit at this checkout

`Assets/Plugins/Android/AndroidManifest.xml` declares no `<uses-permission>` entries. The package
manifest does not include Unity IAP or Mobile Notifications. Therefore this static audit finds no
Android permissions requested by the checked-in custom manifest. A generated manifest must still
be inspected after adding optional packages; that is **UNTESTED** here.
