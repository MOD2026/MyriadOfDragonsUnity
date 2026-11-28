using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC10_APPROVED_RUNTIME_ART_HANDOFF_2026-09-27.md's Card Training/Evolution atlases,
    /// bound into the EXISTING production CollectionPresenter (not a duplicate CC10 card system) -
    /// CollectionTrainingRules.XpCostForNextLevel and CollectionEvolutionRules are the only formulas
    /// used; nothing here recomputes a progression value. Every icon is non-raycast, decorative,
    /// state-selected from real record/rule fields; the underlying Buttons keep their own real
    /// callbacks, hit regions and safe-area placement untouched.</summary>
    public class CollectionCc10StateIconTests
    {
        private string _scratchSaveDir;
        private GameObject _databaseGo;
        private GameObject _presenterGo;
        private string _cardId;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsCc10CardIcons_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _databaseGo = new GameObject("CardDatabase_Cc10CardIcons");
            _databaseGo.AddComponent<CardDatabase>().Initialize();
            _cardId = CardDatabase.Instance.AllCards.First().Id;
        }

        [TearDown]
        public void TearDown()
        {
            if (_presenterGo != null) Object.DestroyImmediate(_presenterGo);
            Object.DestroyImmediate(GameObject.Find("CollectionCanvas"));
            if (_databaseGo != null) Object.DestroyImmediate(_databaseGo);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) { try { Directory.Delete(_scratchSaveDir, true); } catch (IOException) { } }
        }

        private CollectionPresenter Spawn(int copyCount, int cardLevel, int trainingXp, int evolutionStep)
        {
            var profile = new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            profile.cardProgression.Clear();
            profile.cardProgression.Add(new CardProgressionRecord
            {
                cardId = _cardId, copyCount = copyCount, cardLevel = cardLevel, trainingXp = trainingXp, evolutionStep = evolutionStep,
            });
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            _presenterGo = new GameObject("Cc10CardIconHarness");
            var presenter = _presenterGo.AddComponent<CollectionPresenter>();
            presenter.Initialize(onBackToHome: null, onOpenDeckBuilder: null);
            presenter.ShowDetailForTests(_cardId);
            return presenter;
        }

        private static Image FindIcon(CollectionPresenter p, string buttonNamePrefix, string iconName)
        {
            foreach (Button b in p.CanvasObjectForTests.GetComponentsInChildren<Button>(true))
            {
                if (!b.name.StartsWith(buttonNamePrefix)) continue;
                Transform icon = b.transform.Find(iconName);
                return icon != null ? icon.GetComponent<Image>() : null;
            }
            return null;
        }

        [Test]
        public void TrainingActionIcon_ReadyState_BindsTheApprovedAsset_NonRaycast()
        {
            CollectionPresenter p = Spawn(copyCount: 2, cardLevel: 5, trainingXp: 0, evolutionStep: 0);
            Image icon = FindIcon(p, "Burn", "StateIcon");
            Assert.IsNotNull(icon, "The Burn -> XP button shows a real training-action state icon.");
            Assert.IsNotNull(icon.sprite);
            Assert.IsFalse(icon.raycastTarget, "Decorative only - the Button itself keeps the tap.");
            StringAssert.EndsWith("#0", icon.sprite.name, "Ready (below the real MaxCardLevel cap) -> cell 0.");
        }

        [Test]
        public void TrainingActionIcon_AtRealMaxLevel_ShowsTheCapCell()
        {
            CollectionPresenter p = Spawn(copyCount: 2, cardLevel: CollectionSchemaRules.MaxCardLevel, trainingXp: 0, evolutionStep: 0);
            Image icon = FindIcon(p, "Burn", "StateIcon");
            Assert.IsNotNull(icon);
            StringAssert.EndsWith("#2", icon.sprite.name, "At CollectionSchemaRules.MaxCardLevel -> cell 2 (level-100 cap) - the real production constant, never a duplicated value.");
        }

        [Test]
        public void XpTrackIcon_UsesTheRealCollectionTrainingRulesFormula_NeverADuplicate()
        {
            int level = 3;
            int exact = CollectionTrainingRules.XpCostForNextLevel(level);
            CollectionPresenter below = Spawn(copyCount: 2, cardLevel: level, trainingXp: exact - 1, evolutionStep: 0);
            StringAssert.EndsWith("#0", FindIcon(below, "Burn", "XpTrackIcon").sprite.name, "Below the real threshold -> cell 0 (available).");

            CollectionPresenter atThreshold = Spawn(copyCount: 2, cardLevel: level, trainingXp: exact, evolutionStep: 0);
            StringAssert.EndsWith("#1", FindIcon(atThreshold, "Burn", "XpTrackIcon").sprite.name, "At/above the real threshold -> cell 1 (full/level-up).");
        }

        private static Text[] NeedRows(CollectionPresenter p) =>
            Enumerable.Range(1, 4).Select(i => p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "T_need_have_" + i)).ToArray();

        [Test]
        public void EvolutionPanel_ShowsTheRealRequirements_PermitIncludedWhenTheStepNeedsOne()
        {
            // CR-157/158: the legacy Evolve button's requirement icon was dropped when the screen moved to Cards3DV1; the evolution panel's NEED / HAVE rows carry the same real requirements (Permit > Sacrifice > copies).
            // evolutionStep 1 -> RequiresAscensionPermit(1) is true (CollectionEvolutionRules, the production rule): a Permit row must be among them.
            CollectionPresenter p = Spawn(copyCount: 2, cardLevel: 1, trainingXp: 0, evolutionStep: 1);
            Text[] rows = NeedRows(p);
            Assert.IsTrue(rows.All(r => r != null), "the four requirement rows exist");
            Assert.IsTrue(rows.Any(r => r.text.StartsWith("Permit")), "a Permit row: " + string.Join(" | ", rows.Select(r => r.text)));
            Assert.IsTrue(CollectionEvolutionRules.RequiresAscensionPermit(1));
        }

        [Test]
        public void EvolveButton_IsDisabledOnARealShortage_AndPressingItChangesNothing()
        {
            CollectionPresenter p = Spawn(copyCount: 2, cardLevel: 1, trainingXp: 0, evolutionStep: 0);
            Button evolve = p.CanvasObjectForTests.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Evolve");
            Assert.IsFalse(evolve.interactable, "a fresh profile has no Gold or materials: the real preview says it cannot evolve");
            int stepBefore = SaveSystem.CurrentProfile.cardProgression.First(r => r.cardId == _cardId).evolutionStep;
            Assert.DoesNotThrow(() => evolve.onClick.Invoke());
            Assert.AreEqual(stepBefore, SaveSystem.CurrentProfile.cardProgression.First(r => r.cardId == _cardId).evolutionStep, "never a fabricated success");
        }

        [Test]
        public void ReducedMotion_SwapsTheCardTrainingEvolutionAtlases_SameCellIndex()
        {
            bool saved = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                CollectionPresenter p = Spawn(copyCount: 2, cardLevel: 5, trainingXp: 0, evolutionStep: 0);
                Image icon = FindIcon(p, "Burn", "StateIcon");
                Assert.IsNotNull(icon.sprite, "Reduced Motion must keep a valid state icon, using its static atlas or the normal atlas fallback when no reduced sibling is packaged.");
                Assert.IsTrue(icon.sprite.name.Contains("ReducedMotion") || icon.sprite.name == "UI/CC10/CardTraining/ActionStates_4State_Normal#0",
                    "Reduced Motion must use its reduced atlas, or the exact normal-atlas cell when the reduced sibling is not packaged.");
                StringAssert.EndsWith("#0", icon.sprite.name, "Same real cell index under Reduced Motion - only the atlas swaps.");
            }
            finally { MotionPolicy.ReduceMotion = saved; }
        }
    }
}
