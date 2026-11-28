using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class Mt153StringUsageTests
    {
        [Test]
        public void Mt153Keys_AreUsedByTheirPlayerFacingCallSites()
        {
            string root = Application.dataPath;
            string battlePass = File.ReadAllText(Path.Combine(root, "Scripts/UI/BattlePassPresenter.Kit3D.cs"));
            string daily = File.ReadAllText(Path.Combine(root, "Scripts/UI/DailyLoginQuestsPresenter.cs"));
            string dailyKit = File.ReadAllText(Path.Combine(root, "Scripts/UI/DailyLoginQuestsPresenter.Kit.cs"));
            string settings = File.ReadAllText(Path.Combine(root, "Scripts/UI/SettingsPresenter.cs"));
            foreach (string key in new[]
            {
                "battlepasspresenter_kit3d.tier_n", "dailyloginquestspresenter_kit.quest_n",
                "dailyloginquestspresenter_kit.quest_reward_line", "dailyloginquestspresenter.reward_gold",
                "dailyloginquestspresenter.reward_materials", "dailyloginquestspresenter.reward_stamina",
                "dailyloginquestspresenter.reward_xp", "dailyloginquestspresenter.quest_xp", "settings.version"
            })
                Assert.IsTrue(battlePass.Contains(key) || daily.Contains(key) || dailyKit.Contains(key) || settings.Contains(key), key);
        }
    }
}
