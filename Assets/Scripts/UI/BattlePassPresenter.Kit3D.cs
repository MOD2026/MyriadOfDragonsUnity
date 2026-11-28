using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>WH-63: the Battle Pass screen on the BattlePass3DV1 kit (one kit, no 2D mix). Every tier cell comes from the real locked tier tables and the profile (claimed counts,
    /// Season XP); handlers and claim rules are unchanged. Free track: locked / available / claimed plates; premium track: locked / claimed plates (premium cannot be unlocked yet, so
    /// no premium cell is ever "available"). The XP bar is the kit's Bar_Progress: the piece bakes a sample of five lit chevrons, so the lit part is covered with a crop of its own dark
    /// chevrons and the runtime fill is a crop of its lit chevrons revealed by a fill amount (real pixels of the same piece, no flat colour).</summary>
    public partial class BattlePassPresenter
    {
        public static bool LabelRectInsidePlateForTests(Rect label, Rect plate, float padding) =>
            label.xMin >= plate.xMin + padding && label.xMax <= plate.xMax - padding &&
            label.yMin >= plate.yMin + padding && label.yMax <= plate.yMax - padding;

        private static void FitSingleLine(Text label, int minimumSize)
        {
            if (label == null) return;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minimumSize;
            label.resizeTextMaxSize = Mathf.Max(minimumSize, label.fontSize);
        }

        private const string K3 = Guild3D.BattlePass;
        private Image _bpFill;
        private Text _kitLevelText;
        private const float BarX = 420f, BarY = 205f, BarW = 1000f;
        private const float BarPieceW = 1187f, BarPieceH = 209f;
        // groove and lit-chevron rects of the Bar_Progress piece (px, top-left origin)
        private static readonly Rect BarGroove = new Rect(148f, 90f, 914f, 56f), BarLit = new Rect(148f, 90f, 458f, 56f), BarDark = new Rect(606f, 90f, 456f, 56f);

        private static bool Kit3DReady => UtilityPieceKit.Get("BattlePass", "BP_Frame_Main") != null && UtilityPieceKit.Get("BattlePass", "BP_Reward_Tile_Normal_1") != null;      // CR-579: the V4 BP_* pieces

        private static Sprite CropOf(string piece, Rect px)
        {
            Sprite src = Guild3D.Get(K3, piece);
            if (src == null || src.texture == null) return null;
            Texture2D tex = src.texture;
            Sprite crop = Sprite.Create(tex, new Rect(px.x, tex.height - px.y - px.height, px.width, px.height), new Vector2(0.5f, 0.5f), 100f);
            crop.name = piece; // a crop of the piece's own pixels keeps the piece name
            return crop;
        }

        private static Rect BarRect(Rect piecePx) // a piece-px rect as a canvas-px rect of the placed bar
        {
            float s = BarW / BarPieceW;
            return new Rect(BarX + piecePx.x * s, BarY + piecePx.y * s, piecePx.width * s, piecePx.height * s);
        }

        private void BuildKit3D(Image backdrop)
        {
            backdrop.sprite = null;
            backdrop.color = new Color(0.05f, 0.07f, 0.10f, 1f); // opaque letterbox fill under the kit pieces
            Transform root = _canvasObj.transform;

            // CR-579: drawn from the BP_* utility pieces (UtilityPieces4DV1/BattlePass); the Back is the shared one. Rewards are Gold (the locked tier tables) with the game's own Gold icon.
            // ---- header: shared Back, title, season length and the season's end
            GameObject header = new GameObject("BattlePassHeader", typeof(RectTransform));
            header.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)header.transform);
            UtilityPieceKit.Add(header.transform, "HeaderPlate", "BattlePass", "BP_Header_Plate_Wide", 596f, 2f, 728f, 92f);
            Text title = Guild3D.Label(header.transform, "Title", StringTable.T("battlepasspresenter_kit3d.battle_pass", "BATTLE PASS"), 640f, 20f, 640f, 56f, 44, Guild3D.Gold, true);
            FitSingleLine(title, 16);
            UtilityPieceKit.Add(header.transform, "SeasonLengthPlate", "BattlePass", "BP_Tab_Plate_Wide", 600f, 98f, 355f, 58f);
            Text seasonLength = Guild3D.Label(header.transform, "SeasonLength", BattlePassOpenValues.SeasonLengthCopy, 640f, 106f, 280f, 42f, 24, Guild3D.Ivory, false);
            FitSingleLine(seasonLength, 16);
            UtilityPieceKit.Add(header.transform, "SeasonTimerPlate", "BattlePass", "BP_Tab_Plate_Narrow", 985f, 98f, 325f, 58f);
            System.DateTime seasonEnd = BattlePassSeason.SeasonStart().AddDays((BattlePassSeason.SeasonId(ServerClock.UtcNow) + 1) * (double)BattlePassOpenValues.SeasonLengthDays);
            Text seasonTimer = Guild3D.Label(header.transform, "SeasonTimer", StringTable.F("battlepasspresenter_kit3d.ends_in", "Ends in {0}", LiveEvents.FormatSpan(seasonEnd - ServerClock.UtcNow)), 1015f, 106f, 270f, 42f, 24, Guild3D.Ivory, false);
            FitSingleLine(seasonTimer, 16);
            UiBackButton.Create(header.transform, () => { TeardownUI(); _onBackToHome?.Invoke(); });
            UtilityPieceKit.Add(root, "SeasonInfoPlate", "BattlePass", "BP_Tab_Plate_Wide", 600f, 166f, 720f, 70f);
            Text seasonInfo = Guild3D.Label(root, "SeasonInfo", StringTable.T("battlepasspresenter_kit3d.season_name", "SEASON 1"), 620f, 174f, 250f, 50f, 22, Guild3D.Gold, true, TextAnchor.MiddleLeft);
            FitSingleLine(seasonInfo, 18);
            PlayerProfile infoProfile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int infoClaimed = BattlePassOpenValues.ClaimedFreeTierCount(infoProfile);
            string infoReward = infoClaimed < BattlePassOpenValues.FreeTierGold.Length ? StringTable.F("battlepasspresenter_kit3d.next_free_reward", "NEXT FREE REWARD: {0} GOLD", BattlePassOpenValues.FreeTierGold[infoClaimed].ToString("N0")) : StringTable.T("battlepasspresenter_kit3d.all_free_tiers_claimed", "ALL FREE TIERS CLAIMED");
            Text rewardInfo = Guild3D.Label(root, "NextFreeReward", infoReward, 875f, 174f, 420f, 50f, 20, Guild3D.Ivory, true, TextAnchor.MiddleLeft);
            FitSingleLine(rewardInfo, 18);

            // ---- season XP: the level plate, the slim track with the runtime fill, ONE XP line
            GameObject xp = new GameObject("SeasonXpRow", typeof(RectTransform));
            xp.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)xp.transform);
            UtilityPieceKit.Add(xp.transform, "XpTrack", "BattlePass", "BP_Track_Empty", 500f, 262f, 960f, 54f);
            _bpFill = UtilityPieceKit.Add(xp.transform, "XpBar", "BattlePass", "BP_Track_Fill", 510f, 267f, 940f, 44f);
            _bpFill.type = Image.Type.Filled; _bpFill.fillMethod = Image.FillMethod.Horizontal; _bpFill.fillOrigin = 0;
            ApplyKit3DXpFill();

            Image badge = UtilityPieceKit.Add(xp.transform, "LevelMedallion", "BattlePass", "BP_Plate_Octagon", 190f, 170f, 270f, 100f);
            int perTier = BattlePassOpenValues.SeasonXpPerTier is int pt && pt > 0 ? pt : 0;
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int level = perTier > 0 ? (profile?.passSeasonXp ?? 0) / perTier + 1 : 1;
            _kitLevelText = Guild3D.Label(badge.transform, "Level", StringTable.F("battlepasspresenter_kit3d.level_n", "LEVEL {0}", level), 20f, 27f, 230f, 48f, 32, Guild3D.Gold, true);
            FitSingleLine(_kitLevelText, 18);
            Text xpCaption = Guild3D.Label(xp.transform, "SeasonXpCaption", StringTable.T("battlepasspresenter_kit3d.season_xp", "Season XP"), 500f, 208f, 300f, 46f, 30, Guild3D.Ivory, true, TextAnchor.MiddleLeft);
            FitSingleLine(xpCaption, 18);
            _xpValuesText = Guild3D.Label(xp.transform, "XpValues", MetagameShellProfileBinding.PassTierProgressLine(), 860f, 208f, 600f, 46f, 28, Guild3D.Ivory, true, TextAnchor.MiddleRight);

            // ---- tracks: the framed table, tier labels, row plates and the cells
            GameObject table = new GameObject("TrackTable", typeof(RectTransform));
            table.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)table.transform);
            UtilityPieceKit.Add(table.transform, "TrackFrame", "Events", "EV_Pass_Card_Frame", 25f, 388f, 1870f, 505f);
            int cols = Mathf.Min(BattlePassOpenValues.ShellTierWellCount, 8);
            const float X0 = 270f, Pitch = 198f, W = 190f, H = 167f, FreeY = 470f, PremY = 653f;
            for (int i = 0; i < cols; i++)
            {
                GameObject hdr = new GameObject($"TierHeader_{i}", typeof(RectTransform));
                hdr.transform.SetParent(table.transform, false);
                GuildKit.Place((RectTransform)hdr.transform, X0 + i * Pitch, 424f, W, 48f);
                Image hdrPlate = UtilityPieceKit.Add(hdr.transform, "TierPlate", "BattlePass", "BP_Tier_Label_" + (i + 1), 0f, 0f, W, 48f);
                Text tier = Guild3D.Label(hdr.transform, "TierIndex", StringTable.F("battlepasspresenter_kit3d.tier_n", "TIER {0}", i + 1), 10f, 4f, W - 20f, 40f, 22, Guild3D.Ivory, true);
                FitSingleLine(tier, 16);
            }
            UtilityPieceKit.Add(table.transform, "FreeTrackPlate", "Events", "EV_Plate_Long", 40f, FreeY, 222f, H);
            Text freeTrack = Guild3D.Label(table.transform, "FreeTrackText", "FREE\nTRACK", 76f, FreeY + 30f, 150f, 104f, 24, Guild3D.Ivory, true);
            freeTrack.resizeTextForBestFit = true; freeTrack.resizeTextMinSize = 20; freeTrack.resizeTextMaxSize = 24; freeTrack.horizontalOverflow = HorizontalWrapMode.Wrap; freeTrack.verticalOverflow = VerticalWrapMode.Truncate;
            UtilityPieceKit.Add(table.transform, "PremiumTrackBanner", "Events", "EV_Plate_Wide", 40f, PremY, 222f, H);
            Text premiumLabel = Guild3D.Label(table.transform, "PremiumTrackText", StringTable.T("battlepasspresenter_kit3d.premium", "PREMIUM TRACK"), 48f, PremY + 50f, 206f, 66f, 26, Guild3D.Gold, true);
            FitSingleLine(premiumLabel, 16);
            BuildKit3DRow(table.transform, "FreeTrackRow", false, X0, Pitch, W, H, FreeY, cols);
            BuildKit3DRow(table.transform, "PremiumTrackRow", true, X0, Pitch, W, H, PremY, cols);

            // ---- premium bar: the unlock control (premium cannot be unlocked yet: the disabled claim plate), the next-tier claim, the status line
            GameObject bar = new GameObject("PremiumBar", typeof(RectTransform));
            bar.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)bar.transform);
            // CR-494 (P494): the Premium / Claim row moves up 22 px (925 -> 903) to sit under the track frame (it ends at y 893), not detached from it
            const float bottomPlateY = 903f, bottomPlateW = 540f, bottomGap = 86f;
            // CR-674 (P674): the bottom-left "PREMIUM TRACK" plate (and its text) is removed: it repeated the PREMIUM label of the track and had no action
            Button unlock = UtilityPieceKit.AddButton(bar.transform, "Btn_UnlockPremium", "BattlePass", "BP_Button_Wide_Grey_Disabled", 64f + bottomPlateW + bottomGap, bottomPlateY, bottomPlateW, 88f,
                () => { BattlePassClaimResult r = BattlePassOpenValues.TryUnlockPremium(); SetStatus(r.Message); });
            Text unlockLabel = Guild3D.FieldIn(unlock.transform, new PlateField(0.08f, 0.15f, 0.92f, 0.85f), "Label", StringTable.T("battlepass.premium_opens_season_2_tag", "Premium opens with Season 2"), 24, Guild3D.Ivory, true, TextAnchor.MiddleCenter);
            FitSingleLine(unlockLabel, 16);
            PlayerProfile pf = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int claimedFree = BattlePassOpenValues.ClaimedFreeTierCount(pf);
            bool canClaim = claimedFree < cols;
            string claimPiece = canClaim ? "BP_Button_Wide_Blue_Normal" : "BP_Button_Wide_Grey_Disabled";
            Button claim = UtilityPieceKit.AddButton(bar.transform, "Btn_ClaimNext", "BattlePass", claimPiece, 64f + (bottomPlateW + bottomGap) * 2f, bottomPlateY, bottomPlateW, 88f, () => AttemptClaim(claimedFree, false), canClaim);
            Text claimLabel = Guild3D.FieldIn(claim.transform, new PlateField(0.08f, 0.15f, 0.92f, 0.85f), "Label", StringTable.T("battlepasspresenter_kit3d.claim", "CLAIM"), 28, Color.white, true, TextAnchor.MiddleCenter);
            FitSingleLine(claimLabel, 16);
            _statusText = Guild3D.Label(bar.transform, "StatusLine", PlayerStatusLine(), 270f, 1038f, 1500f, 36f, 22, new Color(0.85f, 0.75f, 0.5f), false);
            FitSingleLine(_statusText, 16);
#if !MOD_DEMO_DATA
            bar.SetActive(false);
#endif
        }

        private void ApplyKit3DXpFill()
        {
            if (_bpFill == null) return;
            _bpFill.fillAmount = SeasonXpFraction();
            _bpFill.gameObject.SetActive(_bpFill.sprite != null && _bpFill.fillAmount > 0.001f);
        }

        private void BuildKit3DRow(Transform parent, string rowName, bool premium, float x0, float pitch, float w, float h, float rowY, int cols)
        {
            GameObject row = new GameObject(rowName, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)row.transform);

            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int claimed = premium ? BattlePassOpenValues.ClaimedPaidTierCount(profile) : BattlePassOpenValues.ClaimedFreeTierCount(profile);
            int[] table = premium ? BattlePassOpenValues.PaidTierGold : BattlePassOpenValues.FreeTierGold;
            for (int i = 0; i < cols; i++)
            {
                int tier = i; bool capturedPremium = premium;
                string piece;
                int k = i + 1;      // the piece set is numbered per column
                if (i < claimed) piece = "BP_Reward_Tile_Claimed_" + k;
                else if (!premium) piece = i == claimed ? "BP_Reward_Tile_Ready_" + k : "BP_Reward_Tile_Normal_" + k;
                else piece = "BP_Reward_Tile_Locked_" + k; // MS-45 N-26: the premium track cannot be unlocked yet
                Button well = UtilityPieceKit.AddButton(row.transform, $"TierWell_{i}", "BattlePass", piece, x0 + i * pitch, rowY, w, h, () => AttemptClaim(tier, capturedPremium));
                bool dim = i >= claimed && premium;
                Image coin = UtilityPieceKit.AddSprite(well.transform, "RewardIcon", CurrencyIcons.Get(CurrencyKind.Gold, 96f), (w - 84f) * 0.5f, 18f, 84f, 84f);
                coin.preserveAspect = true; coin.color = dim ? new Color(1f, 1f, 1f, 0.5f) : i < claimed ? new Color(1f, 1f, 1f, 0.7f) : Color.white;
                string reward = table != null && i < table.Length ? table[i].ToString("N0") : string.Empty;
                Text amount = Guild3D.Label(well.transform, "RewardAmount", reward, 20f, 110f, w - 40f, 40f, 26, Guild3D.Ivory, true);
                FitSingleLine(amount, 16);
                if (i < claimed) { Text mark = Guild3D.Label(well.transform, "ClaimedMark", StringTable.T("battlepasspresenter_kit3d.claimed", "CLAIMED"), 10f, 6f, w - 20f, 26f, 20, new Color(0.62f, 0.95f, 0.72f, 1f), true); FitSingleLine(mark, 16); }
            }
        }
    }
}
