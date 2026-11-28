# Revamp V2 approved art intake

This intake contains only artwork explicitly approved by Zihan on 2026-09-02. Legacy assets were not deleted or overwritten. Conditional, rejected, and reference-board images were not copied.

| Runtime resource path | Source artwork | Dimensions | SHA-256 | Approval |
|---|---|---:|---|---|
| `UI/RevampV2Approved/Home/home_v2` | `02_home.png` | 1672x941 | `1E8174118F8F66899DB83CD7FF732415233868DF7DCE99CECD31EB3D4B92B75E` | Zihan, 2026-09-02 |
| `UI/RevampV2Approved/Empire/empire_v2` | `Home_Empire_RevampV2_011/empire_revamp_v2_conditional.png` | 1672x941 | `B751236F780D8D99352475EFC3C8F2A315D30F4512B75CAC390065A4233E8F64` | Zihan, 2026-09-02 |
| `UI/FriendsV1/friends_roster_aligned_to_chat_v1_native_1920x1080_logo_removed_v3` | `Assets/Resources/UI/FriendsV1/friends_roster_aligned_to_chat_v1_native_1920x1080_logo_removed_v3.png` | 1920x1080 | `5317F065EF415FF848789C398FB3B973941AF6FD866F32C569ED6FC4F579F003` | Zihan, 2026-09-02 |
| `UI/SoloCircuitV1/solo_circuit_backdrop_landscape_v1` | existing project asset | landscape backdrop | `84B25E7FF7FDBB65FEA2578238FA290537351CE23FAEC5AD4711AF96D68AF18F` | Zihan, 2026-09-02 |

## Reconciliation note (UIUX-REVAMPV2-037)

The original intake was stale because it omitted the owner-approved Friends v3 asset and did not name its queued integration. The registry is authoritative: Friends v3 is the logo-free 1920×1080 file above; its binding commit `942cf371` is queued for LK integration and is not yet in rc9. The repository also contains the approved Solo Circuit asset; its binding is present in commit `73c2793433bf070ea852657b7b8104e089b2748c`. No other conditional or rejected asset belongs in this approved intake.

Next action: VS binds/records Home and Empire evidence; LK integrates the queued Friends binding; VE captures Friends and Solo Circuit on the next candidate.
