using System;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2120: the 1920x1080 beta-release capture order. This is data only; the
    /// existing ModTour runner will consume these names when CC14 authorises TOUR GO.
    /// </summary>
    public static class BetaTourPlan
    {
        public readonly struct Step
        {
            public readonly string Name;
            public readonly string FileName;
            public readonly string Profile;
            public readonly string StageId;
            public readonly string Drive;

            public Step(string name, string fileName, string profile, string stageId, string drive)
            {
                Name = name;
                FileName = fileName;
                Profile = profile;
                StageId = stageId;
                Drive = drive;
            }
        }

        public static readonly Step[] Steps =
        {
            new Step("Home", "01_Home.png", "Review", "", "open Home"),
            new Step("Empire 3D and building detail", "02_Empire3D_BuildingDetail.png", "Review", "", "open Empire 3D; tap a building for detail"),
            new Step("Academy research", "03_AcademyResearch.png", "MaxSkill", "", "open Academy research and select the approved research node"),
            new Step("Guild Hall and guild research", "04_GuildHall_GuildResearch.png", "MaxSkill", "", "open Guild Hall; tap Guild Research"),
            new Step("Collection card with skill row", "05_Collection_CardSkillRow.png", "MaxSkill", "", "open Collection; select a card with its skill row visible"),
            new Step("Deck builder with derived Health", "06_DeckBuilder_DerivedHealth.png", "MaxSkill", "", "open Deck Builder; select a card and show derived Health"),
            new Step("Tutorial 1-1 first clash", "07a_Tutorial_1-1_FirstClash.png", "FreshLevel1", "1-1", "fresh profile; STORY; complete the formation guide; launch 1-1 and stop at first clash"),
            new Step("Tutorial 1-2 first clash", "07b_Tutorial_1-2_FirstClash.png", "FreshLevel1", "1-2", "complete 1-1; launch 1-2 and stop at first clash"),
            new Step("Tutorial 1-3 first clash", "07c_Tutorial_1-3_FirstClash.png", "FreshLevel1", "1-3", "complete 1-2; launch 1-3 and stop at first clash"),
            new Step("Tutorial 1-3 reserve cue at clash 4", "07d_Tutorial_1-3_ReserveClash4.png", "FreshLevel1", "1-3", "continue 1-3 through clash 4 and wait for the reserve cue"),
            new Step("Chapter 1 battle with skill toast", "08_Chapter1Battle_SkillToast.png", "MaxSkill", "1-1", "launch battle; drive to the skill activation/clash-4 toast"),
            new Step("Chapter 3 trickle arrival and Last Stand", "09_Chapter3_Trickle_LastStand.png", "MaxSkill", "3-1", "drive through the reinforcement arrival; exhaust units until Last Stand"),
            new Step("Result screen with card XP rows", "10_Result_CardXpRows.png", "MaxSkill", "1-1", "complete the battle and wait for the Result overlay with card XP rows"),
            new Step("Settings tester-profile picker and feedback", "11_Settings_TesterProfile_Feedback.png", "Review", "", "open Settings; open tester-profile picker and feedback"),
            new Step("Chapter 3 boss second wave", "12_Chapter3Boss_SecondWave.png", "MaxSkill", "3-30", "launch the chapter-3 boss; clear wave one and wait for the second wave"),
        };

        // The source list has 12 logical captures; splitting item 07 into 07a-07d
        // produces 15 physical frame files. Keep this derived from the plan so the
        // completion log cannot claim 13 while three required frames are absent.
        public const int ExpectedFrameCount = 15;

        public static string FailureLine(int stepNumber, string reason)
        {
            return "[TOUR] step " + stepNumber + " failed: " + (reason ?? "unknown reason");
        }

        public static string CompletionLine(int framesPresent)
        {
            return "[TOUR] frames=" + framesPresent + "/" + ExpectedFrameCount;
        }

        public const int Width = 1920;
        public const int Height = 1080;
    }
}
