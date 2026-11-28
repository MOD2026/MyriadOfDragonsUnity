# Castle prerequisite interlock (BS-43b), verified by tools/interlock_check.py (CC12 2026-10-15)
Rule: Castle target N needs the named building at level N-1 (UI line: "Requires <Building> Lv N-1"). Gate is NOT in the rotation (its own milestones stay). Same-tier gate for Storage, Training Grounds, Quarry, Academy, Embassy, Tree, Prison: building target level <= Castle level (OWNER DECISION PENDING: changes ordering of seven currently ungated ladder buildings). Materials ladder unchanged (10 x 181,500 = 1,815,000).
Result of the checker with this table: OK, no deadlock; all buildings and Castle reach 30.
Caveat: the checker does not model campaign progress. Access rules that also need stages (Quarry 1-1, Storage 1-3, Training Grounds 1-6, Tree = Chapter 1 clear, Prison = Gate 3 + 2-3) put campaign clears inside the Castle chain at Castle 3, 4, 12, 13, 14. Must be cross-checked against the Gate/stage requirements before locking (the Gate is the campaign gate).
| Castle | Requires | Castle | Requires | Castle | Requires |
|---:|---|---:|---|---:|---|
| 2 | Academy 1 | 12 | Training Grounds 11 | 22 | Prison 21 |
| 3 | Quarry 2 | 13 | Tree of Knowledge 12 | 23 | Academy 22 |
| 4 | Storage 3 | 14 | Prison 13 | 24 | Quarry 23 |
| 5 | Embassy 4 | 15 | Academy 14 | 25 | Storage 24 |
| 6 | Barracks 5 | 16 | Barracks 15 | 26 | Embassy 25 |
| 7 | Academy 6 | 17 | Quarry 16 | 27 | Training Grounds 26 |
| 8 | Quarry 7 | 18 | Storage 17 | 28 | Tree of Knowledge 27 |
| 9 | Storage 8 | 19 | Embassy 18 | 29 | Prison 28 |
| 10 | Embassy 9 | 20 | Training Grounds 19 | 30 | Academy 29 |
| 11 | Barracks 10 | 21 | Tree of Knowledge 20 | | |
