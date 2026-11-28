using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2317c step 3: the phone strip with 3 and 4 spell cells. A new player has 3 slots (4 from Avatar level 10), so BattleTouchLayout.Compute must take 3 (it clamped to 4..6 before). Every
    /// combat mode must keep its cells inside the safe width, at least the touch floor wide, and overlap-free, at floors 126, 132, 144 and 160; the first spell cell starts at x 324 at floor 126.
    /// Formation has no spell cells and is unchanged (it does not fit at floor 160, with any spell count - that is not this change).
    /// </summary>
    public class BattleThreeSpellLayoutTests
    {
        private const float SafeLeft = 48f, SafeRight = 1872f;

        private static float DpiForFloor(float floorPx) => floorPx * 160f / 48f;

        [Test]
        public void Compute_TakesOneToFourSpells_AndClampsBelowOneAndAboveSix()
        {
            Assert.AreEqual(3, BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, 3, false).SpellCount);
            Assert.AreEqual(1, BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, 1, false).SpellCount, "P2385: one spell is a real layout (a new player)");
            Assert.AreEqual(1, BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, 0, false).SpellCount, "below the minimum");
            foreach (int spells in new[] { 1, 2, 3, 4 })
                foreach (float floorPx in new[] { 126f, 160f })
                    foreach (bool combat in new[] { false, true })
                        foreach (bool reinforceOpen in new[] { false, true })
                        {
                            BattleTouchLayout.Layout oneToFour = BattleTouchLayout.Compute(true, 1080f, DpiForFloor(floorPx), combat, spells, reinforceOpen);
                            Assert.IsNotNull(oneToFour, spells + " spells fit at floor " + floorPx + " combat " + combat + " reinforce " + reinforceOpen);
                            Assert.AreEqual(spells, oneToFour.SpellCount);
                        }
            Assert.AreEqual(4, BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, 4, false).SpellCount);
            Assert.AreEqual(6, BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, 99, false).SpellCount, "above the maximum");
        }

        [Test]
        public void ThreeAndFourSpellStrips_FitEveryCombatMode_AtEveryFloor_WithNoOverlapInsideTheSafeWidth()
        {
            var report = new List<string>();
            foreach (int spellCount in new[] { 3, 4 })
            foreach (float floorPx in new[] { 126f, 132f, 144f, 160f })
            {
                float dpi = DpiForFloor(floorPx);
                var layouts = new List<KeyValuePair<string, BattleTouchLayout.Layout>>
                {
                    new KeyValuePair<string, BattleTouchLayout.Layout>("closed", BattleTouchLayout.Compute(true, 1080f, dpi, true, spellCount, false, false)),
                    new KeyValuePair<string, BattleTouchLayout.Layout>("normalOpen", BattleTouchLayout.Compute(true, 1080f, dpi, true, spellCount, true, false)),
                    new KeyValuePair<string, BattleTouchLayout.Layout>("tutorialClosed", BattleTouchLayout.Compute(true, 1080f, dpi, true, spellCount, false, true)),
                    new KeyValuePair<string, BattleTouchLayout.Layout>("tutorialOpen", BattleTouchLayout.Compute(true, 1080f, dpi, true, spellCount, true, true)),
                };
                foreach (KeyValuePair<string, BattleTouchLayout.Layout> entry in layouts)
                {
                    string tag = entry.Key + " spells " + spellCount + " floor " + floorPx;
                    BattleTouchLayout.Layout layout = entry.Value;
                    Assert.IsNotNull(layout, tag + ": the mode must fit");
                    Assert.AreEqual(spellCount, layout.SpellCount, tag);
                    Rect[] cells = layout.ActiveRects();
                    for (int cellIndex = 0; cellIndex < cells.Length; cellIndex++)
                    {
                        Assert.GreaterOrEqual(cells[cellIndex].xMin, SafeLeft - 0.01f, tag + " cell " + cellIndex + " left");
                        Assert.LessOrEqual(cells[cellIndex].xMax, SafeRight + 0.01f, tag + " cell " + cellIndex + " right");
                        Assert.GreaterOrEqual(Mathf.Min(cells[cellIndex].width, cells[cellIndex].height), floorPx - 0.01f, tag + " cell " + cellIndex + " size");
                        for (int otherIndex = cellIndex + 1; otherIndex < cells.Length; otherIndex++)
                            Assert.IsFalse(cells[cellIndex].Overlaps(cells[otherIndex]), tag + " cells " + cellIndex + " and " + otherIndex + " overlap");
                    }
                    for (int spellIndex = 0; spellIndex < spellCount; spellIndex++) Assert.Greater(layout.Spells[spellIndex].width, 0f, tag + " spell " + spellIndex);
                    report.Add(tag + ": mode " + layout.Mode + ", gap " + layout.GapUsed + ", first spell x " + layout.Spells[0].x + ", last cell right " + cells.Max(c => c.xMax));
                }
            }
            Debug.Log("[THREE-SPELL-STRIP]\n" + string.Join("\n", report));
        }

        [Test]
        public void TheFirstSpellCell_StartsAtX324_AtFloor126_WithThreeOrFourSpells()
        {
            foreach (int spellCount in new[] { 3, 4 })
            {
                BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, DpiForFloor(126f), true, spellCount, false);
                Assert.AreEqual(324f, layout.Spells[0].x, 0.01f, "spells " + spellCount);
                Assert.AreEqual(851f, layout.Spells[0].y, 0.01f);
            }
        }

        [Test]
        public void TheFormationRow_HasNoSpellCells_SoItIsTheSameForThreeAndFourSpells_IncludingTheFloor160NullThatAlreadyExisted()
        {
            foreach (float floorPx in new[] { 126f, 132f, 144f, 160f })
            {
                BattleTouchLayout.Layout three = BattleTouchLayout.Compute(true, 1080f, DpiForFloor(floorPx), false, 3);
                BattleTouchLayout.Layout four = BattleTouchLayout.Compute(true, 1080f, DpiForFloor(floorPx), false, 4);
                Assert.AreEqual(four == null, three == null, "floor " + floorPx);
                if (three != null) Assert.AreEqual(four.Mode, three.Mode, "floor " + floorPx);
            }
        }
    }
}
