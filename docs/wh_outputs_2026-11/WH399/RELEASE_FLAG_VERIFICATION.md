# WH-399 verification note

- `ReleaseFlags.ClosedTestSandboxEnabled`: PROVEN from `Assets/Resources/Config/release_flags.json` (`closed_test_sandbox: true`) and the property in `Assets/Scripts/Metagame/ReleaseFlags.cs:119-120`.
- `Module.Telemetry`: PROVEN disabled by default in the shipped closed-test config (`telemetry: false`) and gated by `ReleaseFlags.ModuleEnabled` in `Assets/Scripts/Metagame/ReleaseFlags.cs:138-139`.
- Android release path: `Assets/Editor/AndroidReleaseBuild.cs:109-110,167` builds the non-development AAB and adds `ENABLE_UNITY_CLOUD_DIAGNOSTICS` and `MOD_CLOUD_SAVE`, not `MOD_DEMO_DATA`. The release builder does not override release_flags.json.
- Funnel consent gate: `Assets/Scripts/Metagame/FunnelTelemetry.cs:172-173`; analytics is allowed only when saved consent has analytics=true (`Assets/Scripts/Account/ConsentState.cs:79-91`).
- Still unverified: the final generated AAB's packaged resource and Play Console SDK/data-safety inventory; inspect the built AAB and release manifest before publication.
