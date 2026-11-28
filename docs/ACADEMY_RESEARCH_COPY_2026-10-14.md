# Academy research copy — timed model

Dark mature presentation. No exclamation marks. Node lines are twelve words or fewer.

| # | ID | Title | Unlocks line | Cost | Duration | Academy gate | Status |
|---:|---|---|---|---:|---|---:|---|
| 1 | Memory Records | Memory Records | Unlocks today's three rules and mistake allowance. | 1 Research Point | 30 minutes | Academy Lv1 | SOURCED |
| 2 | War Records | War Records | Unlocks the puzzle objective and allowed hand. | 1 Research Point | 40 minutes | Academy Lv1 | SOURCED |
| 3 | Codex | Chapter Codex | Unlocks the Chapter 1 reference entry. | 1 Research Point | 50 minutes | Academy Lv1 | SOURCED |
| 4 | Collection Guidance | Collection Guidance | Unlocks the active deck's Resource-cost distribution. | 1 Research Point | 60 minutes | Academy Lv1 | SOURCED |
| 5 | Memory Records | Memory Replay | Unlocks a claimed Memory layout replay with zero reward. | 2 Research Points | 6 hours | Academy Lv5 | SOURCED |
| 6 | War Records | Puzzle Hint | Unlocks one authored hint for an approved puzzle. | 2 Research Points | 12 hours | Academy Lv5 | SOURCED |
| 7 | Codex | Expedition Reference | Unlocks Memory Expedition rules and result-band reference. | 2 Research Points | 18 hours | Academy Lv10 | SOURCED |
| 8 | Collection Guidance | Collection Status | Unlocks owned and duplicate status from Collection. | 2 Research Points | 24 hours | Academy Lv10 | SOURCED |
| 9 | Memory Records | Claimed Layout | Unlocks the completed day's layout after claim, with no reward. | 3 Research Points | 2 days | Academy Lv15 | SOURCED |
| 10 | War Records | Completed Replay | Unlocks completed puzzle replay after the result. | 3 Research Points | 4 days | Academy Lv20 | SOURCED |
| 11 | Codex | Card Reference | Unlocks existing card and spell reference entries. | 3 Research Points | 7 days | Academy Lv25 | SOURCED |
| 12 | Collection Guidance | Recommended Deck | Unlocks the Recommended Deck and explains its inputs. | 3 Research Points | 14 days | Academy Lv30 | SOURCED |

## Screen states

| State or key | Exact player-facing copy | Status |
|---|---|---|
| `academy.memory.no_run_today` | Complete today's Memory Expedition to earn Research Points. | SOURCED |
| `academy.points.insufficient` | Need X Research Points today. Unspent points expire at the next UTC reset. | SOURCED |
| `academy.node.higher_point_requirement` | Clear Memory Round 2/3 today to begin this research. | SOURCED |
| `academy.gate.required` | Requires Academy LvX. | SOURCED |
| `academy.prerequisite.required` | Requires prerequisite research. | SOURCED |
| `academy.slot.second.locked` | Second Research Slot unlocks at Academy Lv15. | SOURCED |
| `academy.slot.gems.insufficient` | Need X more Gems. This permanent slot runs another research; it never shortens research time. | SOURCED |
| `academy.timer.active` | Research completes at [time]. | SOURCED |
| `academy.offline` | Research timing is unavailable while offline. | SOURCED |
| `academy.record.unavailable_beta` | Research records unavailable in this beta. | SOURCED |

The unavailable-record state is marked for nodes whose visible effect is not built.
No line claims Gems buy completion, Research Points, or attempts.
