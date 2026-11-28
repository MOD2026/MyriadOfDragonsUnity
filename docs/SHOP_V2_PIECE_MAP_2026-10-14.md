# Shop V2 piece map (2026-10-14)

Pieces from the approved native Shop kits UX-129 (D320) and UX-129b (D323), cut by the GUI room. Folder: `Assets/Resources/UI/ShopV2/pieces/` (65 PNGs, 4.1 MB). Field rects: `Assets/Resources/UI/plate_text_fields_shop_ux129.json` and `..._ux129b.json` (load with `PlateTextField.Load(plate, field, "UI/plate_text_fields_shop_ux129")`; fractions, top-left origin).

Metas are Sprite (single), bilinear, no mipmaps, alphaIsTransparency, deterministic md5 GUIDs. **No piece is 9-sliced**: the cut manifests carry no slice borders and the plates have fixed ornaments, so use them at their own size (or scale uniformly). Hand-written metas, not yet imported by Unity.

Name collisions: [('SX_GuaranteeBar_ChestCap', 'SXB_GuaranteeBar_ChestCap'), ('SX_BackButton', 'SXB_BackButton')] (UX-129b pieces renamed with the SXB_ prefix; their field keys use the new names).

Source boards are 1536x1024, so every piece is a 1.25x upscale if shown 1:1 in a 1920 frame (soft: pack objects, detail frame, guarantee bar, offer cards, small hoards).

| piece | kit | purpose | size px | text fields (fractions) |
|---|---|---|---|---|
| SX_PackObject_SigilStone | UX129 | pack object with draped banner | 262x382 | - |
| SX_PackObject_ScoutBag | UX129 | pack object with draped banner | 262x355 | - |
| SX_PackObject_WarbandChest | UX129 | pack object with draped banner | 289x362 | - |
| SX_PackObject_LegionChest | UX129 | pack object with draped banner | 306x355 | - |
| SX_DetailFrame_LionHead | UX129 | detail-panel frame | 333x560 | art_slot [0.1742, 0.1429, 0.8709, 0.8929] |
| SX_NamePlate_A | UX129 | empty name plate (gem on top) | 264x83 | text_well [0.1061, 0.2651, 0.9015, 0.747]; top_gem_socket [0.4167, 0.0, 0.5833, 0.2892] |
| SX_NamePlate_B | UX129 | empty name plate | 263x83 | text_well [0.1065, 0.2651, 0.9049, 0.747]; top_gem_socket [0.4183, 0.0, 0.5856, 0.2892] |
| SX_NamePlate_C | UX129 | empty name plate | 265x82 | text_well [0.1057, 0.2683, 0.8981, 0.7561]; top_gem_socket [0.4151, 0.0, 0.5811, 0.2927] |
| SX_NamePlate_D | UX129 | empty name plate | 265x83 | text_well [0.1057, 0.2651, 0.8981, 0.747]; top_gem_socket [0.4151, 0.0, 0.5811, 0.2892] |
| SX_GemPricePlate_A | UX129 | gem price plate (blue gem at left, empty well) | 192x53 | gem_socket [0.0417, 0.1132, 0.2604, 0.9057]; price_well [0.2812, 0.1887, 0.9375, 0.8302] |
| SX_GemPricePlate_B | UX129 | gem price plate | 192x53 | gem_socket [0.0417, 0.1132, 0.2604, 0.9057]; price_well [0.2812, 0.1887, 0.9375, 0.8302] |
| SX_GemPricePlate_C | UX129 | gem price plate | 190x53 | gem_socket [0.0421, 0.1132, 0.2632, 0.9057]; price_well [0.2842, 0.1887, 0.9474, 0.8302] |
| SX_GemPricePlate_D | UX129 | gem price plate | 189x53 | gem_socket [0.0423, 0.1132, 0.2646, 0.9057]; price_well [0.2857, 0.1887, 0.9524, 0.8302] |
| SX_RewardRow_1 | UX129 | reward row plate | 346x69 | icon_socket [0.0145, 0.0725, 0.1965, 0.9275]; text_well [0.2197, 0.1739, 0.9191, 0.8406] |
| SX_RewardRow_2 | UX129 | reward row plate | 345x69 | icon_socket [0.0145, 0.0725, 0.1971, 0.9275]; text_well [0.2203, 0.1739, 0.9217, 0.8406] |
| SX_RewardRow_3 | UX129 | reward row plate | 344x69 | icon_socket [0.0145, 0.0725, 0.1977, 0.9275]; text_well [0.2209, 0.1739, 0.9244, 0.8406] |
| SX_RewardRow_4 | UX129 | reward row plate | 346x69 | icon_socket [0.0145, 0.0725, 0.1965, 0.9275]; text_well [0.2197, 0.1739, 0.9191, 0.8406] |
| SX_RewardRow_5 | UX129 | reward row plate | 364x72 | icon_socket [0.0137, 0.0694, 0.1868, 0.9306]; text_well [0.2088, 0.1667, 0.9231, 0.8333] |
| SX_RewardRow_6 | UX129 | reward row plate | 367x72 | icon_socket [0.0136, 0.0694, 0.1853, 0.9306]; text_well [0.2071, 0.1667, 0.9155, 0.8333] |
| SX_RewardRow_7 | UX129 | reward row plate | 369x71 | icon_socket [0.0136, 0.0704, 0.1843, 0.9437]; text_well [0.206, 0.169, 0.9106, 0.8451] |
| SX_GuaranteeBar_ChestCap | UX129 | guarantee bar with six round nodes and a chest end cap | 770x106 | track [0.0623, 0.3019, 0.8442, 0.717]; node_1 [0.213, 0.4245, 0.2494, 0.6887]; node_2 [0.3338, 0.4245, 0.3701, 0.6887]; node_3 [0.4299, 0.4245, 0.4662, 0.6887]; node_4 [0.5117, 0.4245, 0.5481, 0.6887]; node_5 [0.5948, 0.4245, 0.6312, 0.6887]; node_6 [0.6844, 0.4245, 0.7208, 0.6887]; node_7 [0.7818, 0.4245, 0.8182, 0.6887]; chest_end_cap [0.8312, 0.0, 1.0, 1.0] |
| SX_Pill_Gold | UX129 | currency pill, gold coin (brown well) | 222x76 | icon_socket [0.027, 0.1053, 0.2883, 0.8947]; value_well [0.2973, 0.1842, 0.9279, 0.8158] |
| SX_Pill_Gem | UX129 | currency pill, blue gem | 225x77 | icon_socket [0.0267, 0.1039, 0.2844, 0.8831]; value_well [0.2933, 0.1818, 0.9156, 0.8052] |
| SX_Pill_Red | UX129 | currency pill, red ruby (dark red well) | 226x77 | icon_socket [0.0265, 0.1039, 0.2832, 0.8831]; value_well [0.292, 0.1818, 0.9115, 0.8052] |
| SX_BackButton | UX129 | back button | 228x103 | chevron_socket [0.0175, 0.0583, 0.4035, 0.9515]; text_well [0.4211, 0.2718, 0.8596, 0.7184] |
| SX_Banner_Normal | UX129 | banner state | 142x119 | label_zone [0.1831, 0.2017, 0.831, 0.7395] |
| SX_Banner_Selected | UX129 | banner state | 145x124 | label_zone [0.1793, 0.1935, 0.8138, 0.7097] |
| SX_Banner_Disabled | UX129 | banner state | 139x119 | label_zone [0.1871, 0.2017, 0.8489, 0.7395] |
| SX_Buy_Normal | UX129 | BUY plate, normal (gold, blue gem) | 253x95 | gem_socket [0.1028, 0.3158, 0.2925, 0.7158]; label_well [0.3241, 0.2737, 0.8933, 0.7368] |
| SX_Buy_Glow | UX129 | BUY plate, glow (gold with sparkles) | 256x117 | gem_socket [0.1133, 0.3504, 0.3008, 0.6752]; label_well [0.332, 0.3162, 0.8945, 0.6923] |
| SX_Buy_Disabled | UX129 | BUY plate, disabled (grey) | 246x94 | gem_socket [0.0935, 0.3191, 0.2886, 0.7234]; label_well [0.3211, 0.2766, 0.9065, 0.7447] |
| SX_Offer_Card_Normal | UX129b | wide offer card, normal | 363x237 | art_well [0.0854, 0.1392, 0.4545, 0.7595]; name_well [0.5069, 0.27, 0.9118, 0.4135]; limit_well [0.0744, 0.8101, 0.3416, 0.9283]; price_plate [0.4986, 0.7722, 0.8292, 0.9367]; price_text [0.573, 0.7975, 0.8154, 0.9114]; hourglass_socket [0.854, 0.7595, 0.9697, 0.9367]; reward_socket_1 [0.4848, 0.5316, 0.5785, 0.6751]; reward_socket_2 [0.5758, 0.5316, 0.6694, 0.6751]; reward_socket_3 [0.6639, 0.5316, 0.7576, 0.6751]; reward_socket_4 [0.7548, 0.5316, 0.8485, 0.6751]; reward_socket_5 [0.843, 0.5316, 0.9366, 0.6751] |
| SX_Offer_Card_Selected_GoldGlow | UX129b | wide offer card, selected (gold glow) | 370x240 | art_well [0.0973, 0.15, 0.4595, 0.7625]; name_well [0.5108, 0.2792, 0.9081, 0.4208]; limit_well [0.0865, 0.8125, 0.3486, 0.9292]; price_plate [0.5027, 0.775, 0.827, 0.9375]; price_text [0.5757, 0.8, 0.8135, 0.9125]; hourglass_socket [0.8514, 0.7625, 0.9649, 0.9375]; reward_socket_1 [0.4892, 0.5375, 0.5811, 0.6792]; reward_socket_2 [0.5784, 0.5375, 0.6703, 0.6792]; reward_socket_3 [0.6649, 0.5375, 0.7568, 0.6792]; reward_socket_4 [0.7541, 0.5375, 0.8459, 0.6792]; reward_socket_5 [0.8405, 0.5375, 0.9324, 0.6792] |
| SX_Offer_Card_Hover_CyanGlow | UX129b | wide offer card, hover (cyan glow) | 374x242 | art_well [0.1016, 0.157, 0.4599, 0.7645]; name_well [0.5107, 0.2851, 0.9037, 0.4256]; limit_well [0.0909, 0.814, 0.3503, 0.9298]; price_plate [0.5027, 0.7769, 0.8235, 0.938]; price_text [0.5749, 0.8017, 0.8102, 0.9132]; hourglass_socket [0.8476, 0.7645, 0.9599, 0.938]; reward_socket_1 [0.4893, 0.5413, 0.5802, 0.6818]; reward_socket_2 [0.5775, 0.5413, 0.6684, 0.6818]; reward_socket_3 [0.6631, 0.5413, 0.754, 0.6818]; reward_socket_4 [0.7513, 0.5413, 0.8422, 0.6818]; reward_socket_5 [0.8369, 0.5413, 0.9278, 0.6818] |
| SX_Offer_Card_Locked_Chained | UX129b | wide offer card, locked (chain, keyhole, greyed) | 364x237 | art_well [0.0797, 0.1392, 0.4478, 0.7595]; name_well [0.5, 0.27, 0.9038, 0.4135]; limit_well [0.0687, 0.8101, 0.3352, 0.9283]; price_plate [0.4918, 0.7722, 0.8214, 0.9367]; price_text [0.5659, 0.7975, 0.8077, 0.9114]; hourglass_socket [0.8462, 0.7595, 0.9615, 0.9367]; reward_socket_1 [0.478, 0.5316, 0.5714, 0.6751]; reward_socket_2 [0.5687, 0.5316, 0.6621, 0.6751]; reward_socket_3 [0.6566, 0.5316, 0.75, 0.6751]; reward_socket_4 [0.7473, 0.5316, 0.8407, 0.6751]; reward_socket_5 [0.8352, 0.5316, 0.9286, 0.6751] |
| SX_Hoard_SigilStone_Small | UX129b | tier hoard sprite | 43x51 | - |
| SX_Hoard_SigilStone_Medium | UX129b | tier hoard sprite | 56x82 | - |
| SX_Hoard_SigilStone_Large | UX129b | tier hoard sprite | 85x113 | - |
| SX_Hoard_SigilStone_Huge | UX129b | tier hoard sprite | 146x175 | - |
| SX_Hoard_ScoutBag_Small | UX129b | tier hoard sprite | 52x60 | - |
| SX_Hoard_ScoutBag_Medium | UX129b | tier hoard sprite | 74x84 | - |
| SX_Hoard_ScoutBag_Large | UX129b | tier hoard sprite | 96x123 | - |
| SX_Hoard_ScoutBag_Huge | UX129b | tier hoard sprite | 161x178 | - |
| SX_Hoard_WarbandChest_Small | UX129b | tier hoard sprite | 39x48 | - |
| SX_Hoard_WarbandChest_Medium | UX129b | tier hoard sprite | 59x79 | - |
| SX_Hoard_WarbandChest_Large | UX129b | tier hoard sprite | 90x120 | - |
| SX_Hoard_WarbandChest_Huge | UX129b | tier hoard sprite | 178x192 | - |
| SX_Hoard_LegionChest_Small | UX129b | tier hoard sprite | 66x76 | - |
| SX_Hoard_LegionChest_Medium | UX129b | tier hoard sprite | 70x114 | - |
| SX_Hoard_LegionChest_Large | UX129b | tier hoard sprite | 76x158 | - |
| SX_Hoard_LegionChest_Huge | UX129b | tier hoard sprite | 159x201 | - |
| SX_TabStrip_3Tabs | UX129b | tab strip, three tabs (middle selected, gold glow) | 627x95 | tab1_label [0.0447, 0.3789, 0.3317, 0.8632]; tab2_label [0.37, 0.4211, 0.6316, 0.8211]; tab3_label [0.6699, 0.3789, 0.9506, 0.8632] |
| SX_Tab_Left_Idle | UX129b | left tab, idle (neighbour overlap trimmed by the cut) | 219x87 | label [0.1187, 0.4138, 0.895, 0.9195] |
| SX_Tab_Middle_Selected | UX129b | middle tab, selected (neighbour overlap trimmed by the cut) | 198x95 | label [0.0707, 0.4211, 0.9293, 0.8211] |
| SX_Tab_Right_Idle | UX129b | right tab, idle (neighbour overlap trimmed by the cut) | 223x88 | label [0.0897, 0.4091, 0.8789, 0.9091] |
| SX_SupplyRow_Stamina | UX129b | supply row card | 768x102 | text_well [0.3021, 0.2549, 0.4714, 0.7451]; price_plate [0.7591, 0.2941, 0.944, 0.7451]; price_text [0.7943, 0.3725, 0.9219, 0.6667]; reward_socket_1 [0.4805, 0.3431, 0.5299, 0.7157]; reward_socket_2 [0.5312, 0.3431, 0.5807, 0.7157]; reward_socket_3 [0.5833, 0.3431, 0.6328, 0.7157]; reward_socket_4 [0.6354, 0.3431, 0.6849, 0.7157]; reward_socket_5 [0.6875, 0.3431, 0.737, 0.7157] |
| SX_SupplyRow_Permit | UX129b | supply row card | 774x116 | text_well [0.2997, 0.2414, 0.4677, 0.7241]; price_plate [0.7532, 0.3103, 0.9367, 0.7241]; price_text [0.7881, 0.3793, 0.9147, 0.6552]; reward_socket_1 [0.4819, 0.3448, 0.5323, 0.6897]; reward_socket_2 [0.5323, 0.3448, 0.5827, 0.6897]; reward_socket_3 [0.584, 0.3448, 0.6344, 0.6897]; reward_socket_4 [0.6357, 0.3448, 0.686, 0.6897]; reward_socket_5 [0.686, 0.3448, 0.7364, 0.681] |
| SX_DetailSheet_7Rows_BuyGold | UX129b | detail sheet | 548x357 | art_well [0.0639, 0.1317, 0.3266, 0.8179]; buy_plate [0.3923, 0.8403, 0.9142, 0.986]; buy_text [0.4562, 0.8627, 0.8577, 0.9692]; reward_socket_1 [0.4343, 0.1289, 0.4964, 0.2241]; reward_row_1_text [0.5, 0.1457, 0.8723, 0.2073]; reward_socket_2 [0.4343, 0.2185, 0.4964, 0.3137]; reward_row_2_text [0.5, 0.2353, 0.8723, 0.2969]; reward_socket_3 [0.4343, 0.3081, 0.4964, 0.4034]; reward_row_3_text [0.5, 0.3249, 0.8723, 0.3866]; reward_socket_4 [0.4343, 0.4006, 0.4964, 0.4958]; reward_row_4_text [0.5, 0.4174, 0.8723, 0.479]; reward_socket_5 [0.4343, 0.4902, 0.4964, 0.5854]; reward_row_5_text [0.5, 0.507, 0.8723, 0.5686]; reward_socket_6 [0.4343, 0.5826, 0.4964, 0.6779]; reward_row_6_text [0.5, 0.5994, 0.8723, 0.6611]; reward_socket_7 [0.4343, 0.6723, 0.4964, 0.7675]; reward_row_7_text [0.5, 0.6891, 0.8723, 0.7507] |
| SXB_GuaranteeBar_ChestCap | UX129b | guarantee bar with a marker at left, five diamond ticks and a chest end cap | 670x141 | progress_track [0.0896, 0.4255, 0.8134, 0.7801]; marker_start [0.1075, 0.4539, 0.1672, 0.7092]; tick_1 [0.1582, 0.4965, 0.1881, 0.6738]; tick_2 [0.2716, 0.4965, 0.3015, 0.6738]; tick_3 [0.3881, 0.4965, 0.4179, 0.6738]; tick_4 [0.503, 0.4965, 0.5328, 0.6738]; tick_5 [0.6164, 0.4965, 0.6463, 0.6738]; tick_6 [0.7239, 0.4965, 0.7537, 0.6738]; chest_cap_end [0.8179, 0.0709, 0.9925, 0.8865] |
| SX_Pill_Blue_Gem | UX129b | currency pill, blue gem (Gems) with an empty value well | 160x68 | icon_socket [0.05, 0.1176, 0.35, 0.8824]; value_well [0.375, 0.1765, 0.9375, 0.8235] |
| SX_Pill_Red_Ruby | UX129b | currency pill, red ruby with an empty value well | 160x67 | icon_socket [0.05, 0.1194, 0.35, 0.8955]; value_well [0.375, 0.1791, 0.9375, 0.8358] |
| SX_Pill_Gold_Coin | UX129b | currency pill, gold coin with an empty value well | 161x67 | icon_socket [0.0497, 0.1194, 0.3478, 0.8955]; value_well [0.3727, 0.1791, 0.9317, 0.8358] |
| SX_Pill_Cyan_Orb | UX129b | currency pill, cyan orb with an empty value well | 163x65 | icon_socket [0.0491, 0.1231, 0.3436, 0.9231]; value_well [0.3681, 0.1846, 0.9202, 0.8615] |
| SXB_BackButton | UX129b | round back button, gold arrow, small wing | 122x79 | - |
| SX_GlareSweep_Band | UX129b | diagonal glare-sweep band, soft alpha derived from brightness above the key | 303x378 | - |

## Glow fix
SX_Buy_Glow and SX_Banner_Selected had a pink cast in their soft glow. Fixed in the installed copies only (blue and red excess trimmed on glow pixels, per-pixel brightness kept):
{"SX_Banner_Selected": [{"pink_mean": -33.41, "glow_px": 1819, "weighted_luma": 187.98, "alpha_sum": 161450}, {"pink_mean": -86.89, "weighted_luma": 187.39, "alpha_sum": 161450, "pixels_changed": 1252}], "SX_Buy_Glow": [{"pink_mean": -32.56, "glow_px": 2916, "weighted_luma": 184.3, "alpha_sum": 283636}, {"pink_mean": -87.5, "weighted_luma": 183.93, "alpha_sum": 283636, "pixels_changed": 2103}]}