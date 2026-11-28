using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-459: the 3D Home device floor, the frame-time statistics and the closed-test rails of the 3D Home. Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class HomeDeviceGuardTests
    {
        [Test]
        public void TheMemoryFloor_NeedsBothSystemAndGraphicsMemory_AndUnknownFails()
        {
            Assert.IsTrue(EmpireHomeStyle.MemoryFloorOk(EmpireHomeStyle.Min3DSystemMemoryMb, EmpireHomeStyle.Min3DGraphicsMemoryMb));
            Assert.IsFalse(EmpireHomeStyle.MemoryFloorOk(EmpireHomeStyle.Min3DSystemMemoryMb - 1, 4000), "system memory just under the floor");
            Assert.IsFalse(EmpireHomeStyle.MemoryFloorOk(8000, EmpireHomeStyle.Min3DGraphicsMemoryMb - 1), "graphics memory just under the floor");
            Assert.IsFalse(EmpireHomeStyle.MemoryFloorOk(0, 0), "unknown is not enough: the 2D Home is the safe default");
            Assert.IsFalse(EmpireHomeStyle.MemoryFloorOk(8000, 0));
            Assert.IsTrue(EmpireHomeStyle.MemoryFloorOk(8000, 4000));
        }

        [Test]
        public void TheFloor_IsNeverLowerThanTheLowTierLimits()
        {
            Assert.GreaterOrEqual(EmpireHomeStyle.Min3DSystemMemoryMb, DeviceTiers.LowMemoryBelowMb, "a Low tier phone by RAM never passes");
            Assert.Greater(EmpireHomeStyle.Min3DGraphicsMemoryMb, DeviceTiers.LowGraphicsBelowMb);
        }

        [Test]
        public void TheLowTier_StillKeepsTheSpriteHome_WhateverTheFlags()
        {
            bool before = EmpireHomeStyle.World3D;
            try { EmpireHomeStyle.World3D = true; Assert.IsFalse(EmpireHomeStyle.World3DActive(DeviceTier.Low)); Assert.IsTrue(EmpireHomeStyle.World3DActive(DeviceTier.Mid), "the editor is not a phone: the floor passes here"); }
            finally { EmpireHomeStyle.World3D = before; }
        }

        [Test]
        public void TheFrameStats_AreAverageAndNearestRankP95()
        {
            var ms = Enumerable.Range(1, 100).Select(i => (float)i).ToList();      // 1..100 ms
            FrameStats s = FrameStats.Compute(ms);
            Assert.AreEqual(100, s.Count); Assert.AreEqual(50.5f, s.AverageMs, 0.001f); Assert.AreEqual(95f, s.P95Ms, 0.001f);
            Assert.AreEqual(100f, s.MaxMs); Assert.AreEqual(1f, s.MinMs);
            Assert.GreaterOrEqual(s.P95Ms, s.AverageMs, "p95 is never below the average of a spread sample");
            FrameStats flat = FrameStats.Compute(new[] { 16.6f, 16.6f, 16.6f });
            Assert.AreEqual(flat.AverageMs, flat.P95Ms, 0.0001f);
            Assert.AreEqual(0, FrameStats.Compute(null).Count);
            StringAssert.Contains("p95=95.00 ms", s.Line("home3d"));
        }

        [Test]
        public void TheSampler_RunsOnlyInADevelopmentBuild()
        {
            Assert.IsFalse(HomeFrameSampler.ShouldRun(false));
            Assert.IsTrue(HomeFrameSampler.ShouldRun(true));
        }

        [Test]
        public void The3DHome_DrawsNoChatGuildOrWorldMapEntry_ItInheritsTheClosedTestChrome()
        {
            // the 3D Home's own code never creates a rail, ticker or route for Chat, Guild or the World Map: those live only in EmpireHomeChrome, whose closed-test behaviour ClosedTestEntryPointTests already checks
            var forbidden = new Regex("HomeRail_(Chat|Guild|WorldMap)|ChatTicker|ChatSocialPresenter|GuildHallEntry|WorldMapRealmScreen");
            string dir = Path.Combine(Application.dataPath, "Scripts/UI");
            foreach (string f in Directory.GetFiles(dir, "EmpireWorld*.cs").Concat(Directory.GetFiles(dir, "LiveCastleStudio.cs")))
                Assert.IsFalse(forbidden.IsMatch(File.ReadAllText(f)), Path.GetFileName(f) + " must not create a social entry point");
            StringAssert.Contains("\"social_network\": false", Resources.Load<TextAsset>("Config/release_flags").text, "the shipped closed-test flags keep the network off");
        }
    }
}
