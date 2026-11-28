using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The CARDS tab layout (UX60 CARDS on the Cards3DV1 kit) asserted as relationships on the layout constants: the three columns are disjoint and inside the safe area, nothing inside a column overlaps
    /// anything else (the defects of the old layout: the big card, the evolution panel and the COPIES / GOLD / CREDIT rows stacked on each other), the chips lie in the grid panel header, and every measured field
    /// of a plate lies inside its plate with no two fields sharing a rect.
    /// </summary>
    public class Cards3DCollectionLayoutTests
    {
        private static Rect R(Vector4 v) => new Rect(v.x, v.y, v.z, v.w);
        /// <summary>Inclusive containment (Rect.Contains excludes the max edge).</summary>
        private static bool Inside(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 0.001f && inner.yMin >= outer.yMin - 0.001f && inner.xMax <= outer.xMax + 0.001f && inner.yMax <= outer.yMax + 0.001f;
        private static Rect At(Vector4 column, Vector4 local) => new Rect(column.x + local.x, column.y + local.y, local.z, local.w);
        private static readonly Rect Safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);

        [Test]
        public void DetailFrame_GridPanel_AndEvolutionPanel_DoNotOverlap_AndStayInTheSafeArea()
        {
            Rect[] boxes = { R(CollectionPresenter.C3dDetailFrameBox), R(CollectionPresenter.C3dGridPanelBox), R(CollectionPresenter.C3dEvolutionBox) };
            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.GreaterOrEqual(boxes[i].xMin, Safe.xMin); Assert.GreaterOrEqual(boxes[i].yMin, 0f);
                Assert.LessOrEqual(boxes[i].xMax, Safe.xMax); Assert.LessOrEqual(boxes[i].yMax, Safe.yMax);
                for (int j = i + 1; j < boxes.Length; j++) Assert.IsFalse(boxes[i].Overlaps(boxes[j]), "columns " + i + " and " + j + " overlap");
            }
            Assert.Less(R(CollectionPresenter.C3dDetailFrameBox).xMin, R(CollectionPresenter.C3dEvolutionBox).xMin, "UX60: the big card is on the left, the detail in the middle");
            Assert.Less(R(CollectionPresenter.C3dEvolutionBox).xMin, R(CollectionPresenter.C3dGridPanelBox).xMin, "and the grid on the right");
        }

        [Test]
        public void Chips_LieInsideTheGridPanelHeader_AndDoNotOverlapEachOther()
        {
            Rect grid = R(CollectionPresenter.C3dGridPanelBox);
            Rect[] chips = { R(CollectionPresenter.C3dChipFilterBox), R(CollectionPresenter.C3dChipSearchBox), R(CollectionPresenter.C3dChipSortBox) };
            for (int i = 0; i < chips.Length; i++)
            {
                Assert.GreaterOrEqual(chips[i].xMin, grid.xMin); Assert.LessOrEqual(chips[i].xMax, grid.xMax);
                Assert.GreaterOrEqual(chips[i].yMin, grid.yMin); Assert.Less(chips[i].yMax, grid.yMin + 90f, "chips stay in the header band above the state chips");
                for (int j = i + 1; j < chips.Length; j++) Assert.IsFalse(chips[i].Overlaps(chips[j]));
            }
        }

        [Test]
        public void StateChips_SitUnderTheChips_InsideThePanel_AndTheGridStartsUnderThem()
        {
            Rect grid = R(CollectionPresenter.C3dGridPanelBox);
            Vector4 row = CollectionPresenter.C3dStateChipRowLocal;
            float x = row.x, last = 0f;
            for (int i = 0; i < CollectionPresenter.C3dStateChipWidths.Length; i++) { x += CollectionPresenter.C3dStateChipWidths[i] + CollectionPresenter.C3dStateChipGap; last = x - CollectionPresenter.C3dStateChipGap; }
            Assert.AreEqual(4, CollectionPresenter.C3dStateChipWidths.Length, "All / In deck / Can evolve / New");
            Assert.LessOrEqual(last, grid.width, "the four state chips fit the panel width");
            float chipsBottom = CollectionPresenter.C3dChipSortBox.y + CollectionPresenter.C3dChipSortBox.w - grid.yMin;
            Assert.GreaterOrEqual(row.y, chipsBottom, "the state chips start under the filter / search / sort chips");
            Assert.GreaterOrEqual(CollectionPresenter.GridViewTop, row.y + row.w, "the grid starts under the state chips");
            Assert.LessOrEqual(CollectionPresenter.GridViewTop + CollectionPresenter.GridViewH + 4f + 30f, grid.height, "the owned count fits under the grid, inside the panel");
        }

        [Test]
        public void TheGrid_HasFourColumns_AndThreeRowsFitItsViewport()
        {
            int cols = CollectionPresenter.ColumnsFor(24, out float w, out float cardH, out float labelsH);
            Assert.AreEqual(4, cols, "UX60 shows four columns");
            Assert.LessOrEqual(cols * w + (cols - 1) * 8f + 8f, CollectionPresenter.GridViewW, "four columns, their gaps and the padding fit the viewport");
            Assert.LessOrEqual(3f * (cardH + labelsH) + 2f * 8f + 8f, CollectionPresenter.GridViewH, "three rows fit the viewport");
            Assert.AreEqual(5f / 7f, w / cardH, 0.01f, "the card part is the shared 5:7 portrait");
        }

        [Test]
        public void TabCards_SitsAboveTheContentBand_AndClearOfTheOtherTabs()
        {
            Rect tab = R(CollectionPresenter.C3dTabCardsBox);
            Assert.LessOrEqual(tab.yMax, 140f);
            Assert.LessOrEqual(tab.xMax, DeckShellKit.FormationSlot.x);
        }

        [Test]
        public void LeftColumn_TheBigCard_Stars_StatRows_AndPermitPill_DoNotOverlap()
        {
            Vector4 col = CollectionPresenter.C3dDetailFrameBox;
            Rect column = new Rect(0f, 0f, col.z, col.w);
            Rect frame = new Rect(CollectionPresenter.C3dFrameLocal.x, CollectionPresenter.C3dFrameLocal.y, CollectionPresenter.C3dFrameLocal.z, CollectionPresenter.C3dFrameLocal.w);
            Rect[] stack =
            {
                frame, new Rect(CollectionPresenter.C3dStarsLocal.x, CollectionPresenter.C3dStarsLocal.y, CollectionPresenter.C3dStarsLocal.z, CollectionPresenter.C3dStarsLocal.w),
                new Rect(CollectionPresenter.C3dAtkRowLocal.x, CollectionPresenter.C3dAtkRowLocal.y, CollectionPresenter.C3dAtkRowLocal.z, CollectionPresenter.C3dAtkRowLocal.w),
                new Rect(CollectionPresenter.C3dHpRowLocal.x, CollectionPresenter.C3dHpRowLocal.y, CollectionPresenter.C3dHpRowLocal.z, CollectionPresenter.C3dHpRowLocal.w),
                new Rect(CollectionPresenter.C3dPermitLocal.x, CollectionPresenter.C3dPermitLocal.y, CollectionPresenter.C3dPermitLocal.z, CollectionPresenter.C3dPermitLocal.w),
            };
            for (int i = 0; i < stack.Length; i++)
            {
                Assert.IsTrue(Inside(column, stack[i]), "left-column item " + i + " is inside its column");
                for (int j = i + 1; j < stack.Length; j++) Assert.IsFalse(stack[i].Overlaps(stack[j]), "left-column items " + i + " and " + j + " overlap");
            }
            // the level ring and the class medallion sit on the frame's corners (meant to overlap the frame, never the stack below it, nor each other)
            Rect ring = new Rect(CollectionPresenter.C3dLevelRingLocal.x, CollectionPresenter.C3dLevelRingLocal.y, CollectionPresenter.C3dLevelRingLocal.z, CollectionPresenter.C3dLevelRingLocal.w);
            Rect medal = new Rect(CollectionPresenter.C3dClassMedallionLocal.x, CollectionPresenter.C3dClassMedallionLocal.y, CollectionPresenter.C3dClassMedallionLocal.z, CollectionPresenter.C3dClassMedallionLocal.w);
            Assert.IsFalse(ring.Overlaps(medal));
            for (int i = 1; i < stack.Length; i++) { Assert.IsFalse(ring.Overlaps(stack[i])); Assert.IsFalse(medal.Overlaps(stack[i])); }
            Assert.IsTrue(Inside(column, ring) && Inside(column, medal));
        }

        [Test]
        public void MiddleColumn_NameBanner_ArtBanner_SkillRows_AndTheEvolveBlock_DoNotOverlap()
        {
            Vector4 col = CollectionPresenter.C3dEvolutionBox;
            Rect column = new Rect(0f, 0f, col.z, col.w);
            var items = new List<(string name, Rect rect)>
            {
                ("name banner", L(CollectionPresenter.C3dNameBandLocal)), ("art banner", L(CollectionPresenter.C3dArtBannerLocal)),
                ("skill row 1", L(CollectionPresenter.C3dSkillRow1Local)), ("skill row 2", L(CollectionPresenter.C3dSkillRow2Local)),
                ("evolution header", L(CollectionPresenter.C3dEvoHeaderLocal)), ("step track", L(CollectionPresenter.C3dEvoTrackLocal)), ("step label", L(CollectionPresenter.C3dEvoStepLabelLocal)),
                ("delta now", L(CollectionPresenter.C3dDeltaCurLocal)), ("delta arrow", L(CollectionPresenter.C3dDeltaArrowLocal)), ("delta next", L(CollectionPresenter.C3dDeltaNextLocal)),
                ("evolve button", L(CollectionPresenter.C3dEvolveButtonLocal)), ("burn button", L(CollectionPresenter.C3dBurnButtonLocal)), ("status line", L(CollectionPresenter.C3dStatusLocal)),
            };
            for (int i = 0; i < CollectionPresenter.C3dReqRows; i++)
                items.Add(("requirement row " + i, new Rect(CollectionPresenter.C3dReqX, CollectionPresenter.C3dReqY + i * CollectionPresenter.C3dReqPitch, CollectionPresenter.C3dReqW, CollectionPresenter.C3dReqH)));
            for (int i = 0; i < items.Count; i++)
            {
                Assert.IsTrue(Inside(column, items[i].rect), items[i].name + " is inside the middle column");
                for (int j = i + 1; j < items.Count; j++) Assert.IsFalse(items[i].rect.Overlaps(items[j].rect), items[i].name + " overlaps " + items[j].name);
            }
        }

        [Test]
        public void MiddleColumn_StacksInTheOrderOfTheMock_NameArtSkillsEvolve()
        {
            // (a Vector4 box is left, top, width, height: the bottom edge is y + w)
            Assert.LessOrEqual(CollectionPresenter.C3dArtBannerLocal.x + CollectionPresenter.C3dArtBannerLocal.z, CollectionPresenter.C3dNameBandLocal.x, "the 3:2 art well is left of the name banner");
            Assert.AreEqual(1.5f, CollectionPresenter.C3dArtBannerLocal.z / CollectionPresenter.C3dArtBannerLocal.w, 0.01f, "the art well is a 3:2 crop");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dArtBannerLocal), CollectionPresenter.C3dSkillRow1Local.y, "the first skill row is under the art well");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dNameBandLocal), CollectionPresenter.C3dSkillRow1Local.y, "and under the name banner");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dSkillRow1Local), CollectionPresenter.C3dSkillRow2Local.y, "the second skill row is under the first");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dSkillRow2Local), CollectionPresenter.C3dEvoHeaderLocal.y, "the Evolve block starts under the skill rows");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dEvoHeaderLocal), CollectionPresenter.C3dDeltaCurLocal.y, "the ATK / HP before and after come after the header");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dDeltaCurLocal), CollectionPresenter.C3dReqY, "and the requirement rows after the deltas");
            float lastRowBottom = CollectionPresenter.C3dReqY + (CollectionPresenter.C3dReqRows - 1) * CollectionPresenter.C3dReqPitch + CollectionPresenter.C3dReqH;
            Assert.LessOrEqual(lastRowBottom, CollectionPresenter.C3dEvolveButtonLocal.y, "the EVOLVE button comes after the rows");
            Assert.LessOrEqual(Bottom(CollectionPresenter.C3dEvolveButtonLocal), CollectionPresenter.C3dStatusLocal.y, "and the status line after the button");
            Assert.GreaterOrEqual(CollectionPresenter.C3dReqPitch, CollectionPresenter.C3dReqH, "requirement rows are spaced, never stacked on each other");
        }

        [Test]
        public void BurnMenu_OpensAboveTheBurnButton_InsideTheCanvas_AndClearOfTheGrid()
        {
            Rect menu = R(CollectionPresenter.C3dBurnMenuBox);
            Rect burn = At(CollectionPresenter.C3dEvolutionBox, CollectionPresenter.C3dBurnButtonLocal);
            Assert.LessOrEqual(menu.yMax, burn.yMin, "the menu stands above the BURN button");
            Assert.GreaterOrEqual(menu.xMin, 0f); Assert.LessOrEqual(menu.xMax, 1920f); Assert.GreaterOrEqual(menu.yMin, 0f);
            Assert.IsFalse(menu.Overlaps(R(CollectionPresenter.C3dGridPanelBox)), "and clear of the card grid");
        }

        [Test]
        public void MeasuredFields_LieInsideTheirPlates_AndNoTwoShareARect()
        {
            var groups = new Dictionary<string, string[]>
            {
                { "Name_Band", new[] { "text_window" } },
                { "Skill_Row", new[] { "icon_window", "label" } },
                { "Panel_Requirements", new[] { "icon_window", "need_pill", "have_pill" } },
                { "Row_Delta_Current", new[] { "label" } }, { "Row_Delta_Next", new[] { "label" } },
                { "Track_Progress_4Nodes", new[] { "node_1", "node_2", "node_3", "node_4" } },
                { "Header_Title_Evolution", new[] { "label" } },
                { "Frame_Rarity4_Sapphire", new[] { "art_window" } },
                { "Chip_Filter", new[] { "text" } }, { "Chip_Search", new[] { "text" } }, { "Chip_Sort", new[] { "text" } },
                { "Chip_Hex_Active", new[] { "label" } },
            };
            foreach (var kv in groups)
            {
                var rects = new List<Rect>();
                foreach (string field in kv.Value)
                {
                    PlateField f = PlateTextField.Load(kv.Key, field, DeckShellKit.Cards3DFields);
                    var r = Rect.MinMaxRect(f.x0, f.y0, f.x1, f.y1);
                    Assert.Greater(r.width, 0f, kv.Key + "/" + field + " is measured"); Assert.Greater(r.height, 0f, kv.Key + "/" + field + " is measured");
                    Assert.GreaterOrEqual(r.xMin, 0f, kv.Key + "/" + field); Assert.GreaterOrEqual(r.yMin, 0f, kv.Key + "/" + field);
                    Assert.LessOrEqual(r.xMax, 1f, kv.Key + "/" + field); Assert.LessOrEqual(r.yMax, 1f, kv.Key + "/" + field);
                    rects.Add(r);
                }
                for (int i = 0; i < rects.Count; i++)
                    for (int j = i + 1; j < rects.Count; j++)
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), kv.Key + ": two fields share a rect");
            }
        }

        private static Rect L(Vector4 v) => new Rect(v.x, v.y, v.z, v.w);
        private static float Bottom(Vector4 v) => v.y + v.w;
    }
}
