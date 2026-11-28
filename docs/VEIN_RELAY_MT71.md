# Vein Relay (MT-71)

Locked rules: register rows 2026-10-18 (BS-71) and 2026-10-21 (BS-90). Code: `Assets/Scripts/Frontier/VeinRelayRounds.cs` (rules and run, pure), `VeinRelayPlay.cs` (shapes, local limits, round driver), the play surface and the finish in `Cc10FrontierPresenter.cs`, the claim in `Assets/Scripts/Realm/GrantGateway.cs`. Tests: `VeinRelayRoundsTests`.

- 12 rounds in 30 s. A round is a 1.25 s cue (a beam to the Front / Middle / Back pedestal with its shape and name: diamond, circle, triangle) then a 1.25 s answer window. Three 220 px buttons; a tap during the cue is ignored.
- The cue sequence is the server's own `TargetLaneFor(seed, ruleset, sessionId, round)`, so the server replays what the player saw. A round left unanswered is submitted with a lane that is certainly wrong.
- Correct: green flash, sound, combo counter. Wrong: red flash, shake, sound. Reduced Motion drops the shake and the beam pulse only; timing and rules do not change.
- Pass 9 of 12. START costs 1 Stamina. Max 3 successful claims per UTC day. A pass claims 100 Gold + 30 Materials through the grant path (`IGrantGateway.ClaimVeinRelayAsync`, `GrantFlow`, receipt applied once). A fail starts the 10 minute cooldown. START shows these limits as a plain line, never an error.
- Offline or with no live server session, a local session with its own seed runs the same rules (id starts with `local-`; nothing is sent to the server). The review build uses `FakeGrantGateway`, which enforces the same 3-a-day cap.
- Release flag `vein_relay` is ON in `release_flags.json`.
- NOT BUILT HERE: the server route `VeinRelayClaim` (BE side; `UnityGrantGateway` calls it by that name, unconfirmed), and translations of the 16 new `veinrelay.*` strings (English fallback until a batch).
