using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>The frozen compact Battle layouts (1280x720 and 960x540) as pure geometry: one Player 3x3 board (9
    /// slots), the Enemy portrait/health HUD plus a deck-stack visual and one presenter-owned targeting child. There
    /// is no Enemy board region at any profile.</summary>
    public class BattleLayoutProfilesTests
    {
        private static Rect R(BattleLayoutProfile p, string name)
        {
            Assert.IsTrue(BattleLayoutProfiles.TryGetRect(p, name, out Rect r), $"{p} defines {name}.");
            return r;
        }

        private static void AssertRect(Rect r, float x, float y, float w, float h, string what)
        {
            Assert.AreEqual(x, r.x, 0.01f, what + " x");
            Assert.AreEqual(y, r.y, 0.01f, what + " y");
            Assert.AreEqual(w, r.width, 0.01f, what + " w");
            Assert.AreEqual(h, r.height, 0.01f, what + " h");
        }

        [Test]
        public void ForScreen_PicksCompactOnlyFor16x9SmallScreens()
        {
            Assert.AreEqual(BattleLayoutProfile.Full, BattleLayoutProfiles.ForScreen(1920, 1080));
            Assert.AreEqual(BattleLayoutProfile.Full, BattleLayoutProfiles.ForScreen(2560, 1440));
            Assert.AreEqual(BattleLayoutProfile.Compact1280, BattleLayoutProfiles.ForScreen(1280, 720));
            Assert.AreEqual(BattleLayoutProfile.Compact960, BattleLayoutProfiles.ForScreen(960, 540));
            Assert.AreEqual(BattleLayoutProfile.Compact960, BattleLayoutProfiles.ForScreen(854, 480));
            Assert.AreEqual(BattleLayoutProfile.Full, BattleLayoutProfiles.ForScreen(1280, 800), "The compact tables are 16:9: another aspect keeps the Full layout.");
            Assert.AreEqual(BattleLayoutProfile.Full, BattleLayoutProfiles.ForScreen(1024, 768));
            Assert.AreEqual(BattleLayoutProfile.Full, BattleLayoutProfiles.ForScreen(0, 0));
        }

        [Test]
        public void Compact1280_MatchesTheFrozenRects()
        {
            const BattleLayoutProfile p = BattleLayoutProfile.Compact1280;
            AssertRect(R(p, "TopHud"), 32, 24, 1216, 72, "HUD band");
            AssertRect(R(p, "PlayerHud"), 48, 32, 260, 56, "Arkonis HUD");
            AssertRect(R(p, "PhaseHud"), 510, 32, 260, 56, "Combat FX");
            AssertRect(R(p, "EnemyHud"), 948, 32, 260, 56, "Vorthaga HUD");
            AssertRect(R(p, "FormationHeader"), 120, 88, 1040, 28, "Formation header");
            AssertRect(R(p, "BoardRow_Player_Front"), 360, 136, 560, 101, "Player Front row");
            AssertRect(R(p, "BoardRow_Player_Middle"), 360, 253, 560, 101, "Player Middle row");
            AssertRect(R(p, "BoardRow_Player_Back"), 360, 370, 560, 101, "Player Back row");
            AssertRect(R(p, "LaneTotal_Player_Front"), 880, 136, 40, 101, "Player totals (embedded in the board’s last 40 px column)");
            AssertRect(R(p, "LeftActionRail"), 32, 128, 280, 356, "Left action rail");
            AssertRect(R(p, "EnemyDeckStack"), 984, 296, 208, 140, "Enemy deck stack");
            AssertRect(R(p, "EnemyTargetingChild"), 1000, 316, 176, 100, "Enemy targeting child");
            AssertRect(R(p, "HandAndPlacementPanel"), 32, 500, 816, 180, "Hand dock");
            AssertRect(R(p, "HandStrip"), 256, 516, 528, 148, "Hand strip");
            AssertRect(R(p, "SpellRail"), 872, 500, 360, 180, "Shared spell / primary region");
            AssertRect(R(p, "PrimaryActionPanel"), 872, 500, 360, 180, "Shared spell / primary region");
            AssertRect(R(p, "VfxStage"), 226, 100, 733, 400, "VFX stage");
            AssertRect(R(p, "VorthagaHealthBar"), 972, 68, 212, 20, "Vorthaga health bar");
            AssertRect(R(p, "TutorialGuidanceCaption"), 600, 444, 600, 48, "Tutorial callout");
            Assert.IsFalse(R(p, "TutorialGuidanceCaption").Overlaps(R(p, "FormationHeader")),
                "The compact tutorial callout has its own rect, distinct from the Formation header band.");
            AssertRect(R(p, "ResultOverlay/ResultPanel"), 240, 120, 800, 480, "Result panel");
            AssertRect(R(p, "ResultActions"), 360, 456, 560, 72, "Result actions");
            Assert.IsFalse(BattleLayoutProfiles.TryGetRect(p, "BoardRow_Enemy_Front", out _), "No Enemy board region exists.");
            Assert.IsFalse(BattleLayoutProfiles.TryGetRect(p, "LaneTotal_Enemy_Front", out _), "No Enemy totals region exists.");
        }

        [Test]
        public void Compact960_MatchesTheFrozenRects()
        {
            const BattleLayoutProfile p = BattleLayoutProfile.Compact960;
            AssertRect(R(p, "TopHud"), 24, 16, 912, 56, "HUD band");
            AssertRect(R(p, "PlayerHud"), 36, 20, 180, 48, "Arkonis HUD");
            AssertRect(R(p, "PhaseHud"), 390, 20, 180, 48, "Combat FX");
            AssertRect(R(p, "EnemyHud"), 744, 20, 168, 48, "Vorthaga HUD");
            AssertRect(R(p, "FormationHeader"), 72, 56, 816, 24, "Formation header");
            AssertRect(R(p, "BoardRow_Player_Front"), 228, 96, 420, 76, "Player Front row");
            AssertRect(R(p, "BoardRow_Player_Middle"), 228, 180, 420, 76, "Player Middle row");
            AssertRect(R(p, "BoardRow_Player_Back"), 228, 264, 420, 76, "Player Back row");
            AssertRect(R(p, "LaneTotal_Player_Front"), 608, 96, 40, 76, "Player totals (embedded in the board’s last 40 px column)");
            AssertRect(R(p, "LeftActionRail"), 24, 88, 168, 260, "Left action rail");
            AssertRect(R(p, "EnemyDeckStack"), 716, 228, 160, 104, "Enemy deck stack");
            AssertRect(R(p, "EnemyTargetingChild"), 728, 244, 136, 72, "Enemy targeting child");
            // Dock trimmed to (24,368,552,124): the doc's own (24,356,552,136) overlapped the doc's own Tutorial
            // callout (500,328,424,40) by a 76x12 sliver here - see BuildProfile's own comment.
            AssertRect(R(p, "HandAndPlacementPanel"), 24, 368, 552, 124, "Hand dock");
            AssertRect(R(p, "HandStrip"), 196, 368, 300, 112, "Hand strip");
            AssertRect(R(p, "SpellRail"), 600, 356, 336, 136, "Shared spell / primary region");
            AssertRect(R(p, "VfxStage"), 170, 75, 550, 300, "VFX stage");
            AssertRect(R(p, "VorthagaHealthBar"), 756, 50, 144, 14, "Vorthaga health bar");
            AssertRect(R(p, "TutorialGuidanceCaption"), 500, 328, 424, 40, "Tutorial callout");
            Assert.IsFalse(R(p, "TutorialGuidanceCaption").Overlaps(R(p, "FormationHeader")),
                "The compact tutorial callout has its own rect, distinct from the Formation header band.");
            AssertRect(R(p, "ResultOverlay/ResultPanel"), 120, 80, 720, 380, "Result panel");
            AssertRect(R(p, "ResultActions"), 232, 344, 496, 64, "Result actions");
            Assert.IsFalse(BattleLayoutProfiles.TryGetRect(p, "BoardRow_Enemy_Front", out _), "No Enemy board region exists.");
            Assert.IsFalse(BattleLayoutProfiles.TryGetRect(p, "LaneTotal_Enemy_Front", out _), "No Enemy totals region exists.");
        }

        [Test]
        public void All9PlayerSlotCentres_MatchTheFrozenCentres_InEveryProfile()
        {
            float[] playerFull = { 386f, 801f, 1216f }, yFull = { 250f, 418f, 586f };
            float[] player1280 = { 453f, 640f, 827f }, y1280 = { 186.5f, 303.5f, 420.5f };
            float[] player960 = { 298f, 438f, 578f }, y960 = { 134f, 218f, 302f };
            int n = 0;
            foreach ((BattleLayoutProfile p, float[] pl, float[] y, float tol) in new[]
                     {
                         // Full's exact centre is 178 + 1246*(2c+1)/6, a repeating decimal (385.667/801/1215.667);
                         // the handoff's rounded 386/801/1216 needs the matching tolerance.
                         (BattleLayoutProfile.Full, playerFull, yFull, 0.5f),
                         (BattleLayoutProfile.Compact1280, player1280, y1280, 0.5f),
                         (BattleLayoutProfile.Compact960, player960, y960, 0.5f),
                     })
                for (int lane = 0; lane < 3; lane++)
                    for (int col = 0; col < 3; col++)
                    {
                        Vector2 playerCentre = BattleLayoutProfiles.SlotCentre(p, lane, col);
                        Assert.AreEqual(pl[col], playerCentre.x, tol, $"{p} Player lane {lane} col {col} x");
                        Assert.AreEqual(y[lane], playerCentre.y, tol, $"{p} Player lane {lane} y");
                        n++;
                    }
            Assert.AreEqual(27, n, "9 slots in each of the three profiles.");
        }

        [Test]
        public void CompactRegions_NeverOverlap_AndTheSharedRegionIsOneOwner()
        {
            foreach (BattleLayoutProfile p in new[] { BattleLayoutProfile.Compact1280, BattleLayoutProfile.Compact960 })
            {
                Rect deckStack = R(p, "EnemyDeckStack"), targetChild = R(p, "EnemyTargetingChild");
                Assert.IsTrue(deckStack.Contains(new Vector2(targetChild.xMin + 0.01f, targetChild.yMin + 0.01f))
                    && deckStack.Contains(new Vector2(targetChild.xMax - 0.01f, targetChild.yMax - 0.01f)),
                    $"{p}: the targeting child sits inside the deck-stack visual.");
                Rect player = R(p, "BoardRow_Player_Front");
                Assert.IsFalse(player.Overlaps(deckStack), $"{p}: the Player board and the Enemy deck-stack are separate.");
                foreach (string lane in new[] { "Front", "Middle", "Back" })
                {
                    Rect playerRow = R(p, $"BoardRow_Player_{lane}");
                    // The totals column is the last 40 px of its region: inside the region but clear of the third card
                    // (a 108x152 design-unit card is 72x101 screen px at 1280 and 54x76 at 960).
                    float cardHalf = 108f * BattleLayoutProfiles.ReferenceSize(p).x / 1920f / 2f;
                    Rect playerTotals = R(p, $"LaneTotal_Player_{lane}");
                    Assert.GreaterOrEqual(playerTotals.xMin, BattleLayoutProfiles.SlotCentre(p, 0, 2).x + cardHalf - 0.01f, $"{p}: player totals clear the third card.");
                    Assert.AreEqual(playerRow.xMax, playerTotals.xMax, 0.01f, $"{p}: player totals are the region's last column.");
                    Assert.IsFalse(R(p, $"LaneLabelPlayer_{lane}").Overlaps(playerRow), $"{p}: player rail sits outside the region.");
                }
                Rect rail = R(p, "LeftActionRail"), dock = R(p, "HandAndPlacementPanel"), shared = R(p, "SpellRail");
                Assert.IsFalse(dock.Overlaps(shared));
                Assert.IsFalse(dock.Overlaps(R(p, "TutorialGuidanceCaption")), $"{p}: the hand dock never overlaps the Tutorial callout.");
                Assert.IsFalse(R(p, "HandStrip").Overlaps(R(p, "TutorialGuidanceCaption")), $"{p}: the hand strip (actual cards) never overlaps the Tutorial callout.");
                Assert.AreEqual(R(p, "SpellRail"), R(p, "PrimaryActionPanel"), $"{p}: spells and the primary action share one region.");
                Assert.IsTrue(dock.Contains(new Vector2(R(p, "HandStrip").xMin, R(p, "HandStrip").yMin)) && dock.Contains(new Vector2(R(p, "HandStrip").xMax - 0.01f, R(p, "HandStrip").yMax - 0.01f)), $"{p}: the strip is inside the dock.");
                Vector2 reference = BattleLayoutProfiles.ReferenceSize(p);
                Rect safe = p == BattleLayoutProfile.Compact1280 ? new Rect(32, 24, 1216, 672) : new Rect(24, 16, 912, 508);
                foreach (string region in new[] { "TopHud", "LeftActionRail", "HandAndPlacementPanel", "SpellRail", "BoardRow_Player_Back", "EnemyDeckStack" })
                {
                    Rect r = R(p, region);
                    Assert.GreaterOrEqual(r.xMin, safe.xMin - 0.01f, $"{p} {region} inside the safe area (left)");
                    Assert.LessOrEqual(r.xMax, safe.xMax + 0.01f, $"{p} {region} inside the safe area (right)");
                    Assert.LessOrEqual(r.yMax, safe.yMax + 0.01f, $"{p} {region} inside the safe area (bottom)");
                }
                Assert.Greater(reference.x, 0f);
            }
        }

        [Test]
        public void Anchors_ConvertPixelRectsToCanvasFractions()
        {
            BattleLayoutProfiles.ToAnchors(new Rect(48, 136, 560, 101), new Vector2(1280f, 720f), out Vector2 min, out Vector2 max);
            Assert.AreEqual(48f / 1280f, min.x, 1e-5f);
            Assert.AreEqual(608f / 1280f, max.x, 1e-5f);
            Assert.AreEqual(1f - 237f / 720f, min.y, 1e-5f);
            Assert.AreEqual(1f - 136f / 720f, max.y, 1e-5f);
        }
    }
}
