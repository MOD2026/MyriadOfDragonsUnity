# ST batch 2026-11-02 (MT-189): keys used in code and missing from en.json

Source: `StringTable.T/F("key", "default")` calls under `Assets/Scripts` at the MT-189 base HEAD; `LocalisationRuntimeTests.EveryKeyTheCodeAsksFor_IsInEnJson` fails because 52 keys are not in `en.json`. The game shows the code's English default for them today, so players see English, never a raw key. `en.json` is NOT changed yet: adding keys only to English would make `EveryLanguageTable_HasExactlyTheSameKeysAsEnglish` fail for every language. After the ST return: add the 52 keys to en.json (English default below), ms.json and zh-Hans.json in one commit with `tools/merge_st_content.py`. The 14 languages that are not offered in the closed test still lack them; that test and `NoTranslatedValueOverTwelveCharacters_EqualsTheEnglish` need ST for those 14 or an owner decision to limit them to the offered languages.

## Prompt to paste to ST (one block)

```
ST BATCH 2026-11-02 (MT-189): keys the game code asks for that are not in en.json yet, ms and zh-Hans
Task: translate the English below into Malay (ms) and Simplified Chinese (zh-Hans). Natural game UI wording, no new claims.
Rules: keep the keys exactly; keep {0} {1} placeholders, numbers and "+" signs exactly; the limit is "max N chars"; labels on buttons and chips as short as possible. Keep Myriad of Dragons, Bridged, Android in English. Do not use the words demo, unavailable, not available or coming soon.
Glossary (use exactly):
ms: Gold=Emas; Stamina=Stamina; Materials=Bahan; XP=XP; Gems=Permata; Battle Pass=BATTLE PASS; Guild=GUILD
zh-Hans: Gold=金币; Stamina=体力; Materials=材料; XP=经验; Gems=宝石; Battle Pass=战令; Guild=公会; Avatar=化身; Deck=卡组; Cards=卡牌; Quests=委托; Empire=帝国
Return TWO JSON objects, one per language, each { "key": "translation", ... } with all keys below: first ms, then zh-Hans. No other text.

=== LINES (key | English | file and limits)
about.ai_generated_content | Some art and 3D models in this game were created with AI tools (including Tencent Hunyuan 3D) and are labelled as AI-generated. | AboutCreditsCopy.cs; max 190 chars; for ms+zh-Hans
about.fonts | Fonts: Noto Sans, Cinzel Decorative, Inter and Lilita One. All are open-licence fonts; their OFL text files ship in Resources/Fonts. | AboutCreditsCopy.cs; max 198 chars; for ms+zh-Hans
about.support_email | Support: {0} | AboutCreditsCopy.cs; keep {0}; max 18 chars; for ms+zh-Hans
about.third_party_default | Unity engine and open-licence font notices are included with this build. | ComplianceModals.cs; max 108 chars; for ms+zh-Hans
about.third_party_notices | Third-party notices | AboutCreditsCopy.cs; max 28 chars; for ms+zh-Hans
avatarpresenter.attack_bonus | +{0} ATK | AvatarPresenter.cs; keep {0}; max 12 chars; for ms+zh-Hans
avatarpresenter.avatar_cap | Avatar cap  {0} | AvatarPresenter.cs; keep {0}; max 22 chars; for ms+zh-Hans
avatarpresenter.avatar_level_value | Avatar Level {0} / 50 | AvatarPresenter.cs; keep {0}; max 31 chars; for ms+zh-Hans
avatarpresenter.back_lane_bonus | Back  +{0} Energy per clash while alive | AvatarPresenter.cs; keep {0}; max 58 chars; for ms+zh-Hans
avatarpresenter.deck_slots_saved | Deck slots  {0}  (saved {1}/{0}) | AvatarPresenter.cs; keep {0} {1}; max 48 chars; for ms+zh-Hans
avatarpresenter.element_edge_bonus | Element edge  +{0}% lane ATK when your lane's majority element counters the lane it faces | AvatarPresenter.cs; keep {0}; max 133 chars; for ms+zh-Hans
avatarpresenter.front_lane_bonus | Front  +{0} ATK | AvatarPresenter.cs; keep {0}; max 22 chars; for ms+zh-Hans
avatarpresenter.health_bonus | +{0} HP | AvatarPresenter.cs; keep {0}; max 12 chars; for ms+zh-Hans
avatarpresenter.info_hp | HP | AvatarPresenter.Kit3D.cs; max 12 chars; for ms+zh-Hans
avatarpresenter.info_level | Level | AvatarPresenter.Kit3D.cs; max 12 chars; for ms+zh-Hans
avatarpresenter.info_max_level | Max level | AvatarPresenter.Kit3D.cs; max 13 chars; for ms+zh-Hans
avatarpresenter.info_slots | Slots | AvatarPresenter.Kit3D.cs; max 12 chars; for ms+zh-Hans
avatarpresenter.middle_lane_bonus | Middle  +{0} HP | AvatarPresenter.cs; keep {0}; max 22 chars; for ms+zh-Hans
avatarpresenter.starting_hp | Starting HP  {0} | AvatarPresenter.cs; keep {0}; max 24 chars; for ms+zh-Hans
avatarpresenter.turn_1_resource | Turn-1 Resource  {0} | AvatarPresenter.cs; keep {0}; max 30 chars; for ms+zh-Hans
battle.auto_tutorial_hint | Follow the guide: place the highlighted card. | GameBootstrap.cs; max 67 chars; for ms+zh-Hans
battlearenav3view.enemy | Enemy | BattleArenaV3View.cs; max 12 chars; for ms+zh-Hans
battlearenav3view.you | You | BattleArenaV3View.cs; max 12 chars; for ms+zh-Hans
campaign.chapter_gate_required | Reach Gate Lv {0} | CampaignChapterHubPresenter.cs; keep {0}; max 25 chars; for ms+zh-Hans
campaign.chapter_progress | {0}/{1} stages cleared | CampaignChapterHubPresenter.cs; keep {0} {1}; max 33 chars; for ms+zh-Hans
campaign.chapter_select | CHAPTERS | CampaignChapterHubPresenter.cs; max 12 chars; for ms+zh-Hans
campaign.chapter_stars | Stars {0} | CampaignChapterHubPresenter.cs; keep {0}; max 13 chars; for ms+zh-Hans
campaign.choose_chapter | Choose a chapter | CampaignChapterHubPresenter.cs; max 24 chars; for ms+zh-Hans
common.back | BACK | ShopPresenter.Kit.cs; max 12 chars; for ms+zh-Hans
dailyloginquestspresenter_kit.daily_login | DAILY LOGIN | DailyLoginQuestsPresenter.Kit.cs; max 16 chars; for ms+zh-Hans
dailyloginquestspresenter_kit.daily_quests | DAILY QUESTS | DailyLoginQuestsPresenter.Kit.cs; max 18 chars; for ms+zh-Hans
deckbuilderpresenter.average_cost | Average cost {0} | DeckBuilderPresenter.cs; keep {0}; max 24 chars; for ms+zh-Hans
deckbuilderpresenter.classes | Classes Warrior {0}  Strategist {1}  Knight {2}  Perfect {3} | DeckBuilderPresenter.cs; keep {0} {1} {2} {3}; max 90 chars; for ms+zh-Hans
deckbuilderpresenter.cost_curve | COST CURVE  AVG {0:0.0} | DeckBuilderPresenter.cs; keep {0:0.0}; max 34 chars; for ms+zh-Hans
deckbuilderpresenter.deck_counter | Deck: <color=#FFD700>{0}/{1}</color> Cards | DeckBuilderPresenter.cs; keep {0} {1}; max 63 chars; for ms+zh-Hans
deckbuilderpresenter.deck_info | DECK INFO | DeckBuilderPresenter.cs; max 13 chars; for ms+zh-Hans
deckbuilderpresenter.elements | Elements Andras {0}  Pnevmas {1}  Ktini {2} | DeckBuilderPresenter.cs; keep {0} {1} {2}; max 64 chars; for ms+zh-Hans
deckbuilderpresenter.in_deck | IN DECK | DeckBuilderPresenter.cs; max 12 chars; for ms+zh-Hans
deckbuilderpresenter.lane_strength | Lane strength  Front {0}/{1}  Middle {2}/{3}  Back {4}/{5} | DeckBuilderPresenter.cs; keep {0} {1} {2} {3} {4} {5}; max 87 chars; for ms+zh-Hans
deckbuilderpresenter.no_synergy | No active synergy | DeckBuilderPresenter.cs; max 25 chars; for ms+zh-Hans
deckbuilderpresenter.owned | OWNED | DeckBuilderPresenter.cs; max 12 chars; for ms+zh-Hans
deckbuilderpresenter.save | SAVE | DeckBuilderPresenter.cs; max 12 chars; for ms+zh-Hans
deckbuilderpresenter.stats | Cards {0}/{1}  Cost {2}  Avg {3:0.0}\nATK {4}  HP {5}\n{6}\n{7}\n{8}\nSynergy {9} | DeckBuilderPresenter.cs; keep {0} {1} {2} {3:0.0} {4} {5} {6} {7} {8} {9}; max 114 chars; for ms+zh-Hans
settings.copied | Copied | SettingsPresenter.cs; max 12 chars; for ms+zh-Hans
settings.off | OFF | SettingsPresenter.cs; max 12 chars; for ms+zh-Hans
settings.on | ON | SettingsPresenter.cs; max 12 chars; for ms+zh-Hans
settings.selected_language | Selected: {0} ({1}) | SettingsPresenter.cs; keep {0} {1}; max 28 chars; for ms+zh-Hans
shoppresenter.gems_amount | {0} Gems | ShopPresenter.cs; keep {0}; max 12 chars; for ms+zh-Hans
shoppresenter.gold_amount | {0} Gold | ShopPresenter.cs; keep {0}; max 12 chars; for ms+zh-Hans
shoppresenter_kit.randomized_rewards_see_odds | Randomized rewards. See ODDS & CONTENTS for exact chances. | ShopPresenter.Kit.cs; max 87 chars; for ms+zh-Hans
shoppresenter_kit.seven_possible_rewards_short | 7 POSSIBLE REWARDS | ShopPresenter.Kit.cs; max 27 chars; for ms+zh-Hans
spellloadoutpickerpresenter_library3d.damage | DAMAGE | SpellLoadoutPickerPresenter.Library3D.cs; max 12 chars; for ms+zh-Hans
```
