# CC10 Deck Snapshot Hash — Canonical Contract

**Status:** CR-published, checked against BE commit `a5e17638`.
**Scope:** confirms/closes the "genuine remaining cross-team item" that commit explicitly flagged
("DeckSnapshotHash canonicalization... a genuine open cross-team question"). No production code
changed by this document — `MatchResult`, `BattleController`, `SaveSystem`, and `PlayerProfile` are
all untouched.

## Result: the hash algorithm is NOT mismatched

BE's `a5e17638` ports CR's pure core **verbatim, byte-identical** into
`CloudCode/CC10Frontier/AttestationCore/AttestationCoreTypes.cs` (confirmed by `git show`, not
merged/checked out — a literal copy of the same file CR published at `a23c8bce`). Its
`DeckSnapshotHash` is:

```csharp
public static string DeckSnapshotHash(IEnumerable<string> orderedCardIds) =>
    Sha256Hex("deck\n" + string.Join(",", orderedCardIds ?? Array.Empty<string>()));
```

identical to CR's own `AttestationHashing.DeckSnapshotHash` /
`BattleAttestationHasher.DeckSnapshotHash`. There is no algorithm mismatch and no transform is
needed at this boundary — unlike `EncounterSeed`, which BE's own `CC10Hashing.DeriveRngSeed`
comment already documents as needing a hex→int conversion, `DeckSnapshotHash` requires no such
mapping: BE hashes with exactly this same function inside
`HeadlessReplayBattleAttestationVerifier`.

## What BE's own commit correctly flagged as open — now resolved

BE's report is explicit that it never independently computes `DeckSnapshotHash`: "`AssignMission`'s
`DeckSnapshotHash` is accepted as-is, never computed by BE." The real open question was never the
formula — it was **what "orderedCardIds" means**: which order, which ids, and whether duplicates or
normalization apply. That contract did not exist in writing before this document. It is now:

### 1. Deck ordering

`orderedCardIds` is the **confirmed deck list order at the moment `StartMatch`/the attestation
recorder is invoked** — the same `List<Card>` a caller passes as `playerDeck` (e.g. the order
`PlayerProfile.activeDeckCardIds` was saved in). It is captured directly from that argument in
`BattleTranscriptRecorder`'s constructor (`PlayerDeckIds = playerDeck.Select(c => c.Id).ToList()`),
**before** `PlayerBattleState`'s own constructor shuffles its internal draw pile.

**It is NOT the in-match draw-pile order.** `PlayerBattleState.Shuffle(DrawPile)` runs on an
unseeded `System.Random` in production (`LaneState`/`PlayerBattleState`'s own comment: "Production
keeps an unseeded Random so each match still shuffles freshly") — that shuffle is deliberately
outside the three `MatchRngSeed`-derived streams (§2 of
`BATTLE-SEED-REPLAY-SPECIFICATION-0.7.1.md`) and is **not** replayed by re-shuffling: replay instead
sets the recorded opening hand directly (`BattleReplayRunner`'s `SetHand`). Hashing the shuffled
draw order would make `DeckSnapshotHash` non-reproducible from `PlayerProfile.activeDeckCardIds`
alone, which is exactly the failure this canonicalization prevents.

### 2. Card IDs

`Card.Id` strings, used **verbatim** — no case-folding, no trimming, no locale transform. Two ids
differing only by case or whitespace hash to different values, by design (an id is either the exact
saved value or a mismatch).

### 3. Duplicates

**Preserved, in position.** A card id that legitimately appears twice in a deck contributes two
entries to the comma-joined string, at their real positions. No deduplication and no sorting is
applied anywhere in this pipeline (confirmed: neither `BattleTranscriptRecorder` nor
`AttestationHashing.DeckSnapshotHash` sorts or dedupes its input).

### 4. Ruleset version

**Not part of this hash at all.** `RulesetVersion` is a separate bound field, checked independently
by both CR's `PureBattleAttestationVerifier`/`Cc10BattleAttestationVerifier` and BE's
`CheckAttestationAsync`. Mixing it into `DeckSnapshotHash` would conflate two independent tamper
checks (deck substitution vs. stale ruleset) into one signal; keeping them separate is intentional
and unchanged by this document.

### 5. Normalization / separator rules

- One literal ASCII prefix `"deck\n"` (4 characters, then `\n` — not `\r\n`, not a per-id newline).
- Ids joined with a single ASCII comma `,` — no space, no trailing comma, no trailing newline.
- An empty deck hashes `"deck\n"` with an empty joined segment (`string.Join` of an empty sequence
  is `""`) — never null, never a special-cased empty-deck string.
- The result is lowercase hex-64 SHA-256, exactly `BattleAttestationHasher`/`AttestationHashing`'s
  shared `Sha256Hex`.

## Reconciled against BE tip `d7616434` (2026-09-27)

BE's `d7616434` independently re-confirms this contract at the server-integration level (its own new
`VeinRelayOracleAndDeckHashTests.cs`, 6 deck-hash scenarios: correct hash accepted, reordered deck
rejected, in-position duplicates accepted/deduped-rejected, a shuffled-draw-pile-order hash rejected,
a post-battle-hand hash rejected, `rulesetVersion` bound and checked independently of the deck hash)
— the same scenarios this file's own tests already prove Battle-side. `AttestationCore/*.cs` (the
ported pure core) is byte-identical between `a5e17638` and `d7616434` (`git diff` is empty), and
nothing in `d7616434` changes `DeckSnapshotHash`, `rulesetVersion` binding, or any Battle-owned
transcript/lane format. **No Battle-side change is required.**

That commit's own `TargetLaneFor`/`MinigameLane` fix is unrelated: it is the Vein Relay minigame's
own lane enum (serialized as JSON string names, e.g. `"Front"`), a different subsystem from Battle's
`Lane`/`BattleReplayTranscript` numeric encoding. The two never share a type or a wire format, so
that fix carries no implication for Battle's own transcript serialization.

## Compatible mapping

None required. A `DeckSnapshotHash` computed by the real Battle client using the confirmed deck
order (per §1) and CR's existing `BattleAttestationHasher.DeckSnapshotHash` is accepted as-is by
BE's ported `AttestationHashing.DeckSnapshotHash` with zero transform — the same function, the same
bytes in, the same hash out. The remaining integration requirement is operational, not algorithmic:
whichever code path assigns a mission (`AssignMissionRequest.DeckSnapshotHash`) must compute it from
the player's **confirmed** deck order at that moment, not from any later shuffled or partially-played
state.
