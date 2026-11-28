using System.Linq;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>Pure, UI-free implementation of the production AUTO formation choice.</summary>
    public static class AutoFormation
    {
        private static readonly Lane[] Lanes = { Lane.Front, Lane.Middle, Lane.Back };

        public static void Deploy(BattleController controller, PlayerBattleState side)
        {
            if (controller == null || side == null) return;
            bool deployed;
            do
            {
                deployed = false;
                foreach (Lane lane in Lanes)
                {
                    Card candidate = side.Hand
                        .Where(c => c.ResourceCost <= side.Resource && side.Lanes[lane].HasRoomFor(c))
                        .OrderBy(c => c.SlotWeight)
                        .ThenByDescending(c => c.ResourceCost)
                        .ThenByDescending(c => c.Attack)
                        .ThenBy(c => c.Id)
                        .FirstOrDefault();
                    if (candidate != null && controller.TryPlayCard(side, candidate, lane)) deployed = true;
                }
            } while (deployed);
        }
    }
}
