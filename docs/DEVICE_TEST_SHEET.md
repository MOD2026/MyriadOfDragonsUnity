# Device test sheet: Myriad of Dragons RC on a real Android phone

For the owner's own phone and the RC APK. About 15 minutes for the walkthrough, 15 more for the device checks. Tick as you go, then send the report block at the end. Nothing here asks for a password, a payment or an account. The game is landscape only (16:9 art), so hold the phone sideways.

Not in this build on purpose (do not report as missing): Guild, Chat, Mail, Friends, World Map, Cloud save and accounts, real-money purchases. The game starts as a guest.

## 1. Install (sideload the RC APK)

1. Get the RC APK file from CC13 or CU (the file name carries the RC number and the commit). Copy it to the phone: USB cable, or a cloud drive you already use. Do not download it from a site you do not know.
2. Phone Settings, Apps, Special access, Install unknown apps: allow your file manager (or browser) for this one install. You may turn it off again after. This is your phone's setting; the sheet does not change it for you.
3. Open the APK in the file manager and tap Install. If Play Protect asks to scan, let it scan.
4. First launch: the game may unpack data for a few seconds. Write down the time from tap to the first screen.
5. With a PC and `adb` instead: `adb install -r <file>.apk`, with the phone in USB debugging mode.
6. To start from a clean state: Settings, Apps, Myriad of Dragons, Storage, Clear storage (this deletes the local save; it is a test phone action only).

## 2. The 15-minute walkthrough (do it in this order)

Tick each line. Photograph anything that looks wrong (section 5).

- [ ] 1. **Consent (Privacy choices).** First screen. Tap DECLINE (the privacy-friendly default). The Home or landing must appear. Note: text readable, buttons reachable.
- [ ] 2. **Age gate.** Enter a date of birth for an adult. Check the keyboard does not cover the field; MM and YYYY hints are readable.
- [ ] 3. **Language.** Open Settings, Language. Switch to English, then to one more (ms or zh-Hans). Come back to English. Note any cut or untranslated text.
- [ ] 4. **Story.** Play the prologue and the first story scenes. Check the dialogue box and the SKIP/AUTO controls fit on screen.
- [ ] 5. **First battle with the tutorial.** Follow the hints. Place the cards by dragging and by tapping. Watch the fight. Check the hint text does not cover your cards.
- [ ] 6. **Victory.** The result screen: level-up, rewards, CONTINUE. Tap CONTINUE.
- [ ] 7. **Home.** The castle view: see snow or weather, people walking, building labels. Tap a building and a bubble if one shows.
- [ ] 8. **Cards.** Open the collection, pick a card, look at the stats and the Evolution panel.
- [ ] 9. **Deck and Lineup, AUTO.** Open Lineup, tap AUTO (or RECOMMENDED). The board must fill. Go to Deck and save.
- [ ] 10. **Shop.** Open Card Packs, tap a pack and read the odds. Do not buy anything (no purchases in this build). Check Supplies.
- [ ] 11. **Daily login.** Open Quests. Claim if it offers a claim.
- [ ] 12. **Settings.** Open Audio, Display, Notifications, Language, Account, Help. Tap COPY DIAGNOSTICS in Help (section 6).
- [ ] 13. **Quit and reopen.** Close the app from the recent-apps list, open it again. Check you are back at Home with the same level and deck, and that no screen repeats the age gate.

## 3. Device behaviours checklist

For each: write PASS, FAIL or N/A and a short note.

- [ ] **Back button / gesture on every page:** Home, Story, Battle placing, Cards, Lineup, Deck, Shop, Quests, Settings (every sub-page), Spells, Vanguard, Events, Battle Pass, popups. It must go back one step, never exit by surprise, never freeze. On Home it should ask or stay (note what happens).
- [ ] **Rotate:** turn the phone to the other landscape side: the game must follow and keep its layout. Try portrait: the game must stay landscape.
- [ ] **Lock and unlock:** press power during a menu, wait 10 s, unlock. Repeat during a battle. The game must resume, not restart.
- [ ] **Notch and cut-out:** with the camera hole or notch on the left or right, check the top bar (wallet, avatar), the back button and the bottom buttons are fully visible and not under the cut-out or the gesture bar.
- [ ] **Low battery:** with the phone under 15% or in battery saver, play a battle: note frame feel and any warning pop-up covering the game.
- [ ] **Airplane mode:** switch it on before opening the app: the game must still start, play offline and not show a network error screen. Switch it on mid-session: same.
- [ ] **30 s in background:** press Home during a battle and during the shop, wait 30 s, return. Resumes where you were, sound not stuck.
- [ ] **Volume buttons:** change volume in a menu and in a battle: sound follows. Mute: the game is silent.
- [ ] **Notifications / interruptions:** if a call or message arrives, the game pauses safely.
- [ ] **Heat and battery:** after 15 minutes, note how warm the phone is and how much battery was used.

## 4. Performance feel

After the walkthrough, rate the frame feel from 1 to 5 for: Home, a battle, Cards/Shop menus.

| Score | Meaning |
|---|---|
| 5 | Smooth, no stutter |
| 4 | Rare small stutter |
| 3 | Noticeable stutter in some places |
| 2 | Often choppy |
| 1 | Hard to play |

Free RAM: Settings, Battery and device care (or Device care), Memory: write the "available" figure before opening the game and again right after the walkthrough.

## 5. What to photograph

Use the phone's screenshot (power + volume down). Take one of each:

1. Consent screen and age gate.
2. Home with weather and people visible.
3. Battle placing (cards in the tray) and the battle in progress.
4. Victory result screen.
5. Cards (with a card selected), Lineup after AUTO, Deck.
6. Shop Card Packs and its odds window.
7. Settings, Help page.
8. Any screen where text is cut, overlaps, is in the wrong language, or a button is hard to reach.
9. Any screen under the notch or the gesture bar.

Do not photograph anything with your email, phone number or accounts in view.

## 6. How to copy diagnostics (WH-281)

1. Settings, then Help, then COPY DIAGNOSTICS.
2. Paste into a note or a message to yourself. It holds five lines: App version, Device, OS, Language, Player (a hash, not your id).
3. It does not include free RAM, frame feel or crash text: add those yourself from the report block below.

## 7. Report block (copy, fill, send to CC13)

```
DEVICE REPORT
Device model:
Android version:
Free RAM before / after (MB):
App version (from diagnostics):
First launch, tap to first screen (s):
Frame feel 1-5: Home __  Battle __  Cards/Shop __
Crashes or freezes (screen, what you did, time):
Back button: PASS / FAIL (pages that failed):
Rotate / lock-unlock: PASS / FAIL
Notch / cut-out: PASS / FAIL (screens affected):
Low battery / battery saver: note
Airplane mode: PASS / FAIL
30 s background: PASS / FAIL
Volume / mute: PASS / FAIL
Text cut or wrong language (screen, language):
Diagnostics pasted below:
```

Report only what you saw. No reward is promised for testing.
