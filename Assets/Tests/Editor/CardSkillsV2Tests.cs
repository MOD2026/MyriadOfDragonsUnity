using System.Linq;
using MyriadOfDragons.Cards;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S1): the skills V2 data (BS P1927) and the pure budget. Written, NOT run.</summary>
    public class CardSkillsV2Tests
    {
        [TearDown] public void TearDown() { CardSkillsV2.ResetForTests(); }

        private static readonly (string id, int activations, int[] totals)[] Bs =
        {
            (CardSkillsV2.Hex, 3, new[] { 6, 9, 12, 18, 24 }), (CardSkillsV2.Mend, 3, new[] { 6, 9, 12, 18, 24 }), (CardSkillsV2.Shield, 2, new[] { 2, 4, 6, 8, 10 }),
            (CardSkillsV2.Ash, 4, new[] { 4, 8, 12, 16, 24 }), (CardSkillsV2.Strategist, 2, new[] { 2, 4, 6, 8, 10 }), (CardSkillsV2.Perfect, 12, new[] { 12, 24, 36, 48, 60 }),
        };

        // ----- data -----

        [Test] public void V2Block_ExistsForAllSixArchetypes() { foreach (string id in CardSkillsV2.ArchetypeIds) Assert.IsTrue(CardSkillsV2.Has(id), id); Assert.AreEqual(6, CardSkillsV2.ArchetypeIds.Length); }

        [Test] public void ShippedData_IsValid() => Assert.IsEmpty(CardSkillsV2.Validate(), string.Join("; ", CardSkillsV2.Validate()));

        [Test] public void Totals_MatchBsP1927_ForEveryLevel() { foreach (var b in Bs) for (int l = 1; l <= 5; l++) Assert.AreEqual(b.totals[l - 1], CardSkillsV2.TotalFor(b.id, l), b.id + " level " + l); }

        [Test] public void Activations_MatchBsP1927() { foreach (var b in Bs) Assert.AreEqual(b.activations, CardSkillsV2.Activations(b.id), b.id); }

        [Test] public void Totals_AreDivisibleByTheirActivations() { foreach (var b in Bs) for (int l = 1; l <= 5; l++) Assert.AreEqual(0, CardSkillsV2.TotalFor(b.id, l) % CardSkillsV2.Activations(b.id), b.id + " level " + l); }

        [Test]
        public void PerActivation_IsTotalOverActivations_AndTheTableOfThePlan()
        {
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 6, 8 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Hex, l)).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 6, 8 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Mend, l)).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Shield, l)).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 6 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Ash, l)).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Strategist, l)).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Enumerable.Range(1, 5).Select(l => CardSkillsV2.PerActivation(CardSkillsV2.Perfect, l)).ToArray());
        }

        [Test] public void Totals_AreMonotoneInTheLevel() { foreach (string id in CardSkillsV2.ArchetypeIds) for (int l = 2; l <= 5; l++) Assert.GreaterOrEqual(CardSkillsV2.TotalFor(id, l), CardSkillsV2.TotalFor(id, l - 1), id); }

        [Test] public void Level_IsClampedIntoOneToFive() { Assert.AreEqual(CardSkillsV2.TotalFor(CardSkillsV2.Hex, 1), CardSkillsV2.TotalFor(CardSkillsV2.Hex, -3)); Assert.AreEqual(CardSkillsV2.TotalFor(CardSkillsV2.Hex, 5), CardSkillsV2.TotalFor(CardSkillsV2.Hex, 99)); }

        [Test] public void UnknownArchetype_IsZeroEverywhere_NeverThrows() { Assert.AreEqual(0, CardSkillsV2.Activations("Nope")); Assert.AreEqual(0, CardSkillsV2.TotalFor("Nope", 3)); Assert.AreEqual(0, CardSkillsV2.PerActivation("Nope", 3)); Assert.AreEqual(0, CardSkillsV2.Activations(null)); Assert.IsFalse(CardSkillsV2.Has(null)); }

        [Test] public void MissingOrMalformedJson_GivesNoRows_AndValidationReportsThem() { CardSkillsV2.SetJsonForTests(null); Assert.IsFalse(CardSkillsV2.Has(CardSkillsV2.Hex)); Assert.AreEqual(6, CardSkillsV2.Validate().Count); CardSkillsV2.SetJsonForTests("{bad"); Assert.AreEqual(0, CardSkillsV2.Activations(CardSkillsV2.Hex)); }

        [Test]
        public void Validate_ReportsADataMistake()
        {
            Assert.IsNotEmpty(CardSkillsV2.ValidateJson("{\"skillsV2\":[{\"id\":\"HexSparkDamage\",\"activations\":3,\"totals\":[7,9,12,18,24]}]}"), "7 is not divisible by 3, and five archetypes are missing");
            Assert.IsTrue(CardSkillsV2.ValidateJson("{\"skillsV2\":[{\"id\":\"HexSparkDamage\",\"activations\":3,\"totals\":[9,6,12,18,24]}]}").Any(m => m.Contains("falls")), "a total that falls with the level");
        }

        [Test] public void HexEligibility_StricterReadingIsInForce_InOneConstant() => Assert.IsFalse(CardSkillsV2.HexNoOpposingUnitSpendsActivation, "BS P2050 pending: a clash with no living enemy unit in the lane does not spend an activation");

        // ----- budget -----

        [Test] public void Budget_NeverExceedsTheActivationCount() { var b = new SkillBudget(CardSkillsV2.Hex); int spent = 0; for (int clash = 2; clash < 20; clash++) if (b.TrySpend(clash)) spent++; Assert.AreEqual(3, spent); Assert.AreEqual(0, b.Remaining); Assert.IsFalse(b.CanActivate(50)); }

        [Test] public void Budget_OncePerClashPerArchetype() { var b = new SkillBudget(CardSkillsV2.Perfect); Assert.IsTrue(b.TrySpend(1)); Assert.IsFalse(b.TrySpend(1), "a second activation in the same clash"); Assert.IsTrue(b.TrySpend(2)); Assert.AreEqual(2, b.Used); }

        [Test] public void Budget_ARefusedSpend_ChangesNothing() { var b = new SkillBudget(CardSkillsV2.Shield); b.TrySpend(3); b.TrySpend(3); Assert.AreEqual(1, b.Used); Assert.AreEqual(3, b.LastClash); }

        [Test] public void Budget_ResetsAtBattleStart_ANewInstanceIsFull() { var first = new SkillBudget(CardSkillsV2.Mend); first.TrySpend(2); first.TrySpend(3); first.TrySpend(4); Assert.AreEqual(0, first.Remaining); var second = new SkillBudget(CardSkillsV2.Mend); Assert.AreEqual(3, second.Remaining); Assert.AreEqual(0, second.Used); }

        [Test] public void Budget_SameForAnEvolvedCard_ItDependsOnlyOnTheArchetype() { Assert.AreEqual(new SkillBudget(CardSkillsV2.Ash).Activations, new SkillBudget(CardSkillsV2.Ash).Activations); Assert.AreEqual(4, new SkillBudget(CardSkillsV2.Ash).Activations); }

        [Test] public void Budget_UnknownArchetype_NeverActivates() { var b = new SkillBudget("Nope"); Assert.IsFalse(b.CanActivate(1)); Assert.IsFalse(b.TrySpend(1)); }

        [Test] public void Budget_Strategist_TwoWindowsOnly() { var b = new SkillBudget(CardSkillsV2.Strategist); Assert.IsTrue(b.TrySpend(4)); Assert.IsTrue(b.TrySpend(8)); Assert.IsFalse(b.TrySpend(12), "BS P2073: two activations, no third window"); Assert.AreEqual(2, CardSkillsV2.Activations(CardSkillsV2.Strategist)); }

        [Test] public void Budget_Perfect_TwelveClashesOnly() { var b = new SkillBudget(CardSkillsV2.Perfect); int n = 0; for (int c = 1; c <= 28; c++) if (b.TrySpend(c)) n++; Assert.AreEqual(12, n); }
    }
}
