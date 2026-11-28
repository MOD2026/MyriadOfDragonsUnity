# Per-account local save slot (VS-A) - 2026-10-13

Authority: handover D137 (owner approved A before login ships; B after), `docs/PROGRESS_SYNC_CONTRACT_2026-10-13.md` sections 5 and 7, the account-scoped addendum in `docs/FROZEN_SAVE_REQUEST_SAVED_DECKS_2026-10-13.md`, BS-22.
Status: implemented, compiled standalone, **tests written and NOT RUN (owner stop order 2026-10-06; run only with the owner's permission)**. No Cloud Save sync, no endpoint, no UI.

## Behaviour
- Slots live under `<persistentDataPath>/slots/<key>/player_profile.json`; `<key>` = SHA-256 of `mod-slot-v1\n{environment}\n{accountId}`. A different environment is a different slot. The account id must be the stable authenticated id (`[A-Za-z0-9._-]`, max 128); emails and tokens are rejected, never hashed.
- The legacy guest file `player_profile.json` is never moved, renamed or rewritten by this code. Guest stays the default when no pointer exists.
- `active_slot.json` is the active pointer; `account_links.json` records which slots exist and what became of the guest save (Unclaimed / Claimed / Declined); `slot_journal.json` exists only mid-operation.
- `ActivateForAccount`: existing slot -> switch. No slot + unclaimed guest progress -> `NeedsGuestLinkConfirmation` (nothing changes). Existing slot + unclaimed guest progress -> `Conflict` (nothing changes, nothing is merged). Otherwise a new empty slot.
- `ConfirmLinkGuest` is the one-time migration (guest bytes copied into the new slot, guest file kept); it refuses when the account already has a slot. `DeclineLinkStartFresh` creates an empty slot and marks the guest Declined. `ResolveConflict(UseAccountSlot | KeepGuest)` never merges.
- Link/create order: journal, slot profile, slot meta (last), index (the association), pointer (the switch), journal cleared. Recovery at the next resolve rolls forward when the index already holds the slot and rolls back otherwise; the guest file is never at risk at any boundary.
- Delete: journal, pointer to guest, index entry removed, slot directory removed, journal cleared; always rolls forward. The guest file is untouched; the deleted account's in-memory profile is discarded, not saved.
- Corruption: a bad profile is quarantined inside its slot (existing behaviour); a bad pointer/index/journal is renamed `.corrupt-<stamp>` (index is rebuilt from slots that prove themselves); unknown or mismatched slot directories are moved to `slots/_quarantine/`, never loaded, never deleted.
- In-memory: every switch flushes the old profile, writes the pointer, drops the cached profile and raises `SaveManager.ActiveProfileChanged`. `SaveSystem.Save` refuses a profile that was loaded from a different slot than the active one, so a stale reference held by a presenter cannot write into the new account's slot.

## Files
`Assets/Scripts/Save/AccountSaveSlots.cs` (new), `Assets/Scripts/Save/SaveSystem.cs` (SavePath routing, slot-owner guard, flush/clear hooks), `Assets/Scripts/Data/SaveManager.cs` (thin facade + event), `Assets/Tests/Editor/AccountSaveSlotTests.cs` (new). `PlayerProfile.cs` and `SaveMigration.cs` were not needed and are unchanged.

## Integration still required (not in this change)
- The auth/sign-in code must call `SaveManager.ActivateAccount(playerId, environmentName)` before any presenter reads progress, handle `NeedsGuestLinkConfirmation` / `Conflict` with player-facing flows, and call `SignOutToGuest` / `DeleteAccountSlot` on sign-out / account deletion.
- Anything that caches a `PlayerProfile` (for example `GameBootstrap._profile`) must subscribe to `ActiveProfileChanged` and re-read `SaveManager.SaveData`.

## Decisions for the owner
1. **Boot before sign-in:** the persisted pointer selects the last active slot at boot, before the current identity is known. The contract says not to guess when offline; this loads the previous account's own slot, never another account's, but shows it until sign-in confirms. Require verified identity first, or accept?
2. **Guest disposition is permanent:** once the guest save is Claimed or Declined it is not offered to a later account, even if the player kept playing as guest afterwards.
3. **Account deletion keeps the guest file** (and its Claimed state), as the contract requires.
4. The environment name is supplied by the caller; nothing in the client sets one today.
