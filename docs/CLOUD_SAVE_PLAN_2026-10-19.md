# Cloud save plan (MT-17, CC13, 2026-10-19)

Gap: BETA_GAP_REGISTER_2026-10-18 "Save and cloud sync: local only". Status here: **service + tests built (compile only, NOT RUN); package and server contract not added.**

## 1. What exists
| Piece | Fact (checked in code) |
|---|---|
| Profile | `SaveSystem` writes `player_profile.json` atomically (temp + swap) into the active slot directory. `SaveManager` is a thin facade. `SaveSystem.CurrentProfile` has a public setter; `Deserialize(json, out status)` runs migration. |
| Slots | `AccountSaveSlots`: a guest slot plus one slot per account id and environment, with link / decline / conflict (guest vs account) and a journal. This is **local** isolation only; it is not sync. |
| Side files | `stage_stars.json`, `achievements.json` live in `SaveSystem.RootDirectory` (NOT per slot). `consent.json`, `purchase_ledger.json` live in `Application.persistentDataPath` (NOT per slot). Read from disk each time (no cache). |
| Package | `Packages/manifest.json` has Authentication 3.7.3, CloudCode 2.10.4, Core 1.18.0, Cloud Diagnostics. **`com.unity.services.cloudsave` is NOT installed.** |
| Server | No Cloud Save contract exists. `CloudCode/Account` is deletion/export only. |

Gap found: the side files are shared by every local slot. Signing in as account B on a device that held account A's stars/achievements shows A's stars under B, and a sync would upload them to B. Owner of those files (CR/Battle) must move them under the active slot directory (`AccountSaveSlots.ActiveDirectory()` is internal; needs a public accessor from the FROZEN-file seat). Until then sync is only safe for the guest and for the first account on a device.

## 2. Cheapest safe design (built)
`Assets/Scripts/Account/`: `CloudSaveModels.cs`, `CloudSaveService.cs`, `CloudSaveProviders.cs`; tests in `CloudSaveServiceTests.cs`.
- **Snapshot** = the synced files + SHA-256 content hash + monotonic `counter` + device id + saved time + a cosmetic summary (level, gold, chapter, last played). One JSON document.
- **Synced set** (`CloudSaveService.SyncedFiles`): `player_profile.json`, `stage_stars.json`, `achievements.json`. **`consent.json` and `purchase_ledger.json` are deliberately excluded** (section 5). Flip by editing the array if the owner disagrees.
- **Bookkeeping** in its own file `cloud_sync_<slot>.json` (device id, local counter, last-agreed hash and cloud counter, last synced, last attempt, dirty flag). No PlayerProfile change.
- **Conflict rule** (three-way against the last agreed hash): only this device changed: upload; only the cloud changed: download (a copy of local goes to `cloud_backup/<ticks>/` first); both changed, or two unrelated histories: **Conflict, the player chooses; nothing is overwritten and no upload happens while the choice is open**. A pristine device with no sync history downloads without asking. Counter: each upload uses `max(ancestor, cloud)+1`, so it only goes up; the gateway put is optimistic (`expectedCounter` must equal the stored counter, else Conflict) so last-write-wins can never silently clobber a newer cloud write.
- **Limits**: 1,000,000 bytes total (client guard; NOT VERIFIED against Unity Cloud Save item limits); over the limit: `TooLarge`, no network call.
- **Throttle**: Tick at most once per 120 s; **app pause** and **Sync now** skip the throttle. Throttled ticks make no network call.
- **Offline queue**: a failed get/put sets `dirty`; the snapshot is rebuilt from the files on the next sync, so no payload is queued.
- **Gateway**: `ICloudSaveGateway` (get / put with expected counter). `FakeCloudSave` (review build + tests, enforces the counter and size), `DisabledCloudSave` (no package: everything reports Unavailable, nothing breaks), `UnityCloudSaveGateway` behind `#if MOD_CLOUD_SAVE` (never compiled here; one JSON string under key `save_snapshot`, the Cloud Save write lock is the concurrency check).

## 3. Screens (see section 7 for status)
Settings row "Cloud save: Last synced 3 min ago" + "Sync now"; conflict screen (this device / cloud, each side's level, chapter, gold, last played); Returning Player flow offers "Load my progress" when the cloud holds a save and this device is pristine (shows what it would replace).

## 4. What PlayerProfile needs (FROZEN: not edited)
**Nothing is required.** Everything uses new side files and the JSON the profile already writes (`level`, `gold`, `unlockedStageIds`). Nice-to-have, additive, for the owner of the frozen seat to decide:
- `long lastPlayedUtcTicks` (the "last played" shown for this device is today the time this device's content was last seen to change, which is close but not the same).
- `int highestChapter` (chapter is today derived from the highest `N` in `unlockedStageIds`).
- A public accessor for the active slot directory (see the gap in section 1).

## 5. Security: cosmetic vs authoritative
Principle: **the client uploads what it has; the server decides what counts.** A cloud snapshot is client-written, so anything in it can be forged.
| Data | Class | Rule |
|---|---|---|
| `level`, `gold` shown on the choice screen | cosmetic | display only |
| Profile progress (stages, decks, cards) | client-trusted (single-player progress) | same trust as the local file today; no extra risk from sync |
| `gems` and any purchased entitlement | **server-authoritative** | A restored `gems` value is NOT trusted. Superseded by MT-18: PAID Gems live in the server wallet (`GemsWallet`, BE-39) and are never read from a snapshot. The snapshot's `gems` is the FREE bucket (client-trusted, like the local file today); paid Gems are read back from the server after a download. |
| `purchase_ledger.json` | **excluded** | It is the device's crash-recovery journal for receipts. Uploading it would let a forged ledger fake "already granted" and restoring it could hide an unsent receipt. Purchases are rebuilt on a new device by the store Restore + the server's `ValidateAndGrantPurchase`, never from the snapshot. |
| `consent.json` | **excluded** | Consent is per device and region (EEA/UK/BR/KR rules); a new device asks again. |
| `vip*` fields in the profile | server-authoritative | BE should re-derive from its subscription record; client value is a display cache. |

## 6. What FR must add
1. `com.unity.services.cloudsave` (latest stable 3.x) to `Packages/manifest.json`; keep Authentication/Core.
2. Define `MOD_CLOUD_SAVE` for the release build; add `Unity.Services.CloudSave` to the Runtime asmdef references.
3. Compile `UnityCloudSaveGateway` (written blind against the package API, NOT VERIFIED) and wire it in `CloudSaveServices` (section 7) instead of `FakeCloudSave`/`DisabledCloudSave`.
4. Enable Cloud Save in the Unity Dashboard for the project (owner action).

## 7. Built so far / status
Built and compile-checked: models, service, providers, tests. UI: see the report; presenters and the hook are added in a following commit.

## 8. NOT VERIFIED
Everything (no tests run, no capture of the new screens yet, `UnityCloudSaveGateway` never compiled, Cloud Save limits unchecked, whole-profile apply refreshing live presenters unchecked, stale `StageStars`/`AchievementFlags` readers after a download unchecked).

## 9. What BE must add
1. Server-held Gems balance returned to the client (an `IWalletBalanceSync` implementation, e.g. `GetWalletBalance` in the Monetization module): after any snapshot apply the client takes this, not the snapshot's `gems`.
2. Strip or ignore `gems`, `vip*` and any currency in an uploaded snapshot when the server is also asked to serve it (a Cloud Code `ValidateSnapshot` step), or store them only in server-only data.
3. Account deletion (`RequestAccountDeletion`) must delete the `save_snapshot` key and backups (it already lists Cloud Save records).
4. Optionally a server-side counter check mirroring the client's optimistic rule, and a per-account size cap equal to the client guard.
