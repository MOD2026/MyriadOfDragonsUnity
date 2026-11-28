# Evolution (CR-102) vs replay and attestation: audit and proposal (CR-104, 2026-10-14)

Status: AUDIT + PROPOSAL ONLY. No file of the attestation stack, `Card.cs` or the ruleset lock was edited by CR-104, because the fix needs a transcript schema change, a ruleset revision bump and BE coordination (see section 4). The only additions are this note and `Assets/Tests/Editor/EvolutionReplayAgreementTests.cs` (written, NOT run).

## 1. Where decks and card stats enter the transcript
- `BattleTranscriptRecorder` ctor (`Assets/Scripts/Battle/Attestation/BattleTranscriptRecorder.cs`, the `PlayerDeckIds` / `EnemyDeckIds` lines): the transcript stores `playerDeck.Select(c => c.Id)` and the enemy equivalent. Card ids only; no Attack, Health, rarity or step.
- `BattleReplayTranscript` (`BattleReplayTranscript.cs`): `PlayerDeckIds`, `EnemyDeckIds`, `PlayerOpeningHandIds`, `EnemyOpeningHandIds` are `List<string>`; `Canonical()` and `Hash()` cover exactly those ids plus economy, seed, spells and actions.
- `BattleReplayRunner.Replay(t, controller, resolveCard)` (`BattleReplayRunner.cs`): rebuilds both decks with `resolveCard(id)`, i.e. whatever card the CALLER's resolver returns. The verifier passes the caller's resolver straight through (`BattleAttestationVerifier.cs:135`); the usual resolver is "the card database entry", which is the BASE card.
- `BattleAttestationDeckSnapshot` / `BattleAttestationHasher.DeckSnapshotHash`: ids only. Assignment-time hash and finished attestation both hash ids.
- `BattleReplayTranscriptSerializer` (14 fixed fields) and the pure mirror in `Core/` (`PureReplayTranscript`, `PureReplayTranscriptSerializer`, `PureBattleAttestationVerifier`, asmdef `MyriadOfDragons.Battle.AttestationCore`, no engine references) carry the same ids-only shape and must stay byte-compatible with the engine side (the cross-compat tests) and with BE.
- Production wiring: `BattleTranscriptRecorder`, `BattleReplayRunner` and `BattleAttestation.Create` have NO caller in `GameBootstrap` or any presenter. Only tests call them (grep over `Assets`). So no shipped match is recorded or attested today; the gap below is latent, not live.

## 2. What goes wrong with evolved cards
CR-102 fields a COPY of each step-3 card with +1 ATK or HP in the PLAYER deck only (`EvolutionStatBonus.ApplyToDeck` in `GameBootstrap`, before `StartMatch`).
- A live evolved match and a replay that resolves ids to base cards build different units, so the replayed `MatchResult` can differ: a legitimate win can replay to a loss (verdict Invalid), a losing claim could replay to a win.
- The transcript, its hash and the DeckSnapshotHash are identical for an evolved and a plain deck with the same ids, so nothing in the attestation tells the verifier that evolution was used. A verifier that resolves base cards would reject honest evolved matches; one that guessed steps from the player's save would have to trust data that is not part of the attested record.
- `BattleReplayRunner` resolves BOTH decks through one id-to-card function. A card id present in both decks cannot carry a side-specific step.
- Side effect already present (not a CR-104 change): `Assets/Scripts/Cards/Card.cs` is listed in `BattleRulesetFingerprints.CombatCodePaths`, and CR-102 added `Card.WithStatBonus` to it. `BattleRulesetGuardTests.TheLiveCombatContent_MatchesTheCommittedLock...` therefore reports COMBAT_CODE_MISMATCH until `BattleAttestationRuleset.Revision` is bumped and the lock regenerated (`docs/BATTLE_RULESET_OWNERSHIP_2026-09-28.md` section 2). That bump is required in any case, because evolution changes what a match computes.

## 3. Smallest additive change (PROPOSED, not applied)
1. `BattleReplayTranscript` gains `List<int> PlayerEvolutionSteps` (parallel to `PlayerDeckIds`; empty means every step is 0).
2. `Canonical()` appends one line `pevo=<csv>` ONLY when some step is non-zero, so every existing transcript keeps its exact bytes and hash.
3. `BattleTranscriptRecorder` ctor gets an optional `IReadOnlyList<int> playerEvolutionSteps` (default null) and stores it.
4. `BattleReplayRunner` applies `EvolutionStatBonus.Apply(card, steps[i])` to the player deck cards by index before `StartMatch`; enemy cards are never touched. Opening-hand rebuilding already looks cards up in the deck list, so it keeps working.
5. `BattleReplayTranscriptSerializer` writes an optional 15th field only when steps exist and reads it when present (the current `Split` limit is 14; legacy blobs stay valid). `PureReplayTranscript` and `PureReplayTranscriptSerializer` get the identical field and canonical line; `PureBattleAttestationVerifier` is untouched except that it hashes the new canonical text.
6. Binding: `DeckSnapshotHash` stays ids-only (assignment-time hash is unchanged). BE must check the transcript's steps against the player's evolution record from its own save before accepting; the steps are claimed inputs, like the deck ids, and replay proves only that the claimed units produce the claimed result.
7. Tests (EditMode): the five in `EvolutionReplayAgreementTests.cs` already pin the agreement without a schema change (replay with a step-aware resolver equals live; steps 0-2 unchanged; enemy untouched; deterministic); the Gap test must be inverted once the field exists, plus new round-trip and hash tests for the serializer and the pure mirror.

## 4. Why this was not applied here (needs a decision first)
- It changes the transcript schema shared with BE's `AttestationCore` mirror and the serializer wire format (point 5).
- It edits four files in `BattleRulesetFingerprints.CombatCodePaths` (runner, transcript, serializer, recorder), so it forces a ruleset revision bump (r1 to r2) and a regenerated `battle_ruleset_lock.json`, paired in the same release with BE's `RulesetVersion` row. CR-102's `Card.cs` edit already forces that bump.
- Needed from the owner / VS / BE: (a) approve ruleset r2; (b) BE accepts the optional `pevo` transcript field and checks it against the save; (c) whether to land the bump + lock regeneration with the transcript change in one commit (recommended) or hold CR-102 until then.

## 5. Not verified
No test was run (CR-104 rules). The new tests have only been compiled. Whether any shipped surface will start recording matches (nothing does today) is a separate integration step. The exact BE behaviour for an unknown extra transcript field is unknown to this seat.
