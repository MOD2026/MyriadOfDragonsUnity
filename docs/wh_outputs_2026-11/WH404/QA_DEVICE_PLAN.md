# Android closed-test QA device plan

Use the existing 25-screen QA matrix from WH395. Test each screen on all six BS-9 classes. Record device model, Android version, language, build, fresh/returning profile, online state and reproduction count.

## Device classes

| Class | Memory | Main checks |
|---|---:|---|
| Low-4 | 4 GB | Low-tier sprite fallback, no missing art, no crash, touch response, frame-time spikes and text fit |
| Low-6 | 6 GB | Same Low-tier checks plus memory pressure after repeated screen changes |
| Medium-4 | 4 GB | Mid-tier figure count, first-load hitch, frame time during effects, thermal/memory pressure |
| Medium-6 | 6 GB | Mid-tier figure animation and spell effects, frame time, text fit in Malay |
| High-6 | 6 GB | High-tier figure animation count, full battle effects, worst frame time and thermal behaviour |
| High-8 | 8 GB | High-tier maximum figure/effect path, long-session stability, frame time and Malay text fit |

The source plan proposes Low as sprite/impostor fallback, Mid as a reduced live-figure path and High as the fullest path (`docs/ANDROID_3D_LOADER_PLAN_2026-10-24.md:16-20,59`; `docs/BATTLE_3D_FIGURES_PLAN_2026-10-24.md:17-29`). Phone performance numbers are not established by those documents: report measured average and worst frame time rather than treating a target as a pass.

## Screen matrix

For every cell, run the action in the WH395 QA matrix and apply the class check below it. `All` means all six classes; the six class columns make the required coverage explicit.

| # | Screen / action | Low-4 | Low-6 | Medium-4 | Medium-6 | High-6 | High-8 |
|---:|---|---|---|---|---|---|---|
| 1 | Landing/title: launch and continue | All: no blank/slow first frame | All | All | All | All | All |
| 2 | Welcome/login: continue as guest | All: route and text fit | All | All | All | All | All |
| 3 | Create account/DOB: enter valid values | All: fields and keyboard fit | All | All | All | All | All |
| 4 | Privacy choices: accept/reopen | All: buttons and copy fit | All | All | All | All | All |
| 5 | Age gate: complete and continue | All: validation and safe-area fit | All | All | All | All | All |
| 6 | Home: wait, upgrade, open/close rail | Sprite path, frame time, Malay fit | Memory/repeat | Load hitch | Mid animation | Full motion | Long-session stability |
| 7 | Campaign map: open Chapter 1 and 1-1 | Node art/text/touch | Same + repeat | Map load hitch | Node motion/frame time | Full map effects | Long-session map |
| 8 | Battle placing: place lanes/start | Sprite fallback, touch, frame time | Same + memory | Formation load | Mid figures | Full figures | Full figures + heat |
| 9 | Battle/12 clashes: observe attacks/spells | No missing fallback, frame spikes | Repeat battle | Mid figure count | Mid effects | Maximum figure count | Maximum + long battle |
| 10 | Victory: wait, continue | Result text and buttons fit | Repeat transition | Transition hitch | Effects/frame time | Full result effects | Repeat loop |
| 11 | Cards: select/search/filter | Grid text, no missing art | Scroll/memory | Preview load | 3D preview path | Full preview | Repeated open/close |
| 12 | Evolution: requirements/evolve | Icons and text fit | Repeat | Art load hitch | Icon state | Full effects | Repeat state |
| 13 | Deck: inspect deck info | Scroll/touch/text | Repeat | Panel load | Stats refresh | Full tile path | Long list |
| 14 | Formation: move/save/reopen | Slot touch and fallback art | Restart route | Load hitch | Figure/slot path | Full figure path | Save/reopen loop |
| 15 | Shop Featured: open pack | Text/plates and no crash | Repeat tabs | Art hitch | Detail refresh | Full art/effects | Long session |
| 16 | Shop Supplies: switch tab | No ghost banners, text fit | Repeat tabs | Refresh hitch | Wallet layout | Full tab path | Repeated tabs |
| 17 | Quests/Daily Login: inspect/claim | Icons, rewards, Malay fit | Repeat claims | Kit load | Motion/frame time | Full kit | Repeat seven days |
| 18 | Events: inspect Frontier Festival | Labels/buttons fit | Repeat | Banner hitch | Reward state | Full effects | Repeat navigation |
| 19 | Battle Pass: inspect/claim | Track labels/touch | Repeat | Tile load | XP refresh | Full track effects | Repeat claims |
| 20 | Tavern: tabs and mission actions | Text contrast/touch | Repeat tabs | Room load | Row refresh | Full room path | Long session |
| 21 | Vanguard hub: open enabled tiles | Fallback art/touch | Repeat | Tile load | Destination transition | Full cards | Repeated routes |
| 22 | Command Circuit: trial/reset | Text/touch/frame time | Repeat | Trial load | Mid battle handoff | Full battle path | Repeat trials |
| 23 | World Map: tabs/node/zoom/legend | Text fit and memory | Repeat zoom | Map load | Node effects | Full map effects | Long zoom session |
| 24 | Avatar/Lady: wait/tap/tabs | 2D fallback, Malay fit | Repeat cast | Figure load | Mid animation | Full Lady animation | Long idle/cast |
| 25 | Settings/Help: language/diagnostics | Text fit, no crash, copy | Repeat sections | Panel load | Toggle refresh | Full motion policy | Long navigation |

## Per-class measurements

- Low: confirm whether figures are sprites/impostors and that no 3D prefab is accidentally loaded.
- Medium: count visible animated figures during Battle and Avatar; note first appearance hitch and average/worst frame time.
- High: count all simultaneous animated figures and effects during the 12-clash battle; record average/worst frame time and heat.
- 4 GB devices: repeat Home → Battle → Result → Cards → Shop without restarting to expose memory growth.
- 6/8 GB devices: repeat the same loop and compare frame-time drift, not only the first frame.
- Malay on every class: set `ms`, visit every listed screen, and report clipped, overlapping or untranslated text; do not call a smaller font a fix.

