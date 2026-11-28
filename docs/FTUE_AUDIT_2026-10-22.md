# First-10-minutes audit (CR-420), 2026-10-22

Method: `Assets/Tests/Editor/FtueCaptureTests.cs` (`MockProofCapture.FtueWalk`, EditMode) walks a **brand-new profile** (empty save folder, nothing answered) through the real presenters in the real order and captures every step at 1920x1080 into `artifacts/ftue_captures/NN_name.png` with a text dump (`NN_name.txt`: every visible string and enabled button), `findings.txt` and `timeline.txt`. Re-run: `tools/with_unity_lock.ps1 -Who CR -Short -Work <worktree> -Cmd "powershell -File tools/run_editmode_tests.ps1 -TestFilter MockProofCapture.FtueWalk ..."`.
Honest limits: this is EditMode with no frame loop. Times below are ESTIMATES (a calm first-time reader), not measurements. Layout findings use the harness's own layer check. Nothing here replaces the owner's eyes on the PNGs.

## Step by step

| # | Step (canvas) | What the player sees | Est. time | Dead end / jargon / wording |
|---|---|---|---|---|
| 1 | Language | **There is no language pick screen.** The language is the device language (`StringTable.DeviceCode()`: fr, de, es-419, pt-BR, ja, ko, id, it, nl, pl, ru, tr, th, vi, zh-Hans), everything else English; changing it is Settings > Language. | 0 s | Not a bug; a player whose device language is unsupported cannot choose until Settings. |
| 2 | Privacy choices (`ConsentPresenter`) | "YOUR PRIVACY CHOICES", short body, ACCEPT / DECLINE / MANAGE / PRIVACY POLICY. | 5-10 s | None. Clear, a way forward on every button. |
| 3 | Landing (`StartupSoftLandingPresenter`) | Key art, MYRIAD OF DRAGONS, "Welcome. Tap Continue to enter your Empire.", CONTINUE, terms line with a checkbox, "Progress is saved on this device only." | 5 s | Jargon: "Empire" is unexplained here but readable. The terms checkbox is unticked: whether CONTINUE needs it is a question for MT (the walk presses CONTINUE directly). |
| 4 | Welcome / login (`LoginWelcomePresenter`) | "WELCOME / SIGN IN TO CONTINUE", CONTINUE WITH GOOGLE, PLAY AS GUEST, footer terms. | 5-10 s | None. Guest is one tap. |
| 5 | Age (`LoginCreateAccountPresenter`, provider path only; a guest is never asked) | "CREATE ACCOUNT / TELL US A LITTLE ABOUT YOURSELF", date of birth MM / YYYY, terms checkbox, CREATE ACCOUNT (disabled until the box is ticked), BACK. | 20-30 s | The disabled button gives no hint why; the checkbox label is the only cue. Minor. |
| 6 | Home first view (`HomePagePresenter`) | Commander, Avatar L1, Gold 1,000, Gems 150, Stamina 100/100, rail Quests / Shop / Chat / Empire / Vanguard, four pillars (STORY, CARDS, EMPIRE, ACTIVITIES), a chat panel. | 10-20 s | **Wording: the chat panel reads "Chat is offline.", a tab reads "SOON" and a note "Private messages open later."** These are "not available" messages on the very first Home. Suggest hiding the Friends/PM tab and showing no offline line until Chat exists (owner: MT/UI). Jargon: "Vanguard" (rail), "Avatar L1" unexplained. |
| 7 | Tutorial story (`StoryOverlayPresenter`, sequence `intro_prologue`) | Starts automatically on a first run; the harness confirms the sequence id. **The overlay canvas could not be captured** (EditMode finishes it within the call), so its text and pacing are NOT audited here. | ? | Not verified. |
| 8 | First battle (guided tutorial battle, `StartApprovedTutorialBattle`) | Battle board, hint "Cards cost Energy to play. Tap Warrior to select it.", "Pick the Warrior", SKIP TUTORIAL, spells row with costs (30/25/40/60 COST), "Clash 0/12", CONFIRM. | 60-120 s | Jargon in play: **Energy, Clash, Lane, Resource**. The first hint explains Energy; "Clash 0/12" is never explained before it is needed. SKIP TUTORIAL is offered at once (good). |
| 9 | First result / reward | The harness resolves the match, but the result overlay did not come up in this EditMode walk (phase stayed `Formation`, because a tutorial battle waits for the guided taps). **Not captured.** | ? | Not verified. |
| 10 | First Empire visit (`EmpirePresenter` Home) | Captured after the CR-423 fix: `artifacts/ftue_captures/09_empire.png` (the step now completes). | 15-30 s | First run of this step threw (waterfall sprite, fixed in 08cd9be4). |
| 11 | First Shop visit (`ShopPresenter`) | SHOP & SUPPLIES, tabs FEATURED / CARD PACKS / SUPPLIES, four cache cards: SIGIL 150, SCOUT 800, WARBAND 1650, LEGION 4000, "Select a product, then press BUY.". | 20 s | **Jargon: SIGIL, SCOUT, WARBAND, LEGION** are only names; nothing on the screen says what a Sigil or a Warband cache is or which one a beginner should buy (the odds are one tap deeper). A new player has 150 Gems: only the SIGIL is affordable and nothing points at it. |

## Time to fun (estimate)

First interactive moment: the Landing CONTINUE at about 20-30 s; first real input (tapping the Warrior in the tutorial battle) at about 1.5-3 minutes after the opening story, which this walk could not time. The path to the first battle has no dead end that this walk could find: every step had an enabled button (`DEAD END` would be in `findings.txt`; none was written).

## Dead ends and blockers found

- **Blocking bug found and fixed:** the Empire step threw `ArgumentException: Could not create sprite (1023, 481, 341, 192) from a 1024x673 texture` (a new player's first Empire visit would have hit this in any build with the MT-119 caps). Root cause and fix: CR-423, commit 08cd9be4 (importer caps for the waterfall sheet and the Vein Relay lane atlases; `TextureCropContractTests`).
- **Not a bug (harness artefact):** "No complete 10-card deck saved" appeared only because the first harness called a normal battle on a bare profile. The real first battle is the guided tutorial battle, which gives the player its own cards.
- No other blocker found.

## Unexplained jargon, by screen

Landing: Empire. Home: Avatar, Vanguard. Battle: Energy, Clash (`Clash 0/12`), Lane, Resource, Spells and their costs. Shop: Sigil, Scout, Warband, Legion (cache names), Gems vs Gold. Settings/others not walked.

## Anything that says "unavailable / not available / DEMO"

None of those exact words on the walked screens. Nearest: Home chat "Chat is offline.", "SOON", "Private messages open later." (screen 6). The placeholder-word scan (`not available|unavailable|demo|coming soon|placeholder|lorem|todo|n/a`) found nothing else.

## Fixes made and items by owning room

- Fixed (mine/CR-423): Empire first visit crash (above).
- MT (Home presenter): remove the "Chat is offline." line and the SOON/PM tab from a first-run Home, or fill them; consider a one-line cue on the Landing about the terms checkbox.
- BS/UI: a one-line explanation (tooltip or first-visit text) for Energy, Clash and the cache names; point a beginner at the affordable pack.
- Not audited (needs a frame loop or a device): the opening story overlay, the tutorial taps after "Pick the Warrior", the result and reward screen. Suggest the owner or MT play these once on a build.
