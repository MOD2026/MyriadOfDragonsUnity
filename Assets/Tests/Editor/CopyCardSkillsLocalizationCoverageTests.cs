using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

public sealed class CopyCardSkillsLocalizationCoverageTests
{
    private static readonly string[] CsvKeys =
    {
        "skill.hex_spark_damage.name", "skill.hex_spark_damage.desc", "skill.shield_discipline.name", "skill.shield_discipline.desc", "skill.battle_mend.name", "skill.battle_mend.desc", "skill.strategist_draw.name", "skill.strategist_draw.desc", "skill.perfect_back_draw.name", "skill.perfect_back_draw.desc", "skill.ash_rebirth.name", "skill.ash_rebirth.desc", "skill.ash_rebirth.hint", "coach.reinforce.reserve_ready",
        "skill.flavour.HexSparkDamage.Andras", "skill.flavour.HexSparkDamage.Ktini", "skill.flavour.HexSparkDamage.Pnevmas", "skill.flavour.ShieldDiscipline.Andras", "skill.flavour.ShieldDiscipline.Ktini", "skill.flavour.ShieldDiscipline.Pnevmas", "skill.flavour.BattleMend.Andras", "skill.flavour.BattleMend.Ktini", "skill.flavour.BattleMend.Pnevmas", "skill.flavour.StrategistDraw.Andras", "skill.flavour.StrategistDraw.Ktini", "skill.flavour.StrategistDraw.Pnevmas", "skill.flavour.PerfectBackDraw.Andras", "skill.flavour.PerfectBackDraw.Ktini", "skill.flavour.PerfectBackDraw.Pnevmas", "skill.flavour.AshRebirth.Andras", "skill.flavour.AshRebirth.Ktini", "skill.flavour.AshRebirth.Pnevmas",
        "card.skill_locked", "card.skill_level", "research.cs_01.name", "research.cs_01.effect", "research.cs_02.name", "research.cs_02.effect", "research.cs_03.name", "research.cs_03.effect", "research.cp_01.name", "research.cp_01.effect", "research.cp_02.name", "research.cp_02.effect", "research.cp_03.name", "research.cp_03.effect", "research.eu_01.name", "research.eu_01.effect", "research.eu_02.name", "research.eu_02.effect", "research.eu_03.name", "research.eu_03.effect",
        "building.storage.effect", "building.quarry.effect", "building.traininggrounds.effect", "building.academy.effect", "building.treeofknowledge.effect", "building.prison.effect", "building.embassy.effect", "building.guildhall.effect", "battle.skill.hex_spark_damage.toast", "battle.skill.shield_discipline.toast", "battle.skill.battle_mend.toast", "battle.skill.strategist_draw.toast", "battle.skill.perfect_back_draw.toast", "battle.skill.ash_rebirth.toast", "battle.last_stand.banner", "battle.reinforcement.badge"
    };

    [Test]
    public void CorrectedCopyKeysExistInEnglishMalayAndChineseWithoutDraftMarkers()
    {
        foreach (string language in new[] { "en", "ms", "zh-Hans" })
        {
            TextAsset asset = Resources.Load<TextAsset>("Localization/" + language);
            Assert.IsNotNull(asset, language);
            System.Collections.Generic.Dictionary<string, string> table = StringTable.Parse(asset.text);
            foreach (string key in CsvKeys)
            {
                Assert.IsTrue(table.ContainsKey(key), language + " lacks " + key);
                StringAssert.DoesNotContain("[DRAFT]", table[key], language + " " + key);
            }
        }
    }
}
