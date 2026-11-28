using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-490: the Lady's state machine, her config and the bake plan. Plain logic; not compiled or run here.</summary>
    public class LadyAvatarTests
    {
        private static AvatarLadyConfig Cfg() => AvatarLadyConfig.Parse("{\"idleClip\":\"Breathing\",\"greetClip\":\"Waving\",\"greetSeconds\":2.0}");

        [Test]
        public void OnOpen_ShePlaysGreetOnce_ThenReturnsToIdle_AndStaysThere()
        {
            var p = new LadyAvatarPlayer(Cfg());
            Assert.AreEqual("Breathing", p.TakeClip(), "first frame: the idle she starts in"); 
            p.OnScreenOpen(false);
            Assert.AreEqual(LadyState.Greet, p.State); Assert.AreEqual("Waving", p.TakeClip()); Assert.IsNull(p.TakeClip(), "no change, no new clip");
            p.Tick(1.0f); Assert.AreEqual(LadyState.Greet, p.State); Assert.IsNull(p.TakeClip());
            p.Tick(1.1f); Assert.AreEqual(LadyState.Idle, p.State); Assert.AreEqual("Breathing", p.TakeClip());
            for (int i = 0; i < 50; i++) p.Tick(1f);
            Assert.AreEqual(LadyState.Idle, p.State); Assert.IsNull(p.TakeClip());
        }

        [Test]
        public void ReducedMotion_HoldsTheIdlePoseOnly_NeverGreets()
        {
            var p = new LadyAvatarPlayer(Cfg());
            p.OnScreenOpen(true);
            Assert.IsTrue(p.Frozen); Assert.AreEqual(LadyState.Idle, p.State); Assert.AreEqual("Breathing", p.TakeClip());
            p.Tick(30f); Assert.AreEqual(LadyState.Idle, p.State);
        }

        [Test]
        public void OpeningAgain_GreetsAgain()
        {
            var p = new LadyAvatarPlayer(Cfg()); p.OnScreenOpen(false); p.Tick(5f); p.TakeClip();
            Assert.AreEqual(LadyState.Idle, p.State);
            p.OnScreenOpen(false); Assert.AreEqual(LadyState.Greet, p.State); Assert.AreEqual("Waving", p.CurrentClip);
        }

        [Test]
        public void TheConfig_HasTheDefaults_WhenBroken_AndClampsItsNumbers()
        {
            AvatarLadyConfig d = AvatarLadyConfig.Parse("not json");
            Assert.AreEqual("Baked3D/Avatar/Lady", d.prefab); Assert.AreEqual("Idle", d.idleClip); Assert.AreEqual("Greet", d.greetClip); Assert.AreEqual("mixamorig:RightHand", d.handBone);
            AvatarLadyConfig c = AvatarLadyConfig.Parse("{\"greetSeconds\":9999,\"staffScale\":-3,\"fov\":500,\"idleClip\":\"\"}");
            Assert.LessOrEqual(c.greetSeconds, 20f); Assert.Greater(c.staffScale, 0f); Assert.LessOrEqual(c.fov, 60f); Assert.AreEqual("Idle", c.idleClip);
            AvatarLadyConfig shipped = AvatarLadyConfig.Parse(Resources.Load<TextAsset>(AvatarLadyConfig.Resource).text);
            Assert.AreEqual("mixamorig:RightHand", shipped.handBone); Assert.AreEqual(Vector3.zero, shipped.staffLocalEuler, "the staff's 34 degree tilt is kept: no extra rotation by default");
        }

        [Test]
        public void TheBakePlan_UsesTheRiggedBodyWhenItExists_ElseTheGlb_At1024ForTheBodyAnd512ForTheStaff()
        {
            Assert.AreEqual("Lady_body_rigged", AvatarBake.BodySource(p => p.EndsWith("Lady_body_rigged.fbx"), out string ext1)); Assert.AreEqual(".fbx", ext1);
            Assert.AreEqual("lbody_15k_1024", AvatarBake.BodySource(p => false, out string ext2)); Assert.AreEqual(".glb", ext2);
            Assert.AreEqual(1024, Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.Avatar).MaxSize); Assert.AreEqual(512, Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.AvatarProp).MaxSize);
            Assert.AreEqual(UnityEditor.TextureImporterFormat.ASTC_6x6, Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.Avatar).Format);
            StringAssert.StartsWith("Assets/Resources/Baked3D/Avatar/", AvatarBake.OutputFolder);
        }
    }
}
