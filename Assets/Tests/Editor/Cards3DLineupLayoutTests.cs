using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-49: layout facts of the Cards3DV1 Lineup arena and the measured text fields, asserted as relationships (no pixel magnitudes of art):
    /// the nine hit areas lie inside the arena and never overlap, and no two measured fields of one plate share a rect.</summary>
    public class Cards3DLineupLayoutTests
    {
        private static readonly Rect Arena = new Rect(0f, 0f, 765f, 461f);

        [Test]
        public void LineupCells_AreNine_InsideTheArena_AndDoNotOverlap()
        {
            var cells = new List<Rect>();
            foreach (Rect c in DeckShellKit.LineupCells) cells.Add(c);
            Assert.AreEqual(9, cells.Count);
            foreach (Rect c in cells)
            {
                Assert.GreaterOrEqual(c.xMin, Arena.xMin); Assert.GreaterOrEqual(c.yMin, Arena.yMin);
                Assert.LessOrEqual(c.xMax, Arena.xMax); Assert.LessOrEqual(c.yMax, Arena.yMax);
            }
            for (int i = 0; i < cells.Count; i++)
                for (int j = i + 1; j < cells.Count; j++)
                    Assert.IsFalse(cells[i].Overlaps(cells[j]), "cells " + i + " and " + j + " overlap");
        }

        [Test]
        public void CellsOnCanvas_FollowTheArenaOrigin()
        {
            var origin = new Vector2(186f, 236f);
            Rect c = DeckShellKit.LineupCellOnCanvas(origin, 1, 2);
            Assert.AreEqual(origin.x + DeckShellKit.LineupCells[1, 2].x, c.x, 0.001f);
            Assert.AreEqual(origin.y + DeckShellKit.LineupCells[1, 2].y, c.y, 0.001f);
        }

        [Test]
        public void MeasuredFields_ofEachPlate_LieInsideThePlate_AndDoNotOverlap()
        {
            var asset = Resources.Load<TextAsset>(DeckShellKit.Cards3DFields);
            Assert.IsNotNull(asset);
            // plates and their fields come from the JSON itself; the Evolution / Deck baked plates carry several fields each
            string[] plates = { "Card_Detail_Frame", "Evolution_Panel_Baked", "Deck_Grid_Baked", "Deck_Parchment_List", "Lineup_Arena_3x3_Baked" };
            foreach (string plate in plates)
            {
                var rects = new List<Rect>();
                for (int i = 1; i <= 12; i++)
                {
                    foreach (string name in new[] { "stat_" + i, "need_have_" + i, "list_row_" + i, "row_" + i })
                    {
                        PlateField f = PlateTextField.Load(plate, name, DeckShellKit.Cards3DFields);
                        if (f.x0 == PlateField.Centre.x0 && f.y0 == PlateField.Centre.y0 && f.x1 == PlateField.Centre.x1) continue; // not a field of this plate
                        var r = Rect.MinMaxRect(f.x0, f.y0, f.x1, f.y1);
                        Assert.GreaterOrEqual(r.xMin, 0f); Assert.GreaterOrEqual(r.yMin, 0f); Assert.LessOrEqual(r.xMax, 1f); Assert.LessOrEqual(r.yMax, 1f);
                        rects.Add(r);
                    }
                }
                for (int i = 0; i < rects.Count; i++)
                    for (int j = i + 1; j < rects.Count; j++)
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), plate + ": fields " + i + " and " + j + " share a rect");
            }
        }
    }
}
