using System.Linq;
using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-453: the pilot builder's input list and paths, and the dev-only override of battle_3d_figures. The FBX-dependent part of the builder cannot run without the files: NOT compiled or run here (cr-440 has no Unity Library).</summary>
    public class BattleFigurePilotTests
    {
        [Test]
        public void EveryInput_LivesInTheFigureSourceFolder_OrTheWeaponFolder()
        {
            var seen = new System.Collections.Generic.List<string>();
            BattleFigurePilotBuilder.MissingInputs(p => { seen.Add(p); return true; });
            Assert.IsEmpty(BattleFigurePilotBuilder.MissingInputs(p => true));
            foreach (string p in BattleFigurePilotBuilder.MissingInputs(p => false))
                Assert.IsTrue(p.StartsWith(BattleFigureAnim.SourceFolder) || p.StartsWith(BattleFigurePilotBuilder.WeaponFolder), p);
            foreach (string f in BattleFigurePilotBuilder.SharedClipFiles) Assert.IsTrue(BattleFigureAnim.IsFigureSourcePath(BattleFigurePilotBuilder.SourcePath(f)), f);
        }

        [Test]
        public void TheSharedClipFiles_CoverAllFourRoles_ByTheirFileNames()
        {
            var roles = BattleFigurePilotBuilder.SharedClipFiles.Select(BattleFigureAnim.RoleOf).ToList();
            foreach (string state in BattleFigureAnim.StateNames) CollectionAssert.Contains(roles, state);
        }

        [Test]
        public void EachFigure_HasAPrefabPath_AMatchingWeaponDataEntry_AndABodyFile()
        {
            foreach (var s in BattleFigurePilotBuilder.Figures)
            {
                StringAssert.EndsWith(s.FigureId + ".prefab", BattleFigurePilotBuilder.PrefabPath(s.FigureId));
                StringAssert.StartsWith("Assets/Resources/", BattleFigurePilotBuilder.PrefabPath(s.FigureId));
                Assert.IsNotNull(BattleFigureWeapon.EntryFor(s.FigureId), s.FigureId + " needs a weapons entry in battle_motion.json");
                Assert.IsTrue(BattleFigureAnim.IsFigureSourcePath(BattleFigurePilotBuilder.SourcePath(s.BodyFile)));
            }
        }

        [Test]
        public void TheDevOverride_NeedsADevelopmentBuild_AndALaunchArgOrPref()
        {
            Assert.IsFalse(ReleaseFlags.DevPilotRequested(false, 1, new[] { "-battle3d" }), "never in a release build");
            Assert.IsFalse(ReleaseFlags.DevPilotRequested(true, 0, new string[0]));
            Assert.IsFalse(ReleaseFlags.DevPilotRequested(true, 0, null));
            Assert.IsTrue(ReleaseFlags.DevPilotRequested(true, 1, null));
            Assert.IsTrue(ReleaseFlags.DevPilotRequested(true, 0, new[] { "game.exe", "-battle3d" }));
        }

        [Test]
        public void TheShippedConfig_HasBattle3dFiguresOn_AndLowTierStaysTwoD()
        {
            var t = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/release_flags");
            StringAssert.Contains("\"battle_3d_figures\": true", t.text);
            Assert.IsFalse(MyriadOfDragons.UI.BattleFigurePolicy.LiveAllowed(MyriadOfDragons.UI.DeviceTier.Low, 0, 0), "Low tier keeps the 2D standee");
        }
    }
}
