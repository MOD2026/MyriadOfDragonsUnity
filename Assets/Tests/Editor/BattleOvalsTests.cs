using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-473 guards: the measured painted ovals, the feet pinned on them and the figure width. Relationships, not magnitudes; the table is the single record of the measurement, so a layout change is caught here, not by eye. Written without a Unity run: NOT compiled or run here.</summary>
    public class BattleOvalsTests
    {
        private static BattleOvals.Oval Of(bool enemy, int r, int c) => BattleOvals.Get(enemy, r, c);

        [SetUp] public void UseTheMeasuredPlate() { BattlePlateSlots.UseForTests(BattlePlateSlots.LegacyId); }      // CR-508c: these guards are the record of the MEASURED Battle4DV1 plate; the reference plate has its own tests in BattlePlateSlotsTests
        [TearDown] public void BackToTheShippedPlate() { BattlePlateSlots.ResetForTests(); }

        [Test]
        public void EverySlotConstant_IsWithinAHandOfThePaintedOvalCentre_OnBothSides()
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    Vector2 blue = BattleArenaV3Layout.PlayerPlinth(r, c).center, red = BattleArenaV3Layout.EnemyPlinth(r, c).center;
                    Assert.Less((blue - Of(false, r, c).Centre).magnitude, 10f, "blue row " + r + " col " + c);
                    Assert.Less((red - Of(true, r, c).Centre).magnitude, 10f, "red row " + r + " col " + c);
                }
        }

        [Test]
        public void TheFeetOfEveryFigure_LandInsideItsOval_SlightlyBelowTheMiddle_OnAll18Slots()
        {
            for (int side = 0; side < 2; side++)
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        BattleOvals.Oval o = Of(side == 1, r, c); Vector2 feet = BattleOvals.FeetPoint(o);
                        Assert.IsTrue(o.Contains(feet), "feet inside the oval: side " + side + " row " + r + " col " + c);
                        Assert.Greater(feet.y, o.Y, "a little below the centre"); Assert.LessOrEqual(feet.y - o.Y, o.H * 0.2f, "but not near the rim");
                        Assert.AreEqual(o.X, feet.x, 0.001f, "centred on the oval");
                    }
        }

        [Test]
        public void ATileCentredOnAnySlot_FindsItsOwnOval_ADoubleSlotUnitBetweenTwoFindsNone()
        {
            for (int side = 0; side < 2; side++)
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Vector2 slot = (side == 1 ? BattleArenaV3Layout.EnemyPlinth(r, c) : BattleArenaV3Layout.PlayerPlinth(r, c)).center;
                        Assert.IsTrue(BattleOvals.TryNearest(side == 1, slot, out BattleOvals.Oval hit));
                        Assert.AreEqual(Of(side == 1, r, c).X, hit.X, 0.001f); Assert.AreEqual(Of(side == 1, r, c).Y, hit.Y, 0.001f);
                    }
            Vector2 between = (Of(false, 1, 0).Centre + Of(false, 1, 1).Centre) * 0.5f;
            Assert.IsFalse(BattleOvals.TryNearest(false, between, out _), "a double-slot tile stands between two ovals: it is left where the layout puts it");
            Assert.IsFalse(BattleOvals.TryNearest(false, new Vector2(1500f, 300f), out _), "a point on the other side's board");
        }

        [Test]
        public void TheFigureWidth_IsAtMost80PercentOfTheOval()
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    BattleOvals.Oval b = Of(false, r, c), e = Of(true, r, c);
                    Assert.LessOrEqual(BattleOvals.MaxFigureWidth(b), b.W * 0.8f + 0.001f); Assert.LessOrEqual(BattleOvals.MaxFigureWidth(e, true), e.W * 0.8f + 0.001f);
                }
            Assert.Less(BattleOvals.WidthForDepth(0.767f), BattleOvals.WidthForDepth(1f), "the back row ovals are narrower");
        }

        [Test]
        public void TheTable_IsMirroredAcrossTheBoard_AndOnlyThreeOvalsAreEstimated()
        {
            int estimated = 0;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    BattleOvals.Oval b = Of(false, r, c), e = Of(true, r, 2 - c);
                    Assert.AreEqual(1920f, b.X + e.X, 14f, "row " + r + " col " + c + ": the red board mirrors the blue one");
                    Assert.AreEqual(b.Y, e.Y, 6f);
                    if (b.Estimated) estimated++; if (Of(true, r, c).Estimated) estimated++;
                }
            Assert.AreEqual(3, estimated, "three rims merge with the central pillar in the picture and are inferred, the other 15 are measured");
            Assert.Less(Of(false, 0, 0).Y, Of(false, 1, 0).Y); Assert.Less(Of(false, 1, 0).Y, Of(false, 2, 0).Y);
        }

        [Test]
        public void TheBoardArtThePlacingScreenDraws_IsTheSizeTheTableWasMeasuredOn()
        {
            // the SOURCE png's own size from its header (width and height are big-endian ints at bytes 16-23): the imported Texture2D is capped by the import max size
            string path = Path.Combine(Application.dataPath, "Resources", "UI", "Battle4DV1", "pieces", "Arena_Floor_Close.png");
            Assert.IsTrue(File.Exists(path), path);
            byte[] head = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(head.Length, 24);
            int w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19], h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            Assert.AreEqual(w * 9, h * 16, "16:9");
            Assert.AreEqual(1920, w); Assert.AreEqual(1080, h, "the table was measured on 1920x1080");
        }
    }
}
