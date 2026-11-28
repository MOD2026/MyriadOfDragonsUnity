# Home Copy Deck — 2026-10-07

Copy-only handoff for the owner-approved Home structure. Existing feature names are retained. This deck adds no Startup copy, mechanics, rewards, currencies, schedules, or progression claims.

| Surface | Element | Proposed text | Max characters | State |
|---|---|---|---:|---|
| Home | Tile | STORY | 5 | Available |
| Home | Tile | CARDS | 5 | Available |
| Home | Tile | EMPIRE | 6 | Available |
| Home | Tile | ACTIVITIES | 10 | Available |
| Home rail | Label | QUESTS | 6 | Available |
| Home rail | Label | WORLD MAP | 9 | Available |
| Home rail | Label | GUILD | 5 | Available |
| Home rail | Label | SHOP | 4 | Available |
| Activities | Title | ACTIVITIES | 10 | Available |
| Activities | Command Circuit subtitle — `docs/LOCKED_DECISIONS_REGISTER.md:8286-8302`; `Assets/Scripts/UI/SoloCircuitPresenter.cs:198-207` | Three daily trials. | 19 | Available |
| Activities | Memory Expedition subtitle — `Assets/Scripts/UI/MemoryExpeditionPresenter.cs:14-15,184-230`; `Assets/Scripts/Metagame/MemoryExpeditionService.cs:36-50` | Match the hidden tiles. | 23 | Available |
| Activities | Empire Expedition subtitle — `Assets/Scripts/UI/EmpireExpeditionPresenter.cs:235-263` | View Empire expeditions. | 25 | Available |
| Activities | Guild Expedition subtitle — `Assets/Scripts/UI/GuildExpeditionPresenter.cs:43-68,141-154` | Objectives and milestones. | 27 | Available or unavailable |
| Activities | War Room subtitle — `docs/LOCKED_DECISIONS_REGISTER.md:8290-8304`; `Assets/Scripts/UI/EmpirePresenter.cs:596-618` | Review tactical records. | 25 | Available |
| Activities | Locked/unavailable | This activity is not available yet. | 36 | Locked or unavailable |
| Menu | Row | FRIENDS | 7 | Available |
| Menu | Row | SETTINGS | 8 | Available |
| Menu | Row | MAIL | 4 | Available |
| Chat bar | Tab | GLOBAL | 6 | Available |
| Chat bar | Tab | GUILD | 5 | Available |
| Chat bar | Tab | FRIENDS | 7 | Available |
| Chat bar | Tab | PM | 2 | Disabled |
| Chat bar | PM disabled text | Private messages are unavailable. | 34 | Disabled |
| Chat bar | Empty state | No messages yet. | 16 | Empty |
| Chat bar | Offline state | Chat is offline. | 16 | Offline |
| Banner | Event/season name format | {Event or Season Name} | 23 | Visible only when an active name exists |
| Banner | Countdown | Ends in {time} | 13 | Visible only with an active countdown |
| Banner | Empty state | — | 0 | Hidden when no active event or season exists |
| World Map | Unavailable state | World Map features are not available yet. | 42 | Unavailable |

## Binding notes

- The Startup surface remains a single Continue action with no new guest-progress warning or other added copy.
- `PM` remains visible but disabled; no composer or private-message promise is implied.
- The banner is hidden when there is no active event or season name. No event name, schedule, countdown value, offer, or purchase language is invented here.
- World Map wording is deliberately availability-only. It does not claim base placement, relocation, attacks, NPC rewards, or other unavailable authority.
- The Activities locked line is the shared neutral fallback for entries whose approved route is unavailable; it does not describe a reason the runtime cannot verify.
