# First-run tutorial: StringTable keys tutorial.step01..step21 (CR-636)

Each tutorial step takes its text from the key below; the English is the fallback in the code, so ST-303's file drops in with no code change. Defined in `GuidedTutorialFlow.cs` (`TutorialStepKeys`), applied to every step of both flows (the first-session route and the first-run deck guide). Every step logs `[TUTORIAL] step NN/21 id=... key=... anchor=... text="..."`; SKIP logs `[TUTORIAL] skipped at step NN`; the end logs `[TUTORIAL] flow completed`.

| Key | Step id | Screen | English fallback |
|---|---|---|---|
| tutorial.step01 | empire_story | Home | Win Stage 1-1 in Empire. |
| tutorial.step02 | campaign_stage_1_1 | Campaign | Choose Stage 1-1 on the Campaign map. |
| tutorial.step03 | campaign_play | Campaign | Tap PLAY to start the battle. |
| tutorial.step04 | deck_autofill | Deck | These are your starter cards. Tap AUTO-FILL to build your deck. |
| tutorial.step05 | deck_formation_tab | Deck | Now open the FORMATION tab. |
| tutorial.step06 | deck_lanes | Formation | Cards stand in three lanes: Front, Middle, Back. Tap a card in the tray, then a slot to place it - or press AUTO. |
| tutorial.step07 | deck_save | Formation | Press SAVE to keep your deck and lineup. |
| tutorial.step08 | deck_back | Formation | Go back to the Campaign map. |
| tutorial.step09 | deck_pick_stage | Campaign | Tap the glowing stage to open it. |
| tutorial.step10 | deck_start_battle | Campaign | Start the battle. Your saved lineup deploys by itself. |
| tutorial.step11 | formation_place | Battle placing | Tap a card to select it. Tap a glowing ring to place it. |
| tutorial.step12 | formation_legend | Battle placing | Front +1 ATK. Middle +1 HP. Back +2 Energy. |
| tutorial.step13 | battle_confirm | Battle placing | Confirm your formation to begin the battle. |
| tutorial.step14 | battle_speed | Battle | Use SPEED when you want the battle to resolve faster. |
| tutorial.step15 | battle_resources | Battle | Cards cost RESOURCE. Spells cost ENERGY. |
| tutorial.step16 | battle_clashes | Battle | Watch the twelve clashes resolve across the timeline. |
| tutorial.step17 | battle_spell | Battle | When Energy is ready, use a spell to change the clash. |
| tutorial.step18 | battle_reinforce | Battle | At Clash 4 and Clash 8, reinforce an open lane. |
| tutorial.step19 | battle_victory | Result | Victory is recorded here. |
| tutorial.step20 | battle_result_actions | Result | Retry the battle, continue to the next stage, or press RETURN TO STAGE. |
| tutorial.step21 | (final feedback of step20) | Result | Tutorial complete! Your first victory is recorded. |

The 21 keys are in the player's order; the code has 20 steps plus the final feedback line. If ST-303's 21 strings are ordered differently, send the id mapping and only `TutorialStepKeys.Order` changes. Shown once: `mod.firstsession.v1` and `mod.firstrun.deckguide.v1` (PlayerPrefs); skippable: the overlay's SKIP.
