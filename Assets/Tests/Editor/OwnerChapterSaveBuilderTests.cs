using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
public sealed class OwnerChapterSaveBuilderTests
{
    private const string Output = @"C:\Users\zihan\.codex\OWNER_SAVES_2026-11-02";

    [Test]
    public void WriteOwnerChapterStartSaves()
    {
        Directory.CreateDirectory(Output);
        Write("save_ch2_start.json", 2, 3);
        Write("save_ch3_start.json", 3, 6);
        File.WriteAllText(Path.Combine(Output, "README.txt"),
            "1. Close the game.\r\n" +
            "2. Copy into %USERPROFILE%\\AppData\\LocalLow\\DefaultCompany\\Myriad of Dragons\\ (the Windows persistent-data folder; the file name is player_profile.json).\r\n" +
            "3. Back up the old player_profile.json by renaming it.\r\n" +
            "4. Rename the chosen save file to player_profile.json and copy it into that folder.\r\n" +
            "5. Start the game.\r\n\r\n" +
            "Proof: save_ch2_start loads at Chapter 2 / Gate 3; save_ch3_start loads at Chapter 3 / Gate 6.\r\n");
    }

    private static void Write(string name, int chapter, int gate)
    {
        PlayerProfile p = DemoReviewProfile.Build();
        p.gateLevel = gate;
        p.castleLevel = Math.Max(p.castleLevel, PlayerEmpireData.MinimumCastleForGateLevel(gate));
        p.unlockedStageIds = new List<string>();
        p.claimedStageRewardIds = new List<string>();
        foreach (CampaignStageData s in MyriadOfDragons.UI.CampaignMapPresenter.GetAllStagesForTests())
        {
            int dash = s.stageId.IndexOf('-');
            if (dash <= 0 || !int.TryParse(s.stageId.Substring(0, dash), out int c) || c > chapter) continue;
            p.unlockedStageIds.Add(s.stageId);
            if (c < chapter) p.claimedStageRewardIds.Add(s.stageId);
        }
        p.stamina = p.maxStamina;
        File.WriteAllText(Path.Combine(Output, name), SaveSystem.Serialize(p));
    }
}
}
