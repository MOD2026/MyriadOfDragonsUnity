# Battle Ruleset Ownership — `BattleAttestationRuleset.Current`

**Owner:** CR (Battle). **Rule:** a combat-affecting change must never ship without a ruleset bump.
**Enforced by:** `BattleRulesetGuardTests` (EditMode, part of every Battle run) against a committed lock,
`Assets/Resources/Data/BattleRuleset/battle_ruleset_lock.json`. The lock tool refuses to rewrite the lock under an unchanged
ruleset, so the only way to make the gate green after a combat change is a bump.

## 1. What the string is

`Current = Family + "/r" + Revision`, today `MOS-1.1/battle-replay-0.7.1/r1`.

- **Family** (`MOS-1.1/battle-replay-0.7.1`) names the specification lineage: the transcript format and replay contract
  (`BATTLE-SEED-REPLAY-SPECIFICATION-0.7.1`). It changes only when that contract changes incompatibly; a different family is
  *never* compatible with this build (`RulesetCompatibility.FamilyMismatch`).
- **Revision** is a positive integer, canonical (no padding). It is the number that moves.

BE's row (`ctx.Rows.RulesetVersion`) is server-configured and compared by exact string equality. **Every bump must be paired,
in the same release, with BE's row update.** There is no repository copy of BE's value to keep in step: the release checklist owns that
handoff (§7).

## 2. When the revision increments

Increment `Revision` (and `Current`) in the same commit as **any** change to:

| Category | What counts | Detected by |
|---|---|---|
| **Card content** | any card's id, element, class, rarity, resource cost, attack or health (authored data or the stat rules in `Card.cs`) | `CardContent` fingerprint |
| **Spell table** | any spell's id, energy cost, cooldown, effect, magnitude, secondary magnitude or school — added, removed or retuned | `SpellTable` fingerprint |
| **Combat code** | any non-comment token change in the files listed in `BattleRulesetFingerprints.CombatCodePaths`: the controller, lane resolver, lane and unit state, card triggers and skills, the spell effects, reposition rules, spell affordability, the AI that drives mirrored enemy spells, and the replay runner / transcript / recorder | `CombatCode` fingerprint |
| **Lineage** | the transcript or replay contract itself changing incompatibly | new **Family**, `Revision` restarts at 1 |

It does **not** increment for: card names/art, spell names/descriptions, HUD/layout/motion/VFX/audio, cinematics, Save schema, economy
values outside the match (they arrive in the transcript as recorded match economy), or edits that only touch comments, whitespace,
line endings or a BOM (the code fingerprint normalises all of those away).

**False positives are accepted on purpose.** A pure refactor of a fingerprinted file changes the fingerprint and therefore needs a
bump. A bump is one integer and a lock regeneration; a missed bump is a silent mis-replay that strikes or absolves a real player. There
is no "behaviour-neutral" escape hatch.

## 3. How the three fingerprints are built

All three are SHA-256, lowercase hex, computed by pure functions in `BattleRulesetIdentity.cs` (no Unity objects), so the client, the
replay worker and the tests compute identical values.

- **Card content** — for every card, ordered by id (ordinal): `id|element|class|rarity|cost|attack|health`, after a `content\n` prefix.
  Names and art are excluded. (This is the same value the replay worker heartbeat calls `contentFingerprint`.)
- **Spell table** — for every spell in `AvatarSpell.CreatePhase1Catalog()`, ordered by id:
  `id|energyCost|cooldownTicks|effect|magnitude|secondaryMagnitude|school`, after `spells\n`. Name and description excluded.
- **Combat code** — the files in `CombatCodePaths`, ordered by path, each normalised by `NormalizeSource` then hashed as
  `path\nnormalisedText\n` after `code\n`. Normalisation removes `//` and `/* */` comments, a BOM, CR characters and collapses whitespace;
  string and character literals are preserved exactly (a `//` inside a string is code). Any number, operator or identifier change moves the hash.
  A missing listed file **throws** — a rename can never silently shrink the fingerprint.
- **Composite** — `SHA256("ruleset-identity\n" + ruleset + "\n" + cardContent + "\n" + spellTable + "\n" + combatCode)`: the one value a
  worker publishes and a client compares.

**No unlisted combat file.** `EveryCombatSourceFileInTheCombatFolders_IsEitherListedOrExplicitlyPresentationOnly` fails when a new `.cs` appears in
`Battle/`, `Cards/` or `AI/` that is neither fingerprinted nor named presentation/data-only in the test. Adding a combat file is therefore a
conscious, reviewed decision.

## 4. The gate and how to bump

1. Change combat content. `BattleRulesetGuardTests.TheLiveCombatContent_MatchesTheCommittedLock…` fails, naming
   `CARD_CONTENT_MISMATCH`, `SPELL_TABLE_MISMATCH` and/or `COMBAT_CODE_MISMATCH`.
2. Increment `BattleAttestationRuleset.Revision` and the matching literal in `Current` (a test asserts `Current == Family + "/r" + Revision`).
3. Run `Unity -batchmode -nographics -projectPath <proj> -executeMethod MyriadOfDragons.Editor.BattleRulesetLockTool.Regenerate`
   (or the **Myriad ▸ Battle ▸ Regenerate ruleset lock** menu). It writes the lock only if the ruleset moved; under an unchanged
   ruleset it **refuses (exit 3)** and says to bump first. `…Check` reports without writing.
4. Commit the code, the bump and the lock together; hand BE the new value for its row.

Demonstrated 2026-09-28: changing `LaneBattleResolver.AvatarDamageMultiplier` 4→5 with no bump failed the gate with
`COMBAT_CODE_MISMATCH`; reverting restored green.

## 5. How the replay worker and the client prove compatibility

Compatibility is **exact ruleset equality**, and the guard above is what makes that string mean something: equal string ⇒ equal
card content, spell table and combat code (as of the commit that shipped the revision).

| Side | Proof | Where |
|---|---|---|
| **Client** | ships the lock (a Resources TextAsset) and `BattleAttestationRuleset.Current`; before starting an attested mission it compares BE's server-issued ruleset with `BattleAttestationRuleset.Compare(serverRuleset)` and refuses anything but `Match` — `ThisBuildIsBehind` means "update the game", `ThisBuildIsAhead` means "server behind", `FamilyMismatch`/`Malformed` never proceed | `BattleAttestationRuleset.Compare` (implemented, tested) |
| **Replay worker** | must (a) start only when its pinned ruleset equals its own build's `Current`, (b) recompute the identity from its own tree and compare with the lock (`BattleRulesetIdentity.Diff`) and refuse to serve on any difference, (c) publish `ruleset` + the three fingerprints + `Composite()` in its heartbeat, (d) reject each request whose `rulesetVersion` is not exactly its pinned value (`409`) | (a)–(d) design + the identity API implemented here; **the worker code itself is on `cr/battle-attestation-adapter` and is not yet wired to `BattleRulesetIdentity`** |
| **Go-live preflight** | compares the worker's published identity with the shipped client's (`Diff` names the moved component) | `tools/cc10_headless_replay/preflight.py` extends to the three fingerprints once the worker publishes them |

Stated plainly: what is enforced today is the **guard and the client-side comparison**. The worker-side self-check and heartbeat fields are
specified here but are follow-up work in the worker branch; until they land, the worker's protection is the request-level exact ruleset
match plus its card-content fingerprint.

## 6. Limits

- The code fingerprint is a **source** hash of a fixed file list, taken at edit time by the tree that ships. It proves "this tree matches the
  lock", not "this binary was built from this tree"; the build pipeline must build from the committed commit.
- Content **outside** the listed folders that changes combat (for instance a new authoring pipeline feeding card stats) is not seen unless it
  changes the *resulting* card table or a listed file. New combat folders must be added to `CombatCodePaths` and to the folder scan test.
- Engine/version drift (a Unity upgrade changing float or RNG behaviour) is not fingerprinted; a Unity version change requires an explicit
  bump and a smoke replay.

## 7. Release checklist (Battle-owned items)

- [ ] `BattleRulesetGuardTests` green on the release commit.
- [ ] If `Current` changed since the last release: BE's `Rows.RulesetVersion` updated to the new exact string, in the same deployment.
- [ ] Replay worker built from the release commit and started with `-pinnedRuleset <Current>`.
- [ ] `preflight` run against the worker (ruleset and fingerprints).
