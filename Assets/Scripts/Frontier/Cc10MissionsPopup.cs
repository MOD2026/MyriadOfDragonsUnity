using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>MT-72: the squad of a mission. Up to three cards, one per lane (Front, Middle, Back); the lane is client-side only. What the server sees is the DeckSnapshotHash over the chosen card ids in lane order plus the mission type.</summary>
    public static class Cc10MissionSquad
    {
        public static readonly string[] LaneNames = { "Front", "Middle", "Back" };

        /// <summary>sha256("deck\n" + ids joined by ",") over the chosen card ids in lane order (an empty lane is skipped) followed by the mission type, the same function as the deck contract (BattleAttestationHasher).</summary>
        public static string Hash(IList<string> laneCards, string missionType)
        {
            var ids = new List<string>();
            if (laneCards != null) foreach (string id in laneCards) if (!string.IsNullOrEmpty(id)) ids.Add(id);
            ids.Add(missionType ?? string.Empty);
            return BattleAttestationHasher.DeckSnapshotHash(ids);
        }

        /// <summary>The next card for a lane when the player taps it: the cards no other lane holds, in order, then empty, then round again.</summary>
        public static string NextCard(IList<string> options, IList<string> laneCards, int lane)
        {
            if (options == null || options.Count == 0) return null;
            var cycle = new List<string>();
            foreach (string id in options)
            {
                bool taken = false;
                for (int l = 0; l < laneCards.Count; l++) if (l != lane && laneCards[l] == id) taken = true;
                if (!taken) cycle.Add(id);
            }
            cycle.Add(null);
            int at = cycle.IndexOf(string.IsNullOrEmpty(laneCards[lane]) ? null : laneCards[lane]);
            return cycle[(at + 1) % cycle.Count];
        }

        /// <summary>The first cards of the options, one per lane, so ASSIGN works without a pick.</summary>
        public static string[] AutoFill(IList<string> options)
        {
            var squad = new string[3];
            if (options != null) for (int i = 0; i < 3 && i < options.Count; i++) squad[i] = options[i];
            return squad;
        }
    }

    public sealed partial class Cc10FrontierPresenter
    {
        private readonly string[] _missionSquad = new string[3];
        private bool _missionSquadFilled;

        public string[] MissionSquadForTests => (string[])_missionSquad.Clone();

        private static List<string> SquadOptions()
        {
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            return profile != null && profile.activeDeckCardIds != null ? profile.activeDeckCardIds.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList() : new List<string>();
        }

        private static string CardNameOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return StringTable.T("missionspopup.empty", "Empty");
            Card c = CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(id) : null;
            return c != null && !string.IsNullOrEmpty(c.DisplayName) ? c.DisplayName : id;
        }

        /// <summary>MT-72: Missions &amp; Cargo as one popup over the live scene. Three mission rows (icon, name, duration, reward, state or timer, ASSIGN or CLAIM), a squad strip to pick up to three cards for Front, Middle and Back. No row plates: the rows are text on the popup with a thin rule between them. Every action is the existing row handler.</summary>
        private bool RenderMissionsPopup(Cc10FrontierSnapshot snap, List<Cc10Row> rows, Cc10TavernDto t)
        {
            var root = (RectTransform)_boardRoot;
            if (!_missionSquadFilled) { var fill = Cc10MissionSquad.AutoFill(SquadOptions()); for (int i = 0; i < 3; i++) _missionSquad[i] = fill[i]; _missionSquadFilled = true; }
            _pendingMissionKey = null;

            Image dim = Panel("MissionsDim", root, 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.6f));      // not a raycast target: the shell's Back stays reachable
            dim.raycastTarget = false;
            Image pop = Panel("MissionsPopup", root, 240, 90, 1440, 900, new Color(0.08f, 0.15f, 0.25f, 0.98f));
            pop.raycastTarget = true;
            var pr = (RectTransform)pop.transform;
            Image headerPlate = Panel("CleanHeader", pr, 24f, 16f, 1392f, 66f, new Color(0.92f, 0.87f, 0.72f, 1f));
            Text title = GuildKit.Label(pr, "Title", StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO"), 48f, 20f, 760f, 54f, 38, TextAnchor.MiddleLeft, new Color(0.12f, 0.18f, 0.26f, 1f), true);
            int activeCount = snap.missions == null ? 0 : snap.missions.Count(m => m.status == Cc10MissionStatus.Active);
            bool capBlocked = snap.gold != null && snap.gold.cap > 0 && snap.gold.remaining <= 0;
            string header = StringTable.F("missionspopup.slots", "Slots {0}/{1}", activeCount.ToString(), t.activeMissionSlots.ToString());
            if (snap.gold != null && snap.gold.cap > 0) header += "   " + (capBlocked ? StringTable.T("missionspopup.gold_cap", "Gold limit reached today") : StringTable.F("missionspopup.gold_left", "Gold left today {0}", Mathf.Max(0, snap.gold.remaining).ToString("N0")));
            Text head = GuildKit.Label(pr, "Header", header, 620f, 30f, 760f, 38f, 24, TextAnchor.MiddleRight, new Color(0.12f, 0.18f, 0.26f, 1f), false);
            head.horizontalOverflow = HorizontalWrapMode.Overflow;

            // ---- the squad: Front, Middle, Back, one card each (tap a lane to change its card)
            GuildKit.Label(pr, "SquadCaption", StringTable.T("missionspopup.squad", "SQUAD (up to 3 cards)"), 36f, 84f, 560f, 40f, 24, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            List<string> options = SquadOptions();
            for (int lane = 0; lane < 3; lane++)
            {
                int captured = lane;
                string text = StringTable.T("missionspopup.lane_" + Cc10MissionSquad.LaneNames[lane].ToLowerInvariant(), Cc10MissionSquad.LaneNames[lane].ToUpperInvariant()) + ": " + CardNameOf(_missionSquad[lane]);
                RingButton(pr, "Btn_SquadLane_" + lane, text, 36f + lane * 460f, 126f, 440f, 64f, false, options.Count > 0, () =>
                {
                    _missionSquad[captured] = Cc10MissionSquad.NextCard(options, _missionSquad, captured);
                    Render();
                });
            }

            // ---- the three mission rows
            Cc10Rules.MissionRule[] rules = Cc10Rules.MissionRules;
            string[] medals = { "Guild_Tile_Members_Medallion", "Guild_Tile_Research_Medallion", "Guild_Tile_GuildStore_Medallion" };
            const float RowTop = 214f, RowPitch = 220f;
            for (int i = 0; i < rules.Length && i < 3; i++)
            {
                Cc10Rules.MissionRule rule = rules[i];
                float y = RowTop + i * RowPitch;
                Image techCard = Panel("TechCard_" + i, pr, 28f, y - 8f, 1384f, 198f, new Color(0.88f, 0.86f, 0.77f, 1f));
                techCard.raycastTarget = false;
                if (i < 2) Panel("Connector_" + i, pr, 716f, y + 190f, 2f, 22f, new Color(0.76f, 0.78f, 0.82f, 0.75f));
                GuildKit.Icon(pr, "Seal_" + i, GuildKit.Landing(medals[i % medals.Length]), 36f, y + 20f, 120f, 100f);
                GuildKit.Label(pr, "Name_" + i, Cc10ViewModels.MissionTitle(rule.Type).ToUpperInvariant(), 180f, y, 640f, 56f, 32, TextAnchor.MiddleLeft, new Color(0.12f, 0.15f, 0.20f, 1f), true);
                GuildKit.Label(pr, "Meta_" + i, StringTable.F("missionspopup.meta", "{0}  -  {1} Stamina  -  {2} per day", MinutesText(rule.Minutes), Cc10Rules.MissionStaminaCost.ToString(), rule.DailyLimit.ToString()), 180f, y + 58f, 700f, 40f, 24, TextAnchor.MiddleLeft, new Color(0.25f, 0.28f, 0.34f, 1f), false);
                GuildKit.Currency(pr, "RewardGoldIcon_" + i, "Gold", 180f, y + 108f, 40f);
                GuildKit.Label(pr, "RewardGold_" + i, Cc10Rules.MissionGoldReward.ToString("N0"), 226f, y + 104f, 150f, 48f, 26, TextAnchor.MiddleLeft, new Color(0.12f, 0.15f, 0.20f, 1f), true);
                GuildKit.Currency(pr, "RewardMatIcon_" + i, "Materials", 400f, y + 108f, 40f);
                GuildKit.Label(pr, "RewardMat_" + i, Cc10Rules.MissionMaterialReward.ToString("N0"), 446f, y + 104f, 150f, 48f, 26, TextAnchor.MiddleLeft, new Color(0.12f, 0.15f, 0.20f, 1f), true);

                Cc10Row claim = null, assign = null, abandon = null, live = null;
                foreach (Cc10Row r in rows)
                {
                    if (MissionTypeOf(r, snap) != rule.Type) continue;
                    if (r.Endpoint == Cc10Endpoints.ClaimMission) claim = claim ?? r;
                    else if (r.Endpoint == Cc10Endpoints.AssignMission) assign = assign ?? r;
                    else if (r.Endpoint == Cc10Endpoints.AbandonMission) { abandon = abandon ?? r; live = live ?? r; }
                }
                bool locked = t.level < rule.UnlockTavernLevel;
                string state = claim != null ? FirstLine(claim.Detail) : live != null ? FirstLine(live.Detail)      // the timer of an active mission is its row's remaining time
                    : locked ? StringTable.F("missionspopup.unlocks", "Unlocks at Tavern Level {0}", rule.UnlockTavernLevel.ToString()) : assign != null ? StringTable.T("missionspopup.ready", "Ready") : StringTable.T("missionspopup.no_spot", "No spot available");
                Text st = GuildKit.Label(pr, "State_" + i, state, 900f, y + 10f, 500f, 56f, 26, TextAnchor.MiddleRight, new Color(0.18f, 0.34f, 0.25f, 1f), true);
                st.horizontalOverflow = HorizontalWrapMode.Overflow;

                Cc10Row act = claim ?? assign;
                bool actOn = act != null && act.ActionEnabled && !(act == claim && capBlocked) && !locked && (claim != null || _missionSquad.Any(c => !string.IsNullOrEmpty(c)) || SquadOptions().Count == 0);
                Cc10Row capturedAct = act;
                string missionType = rule.Type;
                string label = claim != null ? StringTable.T("missionspopup.claim", "CLAIM") : StringTable.T("missionspopup.assign", "ASSIGN");
                RingButton(pr, "Btn_" + (claim != null ? "Claim" : "Assign") + "_" + i, label, abandon != null ? 1000f : 1184f, y + 90f, abandon != null ? 200f : 220f, 64f, true, actOn, () =>
                {
                    if (capturedAct == null) return;
                    if (capturedAct.Endpoint == Cc10Endpoints.AssignMission) capturedAct.Payload["deckSnapshotHash"] = Cc10MissionSquad.Hash(_missionSquad, missionType);      // the chosen cards bind through the existing hash check
                    RunRow(capturedAct);
                });
                if (abandon != null)
                {
                    Cc10Row ab = abandon;
                    RingButton(pr, "Btn_Abandon_" + i, StringTable.T("missionspopup.abandon", "ABANDON"), 1216f, y + 90f, 188f, 64f, false, ab.ActionEnabled, () => RunRow(ab));
                }
            }
            return true;
        }
    }
}
