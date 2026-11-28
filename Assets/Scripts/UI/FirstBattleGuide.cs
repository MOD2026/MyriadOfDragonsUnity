
namespace MyriadOfDragons.UI
{
    /// <summary>P2670: the plain rules of the guided first battles (stages 1-1, 1-2, 1-3). No MonoBehaviour, fully testable.</summary>
    public static class FirstBattleGuide
    {
        /// <summary>Spells shown in the guided battle of a stage: none in 1-1, one in 1-2, the full rail (-1 = untouched) from 1-3 on.</summary>
        public static int SpellCapForStage(string stageId) => stageId == "1-1" ? 0 : stageId == "1-2" ? 1 : -1;

        /// <summary>A route stage runs guided until its first clear has been claimed.</summary>
        public static bool RunsGuided(string stageId, bool firstClearClaimed) => !firstClearClaimed && (stageId == "1-1" || stageId == "1-2" || stageId == "1-3");

        public static string ResourceLine(int cost) =>
            StringTable.F("tutorial.first.resource", "RESOURCE is what you spend to play cards. This card costs {0}. Tap it to select it.", cost);
        public static string NumbersLine() =>
            StringTable.T("tutorial.first.numbers", "The two numbers on a card: attack (what it deals) and health (what it can take).");
        public static string LaneLine(string cardName) =>
            StringTable.F("tutorial.first.lane", "Tap a glowing lane to place {0}. Front gives +1 attack.", cardName);
        public static string ClashLine(int tick, int cap) =>
            StringTable.F("tutorial.first.clash", "CLASH {0}/{1}: both lines trade blows each clash, and the battle ends at the last one.", tick, cap);
    }
}
