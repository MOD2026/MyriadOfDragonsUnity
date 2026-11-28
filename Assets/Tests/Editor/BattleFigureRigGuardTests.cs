using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-529: the cost guards of the skeletal figures and the fallback proof. A rigged prefab (Resources/BattleFigures/&lt;card&gt;.prefab) has at most MaxTriangles and no texture over 1024 (the project cap is NOT lifted); the four shared clips
    /// stay small; and with only a few cards rigged every other card still gets its static baked figure, with the old load order back when battle_skeletal is OFF.
    /// </summary>
    public class BattleFigureRigGuardTests
    {
        public const int MaxTriangles = 8000, MaxTexture = 1024;
        public const long MaxClipBytes = 2L * 1024 * 1024;
        public const float MaxIdleSeconds = 4.0f;

        /// <summary>Rigged prefabs known to be over budget. The pilot undead_pirate is 14,719 triangles (CR-524); CR-529 step 5 replaces it with the 4k rig from the AN package, and the entry is then removed (a second test fails when an entry is no longer needed).</summary>
        private static readonly HashSet<string> KnownOverBudget = new HashSet<string> { "undead_pirate" };

        [TearDown] public void Reset() { ReleaseFlags.SetOverrideForTests(null); }

        private static List<string> RiggedPrefabCards()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/BattleFigures" });
            return guids.Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == "Assets/Resources/BattleFigures")
                .Select(p => Path.GetFileNameWithoutExtension(p)).OrderBy(x => x, System.StringComparer.Ordinal).ToList();
        }

        [Test]
        public void EveryRiggedPrefab_IsWithinTheTriangleAndTextureBudget_OrIsAKnownException()
        {
            var problems = new List<string>();
            foreach (string card in RiggedPrefabCards())
            {
                if (KnownOverBudget.Contains(card)) continue;
                BattleFigureRigStats st = BattleFigureRigStats.Measure(card);
                if (st.Triangles > MaxTriangles) problems.Add(card + ": " + st.Triangles + " triangles (max " + MaxTriangles + ")");
                if (st.MaxTexture > MaxTexture) problems.Add(card + ": a " + st.MaxTexture + " px texture (max " + MaxTexture + ")");
            }
            CollectionAssert.IsEmpty(problems, "A rigged figure over budget costs 18 live figures too much: " + string.Join("; ", problems));
        }

        [Test]
        public void ARiggedPrefab_ListedAsKnownOverBudget_IsStillOverBudget_OtherwiseTheListedExceptionIsStale()
        {
            foreach (string card in KnownOverBudget)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(BattleFigureRiggedBuilder.PrefabPath(card)) == null) continue;      // not built in this tree: nothing to excuse
                BattleFigureRigStats st = BattleFigureRigStats.Measure(card);
                Assert.IsTrue(st.Triangles > MaxTriangles || st.MaxTexture > MaxTexture, card + " is now within budget (" + st.Triangles + " triangles, " + st.MaxTexture + " px): remove it from KnownOverBudget");
            }
        }

        [Test]
        public void TheFourSharedClips_AreSmall_AndTheIdleIsAShortLoop()
        {
            long total = 0; float idleSeconds = -1f; int found = 0;
            foreach (string file in BattleFigurePilotBuilder.SharedClipFiles)
            {
                string path = BattleFigureAnim.SourceFolder + file;
                if (AssetDatabase.LoadMainAssetAtPath(path) == null) Assert.Inconclusive(path + " is not in this tree");
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(o is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
                    total += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(c); found++;
                    if (c.name == BattleFigureAnim.StateIdle) idleSeconds = c.length;
                }
            }
            Assert.AreEqual(4, found, "Idle, Attack, Hit and Death");
            Assert.Less(total, MaxClipBytes, "the four clips together: " + (total / 1024f).ToString("0.0") + " KB");
            Assert.LessOrEqual(idleSeconds, MaxIdleSeconds + 0.05f, "the shared Idle is a 3-4 s loop (Mixamo's own is 9.9 s); run Myriad of Dragons > Battle figure > Find the idle loop point");
        }

        [Test]
        public void TheDropInRule_ReadsOnlyRiggedFiles_AndNeverTreatsABodyAsAClip()
        {
            Assert.AreEqual("ogre", BattleFigureAnim.CardIdOfRigged("Assets/BattleFigureSource/ogre_rigged.fbx"));
            Assert.AreEqual("cursed_soldier", BattleFigureAnim.CardIdOfRigged("Assets/BattleFigureSource/Cursed_Soldier_rigged.fbx"));
            Assert.IsNull(BattleFigureAnim.CardIdOfRigged("Assets/BattleFigureSource/pirate_idle.fbx"));
            Assert.IsNull(BattleFigureAnim.CardIdOfRigged("Assets/BattleFigureSource/_rigged.fbx"));
            foreach (string name in new[] { "cursed_soldier_rigged.fbx", "white_knight_rigged.fbx", "undead_soldier_rigged.fbx" })
                Assert.IsNull(BattleFigureAnim.RoleOf(name), name + " is a skinned body: no clip role (\"soldier\" contains die, \"white\" contains hit)");
            Assert.AreEqual(BattleFigureAnim.StateIdle, BattleFigureAnim.RoleOf("pirate_idle.fbx"), "the clip names still map");
        }

        [Test]
        public void TheLoopFinder_PicksThePoseThatMatchesTheFirstFrame()
        {
            var clip = new AnimationClip { frameRate = 30f };
            var curve = new AnimationCurve();
            for (int f = 0; f <= 300; f++) curve.AddKey(f / 30f, Mathf.Sin(f / 30f * 2f * Mathf.PI / 3.3f));
            clip.SetCurve("", typeof(Transform), "localPosition.x", curve);
            int end = BattleFigureLoopFinder.BestEndFrame(clip, 30f, 3f, 4f, out float error);
            Assert.AreEqual(99, end, 1, "one period of 3.3 s is frame 99");
            Assert.Less(error, 0.01f);
            Object.DestroyImmediate(clip);
        }

        // ---------------------------------------------------------------- the fallback

        private static List<string> BakedFigureCards() =>
            Resources.LoadAll<GameObject>("Baked3D/Figures").Select(g => g.name).Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToList();

        [Test]
        public void WithOnlyTheFewRiggedCards_EveryOtherCardStillBuildsItsStaticBakedFigure()
        {
            var on = ReleaseFlags.Defaults(false); on.battle_skeletal = true;
            ReleaseFlags.SetSnapshotForTests(on);
            HashSet<string> rigged = new HashSet<string>(RiggedPrefabCards());
            List<string> baked = BakedFigureCards();
            Assert.Greater(baked.Count, 40, "the baked figures are in the tree");
            var problems = new List<string>();
            foreach (string card in baked)
            {
                if (rigged.Contains(card)) continue;
                GameObject prefab = BattleFigure3D.LoadPrefab(card);
                if (prefab == null) { problems.Add(card + ": null"); continue; }
                if (prefab.GetComponentInChildren<Animator>(true) != null) problems.Add(card + ": has an Animator (it would stand in a T-pose)");
                if (prefab.GetComponentsInChildren<Renderer>(true).Length == 0) problems.Add(card + ": no renderer");
            }
            CollectionAssert.IsEmpty(problems, string.Join("; ", problems));
        }

        [Test]
        public void WithBattleSkeletalOff_TheOldLoadOrderIsBack_AndARiggedCardGetsItsBakedMesh()
        {
            var off = ReleaseFlags.Defaults(false); off.battle_skeletal = false;
            ReleaseFlags.SetSnapshotForTests(off);
            Assert.AreEqual(BattleFigure3D.BakedRoot, BattleFigure3D.FirstRoot);
            foreach (string card in RiggedPrefabCards())
            {
                GameObject prefab = BattleFigure3D.LoadPrefab(card);
                if (Resources.Load<GameObject>(BattleFigure3D.BakedRoot + card) == null) continue;      // a card with no baked mesh has only its rig
                Assert.NotNull(prefab, card);
                Assert.IsNull(prefab.GetComponentInChildren<Animator>(true), card + ": flag OFF = the static baked mesh");
            }
        }
    }
}
