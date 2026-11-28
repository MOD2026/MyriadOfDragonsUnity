using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2247): the Phone accessor pattern of <see cref="BattleArenaV3Layout"/>. With Phone == null every accessor returns exactly today's value (read from the existing static wherever one exists); with a phone layout set via
    /// BattleTouchLayout.Compute(true, 1080, 420, combat) each accessor returns the matching BattleTouchLayout rect. Phone is reset in SetUp and TearDown so no other test sees it.
    /// </summary>
    public sealed class BattlePhoneAccessorTests
    {
        [SetUp] public void SetUp() { BattleArenaV3Layout.SetPhone(null); }
        [TearDown] public void TearDown() { BattleArenaV3Layout.SetPhone(null); }

        // ---- Phone == null: today's values ----

        [Test]
        public void WithoutAPhone_EveryAccessorIsTodaysStatic()
        {
            Assert.IsNull(BattleArenaV3Layout.Phone);
            Assert.AreEqual(BattleArenaV3Layout.EnergyOrbSocket, BattleArenaV3Layout.EnergyRect);
            for (int i = 0; i < BattleArenaV3Layout.SpellSocketCount; i++)
            {
                Assert.AreEqual(BattleArenaV3Layout.SpellSocketRect(i), BattleArenaV3Layout.SpellRect(i), "spell " + i);
                Assert.AreEqual(BattleArenaV3Layout.SpellTouchRect(i), BattleArenaV3Layout.SpellTouchR(i), "spell touch " + i);
            }
            for (int i = 0; i < BattleArenaV3Layout.TrayCount; i++) Assert.AreEqual(BattleArenaV3Layout.TrayCell(i), BattleArenaV3Layout.HandCellRect(i), "hand cell " + i);
            Assert.AreEqual(BattleArenaV3Layout.ConfirmRect, BattleArenaV3Layout.ConfirmR);
            Assert.AreEqual(BattleArenaV3Layout.UndoRect, BattleArenaV3Layout.UndoR);
            Assert.AreEqual(BattleHudPlacing.AutoFormationRect, BattleArenaV3Layout.AutoR);
            for (int i = 0; i < BattleArenaV3Layout.HandCells; i++)
            {
                Rect expected = new Rect(BattleArenaV3Layout.HandViewport.x, BattleArenaV3Layout.HandViewport.y + BattleArenaV3Layout.HandCell(i).y, BattleArenaV3Layout.HandTile, BattleArenaV3Layout.HandTileH);
                Assert.AreEqual(expected, BattleArenaV3Layout.ReinforceR(i), "reinforcement cell " + i);
            }
        }

        [Test]
        public void WithoutAPhone_TheRecordedGameBootstrapPlacements_AreTheValuesThatSourceStillPlaces()
        {
            Assert.AreEqual(BattleArenaV3Layout.SpeedRect, BattleArenaV3Layout.SpeedR);
            Assert.AreEqual(BattleArenaV3Layout.SkipRect, BattleArenaV3Layout.SkipR);
            Assert.AreEqual(BattleArenaV3Layout.LeaveFormationRect, BattleArenaV3Layout.LeaveR(false));
            Assert.AreEqual(BattleArenaV3Layout.LeaveCombatRect, BattleArenaV3Layout.LeaveR(true));
            Assert.AreEqual(new Rect(1766f, 940f, 88f, 88f), BattleArenaV3Layout.SpeedRect);
            Assert.AreEqual(new Rect(1768f, 984f, 120f, 64f), BattleArenaV3Layout.SkipRect);
            Assert.AreEqual(new Rect(40f, 930f, 88f, 88f), BattleArenaV3Layout.LeaveFormationRect);
            Assert.AreEqual(new Rect(40f, 940f, 96f, 88f), BattleArenaV3Layout.LeaveCombatRect);
            // The numeric pins above are the record. Where each control actually stands is asserted by BEHAVIOUR in BattlePhonePlacementTests (no phone layout: Leave, Speed and Skip at these statics; the force flag: the Compute rects within the art-size and padding rule), not by the text of GameBootstrap.
        }

        // ---- a phone layout set ----

        private static BattleTouchLayout.Layout Phone(bool combat)
        {
            BattleTouchLayout.Layout l = BattleTouchLayout.Compute(true, 1080f, 420f, combat);
            Assert.IsNotNull(l, "a 1080 px, 420 dpi phone gets a layout");
            Assert.AreEqual(combat, l.Combat);
            return l;
        }

        [Test]
        public void WithTheFormationPhoneLayout_EachAccessorReturnsTheMatchingRect()
        {
            BattleTouchLayout.Layout l = Phone(false); BattleArenaV3Layout.SetPhone(l);
            Assert.AreSame(l, BattleArenaV3Layout.Phone);
            Assert.AreEqual(l.Energy, BattleArenaV3Layout.EnergyRect);
            Rect[] hand = { l.Hand1, l.Hand2, l.Hand3, l.Hand4, l.Hand5 };
            for (int i = 0; i < 5; i++) Assert.AreEqual(hand[i], BattleArenaV3Layout.HandCellRect(i), "hand " + i);
            for (int i = 5; i < BattleArenaV3Layout.TrayCount; i++) Assert.AreEqual(default(Rect), BattleArenaV3Layout.HandCellRect(i), "past the phone's five hand cells: " + i);
            Assert.AreEqual(l.Confirm, BattleArenaV3Layout.ConfirmR);
            Assert.AreEqual(l.Undo, BattleArenaV3Layout.UndoR);
            Assert.AreEqual(l.Auto, BattleArenaV3Layout.AutoR);
            Assert.AreEqual(l.Leave, BattleArenaV3Layout.LeaveR(false)); Assert.AreEqual(l.Leave, BattleArenaV3Layout.LeaveR(true));
            for (int i = 0; i < 6; i++) Assert.AreEqual(default(Rect), BattleArenaV3Layout.SpellRect(i), "the formation layout places no spell cell: " + i);
            Assert.AreEqual(default(Rect), BattleArenaV3Layout.SpeedR); Assert.AreEqual(default(Rect), BattleArenaV3Layout.SkipR);
            for (int i = 0; i < 3; i++) Assert.AreEqual(default(Rect), BattleArenaV3Layout.ReinforceR(i), "the formation layout places no reinforcement cell: " + i);
        }

        [Test]
        public void WithTheCombatPhoneLayout_EachAccessorReturnsTheMatchingRect()
        {
            BattleTouchLayout.Layout l = Phone(true); BattleArenaV3Layout.SetPhone(l);
            Assert.AreEqual(l.Energy, BattleArenaV3Layout.EnergyRect);
            Rect[] spells = l.Spells;
            for (int i = 0; i < l.SpellCount; i++) { Assert.AreEqual(spells[i], BattleArenaV3Layout.SpellRect(i), "spell " + i); Assert.AreEqual(spells[i], BattleArenaV3Layout.SpellTouchR(i), "spell touch " + i); }
            Assert.AreEqual(default(Rect), BattleArenaV3Layout.SpellRect(l.SpellCount), "past the spell count (4) nothing is placed");
            Assert.AreEqual(l.SpeedPause, BattleArenaV3Layout.SpeedR);
            Assert.AreEqual(l.Skip, BattleArenaV3Layout.SkipR);
            Rect[] reinforce = { l.Reinforce1, l.Reinforce2, l.Reinforce3 };
            for (int i = 0; i < 3; i++) Assert.AreEqual(reinforce[i], BattleArenaV3Layout.ReinforceR(i), "reinforcement " + i);
            Assert.AreEqual(default(Rect), BattleArenaV3Layout.ReinforceR(3));
            Assert.AreEqual(l.Leave, BattleArenaV3Layout.LeaveR(true));
            Assert.AreEqual(default(Rect), BattleArenaV3Layout.HandCellRect(0)); Assert.AreEqual(default(Rect), BattleArenaV3Layout.ConfirmR); Assert.AreEqual(default(Rect), BattleArenaV3Layout.UndoR); Assert.AreEqual(default(Rect), BattleArenaV3Layout.AutoR);
        }

        [Test]
        public void ClearingThePhone_RestoresTodaysValues()
        {
            BattleArenaV3Layout.SetPhone(Phone(true)); BattleArenaV3Layout.SetPhone(null);
            Assert.IsNull(BattleArenaV3Layout.Phone);
            Assert.AreEqual(BattleArenaV3Layout.EnergyOrbSocket, BattleArenaV3Layout.EnergyRect);
            Assert.AreEqual(BattleArenaV3Layout.ConfirmRect, BattleArenaV3Layout.ConfirmR);
        }

        [Test]
        public void OnWindowsAndTheEditor_NoPhoneLayoutIsComputed()
        {
            Assert.IsNull(BattleTouchLayout.Compute(false, 1080f, 96f, false)); Assert.IsNull(BattleTouchLayout.Compute(false, 1080f, 96f, true));
        }
    }
}
