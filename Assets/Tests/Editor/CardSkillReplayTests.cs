using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1711: the replay transcript records each side's card and skill levels (flag-gated) so a flag-on leveled match reproduces; the flag-off transcript is unchanged. Also the rescaled unlock levels, the milestone cap and the enemy rule. Written, NOT run.</summary>
    public class CardSkillReplayTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static Card Make(string id, string type = "warrior", int hp = 12, int attack = 4) =>
            Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = 3, attack = attack, health = hp });

        private BattleController NewController() { var go = new GameObject("SkillReplay") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); return go.AddComponent<BattleController>(); }

        private static readonly BattleController.MatchEconomy Eco = new BattleController.MatchEconomy(60, 60, 400);

        // ---------------- data: rescaled unlock levels and the milestone table ----------------

        [Test]
        public void UnlockLevels_AreTheRescaledTable_ByRarity_AndTheMilestonesCapTheSkillLevel()
        {
            var db = new GameObject("SkillDb"); _spawned.Add(db); var cdb = db.AddComponent<CardDatabase>(); cdb.Initialize();
            int[][] mil = { new[] { 2, 3, 5, 7, 10 }, new[] { 3, 4, 6, 8, 12 }, new[] { 4, 6, 8, 10, 15 }, new[] { 5, 8, 10, 12, 18 } };
            foreach (Card c in cdb.AllCards)
            {
                int[] m = mil[c.Rarity <= 2 ? 0 : c.Rarity <= 4 ? 1 : c.Rarity <= 6 ? 2 : 3];
                Assert.AreEqual(m[0], CardSkillCatalog.UnlockCardLevel(c.Id), c.Id + " R" + c.Rarity + " unlock");
                for (int sk = 1; sk <= 5; sk++) Assert.AreEqual(m[sk - 1], CardSkillCatalog.MilestoneCardLevel(c.Id, sk), c.Id + " milestone " + sk);
                int prev = 0;
                for (int lv = 1; lv <= 100; lv++)
                {
                    var r = CardSkillCatalog.Lookup(c.Id, lv, 5, true);
                    Assert.AreEqual(lv >= m[0], r.active, c.Id + " Lv" + lv);
                    Assert.GreaterOrEqual(r.magnitude, prev, c.Id + ": the magnitude never falls as the card level rises"); prev = r.magnitude;
                }
                Assert.AreEqual(CardSkillCatalog.Scalar(CardSkillCatalog.ArchetypeOf(c.Id), 1), CardSkillCatalog.Lookup(c.Id, m[0], 5, true).magnitude, c.Id + ": at the unlock level a skill-level-5 card is held to skill level 1");
                Assert.AreEqual(CardSkillCatalog.Scalar(CardSkillCatalog.ArchetypeOf(c.Id), 5), CardSkillCatalog.Lookup(c.Id, 100, 5, true).magnitude, c.Id + ": at Lv100 skill level 5 is open");
            }
        }

        // ---------------- the enemy is never gated ----------------

        [Test]
        public void Enemy_IsAlwaysUnlocked_AtItsChapterSkillLevel()
        {
            ReleaseFlags.SetCardSkillsForTests(true);
            BattleController c = NewController();
            var eco = Eco;
            c.StartMatch(Enumerable.Range(0, 14).Select(_ => Make("warrior")).ToList(), Enumerable.Range(0, 14).Select(_ => Make("warrior")).ToList(), eco, eco, 1, null, null, null, 3, 3);
            c.EnemySkillLevel = 3;
            c.DealFormationHand(c.EnemyState);
            Assert.IsTrue(c.TryPlayCard(c.EnemyState, c.EnemyState.Hand[0], Lane.Front));
            BattleCardInstance unit = c.EnemyState.Lanes[Lane.Front].Cards[0];
            Assert.AreEqual(CardTriggerAbility.HexSpark, unit.Ability, "unlocked although a chapter number is far below the card's unlock level");
            Assert.AreEqual(CardSkillsV2.PerActivation("HexSparkDamage", 3), unit.AbilityMagnitude);      // CR-1988: skills V2
        }

        // ---------------- replay ----------------

        private (BattleReplayTranscript t, MatchResult result) Record(int enemySkill)
        {
            BattleController c = NewController();
            List<Card> deck = new List<Card> { Make("warrior"), Make("novice_knight", "knight"), Make("cleric", "knight"), Make("goblin_caster", "strategist"), Make("warrior"), Make("novice_knight", "knight"), Make("cleric", "knight"), Make("goblin_caster", "strategist"), Make("warrior"), Make("cleric", "knight") };
            List<Card> enemy = Enumerable.Range(0, 10).Select(_ => Make("warrior")).ToList();
            var rec = new BattleTranscriptRecorder(c, deck, enemy, Eco, Eco, 77, playerCardLevels: deck.Select((_, i) => 40 + i).ToList(), playerSkillLevels: deck.Select((_, i) => 1 + i % 5).ToList(), enemySkillLevel: enemySkill);
            rec.DealOpeningHands();
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back };
            for (int i = 0; i < 6; i++) rec.PlayerPlayCard(c.PlayerState.Hand[0], lanes[i % 3]);
            for (int i = 0; i < 4; i++) rec.EnemyPlayCard(c.EnemyState.Hand[0], lanes[i % 3]);
            MatchResult? done = null; c.OnMatchCompleted += r => done = r;
            Assert.IsTrue(rec.ConfirmFormation());
            for (int i = 0; i < 40 && c.Phase == BattlePhase.Combat; i++) rec.Tick();
            Assert.IsTrue(done.HasValue, "the match resolved");
            return (rec.Transcript, done.Value);
        }

        [Test]
        public void FlagOn_ALeveledMatchRoundTripsAndReplaysToTheSameResult_AndBothSerializersAgree()
        {
            ReleaseFlags.SetCardSkillsForTests(true);
            var (t, original) = Record(enemySkill: 2);
            Assert.IsTrue(t.HasSkillLevels); Assert.AreEqual(2, t.EnemySkillLevel); Assert.AreEqual(t.PlayerDeckIds.Count, t.PlayerSkillLevels.Count);
            Assert.IsTrue(t.Canonical().Contains("plv=") && t.Canonical().Contains("psk=") && t.Canonical().Contains("esk=2"));

            string blob = BattleReplayTranscriptSerializer.ToJson(t);
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(back); Assert.AreEqual(t.Hash(), back.Hash(), "the wire round trip keeps the hash");
            CollectionAssert.AreEqual(t.PlayerCardLevels, back.PlayerCardLevels); CollectionAssert.AreEqual(t.PlayerSkillLevels, back.PlayerSkillLevels); Assert.AreEqual(2, back.EnemySkillLevel);
            PureReplayTranscript pure = PureReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(pure); Assert.AreEqual(blob, PureReplayTranscriptSerializer.ToJson(pure), "the pure serializer writes the same bytes"); Assert.AreEqual(t.Canonical(), pure.Canonical(), "and the same canonical text");

            System.Func<string, Card> resolve = id => Make(id, id == "novice_knight" || id == "cleric" ? "knight" : id == "goblin_caster" ? "strategist" : "warrior");
            BattleReplayOutcome replayed = BattleReplayRunner.Replay(back, NewController(), resolve);
            Assert.IsTrue(replayed.Completed, "the replay failed: " + replayed.Error);
            Assert.AreEqual(original.IsVictory, replayed.Result.IsVictory); Assert.AreEqual(original.TicksTaken, replayed.Result.TicksTaken);
            Assert.AreEqual(original.PlayerHealthRemaining, replayed.Result.PlayerHealthRemaining); Assert.AreEqual(original.EnemyHealthRemaining, replayed.Result.EnemyHealthRemaining);
        }

        [Test]
        public void FlagOff_TheTranscriptCarriesNoLevels_AndAMismatchedReplayIsRefused()
        {
            ReleaseFlags.SetCardSkillsForTests(false);
            var (t, _) = Record(enemySkill: 2);
            Assert.IsFalse(t.HasSkillLevels); Assert.IsFalse(t.Canonical().Contains("plv=")); Assert.IsFalse(BattleReplayTranscriptSerializer.ToJson(t).Contains("L:"));
            ReleaseFlags.SetCardSkillsForTests(true);
            BattleReplayOutcome refused = BattleReplayRunner.Replay(t, NewController(), id => Make(id));
            Assert.IsFalse(refused.Completed); StringAssert.Contains("card_skills", refused.Error);
        }
    }
}
