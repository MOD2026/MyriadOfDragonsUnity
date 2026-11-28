using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-142: written, NOT run. The quote's target is always current+1 and no building text names a level below the current one; the Next row always has an honest line; Avatar text rects do not overlap.</summary>
    public class EmpireBuildingDetailTruthTests
    {
        [Test]
        public void EveryBuildingAtEveryLevel_QuoteTargetIsCurrentPlusOne_OrMaxAtTop()
        {
            foreach (EmpireBuildingDefinition def in EmpireBuildingRoster.Buildings)
            {
                if (!def.HasUpgradeLadder) continue;
                for (int lv = 1; lv <= PlayerEmpireData.MaxCastleLevel; lv++)
                {
                    var p = new PlayerProfile { castleLevel = lv };
                    EmpireBuildingLevels.SetLevel(p, def.Kind, lv);
                    EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, def.Kind);
                    if (lv >= PlayerEmpireData.MaxCastleLevel) { Assert.AreEqual(EmpireUpgradeBlock.MaxLevel, q.Block, def.Kind + " " + lv); continue; }
                    if (q.Block == EmpireUpgradeBlock.NotYetAvailable) continue;
                    if (def.Kind == EmpireBuildingKind.Barracks)
                    {
                        // D313 / CR-203: Barracks upgrades are bought by paid milestone, so the quote is the NEXT paid milestone above the current level (never +1, never at or below it)
                        Assert.AreEqual(PlayerEmpireData.NextPaidBarracksMilestone(lv), q.TargetLevel, def.Kind + " at " + lv);
                        Assert.Greater(q.TargetLevel, lv, def.Kind + " at " + lv);
                    }
                    else if (def.Kind == EmpireBuildingKind.Gate)
                    {
                        // CR-528: the Gate is bought by paid milestone too (EmpireConstructionRules.TryStart uses NextPaidGateMilestone), so its quote is that milestone, never +1
                        Assert.AreEqual(PlayerEmpireData.NextPaidGateMilestone(lv), q.TargetLevel, def.Kind + " at " + lv);
                        Assert.Greater(q.TargetLevel, lv, def.Kind + " at " + lv);
                    }
                    else Assert.AreEqual(lv + 1, q.TargetLevel, def.Kind + " at " + lv);
                }
            }
        }

        [Test]
        public void TheNextEffectRow_IsAlwaysAnHonestNonEmptyLine_NeverALowerLevel()
        {
            foreach (EmpireBuildingDefinition def in EmpireBuildingRoster.Buildings)
                for (int lv = 1; lv <= PlayerEmpireData.MaxCastleLevel; lv++)
                {
                    var p = new PlayerProfile { castleLevel = lv };
                    EmpireBuildingLevels.SetLevel(p, def.Kind, lv);
                    string line = EmpireBuildingDetailCopy.FormatNextEffect(def.Kind, p);
                    Assert.IsFalse(string.IsNullOrEmpty(line), def.Kind + " " + lv);
                    var m = System.Text.RegularExpressions.Regex.Match(line, @"Level (\d+)");
                    if (m.Success) Assert.Greater(int.Parse(m.Groups[1].Value), lv, def.Kind + " " + lv + ": " + line);
                }
        }

        [Test]
        public void AvatarTextRects_AreBelowTheFigure_AndDoNotOverlapEachOther()
        {
            Rect[] text = { Avatar3DLayout.NameLine, Avatar3DLayout.CosmeticLine, Avatar3DLayout.NoticeLine };
            foreach (Rect r in text) { Assert.GreaterOrEqual(r.yMin, Avatar3DLayout.FigureBox.yMax); Assert.LessOrEqual(r.yMax, 1080f); Assert.GreaterOrEqual(r.height, 18f); }
            for (int i = 0; i < text.Length; i++)
                for (int j = i + 1; j < text.Length; j++) Assert.IsFalse(text[i].Overlaps(text[j]), i + " vs " + j);
            Assert.IsFalse(Avatar3DLayout.Strip.Overlaps(Avatar3DLayout.NameLine));
        }
    }
}
