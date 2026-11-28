using NUnit.Framework;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using UnityEngine;

public sealed class BattleFigurePlacementTests
{
    [Test]
    public void EveryMappedSlotPlacesFeetOnItsRingCentre()
    {
        BattlePlateSlots.UseForTests("reference");
        try
        {
            foreach (bool enemy in new[] { false, true })
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    for (int slot = 0; slot < 3; slot++)
                    {
                        Vector2 feet = BoardMap.FeetPoint(enemy, lane, slot);
                        Vector2 ring = BoardMap.RingFor(enemy, lane, slot).Centre;
                        Assert.AreEqual(ring.x, feet.x, 0.001f);
                        Assert.AreEqual(ring.y, feet.y, 0.001f);
                    }
        }
        finally { BattlePlateSlots.ResetForTests(); }
    }
}
