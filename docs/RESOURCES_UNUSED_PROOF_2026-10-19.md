# Resources unused-art proof (CC13, 2026-10-19)

Method: each file under Assets/Resources/UI/Icons was checked for its file name (extensions stripped) in every .cs/.json/.txt/.csv under Assets (Tests excluded) and its Unity GUID in every .asset/.prefab/.unity/.mat/.controller/.anim/.asmdef/.preset/.json/.cs/.txt in the project: 47 of 67 files have NO name hit and NO GUID hit. The only Resources.LoadAll in Assets/Scripts is CardTileCompositionV1 (CardTiles), so no folder loader reaches Icons. Moved with git mv (history kept) to TO_REVIEW/UNUSED_ART_CANDIDATES/Icons/ (47 files, 59.6 MB source; about 5 MB packed, the whole Icons folder is 5.4 MB in the BuildReport). Restore by moving back with the .meta.

| file | MB |
|---|---|
| avatar_andras_sovereign.png.png | 2.43 |
| avatar_ktini_lord.png.png | 2.58 |
| avatar_pnevmas_archon.png.png | 2.50 |
| battle tab.png | 1.54 |
| bg_campaign_act1_outpost.jpg.png | 2.90 |
| bg_campaign_act2_ktini.jpg.png | 3.18 |
| bg_campaign_act3_andras.jpg.png | 2.42 |
| bg_campaign_act4_pnevmas.jpg.png | 2.31 |
| bg_campaign_act5_olympus.jpg.png | 3.12 |
| bg_panel_fullscreen.png | 1.26 |
| bg_story_war_room.jpg.png | 2.32 |
| bg_title_splash.png | 0.81 |
| btn_close_x.png | 0.13 |
| btn_login_primary.png | 0.40 |
| building nameplates.png | 1.66 |
| dragon_coin_darken.png | 0.48 |
| empire tab.png | 1.49 |
| icon_class_charisma.png | 0.54 |
| icon_class_strong.png | 0.55 |
| icon_class_tough.png | 0.71 |
| icon_daily_calendar.png | 0.63 |
| icon_element_andras.png | 0.24 |
| icon_element_ktini.png | 0.17 |
| icon_element_pnevmas.png | 0.26 |
| icon_flags.png | 0.22 |
| icon_food.png | 0.32 |
| icon_mail.png | 0.58 |
| icon_quest_scroll.png | 0.63 |
| knighted.png | 0.19 |
| npc_kyra_merchant.png.png | 2.29 |
| npc_nikator_advisor.png.png | 2.44 |
| npc_pythia_oracle.png.png | 2.25 |
| npc_vulkanos_smith.png.png | 2.41 |
| player profile frame.png | 1.87 |
| social tab.png | 1.27 |
| top hud backing.png | 1.40 |
| ui_badge_red.png | 1.26 |
| ui_dialogue_box.png.png | 2.79 |
| ui_dimmer_overlay.png | 0.06 |
| ui_flag_bearer_captured.png | 0.87 |
| ui_flag_bearer_slot.png | 0.86 |
| ui_grid_slot.png | 0.21 |
| ui_modal_window.png | 1.65 |
| ui_panel_modal.png | 0.64 |
| ui_social_btn_plate.png | 0.19 |
| ui_vip_badge.png | 0.27 |

Correction: icon_settings_gear.png was moved back: HomeLayoutRegressionTests.cs:68 loads it (the first scan excluded Tests). 46 files stay out.

Other folders (Effects, Standees, Empire, PassKit, VFX): NOT proven; protected until a key-level proof exists.
