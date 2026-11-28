using System.Collections.Generic;
using MyriadOfDragons.Empire;

/// <summary>Player-facing copy for the VANGUARD hub: the one-line tile subtitle, the daily-limit line and the HOW IT WORKS panel (three steps, a limit line and a
/// reward line). Every line is from docs/UI_COPY_D113_2026-10-13.md (twelve words or fewer); the daily-limit lines come from rules the game already has.
/// Nothing here is a number the rules do not carry.</summary>
public static class HowItWorksCopy
{
    public sealed class Entry
    {
        public string Subtitle;
        public string[] Steps;
        public string Limit;
        public string Reward;
    }

    private static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>
    {
        ["COMMAND CIRCUIT"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_circuit_trials", "Complete Circuit trials."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_formation_trial", "Complete the Formation Trial."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_collection_trial", "Complete the Collection Trial."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_war_room_trial", "Complete the War Room Trial.") },
            Limit = "3 trials a day.", Reward = "Each clear: 250 Gold + 800 Materials. All 3: +500 Gold + 1 Medal. 7-day cycle: +2,500 Gold.",
        },
        ["MEMORY EXPEDITION"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.match_hidden_tiles", "Match hidden tiles."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.match_pairs_by_tapping_two_cards_at", "Match pairs by tapping two cards at a time."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.clear_rounds_1_2_and_3_before_your_m", "Clear Rounds 1, 2 and 3 before your mistakes run out."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.claim_your_reward_or_replay_in_pract", "Claim your reward, or replay in Practice for no reward.") },
            Limit = null, Reward = MyriadOfDragons.UI.StringTable.T("howitworkscopy.one_rewarded_run_per_day_max_350_gol", "One rewarded run per day. Max: 350 Gold, 1 Stamina, 5 XP."),
        },
        ["MISSIONS"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_available_missions", "Complete available missions."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.choose_a_mission", "Choose a mission."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.spend_the_required_stamina", "Spend the required Stamina."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_mission_before_returnin", "Complete the mission before returning.") },
            Limit = $"Limit: {MissionLimits()} per day", Reward = "Reward: 300 Gold + 200 Materials",
        },
        ["GUILD EXPEDITION"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_guild_objectives", "Complete guild objectives."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.choose_an_available_objective", "Choose an available objective."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_objective_with_your_gui", "Complete the objective with your guild."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.submit_the_completed_objective", "Submit the completed objective.") },
            Limit = MyriadOfDragons.UI.StringTable.T("howitworkscopy.limit_4_permits_per_week_shared", "Limit: 4 Permits per week, shared"), Reward = null,
        },
        ["WAR ROOM"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.review_battle_records", "Review battle records."),
            Steps = new[] { "Place or swap units using your Orders budget.", "Check the objective and adjust your formation.", "Meet the objective to solve it. Reset to try again." },
            Limit = null, Reward = MyriadOfDragons.UI.StringTable.T("howitworkscopy.objectives_survive_clashes_defeat_ta", "Objectives: Survive Clashes, Defeat Target, Hold Lane, Stay Under Budget"),
        },
        ["CARGO"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.review_available_cargo_actions", "Review available cargo actions."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.choose_an_available_cargo_action", "Choose an available cargo action."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.follow_the_displayed_requirements", "Follow the displayed requirements."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.return_when_the_action_ends", "Return when the action ends.") },
            Limit = null, Reward = null,
        },
        ["VEIN RELAY"] = new Entry
        {
            Subtitle = MyriadOfDragons.UI.StringTable.T("howitworkscopy.join_an_available_session", "Join an available session."),
            Steps = new[] { MyriadOfDragons.UI.StringTable.T("howitworkscopy.join_an_available_vein_relay_session", "Join an available Vein Relay session."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.follow_the_session_rules", "Follow the session rules."), MyriadOfDragons.UI.StringTable.T("howitworkscopy.complete_the_current_round", "Complete the current round.") },
            Limit = null, Reward = null,
        },
    };

    private static string MissionLimits()
    {
        var rules = MyriadOfDragons.Frontier.Cc10Rules.MissionRules;
        var parts = new string[rules.Length];
        for (int i = 0; i < rules.Length; i++) parts[i] = rules[i].DailyLimit.ToString();
        return string.Join(" / ", parts);
    }

    public static Entry For(string hubLabel) => hubLabel != null && Table.TryGetValue(Key(hubLabel), out Entry e) ? e : null;

    /// <summary>MT-72: the merged tile is called MISSIONS &amp; CARGO in the hub; its copy is the Missions entry.</summary>
    private static string Key(string hubLabel) => hubLabel == MyriadOfDragons.UI.StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO") ? "MISSIONS" : hubLabel;

    public static string Subtitle(string hubLabel) => For(hubLabel)?.Subtitle;

    /// <summary>The short daily-limit line under a hub tile, from rules the game already has; null when no daily rule exists.</summary>
    public static string DailyLimitLine(string hubLabel)
    {
        switch (Key(hubLabel))
        {
            case "COMMAND CIRCUIT": return "3 trials per day";
            case "MISSIONS":
            {
                var rules = MyriadOfDragons.Frontier.Cc10Rules.MissionRules;
                var parts = new string[rules.Length];
                for (int i = 0; i < rules.Length; i++) parts[i] = rules[i].DailyLimit.ToString();
                return MyriadOfDragons.UI.StringTable.F("howitworkscopy.per_day", "{0} per day", string.Join(" / ", parts));
            }
            case "GUILD EXPEDITION": return "4 Permits per week, shared";
            default: return null;
        }
    }
}
