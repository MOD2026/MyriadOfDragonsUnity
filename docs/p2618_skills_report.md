# P2618 (1) - skills delivered in real BattleController matches

Method: real BattleController, Battle V2 rules, the stage's real band (BattleV2Config.ApplyForMatch), real adaptive enemy HP, real enemy trickle, AdvanceCombatTick only, card_skills ON. Player deck (card level 100, skill level 3): butcher [HexSparkDamage], wood_wizard [BattleMend], giant_worms [ShieldDiscipline], phoenix [AshRebirth], elf_wanderer [StrategistDraw], bunny [PerfectBackDraw], cursed_soldier [HexSparkDamage], corrupted_warrior [HexSparkDamage], tribal_warrior [HexSparkDamage], mountain_harpy [HexSparkDamage]. Enemy cards carry their stage's skill level (BetaStageData.EnemySkillLevelFor). Stages: 1-4, 1-12, 2-5, 3-5, seeds 1-60 each. A trigger = a unit whose SkillV2Budget.Used rose during one AdvanceCombatTick.

Matches played: 240; matches where OnMatchCompleted did not fire exactly once or fired again after the end: 0.

| skill type | triggers, player side (all matches) | triggers, enemy side | first match number with a player trigger | first player trigger: stage / seed / clash / card / per activation / used of activations / effect |
|---|---|---|---|---|
| HexSparkDamage | 1296 | 771 | 1 | 1-4 / 1 / 2 / butcher / 4 / 1 of 3 / 4 damage to a living opposing unit in the lane; enemy-side unit HP total 31 |
| BattleMend | 660 | 392 | 1 | 1-4 / 1 / 1 / wood_wizard / 4 / 1 of 3 / 4 HP restored to the most damaged friendly unit in the lane; lane friendly HP total 62 |
| ShieldDiscipline | 372 | 581 | 1 | 1-4 / 1 / 1 / giant_worms / 3 / 1 of 2 / first hit reduced by 3; own HP 6->0 |
| AshRebirth | 616 | 0 | 1 | 1-4 / 1 / 18 / phoenix / 3 / 1 of 4 / own HP 15->15 of 36 (heal 3 below 50 percent) |
| StrategistDraw | 332 | 0 | 1 | 1-4 / 1 / 12 / elf_wanderer / 3 / 1 of 2 / side Resource 8->11 (+3 per activation at the open window, cap 20) |
| PerfectBackDraw | 1764 | 0 | 1 | 1-4 / 1 / 1 / bunny / 3 / 1 of 12 / side Resource 0->3, Perfect Resource granted so far 0->2, per trigger 2 |
