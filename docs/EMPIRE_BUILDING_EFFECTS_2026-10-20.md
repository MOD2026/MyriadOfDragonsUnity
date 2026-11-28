# Empire building effects: promised vs applied (MT-28 item 3, 2026-10-20)

Report only. Nothing was edited for this table. Sources: `EmpireBuildingRoster.cs` (the roster's Phase-1 text),
`EmpireBuildingDetailCopy.cs` (what the player reads), `EmpireInterlockRules.cs`, `EmpireChapterPanel.cs`, `SavedDecks.cs`,
and a search of `Assets/Scripts` for any rule that reads each level.

## What the code reads

* Every laddered building's level has ONE real effect: it is a prerequisite in the Castle interlock table (Castle target
  level N needs a named building at level N-1: Academy at 2, 7, 15, 23, 30; Quarry at 3, 8, 17, 24; Storage at 4, 9, 18, 25;
  Embassy at 5, 10, 19, 26; Training Grounds at 12, 20, 27; Tree of Knowledge at 13, 21, 28; Prison at 14, 22, 29; Barracks at 6, 11, 16).
* Castle, Barracks and Gate levels have the extra effects below.
* No code adds a cap, a passive income, a time reduction or an unlock from the Storage, Quarry, Training Grounds, Academy,
  Embassy or Prison level.

## Table

| Building | Roster promise (design text) | Player copy today | What the code applies | Verdict |
|---|---|---|---|---|
| Castle | progression spine, capacity milestones | roster text | gates Barracks and Gate upgrades; interlock rotation | applied |
| Barracks | deck slots, Resource regen, replenishment at milestone levels | roster text | deck slots (`DeckSlotsForBarracksLevel`); regen/replenishment not verified here | applied (deck slots); rest to check |
| Gate | world-map defence, protected-loot floor | "Opens Campaign chapters. Raid defence needs online services." | campaign chapter gate only | copy matches code |
| Storage | Gold/Materials capacity, production pauses at cap | "Raises this building's level. It has no other effect yet." | none: there is no cap on Gold or Materials anywhere | promise removed from copy (CR-79/CR-248); the effect is NOT applied |
| Quarry | sole passive Materials producer | same no-effect line | none: Materials come only from campaign, expedition, circuit and daily login; no passive producer exists | promise removed from copy; NOT applied |
| Training Grounds | upgrades soldiers/cards via Collection/Evolution rules | same no-effect line | none: Evolution is not gated by this level | promise removed; NOT applied |
| Academy | personal research, codex, recipes | same no-effect line | none beyond the interlock | promise removed; NOT applied |
| Embassy | construction help: charges per day and minutes per charge by level (locked 6-band curve) | "Structure progression active." plus an offline note | the curve exists (`EmpireEmbassyHelp`) but no construction timer calls it | promise removed; NOT applied |
| Tree of Knowledge | Evolution/XP home, grandfathered access | no-effect line | Evolution stays open to everyone; level read only by the interlock | copy matches code |
| Prison | captive/sacrifice placeholder | "Structure progression active. Capture systems unavailable until online services ship." | none | copy matches code (wording: replace "unavailable", see below) |
| Guild Hall | entry point, flat | "Supports Embassy interlock progression. Guild functions coming later." | opens the guild entry | wording: "coming later" |

Player-facing promise today: none of Storage, Quarry, Training Grounds, Academy or Embassy promises an effect (CR-79, CR-248). The roster
strings still hold the design text but `FormatPurposeLine` does not show them.

## Proposal

1. **Copy only, no economy change (I can do this now, on your yes or without it since it removes words):** replace the remaining
   "unavailable" and "coming later" wording on the Prison, Embassy and Guild Hall lines with neutral text, and keep the
   no-effect line for the rest.
2. **Economy-changing lines (wait for your yes):**
   * Storage cap: a Materials/Gold cap would throttle the faucet; the simulation (WORLD_GUILD_ECONOMY_SIM) shows Materials are the
     progression cliff, so a cap needs its own simulation first. Recommendation: stay cosmetic until after beta.
   * Quarry passive Materials: a new faucet on top of the measured one. Recommendation: stay cosmetic; decide with the simulation.
   * Embassy construction help: a time reduction on every upgrade. Personal stand-in is possible (charges/day on the player's own timers) but
     changes upgrade pacing. Recommendation: stay cosmetic until guild help ships.
   * Training Grounds and Academy effects: no rule exists to apply; they need a design decision, not code.

No economy line will be edited without your yes.

## Decision (owner, MT-35, 2026-10-20)

The five effects (Storage cap, Quarry passive Materials, Training Grounds upgrades, Academy research, Embassy help) stay COSMETIC until after the beta.
Nothing else was removed. The Prison, Embassy and Guild Hall lines now carry neutral text (no "unavailable", no "coming later"), copy only.
