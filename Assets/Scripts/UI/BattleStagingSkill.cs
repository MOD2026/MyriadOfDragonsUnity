namespace MyriadOfDragons.UI
{
    internal enum SkillShotMode { Full, Short, Reduced, Skip }

    /// <summary>Board-local signature-skill staging timings. The combat result is already resolved; this only describes presentation phases.</summary>
    internal static class BattleStagingSkill
    {
        public const float FullSeconds = 5f;
        public const float ShortSeconds = 1.2f;
        public const float ReducedSeconds = 1.2f;

        public static SkillShotMode DecideMode(bool firstCast, bool skipSetting, bool reducedMotion, bool autoBattle)
        {
            if (skipSetting) return SkillShotMode.Skip;
            if (reducedMotion) return SkillShotMode.Reduced;
            return firstCast && !autoBattle ? SkillShotMode.Full : SkillShotMode.Short;
        }

        public static string PhaseSummary(bool full)
        {
            return full ? "focus=400,charge=900,delivery=1400,impact=800,state=700,return=800" : "focus=250,charge=150,delivery=400,impact=300,state=100,return=0";
        }
    }
}
