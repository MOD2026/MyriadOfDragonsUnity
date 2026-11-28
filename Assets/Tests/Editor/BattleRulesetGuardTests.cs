using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The gate behind "a combat-affecting change must never ship without a ruleset bump"
    /// (docs/BATTLE_RULESET_OWNERSHIP_2026-09-28.md). The committed lock records the ruleset and three fingerprints - card
    /// content, spell table, normalised combat code. Any difference between the live tree and the lock while the ruleset is unchanged
    /// FAILS here, naming what moved. Fixing it means bumping BattleAttestationRuleset.Revision/Current and regenerating the lock
    /// (BattleRulesetLockTool) - the tool refuses to rewrite a lock under an unchanged ruleset, so the only way to turn this green
    /// is a bump.
    /// </summary>
    public class BattleRulesetGuardTests
    {
        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        private GameObject _dbHost;

        [SetUp]
        public void SetUp()
        {
            _dbHost = new GameObject("RulesetGuardCardDatabase");
            _dbHost.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown() { if (_dbHost != null) Object.DestroyImmediate(_dbHost); }

        private static BattleRulesetIdentity LoadLock()
        {
            string path = Path.Combine(ProjectRoot, BattleRulesetFingerprints.LockRelativeFilePath);
            Assert.IsTrue(File.Exists(path), "The committed ruleset lock is missing: " + BattleRulesetFingerprints.LockRelativeFilePath);
            return JsonUtility.FromJson<BattleRulesetIdentity>(File.ReadAllText(path));
        }

        private BattleRulesetIdentity LiveIdentity() => BattleRulesetIdentity.Compute(BattleAttestationRuleset.Current,
            CardDatabase.Instance.AllCards, AvatarSpell.CreatePhase1Catalog(), BattleRulesetFingerprints.ReadCombatSources(ProjectRoot));

        // ------------------------------------------------------------------ the gate

        [Test]
        public void TheLiveCombatContent_MatchesTheCommittedLock_OtherwiseTheRulesetMustBeBumped()
        {
            BattleRulesetIdentity locked = LoadLock();
            List<string> problems = LiveIdentity().Diff(locked);
            Assert.IsEmpty(problems,
                "A combat-affecting change was detected (" + string.Join(", ", problems) + ") without a ruleset bump. " +
                "Increment BattleAttestationRuleset.Revision and Current, then run BattleRulesetLockTool.Regenerate. " +
                "CARD_CONTENT = card_data/stat rules; SPELL_TABLE = AvatarSpell catalog; COMBAT_CODE = the files in BattleRulesetFingerprints.CombatCodePaths.");
        }

        [Test]
        public void TheLock_NamesTheCurrentRuleset()
        {
            Assert.AreEqual(BattleAttestationRuleset.Current, LoadLock().ruleset,
                "The lock must be regenerated under the ruleset this build ships.");
        }

        [Test]
        public void EveryListedCombatFile_Exists()
        {
            foreach (string rel in BattleRulesetFingerprints.CombatCodePaths)
                Assert.IsTrue(File.Exists(Path.Combine(ProjectRoot, rel)), "Listed combat file is missing (renamed? update CombatCodePaths): " + rel);
        }

        [Test]
        public void EveryCombatSourceFileInTheCombatFolders_IsEitherListedOrExplicitlyPresentationOnly()
        {
            // A NEW file in a combat folder must be a conscious decision: fingerprinted, or named here as presentation/data only.
            var presentationOrDataOnly = new HashSet<string>
            {
                "BattleArtSet.cs", "BattleDeploymentRecord.cs", "BattleMotionPlan.cs", "BattleResultIconSet.cs", "BattleSequencePlan.cs", "CinematicSequence.cs",
                "CombatFeedFormatter.cs", "CombatResolutionEvent.cs", "CombatResolutionEventMapper.cs", "CombatResolutionQueue.cs", "CombatTickRecord.cs",
                "MatchAnalyzer.cs", "RepositionSelectionState.cs", "SpellBookGrant.cs", "SpellCastRecord.cs", "SpellLoadoutAutoEquip.cs",
                "SpellLoadoutSelection.cs", "SpellOwnershipSync.cs", "SpellUnlockResolver.cs", "TacticalPuzzleAuthoring.cs", "TacticalPuzzleDefinition.cs",
                "TacticalPuzzleLibrary.cs", "TacticalPuzzleSession.cs", "TacticalPuzzleSlate.cs", "TacticalPuzzleSolver.cs", "TacticalPuzzleVerifier.cs",
                "CardDatabase.cs",
                // CR-1980: FR-1799 last-stand PRESENTATION: pure decisions about which side and target to SHOW (a scale curve, distinct slots); it never computes damage, never reads Avatar HP and never changes a MatchResult, so it is not fingerprinted.
                "BattleLastStandPresentation.cs",
                // CR-1988 (P2028): the tutorial encounter HARNESS/route helper: it only places the three authored cards and calls the controller; it decides no combat rule and the encounter data it reads (beta_stage_data.json) is fingerprinted.
                "TutorialEncounterRunner.cs",
                // CR-1988 (P2036): the retirement list only excludes retired cards from new GRANT pools (packs, shop); a retired card still resolves, fights and replays exactly as before, so it changes no replayed MatchResult.
                "CardRetirementCatalog.cs",
                // P2420: the per-battle METRICS record is a pure observer (filled from state the controller already computed; it changes no rule, damage or result), so it is not fingerprinted.
                "BattleMetrics.cs",
            };
            var listed = new HashSet<string>(BattleRulesetFingerprints.CombatCodePaths.Select(Path.GetFileName));
            foreach (string folder in new[] { "Assets/Scripts/Battle", "Assets/Scripts/Cards", "Assets/Scripts/AI" })
                foreach (string file in Directory.GetFiles(Path.Combine(ProjectRoot, folder), "*.cs", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    Assert.IsTrue(listed.Contains(name) || presentationOrDataOnly.Contains(name),
                        $"New file '{folder}/{name}' is neither fingerprinted (BattleRulesetFingerprints.CombatCodePaths) nor declared presentation/data-only " +
                        "in this test. Decide which: if it can change a replayed MatchResult it belongs in the fingerprint and needs a bump.");
                }
        }

        // ------------------------------------------------------------------ what counts as a combat change

        [Test]
        public void SourceNormalisation_IgnoresCommentsWhitespaceLineEndingsAndBom_ButNotCode()
        {
            string a = "﻿int Damage(int x)\r\n{\r\n    // tuned 2026\r\n    return x * 2; /* doubled */\r\n}\r\n";
            string b = "int Damage(int x) { return x * 2; }";
            Assert.AreEqual(BattleRulesetFingerprints.NormalizeSource(a), BattleRulesetFingerprints.NormalizeSource(b));

            Assert.AreNotEqual(BattleRulesetFingerprints.NormalizeSource(b), BattleRulesetFingerprints.NormalizeSource("int Damage(int x) { return x * 3; }"), "a number is behaviour");
            Assert.AreNotEqual(BattleRulesetFingerprints.NormalizeSource(b), BattleRulesetFingerprints.NormalizeSource("int Damage(int x) { return x + 2; }"), "an operator is behaviour");
            Assert.AreNotEqual(BattleRulesetFingerprints.NormalizeSource(b), BattleRulesetFingerprints.NormalizeSource("int Hurt(int x) { return x * 2; }"), "an identifier is behaviour");
        }

        [Test]
        public void SourceNormalisation_KeepsStringLiteralsExactly_ADoubleSlashInsideAStringIsNotAComment()
        {
            string withUrl = "var s = \"http://x\"; return 1;";
            Assert.AreNotEqual(BattleRulesetFingerprints.NormalizeSource(withUrl), BattleRulesetFingerprints.NormalizeSource("var s = \"http:\"; return 1;"));
            Assert.IsTrue(BattleRulesetFingerprints.NormalizeSource(withUrl).Contains("\"http://x\""));
            Assert.AreNotEqual(BattleRulesetFingerprints.NormalizeSource("var c = 'a';"), BattleRulesetFingerprints.NormalizeSource("var c = 'b';"));
        }

        [Test]
        public void CombatCodeFingerprint_IsOrderIndependent_AndSeesAChangedOrMissingFile()
        {
            var a = new KeyValuePair<string, string>("a.cs", "int A = 1;");
            var b = new KeyValuePair<string, string>("b.cs", "int B = 2;");
            string both = BattleRulesetFingerprints.CombatCode(new[] { a, b });
            Assert.AreEqual(both, BattleRulesetFingerprints.CombatCode(new[] { b, a }));
            Assert.AreNotEqual(both, BattleRulesetFingerprints.CombatCode(new[] { a }), "a dropped file changes the fingerprint");
            Assert.AreNotEqual(both, BattleRulesetFingerprints.CombatCode(new[] { a, new KeyValuePair<string, string>("b.cs", "int B = 3;") }));
            Assert.AreNotEqual(both, BattleRulesetFingerprints.CombatCode(new[] { a, new KeyValuePair<string, string>("c.cs", "int B = 2;") }), "the path is part of the identity");
        }

        [Test]
        public void SpellTableFingerprint_SeesEveryBehaviourField_AndIgnoresPresentationText()
        {
            AvatarSpell Make(string name = "Fire", string desc = "d", int cost = 30, int cd = 2, SpellEffect e = SpellEffect.LaneDamage, int mag = 4, int sec = 0, SpellSchool school = SpellSchool.Andras) =>
                new AvatarSpell(name, desc, cost, cd, e, mag, "fire", school, sec);
            string baseline = BattleRulesetFingerprints.SpellTable(new[] { Make() });

            Assert.AreEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(name: "Renamed", desc: "new text") }), "name/description are presentation");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(cost: 31) }), "energy cost");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(cd: 3) }), "cooldown");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(e: SpellEffect.LaneHeal) }), "effect");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(mag: 5) }), "magnitude");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(sec: 1) }), "secondary magnitude");
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.SpellTable(new[] { Make(school: SpellSchool.Ktini) }), "school");
        }

        [Test]
        public void SpellTableFingerprint_IsOrderIndependent_AndTheRealCatalogIsNonEmpty()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreatePhase1Catalog();
            Assert.Greater(catalog.Count, 0);
            Assert.AreEqual(BattleRulesetFingerprints.SpellTable(catalog), BattleRulesetFingerprints.SpellTable(Enumerable.Reverse(catalog)));
        }

        [Test]
        public void CardContentFingerprint_SeesCombatStats_AndIgnoresNamesAndArt()
        {
            Card Make(string name, string art, int attack) => Card.FromData(new CardData { id = "g", name = name, art_file = art, element = "Andras", type = "Warrior", rarity = 3, attack = attack, health = 5 });
            string baseline = BattleRulesetFingerprints.CardContent(new[] { Make("One", "a.png", 3) });
            Assert.AreEqual(baseline, BattleRulesetFingerprints.CardContent(new[] { Make("Two", "b.png", 3) }));
            Assert.AreNotEqual(baseline, BattleRulesetFingerprints.CardContent(new[] { Make("One", "a.png", 4) }));
        }

        // ------------------------------------------------------------------ the ruleset string and how sides prove compatibility

        [Test]
        public void Current_IsFamilyPlusRevision()
        {
            Assert.AreEqual(BattleAttestationRuleset.Family + "/r" + BattleAttestationRuleset.Revision, BattleAttestationRuleset.Current);
            Assert.GreaterOrEqual(BattleAttestationRuleset.Revision, 1);
        }

        [TestCase("fam/r1", "fam/r1", RulesetCompatibility.Match)]
        [TestCase("fam/r1", "fam/r2", RulesetCompatibility.ThisBuildIsBehind)]
        [TestCase("fam/r3", "fam/r2", RulesetCompatibility.ThisBuildIsAhead)]
        [TestCase("fam/r1", "other/r1", RulesetCompatibility.FamilyMismatch)]
        [TestCase("fam/r1", "fam/r01", RulesetCompatibility.Malformed)]
        [TestCase("fam/r1", "fam/r0", RulesetCompatibility.Malformed)]
        [TestCase("fam/r1", "fam", RulesetCompatibility.Malformed)]
        [TestCase("fam/r1", "fam/r1 ", RulesetCompatibility.Malformed)]
        [TestCase("fam/r1", "", RulesetCompatibility.Malformed)]
        [TestCase("fam/r1", "FAM/r1", RulesetCompatibility.FamilyMismatch)]
        public void Compare_IsExact_AndNamesWhichSideIsBehind(string self, string other, RulesetCompatibility expected)
        {
            Assert.AreEqual(expected, BattleAttestationRuleset.Compare(self, other));
        }

        [Test]
        public void OnlyAnExactMatch_IsCompatible()
        {
            Assert.AreEqual(RulesetCompatibility.Match, BattleAttestationRuleset.Compare(BattleAttestationRuleset.Current));
            string behind = BattleAttestationRuleset.Family + "/r" + (BattleAttestationRuleset.Revision + 1);
            Assert.AreNotEqual(RulesetCompatibility.Match, BattleAttestationRuleset.Compare(behind), "a newer server ruleset must never be accepted by this build");
        }

        [Test]
        public void Identity_Diff_NamesEachMovedComponent_AndCompositeCoversAllFour()
        {
            var baseline = new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "s", combatCode = "k" };
            Assert.IsEmpty(baseline.Diff(new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "s", combatCode = "k" }));
            Assert.AreEqual(new[] { "RULESET_MISMATCH" }, baseline.Diff(new BattleRulesetIdentity { ruleset = "f/r2", cardContent = "c", spellTable = "s", combatCode = "k" }).ToArray());
            Assert.AreEqual(new[] { "CARD_CONTENT_MISMATCH" }, baseline.Diff(new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "x", spellTable = "s", combatCode = "k" }).ToArray());
            Assert.AreEqual(new[] { "SPELL_TABLE_MISMATCH" }, baseline.Diff(new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "x", combatCode = "k" }).ToArray());
            Assert.AreEqual(new[] { "COMBAT_CODE_MISMATCH" }, baseline.Diff(new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "s", combatCode = "x" }).ToArray());

            string composite = baseline.Composite();
            Assert.AreEqual(64, composite.Length);
            foreach (BattleRulesetIdentity changed in new[]
            {
                new BattleRulesetIdentity { ruleset = "f/r2", cardContent = "c", spellTable = "s", combatCode = "k" },
                new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "x", spellTable = "s", combatCode = "k" },
                new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "x", combatCode = "k" },
                new BattleRulesetIdentity { ruleset = "f/r1", cardContent = "c", spellTable = "s", combatCode = "x" },
            })
                Assert.AreNotEqual(composite, changed.Composite());
        }

        [Test]
        public void Identity_RoundTripsThroughJson_AndAMissingExpectationIsAProblem()
        {
            BattleRulesetIdentity live = LiveIdentity();
            BattleRulesetIdentity back = JsonUtility.FromJson<BattleRulesetIdentity>(JsonUtility.ToJson(live));
            Assert.IsEmpty(live.Diff(back));
            Assert.AreEqual(new[] { "NO_EXPECTED_IDENTITY" }, live.Diff(null).ToArray());
        }

        [Test]
        public void TheLiveIdentity_IsStableAcrossRepeatedComputation()
        {
            Assert.AreEqual(LiveIdentity().Composite(), LiveIdentity().Composite());
        }
    }
}
