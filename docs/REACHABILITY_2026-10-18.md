# Review-build reachability walk

This is a static code walk from Home/Empire entry points. A capture run is still required for visual proof.

| Screen | How to reach it | Buttons / routes | Dead ends | Owner | Audit status |
|---|---|---|---|---|
| Home | Boot -> HomePagePresenter | rail Quests, Shop, Guild, Events; bottom Story, Cards, Vanguard, Build | not checked | CR | static guess, not walked |
| Campaign | Home -> Story/Campaign route | chapter arrows, stage node, Back, Enter | not checked | WH | static guess, not walked |
| Story | Home -> Story | AUTO, SKIP, Back | not checked | WH | static guess, not walked |
| Shop | Home rail -> Shop | tabs, product wells, Back | not checked | CR | static guess, not walked |
| Guild | Home rail -> Guild Hall | Members, Offices, Research, Store, Rankings, Embassy, Back | not checked | WH | static guess, not walked |
| Missions/Tavern | Frontier -> Missions | Assign, Claim, Abandon, Upgrade, Back | not checked | WH | static guess, not walked |
| World Map | Frontier -> World Map | node selection, Expand, tabs, Close | not checked | CR | static guess, not walked |
| Command Circuit | Activities -> Command Circuit | Start, Campaign gate, Claim, Close | not checked | WH | static guess, not walked |
| Vein Relay | Frontier -> Vein Relay | lane buttons, Abandon, Close | not checked | WH | static guess, not walked |
| War Room | Activities -> War Room | record picker, puzzle actions, Back | not checked | WH | static guess, not walked |
| Memory Expedition | Activities -> Memory | route tap, details/result panels, Claim, Back | not checked | WH | static guess, not walked |
| Mail | Social -> Mail | row select, Claim, Delete, Back | not checked | WH | static guess, not walked |
| Friends | Social -> Friends | Accept, Decline, Gift, Kebab, Back | not checked | WH | static guess, not walked |
| Battle Pass / Events | Home -> Events | tabs, claim, premium interaction, Back | not checked | CR/WH | static guess, not walked |

## Remaining static sweep notes

No dead ends were verified: this document is a static code guess, not a walked runtime audit. Every row above is explicitly marked “static guess, not walked.”
