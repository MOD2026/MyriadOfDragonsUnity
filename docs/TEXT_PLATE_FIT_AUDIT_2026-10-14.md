# Text-versus-plate fit audit

Checkout: `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`
Audited HEAD: `6b664b8b2f573f357268ad8623316c2586706d70`.
Read-only source/PNG inspection; Unity was not launched and no visual pass/fail is claimed.

## Presenter inventory

| Screen / presenter | Text rect evidence | Geometry and text policy | Plate evidence |
|---|---|---|---|
| Events / `EventsPresenter.cs` | 53, 75-88, 94-145 | Hand-set title 560x56, event name 1728x92 at 64px, countdown 600x54; event name Wrap/Truncate; helper defaults Overflow and no best-fit | Battle Pass/event kit sprites are loaded, but no field manifest is consumed |
| Avatar / `AvatarPresenter.cs` | 228-266, 283-307, 337 | Hand-set name 800x56, level 400x42, card name 470x40, combat copy 476x110, medallion 106x106; card name horizontal Overflow; spell label best-fit 16-22 | `Avatar_NamePlate_Empty.png` 501x207; `Avatar_Overview_Medallion.png` 150x150; fields are not derived from either |
| Campaign / `CampaignMapPresenter.cs` | 2403-2452, 2616-2622, 2782-2802, 2901-2904, 3177-3178; `CampaignMapPresenter.TwoLevel.cs` 669-684 | Hand-set stage title 200x52, enemy 236x84, reward 116x84; status best-fit 22-28; stage/node text can Overflow | `Campaign_StagePanel_FrameRing.png` 544x845; `Campaign_StageInfo_FrameRing.png` 501x283; no field manifest |
| Shop / `ShopPresenter.cs`, `.Kit.cs` | 1666-1714; kit 16-39,113,137,333 | Generic text helper uses 280x80; status/pity strings are dynamic; no measured plate fields | `ShopV1/shop_status_bar_cover_v2.png` 1920x1080; cover/background only |
| Guild Offices / `GuildHallManagementPresenter.cs` | kit construction and label helpers | Hand-set labels over kit sprites; role/name/status strings dynamic; no field manifest identified | Guild Offices kit loaded by name; fields not measured |
| Spell Loadout / `SpellLoadoutPickerPresenter.cs` | 280-405, 444-445, 506-578, 596-597 | Hand-set 300x40 and row rects; names/effects/lock requirements use Wrap or Overflow; description Wrap/Truncate | No field manifest consumed |
| Collection / `CollectionPresenter.cs` | 160,184,226,386-432,456-490,811-857,1155-1168 | Tile labels and detail fields are hand-set; many Overflow sites; `Class.ToString()` and `Evo {n}` are developer-shaped strings | Card frames/shells loaded separately; no field manifest |
| Deck Builder / `DeckBuilderPresenter.cs` | 294-307, 416-436, 471-501 | Hand-set board/lane/card fields; skill 470x150 and hint 470x76 Wrap; long values truncate or wrap | DeckBuilder kit shell not used to derive fields |
| Daily Login / `DailyLoginQuestsPresenter.cs` | 467-479, 543-560, 588-591, 611-711 | Hand-set runtime rows; 24px quest/progress/reward fields; dynamic copy has no measured field contract | `DailyLoginQuestsV1/daily_login_quests_landscape_v1.png` 1672x941 |
| Settings / `SettingsPresenter.cs` | 307-321,348-422,462-480,507-525,560-571,603-659,741-749 | `SetPx` rows/buttons; 22-30px; version uses Overflow; account/copy may exceed rows | `Settings_RestoreDefaults_Button_Empty.png` 616x124; text independent |
| Empire / `EmpirePresenter.cs` | state/building/expedition label helpers and kit sites | Hand-set labels over state/building art; dynamic names/status; no manifest | Empire kits loaded by name; fields not measured |
| Frontier / `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs` | runtime label/status/requirement helpers | Hand-set/generic helpers; enum/status/developer strings are overflow risks | CC10 atlas/cell art; no field manifest |
| Story / `StoryOverlayPresenter.cs` | story copy/speaker label creation | Runtime rectangles; narrative strings variable; no field manifest | Story art/portraits loaded separately |
| Avatar spell subview / `AvatarPresenter.cs` | 283-294 | Best-fit exists but bounded 16-22px and still independent of shell | No field manifest |

There is no `StoryPresenter.cs` or `SpellLoadoutPresenter.cs` at this HEAD; the actual implementations are `StoryOverlayPresenter.cs` and `SpellLoadoutPickerPresenter.cs`.

## Top 15 static-risk ranking

| Rank | Screen | Evidence and risk |
|---:|---|---|
| 1 | Events / Battle Pass | 1728x92 event name at 64px, dynamic string, no measured field manifest, helper Overflow |
| 2 | Avatar | Dynamic identity/card copy on 501x207/150x150 plates with independent 800x56/470x40/106x106 fields |
| 3 | Campaign stage detail | 501x283 modal with 200x52 title, 236x84 enemy and 116x84 reward fields; arbitrary data strings |
| 4 | Shop | Dynamic status/pity text through generic 280x80 helper over kit art |
| 5 | Guild Hall Offices | Dynamic role/name/status copy over kit sprites without field manifest |
| 6 | Spell Loadout | Spell names/effects/lock requirements use Overflow or Wrap inside fixed fields |
| 7 | Collection | `Class.ToString()`, evolution and `IN DECK` labels use tile-sized Overflow fields |
| 8 | Deck Builder | Skill/bonus/hint strings use small fixed rectangles; truncation is possible |
| 9 | Daily Login / Quests | Dynamic quest copy/progress in fixed 24px rows |
| 10 | Settings | Version/account strings are open-ended; several rows/buttons hand-sized |
| 11 | Empire | Dynamic building/state/expedition strings over independent kit fields |
| 12 | Frontier | Enum/status/requirement strings can print developer-shaped values |
| 13 | Story | Variable narrative copy with no field manifest |
| 14 | Campaign map nodes | Stage titles are manually centered in 200x52 fields |
| 15 | Avatar spell subview | Best-fit can shrink to 16px, but field remains shell-independent |

## Manifest conclusion

No requested presenter was found consuming a manifest that defines text field rectangles. Kit libraries expose sprite names/shells, not measured text fields. The plates most needing an explicit manifest are Events/Battle Pass hero and season plates, Avatar name/overview/medallion, Campaign stage-info, Shop status/pity, Guild Offices, Spell Loadout detail, and Daily Login rows. This is an audit only; no fix is guessed.

## Preserved unrelated dirty state

At audit time, unrelated modified paths were `Assets/Resources/UI/BattleArenaV3/BA_StageFloor.png.meta`, `Assets/Scripts/UI/BattleArenaV3Layout.cs`, `Assets/Scripts/UI/BattleArenaV3View.cs`, `Assets/Scripts/UI/BattleFormationV3Layout.cs`, `Assets/Scripts/UI/GameBootstrap.cs`; untracked files were `last_test_evo_a_results.txt`, `last_test_evo_b_results.txt`, `last_test_evo_results.txt`, `last_test_fr32_evolution_results.txt`, `last_test_vs_a_results.txt`, and `last_test_vs_b_results.txt`. None was staged or changed.
