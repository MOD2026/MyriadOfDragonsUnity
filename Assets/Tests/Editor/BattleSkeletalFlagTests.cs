using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-524: the battle_skeletal flag and the fallback chain. ON in the shipped config (owner decision 2026-11-03); off in a real-build default; with it on a rigged figure is preferred over the baked mesh of the same card and every card without a rig keeps the baked mesh and the code motion; a figure with no Animator is a no-op; Reduced Motion never runs a clip.</summary>
    public class BattleSkeletalFlagTests
    {
        [TearDown] public void Reset() { ReleaseFlags.SetOverrideForTests(null); DeviceTiers.OverrideForTests(null); }

        [Test]
        public void TheShippedConfig_HasBattleSkeletalOn_AndARealBuildDefaultIsOff()
        {
            TextAsset t = Resources.Load<TextAsset>("Config/release_flags");
            Assert.IsTrue(ReleaseFlags.Parse(t.text).battle_skeletal, "ON for the closed beta");
            StringAssert.Contains("\"_battle_skeletal\"", t.text, "the flag has its one-line comment");
            Assert.IsFalse(ReleaseFlags.Defaults(false).battle_skeletal, "a missing file is all OFF");
            Assert.IsTrue(ReleaseFlags.Defaults(true).battle_skeletal);
        }

        [Test]
        public void TheLoadOrder_PrefersTheRiggedFolder_OnlyWhileTheFlagIsOn()
        {
            var on = ReleaseFlags.Defaults(false); on.battle_skeletal = true;
            ReleaseFlags.SetSnapshotForTests(on);
            Assert.AreEqual(BattleFigure3D.ResourceRoot, BattleFigure3D.FirstRoot); Assert.AreEqual(BattleFigure3D.BakedRoot, BattleFigure3D.SecondRoot);
            var off = ReleaseFlags.Defaults(false); off.battle_skeletal = false;
            ReleaseFlags.SetSnapshotForTests(off);
            Assert.AreEqual(BattleFigure3D.BakedRoot, BattleFigure3D.FirstRoot); Assert.AreEqual(BattleFigure3D.ResourceRoot, BattleFigure3D.SecondRoot);
        }

        [Test]
        public void ACardWithNoRig_KeepsItsStaticBakedMesh_WithTheFlagOn()
        {
            var on = ReleaseFlags.Defaults(false); on.battle_skeletal = true;
            ReleaseFlags.SetSnapshotForTests(on);
            GameObject warrior = BattleFigure3D.LoadPrefab("warrior");
            Assert.NotNull(warrior, "the baked mesh is still found (the rigged folder has none for this card)");
            Assert.IsNull(warrior.GetComponentInChildren<Animator>(true), "a static mesh: no Animator, so the Phase-1 code motion stands");
        }

        [Test]
        public void ThePilotRig_WhenBuilt_IsUsedWithTheFlagOn_AndTheBakedMeshWithItOff()
        {
            GameObject rigged = Resources.Load<GameObject>(BattleFigure3D.ResourceRoot + "undead_pirate");
            if (rigged == null) Assert.Inconclusive("the pilot prefab is not built in this tree (BattleFigurePilotBuilder.BuildBatch)");
            Assert.NotNull(rigged.GetComponentInChildren<Animator>(true), "the pilot prefab has an Animator");
            var on = ReleaseFlags.Defaults(false); on.battle_skeletal = true;
            ReleaseFlags.SetSnapshotForTests(on);
            Assert.NotNull(BattleFigure3D.LoadPrefab("undead_pirate").GetComponentInChildren<Animator>(true), "ON: the rigged figure");
            var off = ReleaseFlags.Defaults(false); off.battle_skeletal = false;
            ReleaseFlags.SetSnapshotForTests(off);
            GameObject baked = BattleFigure3D.LoadPrefab("undead_pirate");
            Assert.NotNull(baked); Assert.IsNull(baked.GetComponentInChildren<Animator>(true), "OFF: the static baked mesh");
        }

        [Test]
        public void AFigureWithNoAnimator_IsANoOp_ForEveryCombatEvent()
        {
            var tile = new GameObject("tile", typeof(RectTransform)).GetComponent<RectTransform>();
            var holder = new GameObject("holder");
            try
            {
                var f = holder.AddComponent<BattleFigure3D>(); f.Model = new GameObject("model");
                Assert.IsFalse(f.HasSkeleton);
                Assert.DoesNotThrow(() => { f.SetFeatured(true); f.PlayAttack(); f.PlayHit(); f.PlayDie(); });
                Assert.DoesNotThrow(() => { BattleFigure3D.OnAttack(tile); BattleFigure3D.OnHit(tile); BattleFigure3D.OnDie(tile); }, "no live figure over the tile: nothing happens");
            }
            finally { Object.DestroyImmediate(holder.GetComponent<BattleFigure3D>().Model); Object.DestroyImmediate(holder); Object.DestroyImmediate(tile.gameObject); }
        }

        [Test]
        public void TheDeathDissolve_SetsTheMaterialProperty_AndAFigureOnAnotherShaderIsLeftAlone()
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotBuilding"); Assert.NotNull(sh, "the figure shader exists");
            var shared = new Material(sh);
            var holder = new GameObject("holder"); var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                model.GetComponent<Renderer>().sharedMaterial = shared;
                var f = holder.AddComponent<BattleFigure3D>(); f.Model = model;
                Assert.IsFalse(f.SetDissolve(0f, Color.red), "nothing to do at 0 before it ever started");
                Assert.IsTrue(f.SetDissolve(0.6f, Color.red));
                Assert.AreEqual(0.6f, model.GetComponent<Renderer>().sharedMaterial.GetFloat("_Dissolve"), 1e-4f, "the material took the value (in play mode these are the figure's own instances, never the shared asset)");
                model.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                Assert.IsFalse(f.SetDissolve(0.9f, Color.red), "a material without the property is skipped");
            }
            finally { Object.DestroyImmediate(model); Object.DestroyImmediate(holder); Object.DestroyImmediate(shared); }
        }

        [Test]
        public void ReducedMotion_NeverRunsAClip_AndOnlyTheFeaturedUnitsAnimate()
        {
            Assert.IsFalse(BattleFigureAnim.AnimatorShouldRun(true, true), "Reduced Motion: the Animator stays off");
            Assert.IsTrue(BattleFigureAnim.AnimatorShouldRun(true, false));
            Assert.IsFalse(BattleFigureAnim.AnimatorShouldRun(false, false), "BS-92: a unit that is not the featured attacker or target holds its pose");
        }
    }
}
