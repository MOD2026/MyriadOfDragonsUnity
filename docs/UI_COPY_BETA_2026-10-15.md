# CC13 beta UI copy

All strings are twelve words or fewer. Voice is restrained, direct, and system-facing;
no lore, reward, currency, or unsupported feature claim is added.

| Surface | Player-facing string | Voice rule | Where it appears | Status/source |
|---|---|---|---|---|
| Landing note | Progress is saved on this device only. | Neutral system voice | Landing / guest continuation note | SOURCED; `docs/UI_COPY_D103_2026-10-13.md`, account-save authority |
| Landing terms line | Review the Terms before continuing. | Neutral system voice | Landing below the continuation control | PROPOSED; legal wording requires owner confirmation |
| Daily Login title | Daily Login | Existing feature name | Quests hub row title | SOURCED; existing presenter/copy |
| Daily Login subtitle | Review today's login state. | Neutral system voice | Daily Login row subtitle | PROPOSED; avoids unsupported reward claim |
| Daily Quests title | Daily Quests | Existing feature name | Quests hub row title | SOURCED; existing presenter/copy |
| Daily Quests subtitle | Review today's quests. | Neutral system voice | Daily Quests row subtitle | PROPOSED; functional wording |
| Battle Pass title | Battle Pass | Existing feature name | Quests hub row title | SOURCED; existing presenter/copy |
| Battle Pass subtitle | Review the season track. | Neutral system voice | Battle Pass row subtitle | PROPOSED; functional wording |
| Permit title | Permit / Week Key | Existing feature name | Quests hub row title | SOURCED; screen inventory |
| Permit subtitle | Review Permit availability. | Neutral system voice | Permit row subtitle | PROPOSED; avoids promise |
| Tavern card title | NPC Patrol | Existing mission name | Tavern mission card | SOURCED; `Cc10Rules.cs` |
| Tavern card title | Relic Rescue | Existing mission name | Tavern mission card | SOURCED; `Cc10Rules.cs` |
| Tavern card title | Vein Convoy | Existing mission name | Tavern mission card | SOURCED; `Cc10Rules.cs` |
| Tavern card subtitle | Patrol the road. | Neutral functional voice | NPC Patrol card | PROPOSED; mission rule confirms type only |
| Tavern card subtitle | Review the rescue mission. | Neutral functional voice | Relic Rescue card | PROPOSED; mission rule confirms type only |
| Tavern card subtitle | Review the convoy mission. | Neutral functional voice | Vein Convoy card | PROPOSED; mission rule confirms type only |
| Guild empty state demo | Guild data is shown for demonstration. | Neutral status voice | Guild empty state in demo builds | PROPOSED; release/demo distinction requires owner binding |
| Guild empty state release | Guild data is unavailable right now. | Fail-closed status voice | Guild empty state in release | PROPOSED; no live-data claim |
| Building detail next | NEXT: {effect} | Neutral system voice | Empire building detail next-effect row | PROPOSED; `{effect}` must come from level data |
| Building detail ready | READY | State badge only | Empire building detail action state | PROPOSED; replaces verbose readiness copy |
| World Map empty state | Select a node on the map. | Neutral instructional voice | World Map empty selection state | SOURCED; existing runtime wording |

## Binding rules

- Do not show rewards, prices, currencies, or progression outcomes in these replacement lines.
- Keep Tavern as a surface label only; Story authority does not define Tavern lore.
- Bind the Guild demo line only in a confirmed demo state; release remains fail-closed.
- Resolve `{effect}` from the authoritative building data; never substitute a guessed effect.
