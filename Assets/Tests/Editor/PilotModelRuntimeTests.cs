using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-3D-HOME-LIVE: the runtime model provider (the Windows play build's Pilot3D folder) switches the 3D Home on by itself, never on a Low tier, and a build without it stays the sprite Home.</summary>
    public class PilotModelRuntimeTests
    {
        private System.Func<GameObject[]> _saved; private bool _savedFlag;

        [SetUp] public void SetUp() { _saved = PilotModelRuntime.Provider; _savedFlag = EmpireHomeStyle.World3D; PilotModelRuntime.Provider = null; EmpireHomeStyle.World3D = false; }
        [TearDown] public void TearDown() { PilotModelRuntime.Provider = _saved; EmpireHomeStyle.World3D = _savedFlag; }

        [Test]
        public void WithNoProvider_TheHomeStaysTheSpriteHome_OnEveryTier()
        {
            Assert.IsFalse(PilotModelRuntime.Ready);
            foreach (DeviceTier t in new[] { DeviceTier.High, DeviceTier.Mid, DeviceTier.Low }) Assert.IsFalse(EmpireHomeStyle.World3DActive(t), t.ToString());
        }

        [Test]
        public void WithLoadedModels_TheHome3DStartsOnMidAndHigh_AndNeverOnLow()
        {
            var go = new GameObject("TemplateForTest");
            try
            {
                PilotModelRuntime.Provider = () => new[] { go };
                Assert.IsTrue(PilotModelRuntime.Ready);
                Assert.IsTrue(EmpireHomeStyle.World3DActive(DeviceTier.High));
                Assert.IsTrue(EmpireHomeStyle.World3DActive(DeviceTier.Mid));
                Assert.IsFalse(EmpireHomeStyle.World3DActive(DeviceTier.Low), "Low keeps the sprite Home");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AnEmptyProvider_IsNotReady()
        {
            PilotModelRuntime.Provider = () => new GameObject[0];
            Assert.IsFalse(PilotModelRuntime.Ready);
            PilotModelRuntime.Provider = () => null;
            Assert.IsFalse(PilotModelRuntime.Ready);
        }
    }
}
