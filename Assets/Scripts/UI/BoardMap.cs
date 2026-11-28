using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Single presentation mapping from semantic lane/slot identity to board rings.</summary>
    public static class BoardMap
    {
        public static int ColumnFor(bool enemy, Lane lane) => enemy ? (int)lane : 2 - (int)lane;
        public static int SourceIndex(bool enemy, Lane lane, int slot) => Mathf.Clamp(slot, 0, 2) * 3 + ColumnFor(enemy, lane);
        public static BattleOvals.Oval RingFor(bool enemy, Lane lane, int slot) => BattleOvals.Get(enemy, Mathf.Clamp(slot, 0, 2), ColumnFor(enemy, lane));
        public static Rect SlotRect(bool enemy, Lane lane, int slot) => BattlePlateSlots.Current.SlotRect(enemy, Mathf.Clamp(slot, 0, 2), ColumnFor(enemy, lane));
        public static Vector2 FeetPoint(bool enemy, Lane lane, int slot) => BattleOvals.FeetPoint(RingFor(enemy, lane, slot));
    }
}
