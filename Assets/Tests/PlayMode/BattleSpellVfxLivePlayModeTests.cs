using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The live spell-effect path in a real Battle entered from Home: every catalog spell resolves its
    /// manifest family art (never the generic fallback), is drawn inside the clipped Battle VFX stage,
    /// centred on it, cleans itself up, and swaps to the static companion under Reduced Motion.
    /// Presentation only - no rule, timing, targeting, damage, reward or Save is asserted or changed.
    /// </summary>
    public class BattleSpellVfxLivePlayModeTests
    {
        private bool _reduceMotionBefore;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDSpellVfx_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            SpellVfxCatalog.ResetForTests();
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            BattleEntryPlayModeTests.DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && System.IO.Directory.Exists(_scratchSaveDir))
                System.IO.Directory.Delete(_scratchSaveDir, recursive: true);
            // Later PlayMode tests rely on the session bootstrap the loader made once; restore it.
            typeof(GameBootstrapLoader).GetMethod("Bootstrap", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }

        private static IEnumerator EnterBattle(System.Action<GameBootstrap> ready)
        {
            BattleEntryPlayModeTests.SaveProfile();
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            BattleEntryPlayModeTests.RealClick(GameObject.Find("Btn_Continue"), "the Continue button");
            yield return BattleEntryPlayModeTests.WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 60, "Home to be built");
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            yield return null;
            home.OnToBattleClickedForTests();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            yield return BattleEntryPlayModeTests.WaitUntil(() => bootstrap.BattleCanvasVisibleForTests, 60, "Battle to become visible");
            yield return null;
            yield return null;
            ready(bootstrap);
        }

        /// <summary>Real seconds, not frames: a batch-mode frame is milliseconds, the effects last most of a second.</summary>
        private static IEnumerator WaitRealtime(System.Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Timed out waiting for: " + what);
        }

        private static Image LastEffectImage(GameBootstrap bootstrap)
        {
            GameObject go = bootstrap.PresentationEffectObjectsForTests.LastOrDefault();
            return go != null ? go.GetComponent<Image>() : null;
        }

        /// <summary>One representative spell per approved family (the manifest row names the family).</summary>
        private static List<AvatarSpell> OnePerFamily(List<AvatarSpell> catalog)
        {
            return catalog.GroupBy(s => SpellVfxCatalog.Resolve(s, false).Family ?? "(none)").Select(g => g.First()).ToList();
        }

        [UnityTest]
        public IEnumerator EverySpell_ResolvesItsManifestFamily_LandsCentredInTheVfxStage_AndCleansUp()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = false;

            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            Assert.AreEqual(SpellVfxCatalog.ManifestSpellIds.Count, catalog.Count, "The manifest must cover the whole real spell catalog.");
            Transform stage = bootstrap.VfxStageForTests;
            Assert.IsNotNull(stage, "The clipped Battle VFX stage must exist in a live Battle.");

            foreach (AvatarSpell spell in catalog)
            {
                SpellVfxCatalog.Resolution expected = SpellVfxCatalog.Resolve(spell, false);
                Assert.AreEqual(SpellVfxCatalog.Tier.ManifestRow, expected.Tier, $"{spell.Id} must resolve its own manifest row, not a fallback.");
                Assert.IsNotNull(expected.Sprite, $"{spell.Id}: its family art must load.");

                int before = bootstrap.PresentationEffectCountForTests;
                bootstrap.PlayCastImpactForTests(spell, Lane.Front);
                Assert.AreEqual(before + 1, bootstrap.PresentationEffectCountForTests, $"{spell.Id}: a cast must draw exactly one effect.");

                Image effect = LastEffectImage(bootstrap);
                Assert.IsNotNull(effect, $"{spell.Id}: the effect image must exist.");
                Assert.AreSame(expected.Sprite, effect.sprite, $"{spell.Id}: the live effect must show the manifest family art.");
                Assert.IsFalse(effect.raycastTarget, $"{spell.Id}: an effect must never swallow a tap.");
                Assert.AreSame(stage, effect.transform.parent, $"{spell.Id}: the effect is drawn inside the clipped VFX stage.");
                Assert.AreEqual(Vector2.zero, ((RectTransform)effect.transform).anchoredPosition, $"{spell.Id}: the effect is centred on the target stage.");
                Assert.IsTrue(effect.gameObject.activeInHierarchy, $"{spell.Id}: the effect must be visible.");

                bootstrap.CancelPresentationEffectsForTests();
                Assert.AreEqual(0, bootstrap.PresentationEffectCountForTests, $"{spell.Id}: interrupting the presentation removes its effect.");
            }

            // Natural cleanup: one spell per approved family at once, then real time.
            List<AvatarSpell> reps = OnePerFamily(catalog);
            Assert.GreaterOrEqual(reps.Count, 10, "All ten approved families must be exercised.");
            foreach (AvatarSpell rep in reps) bootstrap.PlayCastImpactForTests(rep, Lane.Front);
            Assert.AreEqual(reps.Count, bootstrap.PresentationEffectCountForTests);
            yield return WaitRealtime(() => bootstrap.PresentationEffectCountForTests == 0, 4f, "every family effect to clean itself up");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_EverySpellShowsItsStaticCompanion_HoldsBriefly_ThenCleansUp()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = true;

            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            Transform stage = bootstrap.VfxStageForTests;
            foreach (AvatarSpell spell in catalog)
            {
                SpellVfxCatalog.Resolution expected = SpellVfxCatalog.Resolve(spell, true);
                Assert.AreEqual(SpellVfxCatalog.Tier.ManifestRow, expected.Tier, $"{spell.Id}: its reduced-motion row must resolve.");
                Assert.IsTrue(expected.AssetPath.EndsWith(SpellVfxCatalog.StaticSuffix), $"{spell.Id}: Reduced Motion uses the _Static asset ({expected.AssetPath}).");

                bootstrap.PlayCastImpactForTests(spell, Lane.Front);
                Image effect = LastEffectImage(bootstrap);
                Assert.IsNotNull(effect, $"{spell.Id}: Reduced Motion still shows the held marker.");
                Assert.AreSame(expected.Sprite, effect.sprite, $"{spell.Id}: the held marker is the static companion.");
                Assert.AreSame(stage, effect.transform.parent, $"{spell.Id}: the static marker stays inside the VFX stage.");
                bootstrap.CancelPresentationEffectsForTests();
            }

            // Held, non-animated, then gone.
            bootstrap.PlayCastImpactForTests(catalog[0], Lane.Front);
            Image held = LastEffectImage(bootstrap);
            Vector3 scaleAtStart = held.transform.localScale;
            yield return null;
            yield return null;
            Assert.AreEqual(scaleAtStart, held.transform.localScale, "Reduced Motion must not animate the marker.");
            yield return WaitRealtime(() => bootstrap.PresentationEffectCountForTests == 0, 4f, "the static marker to be removed after its hold");
        }

        [UnityTest]
        public IEnumerator UnresolvedSpell_FallsBackToGenericMagicImpact_InTheSameStage()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = false;

            Assert.AreEqual("Generic_Magic_Impact", SpellVfxCatalog.GenericFallbackBaseName);
            Sprite generic = Resources.Load<Sprite>(SpellVfxCatalog.VfxResourceRoot + SpellVfxCatalog.GenericFallbackBaseName);
            Assert.IsNotNull(generic, "Generic_Magic_Impact must be an imported Resources sprite.");

            // Every manifest row and family asset "fails to load": only the generic asset remains.
            SpellVfxCatalog.SetSpriteLoaderForTests(path => path == SpellVfxCatalog.VfxResourceRoot + SpellVfxCatalog.GenericFallbackBaseName ? generic : null);
            AvatarSpell spell = AvatarSpell.CreateCatalog()[0];
            Assert.AreEqual(SpellVfxCatalog.Tier.Generic, SpellVfxCatalog.Resolve(spell, false).Tier);

            bootstrap.PlayCastImpactForTests(spell, Lane.Front);
            Image effect = LastEffectImage(bootstrap);
            Assert.IsNotNull(effect, "A cast with no family art must still show something.");
            Assert.AreSame(generic, effect.sprite, "The fallback is Generic_Magic_Impact.");
            Assert.AreSame(bootstrap.VfxStageForTests, effect.transform.parent);
            bootstrap.CancelPresentationEffectsForTests();
        }

        [UnityTest]
        public IEnumerator RealCast_ThroughTheSpellRow_DrawsTheSpellsFamilyEffect_OnTheStage()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = false;

            bootstrap.AutoFormationForTests();
            yield return null;
            Button start = bootstrap.CanvasRaycasterForTests.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>() != null && b.GetComponentInChildren<Text>().text == bootstrap.PrimaryActionLabelForTests);
            Assert.IsNotNull(start, "Start Battle must be tappable.");
            BattleEntryPlayModeTests.RealClick(start.gameObject, "the Start Battle button");
            yield return null;
            Assert.AreEqual(BattlePhase.Combat, bootstrap.Battle.Phase);

            int casts = bootstrap.Battle.SpellCastLog.Count;
            int castIndex = -1;
            // Energy builds per tick (the same AdvanceCombatTick the combat loop calls); try the spell row
            // after each one until a real tap-then-target cast lands.
            for (int attempt = 0; attempt < 8 && castIndex < 0 && bootstrap.Battle.Phase == BattlePhase.Combat; attempt++)
            {
                for (int i = 0; i < bootstrap.SpellRailSlotCountForTests && castIndex < 0; i++)
                {
                    bootstrap.SpellTappedForTests(i);
                    if (bootstrap.ArmedSpellIndexForTests == i)
                    {
                        foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                        {
                            bootstrap.SpellTargetLanePressedForTests(lane);
                            if (bootstrap.Battle.SpellCastLog.Count > casts) break;
                            if (bootstrap.ArmedSpellIndexForTests != i) bootstrap.SpellTappedForTests(i);
                        }
                    }
                    if (bootstrap.Battle.SpellCastLog.Any(r => r.CastByPlayer)) castIndex = i;
                    yield return null;
                }
                if (castIndex < 0)
                {
                    bootstrap.Battle.AdvanceCombatTick();
                    bootstrap.RefreshAllForTests();
                }
            }
            Assert.GreaterOrEqual(castIndex, 0, "At least one Avatar spell must be castable through the real spell row.");

            SpellCastRecord record = bootstrap.Battle.SpellCastLog.Last(r => r.CastByPlayer);
            AvatarSpell cast = AvatarSpell.CreateCatalog().First(s => s.Name == record.SpellName);
            Sprite expectedSprite = SpellVfxCatalog.Resolve(cast, false).Sprite;
            Image effect = bootstrap.PresentationEffectObjectsForTests.Select(g => g.GetComponent<Image>()).FirstOrDefault(i => i != null && i.sprite == expectedSprite);
            Assert.IsNotNull(effect, "A real cast must draw the cast spell's own family art.");
            Assert.AreSame(bootstrap.VfxStageForTests, effect.transform.parent);
            yield return WaitRealtime(() => bootstrap.PresentationEffectCountForTests == 0, 4f, "the cast effect to clean itself up");
        }
    }
}
