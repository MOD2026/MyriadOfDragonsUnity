# Player Copy Cleanup — 2026-10-07

Read-only source audit. No runtime files were changed and no tests were run.

## Sweep scope

I scanned **97 C# files** under `Assets/Scripts/UI` for the requested developer-token families and then checked the broader `Assets/Scripts` tree for the same literal patterns. The UI scan returned **469 literal-bearing matches** before filtering comments, resource names, identifiers, logs, test seams, and non-player data. The table below contains the **player-reachable UI assignments** that require a copy decision; unchanged canonical strings are intentionally omitted.

Canonical names are taken from `docs/MOS_v1.1.md` §20: `Gold`, `Gems`, `Event Medals`, and `Market Credits`. No new lore, values, rewards, rules, currencies, or policy are proposed.

## Copy corrections and owner decisions

| screen | file:line | current text | proposed text / owner decision | max chars | source doc |
|---|---|---|---|---:|---|
| Collection detail | `Assets/Scripts/UI/CollectionPresenter.cs:799-805` | `Level: {level}   Evo step: {step}   Training XP: {xp}` plus `Forge: {forge}   Dust ({rarity}★): {dust}   Sacrifice: {sacrifice}` | Show `Level` and `Evolution step`; hide `Training XP`, `Forge`, `Dust`, and `Sacrifice` when zero, revealing them once non-zero or when the player opens the relevant detail. | OWNER DECIDED 2026-10-07: B | `docs/FORGE_DUST_PLAYER_COPY_v1.md`; `Assets/Scripts/UI/CollectionPlayerCopy.cs:9-31` |
| Avatar combat stats | `Assets/Scripts/UI/AvatarPresenter.cs:175-179` | `Cap {cap}` / `Turn-1 Resource {turn1}` / `Start HP {hp}` / `Deck Slots {slots} (saved {saved}/{slots})` | Retain all values with clearer labels: `Avatar cap`, `Turn-1 Resource`, `Starting HP`, `Deck slots`. | OWNER DECIDED 2026-10-07: A | `docs/MOS_v1.1.md` §20; `Assets/Scripts/UI/AvatarPresenter.cs:170-183` |
| Campaign status | `Assets/Scripts/UI/CampaignMapPresenter.cs:2129-2132` | `Stamina: {current}/{max} • Stage entry: {cost}` | `Stamina: {current}/{max} • Entry cost: {cost}` | 48 + values | `docs/MOS_v1.1.md` §20; `Assets/Scripts/UI/CampaignMapPresenter.cs:2118-2132` |
| Campaign enemy field | `Assets/Scripts/UI/CampaignMapPresenter.cs:3058` | `Enemy: unknown` | `Enemy unavailable.` | 18 | `Assets/Scripts/UI/CampaignMapPresenter.cs:3058`; neutral unavailable fallback |
| Campaign reward empty state | `Assets/Scripts/UI/CampaignMapPresenter.cs:3065-3066` | `Rewards: none` | `Rewards unavailable.` | 20 | `Assets/Scripts/UI/CampaignMapPresenter.cs:3065-3066`; no reward claim added |
| Social/chat count | `Assets/Scripts/UI/ChatSocialPresenter.cs:488` | `{count} message(s)` | `{count} messages` | 18 + value | player-visible grammar cleanup; no new system claim |
| Social/chat status count | `Assets/Scripts/UI/ChatSocialPresenter.cs:844` | `{count} message(s).` | `{count} messages.` | 19 + value | player-visible grammar cleanup; no new system claim |
| Empire upgrade detail | `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:427-430` | `v2 Materials upgrade is not persisted yet (frozen save — no per-building v2 levels / Materials field).` | `Materials upgrade unavailable right now.` | 38 | `docs/MOS_v1.1.md` §20; neutral player-facing fallback |
| Solo Circuit profile state | `Assets/Scripts/UI/SoloCircuitPresenter.cs:433-436` | `Unavailable - no profile loaded.` | `Circuit unavailable right now.` | 31 | `docs/MOS_v1.1.md` §20; neutral player-facing fallback |
| Bazaar browse status | `Assets/Scripts/UI/BazaarPresenter.cs:623` | `Browse: {count} active listing(s).` | `{count} active listings.` | 23 + value | `docs/MOS_v1.1.md` §20; canonical `Market Credits` retained elsewhere |

## Explicitly excluded from the correction table

- The screenshot-only strings from Collection, Avatar, Campaign, and Friends were traced to the runtime source where possible. The Collection screenshot’s exact comma-separated block is generated at `CollectionPresenter.cs:799-805`; Avatar and Campaign are likewise traced above. No screenshot-only row is retained without a code location.
- `Forge Credit` is a real approved term in `docs/FORGE_DUST_PLAYER_COPY_v1.md` and `Assets/Scripts/UI/CollectionPlayerCopy.cs:9-31`; it is not substituted into the stat block because the runtime currently renders the shorter `Forge` label and the owner must choose the first-player presentation decision above.
- `Market Credits` and `Event Medals` are canonical under `docs/MOS_v1.1.md` §20 and were not renamed.
- Comments, resource filenames, `Debug.Log*`, test properties, backend ids, profile/account ids, endpoint names, and null-safe implementation branches are not player-visible strings and are excluded. The broader-tree grep found those implementation matches but no additional confirmed player-facing raw id or endpoint assignment beyond the rows above.

## Additional owner decisions

| screen | file:line | current text | proposed text / decision | max chars | source doc |
|---|---|---|---|---:|---|
| Frontier tab | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:131`; `Assets/Scripts/Frontier/Cc10ViewModels.cs:525` | `Minigame` | `Vein Relay` | 10 | `docs/HOME_BLUEPRINT_OWNER_DECISIONS_2026-10-06.md` item 1; `docs/CC10_BETA_AUTHORITY_2026-09-27.md`; `Assets/Scripts/Frontier/Cc10ViewModels.cs:525` |
| Battle leave confirmation | `Assets/Scripts/UI/GameBootstrap.cs:6075,10205-10213` | `Leave this battle?` / `Leave` / `Stay` | **Acceptable as written.** It asks for exit confirmation and makes no gameplay, reward, or progression claim. | 18 / 5 / 4 | `Assets/Scripts/UI/GameBootstrap.cs:6070-6075,10205-10213`; owner-provided copy |
| Startup guest Continue | `Assets/Scripts/UI/StartupSoftLandingPresenter.cs:103`; `Assets/Scripts/Save/SaveSystem.cs:66-71` | No guest-progress notice | `Progress is saved on this device only.` | 39 | `docs/HOME_BLUEPRINT_OWNER_DECISIONS_2026-10-06.md` item 8; `docs/Mechanics_Gap_Analysis.md:169,207`; `Assets/Scripts/Save/SaveSystem.cs:66-71` |
| Quests/Events and Menu hub headers | `Assets/Scripts/UI/HomePagePresenter.cs:1632-1660` | Empty hub headers | `Quests & Events` for the Quests/Events hub; `Menu` for the Menu hub | 14 / 4 | `docs/HOME_BLUEPRINT_OWNER_DECISIONS_2026-10-06.md` item 3; `docs/MOS_v1.1.md` §10 |
