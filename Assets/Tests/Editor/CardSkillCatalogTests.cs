using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1700 / CR-1702 / CR-1705: the card skill catalog (all 85 cards, every number in Config/card_skills.json) and its wiring behind the card_skills flag. Relationships, not magnitudes. Written, NOT run.</summary>
    public class CardSkillCatalogTests
    {
        private static readonly string[] Named = { "goblin_caster", "cleric", "novice_knight", "phoenix" };
        private static readonly string[] Archetypes = { "HexSparkDamage", "ShieldDiscipline", "BattleMend", "StrategistDraw", "PerfectBackDraw", "AshRebirth" };
        private GameObject _dbGo;

        [TearDown]
        public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); if (_dbGo != null) Object.DestroyImmediate(_dbGo); }

        private static Card Make(string id, string type = "warrior", int hp = 6) =>
            Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = type, rarity = 3, attack = 3, health = hp });

        private List<Card> RealCards()
        {
            _dbGo = new GameObject("SkillTests_CardDatabase"); var db = _dbGo.AddComponent<CardDatabase>(); db.Initialize();
            return db.AllCards.ToList();
        }

        [Test]
        public void FlagOff_OnlyTheFourNamedAbilitiesExist_AtTheOldFixedMagnitude_AndTheInstanceIsUnchanged()
        {
            foreach (string id in Named) foreach (int lvl in new[] { 0, 1, 50, 100 }) foreach (int sk in new[] { 1, 3, 5, 99 })
                Assert.AreEqual((true, 1), CardSkillCatalog.Lookup(id, lvl, sk, false), id);
            Assert.AreEqual((false, 0), CardSkillCatalog.Lookup("warrior", 100, 5, false), "an archetype card without a legacy ability stays without one");
            ReleaseFlags.SetCardSkillsForTests(false);
            var knight = new BattleCardInstance(Make("novice_knight", "knight", 20), true, 0, 0, cardLevel: 1, skillLevel: 5);
            Assert.AreEqual(CardTriggerAbility.ShieldDiscipline, knight.Ability); Assert.AreEqual(1, knight.AbilityMagnitude);
            int before = knight.CurrentHealth; knight.ApplyDamage(3); Assert.AreEqual(before - 2, knight.CurrentHealth, "first hit reduced by 1, as today");
            Assert.AreEqual(CardTriggerAbility.None, new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: 100, skillLevel: 5).Ability, "a warrior has no trigger with the flag off");
        }

        [Test]
        public void All85CardIds_ResolveToAnArchetype_WithAUnlockLevel_AndTheClassTheArchetypeNeeds()
        {
            List<Card> cards = RealCards();
            Assert.AreEqual(85, cards.Count, "the card database");
            Assert.AreEqual(85, CardSkillCatalog.CardIds.Count, "the skill data");
            foreach (Card c in cards)
            {
                string arch = CardSkillCatalog.ArchetypeOf(c.Id);
                Assert.Contains(arch, Archetypes, c.Id + " has no archetype in Config/card_skills.json");
                Assert.GreaterOrEqual(CardSkillCatalog.UnlockCardLevel(c.Id), 1, c.Id);
                if (arch == CardSkillCatalog.StrategistDraw) Assert.AreEqual(CardClass.Strategist, c.Class, c.Id + " draws on play: must be a Strategist");
                if (arch == CardSkillCatalog.PerfectBackDraw) Assert.AreEqual(CardClass.Perfect, c.Class, c.Id);
            }
            foreach (string id in Named) Assert.AreEqual(CardTriggerAbilities.For(id), CardTriggerAbilities.ForArchetype(CardSkillCatalog.ArchetypeOf(id)), id + ": the named behaviour is kept");
        }

        [Test]
        public void FlagOn_ASkillIsLockedBelowItsDataUnlockLevel_AndOpenFromIt_UpToCardLevel100()
        {
            foreach (string id in CardSkillCatalog.CardIds)
            {
                int unlock = CardSkillCatalog.UnlockCardLevel(id);
                if (unlock > 1) Assert.IsFalse(CardSkillCatalog.Lookup(id, unlock - 1, 5, true).active, id + " below unlock");
                Assert.IsTrue(CardSkillCatalog.Lookup(id, unlock, 1, true).active, id + " at unlock");
                Assert.IsTrue(CardSkillCatalog.Lookup(id, 100, 5, true).active, id + " at card level 100");
                Assert.IsTrue(CardSkillCatalog.Lookup(id, 0, 1, true).active, id + ": no level supplied, no gate");
            }
            Assert.AreEqual((false, 0), CardSkillCatalog.Lookup("not_a_card", 100, 5, true));
        }

        [Test]
        public void Magnitude_NeverDecreasesWithSkillLevel_ForEveryArchetype_AndClamps()
        {
            foreach (string arch in Archetypes)
            {
                int prev = 0;
                for (int sk = 1; sk <= 5; sk++) { int m = CardSkillCatalog.Scalar(arch, sk); Assert.GreaterOrEqual(m, prev, arch + " skill " + sk); Assert.GreaterOrEqual(m, 1, arch); prev = m; }
                Assert.AreEqual(CardSkillCatalog.Scalar(arch, 1), CardSkillCatalog.Scalar(arch, -4), arch + " below range");
                Assert.AreEqual(CardSkillCatalog.Scalar(arch, 5), CardSkillCatalog.Scalar(arch, 99), arch + " above range");
            }
            Assert.AreEqual(1, CardSkillCatalog.ClampSkillLevel(-3)); Assert.AreEqual(5, CardSkillCatalog.ClampSkillLevel(50));
        }

        [Test]
        public void FlagOn_AnyHexSparkCard_GetsTheGenericTrigger_AtItsSkillMagnitude_AndLockedBelowUnlock()
        {
            ReleaseFlags.SetCardSkillsForTests(true);
            Assert.AreEqual("HexSparkDamage", CardSkillCatalog.ArchetypeOf("warrior"));
            int unlock = CardSkillCatalog.UnlockCardLevel("warrior");
            Assert.AreEqual(CardTriggerAbility.HexSpark, new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: unlock, skillLevel: 1).Ability, "a plain warrior now fires Hex Spark");
            if (unlock > 1) Assert.AreEqual(CardTriggerAbility.None, new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: unlock - 1, skillLevel: 5).Ability);
            Assert.AreEqual(CardSkillsV2.PerActivation("HexSparkDamage", 5), new BattleCardInstance(Make("warrior"), true, 0, 0, cardLevel: 100, skillLevel: 5).AbilityMagnitude);      // CR-1988: skills V2 (BS P1927) replaced the old scalar
        }

        [Test]
        public void FlagOn_TheMagnitudeReachesTheBattleEffect()
        {
            ReleaseFlags.SetCardSkillsForTests(true);
            var knight = new BattleCardInstance(Make("novice_knight", "knight", 20), true, 0, 0, cardLevel: 100, skillLevel: 5);
            int before = knight.CurrentHealth; knight.ApplyDamage(5); Assert.AreEqual(before - System.Math.Max(0, 5 - CardSkillsV2.PerActivation("ShieldDiscipline", 5)), knight.CurrentHealth);      // CR-1988: skills V2
            var phoenix = new BattleCardInstance(Make("phoenix", "warrior", 6), true, 0, 0, cardLevel: 100, skillLevel: 5);
            phoenix.ApplyDamage(99); Assert.IsFalse(phoenix.IsAlive, "CR-1988: skills V2 replaced the survive-lethal rule of Ash by a recurring heal (see AshSkillV2Tests)");
        }

        private int DrawsOnPlay(bool flag, int skillLevel)
        {
            ReleaseFlags.SetCardSkillsForTests(flag);
            var go = new GameObject("SkillTests_Battle") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                BattleController c = go.AddComponent<BattleController>();
                List<Card> deck = Enumerable.Range(0, 16).Select(_ => Make("dragonqueen", "strategist")).ToList();
                var eco = new BattleController.MatchEconomy(30, 30, 300);
                c.StartMatch(deck, Enumerable.Range(0, 16).Select(_ => Make("warrior")).ToList(), eco, eco, 1, null, null, null, 5, 5);
                c.PlayerCardLevels = _ => (100, skillLevel);
                c.DealFormationHand(c.PlayerState);
                int before = c.PlayerState.DrawPile.Count;
                Assert.IsTrue(c.TryPlayCard(c.PlayerState, c.PlayerState.Hand[0], Lane.Front));
                return before - c.PlayerState.DrawPile.Count;
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StrategistDraw_ScalesTheClassHook_FlagOffIsExactlyOneCard()
        {
            Assert.AreEqual(1, DrawsOnPlay(false, 5), "flag off: one card, as today");
            Assert.AreEqual(0, DrawsOnPlay(true, 1), "CR-1988: flag on, skill unlocked: skills V2 replaced the draw by Resource at the reinforcement windows (StrategistSkillV2Tests)");
            Assert.AreEqual(0, DrawsOnPlay(true, 5), "flag on, skill level 5: still no draw on play");
        }

        [Test]
        public void MissingSkillLevel_LoadsAsOne_AndTheClampHolds()
        {
            CardProgressionRecord rec = JsonUtility.FromJson<CardProgressionRecord>("{\"cardId\":\"cleric\",\"copyCount\":2,\"cardLevel\":3}");
            Assert.AreEqual(1, rec.skillLevel); Assert.AreEqual(1, rec.SkillLevelClamped);
            Assert.AreEqual(5, new CardProgressionRecord { skillLevel = 99 }.SkillLevelClamped); Assert.AreEqual(1, new CardProgressionRecord { skillLevel = -2 }.SkillLevelClamped);
            Assert.AreEqual(1, new CardProgressionRecord().skillLevel);
        }

        [Test]
        public void ReleaseFlag_ShipsAsConfigured_AndIsOnForTheBeta()
        {
            // CR-1988 (P2108): read the SHIPPED FILE, not ReleaseFlags.Current (in EditMode Current is Defaults(true), where card_skills is false): the file the player build reads says skills are ON for the beta (WH D4, 6d069bf67)
            ReleaseFlags.SetCardSkillsForTests(null);
            TextAsset ta = Resources.Load<TextAsset>("Config/release_flags");
            Assert.IsNotNull(ta);
            Assert.IsTrue(ReleaseFlags.Parse(ta.text).card_skills, "Config/release_flags.json ships card_skills true for the beta");
        }
    }
}
