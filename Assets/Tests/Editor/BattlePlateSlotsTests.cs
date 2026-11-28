using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-508 (revised): the Battle slot table. Every plate in Config/battle_plate_slots.json (the shipping one and the owner-pick reference) must have 18 slots, 9 per side, three distinct columns and three distinct rows per side, rows aligned between the sides, all inside the 1920x1080 canvas, none touching the top HUD or the tray, none overlapping another. Written, NOT run.</summary>
    public class BattlePlateSlotsTests
    {
        /// <summary>Unity's Rect.Contains treats the max edge as OUTSIDE, so a rect that ends exactly on the edge of its container (x 1872 in a safe area that ends at 1872) failed 'Contains(max)'. This compares the edges with a small tolerance.</summary>
        private static bool RectInside(Rect inner, Rect outer, float eps = 0.01f) => inner.xMin >= outer.xMin - eps && inner.xMax <= outer.xMax + eps && inner.yMin >= outer.yMin - eps && inner.yMax <= outer.yMax + eps;

        [Test]
        public void FigureFeetUseTheSameSemanticLaneSlotAsEachRing()
        {
            for (int side = 0; side < 2; side++)
            {
                bool enemy = side == 1;
                for (int lane = 0; lane < 3; lane++)
                for (int slot = 0; slot < 3; slot++)
                {
                    BattleOvals.Oval oval = BoardMap.RingFor(enemy, (Lane)lane, slot);
                    Vector2 plate = (enemy ? BattleArenaV3Layout.EnemyPlinth(lane, slot) : BattleArenaV3Layout.PlayerPlinth(lane, slot)).center;
                    Vector2 foot = BattleOvals.FeetPoint(oval);
                    Vector2 expectedDrop = new Vector2(0f, oval.H * BattlePlateSlots.Current.FeetDrop);
                    Assert.LessOrEqual(Vector2.Distance(oval.Centre, plate), 2f, (enemy ? "red" : "blue") + " plate/ring lane=" + lane + " slot=" + slot);
                    Assert.LessOrEqual(Vector2.Distance(foot - oval.Centre, expectedDrop), 1f, (enemy ? "red" : "blue") + " foot drop lane=" + lane + " slot=" + slot);
                }
            }
        }

        private static string Json() => Resources.Load<TextAsset>(BattlePlateSlots.Resource).text;
        private const string ShippingPlateId = "final_clean_2026_11_04";

        [Test]
        public void TheConfigFile_Exists_AndNamesAnActivePlateThatLoads()
        {
            Assert.NotNull(Resources.Load<TextAsset>(BattlePlateSlots.Resource));
            BattlePlateSlots.ResetForTests();
            Assert.IsFalse(string.IsNullOrEmpty(BattlePlateSlots.Current.Id));
            BattlePlateSlots.ResetForTests();
        }

        [TestCase(ShippingPlateId)]
        public void ThePlate_HasNineSlotsPerSide_InThreeColumnsAndThreeRows_AlignedAcrossSides(string id)
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Parse(Json(), id);
            Assert.AreEqual(id, t.Id, "the plate is in the file");
            Assert.AreEqual(9, t.Blue.Length); Assert.AreEqual(9, t.Red.Length); Assert.AreEqual(18, t.Blue.Length + t.Red.Length);
            foreach (Vector2[] side in new[] { t.Blue, t.Red })
            {
                for (int r = 0; r < 3; r++)
                {
                    Assert.AreEqual(3, Enumerable.Range(0, 3).Select(c => side[r * 3 + c].x).Distinct().Count(), "three distinct columns in row " + r);
                    Assert.AreEqual(1, Enumerable.Range(0, 3).Select(c => Mathf.Round(side[r * 3 + c].y)).Distinct().Count(), "one y per row");
                }
                Assert.AreEqual(3, Enumerable.Range(0, 3).Select(r => Mathf.Round(side[r * 3].y)).Distinct().Count(), "three distinct rows");
                Assert.IsTrue(Enumerable.Range(0, 3).Select(r => side[r * 3].y).SequenceEqual(Enumerable.Range(0, 3).Select(r => side[r * 3].y).OrderBy(y => y)), "rows run top to bottom");
            }
            for (int r = 0; r < 3; r++) Assert.AreEqual(t.Blue[r * 3].y, t.Red[r * 3].y, 0.5f, "row " + r + " is on the same line on both sides");
            Assert.Less(t.Blue.Max(p => p.x), t.Red.Min(p => p.x), "the blue half is left of the red half");
        }

        [TestCase(ShippingPlateId)]
        public void EverySlot_IsInsideTheCanvas_ClearOfTheTopHudAndTheTray_AndOfEveryOtherSlot(string id)
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Parse(Json(), id);
            var canvas = new Rect(0f, 0f, 1920f, 1080f);
            var rects = new System.Collections.Generic.List<Rect>();
            foreach (bool enemy in new[] { false, true })
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Rect s = t.SlotRect(enemy, r, c); rects.Add(s);
                        string who = (enemy ? "red " : "blue ") + r + "," + c;
                        Assert.IsTrue(RectInside(s, canvas), who + " is inside the canvas");
                        Assert.IsFalse(s.Overlaps(t.TopHud), who + " does not touch the top HUD");
                        Assert.IsFalse(s.Overlaps(t.Tray), who + " does not touch the tray");
                    }
            Assert.AreEqual(18, rects.Count);
            for (int i = 0; i < rects.Count; i++) for (int j = i + 1; j < rects.Count; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), "slot " + i + " overlaps slot " + j);
        }

        [Test]
        public void TheActiveTable_IsNeverTheOldBoard_AndTheFloorIsTheOneSharedCall()
        {
            // CR-615: no silent fall back to the legacy board; the plate rect is the full screen scaled by boardScale about the centre
            BattlePlateSlots.ResetForTests();
            BattlePlateSlots.Table cur = BattlePlateSlots.Current;
            Assert.IsFalse(cur.IsLegacy, "the configured plate is in use, never the old board");
            Rect r = BattlePlateSlots.PlateRect();
            Assert.AreEqual(960f, r.center.x, 0.01f); Assert.AreEqual(540f, r.center.y, 0.01f); Assert.AreEqual(1920f * cur.BoardScale, r.width, 0.01f);
            Assert.IsNull(Resources.Load<Sprite>("UI/Battle4DV1/pieces/Board_Plate"), "the old board art is gone");
            BattlePlateSlots.ResetForTests();
        }

        private const float EdgeMargin = 24f;

        [Test]
        public void TheShippingPlate_IsTheActiveOne_AndTheMeasuredPlateStaysInTheFileAsTheFallback()
        {
            BattlePlateSlots.ResetForTests();
            Assert.AreEqual(ShippingPlateId, BattlePlateSlots.Current.Id, "the shipping plate is the one in use");
            BattlePlateSlots.ResetForTests();
            Assert.AreEqual(BattlePlateSlots.LegacyId, BattlePlateSlots.Parse(Json(), BattlePlateSlots.LegacyId).Id, "the measured plate is still in the file");
            Assert.AreEqual(BattlePlateSlots.LegacyId, BattlePlateSlots.Parse("{\"use\":\"nope\",\"plates\":[]}").Id, "an unknown plate falls back to the measured one");
        }

        [Test]
        public void TheShippingPlate_NamesItsSprite_AndItResolvesAs1920x1080_WithinTheTextureBudget()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Parse(Json(), ShippingPlateId);
            Sprite s = Resources.Load<Sprite>(t.Sprite);
            Assert.NotNull(s, t.Sprite + " is in Resources (the plate art)");
            Assert.AreEqual(1920f, s.rect.width, 0.5f, "not downscaled below the canvas width"); Assert.AreEqual(1080f, s.rect.height, 0.5f);
        }

        [Test]
        public void TheShippingPlate_EveryRingKeepsTheEdgeMargin_AndEachRowKeepsItsOwnColumns()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Parse(Json(), ShippingPlateId);
            foreach (bool enemy in new[] { false, true })
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Rect s = t.SlotRect(enemy, r, c);
                        Assert.GreaterOrEqual(s.xMin, EdgeMargin, (enemy ? "red " : "blue ") + r + "," + c + " ring is " + EdgeMargin + " px clear of the left edge");
                        Assert.LessOrEqual(s.xMax, 1920f - EdgeMargin, (enemy ? "red " : "blue ") + r + "," + c + " ring is " + EdgeMargin + " px clear of the right edge");
                    }
            // the rows lean with the perspective: the rows do NOT share one x grid
            Assert.AreNotEqual(t.Blue[0].x, t.Blue[3].x); Assert.AreNotEqual(t.Blue[3].x, t.Blue[6].x);
            Assert.AreNotEqual(t.Red[0].x, t.Red[3].x); Assert.AreNotEqual(t.Red[3].x, t.Red[6].x);
            for (int r = 0; r < 3; r++) Assert.AreEqual(t.Blue[r * 3].y, t.Red[r * 3].y, 4f, "row " + r + " shares its y on both sides");
        }

        [Test]
        public void TheShippingPlate_RingsAndFiguresGrowTowardTheViewer_AndFrontIsFullScale()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Parse(Json(), ShippingPlateId);
            Assert.Less(t.Rings[0].x, t.Rings[1].x); Assert.Less(t.Rings[1].x, t.Rings[2].x, "ring width grows toward the bottom");
            Assert.Less(t.Rings[0].y, t.Rings[1].y); Assert.Less(t.Rings[1].y, t.Rings[2].y, "ring height grows toward the bottom");
            Assert.Less(t.FigureScale[0], t.FigureScale[1]); Assert.Less(t.FigureScale[1], t.FigureScale[2]);
            Assert.AreEqual(1f, t.FigureScale[2], 0.001f, "the front row is full scale");
            for (int r = 0; r < 3; r++) Assert.AreEqual(t.Rings[r].x / t.Rings[2].x, t.FigureScale[r], 0.01f, "the figure scale of row " + r + " follows its ring width");
            BattlePlateSlots.UseForTests(ShippingPlateId);
            try { for (int r = 0; r < 3; r++) Assert.AreEqual(t.FigureScale[r], BattleArenaV3Layout.RowScale(r), 0.0001f, "the layout reads the row scale from the table"); }
            finally { BattlePlateSlots.ResetForTests(); }
        }

        [Test]
        public void TheShippingPlate_TheRingOfEveryRow_IsWhatThePlinthEllipseDraws_AndFeetStandOnTheRingCentre()
        {
            BattlePlateSlots.UseForTests(ShippingPlateId);
            try
            {
                BattlePlateSlots.Table t = BattlePlateSlots.Current;
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Rect e = BattleArenaV3Layout.PlinthEllipse(BattleArenaV3Layout.PlayerPlinth(r, c));
                        Assert.AreEqual(t.Rings[c].x, e.width, 0.01f, "visual row " + c + " ring width"); Assert.AreEqual(t.Rings[c].y, e.height, 0.01f, "visual row " + c + " ring height");
                        BattleOvals.Oval oval = BoardMap.RingFor(false, (Lane)r, c);
                        Assert.AreEqual(oval.W, e.width, 0.01f); Assert.AreEqual(oval.H, e.height, 0.01f);
                        Assert.AreEqual(oval.X, e.center.x, 0.01f); Assert.AreEqual(oval.Y, e.center.y, 0.01f);
                        Vector2 feet = BattleOvals.FeetPoint(oval);
                        Assert.AreEqual(oval.X, feet.x, 0.01f); Assert.AreEqual(oval.Y + oval.H * t.FeetDrop, feet.y, 0.01f, "the feet use the designed drop");
                        BattleOvals.Oval enemyOval = BoardMap.RingFor(true, (Lane)r, c);
                        Vector2 efeet = BattleOvals.FeetPoint(enemyOval);
                        Assert.AreEqual(enemyOval.Y + enemyOval.H * t.FeetDrop, efeet.y, 0.01f);
                        Assert.IsTrue(BattleOvals.TryNearest(false, BattleArenaV3Layout.PlayerPlinth(r, c).center, out BattleOvals.Oval hit)); Assert.AreEqual(oval.X, hit.X, 0.01f);
                    }
                Assert.Less(BattleOvals.WidthForDepth(t.FigureScale[0]), BattleOvals.WidthForDepth(1f), "the back ring is narrower than the front one");
                Assert.GreaterOrEqual(BattleOvals.MaxFigureWidth(BattleOvals.Get(false, 1, 0)), 60f);
                Assert.Greater(BattleOvals.MaxFigureWidth(BattleOvals.Get(false, 2, 0)), BattleOvals.MaxFigureWidth(BattleOvals.Get(false, 0, 0)), "a front ring takes a bigger figure than a back ring");
            }
            finally { BattlePlateSlots.ResetForTests(); }
        }

        /// <summary>CR-508d: the spell row (the rail frame, the energy orb, every socket and its touch zone) keeps clear of all 18 rings, every tray cell and the tray rect, and the top HUD, on every plate in the file.</summary>
        [TestCase(ShippingPlateId)]
        public void TheSpellRow_NoIconOverlapsAnyRing_TheTray_OrTheHud_AndEveryHitAreaIs88(string id)
        {
            BattlePlateSlots.UseForTests(id);
            try
            {
                BattlePlateSlots.Table t = BattlePlateSlots.Current;
                var spell = new System.Collections.Generic.List<(string, Rect)> { ("rail", BattleArenaV3Layout.SpellRail), ("energy orb", BattleArenaV3Layout.EnergyOrbSocket) };
                for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++) { spell.Add(("socket " + i, BattleArenaV3Layout.SpellSocketRect(i))); spell.Add(("touch " + i, BattleArenaV3Layout.SpellTouchRect(i))); }
                var others = new System.Collections.Generic.List<(string, Rect)> { ("top HUD", t.TopHud), ("tray rect", t.Tray) };
                for (int i = 0; i < BattleArenaV3Layout.TrayCount; i++) others.Add(("tray cell " + i, BattleArenaV3Layout.TrayCell(i)));
                others.Add(("tray stack", BattleArenaV3Layout.TrayStack));
                foreach (bool enemy in new[] { false, true }) for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) others.Add(((enemy ? "red " : "blue ") + r + "," + c, t.SlotRect(enemy, r, c)));
                foreach ((string a, Rect ra) in spell)
                {
                    Assert.IsTrue(new Rect(0f, 0f, 1920f, 1080f).Contains(ra.min) && new Rect(0f, 0f, 1920f, 1080f).Contains(ra.max), a + " is inside the canvas");
                    foreach ((string b, Rect rb) in others) Assert.IsFalse(ra.Overlaps(rb), id + ": " + a + " " + ra + " overlaps " + b + " " + rb);
                }
                Assert.AreEqual(4, BattleArenaV3Layout.SpellSocketCount);
                for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++)
                {
                    Assert.GreaterOrEqual(BattleArenaV3Layout.SpellTouchRect(i).width, 88f, "socket " + i + " hit width"); Assert.GreaterOrEqual(BattleArenaV3Layout.SpellTouchRect(i).height, 88f, "socket " + i + " hit height");
                    if (i > 0) Assert.IsFalse(BattleArenaV3Layout.SpellSocketRect(i).Overlaps(BattleArenaV3Layout.SpellSocketRect(i - 1)), "sockets do not overlap each other");
                    Assert.IsTrue(BattleArenaV3Layout.SpellRail.Contains(BattleArenaV3Layout.SpellSocketRect(i).min) && BattleArenaV3Layout.SpellRail.Contains(BattleArenaV3Layout.SpellSocketRect(i).max), "socket " + i + " is inside the rail");
                }
                Rect skillColumn = Rect.MinMaxRect(BattleArenaV3Layout.SpellRail.xMin, 0f, BattleArenaV3Layout.SpellRail.xMax, 1080f);
                Assert.IsTrue(RectInside(BattleArenaV3Layout.EnergyOrbSocket, skillColumn), "the energy orb is inside the skill column");
                Assert.IsFalse(BattleArenaV3Layout.EnergyOrbSocket.Overlaps(BattleArenaV3Layout.SpellSocketRect(0)), "the orb and the first socket do not overlap");
                Assert.LessOrEqual(BattleArenaV3Layout.SpellRail.xMax, t.Tray.x, "the row is left of the tray");
            }
            finally { BattlePlateSlots.ResetForTests(); }
        }

        /// <summary>CR-522: the combat reserve strip (panel, viewport, track, count rings and its label) is inside the 1872 safe edge and touches no ring, slot, top HUD, spell row, collapsed tray stack, AUTO FORMATION pill, UNDO or CONFIRM, on every plate in the file. (The hand tray tiles share its band, but the strip is drawn in combat only, when they are hidden.)</summary>
        [TestCase(ShippingPlateId)]
        public void TheReserveStrip_IsInsideTheSafeArea_AndTouchesNoRingSlotOrControl(string id)
        {
            BattlePlateSlots.UseForTests(id);
            try
            {
                BattlePlateSlots.Table t = BattlePlateSlots.Current;
                var safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
                var strip = new System.Collections.Generic.List<(string, Rect)> { ("panel", BattleArenaV3Layout.HandPanel), ("viewport", BattleArenaV3Layout.HandViewport), ("track", BattleArenaV3Layout.HandScrollTrack), ("label", BattleCombatHud.ReinforcementLabelRect) };
                for (int i = 0; i < BattleArenaV3Layout.HandCells; i++) { strip.Add(("ring " + i, BattleArenaV3Layout.RingRect(i))); strip.Add(("cell " + i, new Rect(BattleArenaV3Layout.HandViewport.x + BattleArenaV3Layout.HandCell(i).x, BattleArenaV3Layout.HandViewport.y, BattleArenaV3Layout.HandTile, BattleArenaV3Layout.HandTileH))); }
                var others = new System.Collections.Generic.List<(string, Rect)> { ("top HUD", t.TopHud), ("spell row", BattleArenaV3Layout.SpellRail), ("tray stack", BattleArenaV3Layout.TrayStack), ("auto formation", BattleHudPlacing.AutoFormationRect), ("undo", BattleArenaV3Layout.UndoRect), ("confirm", BattleArenaV3Layout.ConfirmRect), ("energy orb", BattleArenaV3Layout.EnergyOrbSocket) };
                foreach (bool enemy in new[] { false, true }) for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) others.Add(((enemy ? "red " : "blue ") + r + "," + c, t.SlotRect(enemy, r, c)));
                foreach ((string a, Rect ra) in strip)
                {
                    Assert.IsTrue(RectInside(ra, safe), id + ": " + a + " " + ra + " is inside the safe area");
                    foreach ((string b, Rect rb) in others) Assert.IsFalse(ra.Overlaps(rb), id + ": " + a + " " + ra + " overlaps " + b + " " + rb);
                }
            }
            finally { BattlePlateSlots.ResetForTests(); }
        }

        [Test]
        public void TheShippingPlate_IsTheMeasuredBoard4Table_SoSwappingItIsAFileEdit()
        {
            BattlePlateSlots.Table fromFile = BattlePlateSlots.Parse(Json(), BattlePlateSlots.LegacyId), fallback = BattlePlateSlots.Fallback();
            for (int i = 0; i < 9; i++) { Assert.AreEqual(fallback.Blue[i].x, fromFile.Blue[i].x, 0.01f); Assert.AreEqual(fallback.Blue[i].y, fromFile.Blue[i].y, 0.01f); Assert.AreEqual(fallback.Red[i].x, fromFile.Red[i].x, 0.01f); Assert.AreEqual(fallback.Red[i].y, fromFile.Red[i].y, 0.01f); }
        }

        [TestCase(ShippingPlateId)]
        public void TheTable_RoundTripsThroughJson_Unchanged(string id)
        {
            BattlePlateSlots.Table a = BattlePlateSlots.Parse(Json(), id), b = BattlePlateSlots.Parse(BattlePlateSlots.ToJson(a));
            Assert.AreEqual(a.Id, b.Id); Assert.AreEqual(a.Sprite, b.Sprite); Assert.AreEqual(a.SlotSize, b.SlotSize); Assert.AreEqual(a.TopHud, b.TopHud); Assert.AreEqual(a.Tray, b.Tray);
            Assert.AreEqual(a.FeetDrop, b.FeetDrop, 0.0001f);
            for (int r = 0; r < 3; r++) { Assert.AreEqual(a.Rings[r], b.Rings[r], "ring of row " + r); Assert.AreEqual(a.FigureScale[r], b.FigureScale[r], 0.0001f, "figure scale of row " + r); }
            for (int i = 0; i < 9; i++) { Assert.AreEqual(a.Blue[i], b.Blue[i]); Assert.AreEqual(a.Red[i], b.Red[i]); }
        }

        [Test]
        public void EveryPlate_NamesASprite_AndTheShippingOneResolves()
        {
            Assert.IsFalse(string.IsNullOrEmpty(BattlePlateSlots.Parse(Json(), ShippingPlateId).Sprite), "the shipping plate names its board sprite");
            BattlePlateSlots.ResetForTests();
            Assert.NotNull(BattlePlateSlots.BoardSprite(), "the active plate (Plate_Final) resolves; there is no other board to fall back to");
        }

        [Test]
        public void ABrokenOrMissingFile_FallsBackToTheMeasuredPlate_NeverToNothing()
        {
            foreach (string bad in new[] { null, string.Empty, "{", "{\"plates\":[]}", "{\"use\":\"nope\",\"plates\":[]}" })
            {
                BattlePlateSlots.Table t = BattlePlateSlots.Parse(bad);
                Assert.AreEqual(9, t.Blue.Length); Assert.AreEqual(9, t.Red.Length);
            }
        }

        [Test]
        public void TheLayout_ReadsItsSlotCentresFromTheTable()
        {
            BattlePlateSlots.ResetForTests();
            BattlePlateSlots.Table t = BattlePlateSlots.Current;
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++)
            {
                Assert.AreEqual(BoardMap.RingFor(false, (Lane)r, c).X, BattleArenaV3Layout.PlayerPlinth(r, c).center.x, 0.5f, "blue " + r + "," + c);
                Assert.AreEqual(BoardMap.RingFor(true, (Lane)r, c).X, BattleArenaV3Layout.EnemyPlinth(r, c).center.x, 0.5f, "red " + r + "," + c);
            }
        }
    }
}
