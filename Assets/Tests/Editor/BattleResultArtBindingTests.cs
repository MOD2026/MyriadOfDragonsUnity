using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// IMPL-BATTLE-RESULT-BINDING-001. Proves BuildResultOverlay's ResultPanel actually loads the
    /// approved Battle reveal chrome from UI/Battle/Runtime/BattleRevealChrome_Approved, rather than
    /// just asserting the overlay appears (ResultOverlayOutcomeCoverageTests already covers CTA/
    /// outcome behavior and is untouched here). Same StartApprovedTutorialBattle/AutoFormation-
    /// ForTests setup pattern already established in that file.
    /// </summary>
    public class BattleResultArtBindingTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDBattleResultArt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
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
            var databaseGo = new GameObject("BattleResultArt_CardDatabase");
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance;

            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;

            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize)
                .ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a full-size deck.");

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the production save path must persist the confirmed deck.");
            SaveSystem.ResetCurrentProfileForTests();

            Object.DestroyImmediate(databaseGo);
        }

        private static void ResolveCombat(Battle.BattleController controller)
        {
            int ticksRun = 0;
            while (controller.Phase == Battle.BattlePhase.Combat)
            {
                controller.AdvanceCombatTick();
                ticksRun++;
                Assert.LessOrEqual(ticksRun, Battle.BattleController.MaxCombatTicks,
                    "STATE UNREACHED: the forced outcome did not resolve within the existing combat tick cap.");
            }
            Assert.AreEqual(Battle.BattlePhase.Resolved, controller.Phase, "STATE UNREACHED: match did not reach Resolved.");
        }

        private GameBootstrap ResolveNormalMatch(string hostName, bool playerWins)
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap(hostName);
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            Battle.BattleController controller = bootstrap.Battle;
            Assert.AreEqual(Battle.BattlePhase.Combat, controller.Phase, "Setup: expected Combat before forcing an outcome.");

            if (playerWins) controller.EnemyState.AvatarHealth = 1;
            else controller.PlayerState.AvatarHealth = 1;

            ResolveCombat(controller);
            return bootstrap;
        }

        [Test]
        public void ResultOverlay_BindsTheApprovedRevealChrome_NotTheProceduralFallback()
        {
            GameBootstrap bootstrap = ResolveNormalMatch("ResultArt_Bound", playerWins: true);
            Assert.IsTrue(bootstrap.ResultOverlayActiveForTests, "Setup: overlay must be showing to check its bound art.");

            Sprite bound = bootstrap.ResultPanelSpriteForTests;
            Sprite approved = Resources.Load<Sprite>("UI/Battle/Runtime/BattleRevealChrome_Approved");

            Assert.IsNotNull(approved,
                "Setup: the approved reveal chrome must exist on the Resources path this test and BuildResultOverlay load from.");
            Assert.AreSame(approved, bound,
                "ResultPanel must display the approved reveal chrome, not the procedural Popup_Frame fallback.");
        }

        [Test]
        public void ResultOverlay_ApprovedAsset_IsUnslicedSimpleImage_NotTiledAsABorder()
        {
            // battle_result_v2 is a full illustrated scene (registry: 1672x941), not a 9-slice
            // border like Popup_Frame - it must render as a single stretched image, not repeat/
            // tile at its border regions the way CreateRoundedPanel's default art does.
            GameBootstrap bootstrap = ResolveNormalMatch("ResultArt_Unsliced", playerWins: true);

            GameObject canvasObj = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasObj, "Setup: the battle canvas must exist.");
            Transform panelTransform = canvasObj.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "ResultPanel");
            Assert.IsNotNull(panelTransform, "STATE UNREACHED: could not locate ResultPanel in the real hierarchy.");

            Image panelImage = panelTransform.GetComponent<Image>();
            Assert.IsNotNull(panelImage);
            Assert.AreEqual(Image.Type.Simple, panelImage.type,
                "The approved result art is a full scene, not a tileable border - it must use Image.Type.Simple.");
            Assert.AreEqual(Color.white, panelImage.color,
                "The approved art must render at full white tint, matching every other RevampV2Approved binding.");
        }

        [Test]
        public void DefeatResult_CampaignMapAction_BindsTheMapPinEmblem()
        {
            GameBootstrap bootstrap = ResolveNormalMatch("ResultArt_MapPin", playerWins: false);
            Sprite expected = Resources.Load<Sprite>("UI/Result3DV1/pieces/Emblem_MapPin");
            Assert.IsNotNull(expected, "Setup: Result3DV1 Emblem_MapPin must exist.");
            Assert.AreSame(expected, bootstrap.CampaignMapResultIconForTests,
                "Campaign Map result action must display the approved map-pin emblem.");
        }

        [Test]
        public void ResultOverlay_ApprovedVictoryArt_IsNeverShownForDefeat()
        {
            // The approved asset bakes a VICTORY title and its own button plates: showing it under
            // Defeat text was a real defect. Defeat must use a different (neutral) sprite, and
            // only the win may show the approved one.
            GameBootstrap victory = ResolveNormalMatch("ResultArt_Victory", playerWins: true);
            GameBootstrap defeat = ResolveNormalMatch("ResultArt_Defeat", playerWins: false);

            Assert.IsNotNull(victory.ResultPanelSpriteForTests);
            Assert.AreNotSame(victory.ResultPanelSpriteForTests, defeat.ResultPanelSpriteForTests,
                "Defeat must never bind the baked Victory art.");
        }

        [Test]
        public void ResultOverlay_MutualKnockout_ShowsDefeatFrame_WithExactlyOneVisiblePairOfActions()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("ResultArt_MutualKO");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            Battle.BattleController controller = bootstrap.Battle;
            controller.EnemyState.AvatarHealth = 1;
            controller.PlayerState.AvatarHealth = 1;
            ResolveCombat(controller);

            Sprite approved = Resources.Load<Sprite>("UI/RevampV2Approved/BattleResult/battle_result_v2");
            Assert.AreNotSame(approved, bootstrap.ResultPanelSpriteForTests, "A non-victory must never show the baked Victory art.");
            Assert.IsFalse(bootstrap.CampaignGuidanceReadyForRewardReturn);
            Assert.IsTrue(bootstrap.ResultOverlayActiveForTests);
            Assert.IsTrue(bootstrap.PlayAgainButtonActiveForTests);
            Assert.IsTrue(bootstrap.ReturnToCityButtonActiveForTests);
        }

        [Test]
        public void SelectedHandCard_StaysLifted_UntilDeselected()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("SelectedLift");
            Card card = bootstrap.Battle.PlayerState.Hand
                .First(c => c.ResourceCost <= bootstrap.Battle.PlayerState.Resource);
            Assert.AreEqual(1f, bootstrap.HandCardScaleForTests(card), 0.001f);
            bootstrap.HandCardPressedForTests(card);
            Assert.AreEqual(GameBootstrap.SelectedCardLiftScale, bootstrap.HandCardScaleForTests(card), 0.001f,
                "A selected card must stay visibly lifted, not only pop once.");
            bootstrap.HandCardPressedForTests(card);
            Assert.AreEqual(1f, bootstrap.HandCardScaleForTests(card), 0.001f);
        }

        [Test]
        public void ResultShellAndArt_AreNonRaycast_ActionsRemainRaycast()
        {
            GameBootstrap bootstrap = ResolveNormalMatch("ResultRaycast", playerWins: true);
            GameObject canvasObj = GameObject.Find("Canvas");
            Transform panel = canvasObj.GetComponentsInChildren<Transform>(true).First(t => t.name == "ResultPanel");
            Assert.IsFalse(panel.GetComponent<Image>().raycastTarget, "Result shell/art must never raycast.");
            Transform cover = panel.Find("BakedPlateCover");
            if (cover != null) Assert.IsFalse(cover.GetComponent<Image>().raycastTarget);
            if (bootstrap.LevelUpGateShowingForTests)
            {
                // CR-499: a win that raised the Avatar level shows the Victory first with one CONTINUE in place of the action buttons; the level-up popup opens from it and the buttons return when the popup closes.
                Assert.IsFalse(bootstrap.PlayAgainButtonActiveForTests || bootstrap.ReturnToCityButtonActiveForTests, "While the level-up is pending only CONTINUE is offered.");
                bootstrap.PressLevelUpGateForTests();
                Transform popup = canvasObj.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == MyriadOfDragons.UI.LevelProgress.PopupName);
                Assert.IsNotNull(popup, "CONTINUE opens the level-up popup.");
                popup.Find("ContinueButton").GetComponent<Button>().onClick.Invoke();
            }
            Assert.IsTrue(bootstrap.PlayAgainButtonActiveForTests && bootstrap.ReturnToCityButtonActiveForTests);
            Assert.IsTrue(bootstrap.PlayAgainButtonRectForTests.GetComponent<Image>().raycastTarget, "Action buttons must raycast.");
        }

        [Test]
        public void CombatTick_ThatReducesUnitHealth_ShowsFloatingDamageNumbers()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("DamageNumbers");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            Battle.BattleController controller = bootstrap.Battle;
            bool shown = false;
            for (int i = 0; i < Battle.BattleController.MaxCombatTicks && controller.Phase == Battle.BattlePhase.Combat; i++)
            {
                bootstrap.CancelPresentationEffectsForTests();
                bootstrap.AdvanceTickWithFeedbackForTests();
                var texts = GameObject.Find("Canvas").GetComponentsInChildren<Text>(true)
                    .Where(t => t.gameObject.name == "Text" || true)
                    .Any(t => t.transform.parent != null && t.transform.parent.name == "FloatingText"
                        && t.fontSize >= 30 && t.text.StartsWith("-"));
                if (texts) { shown = true; break; }
            }
            Assert.IsTrue(shown, "A tick where units lose health must show a large '-N' number over the affected lane.");
        }

        [Test]
        public void PlayerSideEffectsAndDamageNumbers_AnchorToTheLaneRow_AndCleanUpBetweenTicks()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("EffectAnchors");
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            Battle.BattleController controller = bootstrap.Battle;
            bool sawPlayerNumber = false, sawPlayerEffect = false;
            for (int i = 0; i < Battle.BattleController.MaxCombatTicks && controller.Phase == Battle.BattlePhase.Combat; i++)
            {
                bootstrap.CancelPresentationEffectsForTests();
                Assert.AreEqual(0, bootstrap.PresentationObjectCountForTests, "Cancelling presentation must leave no stale effect or number behind.");
                bootstrap.AdvanceTickWithFeedbackForTests();
                foreach (Transform t in GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true))
                {
                    if (t.parent == null || !t.parent.name.StartsWith("BoardRow_Player_")) continue;
                    if (t.name == "FloatingText") sawPlayerNumber = true;
                    if (t.name == "Effect")
                    {
                        sawPlayerEffect = true;
                        Assert.IsFalse(t.GetComponent<Image>().raycastTarget, "Lane impact effects never take input.");
                    }
                }
                if (sawPlayerNumber && sawPlayerEffect) break;
            }
            Assert.IsTrue(sawPlayerNumber, "Player-side damage numbers must sit on the visible lane row, not a collapsed slot container.");
            Assert.IsTrue(sawPlayerEffect, "Player-side lane impact effects must sit on the visible lane row.");
        }

        private GameBootstrap ArmedSpellBootstrap(string host, out int armedIndex)
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap(host);
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            armedIndex = -1;
            for (int tick = 0; tick < Battle.BattleController.MaxCombatTicks && armedIndex < 0
                 && bootstrap.Battle.Phase == Battle.BattlePhase.Combat; tick++)
            {
                var book = bootstrap.Battle.Spellbook;
                for (int i = 0; i < book.Count; i++)
                {
                    bootstrap.SpellTappedForTests(i);
                    if (bootstrap.ArmedSpellIndexForTests == i) { armedIndex = i; break; }
                }
                if (armedIndex < 0) bootstrap.AdvanceTickWithFeedbackForTests(); // energy/cooldowns accrue per tick
            }
            return bootstrap;
        }

        [Test]
        public void ArmingASpell_ShowsItsFamilyGraphicInTheVfxStage_UntilCancelled()
        {
            GameBootstrap bootstrap = ArmedSpellBootstrap("ArmPreview", out int index);
            if (index < 0) Assert.Inconclusive("No lane-targeted spell was armable at combat start in this fixture.");
            GameObject preview = bootstrap.SpellArmPreviewForTests;
            Assert.IsNotNull(preview, "Arming a spell must show a preview graphic.");
            Assert.AreSame(bootstrap.VfxStageForTests, preview.transform.parent, "The preview lives in the clipped VFX stage.");
            foreach (Graphic g in preview.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(g.raycastTarget, "The preview never takes input.");
            Sprite expected = UI.SpellVfxCatalog.ResolveSprite(bootstrap.Battle.Spellbook[index], false);
            Assert.AreSame(expected, preview.GetComponentInChildren<Image>().sprite, "The preview uses the approved family asset.");
            bootstrap.CancelSpellTargetingForTests();
            Assert.IsNull(bootstrap.SpellArmPreviewForTests, "Cancelling removes the preview.");
        }

        [Test]
        public void ArmedSpellPreview_UnderReducedMotion_UsesTheStaticVariant()
        {
            bool previous = UI.MotionPolicy.ReduceMotion;
            UI.MotionPolicy.ReduceMotion = true;
            try
            {
                GameBootstrap bootstrap = ArmedSpellBootstrap("ArmPreviewReduced", out int index);
                if (index < 0) Assert.Inconclusive("No lane-targeted spell was armable at combat start in this fixture.");
                Sprite expected = UI.SpellVfxCatalog.ResolveSprite(bootstrap.Battle.Spellbook[index], true);
                Assert.AreSame(expected, bootstrap.SpellArmPreviewForTests.GetComponentInChildren<Image>().sprite);
            }
            finally { UI.MotionPolicy.ReduceMotion = previous; }
        }

        [Test]
        public void ReducedMotionClashCue_DrawsNoEffectSprite_ByDesign_AndTheLaneRowStillExists()
        {
            bool previous = UI.MotionPolicy.ReduceMotion;
            UI.MotionPolicy.ReduceMotion = true;
            try
            {
                SaveValidDeckForNormalMatch();
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("ReducedMarker");
                bootstrap.CancelPresentationEffectsForTests();
                bootstrap.PlayClashCueForTests(Combat.ClashCue.Hit, Battle.Lane.Front, false, false);
                Transform effect = GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == "Effect" && t.parent != null && t.parent.name == "BoardRow_Player_Front");
                // CR-177 step 6b (CC13): Reduced Motion draws NO effect sprite (not a static hold); the cue's information is the lane row and the numbers, not an animated or held marker.
                Assert.IsNull(effect, "Under Reduced Motion a clash cue must not leave an Effect sprite on the lane row.");
                Assert.IsNotNull(GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BoardRow_Player_Front"), "The visible lane row the cue would have used is still there.");
            }
            finally { UI.MotionPolicy.ReduceMotion = previous; }
        }

        [Test]
        public void SpellArmPreview_PulsesInNormalMotion_HoldsSteadyUnderReducedMotion()
        {
            GameBootstrap bootstrap = ArmedSpellBootstrap("ArmPreviewPulse", out int index);
            if (index < 0) Assert.Fail("Setup: no lane-targeted spell became armable within the combat tick cap.");
            GameObject preview = bootstrap.SpellArmPreviewForTests;
            bool previous = UI.MotionPolicy.ReduceMotion;
            try
            {
                UI.MotionPolicy.ReduceMotion = false;
                bootstrap.ApplyTargetPulseForTests(1f);
                Assert.Greater(preview.transform.localScale.x, 1.02f, "The armed preview swells with the pulse.");
                bootstrap.ApplyTargetPulseForTests(0f);
                Assert.AreEqual(1f, preview.transform.localScale.x, 0.001f);
                UI.MotionPolicy.ReduceMotion = true;
                bootstrap.ApplyTargetPulseForTests(1f);
                Assert.AreEqual(1f, preview.transform.localScale.x, 0.001f, "Reduced Motion holds the preview at rest size.");
            }
            finally { UI.MotionPolicy.ReduceMotion = previous; }
        }

        [Test]
        public void SpellArmPreview_IsPinnedToTheStageEdge_AndRemovedByPresentationReset()
        {
            GameBootstrap bootstrap = ArmedSpellBootstrap("ArmPreviewReset", out int index);
            if (index < 0) Assert.Fail("Setup: no lane-targeted spell became armable within the combat tick cap.");
            GameObject preview = bootstrap.SpellArmPreviewForTests;
            var rect = (RectTransform)preview.transform;
            Assert.Less(rect.anchoredPosition.x, 0f, "Pinned inside the stage's right edge (nearest the spell rail).");
            Assert.AreEqual(1f, rect.anchorMin.x, 0.001f);
            Assert.AreEqual(1f, rect.anchorMax.x, 0.001f);
            bootstrap.ResetBattlePresentationStateForTests();
            Assert.IsNull(bootstrap.SpellArmPreviewForTests, "A presentation reset (retry/replay/return) must remove a live preview.");
        }

        [Test]
        public void BoardCards_UseTheSharedCardFace_WithCostAttackHealthNumeralsAt22px()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("StatBand");
            var state = bootstrap.Battle.PlayerState;
            foreach (Battle.Lane placeLane in new[] { Battle.Lane.Front, Battle.Lane.Middle, Battle.Lane.Back })
            {
                Cards.Card pick = state.Hand.FirstOrDefault(c => c.ResourceCost <= state.Resource && state.Lanes[placeLane].HasRoomFor(c));
                if (pick == null) continue;
                bootstrap.HandCardPressedForTests(pick);
                bootstrap.LanePressedForTests(placeLane);
            }
            int cards = 0;
            foreach (Transform cell in GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true))
            {
                if (!cell.name.StartsWith("Mini_")) continue;
                Assert.IsNotNull(cell.Find("SlotTileBase"), "The slot's kit tile stays visible under a placed card.");
                // CR-97 / CR-177 E3: a unit that has a figure (every card with a Figures3D render) stands on the board as that figure (Tile/FeetPin/Standee); only a card without one uses the shared CardTileView face.
                Transform face = cell.Find("Tile/CardTile");
                if (face == null)
                {
                    Assert.IsNotNull(cell.Find("Tile/FeetPin"), "A deployed card is either the shared CardTileView face (Deck Builder / Collection) or its standing figure.");
                    cards++; continue;
                }
                foreach (string layer in new[] { "CardPortrait", "CardFrame" }) Assert.IsNotNull(face.Find(layer), layer);
                foreach (string stat in new[] { "Cost", "AtkStat", "HpStat" })
                {
                    Text t = face.Find(stat).GetComponent<Text>();
                    Assert.IsFalse(t.raycastTarget);
                    Assert.GreaterOrEqual(t.fontSize, 22, $"{stat} is at least 22 px.");
                    Assert.IsTrue(int.TryParse(t.text, out _), $"{stat} shows its numeric value.");
                }
                cards++;
            }
            Assert.Greater(cards, 0, "Setup: at least one card must deploy through the production select-then-place path.");
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static int NearestSlot(Vector2[] side, Vector2 p) { int best = 0; for (int i = 1; i < side.Length; i++) if ((side[i] - p).sqrMagnitude < (side[best] - p).sqrMagnitude) best = i; return best; }

        /// <summary>CR-508c: on the reference plate every standing figure of both sides, after the screen is built, has its FEET within 20 px of the centre of the slot (ring) its tile belongs to, never on a neighbouring ring, and in the row of its lane.</summary>
        [Test]
        public void ReferencePlate_EveryDeployedFigureStandsWithItsFeetOnItsOwnRing()
        {
            BattlePlateSlots.UseForTests("reference");
            try
            {
                SaveValidDeckForNormalMatch();
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("ReferencePlateFeet");
                bootstrap.ForceStageBoardForTests = true;
                bootstrap.AutoFormationForTests();
                bootstrap.StartBattleForTests();
                Canvas.ForceUpdateCanvases();
                BattlePlateSlots.Table table = BattlePlateSlots.Current;
                Assert.AreEqual("reference", table.Id, "Setup: the reference plate is the active one");
                StandeeVisual[] figures = GameObject.Find("Canvas").GetComponentsInChildren<StandeeVisual>(true);
                int blue = 0, red = 0;
                foreach (StandeeVisual f in figures)
                {
                    if (f.Dying || f.transform.Find("DoubleSlotFrame") != null) continue;      // a double-slot unit stands between two rings by design
                    f.PinNow();
                    Vector2[] side = f.Enemy ? table.Red : table.Blue;
                    Vector2 feet = f.FeetCanvas(), tile = f.TileCanvas();
                    int own = NearestSlot(side, tile), under = NearestSlot(side, feet);
                    string who = (f.Enemy ? "enemy " : "player ") + f.name;
                    Assert.AreEqual(own, under, who + ": the feet are on the ring of the slot the tile belongs to, not a neighbour");
                    Assert.LessOrEqual((feet - side[under]).magnitude, 20f, who + ": feet within 20 px of the ring centre (feet " + feet + ", ring " + side[under] + ")");
                    int laneRow = -1;
                    for (Transform p = f.transform.parent; p != null && laneRow < 0; p = p.parent)
                        if (p.name.StartsWith("BoardRow_Player_") || p.name.StartsWith("EnemyUnits_")) laneRow = p.name.Contains("Front") ? 0 : p.name.Contains("Middle") ? 1 : p.name.Contains("Back") ? 2 : -1;
                    Assert.AreEqual(laneRow, under / 3, who + ": the ring is in the row of its lane");
                    if (f.Enemy) red++; else blue++;
                }
                // CR-520: a unit whose card has no standee sprite is drawn as the shared card face (no StandeeVisual), so "an enemy figure" is expected only for enemy units that HAVE a standee sprite
                int enemyWithSprite = 0, playerWithSprite = 0; var enemyIds = new List<string>();
                foreach (Battle.Lane lane in new[] { Battle.Lane.Front, Battle.Lane.Middle, Battle.Lane.Back })
                {
                    foreach (var u in bootstrap.Battle.EnemyState.Lanes[lane].Cards.Where(u => u.IsAlive)) { enemyIds.Add(u.Definition.Id); if (StandeeVisual.SpriteFor(u.Definition.Id) != null && u.Definition.SlotWeight < 2) enemyWithSprite++; }
                    playerWithSprite += bootstrap.Battle.PlayerState.Lanes[lane].Cards.Count(u => u.IsAlive && StandeeVisual.SpriteFor(u.Definition.Id) != null && u.Definition.SlotWeight < 2);
                }
                Assert.AreEqual(playerWithSprite, blue, "every living single-slot player unit with a standee sprite stands as a figure (found " + blue + ")");
                Assert.AreEqual(enemyWithSprite, red, "every living single-slot enemy unit with a standee sprite stands as a figure (found " + red + "; enemy units: " + string.Join(",", enemyIds) + ")");
                Assert.Greater(blue, 0, "Setup: at least one player figure stands on the board");
                if (enemyWithSprite == 0) Assert.Inconclusive("CR-520: none of the enemy units of this deck has a standee sprite (" + string.Join(",", enemyIds) + "): the enemy side is drawn as card faces, there is no enemy figure to check");
            }
            finally { BattlePlateSlots.ResetForTests(); }
        }

        private static bool HasFigureOrFace(Transform unit) =>
            unit.GetComponentsInChildren<Transform>(true).Any(t => t.name == "FeetPin" || t.name == "CardTile");

        /// <summary>CR-508: both sides stand their units the same way. After Start Battle every living unit of the enemy has an EnemyUnit_ tile and every living unit of the player a Mini_ tile; each is a standing figure (FeetPin) or the shared card face, and each sits inside the zone or lane row it belongs to.</summary>
        [Test]
        public void BothSides_ShowAFigureForEveryDeployedUnit_AndEachSitsInsideItsOwnZone()
        {
            SaveValidDeckForNormalMatch();
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("BothSidesFigures");
            bootstrap.ForceStageBoardForTests = true;
            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            Canvas.ForceUpdateCanvases();
            GameObject canvasObj = GameObject.Find("Canvas");
            Transform[] all = canvasObj.GetComponentsInChildren<Transform>(true);

            int enemyAlive = 0, playerAlive = 0;
            foreach (Battle.Lane lane in new[] { Battle.Lane.Front, Battle.Lane.Middle, Battle.Lane.Back })
            {
                enemyAlive += bootstrap.Battle.EnemyState.Lanes[lane].Cards.Count(u => u.IsAlive);
                playerAlive += bootstrap.Battle.PlayerState.Lanes[lane].Cards.Count(u => u.IsAlive);
            }
            Assert.Greater(enemyAlive, 0, "Setup: the real AI deployed units on Start Battle.");
            Assert.Greater(playerAlive, 0, "Setup: the player's auto formation deployed units.");

            Transform[] enemyTiles = all.Where(t => t.name.StartsWith("EnemyUnit_")).ToArray();
            Assert.AreEqual(enemyAlive, enemyTiles.Length, "One enemy tile per living enemy unit: the enemy side is never left empty while units are alive.");
            foreach (Transform tile in enemyTiles)
            {
                Assert.IsTrue(HasFigureOrFace(tile), tile.name + " is a standing figure or the shared card face.");
                Rect zone = WorldRect((RectTransform)tile.parent), at = WorldRect((RectTransform)tile);
                Assert.IsTrue(zone.Contains(at.center), tile.name + " stands inside its lane zone " + tile.parent.name);
            }

            Transform[] playerTiles = all.Where(t => t.name.StartsWith("Mini_")).ToArray();
            Assert.AreEqual(playerAlive, playerTiles.Length, "One player tile per living player unit.");
            foreach (Transform cell in playerTiles)
            {
                Transform tile = cell.Find("Tile");
                Assert.NotNull(tile, cell.name + " has its Tile");
                Assert.IsTrue(HasFigureOrFace(tile), cell.name + " is a standing figure or the shared card face.");
                Transform row = cell; while (row != null && !row.name.StartsWith("BoardRow_Player_")) row = row.parent;
                Assert.NotNull(row, cell.name + " lives in a BoardRow_Player_ lane row");
                Assert.IsTrue(WorldRect((RectTransform)row).Contains(WorldRect((RectTransform)tile).center), cell.name + " stands inside its lane row " + row.name);
            }
        }
    }
}
