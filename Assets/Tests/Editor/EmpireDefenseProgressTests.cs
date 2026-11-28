using System;
using System.IO;
using MyriadOfDragons.EmpireDefense;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2606: applying the first-clear reward. A first win pays once per difficulty, a repeat clear pays nothing, a loss pays nothing and clears nothing. Gems never change.</summary>
    public sealed class EmpireDefenseProgressTests
    {
        private string _file; private readonly EmpireDefenseConfig _cfg = EmpireDefenseConfig.Default();

        [SetUp] public void SetUp() { _file = Path.Combine(Path.GetTempPath(), "ed_progress_" + Guid.NewGuid().ToString("N") + ".json"); EmpireDefenseProgress.PathOverrideForTests = _file; }
        [TearDown] public void TearDown() { EmpireDefenseProgress.PathOverrideForTests = null; try { if (File.Exists(_file)) File.Delete(_file); } catch (Exception) { } }

        [Test] public void FirstClearPaysOnce_RepeatPaysNothing()
        {
            var p = new PlayerProfile { gold = 0, gems = 7 }; p.constructionMaterials = 0;
            EmpireDefenseReward first = EmpireDefenseProgress.Apply(p, _cfg, 0, EmpireDefenseOutcome.Won);
            Assert.AreEqual(100, first.Gold); Assert.AreEqual(50, first.Materials);
            Assert.AreEqual(100, p.gold); Assert.AreEqual(50, p.constructionMaterials); Assert.AreEqual(7, p.gems);
            Assert.IsTrue(EmpireDefenseProgress.IsCleared(0));
            EmpireDefenseReward repeat = EmpireDefenseProgress.Apply(p, _cfg, 0, EmpireDefenseOutcome.Won);
            Assert.IsTrue(repeat.IsEmpty); Assert.AreEqual(100, p.gold); Assert.AreEqual(50, p.constructionMaterials);
        }

        [Test] public void LossPaysNothing_AndDoesNotCountAsAClear()
        {
            var p = new PlayerProfile { gold = 0 };
            Assert.IsTrue(EmpireDefenseProgress.Apply(p, _cfg, 1, EmpireDefenseOutcome.Lost).IsEmpty);
            Assert.AreEqual(0, p.gold); Assert.AreEqual(0, p.constructionMaterials); Assert.IsFalse(EmpireDefenseProgress.IsCleared(1));
            Assert.Greater(EmpireDefenseProgress.Apply(p, _cfg, 1, EmpireDefenseOutcome.Won).Gold, 0);      // the win after the loss is still a first clear
        }

        [Test] public void EachDifficultyPaysItsOwnFirstClear_AndRisesWithDifficulty()
        {
            var p = new PlayerProfile { gold = 0 }; int last = 0;
            for (int d = 0; d < 3; d++)
            {
                int before = p.gold; EmpireDefenseReward r = EmpireDefenseProgress.Apply(p, _cfg, d, EmpireDefenseOutcome.Won);
                Assert.Greater(r.Gold, last); Assert.AreEqual(before + r.Gold, p.gold); Assert.AreEqual(0, r.Gems); last = r.Gold;
            }
            Assert.IsTrue(EmpireDefenseProgress.IsCleared(0) && EmpireDefenseProgress.IsCleared(1) && EmpireDefenseProgress.IsCleared(2));
        }

        [Test] public void ClearsLiveInTheirOwnFile_NotInTheProfile()
        {
            Assert.IsFalse(File.Exists(_file)); EmpireDefenseProgress.Apply(new PlayerProfile(), _cfg, 0, EmpireDefenseOutcome.Won); Assert.IsTrue(File.Exists(_file));
        }
    }
}
