# P2618 (2) - full chapter 1 battles through BattleController.AdvanceCombatTick

Method: the P2044 starter deck (warrior, novice_knight, goblin_caster, cleric, archer_elf, fox, bunny, forest, tribal_warrior, undead_soldier), player card level 1 skill level 1 (card_skills ON), Avatar level 3 / castle 3 economy, real stage band, real adaptive enemy HP, real enemy trickle, the real dry-run player policy between clashes (reinforce at the windows, best ready spell); star rule = StageStars.Evaluate (Battle V2 table, chapter 1), clashes lost / cards lost counted exactly as GameBootstrap.ShowClashEffects. One clash = BattleRules.ClashSeconds = 4.5 s at speed x1 (V2 pace); duration = clashes x that.

## Stage 1-4 (normal) - seed 1, clash by clash

- stage 1-4 seed 1 boss=False: player Avatar 200, enemy Avatar 1360 (adaptive path adaptive), deployed player 5 / enemy 3
- clash 1: Front[lostA 1 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1360
- clash 2: Front[lostA 0 lostB 1 ovA 0 ovB 6] Middle[lostA 0 lostB 1 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1348
- clash 3: Front[lostA 0 lostB 0 ovA 0 ovB 6] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1316
- clash 4: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 1 ovA 0 ovB 2] | Avatars player 200 enemy 1192
- clash 5: Front[lostA 0 lostB 1 ovA 0 ovB 4] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 1152
- clash 6: Front[lostA 0 lostB 0 ovA 0 ovB 12] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 1096
- clash 7: Front[lostA 0 lostB 0 ovA 0 ovB 12] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 1040
- clash 8: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 1008
- clash 9: Front[lostA 0 lostB 1 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 976
- clash 10: Front[lostA 0 lostB 1 ovA 0 ovB 4] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 936
- clash 11: Front[lostA 0 lostB 0 ovA 0 ovB 12] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 880
- clash 12: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 832
- clash 13: Front[lostA 0 lostB 1 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 800
- clash 14: Front[lostA 0 lostB 1 ovA 0 ovB 6] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 756
- clash 15: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 690
- clash 16: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 658
- clash 17: Front[lostA 0 lostB 1 ovA 0 ovB 14] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 598
- clash 18: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 532
- clash 19: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 466
- clash 20: Front[lostA 0 lostB 1 ovA 0 ovB 1] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 432
- clash 21: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 360
- clash 22: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 272
- clash 23: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 200
- clash 24: Front[lostA 0 lostB 1 ovA 0 ovB 1] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 160
- clash 25: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 88
- clash 26: Front[lostA 0 lostB 0 ovA 0 ovB 17] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 0

Result (seed 1): victory True, clashes 26 = 117.0 simulated s, Avatar HP 200/200 (100 percent), clashes lost 1, cards lost 1, **stars 3**, reason "". OnMatchCompleted fired 1 time(s) (OnMatchEnded 1); 3 extra AdvanceCombatTick calls after the end fired it 0 more times. MatchResult: IsVictory True, TicksTaken 26, player 200/200, enemy 0/1360, matches the controller: True.

30 seeds (1-4): wins 30, stars 0/1/2/3 = 0/0/6/24; clashes min/median/max = 26/36/40; every match fired OnMatchCompleted once: True.

## Stage 1-12 (boss) - seed 1, clash by clash

- stage 1-12 seed 1 boss=True: player Avatar 200, enemy Avatar 1064 (adaptive path adaptive), deployed player 5 / enemy 3
- clash 1: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1064
- clash 2: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1064
- clash 3: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 1064
- clash 4: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 1 ovA 0 ovB 0] | Avatars player 200 enemy 964
- clash 5: Front[lostA 0 lostB 1 ovA 0 ovB 15] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 935
- clash 6: Front[lostA 0 lostB 0 ovA 0 ovB 18] Middle[lostA 0 lostB 1 ovA 0 ovB 1] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 900
- clash 7: Front[lostA 0 lostB 0 ovA 0 ovB 18] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 852
- clash 8: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 830
- clash 9: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 808
- clash 10: Front[lostA 1 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 786
- clash 11: Front[lostA 0 lostB 1 ovA 0 ovB 10] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 750
- clash 12: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 728
- clash 13: Front[lostA 0 lostB 1 ovA 0 ovB 18] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 680
- clash 14: Front[lostA 0 lostB 0 ovA 0 ovB 18] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 632
- clash 15: Front[lostA 0 lostB 0 ovA 0 ovB 18] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 584
- clash 16: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 562
- clash 17: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 540
- clash 18: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 518
- clash 19: Front[lostA 0 lostB 1 ovA 0 ovB 19] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 469
- clash 20: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 10] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 447
- clash 21: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 420
- clash 22: Front[lostA 0 lostB 1 ovA 0 ovB 6] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 385
- clash 23: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 361
- clash 24: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 353
- clash 25: Front[lostA 1 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 345
- clash 26: Front[lostA 0 lostB 1 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 332
- clash 27: Front[lostA 1 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 1 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 319
- clash 28: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 306
- clash 29: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 293
- clash 30: Front[lostA 1 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 200 enemy 280
- clash 31: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 1 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 200 enemy 280
- clash 32: Front[lostA 1 lostB 0 ovA 1 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 198 enemy 280
- clash 33: Front[lostA 0 lostB 1 ovA 4 ovB 0] Middle[lostA 0 lostB 1 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 190 enemy 280
- clash 34: Front[lostA 0 lostB 0 ovA 4 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 0] Back[lostA 0 lostB 0 ovA 0 ovB 0] | Avatars player 179 enemy 280
- clash 35: Front[lostA 0 lostB 0 ovA 4 ovB 0] Middle[lostA 0 lostB 1 ovA 0 ovB 7] Back[lostA 0 lostB 1 ovA 0 ovB 7] | Avatars player 168 enemy 241
- clash 36: Front[lostA 0 lostB 0 ovA 4 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 157 enemy 188
- clash 37: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 157 enemy 135
- clash 38: Front[lostA 0 lostB 0 ovA 0 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 157 enemy 82
- clash 39: Front[lostA 1 lostB 0 ovA 2 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 151 enemy 29
- clash 40: Front[lostA 0 lostB 0 ovA 4 ovB 0] Middle[lostA 0 lostB 0 ovA 0 ovB 13] Back[lostA 0 lostB 0 ovA 0 ovB 6] | Avatars player 140 enemy 0

Result (seed 1): victory True, clashes 40 = 180.0 simulated s, Avatar HP 140/200 (70 percent), clashes lost 10, cards lost 6, **stars 3**, reason "". OnMatchCompleted fired 1 time(s) (OnMatchEnded 1); 3 extra AdvanceCombatTick calls after the end fired it 0 more times. MatchResult: IsVictory True, TicksTaken 40, player 140/200, enemy 0/1064, matches the controller: True.

30 seeds (1-12): wins 30, stars 0/1/2/3 = 0/1/3/26; clashes min/median/max = 17/40/40; every match fired OnMatchCompleted once: True.

Anomalies: none
