# IARC answers draft

Owner submission draft; verify the final shipped build and complete the platform questionnaire. This is not a legal or age-rating determination.

| Questionnaire topic | Draft answer | Evidence |
|---|---|---|
| Violence | Yes: fantasy combat is a core activity. | Combat code is under `Assets/Scripts/Battle/` and `Assets/Scripts/Combat/`; dark-fantasy spell/combat art is represented in `Assets/Resources/UI/SpellObjects3DV1/SpellObjects3DV1_MANIFEST.json`. |
| Blood/gore detail | UNKNOWN pending final art review; this static audit does not establish the IARC severity category. | The project proves fantasy combat, but filenames/code do not determine the visual rating. |
| User-generated content / chat | Yes: guild/social chat is available, with moderation/reporting contracts. | `docs/STORE_FORMS_2026-10-21.md:33-34`; `Assets/Scripts/Social/ISocialService.cs:35-49`; `Assets/Scripts/Social/SocialValidation.cs`; `Assets/Tests/Editor/SocialFoundationTests.cs:302-326`. |
| In-app purchases | Yes: virtual Gems and Play Billing purchases. | `Packages/manifest.json:12`; `Assets/Scripts/Purchasing/UnityIapProvider.cs:11-74`; `docs/STORE_FORMS_2026-10-21.md:50`. |
| Random rewards / loot boxes | Yes: packs use randomized rarity outcomes plus pity/floor rules. | `Assets/Scripts/Save/CollectionPackOdds.cs:9-45`; `Assets/Scripts/Save/CollectionPackReceiptService.cs:213-265`. |
| Odds disclosure | Yes in the implemented Shop purchase surface, subject to final runtime verification. | `Assets/Scripts/UI/ShopPresenter.Kit.cs:197-198` creates `ODDS & CONTENTS`; `:272-305` opens and populates the odds overlay before purchase. |
| Gambling with real-money prizes | No evidence of cash prizes, cash-out, wagering, or exchangeable real-money rewards; purchases grant in-game products/currency. | `docs/STORE_FORMS_2026-10-21.md:50`; purchase code under `Assets/Scripts/Purchasing/`. Confirm against the frozen catalog and Play Console products. |
| Location sharing | No location feature or permission found in the inspected sources/custom manifest. | `Assets/Plugins/Android/AndroidManifest.xml:2-4` declares no permissions; static source audit found no location API usage. |

## Owner checks before submission

- Review final battle/spell art and choose the exact violence/blood answer.
- Confirm chat age controls, moderation, reporting, and UGC handling in the shipped configuration.
- Confirm every paid pack purchase surface shows odds before the purchase action.
- Submit after the release AAB and Play product catalog are frozen.
