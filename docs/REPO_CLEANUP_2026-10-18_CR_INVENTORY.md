# Repo clean-up inventory, 2026-10-18 (CR-223 step 1: inventory only, nothing deleted)

Tree: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity. Integration branch: `ms/beta-metagame-surfaces-2026-09-29` @ f2579edd.

Proof method: corpus = every text source under Assets/, ProjectSettings/, Packages/, tools/ (.cs .json .txt .asset .unity .prefab .csv .xml .shader .asmdef .mat .controller .anim .yaml .ps1 .py; 14.4 MB). "name-ref" = the file basename (no extension) occurs case-insensitively anywhere in the corpus; "guid-ref" = its .meta GUID occurs in the corpus. A Resources.Load("dir/" + variable) can hide a reference, so an UNREFERENCED piece is only marked safe when it is also in a superseded/duplicate class; plain unreferenced pieces are listed for the owner.


## (a1) Pattern-named files in Assets (_v1 / _old / _CANDIDATE / _Retired / _Backup / Superseded)

Count: 175, total 131.86 MB. SAFE = neither name-ref nor guid-ref found (a name hit usually means a live `_v1` kit, e.g. `Chrome3DV1`).

| path | size | reason | safe | proof |
|---|---:|---|---|---|
| `Assets/Resources/UI/BattleLaunchV1/battle_launch_backdrop_landscape_v1.png` | 4192882 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/BattlePassV1/battle_pass_dual_track_landscape_v1.png` | 2230138 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/BazaarV1/bazaar_listing_tile_frame_v1.png` | 1097906 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/BazaarV1/bazaar_transaction_modal_chrome_v1.png` | 1557803 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/BazaarV1/bazaar_wallet_my_listings_panel_v1.png` | 1534449 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_map_path_backdrop_v1.png` | 2825486 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_stage_detail_modal_chrome_v1.png` | 1690463 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_stage_node_cleared_v1.png` | 879004 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_stage_node_locked_v1.png` | 863818 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_stage_node_playable_v1.png` | 1065391 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CampaignMapV1/campaign_stage_nodes_3state_atlas_v1.png` | 2400825 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_abyssal_horror_v1.png` | 220885 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_ancient_dragon_v1.png` | 228431 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_arcanemage_v1.png` | 260998 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_archangel_v1.png` | 274475 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_archer_dragon_v1.png` | 301504 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_archer_elf_v1.png` | 250799 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_barbarian_v1.png` | 301400 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_berserker_v1.png` | 262481 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_bunny_v1.png` | 251690 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_butcher_v1.png` | 266547 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_butterflyqueen_v1.png` | 274799 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_castle_lady_v1.png` | 271214 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_centaur_v1.png` | 191096 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_cleric_v1.png` | 298668 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_conquistador_v1.png` | 201921 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_corrupted_warrior_v1.png` | 258579 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_crimson_sorceress_v1.png` | 242689 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_cult_devotee_v1.png` | 240683 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_cursed_soldier_v1.png` | 210893 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_cyclops_v1.png` | 280192 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dark_elf_witch_v1.png` | 237194 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragon_helm_warrior_v1.png` | 277895 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragon_rider_v1.png` | 306640 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragon_tamer_v1.png` | 214908 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragon_v1.png` | 286089 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragonling_v1.png` | 232823 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_dragonqueen_v1.png` | 311917 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_drain_v1.png` | 261590 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_druid_v1.png` | 351373 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_eastern_sorcerer_v1.png` | 303636 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_elf_wanderer_v1.png` | 183424 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_elfangel_v1.png` | 279901 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_elven_high_lord_v1.png` | 269776 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_fire_golem_v1.png` | 205456 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_fire_mage_v1.png` | 317831 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_fire_worm_v1.png` | 265890 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_forest_fairy_v1.png` | 276233 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_forest_v1.png` | 258254 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_fox_v1.png` | 265658 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_frost_enchantress_v1.png` | 274373 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_giant_worms_v1.png` | 281878 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_glowing_sword_warrior_v1.png` | 285484 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_goblin_caster_v1.png` | 308936 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_goblin_shaman_v1.png` | 220710 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_goblin_witch_v1.png` | 200876 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_griffin_v1.png` | 288241 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_guardian_v1.png` | 321786 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_haroth_v1.png` | 270803 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_headhunter_v1.png` | 325462 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_hooded_rogue_v1.png` | 247482 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_iron_dragon_v1.png` | 270624 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_ladyinlake_v1.png` | 261334 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_leah_v1.png` | 291138 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_medusa_v1.png` | 303711 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_minotaur_v1.png` | 302009 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_mountain_harpy_v1.png` | 263284 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_necromancer_v1.png` | 322539 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_novice_knight_v1.png` | 259369 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_ogre_v1.png` | 284485 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_owl_keeper_v1.png` | 283207 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_pandora_v1.png` | 308269 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_persian_assassin_v1.png` | 319272 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_persian_immortal_v1.png` | 282705 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_persian_princess_v1.png` | 231235 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_phoenix_v1.png` | 268963 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_pirate_captain_v1.png` | 193580 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_princess_v1.png` | 271127 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_protector_v1.png` | 303047 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_reign_v1.png` | 250425 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_screaming_knight_v1.png` | 268726 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_sea_serpent_v1.png` | 207923 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_shaman_v1.png` | 255126 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_snake_archer_v1.png` | 267545 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_succubus_v1.png` | 304862 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_titan_axe_v1.png` | 262126 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_titan_chief_v1.png` | 286401 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_tribal_warrior_v1.png` | 246080 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_undead_pirate_v1.png` | 259032 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_undead_soldier_v1.png` | 265170 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_warrior_v1.png` | 285305 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_werewolf_v1.png` | 252747 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_witch_v1.png` | 339063 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_wolf_king_v1.png` | 345921 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_wood_wizard_v1.png` | 256546 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_art_zombified_captain_v1.png` | 284821 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/CardTiles/V1/card_tile_frame_v1.png` | 2717 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ChatSocialV1/chat_channel_icons_atlas_v1.png` | 778222 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ChatSocialV1/direct_messages_panel_chrome_v1.png` | 1480390 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/DailyLoginQuestsV1/daily_login_quests_landscape_v1.png` | 2133896 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/Empire/Buildings/academy_high_fidelity_v1.png` | 2017618 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/Empire/Buildings/barracks_high_fidelity_v1.png` | 2273974 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/Empire/Buildings/castle_high_fidelity_v1.png` | 2215725 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/Empire/Buildings/embassy_high_fidelity_v1.png` | 2086271 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/Empire/Buildings/treasury_high_fidelity_v1.png` | 2204702 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/Buildings/academy_isometric_v1.png` | 2354433 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/Buildings/quarry_isometric_v1.png` | 2372404 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/Buildings/storage_isometric_v1.png` | 2466660 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/Buildings/training_grounds_isometric_v1.png` | 2779503 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/Buildings/tree_of_knowledge_isometric_v1.png` | 2348932 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmpireBuildingDetailV1/empire_building_detail_popup_family_landscape_v1.png` | 2165668 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_all_quests_claimed_v1.png` | 384932 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_battle_pass_not_started_v1.png` | 81402 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_collection_filter_v1.png` | 475683 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_no_friends_v1.png` | 444472 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_no_guild_v1.png` | 343778 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EmptyStatesV1/empty_state_no_mail_v1.png` | 448130 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EnemyCrestsV1/enemy_crest_apprentice_v1.png` | 260834 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EnemyCrestsV1/enemy_crest_master_v1.png` | 280268 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EnemyCrestsV1/enemy_crest_novice_v1.png` | 253389 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EnemyCrestsV1/enemy_crest_titan_v1.png` | 291031 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/EnemyCrestsV1/enemy_crest_veteran_v1.png` | 297780 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FieldOperations/KIT_FIELD_OPERATIONS_V1_MANIFEST.json` | 14685 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_profile_action_icons_atlas_v1_rgba.png` | 1267910 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_relationship_state_icons_atlas_v1_rgba.png` | 1131467 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_roster_aligned_to_chat_v1.png` | 1636311 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_roster_aligned_to_chat_v1_native_1920x1080.png` | 2847040 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_roster_aligned_to_chat_v1_native_1920x1080_logo_removed_v3.png` | 2753805 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/FriendsV1/friends_screen_shell_v3_1671x941_rgba_CANDIDATE.png` | 1636311 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/GuildExpeditionV1/guild_expedition_shell_background_v1.png` | 3074161 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/GuildHallV1/guild_hall_state_emblems_atlas_v1.png` | 2274554 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/MailInboxV1/mail_attachment_state_panel_v1_rgba.png` | 1172463 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/Resources/UI/MailInboxV1/mail_inbox_shell_v1_rgba.png` | 1693328 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/Resources/UI/MailInboxV1/mail_service_type_icons_atlas_v1_rgba.png` | 1427219 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/Resources/UI/PermitWeekKeyV1/permit_weekly_key_shell_background_v1.png` | 3209616 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/RevampV2Approved/AvatarProfile/avatar_profile_states_v1.png` | 2090630 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/RevampV2Approved/FriendRequests/friend_requests_states_v1.png` | 2319243 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/Resources/UI/RevampV2Approved/PackOpen/pack_open_reveal_v1.png` | 965906 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/Resources/UI/RevampV2Approved/Startup/startup_first_login_v1.png` | 2046898 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_button_primary_normal_v1.png` | 409132 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_button_primary_pressed_v1.png` | 393352 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_button_secondary_normal_v1.png` | 380875 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_button_secondary_pressed_v1.png` | 346850 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_content_panel_diamond_overlay_v1.png` | 14421 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_content_panel_v1.png` | 773619 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_list_row_v1.png` | 199489 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SharedFoundation/ui_modal_dialog_v1.png` | 671501 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/pack_open_reveal_landscape_v1.png` | 965906 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_catalog_grid_landscape_v1.png` | 1584764 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_gem_pack_tile_shared_v1.png` | 1258761 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier1_locked_v1.png` | 105135 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier1_unlocked_v1.png` | 101655 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier2_locked_v1.png` | 112965 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier2_unlocked_v1.png` | 109660 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier3_locked_v1.png` | 122817 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier3_unlocked_v1.png` | 123615 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier4_locked_v1.png` | 131447 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/ShopV1/shop_stamina_tier4_unlocked_v1.png` | 133032 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SoloCircuitV1/solo_circuit_backdrop_landscape_v1.png` | 1437470 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/SpellLoadoutV1/spell_loadout_shell_background_v1.png` | 3041088 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_backdrop_landscape_v1.png` | 2435952 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_board_frame_v1_rgba.png` | 1288087 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_entry_shell_v1_rgba.png` | 1942895 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_result_modal_v1_rgba.png` | 1531164 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_tile_available_v1_rgba.png` | 1435796 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_tile_completed_v1_rgba.png` | 1467312 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/TacticalPuzzleV1/tactical_puzzle_tile_locked_v1_rgba.png` | 1310090 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/VipSubscriptionV1/vip_subscription_screen_shell_v1_rgba.png` | 2225571 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/VipSubscriptionV1/vip_subscription_state_icons_atlas_v1_rgba.png` | 1243504 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/VipSubscriptionV2/vip_plan_monthly_icon_v1.png` | 113013 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/plate_text_fields_guild_v1.json` | 8532 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/plate_text_fields_guildlanding_v1.json` | 1314 | name matches superseded pattern | no | name-ref none, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/Resources/UI/plate_text_fields_shop_v1.json` | 4196 | name matches superseded pattern | no | name-ref found, guid-ref none | ; folder path loaded in code: dynamic names possible
| `Assets/_ArtTriage/Quarantine/backdrops/Zihan_City_NO NAMES_CANDIDATE.jpg` | 1319443 | name matches superseded pattern | yes | name-ref none, guid-ref none |
| `Assets/_ArtTriage/Quarantine/backdrops/Zihan_City_NO NAMES_LEGACY_BACKUP.jpg` | 1493538 | name matches superseded pattern | yes | name-ref none, guid-ref none |

## (a2) Same bytes in two places under Assets (md5)

Groups: 216. A copy is deletable only when it is unreferenced by its own name and GUID; the copy that is loaded stays.

| paths (same hash) | size each | reason | safe | proof |
|---|---:|---|---|---|
| `Assets/Resources/UI/CC10/GuildTerritory/Backdrop_Normal.png` (name hits 28, guid-ref False)<br>`Assets/Resources/UI/CC10/GuildTerritory/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False) | 6349302 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Rankings/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False)<br>`Assets/Resources/UI/CC10/Rankings/Backdrop_Normal.png` (name hits 28, guid-ref False) | 6271535 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/EmpireExpedition_Backdrop_Normal_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/EmpireExpedition_Backdrop_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False) | 6215431 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Research/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False)<br>`Assets/Resources/UI/CC10/Research/Backdrop_Normal.png` (name hits 28, guid-ref False) | 6197512 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/CargoMission_Backdrop_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/CargoMission_Backdrop_Normal_1920x1080.png` (name hits 0, guid-ref False) | 6113532 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Cargo/Backdrop_Normal.png` (name hits 28, guid-ref False)<br>`Assets/Resources/UI/CC10/Cargo/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False) | 6107398 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Minigame/Backdrop_Normal.png` (name hits 28, guid-ref False)<br>`Assets/Resources/UI/CC10/Minigame/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False) | 5977675 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Tavern/Backdrop_Normal.png` (name hits 28, guid-ref False)<br>`Assets/Resources/UI/CC10/Tavern/Backdrop_ReducedMotion.png` (name hits 14, guid-ref False) | 5595547 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/GuildMembersOffices/Runtime/GuildMembersOffices_Backdrop_Normal_1920x1080.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/GuildOfficesV1/GuildMembersOffices_Backdrop_Clean_1920x1080.png` (name hits 0, guid-ref False) | 5581930 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Shop/Runtime/Shop_Finished_Backdrop_1920x1080.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/Shop/Runtime/Shop_Finished_Backdrop_ReducedMotion_1920x1080.png` (name hits 2, guid-ref False) | 5477257 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/GuildLandingV1/GuildLanding_Backdrop_Clean_1920x1080.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/GuildHall/Runtime/GuildHall_Finished_Backdrop_1920x1080.png` (name hits 1, guid-ref False) | 5191376 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Runtime/Battle_Foundation_Finished_Backdrop_1920x1080.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/Battle/Runtime/Battle_Foundation_Finished_Backdrop_1920x1080_ReducedMotion.png` (name hits 2, guid-ref False) | 5173332 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/MemoryExpedition_CleanBackdrop_Normal_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/MemoryExpedition_CleanBackdrop_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False) | 4887526 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/AvatarKit/Avatar_Backdrop_Clean_1920x1080.png` (name hits 3, guid-ref False) | 4841953 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/Backdrop_Normal_v2.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/Backdrop_ReducedMotion_v2.png` (name hits 3, guid-ref False) | 4797893 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2.png` (name hits 5, guid-ref False)<br>`Assets/Resources/UI/StoryBackdrops/StoryBackdrop_Backdrop_Normal_1920x1080.png` (name hits 0, guid-ref False) | 4543296 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/BattleLaunchV1/battle_launch_backdrop_landscape_v1.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/BattleKit/Battle_Backdrop_Clean_1920x1080.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/BattleArenaV3/BA_Backdrop_Dark.png` (name hits 1, guid-ref False) | 4192882 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/Defeat_Backdrop_Clean_1920x1080.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/PassKit/Defeat_Backdrop_Clean_1920x1080.png` (name hits 1, guid-ref False) | 3329116 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/Victory_Backdrop_Clean_1920x1080.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/ResultKit/Victory_Backdrop_Clean_1920x1080.png` (name hits 2, guid-ref False) | 3300513 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/OrcScout.png` (name hits 20, guid-ref False)<br>`Assets/Resources/UI/Story3DV1/pieces/OrcScout_Source.png` (name hits 3, guid-ref False) | 2983658 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/CargoMission_SelectionShell_Normal_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/CargoMission_SelectionShell_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False) | 2930853 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Selected_Frame.png.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Selected_Frame.png` (name hits 0, guid-ref False) | 2538000 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Card_Glow.png.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Card_Glow.png` (name hits 0, guid-ref False) | 2433231 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Thaleia.png` (name hits 95, guid-ref False)<br>`Assets/Resources/UI/Story3DV1/pieces/Thaleia_Source.png` (name hits 3, guid-ref False) | 2305453 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Story3DV1/pieces/Gorn_Source.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/Portraits/Gorn.png` (name hits 39, guid-ref False) | 2299814 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Story/ArcaneTutorialGuide/AdultPortrait_ReducedMotion.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Story/ArcaneTutorialGuide/AdultPortrait_Normal.png` (name hits 1, guid-ref False) | 2245456 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/MemoryExpedition_SelectionShell_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/MemoryExpedition_SelectionShell_Normal_1920x1080.png` (name hits 0, guid-ref False) | 2172458 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/DailyLogin/daily_login_v2.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/DailyLoginQuestsV1/daily_login_quests_landscape_v1.png` (name hits 10, guid-ref False) | 2133896 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Story3DV1/pieces/Rusk_Source.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/Portraits/Rusk.png` (name hits 82, guid-ref False) | 1929600 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ExpeditionKit/EmpireExpedition_SelectionShell_ReducedMotion_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ExpeditionKit/EmpireExpedition_SelectionShell_Normal_1920x1080.png` (name hits 0, guid-ref False) | 1826129 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/FriendsV1/friends_roster_aligned_to_chat_v1.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/FriendsV1/friends_screen_shell_v3_1671x941_rgba_CANDIDATE.png` (name hits 0, guid-ref False) | 1636311 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Target_Highlight.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Frames/Target_Highlight.png` (name hits 1, guid-ref False) | 1628350 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Beta113/Shop_Shell_ApprovedWarmGold_OpenWells.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/ShopV1/shop_catalog_grid_landscape_v1.png` (name hits 1, guid-ref False) | 1584764 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Hover_Frame.png.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Hover_Frame.png` (name hits 0, guid-ref False) | 1494453 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Frames/Target_Highlight_critical.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Target_Highlight_critical.png` (name hits 0, guid-ref False) | 1412817 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/backdrops/Zihan_City_NO NAMES_CANDIDATE.jpg` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Zihan_City_NO NAMES.jpg` (name hits 8, guid-ref False) | 1319443 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PackOpen/PackOpen_Opening.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/PackOpen/PackOpen_ReducedMotion_Static.png` (name hits 1, guid-ref False) | 1104990 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/PackOpen/pack_open_reveal_v1.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ShopV1/pack_open_reveal_landscape_v1.png` (name hits 1, guid-ref False) | 965906 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Banner_Victory.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Banner_Victory.png` (name hits 1, guid-ref False) | 746007 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Banner_Defeat.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Banner_Defeat.png` (name hits 0, guid-ref False) | 685769 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/popup_window_frame.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_popup.png` (name hits 0, guid-ref False) | 680061 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Chest_Open.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Chest_Open.png` (name hits 1, guid-ref False) | 555418 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Draw_Movement_Static.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/VFX/Draw_Movement.png` (name hits 15, guid-ref False) | 537220 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Heal_Ring_Static.png` (name hits 5, guid-ref False)<br>`Assets/Resources/UI/VFX/Heal_Ring.png` (name hits 19, guid-ref False) | 524890 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Area_Damage.png` (name hits 12, guid-ref False)<br>`Assets/Resources/UI/VFX/Area_Damage_Static.png` (name hits 3, guid-ref False) | 480209 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Standees/Standee_goblin_caster.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Standees/Standee_goblin_shaman.png` (name hits 0, guid-ref False) | 462937 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Lightning_Strike_Static.png` (name hits 5, guid-ref False)<br>`Assets/Resources/UI/VFX/Lightning_Strike.png` (name hits 18, guid-ref False) | 448769 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Shield_Bubble_Static.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/VFX/Shield_Bubble.png` (name hits 15, guid-ref False) | 446977 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Cleanse_Dispel.png` (name hits 9, guid-ref False)<br>`Assets/Resources/UI/VFX/Cleanse_Dispel_Static.png` (name hits 2, guid-ref False) | 446950 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Buttons/btn_settings.png` (name hits 2, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Settings_Button.png` (name hits 0, guid-ref False) | 442045 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Mark_Silence.png` (name hits 12, guid-ref False)<br>`Assets/Resources/UI/VFX/Mark_Silence_Static.png` (name hits 3, guid-ref False) | 435468 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/9_slice_panel_frame.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_panel_9slice.png` (name hits 0, guid-ref False) | 421086 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Buttons/btn_confirm_baked_en.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Confirm_Button.png` (name hits 0, guid-ref False) | 388129 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Fire_Explosion_Static.png` (name hits 6, guid-ref False)<br>`Assets/Resources/UI/VFX/Fire_Explosion.png` (name hits 22, guid-ref False) | 375149 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Buttons/btn_menu.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Menu_Button.png` (name hits 0, guid-ref False) | 368672 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Panel_Frame.png` (name hits 58, guid-ref False)<br>`Assets/Resources/UI/Frames/Panel_Frame.png` (name hits 58, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_panel.png` (name hits 15, guid-ref False) | 345883 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Enchanted_Forest_4K.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Arenas/Enchanted_Forest.png` (name hits 7, guid-ref False) | 317482 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Castle_Valley.png` (name hits 6, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Castle_Valley_4K.png` (name hits 0, guid-ref False) | 316498 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Frames/frame_card_common.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Common_Card_Frame.png` (name hits 3, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Common_Card_Frame.png` (name hits 3, guid-ref False) | 311968 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Frames/frame_card_epic.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Epic_Card_Frame.png` (name hits 6, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Epic_Card_Frame.png` (name hits 6, guid-ref False) | 306030 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Frozen_Citadel_4K.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Arenas/Frozen_Citadel.png` (name hits 3, guid-ref False) | 304532 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Celestial_Palace_4K.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Arenas/Celestial_Palace.png` (name hits 6, guid-ref False) | 291559 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Frames/frame_card_rare.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Frames/Rare_Card_Frame.png` (name hits 3, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Rare_Card_Frame.png` (name hits 3, guid-ref False) | 286695 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Haunted_Citadel.png` (name hits 6, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Haunted_Citadel_4K.png` (name hits 0, guid-ref False) | 278599 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Steampunk_Harbor.png` (name hits 2, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Steampunk_Harbor_4K.png` (name hits 0, guid-ref False) | 278480 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Frames/Legendary_Card_Frame.png` (name hits 7, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Legendary_Card_Frame.png` (name hits 7, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_card_legendary.png` (name hits 0, guid-ref False) | 276472 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Storm_Coast.png` (name hits 5, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Storm_Coast_4K.png` (name hits 0, guid-ref False) | 272196 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Desert_Ruins_4K.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Arenas/Desert_Ruins.png` (name hits 5, guid-ref False) | 271530 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Infernal_Hellscape.png` (name hits 5, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Infernal_Hellscape_4K.png` (name hits 0, guid-ref False) | 265334 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Arenas/Lava_Fortress.png` (name hits 8, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/battle scene background/Lava_Fortress_4K.png` (name hits 0, guid-ref False) | 243975 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Shop/Runtime/Shop_Atmosphere_Overlay_ReducedMotion_1920x1080.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/GuildHall/Runtime/GuildHall_Atmosphere_Overlay_1920x1080.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/GuildExpedition/Runtime/GuildExpedition_Atmosphere_Overlay_1920x1080.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/DailyLoginQuests/Runtime/DailyLogin_Atmosphere_Overlay_1920x1080.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Shop/Runtime/Shop_Atmosphere_Overlay_1920x1080.png` (name hits 3, guid-ref False) | 243907 | identical file in 5 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Buttons/btn_attack_baked_en.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Attack_Button.png` (name hits 0, guid-ref False) | 198668 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/EndTurn_Button.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Buttons/btn_end_turn_baked_en.png` (name hits 0, guid-ref False) | 185892 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/HUD/hud_nameplate_player.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Player_Name_Plate.png` (name hits 0, guid-ref False) | 170436 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Firestorm_Impact_Static.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/VFX/Firestorm_Impact.png` (name hits 7, guid-ref False) | 160429 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Cancel_Button.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Buttons/btn_cancel_baked_en.png` (name hits 0, guid-ref False) | 157336 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Frozen_Citadel.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Frozen_Citadel.png` (name hits 3, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Arenas/arena_frozen_citadel.png` (name hits 0, guid-ref False) | 155655 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/TacticalPuzzle/Runtime/TacticalPuzzle_Atmosphere_Overlay_RGBA_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/EmpireExpedition/Runtime/EmpireExpedition_Atmosphere_Overlay_RGBA_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PermitWeekKey/Runtime/PermitWeekKey_Atmosphere_Overlay_RGBA_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/MemoryExpedition/Runtime/MemoryExpedition_Atmosphere_Overlay_RGBA_1920x1080.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/SoloCircuit/Runtime/SoloCircuit_Atmosphere_Overlay_RGBA_1920x1080.png` (name hits 0, guid-ref False) | 154357 | identical file in 5 places | see below | name+guid scan |
| `Assets/Resources/UI/Empire/States/Empire_Collect_Atmosphere_Overlay.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Empire/States/Empire_Collect_Atmosphere_Overlay_ReducedMotion_Static.png` (name hits 0, guid-ref False) | 152328 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Arenas/arena_floating_islands.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Floating_Islands.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Floating_Islands.png` (name hits 0, guid-ref False) | 151107 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_RewardTile1_Gold.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_RewardTile1_Gold.png` (name hits 1, guid-ref False) | 144744 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Arenas/arena_celestial_palace.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Celestial_Palace.png` (name hits 6, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Celestial_Palace.png` (name hits 6, guid-ref False) | 144642 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_RewardTile3_Bronze.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_RewardTile3_Bronze.png` (name hits 1, guid-ref False) | 141869 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Desert_Ruins.png` (name hits 5, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Arenas/arena_desert_ruins.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Desert_Ruins.png` (name hits 5, guid-ref False) | 141489 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Arenas/arena_lava_arena.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Lava_Arena.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Lava_Arena.png` (name hits 0, guid-ref False) | 140344 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Backdrops/Ocean_Battlefield.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Arenas/arena_ocean_battlefield.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Ocean_Battlefield.png` (name hits 0, guid-ref False) | 139864 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Ancient_Temple.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Ancient_Temple.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Arenas/arena_ancient_temple.png` (name hits 0, guid-ref False) | 138667 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Button_Brown_CampaignMap.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Button_Brown_CampaignMap.png` (name hits 0, guid-ref False) | 138188 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/HUD/hud_nameplate_enemy.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Enemy_Name_Plate.png` (name hits 0, guid-ref False) | 136786 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Button_Green_NextStage.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Button_Green_NextStage.png` (name hits 0, guid-ref False) | 135576 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_RewardTile2_Green.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_RewardTile2_Green.png` (name hits 1, guid-ref False) | 133598 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Empire/States/Empire_Upgrade_Atmosphere_Overlay.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Empire/States/Empire_Upgrade_Atmosphere_Overlay_ReducedMotion_Static.png` (name hits 0, guid-ref False) | 132105 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Button_Blue_Retry.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Button_Blue_Retry.png` (name hits 0, guid-ref False) | 131643 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Infernal_Hellscape.png` (name hits 5, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Infernal_Hellscape.png` (name hits 5, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Arenas/arena_infernal_hellscape.png` (name hits 0, guid-ref False) | 129858 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Arenas/arena_underground_cavern.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Underground_Cavern.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Underground_Cavern.png` (name hits 0, guid-ref False) | 127533 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Magic_Circle_Static.png` (name hits 6, guid-ref False)<br>`Assets/Resources/UI/VFX/Magic_Circle.png` (name hits 26, guid-ref False) | 125639 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle3DV1/pieces/BA_DamagePlate_Red.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/BattleArenaV3/BA_DamagePlate_Red.png` (name hits 1, guid-ref False) | 124352 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Arenas/arena_dark_forest.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Backdrops/Dark_Forest.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Dark_Forest.png` (name hits 0, guid-ref False) | 119688 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Summoning.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Summoning.png` (name hits 0, guid-ref False) | 118347 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Reflect.png` (name hits 152, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Reflect.png` (name hits 152, guid-ref False) | 116294 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Shielded.png` (name hits 2, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Shielded.png` (name hits 2, guid-ref False) | 115895 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Silence.png` (name hits 187, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Silence.png` (name hits 187, guid-ref False) | 115414 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Empire/States/Empire_Construction_Atmosphere_Overlay.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Empire/States/Empire_Construction_Atmosphere_Overlay_ReducedMotion_Static.png` (name hits 0, guid-ref False) | 114723 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Frames/Character_Portrait_Frame.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Character_Portrait_Frame.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_portrait.png` (name hits 0, guid-ref False) | 113683 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Stealth.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Stealth.png` (name hits 0, guid-ref False) | 110702 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Frozen.png` (name hits 335, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Frozen.png` (name hits 335, guid-ref False) | 108427 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Regeneration.png` (name hits 20, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Regeneration.png` (name hits 20, guid-ref False) | 108115 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Empire/States/Empire_MaterialsCost_Atmosphere_Overlay.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Empire/States/Empire_MaterialsCost_Atmosphere_Overlay_ReducedMotion_Static.png` (name hits 0, guid-ref False) | 106139 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Death.png` (name hits 53, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Death.png` (name hits 53, guid-ref False) | 105554 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Sleep.png` (name hits 26, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Sleep.png` (name hits 26, guid-ref False) | 103354 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Taunt.png` (name hits 118, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Taunt.png` (name hits 118, guid-ref False) | 102811 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Burn.png` (name hits 220, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Burn.png` (name hits 220, guid-ref False) | 102260 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Poison(1).png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Poison.png` (name hits 5, guid-ref False) | 99507 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Avatar_Circle_Frame.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/Frames/Avatar_Circle_Frame.png` (name hits 2, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Frames/frame_avatar_circle.png` (name hits 0, guid-ref False) | 99108 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Portraits/portrait_forest_titan.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Forest_Titan.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Forest_Titan(1).png` (name hits 0, guid-ref False) | 98293 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Portraits/portrait_beast_master.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Beast_Master(1).png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Beast_Master.png` (name hits 0, guid-ref False) | 97584 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Stun.png` (name hits 51, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Stun.png` (name hits 51, guid-ref False) | 96036 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Flying.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Flying.png` (name hits 3, guid-ref False) | 95755 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Haste.png` (name hits 7, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Haste.png` (name hits 7, guid-ref False) | 95369 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Angel.png` (name hits 37, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_angel.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Angel(1).png` (name hits 0, guid-ref False) | 95214 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Orc_King.png` (name hits 2, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_orc_king.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Orc_King(1).png` (name hits 0, guid-ref False) | 95129 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Critical.png` (name hits 67, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Critical.png` (name hits 67, guid-ref False) | 94984 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Demon_Queen.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_demon_queen.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Demon_Queen(1).png` (name hits 0, guid-ref False) | 94555 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Lifesteal.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Lifesteal.png` (name hits 0, guid-ref False) | 94244 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Fire_Dragon.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Fire_Dragon(1).png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_fire_dragon.png` (name hits 0, guid-ref False) | 94197 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Bleeding.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Bleeding.png` (name hits 1, guid-ref False) | 93858 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/Portraits/portrait_ice_king.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Ice_King(1).png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Ice_King.png` (name hits 0, guid-ref False) | 93830 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Phoenix(2).png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_phoenix.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Phoenix.png` (name hits 48, guid-ref False) | 92402 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Assassin(1).png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_assassin.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Assassin.png` (name hits 7, guid-ref False) | 91855 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Paladin.png` (name hits 72, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_paladin.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Paladin(1).png` (name hits 0, guid-ref False) | 91517 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/Portraits/Necromancer.png` (name hits 8, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Necromancer(1).png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_necromancer.png` (name hits 0, guid-ref False) | 90422 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Kraken(1).png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Portraits/Kraken.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/Portraits/portrait_kraken.png` (name hits 0, guid-ref False) | 88764 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_Icon_MapPin_Defeat.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_Icon_MapPin_Defeat.png` (name hits 0, guid-ref False) | 69945 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Boss_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Boss_Slot.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/HUD/slot_boss.png` (name hits 0, guid-ref False) | 68769 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Debuff_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Debuff_Slot.png` (name hits 0, guid-ref False) | 67262 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Disabled_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Disabled_Slot.png` (name hits 0, guid-ref False) | 66251 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/HUD/slot_legendary.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Legendary_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Legendary_Slot.png` (name hits 0, guid-ref False) | 65869 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Buff_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Buff_Slot.png` (name hits 0, guid-ref False) | 61204 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_Icon_MapPin_Victory.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_Icon_MapPin_Victory.png` (name hits 0, guid-ref False) | 60693 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Critical_Popup.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Popups/Critical_Popup.png` (name hits 0, guid-ref False) | 59451 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Reserved_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Reserved_Slot.png` (name hits 0, guid-ref False) | 57263 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Friendly_Slot.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Slots/Friendly_Slot.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/HUD/slot_friendly.png` (name hits 0, guid-ref False) | 56582 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Heal_Popup.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Popups/Heal_Popup.png` (name hits 0, guid-ref False) | 54472 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Icon_Swords_Defeat.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Icon_Swords_Defeat.png` (name hits 0, guid-ref False) | 54219 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Popups/Damage_Popup.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Damage_Popup.png` (name hits 0, guid-ref False) | 53793 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PassKit/RES_Icon_Swords_Victory.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/ResultKit/RES_Icon_Swords_Victory.png` (name hits 0, guid-ref False) | 53071 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Slots/Enemy_Slot.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/HUD/slot_enemy.png` (name hits 0, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Enemy_Slot.png` (name hits 1, guid-ref False) | 52971 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Gold.png` (name hits 3251, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Gold.png` (name hits 3251, guid-ref False) | 51659 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Crystal.png` (name hits 31, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Crystal.png` (name hits 31, guid-ref False) | 51630 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Focus.png` (name hits 203, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Focus.png` (name hits 203, guid-ref False) | 51555 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle3DV1/pieces/BA_Badge_Multiplier_Gold.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/BattleArenaV3/BA_Badge_Multiplier_Gold.png` (name hits 2, guid-ref False) | 51252 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/ReuseBank/HUD/slot_selected.png` (name hits 4, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Selected_Slot.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Slots/Selected_Slot.png` (name hits 0, guid-ref False) | 50345 | identical file in 3 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Nature.png` (name hits 50, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Nature.png` (name hits 50, guid-ref False) | 50053 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Curse.png` (name hits 61, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Curse.png` (name hits 61, guid-ref False) | 49802 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Lightning.png` (name hits 35, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Lightning.png` (name hits 35, guid-ref False) | 49536 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Generic_Magic_Impact_Static.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/VFX/Generic_Magic_Impact.png` (name hits 13, guid-ref False) | 49492 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Water.png` (name hits 90, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Water.png` (name hits 90, guid-ref False) | 49288 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Ice.png` (name hits 99, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Ice.png` (name hits 99, guid-ref False) | 49133 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Wind.png` (name hits 2046, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Wind.png` (name hits 2046, guid-ref False) | 48404 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Earth.png` (name hits 48, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Earth.png` (name hits 48, guid-ref False) | 48381 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Light.png` (name hits 700, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Light.png` (name hits 700, guid-ref False) | 48363 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Luck.png` (name hits 17, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Luck.png` (name hits 17, guid-ref False) | 48001 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Resurrection_Glow.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Resurrection_Glow.png` (name hits 1, guid-ref False) | 47945 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Holy.png` (name hits 6, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Holy.png` (name hits 6, guid-ref False) | 47743 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Fire.png` (name hits 746, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Fire.png` (name hits 746, guid-ref False) | 47669 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Rage.png` (name hits 545, guid-ref False)<br>`Assets/Resources/UI/StatusIcons/Rage.png` (name hits 545, guid-ref False) | 47496 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Dark.png` (name hits 285, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Dark.png` (name hits 285, guid-ref False) | 47310 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StatusIcons/Time.png` (name hits 3884, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Time.png` (name hits 3884, guid-ref False) | 46741 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_Icon_Retry_Defeat.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_Icon_Retry_Defeat.png` (name hits 0, guid-ref False) | 39444 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/ResultKit/RES_Icon_Retry_Victory.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PassKit/RES_Icon_Retry_Victory.png` (name hits 0, guid-ref False) | 39110 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase1_Outer_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase1_Outer_Normal.png` (name hits 0, guid-ref False) | 39042 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Ice_Explosion.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Ice_Explosion.png` (name hits 1, guid-ref False) | 36366 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Slots/Empty_Slot.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Empty_Slot.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/ReuseBank/HUD/slot_empty.png` (name hits 28, guid-ref False) | 34914 | identical file in 3 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase2_Middle_Normal.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase2_Middle_ReducedMotion.png` (name hits 0, guid-ref False) | 34078 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Critical_Slash.png` (name hits 10, guid-ref False)<br>`Assets/Resources/UI/VFX/Critical_Slash.png` (name hits 10, guid-ref False) | 32449 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Shadow_Explosion.png` (name hits 8, guid-ref False)<br>`Assets/Resources/UI/VFX/Shadow_Explosion.png` (name hits 8, guid-ref False) | 31797 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/PackOpenKit/PO_RevealFrame_Revealed_Ring.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/PackOpenKit/PO_RevealFrame_HighPull_Ring.png` (name hits 0, guid-ref False) | 30388 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Blood_Splash.png` (name hits 5, guid-ref False)<br>`Assets/Resources/UI/VFX/Blood_Splash.png` (name hits 5, guid-ref False) | 28697 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/VFX/Poison_Cloud.png` (name hits 1, guid-ref False)<br>`Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Poison_Cloud.png` (name hits 1, guid-ref False) | 28434 | identical file in 2 places | see below | name+guid scan |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump/Holy_Beam.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/VFX/Holy_Beam.png` (name hits 4, guid-ref False) | 27547 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase3_Inner_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase3_Inner_Normal.png` (name hits 0, guid-ref False) | 26942 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase4_CentralContest_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/PhaseMask_Phase4_CentralContest_Normal.png` (name hits 0, guid-ref False) | 24075 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_08.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_08.png` (name hits 1, guid-ref False) | 20714 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_06.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_06.png` (name hits 1, guid-ref False) | 20703 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_04.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_04.png` (name hits 0, guid-ref False) | 20692 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_02.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_02.png` (name hits 0, guid-ref False) | 20482 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_03.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_03.png` (name hits 0, guid-ref False) | 17906 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_01.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_01.png` (name hits 1, guid-ref False) | 17748 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_05.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_05.png` (name hits 0, guid-ref False) | 17582 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_07.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/LoadingSigilV1/loading_ember_sigil_v3_frame_07.png` (name hits 1, guid-ref False) | 17535 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/VeinRelay/LaneControls_3Lane_5State_ReducedMotion.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/CC10/VeinRelay/LaneControls_3Lane_5State_Normal.png` (name hits 2, guid-ref False) | 14086 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_RGBA_1920x1080.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_ReducedMotion_Static_RGBA_1920x1080.png` (name hits 3, guid-ref False) | 11042 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/CentralContestTreatment_v2_ReducedMotion.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/CentralContestTreatment_v2_Normal.png` (name hits 2, guid-ref False) | 6097 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/FrontierV3_3DV1/pieces/FR_W_RewardSlot_Empty_EmptySlot.png` (name hits 4, guid-ref False)<br>`Assets/Resources/UI/FrontierV3_3DV1/pieces/FR_W_RewardSlot_Empty.png` (name hits 11, guid-ref False) | 4207 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Cargo/StateAtlas_6State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/Cargo/StateAtlas_6State_Normal.png` (name hits 0, guid-ref False) | 4152 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Research/NodeStateAtlas_6State_Normal.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/Research/NodeStateAtlas_6State_ReducedMotion.png` (name hits 0, guid-ref False) | 4109 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/DeckBuilderKit/F_LaneTop_Row_FrameRing.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/DeckBuilderKit/F_LaneMid_Row_FrameRing.png` (name hits 0, guid-ref False) | 3840 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/PlacementWellStates_128px_4State_ReducedMotion.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/PlacementWellStates_128px_4State_Normal.png` (name hits 2, guid-ref False) | 3203 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/Tavern/UpgradeStates_5State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/Tavern/UpgradeStates_5State_Normal.png` (name hits 0, guid-ref False) | 3123 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/VeinRelay/RoundProgress_4State_Normal.png` (name hits 2, guid-ref False)<br>`Assets/Resources/UI/CC10/VeinRelay/RoundProgress_4State_ReducedMotion.png` (name hits 2, guid-ref False) | 3097 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/HotspotAtlas_ThreatTiers_Normal.png` (name hits 3, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/HotspotAtlas_ThreatTiers_ReducedMotion.png` (name hits 3, guid-ref False) | 2972 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/MissionBoard/StateWell_4State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/MissionBoard/StateWell_4State_Normal.png` (name hits 0, guid-ref False) | 2702 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/CardEvolution/RequirementStates_4State_Normal.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/CardEvolution/RequirementStates_4State_ReducedMotion.png` (name hits 0, guid-ref False) | 2699 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/CardTraining/ActionStates_4State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/CardTraining/ActionStates_4State_Normal.png` (name hits 0, guid-ref False) | 2698 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/GuildTerritory/ContestStates_4State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/GuildTerritory/ContestStates_4State_Normal.png` (name hits 0, guid-ref False) | 2696 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/VeinRelay/ResultStates_4State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/VeinRelay/ResultStates_4State_Normal.png` (name hits 0, guid-ref False) | 2695 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/NPCEncounter/State_4State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/NPCEncounter/State_4State_Normal.png` (name hits 0, guid-ref False) | 2685 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_Victory_256x256.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/Battle/Interaction/BattleResult_Normal_Victory_256x256.png` (name hits 2, guid-ref False) | 2638 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_Retry_256x256.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Battle/Interaction/BattleResult_Normal_Retry_256x256.png` (name hits 1, guid-ref False) | 2377 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_Replay_256x256.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Battle/Interaction/BattleResult_Normal_Replay_256x256.png` (name hits 0, guid-ref False) | 2085 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/CardTraining/XPTrack_3State_ReducedMotion.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/CardTraining/XPTrack_3State_Normal.png` (name hits 0, guid-ref False) | 1963 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/CardEvolution/ActionStates_3State_Normal.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/CC10/CardEvolution/ActionStates_3State_ReducedMotion.png` (name hits 0, guid-ref False) | 1955 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/VeinRelay/TimeoutOverlay_2State_ReducedMotion.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/CC10/VeinRelay/TimeoutOverlay_2State_Normal.png` (name hits 1, guid-ref False) | 1900 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_Defeat_256x256.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Battle/Interaction/BattleResult_Normal_Defeat_256x256.png` (name hits 0, guid-ref False) | 1734 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/Battle/Interaction/BattleResult_Normal_ResolvedConfirmed_256x256.png` (name hits 0, guid-ref False)<br>`Assets/Resources/UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_ResolvedConfirmed_256x256.png` (name hits 1, guid-ref False) | 1689 | identical file in 2 places | see below | name+guid scan |
| `Assets/Resources/UI/CC10/WorldMap/GuildColorMarkerAtlas_128px_4Color_ReducedMotion.png` (name hits 1, guid-ref False)<br>`Assets/Resources/UI/CC10/WorldMap/GuildColorMarkerAtlas_128px_4Color_Normal.png` (name hits 2, guid-ref False) | 1380 | identical file in 2 places | see below | name+guid scan |

(Group rows above carry no per-file verdict: identical basenames hit the same corpus strings, and Resources.Load is by path. All are marked NOT safe/unsure unless they also appear in (a1).)

Total duplicated bytes (extra copies): 162.22 MB.


## (a3) Kit pieces with no name or GUID reference anywhere

Count: 128, total 7.63 MB. NOT safe by default: a dynamic Resources.Load name hides references. Listed for the owner.

| kit folder | unreferenced pieces | size | safe |
|---|---:|---:|---|
| `Assets/Resources/UI/MissionsV2` | 24 | 1.91 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/GuildResearchV2` | 24 | 1.68 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/FrontierV2` | 24 | 1.36 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/StoryMapV2` | 16 | 0.85 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/LoginAvatarEventsV2` | 17 | 0.76 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/ShopV2` | 18 | 0.60 MB | no (unsure: dynamic names) |
| `Assets/Resources/UI/ShopV1` | 5 | 0.47 MB | no (unsure: dynamic names) |

## (b) Repo root, tools/, artifacts/, handover/, TO_REVIEW/

Untracked per git status: 267 paths (all gitignored or listed below).

| path | size | tracked | reason | safe | proof |
|---|---:|---|---|---|---|
| `.git` | 92 | NO | root file | unsure | untracked, not gitignored? check |
| `.gitignore` | 2140 | yes | root file | no | tracked: owner decides |
| `.vsconfig` | 96 | NO | root file | unsure | untracked, not gitignored? check |
| `AGENTS.md` | 4273 | yes | root file | no | tracked: owner decides |
| `Analytics.csproj` | 84723 | NO | root file | unsure | untracked, not gitignored? check |
| `Assembly-CSharp-Editor.csproj` | 100854 | NO | root file | unsure | untracked, not gitignored? check |
| `CLAUDE.md` | 16677 | yes | root file | no | tracked: owner decides |
| `GEMINI.md` | 3466 | yes | root file | no | tracked: owner decides |
| `IAPResolver.csproj` | 84950 | NO | root file | unsure | untracked, not gitignored? check |
| `MyriadOfDragons.Battle.AttestationCore.csproj` | 46058 | NO | root file | unsure | untracked, not gitignored? check |
| `MyriadOfDragons.Runtime.csproj` | 108327 | NO | root file | unsure | untracked, not gitignored? check |
| `MyriadOfDragons.Tests.Editor.csproj` | 117746 | NO | root file | unsure | untracked, not gitignored? check |
| `MyriadOfDragons.Tests.PlayMode.csproj` | 84876 | NO | root file | unsure | untracked, not gitignored? check |
| `MyriadOfDragonsUnity.slnx` | 4004 | NO | root file | unsure | untracked, not gitignored? check |
| `Purchasing.Common.csproj` | 83015 | NO | root file | unsure | untracked, not gitignored? check |
| `README.md` | 85841 | yes | root file | no | tracked: owner decides |
| `Unity.2D.Sprite.Editor.csproj` | 92901 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.2D.Tilemap.Editor.csproj` | 99452 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.AI.Navigation.Editor.ConversionSystem.csproj` | 86523 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.AI.Navigation.Editor.csproj` | 85974 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.AI.Navigation.Updater.csproj` | 85753 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.AI.Navigation.csproj` | 83237 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Analytics.DataPrivacy.csproj` | 82779 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Burst.CodeGen.csproj` | 83731 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Burst.Editor.csproj` | 86755 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Burst.csproj` | 85201 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.CollabProxy.Editor.csproj` | 85255 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Collections.CodeGen.csproj` | 82737 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Collections.Editor.csproj` | 85003 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Collections.csproj` | 91219 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.InternalAPIEngineBridge.004.csproj` | 82814 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Mathematics.csproj` | 82550 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Multiplayer.Center.Common.csproj` | 83170 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Multiplayer.Center.Editor.csproj` | 90733 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.PerformanceTesting.Editor.csproj` | 83488 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.PerformanceTesting.csproj` | 83569 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.PlasticSCM.Editor.Assistant.csproj` | 87689 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.PlasticSCM.Editor.Entities.csproj` | 84988 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.PlasticSCM.Editor.csproj` | 198888 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Rider.Editor.csproj` | 87054 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Analytics.Editor.csproj` | 86285 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Analytics.csproj` | 84011 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Authentication.Editor.csproj` | 91002 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Authentication.PlayerAccounts.Editor.csproj` | 86587 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Authentication.PlayerAccounts.csproj` | 87761 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Authentication.csproj` | 99964 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.CloudCode.Editor.csproj` | 85147 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.CloudCode.csproj` | 88667 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Analytics.csproj` | 82777 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Components.csproj` | 83187 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Configuration.Editor.csproj` | 86179 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Configuration.csproj` | 84335 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Device.csproj` | 83846 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Editor.csproj` | 106856 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Environments.Editor.csproj` | 98769 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Environments.Internal.csproj` | 82832 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Environments.csproj` | 82867 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Internal.csproj` | 95019 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Networking.csproj` | 82974 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Registration.csproj` | 83387 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Scheduler.csproj` | 83490 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Telemetry.csproj` | 83788 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.Threading.csproj` | 82847 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Core.csproj` | 84601 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Services.Wire.Internal.csproj` | 87061 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.TextMeshPro.Editor.csproj` | 91239 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.TextMeshPro.csproj` | 89183 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Timeline.Editor.csproj` | 118490 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.Timeline.csproj` | 91562 | NO | root file | unsure | untracked, not gitignored? check |
| `Unity.VisualStudio.Editor.csproj` | 87388 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.Purchasing.csproj` | 97080 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.SpatialTracking.csproj` | 84891 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.TestRunner.csproj` | 118055 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.UI.Analytics.csproj` | 85051 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.UI.csproj` | 89274 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEditor.XR.LegacyInputHelpers.csproj` | 85594 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.AppleCore.csproj` | 82763 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.AppleMacosStub.csproj` | 82863 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.AppleStub.csproj` | 82838 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.Codeless.csproj` | 83725 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.SecurityCore.csproj` | 82962 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.SecurityStub.csproj` | 83163 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.Stores.csproj` | 102378 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.WinRTCore.csproj` | 82819 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.WinRTStub.csproj` | 82768 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.Purchasing.csproj` | 93209 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.SpatialTracking.csproj` | 82888 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.TestRunner.csproj` | 100075 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.UI.csproj` | 93077 | NO | root file | unsure | untracked, not gitignored? check |
| `UnityEngine.XR.LegacyInputHelpers.csproj` | 83040 | NO | root file | unsure | untracked, not gitignored? check |
| `art_asset_review_index_2026-10-03.csv` | 56257149 | yes | root file | no | tracked: owner decides |
| `art_asset_review_report_2026-10-03.md` | 3733 | yes | root file | no | tracked: owner decides |
| `cu_card_art_review_index_2026-10-03.csv` | 53776 | yes | root file | no | tracked: owner decides |
| `cu_card_art_review_report_2026-10-03.md` | 2161 | yes | root file | no | tracked: owner decides |
| `cu_workspace_cleanup_index_2026-10-03.csv` | 464480 | yes | root file | no | tracked: owner decides |
| `cu_workspace_cleanup_report_2026-10-03.md` | 23338 | yes | root file | no | tracked: owner decides |
| `last_test_cr151.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr151d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr151e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr151f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr152.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr154.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr155f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156p.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr156z.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157i.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157z.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr157z2.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158i.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158v.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158w.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158x.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158y.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr158z.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr159a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr159b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr159cap.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr159e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr159f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr164a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr164d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr164e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr165a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr165b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr166f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr167a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr167b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr167c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr167d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr168b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr168c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr170f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr171a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr171b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr171c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr171d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr173a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr173b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr173c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr173d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr175f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr176a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr176b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177aa.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177ab.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177ac.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177d3.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177d4.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e1.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e10.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e11.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e12.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e13.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e14.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e15.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e16.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e17.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e18.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e19.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e2.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e20.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e21.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e22.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e23.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e24.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e25.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e3.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e30.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e31.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e32.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e33.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e34.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e4.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e40.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e41.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e5.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e6.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e7.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e8.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177e9.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177i.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177j.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177k.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177q.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177r.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177s.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177t.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177u.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177v.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177w.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177x.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177y.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr177z.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr179i.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr17y.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr180a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr180b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr180c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr180d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr181a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr182a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr182b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr182c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183q0.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183q1.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183q2.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183r1.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183r2.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr183r3.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr184c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr184d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr184e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr186a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr186b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr187a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr187b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr187c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188l0.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr188l1.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr189a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr189b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr190h.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr194a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr195a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr195c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr195d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197b.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197c.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197d.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197e.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197f.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr197g.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr198a.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr_deck0.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr_deck1.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_cr_deck2.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_results.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh86_veinrelay.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh86_veinrelay_final.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh86_worldmap.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh86_worldmap_final.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh88_worldmap.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh88_worldmap_final.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh90_veinrelay.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh90_veinrelay_final.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh91_memory.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh92_memory.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh92_memory_default.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh92_memory_details.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh_frontier_tabs_capture.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `last_test_wh_worldmap_capture.txt` | 43 | NO | root file | unsure | untracked, not gitignored? check |
| `results.runner.json` | 2215 | NO | root file | unsure | untracked, not gitignored? check |
| `results.xml` | 5861 | NO | root file | unsure | untracked, not gitignored? check |
| `run.log` | 123751 | NO | root file | unsure | untracked, not gitignored? check |
| `runner_status.json` | 1554 | NO | root file | unsure | untracked, not gitignored? check |
| `unity-websocket-sharp.csproj` | 92610 | NO | root file | unsure | untracked, not gitignored? check |
| `wh_hang_profile_trace.txt` | 420422 | NO | root file | unsure | untracked, not gitignored? check |
| `tools/` | 14.80 MB (91 files on disk, 63 tracked) | mixed | folder | no | folder-level: see git ls-files |
| `artifacts/` | 16820.68 MB (5314 files on disk, 601 tracked) | mixed | folder | no | folder-level: see git ls-files |
| `handover/` | 129.52 MB (234 files on disk, 229 tracked) | mixed | folder | no | folder-level: see git ls-files |
| `outreach-assets/` | 37.57 MB (10 files on disk, 10 tracked) | mixed | folder | no | folder-level: see git ls-files |

Untracked, not ignored paths (git status -uall `??`), first 60:

- `Assets/Resources/UI/StoryBackdrops/StoryBackdrop_Backdrop_Normal_1920x1080.png.meta`
- `Assets/Resources/UI/StoryBackdrops/UX37_CH1_Stage1_OrcVolcanicPath_1920x1080.png.meta`
- `Assets/Resources/UI/StoryBackdrops/UX37_CH1_Stage2_StrongholdGate_1920x1080.png.meta`
- `Assets/Resources/UI/StoryBackdrops/UX37_CH2_AshesOfBoiotia_1920x1080.png.meta`
- `Assets/Scripts/UI/AvatarPresenter.SummaryV2.cs.meta`
- `Assets/Scripts/UI/EvolutionSuccessPopup.cs.meta`
- `Assets/Scripts/UI/Login3D.cs.meta`
- `Assets/Scripts/UI/SpellLoadoutPickerPresenter.LibraryV2.cs.meta`
- `Assets/Scripts/UI/UiAudio.cs.meta`
- `Assets/Tests/Editor/AudioServiceRulesTests.cs.meta`
- `Assets/Tests/Editor/MockProofCaptureWh.cs.meta`
- `Assets/Tests/Editor/MockProofGuildGateway.cs.meta`
- `Assets/Tests/Editor/MockProofSocialGateways.cs.meta`
- `handover/EVOLUTION_ANALYSIS_A_2026-10-15.csv`
- `handover/EVOLUTION_ANALYSIS_A_2026-10-15.md`
- `handover/EVOLUTION_ANALYSIS_B_2026-10-15.csv`
- `handover/EVOLUTION_ANALYSIS_B_2026-10-15.md`
- `handover/MS_FATIGUE_DAILY_LOOP_RESULTS_2026-10-11.md`
- `last_test_cr151.txt`
- `last_test_cr151d.txt`
- `last_test_cr151e.txt`
- `last_test_cr151f.txt`
- `last_test_cr152.txt`
- `last_test_cr154.txt`
- `last_test_cr155a.txt`
- `last_test_cr155b.txt`
- `last_test_cr155c.txt`
- `last_test_cr155d.txt`
- `last_test_cr155e.txt`
- `last_test_cr155f.txt`
- `last_test_cr156a.txt`
- `last_test_cr156b.txt`
- `last_test_cr156c.txt`
- `last_test_cr156d.txt`
- `last_test_cr156e.txt`
- `last_test_cr156f.txt`
- `last_test_cr156g.txt`
- `last_test_cr156h.txt`
- `last_test_cr156p.txt`
- `last_test_cr156z.txt`
- `last_test_cr157a.txt`
- `last_test_cr157b.txt`
- `last_test_cr157c.txt`
- `last_test_cr157d.txt`
- `last_test_cr157e.txt`
- `last_test_cr157f.txt`
- `last_test_cr157g.txt`
- `last_test_cr157h.txt`
- `last_test_cr157i.txt`
- `last_test_cr157z.txt`
- `last_test_cr157z2.txt`
- `last_test_cr158a.txt`
- `last_test_cr158b.txt`
- `last_test_cr158c.txt`
- `last_test_cr158d.txt`
- `last_test_cr158e.txt`
- `last_test_cr158f.txt`
- `last_test_cr158g.txt`
- `last_test_cr158h.txt`
- `last_test_cr158i.txt`

## (c) Local branches (9; 14 remote refs, untouched)

| branch | last commit | tip | merged into integration | safe to delete | proof |
|---|---|---|---|---|---|
| `backup/codex-5037-before-sync-2` | 2026-10-14 | 946dcc43 | NO | no | unmerged commits: owner decides |
| `backup/codex-5037-before-sync-2026-10-14` | 2026-10-14 | 7d475ce7 | NO | no | unmerged commits: owner decides |
| `backup/codex-5037-before-sync-2026-10-15` | 2026-10-15 | 94368b0b | NO | no | unmerged commits: owner decides |
| `backup/codex-5037-before-sync-2026-10-15b` | 2026-10-15 | d9a585b7 | NO | no | unmerged commits: owner decides |
| `backup/codex-5037-before-sync-2026-10-15c` | 2026-10-15 | 0c6fd378 | NO | no | unmerged commits: owner decides |
| `cr/battle-result-art-binding` | 2026-10-16 | d8142cf7 | NO | no | unmerged commits: owner decides |
| `main` | 2026-08-29 | 432e539d | yes | no | git merge-base --is-ancestor main ms/beta-metagame-surfaces-2026-09-29 |
| `ms/beta-metagame-surfaces-2026-09-29` | 2026-10-18 | f2579edd | yes | no | git merge-base --is-ancestor ms/beta-metagame-surfaces-2026-09-29 ms/beta-metagame-surfaces-2026-09-29 |
| `ms/codex-5037` | 2026-10-15 | c28138f2 | NO | no | unmerged commits: owner decides |

## (d) Worktrees

```
worktree C:/Users/zihan/Downloads/MyriadOfDragonsUnity
HEAD d8142cf7a0f4a04b730a8586a15495de1c6d5fda
branch refs/heads/cr/battle-result-art-binding

worktree C:/Users/zihan/.codex/worktrees/5037/MyriadOfDragonsUnity
HEAD c28138f259c8a2a7fede8164107325d38aa974d8
branch refs/heads/ms/codex-5037

worktree C:/Users/zihan/.codex/worktrees/f206/MyriadOfDragonsUnity
HEAD 432e539de82933b42c70569d2587bd81027a4835
detached

worktree C:/Users/zihan/.codex/worktrees/fr-integration/MyriadOfDragonsUnity
HEAD f2579eddfb2c232dc6c9ebb3b2dd0ad2f789c5a1
branch refs/heads/ms/beta-metagame-surfaces-2026-09-29
```

Protected by the order: f206, 5037, APPROVED_ART. No worktree is marked safe to delete in this inventory.


## Summary for step 2

- Safe (a1) files: 7, 9.91 MB.
- Safe merged branches: 0.
