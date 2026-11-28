using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2540 (3): proof that the six card skills (Hex, Mend, Shield, Ash, Strategist, Perfect) actually fire in the real Battle V2 clash code with card_skills on. One real copy of each archetype (card level 100, skill level 3) is put into a lane and the REAL resolver runs
    /// several clashes; the per-battle budget (SkillV2Budget.Used) and the visible effect (health or Resource change) are written to artifacts/skills_proof.txt. The test fails for any archetype that did not fire.
    /// </summary>
    public class CardSkillsFireProofTests
    {
        private GameObject _db;

        [SetUp]
        public void SetUp()
        {
            var snap = ReleaseFlags.Defaults(true); snap.card_skills = true; snap.battle_v2 = true;
            ReleaseFlags.SetSnapshotForTests(snap); ReleaseFlags.SetBattleV2ForTests(true); BattleRules.SetV2(true);
            CardSkillsV2.ResetForTests();
            _db = new GameObject("SkillsProofDb"); _db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetSnapshotForTests(null); ReleaseFlags.SetBattleV2ForTests(null); BattleRules.SetV2(false); CardSkillsV2.ResetForTests();
            if (_db != null) Object.DestroyImmediate(_db);
        }

        private static Card CardOf(string archetype) =>
            CardDatabase.Instance.AllCards.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == archetype).OrderBy(c => c.SlotWeight).ThenBy(c => c.ResourceCost).First();

        private static BattleCardInstance Make(Card c, bool player) => new BattleCardInstance(c, player, 0, 0, 100, 3);

        private static Card Filler => CardDatabase.Instance.AllCards.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == "" || CardSkillCatalog.ArchetypeOf(c.Id) == null).FirstOrDefault() ?? CardDatabase.Instance.AllCards.First();

        [Test]
        public void SixSkills_FireInTheV2Clash()
        {
            var sb = new StringBuilder();
            sb.AppendLine("card_skills=" + CardSkillCatalog.Enabled + " BattleRules.V2=" + BattleRules.V2);
            var fired = new Dictionary<string, bool>();

            // ---- Hex (offence, later clashes), Mend (heals a damaged friend), Shield (reactive), Ash (recurring heal below 50%): the real LaneBattleResolver
            foreach (string arch in new[] { CardSkillsV2.Hex, CardSkillsV2.Mend, CardSkillsV2.Shield, CardSkillsV2.Ash })
            {
                BattleCardInstance skilled = Make(CardOf(arch), true), ally = Make(Filler, true);
                BattleCardInstance foe = Make(Filler, false), foe2 = Make(Filler, false);
                skilled.BuffMaxHealth(60); ally.BuffMaxHealth(60); foe.BuffMaxHealth(200); foe2.BuffMaxHealth(200);
                var mine = new LaneState(Lane.Front); var theirs = new LaneState(Lane.Front);
                mine.Cards.Add(skilled); mine.Cards.Add(ally); theirs.Cards.Add(foe); theirs.Cards.Add(foe2);
                if (arch == CardSkillsV2.Ash) skilled.ApplyDamage(skilled.MaxHealth * 6 / 10);      // below 50 percent at the start
                int hpBefore = skilled.CurrentHealth, foeBefore = foe.CurrentHealth + foe2.CurrentHealth, allyBefore = ally.CurrentHealth;
                int clashes = 0;
                for (int i = 0; i < 6; i++) { LaneBattleResolver.ResolveLaneClash(mine, theirs); clashes++; }
                int used = skilled.SkillV2Budget != null ? skilled.SkillV2Budget.Used : -1;
                bool ok = used > 0;
                fired[arch] = ok;
                sb.AppendLine((ok ? "FIRED     " : "NOT FIRED ") + arch + " card=" + skilled.Definition.Id + " skillsV2=" + skilled.SkillsV2 + " ability=" + skilled.Ability + " perActivation=" + skilled.SkillV2PerActivation + " budgetUsed=" + used + "/" + (skilled.SkillV2Budget != null ? skilled.SkillV2Budget.Activations : 0)
                    + " | after " + clashes + " clashes: own hp " + hpBefore + "->" + skilled.CurrentHealth + ", ally hp " + allyBefore + "->" + ally.CurrentHealth + ", foe hp " + foeBefore + "->" + (foe.CurrentHealth + foe2.CurrentHealth));
            }

            // ---- Strategist (Resource at an open reinforcement window) and Perfect (Resource each clash): the real pool effects the controller calls at the start of a clash
            foreach (string arch in new[] { CardSkillsV2.Strategist, CardSkillsV2.Perfect })
            {
                Card card = CardOf(arch);
                var deck = new List<Card>(); for (int i = 0; i < 10; i++) deck.Add(i == 0 ? card : Filler);
                var side = new PlayerBattleState(deck, 20, 5, 100, 1);
                BattleCardInstance unit = Make(card, true);
                side.Lanes[arch == CardSkillsV2.Perfect ? Lane.Back : Lane.Front].Cards.Add(unit);      // Perfect pays only from the BACK lane (SkillsV2Effects.PerfectTriggers)
                int resBefore = side.Resource, gain = 0, triggers = 0;
                if (arch == CardSkillsV2.Strategist) gain = SkillsV2Effects.ApplyStrategistWindow(side, 4);
                else { triggers = SkillsV2Effects.PerfectTriggers(side); gain = SkillsV2Effects.PerfectResourceGrant(side, triggers); }
                bool ok = gain > 0 || side.Resource > resBefore;
                fired[arch] = ok;
                sb.AppendLine((ok ? "FIRED     " : "NOT FIRED ") + arch + " card=" + card.Id + " skillsV2=" + unit.SkillsV2 + " perActivation=" + unit.SkillV2PerActivation + " | " + (arch == CardSkillsV2.Strategist ? "window clash 4" : "triggers=" + triggers) + ": gain=" + gain + ", Resource " + resBefore + "->" + side.Resource);
            }

            string path = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "skills_proof.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, sb.ToString());
            Debug.Log("[SKILLSPROOF]\n" + sb);
            foreach (var kv in fired) Assert.IsTrue(kv.Value, kv.Key + " did not fire\n" + sb);
        }
    }
}
