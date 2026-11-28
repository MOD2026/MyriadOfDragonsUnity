# Closed-test sign-up form: Google Form spec (MT-125)

For the owner to build in Google Forms himself. This form only collects who wants to test and which phone they use, so the owner can add their Gmail to the Play tester list. Bug reports are a separate flow (Settings > Send feedback in the game, and `docs/TESTER_FEEDBACK_FORM.md`).

No reward is promised anywhere on this form. Guild is not part of the first closed-test build (CR-424), so the form does not mention it.

## Form settings

- Title: **Myriad of Dragons: Android closed test sign-up**
- Collect email addresses: **off** (the Gmail address is a normal question below, so the owner controls the wording).
- Limit to 1 response: **off** (testers should not need to sign in to Google to answer; Gmail is typed in).
- Confirmation message: "Thank you. We will add your Gmail address to the Google Play tester list and send you the opt-in link. Adding people can take a day or two. No purchase is required and no reward is promised."
- Responses go to a Google Sheet that only the owner can open.

## Text above the form (paste into the form description)

> Myriad of Dragons is a dark-fantasy mobile card battler by Bridged. We are running a closed test on Google Play for Android phones and need testers who can keep the game installed and stay opted in for 14 consecutive days.
>
> To join, tell us the Gmail address you use on your Android phone, your phone model and Android version, and your country. We add the Gmail address to the Google Play tester list and then send you the opt-in link.
>
> No purchase is required. No reward is promised. You can leave the test at any time. Please do not send passwords, payment-card numbers or authentication tokens anywhere in this test.
>
> Please read the privacy note at the end of this form before you submit.

(Bahasa Malaysia copy of the same text: have the owner or a native speaker translate it; do not publish an unreviewed translation. The Malay recruitment text in `docs/TESTER_RECRUITMENT_KIT_2026-10-22.md` can be reused for the wording of the recruitment sentences.)

## Fields (in this order)

| # | Field label (exact) | Type | Required | Help text under the field | Validation |
|---|---|---|---|---|---|
| 1 | Gmail address used on your Android phone | Short answer | Yes | "Use the Google account that is signed in to Google Play on the phone you will test on. It must end in @gmail.com or be a Google Workspace address that signs in to Play." | Response validation: Text > Email address |
| 2 | Phone model | Short answer | Yes | "For example: Samsung Galaxy A54, Xiaomi Redmi Note 12. Settings > About phone." | none |
| 3 | Android version | Short answer | Yes | "For example: 13 or 14. Settings > About phone > Android version. The game needs Android 8 or newer." | none |
| 4 | Country | Dropdown | Yes | "Where you mainly use the phone." Options: Malaysia, Singapore, Other (please type below). | none |
| 4b | If you chose Other, which country? | Short answer | No | (shown only when "Other") | none |
| 5 | I agree that Bridged may contact me at the Gmail address above about this test, and may store the answers on this form for the test period. | Checkboxes: "I agree" | Yes | "You can ask us to delete your answers at any time: privacy@thebridged.co" | The form cannot be submitted unless ticked |

Notes for the owner:
- The game's minimum Android version is Android 8 (API 26) in the project (`PlayerSettings.Android.minSdkVersion`, see `Assets/Editor/AndroidReleaseBuild.cs`). Phones older than that cannot test; field 3 lets the owner filter them out before adding anyone.
- Country: the first test is Malaysia only per `docs/PLAY_LAUNCH_GUIDE.md`. The "Singapore / Other" options let the owner see interest without adding those people. Remove them if the owner prefers a Malaysia-only form.
- Do not add any question asking for a name, age, phone number, address, ID, or payment detail. Ages: the game has a 13+ age gate; if the owner wants to screen, add "I am 13 or older" as a required checkbox (not collected as a number).
- Play Console accepts testers as an email list or a Google Group (Test and release > Testing > Closed testing > Testers). Copy Gmail addresses from the response sheet into that list.

## Privacy note (paste at the end of the form, before the submit button)

> **Privacy note.** Bridged Pte Ltd (24 Bukit Batok Street 52 #14-02, Singapore 655290) collects your Gmail address, phone model, Android version and country through this form, only to add you to the Google Play closed-test tester list, to check your phone can run the game, and to contact you about the test. Your answers are stored in a Google Sheet that only the Bridged team can open; Google processes the form as our service provider. We do not sell your answers or use them for advertising. We keep them for 90 days after the closed test ends and then delete them. You can ask us to see, correct or delete your answers at any time by writing to privacy@thebridged.co. Do not put passwords, payment-card numbers or other secrets in any answer.

Owner decisions before publishing the form (the writer could not decide these):
1. Retention is set to 90 days after the closed test ends (`docs/RETENTION_SCHEDULE.md` has no row for tester sign-up responses, so the default for an unlisted item applies; the owner may shorten it, and must then change the note and delete the sheet on that date).
2. Whether the form also appears in Bahasa Malaysia (needs a reviewed translation).
3. The link to the privacy policy page, if the owner wants it in the note (the page is in `docs/WEBSITE/privacy.html`; use its final HTTPS URL once it is published).
4. Who is allowed to open the response sheet (the owner only, per the note).
