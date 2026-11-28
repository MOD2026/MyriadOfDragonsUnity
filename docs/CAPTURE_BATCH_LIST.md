# Capture batch (CR-381)
One Unity run: `powershell -ExecutionPolicy Bypass -File tools\cc13_capture_all.ps1` (wraps `tools\cc13_capture_run.ps1`; exits 3 when Unity is busy; results in `artifacts\cc13_all.xml` / `.log`).
Every capture is `MockProofCapture.<Test>`; the PNG is `artifacts\mock_<screen>_work\<screen>.png` (the folder also holds `rects.txt`, and the layer-check findings fail the test). Check `error CS` in the log before judging.

| Screen | Capture test | Output png |
|---|---|---|
| Home city (bubbles, props, ticker) | CaptureHomeCity | artifacts\mock_home_city_work\home_city.png |
| Home hex actions | CaptureHomeHexActions | artifacts\mock_home_hex_work\home_hex.png |
| World Map | CaptureRealmMap | artifacts\mock_realm_map_work\realm_map.png |
| World Map zoom | CaptureRealmZoom | artifacts\mock_realm_zoom_half_work\realm_zoom_half.png, artifacts\mock_realm_zoom_x15_work\realm_zoom_x15.png |
| World Map filmstrip | CaptureWorldMapFilmstrip | artifacts\mock_worldmap_filmstrip_work\worldmap_filmstrip.png (+ worldmap_t0/t1/t2.png) |
| Result progress | CaptureResultProgress | artifacts\mock_result_progress_work\result_progress.png |
| Level-up (level 5 / tier / non-tier) | CaptureLevelUp5, CaptureLevelUpTier, CaptureLevelUpNonTier | artifacts\mock_levelup_5_work\levelup_5.png, mock_levelup_tier_work\levelup_tier.png, mock_levelup_nontier_work\levelup_nontier.png |
| Command Circuit | CaptureCommandCircuit | artifacts\mock_circuit_work\circuit.png |
| Campaign map | CaptureCampaignLevelOne | artifacts\mock_campaign_level1_work\campaign_level1.png |
| Campaign stage popup | CaptureCampaignStagePopup | artifacts\mock_campaign_popup_work\campaign_popup.png |
| Campaign map with stars | CaptureCampaignStars | artifacts\mock_campaign_stars_work\campaign_stars.png |
| Deck | CaptureDeck | artifacts\mock_deck_work\deck.png |
| Cards | CaptureCards | artifacts\mock_cards_work\cards.png |
| Lineup | CaptureLineup | artifacts\mock_lineup_work\lineup.png |
| Avatar | CaptureAvatar | artifacts\mock_avatar_work\avatar.png |
| Academy (building detail) | CaptureAcademy (new) | artifacts\mock_building_academy_work\building_academy.png |
| Battle placing | CaptureBattlePlacing | artifacts\mock_battle_placing_work\battle_placing.png |
| Battle combat | CaptureBattleCombat | artifacts\mock_battle_combat_work\battle_combat.png |
| Battle result (defeat) | CaptureBattleResult | artifacts\mock_battle_result_work\battle_result.png |
| Battle result (victory) | CaptureBattleVictory | artifacts\mock_battle_victory_work\battle_victory.png |
| Delete Account (steps 1-4, plus age / link / report modals) | CaptureAccountModals | artifacts\mock_modal_delete1_work\modal_delete1.png ... modal_delete4, mock_modal_age_work, mock_modal_link_work, mock_modal_report_work |
| Premium reveal 6 star (WH-228/229) | CapturePremiumReveal6Star (new) | artifacts\mock_packreveal_6star_work\packreveal_6star.png |
| Premium reveal 7 star | CapturePremiumReveal7Star (new) | artifacts\mock_packreveal_7star_work\packreveal_7star.png |

Notes: captures show one still frame (the 6/7-star ray fan and shimmer are motion, so the still shows the end state; judge motion on a device or from the filmstrip captures). Names for screens whose folder I did not open are inferred from the `Capture("name", ...)` call in each test.
