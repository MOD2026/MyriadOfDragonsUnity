# ST batch: Play listing, closed-test variant (MT-157b)

Source: `docs/PLAY_LISTING_PACKAGE/en_closedtest/` (new). Targets: ms and zh-Hans, one paste block. The approved full-feature listing stays in `docs/PLAY_LISTING_PACKAGE/en` and the other locale folders for the public launch; nothing there was changed.

## 1. Where the files are

- English closed-test variant: `docs/PLAY_LISTING_PACKAGE/en_closedtest/{title,short_description,full_description,release_notes,screenshot_captions}.txt`.
- This batch: `docs/ST_BATCH_LISTING_2026-11-02.md` (replaces the earlier zh-Hans-only version).
- When ST returns: files go to `docs/PLAY_LISTING_PACKAGE/ms_closedtest/` and `zh-Hans_closedtest/` (same five file names), checked by the script in section 4, then committed by MT.

## 2. What the English describes, against `Assets/Resources/Config/release_flags.json`

Every network flag is false in the build (`social_network, realm, wallet, store_iap, account, mail, guild, chat, friends, safety, daily_login, world_map, memory_expedition, vein_relay`). Two flags are true: `battle_motion_v2` and `battle_3d_figures`.

| Described in the closed-test listing | Basis |
|---|---|
| 3D Empire city, tap your buildings | the 3D Home in the build; Home is offline |
| Dark fantasy campaign with story chapters and stages (no chapter numbers, no count) | the chapter cap waits for MS-77 and the owner's check; the text says only "chapters" |
| Three-lane card battles with 3D figures | `battle_3d_figures: true` |
| Deck builder, lineup, AUTO, evolution, spells | local features, no flag |
| Daily quests | the Quests screen opens offline; the text says only "check your daily quests" (no reward, no daily-login claim, because `daily_login` is false) |
| Card packs in the Shop with in-game currency | the Shop opens; `store_iap` is false, so no real-money buying is mentioned |
| Single device, offline, no account | `social_network`, `account`, `realm` all false |

Not mentioned (checked by script, section 4): Guild, chat, mail, friends, World Map, Google or Facebook sign-in, cloud save, accounts, real-money purchases, Google Play Billing.

## 3. Prompt to paste to ST (one block)

```
ST BATCH LISTING 2026-11-02 (MT-157b): Google Play listing, Malaysia closed test, English source to Malay (ms) and Simplified Chinese (zh-Hans)
Task: translate the five items below for the Google Play store page into BOTH languages. Natural store-page wording, not word for word; same facts, no new claims, no rewards or promises. Do not add features that are not in the English (the closed-test build has no accounts, chat, guild, mail, cloud save or real-money purchases, and the English does not mention them).
Hard limits (Google Play counts characters; one Chinese character counts as 1): title 30; short description 80; full description 1500; release notes 500; each screenshot caption 80, exactly 8 captions in the same order.
Keep exactly as in English (do not translate): Myriad of Dragons, Bridged, Android.
Malay (ms): keep the English game words Empire, Avatar, Deck and AUTO as the approved ms listing does (for example "Bina Empire anda, sediakan deck anda dan pimpin Avatar"). Chinese (zh-Hans): use these in-game terms exactly: Empire=帝国 (not 王国), Avatar=化身, Deck=卡组, Cards=卡牌, Shop=商店, Quests=委托.
Glossary (same as the game's own tables):
ms: Gold=Emas; Stamina=Stamina; Materials=Bahan; XP=XP; Gems=Permata; Battle Pass=BATTLE PASS; Guild=GUILD
zh-Hans: Gold=金币; Stamina=体力; Materials=材料; XP=经验; Gems=宝石; Battle Pass=战令; Guild=公会; Avatar=化身; Deck=卡组; Cards=卡牌; Quests=委托; Events=活动; Shop=商店; Vanguard=先锋; Loadout=配置; Empire=帝国
Short description: the approved Malay text is "Bina empayar, arahkan kad dan hadapi perang fantasi gelap.". Use exactly that for ms. For zh-Hans translate it with 帝国 (the old machine translation was "建立王国，指挥卡牌，迎战黑暗奇幻战争。", with 王国: do not reuse it).
Do not use the words demo, unavailable, not available or coming soon in any language (the store checker rejects them).
Return ONE JSON object and nothing else:
{ "ms": { "title": "...", "short_description": "...", "full_description": "...", "release_notes": "...", "screenshot_captions": ["1","2","3","4","5","6","7","8"] },
  "zh-Hans": { "title": "...", "short_description": "...", "full_description": "...", "release_notes": "...", "screenshot_captions": ["1","2","3","4","5","6","7","8"] } }

=== TITLE
Myriad of Dragons

=== SHORT DESCRIPTION
Build your Empire. Command cards. Face a dark fantasy war.

=== FULL DESCRIPTION
Myriad of Dragons is a mobile fantasy card battler by Bridged for Android. This closed test lets you play the early game on one device, offline, with no account.

Build your Empire in a living 3D city and lead your Avatar through a dark fantasy campaign of story chapters and stages.

Fight three-lane card battles with 3D figures. Place your cards, set your lineup and watch the clash unfold. Shape your collection in the deck builder, evolve your cards and equip spells to change how each battle plays out.

Check your daily quests and open card packs in the Shop with in-game currency.

What to try in this test:
- Explore the 3D Empire and tap your buildings.
- Play the opening story and your first battles.
- Build a deck, set your lineup and try AUTO.
- Evolve a card and equip spells.
- Tell us where text is cut, wrong or hard to read.

Your progress stays on this device. Thank you for helping us test.

=== RELEASE NOTES
Closed test build. Explore the 3D Empire, the dark fantasy campaign, three-lane card battles, the deck builder, evolution and spells. Progress stays on this device.

=== SCREENSHOT CAPTIONS (8, keep the order)
1. Home: Build your Empire.
2. Chapters: Choose your battle.
3. Battle: Command your cards.
4. Cards: Shape your collection.
5. Deck builder: Set your lineup.
6. Shop: Explore available offers.
7. Spells: Shape your magic.
8. Story: Lead your Avatar.
```

## 4. Limits and checker results (script-verified)

English closed-test variant, longest value per file in characters:

| File | Limit | en_closedtest |
|---|---|---:|
| title | 30 | 17 |
| short_description | 80 | 58 |
| full_description | 1500 | 912 |
| release_notes | 500 | 164 |
| screenshot_captions | 80 per line | 31 |

- `python -I tools/check_listing.py` on the 17 approved folders: **PASS** (17 languages, 85 files, 8 captions per language). It does not know the new folder, so the same limits plus the banned words (demo, unavailable, not available, coming soon) were run by script on `en_closedtest`, with the full-description limit set to 1500: **all five files OK**, 8 captions.
- A topic scan on `en_closedtest` for guild, chat, mail, friend, world map, google, facebook, cloud, billing, purchase, real-money, sign-in and login found **none**.
- After ST returns, the same script runs on `ms_closedtest` and `zh-Hans_closedtest` before any commit.

## 5. One caption set for all languages

The 8 captions follow the 8 screens (Guild and World Map are hidden and not used): 1 Home, 2 Chapter hub or campaign map ("Chapters"), 3 Battle clash, 4 Cards with evolution, 5 Deck builder (Lineup), 6 Shop card packs, 7 Spell Library ("Spells"), 8 Story. New en captions: 2, 5 and 7; the others reuse the approved wording. The current ms and zh-Hans caption files describe a different set and are replaced with this one.

## 6. Screenshots (image spec and capture status)

1920x1080, PNG, 24-bit RGB, no alpha, from the real build only (Windows exe, the owner's save; copy-first save rule, `capture.lock`, byte-check restore). Unity's `shot` writes RGBA, so each file is checked for alpha 255 and flattened to RGB. Check script (prints OK or FAIL per file):

```
python -I -c "import sys,glob;from PIL import Image
for f in sorted(glob.glob(sys.argv[1]+'/*.png')):
    im=Image.open(f);a=im.getchannel('A').getextrema() if im.mode=='RGBA' else None
    ok=im.size==(1920,1080) and im.mode=='RGB'
    print('OK  ' if ok else 'FAIL',f,im.size,im.mode,'alpha',a)" <folder>
```

Flatten (only if alpha is 255 everywhere): `Image.open(f).convert('RGB').save(f)`.

**Status: NOT CAPTURED.** It needs a real build whose autopilot starts (the RC5 capture build did not in MT-171; integration now has CR-489) and the CR clash route for shot 3; the Chapters hub shot needs MS-72 in the build. No "Development Build" watermark, debug text or text over text may show; cropping is not allowed, so the watermark must be hidden by the build.

## 7. Decisions recorded (CC13)

1. Closed-test variant written (this batch). The approved listing stays for the public launch.
2. One caption set for all languages.
3. Chinese uses 帝国 for Empire.
4. The ST return is not an approval: the owner or CC13 approves the Chinese and Malay text before it is pasted into Play Console.
