# Building Effects Audit — 2026-11-25

Scope: the 11 `EmpireBuildingKind` entries in `EmpireBuildingRoster.cs`. Values are read from `BuildingEffects.cs`, `building_effects.json`, `empire_building_tiers.json`, and the legacy Castle/Barracks/Gate formulas. A range row means every individual level in that range has the stated value; Storage is listed as the exact per-level cap formula because its value accumulates each level.

| Building | Max | Per-level effect values | Live consumer | Player display | Status |
|---|---:|---|---|---|---|
| Castle | 30 | L1-4: +0 Resource / +0 HP; L5-9: +5/+20; L10-14: +10/+40; L15-19: +15/+60; L20-24: +20/+80; L25-29: +25/+100; L30: +30/+120 | `PlayerEmpireData.ApplyDataToEmpire` and `CastleResourceBonusForLevel` / `CastleHealthBonusForLevel` (`PlayerEmpireData.cs:561-568,597-613`) | Current/next legacy payoff rows in `EmpireBuildingDetailCopy.cs:192-200,248-272` | wired/displayed |
| Barracks | 30 | L1-4: 10 deck slots; L5-9: 11; L10-14: 12; L15-19: 14; L20-24: 16; L25-29: 18; L30: 20 | `PlayerEmpireData.DeckSlotsForBarracksLevel` (`PlayerEmpireData.cs:270-281`) and construction milestone rules | Current/next legacy rows (`EmpireBuildingDetailCopy.cs:194-198,248-272`) | wired/displayed |
| Storage | 30 | Base 101,640 plus the step for every reached level: L1-5 +1,000 each, L6-10 +2,000, L11-15 +3,000, L16-20 +4,000, L21-25 +5,000, L26-30 +6,000; exact cap = `101640 + sum(step[band(level)])` | `BuildingEffects.Granted/MaterialsCap` (`BuildingEffects.cs:99-105`), used by material grants and encounters | Current cap/balance and next cap now shown in the detail sheet | wired/displayed |
| Training Grounds | 30 | L1-5 +100 XP; L6-10 +200; L11-15 +300; L16-20 +400; L21-25 +500; L26-30 +600 | `CardProgressionService` training grant and skill view (`CardProgressionService.cs:126,178`) | Current and next XP bonus in detail sheet | wired/displayed |
| Quarry | 30 | L1-5 +10 Materials/day; L6-10 +20; L11-15 +30; L16-20 +40; L21-25 +50; L26-30 +60 | `BuildingEffects.ClaimQuarryDaily` (`BuildingEffects.cs:124-136`), called by `EmpireBuildingDetailPresenter.cs:938-940` | Current daily yield and next yield; CLAIM state is also shown | wired/displayed |
| Gate | 30 | L1-30 chapter access: Ch1 at L1, Ch2 L3, Ch3 L6, Ch4 L9, Ch5 L12, Ch6 L15, Ch7 L18, Ch8 L21, Ch9-10 L24, Ch11-13 L27, Ch14-18 L30 | `PlayerEmpireData.GetHighestCampaignChapterAllowed` (`PlayerEmpireData.cs:349-365`) | Current/next campaign chapter in legacy detail row | wired/displayed |
| Academy | 30 | Research slots: L1-14 = 1, L15-24 = 2, L25-30 = 3 | `BuildingEffects.SyncAcademySlots` (`BuildingEffects.cs:114-118`) and `AcademyResearchSandbox` | Current and next slot count in detail sheet | wired/displayed |
| Embassy | 30 | L1-5: 1 charge/day, -10 min/charge; L6-10: 2, -20; L11-15: 3, -30; L16-20: 4, -40; L21-25: 5, -50; L26-30: 6, -60 | `BuildingEffects.EmbassyHelpCharges` and `EmpireEmbassyHelp.ReductionMinutesPerChargeForBand` (`BuildingEffects.cs:18`, `EmpireBuildingDetailCopy.cs:225-231`) | Current and next help charges/time in detail sheet | wired/displayed |
| Tree of Knowledge | 30 | L1-5 1% evolution discount; L6-10 2%; L11-15 3%; L16-20 4%; L21-25 5%; L26-30 6% | `CollectionEvolutionRules` (`CollectionEvolutionRules.cs:38`) | Current and next discount in detail sheet | wired/displayed |
| Prison | 30 | L1-5 1% skill-up discount; L6-10 2%; L11-15 3%; L16-20 4%; L21-25 5%; L26-30 6% | `CardProgressionService` (`CardProgressionService.cs:105,195`) | Current and next discount in detail sheet | wired/displayed |
| Guild Hall | 1 | No approved numeric building effect | No gameplay consumer found; Guild Hall is the guild entry point | Detail may show “No active effect”; no invented next value | gap / intentional no-effect |

## Gaps

- Guild Hall has no approved numeric effect or gameplay consumer. Do not enable or display an invented value. Effort to add a real owner-approved effect: **8–16 hours**, including economy decision, consumer, persistence/contract review, UI, and tests.
- Castle, Barracks and Gate use the legacy Gold/campaign progression path rather than the Materials ladder. This is a real consumer path, not a missing effect; the ladder config does not replace those formulas.

## Files checked

- `Assets/Scripts/Empire/EmpireBuildingRoster.cs`
- `Assets/Scripts/Empire/BuildingEffects.cs`
- `Assets/Scripts/Empire/EmpireBuildingEffectLogic.cs`
- `Assets/Scripts/Empire/EmpireBuildingDetailCopy.cs`
- `Assets/Scripts/Empire/PlayerEmpireData.cs`
- `Assets/Scripts/Empire/EmpireConstructionRules.cs`
- `Assets/Scripts/Save/CardProgressionService.cs`
- `Assets/Scripts/Save/CollectionEvolutionRules.cs`
- `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs`
- `Assets/Resources/Config/building_effects.json`
- `Assets/Resources/Config/empire_building_tiers.json`