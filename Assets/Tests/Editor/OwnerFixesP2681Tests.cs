using System;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2681: Shop Gems tab, Cargo detail lines and bar, War Room puzzle board and checklist, and the title/landing capture question. Built on the P2672 click rig (real raycast taps).</summary>
    public class OwnerFixesP2681Tests
    {
        private static Text TextNamed(Transform root, string name) { foreach (Text t in root.GetComponentsInChildren<Text>(true)) if (t.name == name) return t; return null; }

        // ---------------------------------------------------------------- 1. Shop Gems tab

        [Test]
        public void ShopGems_ClosedBeta_UsesThePlateAndTheKitTabs_NoFlatPanel_AndTheTabsStillTap()
        {
            var switched = new System.Collections.Generic.List<int>();
            ShopGemsPresenter g = null;
            using (var r = new ClickProofP2672Tests.Rig(false, rr => { g = rr.Host("P2681Gems").AddComponent<ShopGemsPresenter>(); g.Initialize(onTab: i => switched.Add(i)); }))
            {
                Transform canvas = g.CanvasObjectForTests.transform;
                Assert.IsNull(canvas.Find("GemsPanel"), "no flat black panel (it was the cover over the Packs plate's detail frame)");
                for (int i = 0; i < 4; i++)
                {
                    Image tab = canvas.Find("TabPlate_" + i).GetComponent<Image>();
                    Assert.IsNotNull(tab.sprite, "tab " + i + " draws the kit tab plate like FEATURED / CARD PACKS / SUPPLIES");
                }
                for (int i = 0; i < 3; i++) Assert.IsNotNull(canvas.Find("ClosedBetaGemPack_" + i), "gem pack " + i + " sits in its plate slot");
                r.Tap(r.Find("TabHit_2"), "SUPPLIES tab");
                CollectionAssert.AreEqual(new[] { 2 }, switched);
            }
        }

        // ---------------------------------------------------------------- 2. Cargo

        private static Cc10FrontierPresenter BuildCargo(ClickProofP2672Tests.Rig rr)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CargoRuns.SetForTests(new CargoRunService(new CargoRunData(), () => now, null));
            MethodInfo m = typeof(MockProofCapture).GetMethod("BuildWhFrontier", BindingFlags.NonPublic | BindingFlags.Instance);
            return (Cc10FrontierPresenter)m.Invoke(rr.Mp, new object[] { "P2681Cargo", Cc10SystemId.Cargo });
        }

        [Test]
        public void Cargo_Unscouted_HasNoQuestionMarkLines_NoEmptyBar_AndScoutRevealsTheRealRouteAndRisk()
        {
            Cc10FrontierPresenter cargo = null;
            try
            {
                using (var r = new ClickProofP2672Tests.Rig(false, rr => { cargo = BuildCargo(rr); }))
                {
                    Transform root = cargo.Root;
                    foreach (Text t in root.GetComponentsInChildren<Text>(true)) StringAssert.DoesNotContain("???", t.text, "no ??? text anywhere on the Cargo board (" + t.name + ")");
                    Transform bar = root.Find("ActiveRunBar");
                    Assert.IsTrue(bar == null || !bar.gameObject.activeSelf, "no empty progress bar while nothing is on the road");
                    Button scout = r.Find("DetailButton");
                    Assert.IsNotNull(scout, "the detail SCOUT button exists");
                    r.Tap(scout, "SCOUT");
                    Text d = TextNamed(cargo.Root, "DetailText");
                    Assert.IsNotNull(d, "the detail text");
                    StringAssert.Contains("Route:", d.text); StringAssert.Contains("Risk:", d.text);
                    StringAssert.DoesNotContain("???", d.text);
                    string shownName = TextNamed(cargo.Root, "DetailTitle").text;
                    CargoConvoy first = CargoRuns.Instance.Active.First(c => c.name.ToUpperInvariant() == shownName);      // the convoy the detail panel is showing
                    StringAssert.Contains(first.route, d.text, "the line shows the convoy's real route");
                    StringAssert.Contains(CargoRunService.RiskNames[Mathf.Clamp(first.risk, 0, 2)], d.text, "and its real risk");
                }
            }
            finally { CargoRuns.ResetForTests(); }
        }

        // ---------------------------------------------------------------- 3. War Room puzzle

        [Test]
        public void WarRoomPuzzle_UnitsDrawInsideTheirSlots_AndTheChecklistIsTheBoard()
        {
            TacticalPuzzlePresenter wr = null;
            using (var r = new ClickProofP2672Tests.Rig(false, rr =>
            {
                wr = rr.Host("P2681WarRoom").AddComponent<TacticalPuzzlePresenter>();
                var puzzles = TacticalPuzzleLibrary.AvailablePuzzles(); wr.Initialize(puzzles, () => { });
                for (int i = 0; i < puzzles.Count; i++) { if (puzzles[i] == null || puzzles[i].PlayerBoard == null || puzzles[i].PlayerBoard.Count == 0) continue; if (wr.OpenSlotForTests(i)) break; }
            }))
            {
                Transform canvas = wr.CanvasObjectForTests.transform;
                string label = wr.SlateForTests.SlotAt(wr.ActiveSlotIndexForTests).Label.ToUpperInvariant();
                Assert.AreEqual(label, TextNamed(canvas, "ObjectiveTitle").text, "the puzzle name matches the list");
                Lane[] rows = { Lane.Front, Lane.Middle, Lane.Back };
                var units = canvas.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("UnitArt_")).ToList();
                int boardUnits = 0;
                for (int i = 0; i < 3; i++)
                {
                    int used = 0; int count = 0;
                    if (wr.SessionForTests.Board.PlayerSide.Lanes.TryGetValue(rows[i], out LaneState ls)) { used = ls.SlotsUsed; count = ls.Cards.Count; }
                    boardUnits += count;
                    StringAssert.EndsWith(used + " / " + LaneState.MaxSlots, TextNamed(canvas, "ObjectiveRow_" + (i + 1)).text, "the " + rows[i] + " row shows the real slots used");
                    Assert.AreEqual(count, units.Count(u => u.name.StartsWith("UnitArt_" + rows[i] + "_")), "every " + rows[i] + " unit is drawn once");
                }
                Assert.Greater(boardUnits, 0, "the puzzle has player units");
                float[][] slotCx = { new[] { 580f, 828f, 1090f }, new[] { 535f, 792f, 1060f }, new[] { 489f, 754f, 1030f } };
                foreach (RectTransform u in units)
                {
                    int row = u.name.Contains("_Front_") ? 0 : u.name.Contains("_Middle_") ? 1 : 2;
                    float cx = u.anchoredPosition.x + u.sizeDelta.x * 0.5f;
                    Assert.IsTrue(slotCx[row].Any(c => Mathf.Abs(c - cx) < 140f), u.name + " centre x " + cx + " is over a slot of its row, not at the board's left edge");
                    Assert.Greater(cx, 420f, u.name + " is not at the left edge");
                }
            }
        }

        // ---------------------------------------------------------------- 4. Title / landing

        [Test]
        public void Title_WithTheSealPage_AlwaysShowsTheTermsPanel_AndTheLandingOnlyWithoutIt()
        {
            bool prior = StartupSoftLandingPresenter.SealPage;
            bool consentWas = StartupConsent.Given;
            using (var r = new ClickProofP2672Tests.Rig(false, rr => { }))
            {
                try
                {
                    StartupConsent.Set(true);
                    StartupSoftLandingPresenter.SealPage = true;
                    var a = r.Host("P2681TitleSeal").AddComponent<StartupSoftLandingPresenter>(); a.Initialize();
                    Assert.IsNotNull(a.CanvasObjectForTests.transform.Find("ConsentPanel"), "with SealPage on (the shipping default) the first screen is the Terms panel, even with consent already given");
                    StartupSoftLandingPresenter.SealPage = false;
                    var b = r.Host("P2681TitleLanding").AddComponent<StartupSoftLandingPresenter>(); b.Initialize();
                    Assert.IsNull(b.CanvasObjectForTests.transform.Find("ConsentPanel"), "with SealPage off the landing (login and Continue) shows instead");
                }
                finally { StartupSoftLandingPresenter.SealPage = prior; StartupConsent.Set(consentWas); }
            }
        }
    }
}
