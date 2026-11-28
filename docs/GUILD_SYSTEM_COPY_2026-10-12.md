# Guild System Copy — D72 Neutral Binding Table

Status: copy-only proposal for MS/WH binding. System language only. Each value is one line of no more than 12 words. No line names a person, promises rewards, or gives a date.

## Breaker, status and availability

| Key | Exact text |
|---|---|
| `guild.breaker.officer` | Officer action active. Some guild controls are temporarily unavailable. |
| `guild.breaker.officer.countdown` | Officer action active. Available controls return in {countdown}. |
| `guild.r5.status.title` | R5 status |
| `guild.event_class.guild` | Guild event |
| `guild.event_class.member` | Member activity |
| `guild.event_class.cooperative` | Cooperative activity |
| `guild.what_still_works.heading` | What still works |
| `guild.what_unavailable.heading` | What is unavailable |
| `guild.member.pending_removal` | Membership change pending. Some guild access may be limited. |
| `guild.member.reinstated` | Membership restored. Guild access is available again. |
| `guild.maintenance_batch.confirmed` | Maintenance batch confirmed. Changes will process together. |
| `guild.transfer.confirmation` | Transfer ownership? R5 authority moves to the selected account. |
| `guild.disband.confirmation` | Disband guild? All guild access ends after the pending period. |

## Store states and actions

| Key | Exact text |
|---|---|
| `guild.store.stock_count` | Stock: {count} |
| `guild.store.out_of_stock` | Out of Stock - an officer can restock this item |
| `guild.store.next_restock` | Available after the next guild restock |
| `guild.store.new_member_wait` | Store access begins after the new-member wait. |
| `guild.store.budget_exhausted` | Purchase budget unavailable. Check contribution and treasury status. |
| `guild.store.contribution_insufficient` | Personal Guild Contribution is too low for this purchase. |
| `guild.store.treasury_budget_exhausted` | Shared weekly guild budget is used up. |
| `guild.store.not_in_catalogue` | This item is not in the guild catalogue. |
| `guild.store.request_restock.button` | Request restock |
| `guild.store.request_restock.confirmed` | {count} members have requested this item |
| `guild.store.purchase.confirmation` | Purchase confirmed. The item is now available to this account. |
| `guild.store.treasury_balance` | Guild treasury balance: {balance} |
| `guild.store.stock_history.heading` | Stock history |
| `guild.store.stock_history.stocked` | Stocked |
| `guild.store.stock_history.purchased` | Purchased |
| `guild.store.stock_history.treasury_spent` | Treasury spent |
| `guild.store.stock_history.treasury_earned` | Treasury earned |
| `guild.store.restock.who_can` | Officers can restock this item. |

## Command and incident states

| Key | Exact text |
|---|---|
| `guild.r5.command_strip.transfer` | Transfer ownership |
| `guild.r5.command_strip.edit` | Edit guild settings |
| `guild.r5.command_strip.disband` | Disband guild |
| `guild.r5.command_strip.confirmation_required` | Confirmation required |
| `guild.breaker.review_in_progress` | Review in progress |
| `guild.breaker.remaining_time` | Time remaining: {countdown} |
| `guild.incident.paused` | Guild systems paused temporarily. |
| `guild.incident.resolved` | Guild systems restored. |
| `guild.member.reinstatement_window` | Reinstatement available during the current window. |
| `guild.maintenance_batch.button` | Confirm maintenance batch |
| `guild.maintenance_batch.confirmation` | Maintenance batch confirmed. Changes will process together. |

## Offices
NOTE (CC12): the benefit wording in `guild.office.<name>.description` (speed, production, capacity) is used ONLY IF the owner approves office benefits (economy decision). Until then bind the `.titleonly` keys. Do not show an 'ONLY IF APPROVED' prefix to players. `guild.store.budget_exhausted` is DEPRECATED (ambiguous): bind `guild.store.contribution_insufficient` or `guild.store.treasury_budget_exhausted`.

| Key | Exact text |
|---|---|
| `guild.office.master_builder.name` | Master Builder |
| `guild.office.master_builder.description` | Personal construction speed office. |
| `guild.office.master_builder.description.titleonly` | Construction recognition title. |
| `guild.office.royal_scholar.name` | Royal Scholar |
| `guild.office.royal_scholar.description` | Personal research speed office. |
| `guild.office.royal_scholar.description.titleonly` | Research recognition title. |
| `guild.office.quartermaster.name` | Quartermaster |
| `guild.office.quartermaster.description` | Ordinary resource production office. |
| `guild.office.quartermaster.description.titleonly` | Resource stewardship recognition title. |
| `guild.office.first_envoy.name` | First Envoy |
| `guild.office.first_envoy.description` | Embassy help capacity office. |
| `guild.office.first_envoy.description.titleonly` | Embassy service recognition title. |
| `guild.office.guild_champion.name` | Guild Champion |
| `guild.office.guild_champion.description` | Prestige recognition office with no combat-stat bonus. |
| `guild.office.guild_champion.description.titleonly` | Guild prestige recognition title. |
| `guild.office.locked.reason` | No eligible event |

## R1–R5 ranks

| Key | Exact text |
|---|---|
| `guild.rank.r1.name` | Recruit |
| `guild.rank.r1.description` | Default joining rank with no management authority. |
| `guild.rank.r2.name` | Member in good standing |
| `guild.rank.r2.description` | Recognition rank for established participation. |
| `guild.rank.r3.name` | Veteran/core member |
| `guild.rank.r3.description` | Trusted-member recognition without default management authority. |
| `guild.rank.r4.name` | Officer |
| `guild.rank.r4.description` | Manages routine guild systems within rank limits. |
| `guild.rank.r5.name` | Leader |
| `guild.rank.r5.description` | Sole leader with ownership and guild-setting authority. |

## Source boundary

Rank names and authority are summarized from `docs/MOS_v1.2.md`, section 11.7. Office names and bounded descriptions are from section 11.10. Store and membership states follow sections 11.6 and 11.8. `{count}`, `{countdown}`, and account selection are binding placeholders, not player-facing claims.
