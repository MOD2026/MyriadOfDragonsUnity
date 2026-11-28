using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class SkillResearchIconMappingsTests
    {
        [Test]
        public void EveryApprovedArchetypeHasAnIcon()
        {
            foreach (string archetype in new[] { "HexSparkDamage", "ShieldDiscipline", "BattleMend", "StrategistDraw", "PerfectBackDraw", "AshRebirth" })
                Assert.IsNotEmpty(SkillResearchIconMappings.ArchetypeIconName(archetype), archetype);
            Assert.AreEqual("Strategist_Resource_Gain", SkillResearchIconMappings.ArchetypeIconName("StrategistDraw"));
            Assert.AreEqual("Perfect_Back_Energy_Gain", SkillResearchIconMappings.ArchetypeIconName("PerfectBackDraw"));
        }

        [Test]
        public void EveryApprovedBranchHasAnIcon()
        {
            foreach (string branch in new[] { "CapacitySupport", "ConstructionPlanning", "CodexAccess", "ExpeditionUtility" })
                Assert.IsNotEmpty(SkillResearchIconMappings.ResearchBranchIconName(branch), branch);
            Assert.AreEqual("CG-01_Builders_Accounting", SkillResearchIconMappings.ResearchNodeIconName("CG-01"));
            Assert.AreEqual("CG-02_Royal_Ledger", SkillResearchIconMappings.ResearchNodeIconName("CG-02"));
        }

        [Test]
        public void UnknownMappingsAreEmpty()
        {
            Assert.IsEmpty(SkillResearchIconMappings.ArchetypeIconName("unknown"));
            Assert.IsEmpty(SkillResearchIconMappings.ResearchBranchIconName("unknown"));
        }
    }
}
