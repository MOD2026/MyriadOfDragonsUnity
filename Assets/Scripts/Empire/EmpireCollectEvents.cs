using System;

namespace MyriadOfDragons.Empire
{
    public static class EmpireCollectEvents
    {
        public static event Action<EmpireBuildingKind, string, int> CollectedEvent;

        public static void Collected(EmpireBuildingKind building, string kind, int amount)
        {
            if (amount > 0) CollectedEvent?.Invoke(building, kind, amount);
        }
    }
}
