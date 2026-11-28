# Live-ops data, weeks 1 and 2 (MT-50, register row 630f351f)

Data: `Assets/Resources/Config/live_events.json`. Logic: `Assets/Scripts/Season/ServerClock.cs` (LiveEvents). Screen: `Assets/Scripts/UI/EventsPresenter.cs` (the server banner wins; when it reports none the calendar supplies the current event). Time: `ServerClock.UtcNow`.

| Week | Event | Days from season start | One-time completion grant |
|---|---|---|---|
| 1 | Chapter Onboarding | 0-7 | 17 Gold, 8 Materials |
| 1-4 | Battle Pass Season 1 (the pass card, the locked 28-day season and tier tables in BattlePassOpenValues) | 0-28 | none (pass tiers) |
| 2 | Memory Expedition Week | 7-14 | 17 Gold, 8 Materials |
| 3-8 | Titles only (Frontier Outer/Mid, Guild milestone, Season boundary, Frontier Inner/Central, Festival login board, Guild competition + review) | 14-56 | none yet |

Caps from the plan: Gold at most 2 percent of 860 (17), Materials at most 5 percent of 160 (8); no Gems, no Permits, Event Medals only while the ledger is on (none set).

`seasonStartUtc` (2026-11-02, a Monday) is a beta placeholder date: the owner sets the real one in the config file.

## Needed from other seats
- Economy / BS: run the two grants through WorldGuildEconomy / ProgressionSimulationBs53 (plan: every grant is sim-checked before it ships). Until then the grants are DATA ONLY: the screen does not show them and nothing pays them.
- BE: a server grant route (receipt, like WorldMarchClaim) for "event completion" and the objective that completes Chapter Onboarding and Memory Expedition Week.
- Home seat: the Home top banner still reads the server banner source only; it can call `LiveEvents.TryCurrent(ServerClock.UtcNow, ...)` the same way.
- Localisation: en.json has 5 keys the other five tables lack and the reverse (`grantflow.*`, `guildhallentrypresenter.*`, `guildsocialactionspresenter.contribution`); present before MT-50, from other rooms.
