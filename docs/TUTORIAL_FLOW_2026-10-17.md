# Tutorial flow, as built vs BS's draft (CR-203, 2026-10-17)

Read from: `GameBootstrap.StartApprovedTutorialBattle` and its `TutorialStep` machine, `GuidedTutorial/GuidedTutorialFlow.cs` and `GuidedTutorialOverlay.cs`, `TutorialCalloutView`, the Campaign onboarding caption (`RefreshCampaignGuidanceCaption` / `RefreshCampaignGuidanceOverlay`), `HomePagePresenter.OnStartTutorialClicked`, `SettingsPresenter` (REPLAY TUTORIAL), `TutorialEncounterWinTests`. Tests NOT RUN (owner order 2026-10-06). **No Tutorial3DV1 visuals are bound; they wait for your confirmation of the flow below.**

## 1. What exists today

There are two separate pieces, and only one of them is wired in.

**A. The scripted tutorial battle (live).** Home START TUTORIAL -> opening Story -> `StartApprovedTutorialBattle`. It is a fixed encounter on the real Battle screen, driven by `TutorialStep` (8 steps). Level-1 economy (cap 20, Turn-1 12, 200 HP); the player's squad is fixed to three cards (Warrior, Novice Knight, Goblin Caster); the enemy is a fixed 3-card board (Cleric, Zombified Captain, Giant Worms) with a tuned 40 HP and the Balanced archetype, seated by `SimpleAIOpponent.TakeTurn`. It makes no server call, records no stage first-clear reward and spends no Stamina (`IsTutorialMatch`). Completion writes `tutorial_battle_complete` to `seenChapters`.

| # | Built step (`TutorialStep`) | What the player does | Caption as built |
|---|---|---|---|
| 1 | `CardCost` | Only Warrior is tappable | "Cards cost Energy to play. Tap Warrior to select it." |
| 2 | `FrontLane` | Only the Front lane is tappable | "Front grants +1 ATK. Tap the Front lane to place Warrior there." |
| 3 | `MiddleLane` | Novice Knight, then Middle | "... Middle grants +1 HP. Tap Novice Knight, then the Middle lane." |
| 4 | `BackLane` | Goblin Caster, then Back | "Back: +2 Energy per living card each clash. Tap Goblin Caster, then the Back lane." |
| 5 | `BeginBattle` | Only START BATTLE is tappable | "Your formation is ready. Tap Start Battle." |
| 6 | `FirstCombatResult` | The first clash has resolved; the numbers are shown; Continue | "Clash N resolved - your Health x/y. Watch the impact, then tap Continue." |
| 7 | `SpellLesson` | Firestorm is the only spell; one enemy lane is a legal target | "Spells spend Energy. Tap Firestorm, then the highlighted enemy lane." |
| 8 | `Finish` | Continue advances real clashes to a real, engine-resolved victory | "<spell outcome> Tap Continue to finish the battle." |

The coach is `TutorialCalloutView` (Arcane guide bust, one bubble with a tail, a soft ring on the target). Every other control is blocked by the tutorial blocker while a step is active.

**B. The `GuidedTutorial` route (logic and overlay exist, NOT bound to any screen).** `GuidedTutorialFlow` (ordered steps, intended-action gate, validate-before-advance, skip, replay), `GuidedTutorialOverlay`, `TutorialAnchors` and `TutorialAdapters` for Home, Campaign, Deck Builder, Formation and Result. `TutorialRoute.Build` defines: Stage 1-1 -> Launch -> Deck Confirm (skipped if a deck exists) -> Auto Formation -> Start Battle. Nothing in production calls `TutorialRoute` or `TutorialAdapters`; only `GuidedTutorialTests` and a few hook tests use them. So the "choose a stage, launch, deck, formation" lesson is not taught today.

**C. The Campaign onboarding caption (live, not a tutorial step machine).** For a normal Campaign stage 1-1 the Battle screen shows a guidance line: Formation with nothing placed: "Tap a hand card, then a lane slot. AUTO FORMATION fills a basic lineup."; once a lane is occupied: "Front +1 Attack, Middle +1 Health, Back is safest. Tap Start Battle."; in Combat: "Combat is automatic. Cast a ready spell below."; it hides on the Result.

**D. REPLAY TUTORIAL (live).** Settings -> ABOUT -> `Btn_ReplayTutorial` calls Home's `OnStartTutorialClicked` (Story -> the approved tutorial battle). It keeps all progression and claimed rewards, and `StartApprovedTutorialBattle` always resets to step 1 and re-arms the one-shot Story consumer, so it works from any profile, including the review-build demo profile. The review build keeps the entry (it is not trimmed by `ReviewBuild`).

## 2. BS's draft against the game, with the wording corrected to our game

Terms: the button that locks the formation is **START BATTLE** in the tutorial and Campaign flow (the Auto-Battle confirm is **CONFIRM**; use the label the screen shows, never "Commit"). The currency that pays for cards in Formation is **Resource** (Turn-1 12 of 20); **Energy** pays for spells and builds up +18 a clash (+2 per living Back-lane unit), cap 100. The AI deploys by itself when the battle starts.

| BS step | Our wording | Exists today? |
|---|---|---|
| 1. Landing Continue | "Continue" on the Startup / Landing screen (the review build says "Continue (Review Build)") | Yes (Startup soft landing). Not taught by the tutorial; it is the entry. |
| 2. Tap Castle | Tap the Castle on the Empire map | **No.** The built tutorial starts from Home's START TUTORIAL and goes straight into the battle; nothing points at the Castle. |
| 3. Tap Campaign | Tap Campaign (Home nav) | **No** in the live route. Defined in the unbound `GuidedTutorial` route only as the Stage 1-1 / Launch steps. |
| 4. Choose stage 1-1 | "Choose Stage 1-1", then "Tap Launch" | **Unbound.** Exists only in `TutorialRoute` (`stage_1_1`, `launch`). |
| 5. Place cards in the 3x3 lanes | Front +1 ATK, Middle +1 HP, Back +2 Energy per living unit a clash; place Warrior, Novice Knight, Goblin Caster | **Yes**, steps 1-4 above, with the lane rules in the captions. A first-time player places three cards (the board is 3 lanes x 3 slots; the tutorial fills one slot per lane). |
| 6. CONFIRM | "Tap Start Battle" (Formation) | **Yes** (step 5, `BeginBattle`). The Auto-Battle button is labelled CONFIRM and is a different control; do not call the formation button CONFIRM. |
| 7. Watch the clashes | "Clash N resolved ... tap Continue"; clashes are automatic | **Yes** (step 6, `FirstCombatResult`; the "Combat is automatic" caption). |
| 8. At clash 4 reinforce once | "At clash 4 (and 8) a reinforcement window opens: spend leftover Resource to deploy a card" | **No.** The tutorial battle is won in about two clashes, so the 4 / 8 reinforcement windows never open. Needs a scripted encounter that reaches clash 4, or a separate lesson in the first Campaign stage. |
| 9. Read the result | Result screen: reward tiles, the wins-to-next-bonus strip and the level-up popup (CR-199) | **Partly.** The tutorial result shows "Victory. The first threat has been driven back." with one button; reward tiles and the progress strip are suppressed for a tutorial match (no progression effect). |
| 10. Adjust a card / next stage | Result buttons Retry / Next Stage / Campaign Map; Deck Builder to adjust a card | **No** as a lesson. The buttons exist; the tutorial ends on Home after its single button. |
| (added) Spell-cast step | "Spells spend Energy. Tap Firestorm, then the highlighted enemy lane." | **Yes** (step 7, `SpellLesson`). It is already in the built flow; BS's draft lacks it. |

## 3. Proposed final flow (for your confirmation)

1. Landing: Continue. 2. Home: START TUTORIAL (Story). 3. Place Warrior -> Front, Novice Knight -> Middle, Goblin Caster -> Back (built). 4. Start Battle (built). 5. First clash resolved, Continue (built). 6. Cast Firestorm on the highlighted lane (built). 7. Finish: Continue to the victory (built). 8. **New:** after the result, point at Campaign -> Stage 1-1 -> Launch (bind the existing `GuidedTutorial` route with `TutorialAdapters`; no new logic). 9. **New:** in that first real stage, one hint at the clash-4 window: "Spend your leftover Resource: deploy a card now" (only if a reinforcement window opens). 10. Result: read the strip, Continue; then "adjust a card" = open the Deck Builder once.

Steps 8-10 are the gaps. Nothing is bound until you confirm.

## 4. Replay Tutorial

Already present and verified by reading: Settings -> ABOUT -> REPLAY TUTORIAL restarts from step 1 on a fresh tutorial state (fixed squad, fixed enemy, level-1 economy) and leaves progression, claimed rewards and Gems untouched, including with the demo profile. Covered by `PlayableFrontierAndReplayTutorialTests`.
