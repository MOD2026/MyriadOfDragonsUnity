using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The DECK tab layout (UX60 DECK on the Cards3DV1 kit) asserted as relationships on the layout constants: the two panels, the cost-spread crest and plate, the totals plate and the action rail are disjoint and inside the safe
    /// area; inside the ACTIVE DECK panel the header ribbon, the DECK tabs and the DECK INFO medallion share one row without touching, the slots are 2:3 cards that fit their region, and the count and status lines sit under them;
    /// every measured field of the plates in use lies inside its plate with no two fields sharing a rect.
    /// </summary>
    public class Cards3DDeckLayoutTests
    {
        private static Rect R(Vector4 v) => new Rect(v.x, v.y, v.z, v.w);
        /// <summary>Inclusive containment (Rect.Contains excludes the max edge, so a box that ends exactly on its parent's edge would fail it).</summary>
        private static bool Inside(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 0.001f && inner.yMin >= outer.yMin - 0.001f && inner.xMax <= outer.xMax + 0.001f && inner.yMax <= outer.yMax + 0.001f;
        private static readonly Rect Safe = Rect.MinMaxRect(48f, 140f, 1872f, 1048f);

        [Test]
        public void Panels_Plates_AndTheRail_DoNotOverlap_AndStayInTheSafeArea()
        {
            var boxes = new List<(string name, Rect rect)>
            {
                ("owned cards panel", R(DeckBuilderPresenter.DeckOwnedPanelBox)), ("active deck panel", R(DeckBuilderPresenter.DeckPanelBox)),
                ("deck compare panel", R(DeckBuilderPresenter.DeckCompareBox)), ("action rail", R(DeckBuilderPresenter.DeckActionRailBox)),
            };
            for (int i = 0; i < boxes.Count; i++)
            {
                Assert.GreaterOrEqual(boxes[i].rect.xMin, Safe.xMin, boxes[i].name); Assert.GreaterOrEqual(boxes[i].rect.yMin, Safe.yMin, boxes[i].name);
                Assert.LessOrEqual(boxes[i].rect.xMax, Safe.xMax, boxes[i].name); Assert.LessOrEqual(boxes[i].rect.yMax, Safe.yMax, boxes[i].name);
                for (int j = i + 1; j < boxes.Count; j++) Assert.IsFalse(boxes[i].rect.Overlaps(boxes[j].rect), boxes[i].name + " overlaps " + boxes[j].name);
            }
        }

        [Test]
        public void TheComparePanel_StandsDirectlyUnderTheActiveDeck_AndHoldsTwoEqualColumnsInsideItself()
        {
            Rect cmp = R(DeckBuilderPresenter.DeckCompareBox), deck = R(DeckBuilderPresenter.DeckPanelBox), rail = R(DeckBuilderPresenter.DeckActionRailBox);
            Assert.GreaterOrEqual(cmp.yMin, deck.yMax, "the compare panel is under the ACTIVE DECK panel (inline, not a popup)");
            Assert.LessOrEqual(cmp.yMax, rail.yMin, "and above the action rail");
            Assert.AreEqual(deck.xMin, cmp.xMin, 0.5f, "same column"); Assert.AreEqual(deck.width, cmp.width, 0.5f);
            Rect c0 = new Rect(DeckBuilderPresenter.CompareColX(0), 0f, DeckBuilderPresenter.CompareColW, 1f), c1 = new Rect(DeckBuilderPresenter.CompareColX(1), 0f, DeckBuilderPresenter.CompareColW, 1f);
            Assert.IsFalse(c0.Overlaps(c1), "DECK 1 and DECK 2 columns do not touch");
            Assert.GreaterOrEqual(c0.xMin, 0f); Assert.LessOrEqual(c1.xMax, cmp.width, "both columns fit the panel");
            Assert.AreEqual(c0.width, c1.width, 0.01f, "equal columns so the rows read straight across");
        }

        [Test]
        public void TheOwnedPanel_HoldsTheHeader_FiveChips_AndFiveByThreeTwoToThreeCards()
        {
            Rect panel = new Rect(0f, 0f, DeckBuilderPresenter.DeckOwnedPanelBox.z, DeckBuilderPresenter.DeckOwnedPanelBox.w);
            Rect header = R(DeckBuilderPresenter.OwnedHeaderLocal), grid = R(DeckBuilderPresenter.OwnedGridLocal);
            float chipsRight = DeckBuilderPresenter.OwnedChipsX + 5f * DeckBuilderPresenter.OwnedChipW + 4f * DeckBuilderPresenter.OwnedChipGap;
            Assert.GreaterOrEqual(DeckBuilderPresenter.OwnedChipsX, header.xMax, "the chips start right of the header ribbon");
            Assert.LessOrEqual(chipsRight, panel.xMax - 8f, "the five chips (Andras, Ktini, Pnevmas, IN DECK, sort) fit the panel width");
            Assert.GreaterOrEqual(grid.yMin, DeckBuilderPresenter.OwnedChipsY + DeckBuilderPresenter.OwnedChipH, "the grid starts under the chips");
            Assert.GreaterOrEqual(grid.yMin, header.yMax, "and under the header");
            Assert.IsTrue(Inside(panel, grid), "the grid is inside the panel");
            Assert.AreEqual(2f / 3f, DeckBuilderPresenter.OwnedCellW / DeckBuilderPresenter.OwnedCellH, 0.002f, "an owned card is 2:3");
            float needW = 2f * DeckBuilderPresenter.OwnedPadX + 5f * DeckBuilderPresenter.OwnedCellW + 4f * DeckBuilderPresenter.OwnedGap;
            float needH = DeckBuilderPresenter.OwnedPadY + 3f * (DeckBuilderPresenter.OwnedCellH + DeckBuilderPresenter.OwnedLabelH) + 2f * DeckBuilderPresenter.OwnedGap;      // CR-1164: each row is the card plus its name label
            Assert.LessOrEqual(needW, grid.width + 0.5f, "five columns fit the grid box");
            Assert.LessOrEqual(needH, grid.height + 0.5f, "three rows fit the grid box");
        }

        [Test]
        public void TheActiveDeckPanel_HeaderTabsAndInfo_ShareARowWithoutTouching_AndTheFooterIsUnderTheSlots()
        {
            Rect panel = new Rect(0f, 0f, DeckBuilderPresenter.DeckPanelBox.z, DeckBuilderPresenter.DeckPanelBox.w);
            var row = new List<(string name, Rect rect)> { ("header ribbon", R(DeckBuilderPresenter.DeckHeaderLocal)) };
            for (int i = 0; i < DeckBuilderPresenter.DeckTabCount; i++)
                row.Add(("deck tab " + i, new Rect(DeckBuilderPresenter.DeckTabsX + i * (DeckBuilderPresenter.DeckTabW + DeckBuilderPresenter.DeckTabGap), DeckBuilderPresenter.DeckTabsY, DeckBuilderPresenter.DeckTabW, DeckBuilderPresenter.DeckTabH)));
            row.Add(("deck info", R(DeckBuilderPresenter.DeckInfoButtonLocal)));
            for (int i = 0; i < row.Count; i++)
            {
                Assert.IsTrue(Inside(panel, row[i].rect), row[i].name + " is inside the panel");
                for (int j = i + 1; j < row.Count; j++) Assert.IsFalse(row[i].rect.Overlaps(row[j].rect), row[i].name + " overlaps " + row[j].name);
            }
            float rowBottom = 0f; foreach (var r in row) rowBottom = Mathf.Max(rowBottom, r.rect.yMax);
            Rect slots = R(DeckBuilderPresenter.DeckSlotsLocal), banner = R(DeckBuilderPresenter.DeckBannerLocal), status = R(DeckBuilderPresenter.DeckStatusLocal);
            Assert.GreaterOrEqual(slots.yMin, rowBottom, "the slots start under the header row");
            Assert.GreaterOrEqual(banner.yMin, slots.yMax, "the deck count line (DECK 10 / 10) is under the slots, not across the tabs");
            Assert.GreaterOrEqual(status.yMin, banner.yMax, "and the status line under it");
            Assert.LessOrEqual(status.yMax, panel.yMax, "inside the panel");
            Assert.IsFalse(banner.Overlaps(slots)); Assert.IsFalse(status.Overlaps(slots));
        }

        [Test]
        public void DeckCards_Are2To3_FiveColumnsWide_AndEveryDeckSizeFitsTheSlotRegion()
        {
            Rect slots = R(DeckBuilderPresenter.DeckSlotsLocal);
            for (int count = 5; count <= 15; count++)
            {
                Vector2 cell = DeckBuilderPresenter.DeckCellSize(count);
                Assert.AreEqual(2f / 3f, cell.x / cell.y, 0.002f, "a deck card is 2:3 (" + count + " slots)");
                int rows = Mathf.CeilToInt(count / (float)DeckBuilderPresenter.DeckColumns);
                Assert.LessOrEqual(DeckBuilderPresenter.DeckColumns * cell.x + (DeckBuilderPresenter.DeckColumns - 1) * DeckBuilderPresenter.DeckSlotGapX, slots.width + 0.5f, count + " slots: five columns fit");
                Assert.LessOrEqual(rows * cell.y + (rows - 1) * DeckBuilderPresenter.DeckSlotGapY, slots.height + 0.5f, count + " slots: the rows fit");
            }
        }

        [Test]
        public void TheRail_HoldsAutoFillAndConfirm_Apart_WithTheRuleBetweenThem()
        {
            Rect rail = new Rect(0f, 0f, DeckBuilderPresenter.DeckActionRailBox.z, DeckBuilderPresenter.DeckActionRailBox.w);
            Rect auto = R(DeckBuilderPresenter.AutoFillLocal), confirm = R(DeckBuilderPresenter.ConfirmLocal);
            Rect railWorld = R(DeckBuilderPresenter.DeckActionRailBox);
            Rect rule = R(DeckBuilderPresenter.DeckRuleBox);
            Assert.IsTrue(Inside(rail, auto), "AUTO-FILL is on the rail"); Assert.IsTrue(Inside(rail, confirm), "CONFIRM is on the rail");
            Assert.IsFalse(auto.Overlaps(confirm));
            Rect autoWorld = new Rect(railWorld.x + auto.x, railWorld.y + auto.y, auto.width, auto.height), confirmWorld = new Rect(railWorld.x + confirm.x, railWorld.y + confirm.y, confirm.width, confirm.height);
            Assert.IsFalse(rule.Overlaps(autoWorld), "the AUTO-FILL rule is clear of its button"); Assert.IsFalse(rule.Overlaps(confirmWorld), "and of CONFIRM");
            Assert.GreaterOrEqual(rule.height, 2f * 18f * 1.2f, "room for two lines at the 18 px floor");
            Assert.GreaterOrEqual(auto.height, 56f, "a tap target"); Assert.GreaterOrEqual(confirm.height, 56f);
        }

        [Test]
        public void MeasuredFields_LieInsideTheirPlates_AndNoTwoShareARect()
        {
            var groups = new Dictionary<string, string[]>
            {
                { "Header_Title", new[] { "label" } }, { "Header_CostSpread_Crest", new[] { "content" } },
                { "Tab_Deck_Selected_Glow", new[] { "label" } }, { "Tab_Deck_Normal_2", new[] { "label" } },
                { "Panel_CostSpread", new[] { "bar_1", "bar_2", "bar_3", "bar_4", "bar_5", "bar_6", "bar_7" } },
                { "Panel_Recommended", new[] { "row_1", "row_2", "row_3", "icon_1", "icon_2", "icon_3" } },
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
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), kv.Key + ": " + kv.Value[i] + " and " + kv.Value[j] + " share a rect");
            }
        }
    }
}
