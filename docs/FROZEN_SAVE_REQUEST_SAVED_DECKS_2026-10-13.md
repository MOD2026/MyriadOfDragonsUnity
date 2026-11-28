# Frozen-save change request: saved decks (additive) - 2026-10-13

Status: REQUEST, not approved. PlayerProfile.cs is FROZEN (CLAUDE.md): shape changes need the human to coordinate both seats.
Owner request (2026-10-13): "player should be able to store more than 1 deck" and a recommended deck.

Current: `PlayerProfile.activeDeckCardIds` (List<string>) is the only deck (PlayerProfile.cs:110).
Proposed ADDITIVE shape: `public List<SavedDeck> savedDecks = new List<SavedDeck>();` with `SavedDeck { string name; List<string> cardIds; string deckId; }`; `activeDeckCardIds` stays the active deck (battle contract unchanged); an optional `activeSavedDeckId`. Number of slots from the Barracks/Avatar level table (BS-18 defines it); empty list = one implicit deck (no migration needed). Migration: SaveMigration adds the empty list; version bump only if the Save seat's policy requires it.
Not touched: MatchResult, BattleController.OnMatchCompleted, wallet, economy.
Needs: owner yes + Save seat (VS) to edit PlayerProfile/SaveMigration/SaveSystemTests; Metagame seat then builds the Deck UI (MS). Until approved the Deck UI keeps ONE deck and shows "Deck 2 (locked)" placeholders only in DEMO.

## Addendum (2026-10-13, D114): account-scoped local save
With email/Facebook login (BS-16) the device may see more than one account. BS requires: never load another account's progress because the device kept one file. Needs a per-account local save slot (SaveManager key/path derived from the account id; guest slot linked, not copied, when the guest links) and, for progress to follow the player to a new device, a Cloud Save sync (BE-11 designs the contract). Both touch FROZEN files (SaveManager.cs, SaveSystem.cs, SaveMigration.cs, PlayerProfile.cs): owner approval + Save-seat coordination required. Recommendation: approve the per-account slot (small, needed for login); decide Cloud Save after BE-11's design.

## Addendum 2026-10-14 (D310): building placement field, OWNER-APPROVED
Additive field: EmpireBuildingPlacement[] (max 11): buildingId (existing EmpireBuildingKind id), gridX, gridY (ints), orientation (reserved enum, always Default). NOT duplicated: level, construction state, cost. Migration: deterministic legacy layout for existing profiles; new profiles = bare land (Castle+Gate fixed). Owner approved 2026-10-14. VS implements in PlayerProfile/SaveMigration/SaveSystemTests; Metagame/Empire seats read it only.
