# Screen title position audit (CR-619 / P619 item 2)

Shared slot: `ScreenFrame` title centre (960, 70). Source: the `[ALIGN] ... title=(x,y)` lines of tour43 (`tour43_4906147a9\Player.log`) plus the presenter code. Tolerance used: within 10 px of the slot. Tour43 is before the CR-652 audit fix, so some measured "titles" were not titles.

## On the slot (within 10 px)
WorldMap (960,70), Tavern (960,70), WarRoom (960,65), Story (960,73), CommandCircuit (960,75), VeinRelay (960,76), Spells (960,78).

## Off the slot, measured
| Screen | Measured | What it is | Verdict |
|---|---|---|---|
| Settings | (1160,126) | "SETTINGS & OPTIONS", deliberately inside the right panel since CR-622 (centre x 1160, y about 124), clear of the baked frame border | Off by 200 px in x and 56 in y. Not a layout-only fix: at (960,70) it would cross the frame art. Kept. |
| Expedition (Empire) | title object centre (960,103) | its own text sits on the `Plaque_Title_Wide` plaque (anchors y 0.84 to 0.97 of the screen, y 32 to 173) | 33 px low. Moving the plaque up by 33 px would put its top edge above the screen; art-bound, kept. The measured (760,142) was a stage node's `Title`. |
| Guild Expedition | (title object inactive) | the title is written on the header banner art (CR-574) | No text object to measure; the banner is at the top. |
| Shop | measured (1635,122) | the detail panel's `DetailTitle`, not a screen title (fixed in the audit by CR-652) | Not a title. |
| Guild Hall | measured (668,125) | `GuildSubtitle` (leader / members line) | Not a title (CR-652 decision). |
| Chat | measured (820,186) | the screen Title is hidden by `SocialKit.QuietHeader` (the drawer's CHAT / MAIL / FRIENDS header replaces it, owner rule D34); the measured text is another "title" named object | Not a title. |

## No title text object (title baked in art, or none)
Home, Quests, Events, Cards, Deck, Formation, Vanguard, Avatar, Battle Pass and the four building sheets.

## Result
No layout-only fix was safe: the two real deviations (Settings, Empire Expedition) are fixed by their frame / plaque art. Nothing was changed.
