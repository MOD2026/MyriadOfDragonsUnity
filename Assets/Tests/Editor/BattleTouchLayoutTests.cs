using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class BattleTouchLayoutTests
    {
        [Test]
        public void CombatModes_FollowFormulaAtEachFloor()
        {
            foreach (float requestedFloor in new[] { 126f, 132f, 144f, 160f })
            {
                float floorDpi = requestedFloor * 160f / 48f;
                float computedFloor = Mathf.Max(126f, TouchTarget.MinForScreen(true, 1080f, floorDpi));
                for (int requestedSpellCount = 3; requestedSpellCount <= 6; requestedSpellCount++)
                {
                    int fullCellCount = requestedSpellCount + 7;
                    float full12End = 48f + fullCellCount * computedFloor + (fullCellCount - 1) * 12f;
                    float full8End = 48f + fullCellCount * computedFloor + (fullCellCount - 1) * 8f;
                    BattleTouchLayout.Layout closedCombatLayout = BattleTouchLayout.Compute(true, 1080f, floorDpi, true, requestedSpellCount, false);
                    BattleTouchLayout.Layout openCombatLayout = BattleTouchLayout.Compute(true, 1080f, floorDpi, true, requestedSpellCount, true);
                    if (full12End <= 1872f)
                    {
                        Assert.AreEqual(BattleTouchLayout.Mode.Full12, closedCombatLayout.Mode, "closed Full12 " + requestedFloor + "/" + requestedSpellCount);
                        Assert.AreEqual(BattleTouchLayout.Mode.NormalOpen, openCombatLayout.Mode, "open window " + requestedFloor + "/" + requestedSpellCount);      // P2327: an open window is the NormalOpen strip (P2285), not the Full12 closed strip
                    }
                    else if (full8End <= 1872f)
                    {
                        Assert.AreEqual(BattleTouchLayout.Mode.Full8, closedCombatLayout.Mode, "closed Full8 " + requestedFloor + "/" + requestedSpellCount);
                        Assert.AreEqual(BattleTouchLayout.Mode.NormalOpen, openCombatLayout.Mode, "open window " + requestedFloor + "/" + requestedSpellCount);
                    }
                    else
                    {
                        int closedCellCount = requestedSpellCount + 4;
                        int openCellCount = requestedSpellCount + 6;
                        bool closedFits = 48f + closedCellCount * computedFloor + (closedCellCount - 1) * 12f <= 1872f;
                        bool openFitsAt12 = 48f + openCellCount * computedFloor + (openCellCount - 1) * 12f <= 1872f;
                        bool openFitsAt8 = 48f + openCellCount * computedFloor + (openCellCount - 1) * 8f <= 1872f;
                        if (closedFits && (openFitsAt12 || openFitsAt8)) Assert.AreEqual(BattleTouchLayout.Mode.ReplaceClosed, closedCombatLayout.Mode, "closed replace " + requestedFloor + "/" + requestedSpellCount);
                        else Assert.IsNull(closedCombatLayout, "closed null " + requestedFloor + "/" + requestedSpellCount);
                        if (openFitsAt12 || openFitsAt8) Assert.AreEqual(BattleTouchLayout.Mode.NormalOpen, openCombatLayout.Mode, "open replace " + requestedFloor + "/" + requestedSpellCount);
                        else Assert.IsNull(openCombatLayout, "open null " + requestedFloor + "/" + requestedSpellCount);
                    }
                    if (closedCombatLayout != null) AssertLayoutRelations(closedCombatLayout, computedFloor, "closed " + requestedFloor + "/" + requestedSpellCount);
                    if (openCombatLayout != null) AssertLayoutRelations(openCombatLayout, computedFloor, "open " + requestedFloor + "/" + requestedSpellCount);
                }
            }
        }

        [Test]
        public void FormationUsesAcceptedViewportAndPeekGeometry()
        {
            float formationDpi = 126f * 160f / 48f;
            BattleTouchLayout.Layout formationLayout = BattleTouchLayout.Compute(true, 1080f, formationDpi, false);
            Assert.AreEqual(BattleTouchLayout.Mode.Full12, formationLayout.Mode, "formation mode");
            AssertRect(formationLayout.Leave, 48f, 851f, 126f, 126f, "Leave");
            AssertRect(formationLayout.Energy, 186f, 851f, 126f, 126f, "Energy");
            AssertRect(formationLayout.HandViewport, 324f, 851f, 678f, 126f, "HandViewport");
            AssertRect(formationLayout.PeekRect, 1014f, 851f, 30f, 126f, "PeekRect");
            AssertRect(formationLayout.Auto, 1152f, 851f, 126f, 126f, "Auto");
            AssertRect(formationLayout.Confirm, 1290f, 851f, 126f, 126f, "Confirm");
            AssertRect(formationLayout.Undo, 1428f, 851f, 126f, 126f, "Undo");
        }

        [Test]
        public void OpenSixSpellsAtFloor144_UsesAcceptedXPositions()
        {
            float floor144Dpi = 144f * 160f / 48f;
            BattleTouchLayout.Layout openSixLayout = BattleTouchLayout.Compute(true, 1080f, floor144Dpi, true, 6, true);
            int[] actualXPositions = Xs(openSixLayout.ActiveRects());
            int[] expectedXPositions = { 48, 200, 352, 504, 656, 808, 960, 1112, 1264, 1416, 1568, 1720 };
            Assert.AreEqual(BattleTouchLayout.Mode.NormalOpen, openSixLayout.Mode, "open six mode");
            CollectionAssert.AreEqual(expectedXPositions, actualXPositions, "open six x positions");
        }

        [Test]
        public void FullCombatAtFloor126_UsesAcceptedXPositionsForFourFiveAndSixSpells()
        {
            float floor126Dpi = 126f * 160f / 48f;
            BattleTouchLayout.Layout fourSpellLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 4, false);
            BattleTouchLayout.Layout fiveSpellLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 5, false);
            BattleTouchLayout.Layout sixSpellLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 6, false);
            int[] fourSpellXPositions = Xs(fourSpellLayout.ActiveRects());
            int[] fiveSpellXPositions = Xs(fiveSpellLayout.ActiveRects());
            int[] sixSpellXPositions = Xs(sixSpellLayout.ActiveRects());
            int[] expectedFourSpellXPositions = { 48, 186, 324, 462, 600, 738, 876, 1014, 1152, 1290, 1428 };
            int[] expectedFiveSpellXPositions = { 48, 186, 324, 462, 600, 738, 876, 1014, 1152, 1290, 1428, 1566 };
            int[] expectedSixSpellXPositions = { 48, 186, 324, 462, 600, 738, 876, 1014, 1152, 1290, 1428, 1566, 1704 };
            CollectionAssert.AreEqual(expectedFourSpellXPositions, fourSpellXPositions, "four-spell floor-126 x positions");
            CollectionAssert.AreEqual(expectedFiveSpellXPositions, fiveSpellXPositions, "five-spell floor-126 x positions");
            CollectionAssert.AreEqual(expectedSixSpellXPositions, sixSpellXPositions, "six-spell floor-126 x positions");
        }

        [Test]
        public void SpellCount_IsClampedAndWindowsIsNull()
        {
            float clampDpi = 126f * 160f / 48f;
            BattleTouchLayout.Layout belowMinimumLayout = BattleTouchLayout.Compute(true, 1080f, clampDpi, true, 0, false);      // P2385: the minimum is one spell (a new player has one slot)
            BattleTouchLayout.Layout aboveMaximumLayout = BattleTouchLayout.Compute(true, 1080f, clampDpi, true, 99, false);
            Assert.AreEqual(1, belowMinimumLayout.SpellCount, "below-minimum spell count");
            Assert.AreEqual(6, aboveMaximumLayout.SpellCount, "above-maximum spell count");
            Assert.IsNull(BattleTouchLayout.Compute(false, 1080f, 96f, false), "formation Windows layout");
            Assert.IsNull(BattleTouchLayout.Compute(false, 1080f, 96f, true, 6, true), "combat Windows layout");
        }

        [Test]
        public void OpenVariantFailureForcesStableCombatFallbackFromStart()
        {
            float floor160Dpi = 160f * 160f / 48f;
            float floor144Dpi = 144f * 160f / 48f;
            float floor160FiveSpellDpi = floor160Dpi;
            BattleTouchLayout.Layout floor160SixClosedLayout = BattleTouchLayout.Compute(true, 1080f, floor160Dpi, true, 6, false);
            BattleTouchLayout.Layout floor160SixOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor160Dpi, true, 6, true);
            BattleTouchLayout.Layout floor160FiveClosedLayout = BattleTouchLayout.Compute(true, 1080f, floor160FiveSpellDpi, true, 5, false);
            BattleTouchLayout.Layout floor160FiveOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor160FiveSpellDpi, true, 5, true);
            BattleTouchLayout.Layout floor144SixClosedLayout = BattleTouchLayout.Compute(true, 1080f, floor144Dpi, true, 6, false);
            BattleTouchLayout.Layout floor144SixOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor144Dpi, true, 6, true);
            Assert.IsNull(floor160SixClosedLayout, "floor-160 six-spell closed layout must remain on the old layout");
            Assert.IsNull(floor160SixOpenLayout, "floor-160 six-spell open layout must remain on the old layout");
            Assert.IsNull(floor160FiveClosedLayout, "floor-160 five-spell closed layout must remain on the old layout");
            Assert.IsNull(floor160FiveOpenLayout, "floor-160 five-spell open layout must remain on the old layout");
            Assert.IsNotNull(floor144SixClosedLayout, "floor-144 six-spell closed layout");
            Assert.IsNotNull(floor144SixOpenLayout, "floor-144 six-spell open layout");
        }

        [Test]
        public void TutorialAndNormalOpenProgressionHaveDistinctOrderedCells()
        {
            float floor126Dpi = 126f * 160f / 48f;
            BattleTouchLayout.Layout tutorialClosedLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 4, false, true);
            BattleTouchLayout.Layout tutorialOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 4, true, true);
            BattleTouchLayout.Layout normalOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor126Dpi, true, 4, true, false);
            int[] tutorialClosedXPositions = Xs(tutorialClosedLayout.ActiveRects());
            int[] tutorialOpenXPositions = Xs(tutorialOpenLayout.ActiveRects());
            int[] normalOpenXPositions = Xs(normalOpenLayout.ActiveRects());
            int[] expectedTutorialClosedXPositions = { 48, 186, 324, 462, 600, 738, 876 };
            int[] expectedOpenXPositions = { 48, 186, 324, 462, 600, 738, 876, 1014, 1152, 1290 };
            CollectionAssert.AreEqual(expectedTutorialClosedXPositions, tutorialClosedXPositions, "tutorial closed order");
            CollectionAssert.AreEqual(expectedOpenXPositions, tutorialOpenXPositions, "tutorial open order");
            CollectionAssert.AreEqual(expectedOpenXPositions, normalOpenXPositions, "normal open order");
            Assert.AreEqual(BattleTouchLayout.Mode.TutorialClosed, tutorialClosedLayout.Mode, "tutorial closed mode");
            Assert.AreEqual(BattleTouchLayout.Mode.TutorialOpen, tutorialOpenLayout.Mode, "tutorial open mode");
            Assert.AreEqual(BattleTouchLayout.Mode.NormalOpen, normalOpenLayout.Mode, "normal open mode");
            Assert.AreEqual(tutorialClosedLayout.ActiveRects()[6], tutorialClosedLayout.ContinueCell, "tutorial Continue cell");
            Assert.AreEqual(tutorialOpenLayout.ActiveRects()[9], tutorialOpenLayout.DoneCell, "tutorial Done cell");
            Assert.AreEqual(normalOpenLayout.ActiveRects()[9], normalOpenLayout.DoneCell, "normal Done cell");
        }

        [Test]
        public void ProgressionOpenBoundaryUsesFormulaAndKeepsFormationUnchanged()
        {
            float floor144Dpi = 144f * 160f / 48f;
            float floor160Dpi = 160f * 160f / 48f;
            BattleTouchLayout.Layout floor144SixNormalOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor144Dpi, true, 6, true, false);
            BattleTouchLayout.Layout floor160FourNormalOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor160Dpi, true, 4, true, false);
            BattleTouchLayout.Layout floor160FiveNormalOpenLayout = BattleTouchLayout.Compute(true, 1080f, floor160Dpi, true, 5, true, false);
            BattleTouchLayout.Layout floor126FormationLayout = BattleTouchLayout.Compute(true, 1080f, 126f * 160f / 48f, false, 4, false, true);
            Assert.IsNotNull(floor144SixNormalOpenLayout, "floor-144 six-spell normal open");
            Assert.IsNotNull(floor160FourNormalOpenLayout, "floor-160 four-spell normal open");
            Assert.IsNull(floor160FiveNormalOpenLayout, "floor-160 five-spell normal open");
            Assert.AreEqual(BattleTouchLayout.Mode.Full12, floor126FormationLayout.Mode, "tutorial formation keeps geometry");
        }

        private static void AssertLayoutRelations(BattleTouchLayout.Layout layout, float minimumSize, string context)
        {
            Rect[] activeRects = layout.ActiveRects();
            for (int activeIndex = 0; activeIndex < activeRects.Length; activeIndex++)
            {
                Rect activeRect = activeRects[activeIndex];
                Assert.GreaterOrEqual(activeRect.width, minimumSize, context + " width " + activeIndex);
                Assert.GreaterOrEqual(activeRect.height, minimumSize, context + " height " + activeIndex);
                Assert.GreaterOrEqual(activeRect.xMin, 48f, context + " left " + activeIndex);
                Assert.LessOrEqual(activeRect.xMax, 1872f, context + " right " + activeIndex);
                Assert.LessOrEqual(activeRect.yMax, 1058f, context + " bottom " + activeIndex);
                if (activeIndex + 1 < activeRects.Length) Assert.GreaterOrEqual(activeRects[activeIndex + 1].xMin - activeRect.xMax, layout.GapUsed - 0.01f, context + " gap " + activeIndex);
                for (int otherIndex = activeIndex + 1; otherIndex < activeRects.Length; otherIndex++) Assert.IsFalse(activeRect.Overlaps(activeRects[otherIndex]), context + " overlap " + activeIndex + "/" + otherIndex);
            }
        }

        private static void AssertRect(Rect actualRect, float expectedX, float expectedY, float expectedWidth, float expectedHeight, string fieldName)
        {
            const float tolerance = 0.01f;
            Assert.AreEqual(expectedX, actualRect.x, tolerance, fieldName + " x");
            Assert.AreEqual(expectedY, actualRect.y, tolerance, fieldName + " y");
            Assert.AreEqual(expectedWidth, actualRect.width, tolerance, fieldName + " width");
            Assert.AreEqual(expectedHeight, actualRect.height, tolerance, fieldName + " height");
        }

        private static int[] Xs(Rect[] rects)
        {
            int[] xPositions = new int[rects.Length];
            for (int rectIndex = 0; rectIndex < rects.Length; rectIndex++) xPositions[rectIndex] = Mathf.RoundToInt(rects[rectIndex].x);
            return xPositions;
        }
    }
}
