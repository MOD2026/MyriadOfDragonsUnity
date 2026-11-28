using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// UI Beta Runtime_GapFill_0920: the finished Battle backdrop, the nine state atmosphere overlays
    /// and the ten spell-family VFX sprites (plus the Generic_Magic_Impact fallback). Presentation only:
    /// every layer is non-raycast and reads match state without writing it, so targeting, damage, Save,
    /// rewards, Economy and the frozen Battle contracts are unaffected (and not asserted here).
    /// </summary>
    public class BattleGapFillArtTests
    {
        private static readonly BattleAtmosphere[] AllStates = (BattleAtmosphere[])System.Enum.GetValues(typeof(BattleAtmosphere));

        private static readonly string[] Families =
        {
            "Fire_Explosion", "Area_Damage", "Lightning_Strike", "Heal_Ring", "Magic_Circle",
            "Shield_Bubble", "Cleanse_Dispel", "Mark_Silence", "Draw_Movement", "Firestorm_Impact",
        };

        // ---------- mapping coverage ----------

        [Test]
        public void NineStates_AreExactlyTheDocumentedCoverage()
        {
            CollectionAssert.AreEquivalent(new[]
            {
                "Formation", "Placement", "StartTransition", "AutoClash", "SpellTargeting",
                "SpellImpact", "Victory", "Defeat", "ReturnToEmpire",
            }, AllStates.Select(s => s.ToString()).ToList());
        }

        [Test]
        public void EverySpellFamilyVfx_Exists_At512x512_InBothMotionModes()
        {
            Assert.AreEqual(10, Families.Length);
            foreach (string family in Families)
            {
                foreach (string suffix in new[] { "", "_Static" })
                {
                    Sprite sprite = Resources.Load<Sprite>("UI/VFX/" + family + suffix);
                    Assert.IsNotNull(sprite, $"{family}{suffix} must exist.");
                    Assert.AreEqual(512, sprite.texture.width, $"{family}{suffix} finished art is 512 wide.");
                    Assert.AreEqual(512, sprite.texture.height, $"{family}{suffix} finished art is 512 tall.");
                }
            }
        }

        [Test]
        public void All36Spells_ResolveToTheirFamilyFinishedArt_InBothMotionModes()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            Assert.AreEqual(36, catalog.Count);
            foreach (AvatarSpell spell in catalog)
            {
                foreach (bool reduce in new[] { false, true })
                {
                    SpellVfxCatalog.Resolution resolution = SpellVfxCatalog.Resolve(spell, reduce);
                    Assert.AreEqual(SpellVfxCatalog.Tier.ManifestRow, resolution.Tier, $"{spell.Id}: finished family art comes straight from its manifest row.");
                    Assert.IsNotNull(resolution.Sprite, $"{spell.Id} (reduceMotion={reduce})");
                    Assert.AreEqual(512, resolution.Sprite.texture.width, $"{spell.Id}: the finished 512x512 art is what resolves.");
                    StringAssert.EndsWith(reduce ? "_Static" : string.Empty, resolution.AssetPath);
                    Assert.IsTrue(Families.Any(f => resolution.AssetPath == "UI/VFX/" + f + (reduce ? "_Static" : "")),
                        $"{spell.Id} resolved outside the ten documented families: {resolution.AssetPath}");
                }
            }
        }

        // ---------- generic fallback ----------

        [Test]
        public void GenericFallback_IsTheDocumentedGenericMagicImpact_AndItsAssetsExist()
        {
            Assert.AreEqual("Generic_Magic_Impact", SpellVfxCatalog.GenericFallbackBaseName);
            // 039145c3f removed the byte-identical Generic_Magic_Impact_Static: the normal-motion art must exist and Reduced Motion resolves to it (see UnknownSpell_FallsBackToTheGenericImpact)
            Sprite sprite = Resources.Load<Sprite>("UI/VFX/Generic_Magic_Impact");
            Assert.IsNotNull(sprite, "Generic_Magic_Impact must exist.");
            Assert.AreEqual(512, sprite.texture.width);
        }

        [Test]
        public void UnknownSpell_FallsBackToTheGenericImpact_NeverToNothing_InBothMotionModes()
        {
            try
            {
                SpellVfxCatalog.SetManifestJsonForTests("{\"spells\":[]}");
                // No manifest row, and the effect's family art is unavailable: only the generic remains.
                SpellVfxCatalog.SetSpriteLoaderForTests(path => path.Contains("Generic_Magic_Impact") ? Resources.Load<Sprite>(path) : null);
                foreach (bool reduce in new[] { false, true })
                {
                    SpellVfxCatalog.Resolution resolution = SpellVfxCatalog.Resolve(AvatarSpell.CreateCatalog()[0], reduce);

                    Assert.AreEqual(SpellVfxCatalog.Tier.Generic, resolution.Tier);
                    Assert.IsTrue(resolution.UsedFallback, "The fallback tier is reported, never passed off as bespoke art.");
                    bool hasOwnStatic = Resources.Load<Sprite>("UI/VFX/Generic_Magic_Impact_Static") != null;
                    Assert.AreEqual("UI/VFX/Generic_Magic_Impact" + (reduce && hasOwnStatic ? "_Static" : ""), resolution.AssetPath, "Reduced Motion uses its own static art when it ships, else the normal generic (CR-398)");
                    Assert.IsNotNull(resolution.Sprite);
                }
            }
            finally
            {
                SpellVfxCatalog.ResetForTests();
            }
        }

        // ---------- normal / reduced-motion selection ----------

        [Test]
        public void ArtPaths_FollowTheDocumentedNaming_NormalAndReducedMotion()
        {
            Assert.AreEqual("UI/Battle/Runtime/Battle_Foundation_Finished_Backdrop_1920x1080", BattleArtSet.BackdropPath(false));
            Assert.AreEqual(BattleArtSet.BackdropPath(false), BattleArtSet.BackdropPath(true));      // CR-293: the same file
            Assert.AreEqual("UI/Battle/States/Battle_Formation_Atmosphere_Overlay", BattleArtSet.AtmospherePath(BattleAtmosphere.Formation, false));
            Assert.AreEqual("UI/Battle/States/Battle_ReturnToEmpire_Atmosphere_Overlay_ReducedMotion_Static", BattleArtSet.AtmospherePath(BattleAtmosphere.ReturnToEmpire, true));
        }

        [Test]
        public void Backdrop_And_AllNineOverlays_Import_At1920x1080_InBothMotionModes_AndSelectTheirOwnVariant()
        {
            foreach (bool reduce in new[] { false, true })
            {
                Sprite backdrop = BattleArtSet.ResolveBackdrop(reduce, p => Resources.Load<Sprite>(p));
                Assert.IsNotNull(backdrop, $"Backdrop (reduceMotion={reduce})");
                // CR-521: MT-119 caps the imported texture (1024x576 in the build); the backdrop is stretched over the 1920x1080 canvas, so what is asserted is its on-screen shape and that it never exceeds the canvas, not the cap-dependent pixel count
                Assert.AreEqual(1920f / 1080f, (float)backdrop.texture.width / backdrop.texture.height, 0.01f, "backdrop 16:9");
                Assert.LessOrEqual(backdrop.texture.width, 1920); Assert.LessOrEqual(backdrop.texture.height, 1080);
                // 6caa9e674 (CR-293 batch 4): the Foundation backdrop's reduced-motion duplicate was removed; Reduced Motion resolves to the Normal file when no own variant ships
                bool ownVariant = backdrop.texture.name.EndsWith("_ReducedMotion");
                Assert.IsTrue(reduce || !ownVariant, "Normal motion never selects the reduced-motion backdrop.");
                if (reduce && !ownVariant) Assert.AreEqual(BattleArtSet.ResolveBackdrop(false, p => Resources.Load<Sprite>(p)).texture.name, backdrop.texture.name, "no reduced-motion file: the Normal backdrop stands in");

                foreach (BattleAtmosphere state in AllStates)
                {
                    Sprite overlay = BattleArtSet.ResolveAtmosphereSprite(state, reduce, p => Resources.Load<Sprite>(p));
                    Assert.IsNotNull(overlay, $"{state} (reduceMotion={reduce})");
                    Assert.AreEqual(1920f / 1080f, (float)overlay.texture.width / overlay.texture.height, 0.01f, $"{state} 16:9 (the texture is capped by MT-119, the overlay is stretched over the canvas)");
                    Assert.LessOrEqual(overlay.texture.width, 1920, $"{state} width"); Assert.LessOrEqual(overlay.texture.height, 1080, $"{state} height");
                    Assert.AreEqual(reduce, overlay.texture.name.EndsWith("_ReducedMotion_Static"), $"{state}: Reduced Motion selects the static sibling.");
                    Assert.AreEqual(overlay.rect.width * 0.5f, overlay.pivot.x, 0.01f, $"{state} pivot x (0.5)."); Assert.AreEqual(overlay.rect.height * 0.5f, overlay.pivot.y, 0.01f, $"{state} pivot y (0.5).");
                    // CR-522: MT-119 caps the texture, and Unity then scales the sprite pixels-per-unit so the sprite keeps its world size (1024 px at 53.3 PPU = 19.2 units): the on-screen size is what is asserted
                    Assert.AreEqual(19.2f, overlay.rect.width / overlay.pixelsPerUnit, 0.01f, $"{state} world width (1920 px at 100 PPU)"); Assert.AreEqual(10.8f, overlay.rect.height / overlay.pixelsPerUnit, 0.01f, $"{state} world height");
                }
            }
        }

        [Test]
        public void MissingVariant_DegradesToTheOtherVariantOfTheSameArt_ThenToNull()
        {
            Sprite marker = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);

            Assert.AreSame(marker, BattleArtSet.ResolveBackdrop(true, p => p == BattleArtSet.BackdropPath(false) ? marker : null),
                "Reduced backdrop missing -> the normal backdrop.");
            Assert.AreSame(marker, BattleArtSet.ResolveAtmosphereSprite(BattleAtmosphere.Victory, false,
                p => p == BattleArtSet.AtmospherePath(BattleAtmosphere.Victory, true) ? marker : null),
                "Normal overlay missing -> its static sibling.");
            Assert.IsNull(BattleArtSet.ResolveBackdrop(false, _ => null));
            Assert.IsNull(BattleArtSet.ResolveAtmosphereSprite(BattleAtmosphere.Defeat, true, _ => null), "Nothing available -> no layer.");
        }

        // ---------- pure state resolver ----------

        [Test]
        public void ResolveAtmosphere_FollowsTheDocumentedStates_WithTheDocumentedPriority()
        {
            BattleAtmosphere Resolve(BattlePhase phase, bool won = false, int placed = 0, int tick = 0, bool armed = false, bool cast = false, bool returning = false) =>
                BattleArtSet.ResolveAtmosphere(phase, won, placed, tick, armed, cast, returning);

            Assert.AreEqual(BattleAtmosphere.Formation, Resolve(BattlePhase.Formation));
            Assert.AreEqual(BattleAtmosphere.Placement, Resolve(BattlePhase.Formation, placed: 2));
            Assert.AreEqual(BattleAtmosphere.StartTransition, Resolve(BattlePhase.Combat, tick: 0));
            Assert.AreEqual(BattleAtmosphere.AutoClash, Resolve(BattlePhase.Combat, tick: 3));
            Assert.AreEqual(BattleAtmosphere.SpellTargeting, Resolve(BattlePhase.Combat, tick: 3, armed: true));
            Assert.AreEqual(BattleAtmosphere.SpellImpact, Resolve(BattlePhase.Combat, tick: 3, cast: true));
            Assert.AreEqual(BattleAtmosphere.SpellTargeting, Resolve(BattlePhase.Combat, tick: 3, armed: true, cast: true), "An armed spell outranks a finished cast.");
            Assert.AreEqual(BattleAtmosphere.Victory, Resolve(BattlePhase.Resolved, won: true));
            Assert.AreEqual(BattleAtmosphere.Defeat, Resolve(BattlePhase.Resolved, won: false));
            Assert.AreEqual(BattleAtmosphere.ReturnToEmpire, Resolve(BattlePhase.Resolved, won: true, returning: true), "Leaving to Empire outranks everything.");
            Assert.AreEqual(BattleAtmosphere.ReturnToEmpire, Resolve(BattlePhase.Formation, returning: true));
        }

        // ---------- runtime binding ----------

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGapFillArt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            SpellVfxCatalog.ResetForTests();
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate))
                        _spawned.Add(candidate);
                }
            }
            return bootstrap;
        }

        private static void SaveValidDeckForNormalMatch()
        {
            var databaseGo = new GameObject("GapFillArt_CardDatabase");
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance;

            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize).ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: enough real cards for a full deck.");

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: persist the confirmed deck.");
            SaveSystem.ResetCurrentProfileForTests();
            Object.DestroyImmediate(databaseGo);
        }

        private static string TextureNameOf(Image image) => image.enabled && image.sprite != null ? image.sprite.texture.name : null;

        [Test]
        public void LayerOrder_FoundationIsBottom_AtmosphereSitsAboveTheBackdrop_AndBelowEveryPanel()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_Layers");
            RectTransform root = bootstrap.BattlePresentationRootForTests;
            Transform foundation = bootstrap.FoundationBackdropForTests.transform;
            Transform atmosphere = bootstrap.StateAtmosphereForTests.transform;
            Transform background = root.Find("Background");
            Assert.IsNotNull(background, "Setup: the existing arena / launch backdrop is unchanged.");

            Assert.AreEqual(0, foundation.GetSiblingIndex(), "The finished backdrop is the bottom layer.");
            Assert.Less(foundation.GetSiblingIndex(), background.GetSiblingIndex(), "Foundation below the existing backdrop.");
            Assert.Greater(atmosphere.GetSiblingIndex(), background.GetSiblingIndex(), "The overlay sits above the backdrop...");
            foreach (string panel in new[] { "TopHud", "ActivityRail", "SpellRail", "PrimaryActionPanel" })
            {
                Transform region = root.Find(panel);
                Assert.IsNotNull(region, $"Setup: {panel} exists.");
                Assert.Less(atmosphere.GetSiblingIndex(), region.GetSiblingIndex(), $"...and below {panel}, so it can never cover it.");
            }
        }

        [Test]
        public void Foundation_IsFallbackOnly_NotDrawnWhileTheOwnerApprovedBackdropLoads()
        {
            foreach (bool reduce in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduce;
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_FallbackOnly_" + reduce);

                Assert.IsFalse(bootstrap.FoundationFallbackActiveForTests, "The approved arena / launch backdrop loads in the test project.");
                Assert.IsFalse(bootstrap.FoundationBackdropForTests.enabled, "So the Foundation backdrop must not draw (no full-screen overdraw).");
                Assert.IsNull(bootstrap.FoundationBackdropForTests.sprite, "...and must not even hold a sprite.");

                Image primary = bootstrap.BattlePresentationRootForTests.Find("Background").GetComponent<Image>();
                Assert.AreNotEqual(Color.clear, primary.color, "The approved backdrop stays the visible one (its contract is unchanged).");
            }
        }

        [Test]
        public void Foundation_TakesOver_OnlyWhenThePrimaryBackdropIsMissing_AndFollowsReducedMotion()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_FallbackTakeover");

            MotionPolicy.ReduceMotion = false;
            bootstrap.SetFoundationFallbackActiveForTests(true);
            Assert.IsTrue(bootstrap.FoundationBackdropForTests.enabled, "Fallback active -> Foundation draws.");
            StringAssert.DoesNotContain("ReducedMotion", TextureNameOf(bootstrap.FoundationBackdropForTests));

            MotionPolicy.ReduceMotion = true;
            bootstrap.RefreshBattleArtForTests();
            Assert.IsNotNull(bootstrap.FoundationBackdropForTests.sprite, "Reduced Motion still draws a backdrop (CR-293 batch 4: the Normal file stands in for the removed duplicate)");
            Assert.IsFalse(bootstrap.FoundationBackdropForTests.raycastTarget, "Still non-raycast while acting as the fallback.");

            bootstrap.SetFoundationFallbackActiveForTests(false);
            Assert.IsFalse(bootstrap.FoundationBackdropForTests.enabled, "Fallback cleared -> Foundation stops drawing.");
        }

        [Test]
        public void RaycastOwnership_BackdropAndOverlay_AreNonRaycast_AndNotInteractive()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_Raycast");

            foreach (Image layer in new[] { bootstrap.FoundationBackdropForTests, bootstrap.StateAtmosphereForTests })
            {
                Assert.IsFalse(layer.raycastTarget, $"{layer.name} must never take input.");
                Assert.IsNull(layer.GetComponent<Selectable>(), $"{layer.name} must not be a control.");
                Assert.IsNull(layer.GetComponent<Button>());
            }

            // Every state / motion mode still leaves both layers non-raycast (the sprite changes, the ownership does not).
            foreach (bool reduce in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduce;
                bootstrap.RefreshBattleArtForTests();
                Assert.IsFalse(bootstrap.FoundationBackdropForTests.raycastTarget);
                Assert.IsFalse(bootstrap.StateAtmosphereForTests.raycastTarget);
            }
        }

        [Test]
        public void ReducedMotion_SwapsBothLayersToTheStaticVariants_Immediately()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_ReducedSwap");
            // The Foundation backdrop is fallback-only, so make it the active fallback for this check.
            bootstrap.SetFoundationFallbackActiveForTests(true);
            MotionPolicy.ReduceMotion = false;
            bootstrap.RefreshBattleArtForTests();
            StringAssert.DoesNotContain("ReducedMotion", TextureNameOf(bootstrap.FoundationBackdropForTests));
            StringAssert.DoesNotContain("ReducedMotion", TextureNameOf(bootstrap.StateAtmosphereForTests));

            MotionPolicy.ReduceMotion = true;
            bootstrap.RefreshBattleArtForTests();

            Assert.IsNotNull(bootstrap.FoundationBackdropForTests.sprite, "the Foundation backdrop still draws under Reduced Motion (CR-293 batch 4: the Normal file stands in)");
            StringAssert.Contains("ReducedMotion_Static", TextureNameOf(bootstrap.StateAtmosphereForTests));
            Assert.AreEqual(BattleAtmosphere.Formation, bootstrap.CurrentAtmosphereForTests, "Same semantic state under Reduced Motion.");
        }

        [Test]
        public void Lifecycle_StateFollowsTheMatch_EndToEnd_AndACleanRestartReturnsToFormation()
        {
            MotionPolicy.ReduceMotion = false;
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_Lifecycle");
            BattleController controller = bootstrap.Battle;

            Assert.AreEqual(BattleAtmosphere.Formation, bootstrap.CurrentAtmosphereForTests, "An empty formation.");

            bootstrap.AutoFormationForTests();
            Assert.AreEqual(BattleAtmosphere.Placement, bootstrap.CurrentAtmosphereForTests, "Cards placed.");

            bootstrap.StartBattleForTests();
            Assert.AreEqual(BattlePhase.Combat, controller.Phase, "Setup: Combat.");
            Assert.AreEqual(BattleAtmosphere.StartTransition, bootstrap.CurrentAtmosphereForTests, "Start transition on the first tick.");

            controller.AdvanceCombatTick();
            bootstrap.RefreshBattleArtForTests();
            if (controller.Phase == BattlePhase.Combat)
                Assert.AreEqual(BattleAtmosphere.AutoClash, bootstrap.CurrentAtmosphereForTests, "Automatic clash once ticks run.");

            // finish the fight as a player win
            controller.EnemyState.AvatarHealth = 1;
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
                controller.AdvanceCombatTick();
            Assert.AreEqual(BattlePhase.Resolved, controller.Phase, "Setup: resolved.");
            Assert.AreEqual(BattleAtmosphere.Victory, bootstrap.CurrentAtmosphereForTests, "Victory overlay.");

            // Replay: back to a clean Formation, with exactly the same two layers (no stacking).
            bootstrap.PlayAgainForTests();
            Assert.AreEqual(BattleAtmosphere.Formation, bootstrap.CurrentAtmosphereForTests, "A restart returns to the Formation overlay.");
            Assert.AreEqual(1, bootstrap.BattlePresentationRootForTests.Cast<Transform>().Count(t => t.name == "StateAtmosphere"), "No overlay stacking.");
            Assert.AreEqual(1, bootstrap.BattlePresentationRootForTests.Cast<Transform>().Count(t => t.name == "FoundationBackdrop"), "No backdrop stacking.");
        }

        [Test]
        public void Lifecycle_Defeat_ThenReturnToEmpire_ShowsTheReturnOverlay_AndAnyNewMatchClearsIt()
        {
            MotionPolicy.ReduceMotion = false;
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_Return");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            BattleController controller = bootstrap.Battle;
            controller.PlayerState.AvatarHealth = 1;
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
                controller.AdvanceCombatTick();
            Assert.AreEqual(BattleAtmosphere.Defeat, bootstrap.CurrentAtmosphereForTests, "Defeat overlay.");

            bootstrap.ReturnToCityForTests();
            Assert.AreEqual(BattleAtmosphere.ReturnToEmpire, bootstrap.CurrentAtmosphereForTests, "Return to Empire overlay for the hand-off.");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "No residual Battle canvas.");

            bootstrap.SetBattleCanvasVisible(true); // a new Battle entry rebuilds a fresh match
            Assert.AreNotEqual(BattleAtmosphere.ReturnToEmpire, bootstrap.CurrentAtmosphereForTests, "A new match clears the returning state.");
            Assert.AreEqual(BattleAtmosphere.Formation, bootstrap.CurrentAtmosphereForTests);
        }

        [Test]
        public void ArtRefresh_ReadsMatchState_NeverWritesIt_SoTargetingAndDamageAreUnaffected()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("GapFill_NoCombatEffect");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            BattleController controller = bootstrap.Battle;
            int playerHealth = controller.PlayerState.AvatarHealth;
            int enemyHealth = controller.EnemyState.AvatarHealth;
            int tick = controller.TickCount;
            int energy = controller.Energy;
            int casts = controller.SpellCastLog.Count;

            foreach (bool reduce in new[] { false, true, false })
            {
                MotionPolicy.ReduceMotion = reduce;
                bootstrap.RefreshBattleArtForTests();
            }

            Assert.AreEqual(playerHealth, controller.PlayerState.AvatarHealth);
            Assert.AreEqual(enemyHealth, controller.EnemyState.AvatarHealth);
            Assert.AreEqual(tick, controller.TickCount);
            Assert.AreEqual(energy, controller.Energy);
            Assert.AreEqual(casts, controller.SpellCastLog.Count);
            Assert.AreEqual(BattlePhase.Combat, controller.Phase);
        }
    }
}
