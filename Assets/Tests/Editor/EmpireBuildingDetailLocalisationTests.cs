using System.Collections.Generic;
using System.Text.RegularExpressions;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2628: every literal the Empire building detail panel draws goes through StringTable. A marker language ("de" is replaced for the test) maps each key to "Ä " + its English; any visible text without the marker is still hard-coded English. The names (building.*.name) and the effect keys are marked too; only numbers and duration units are exempt.</summary>
    public sealed class EmpireBuildingDetailLocalisationTests
    {
        private GameObject _host;
        private static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            { "empirebuildingdetailcopy.campaign_open", "Campaign open: Ch{0}" },
            { "empirebuildingdetailcopy.cap_hp_v2", "Cap {0}, Start HP {1}" }, { "empirebuildingdetailpresenter.next_effect_level", "NEXT (LEVEL {0}): {1}" }, { "empirebuildingeffect.storage_held", "Holds {0} of {1} Materials" },
            { "empirebuildingdetailcopy.castle_lv", "Castle Lv. {0}" },
            { "empirebuildingdetailcopy.castle_next", "higher Resource cap and Start HP" },
            { "empirebuildingdetailcopy.cost_gold", "{0} Gold" },
            { "empirebuildingdetailcopy.cost_materials", "{0} Materials" },
            { "empirebuildingdetailcopy.current_reached", "Current level reached." },
            { "empirebuildingdetailcopy.deck_slots", "{0} Deck Slots" },
            { "empirebuildingdetailcopy.flat", "Flat building: no further upgrades." },
            { "empirebuildingdetailcopy.gate_status", "Opens Campaign chapters. Raid defence needs online services." },
            { "empirebuildingdetailcopy.level", "LEVEL {0}" },
            { "empirebuildingdetailcopy.max_ladder", "MAX (Materials ladder)" },
            { "empirebuildingdetailcopy.max_no_timer", "MAX — no further build timer" },
            { "empirebuildingdetailcopy.maximum_reached", "Maximum level reached." },
            { "empirebuildingdetailcopy.next_tier", "next tier" },
            { "empirebuildingdetailcopy.next_tier_payoff", "Next-tier payoff is on the Empire row before Gold commit (v1)." },
            { "empirebuildingdetailcopy.no_cost", "No cost" },
            { "empirebuildingdetailcopy.no_effect", "This building's current level is active." },
            { "empirebuildingdetailcopy.non_upgrade", "NON-UPGRADE BUILDING" },
            { "empirebuildingdetailcopy.structure_active", "Structure progression active." },
            { "empirebuildingdetailcopy.structure_level", "STRUCTURE LEVEL {0}" },
            { "empirebuildingdetailcopy.supports_embassy", "Supports Embassy interlock progression." },
            { "empirebuildingdetailpresenter.building_left", "Building Level {0}: {1} left." },
            { "empirebuildingdetailpresenter.built_collect", "Level {0} is built. Collect it." },
            { "empirebuildingdetailpresenter.claimed_materials", "Claimed +{0} Materials." },
            { "empirebuildingdetailpresenter.collect", "COLLECT" },
            { "empirebuildingdetailpresenter.cost_max", "MAX" },
            { "empirebuildingdetailpresenter.could_not_start", "Upgrade could not start." },
            { "empirebuildingdetailpresenter.flat_building", "No upgrades: a flat building." },
            { "empirebuildingdetailpresenter.level_n", "Level {0}" },
            { "empirebuildingdetailpresenter.lv_to_lv", "Lv {0} > Lv {1}" },
            { "empirebuildingdetailpresenter.max_level_reached", "Max level reached." },
            { "empirebuildingdetailpresenter.none", "None" },
            { "empirebuildingdetailpresenter.not_upgradable", "NOT UPGRADABLE" },
            { "empirebuildingdetailpresenter.nothing_to_claim", "Nothing ready to claim." },
            { "empirebuildingdetailpresenter.ready", "READY" },
            { "empirebuildingdetailpresenter.ready_levels", "Ready: Level {0} to {1}." },
            { "empirebuildingdetailpresenter.started", "Upgrade started." },
            { "empirebuildingdetailpresenter.upgrade", "UPGRADE" },
            { "empirebuildingeffect.next_level", "Level {0}: {1}" },
            { "empirebuildingeffect.no_active", "No active effect." },
            { "empireinterlock.building_lv", "{0} Lv {1}" },
            { "empireinterlock.castle_lv", "Castle Lv {0}" },
            { "empireinterlock.chapter1", "Chapter 1 cleared" },
            { "empireinterlock.chapter2", "Chapter 2 cleared" },
            { "empireinterlock.requires", "Requires {0}" },
            { "empireinterlock.stage_cleared", "stage {0} cleared" },
            { "empireupgradequote.btn_busy", "BUSY" },
            { "empireupgradequote.btn_castle_first", "CASTLE L{0} FIRST" },
            { "empireupgradequote.btn_earn_mats", "EARN MATERIALS" },
            { "empireupgradequote.btn_later", "LATER UPDATE" },
            { "empireupgradequote.btn_need_gold", "NEED GOLD" },
            { "empireupgradequote.btn_see_req", "SEE REQUIREMENT" },
            { "empireupgradequote.campaign_ch", "Campaign Ch{0}" },
            { "empireupgradequote.castle_l", "Castle L{0}" },
            { "empireupgradequote.gate_stays", "Gate L{0} (Campaign stays Ch{1})" },
            { "empireupgradequote.gold_sources", "Gold comes from Campaign stage clears, Daily Quests and the Shop." },
            { "empireupgradequote.later_update", "No upgrade available for this building right now." },
            { "empireupgradequote.lets_barracks", "lets you upgrade Barracks to L{0}" },
            { "empireupgradequote.lets_gate", "lets you upgrade Gate to L{0}" },
            { "empireupgradequote.materials_sources", "Materials come from Campaign stage first-clears, Empire Expedition clears and Daily Quests." },
            { "empireupgradequote.need_gold", "Need {0} more Gold. {1}" },
            { "empireupgradequote.need_materials", "Need {0} more Materials. {1}" },
            { "empireupgradequote.one_at_a_time", "One upgrade at a time: collect it or wait for the timer." },
            { "empireupgradequote.you_have", "{0} (you have Lv {1})." },
            { "uibackbutton.back", "< BACK" }, { "building.castle.name", "Castle" }, { "building.barracks.name", "Barracks" }, { "building.gate.name", "Gate" }, { "building.storage.name", "Storage" },
            { "empirebuildingdetailpresenter.current_effect", "CURRENT: {0}" }, { "empirebuildingdetailpresenter.next_effect", "NEXT: {0}" }, { "empirebuildingdetailpresenter.requires", "REQUIRES: {0}" },
            { "empirebuildingdetailpresenter.fn_deck", "DECK" }, { "empirebuildingdetailpresenter.fn_avatar", "AVATAR" }, { "empirebuildingdetailpresenter.fn_campaign", "CAMPAIGN" },
            { "empirebuildingeffect.castle_v2", "Resource cap {0}, start HP {1}" }, { "empirebuildingeffect.barracks", "{0} deck slots" }, { "empirebuildingeffect.gate", "Campaign open to chapter {0}" }
        };

        [TearDown] public void TearDown() { StringTable.Clear(); StringTable.SetLanguage("en"); if (_host != null) Object.DestroyImmediate(_host); }

        private static readonly Regex NumberOnly = new Regex(@"^[0-9 .,/>+-]*(min|[KMBkmhds])?[0-9 .,]*(min|[KMBkmhds])*$");

        [TestCase(EmpireBuildingKind.Barracks)] [TestCase(EmpireBuildingKind.Castle)] [TestCase(EmpireBuildingKind.Gate)] [TestCase(EmpireBuildingKind.Storage)]
        public void EveryDrawnTextComesFromTheTable(EmpireBuildingKind kind)
        {
            var table = new Dictionary<string, string>(); foreach (var kv in Keys) table[kv.Key] = "Ä " + kv.Value;
            StringTable.Register("de", table); StringTable.SetLanguage("de"); Assert.AreEqual("de", StringTable.Current);
            _host = new GameObject("DetailLocHost"); var d = _host.AddComponent<EmpireBuildingDetailPresenter>(); d.Initialize(kind, () => { });
            GameObject canvas = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName); Assert.IsNotNull(canvas);
            var english = new List<string>();
            foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
                if (!string.IsNullOrWhiteSpace(t.text) && !t.text.Contains("Ä") && !NumberOnly.IsMatch(t.text.Trim())) english.Add(t.name + "=" + t.text);
            Assert.IsEmpty(english, "still not from the table: " + string.Join(" | ", english));
        }
    }
}
