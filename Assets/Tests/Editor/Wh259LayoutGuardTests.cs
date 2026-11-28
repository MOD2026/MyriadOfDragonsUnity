using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class Wh259LayoutGuardTests
    {
        [Test]
        public void SettingsRailLeavesSpaceForTheArrow()
        {
            Assert.Less(SettingsPresenter.RailLabelRightForTests, 0.9f);
        }

        [Test]
        public void LineupPlaquesHaveRoomForMiddleAndBack()
        {
            Assert.GreaterOrEqual(DeckBuilderPresenter.FormationPlaqueWidthForTests, 150f);
        }

        [Test]
        public void SpellControlChipHasAFullSingleLineField()
        {
            Assert.GreaterOrEqual(SpellLoadoutPickerPresenter.ControlChipWidthForTests, 190f);
        }

        [Test]
        public void CampaignStagePopupUsesApprovedKitPieces()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Frame_StageCard"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Button_Enter_Normal"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Next_Stage_Arrow_Normal"));
        }

        [Test]
        public void AvatarLevelInfoControlHasReadableWidth()
        {
            Assert.GreaterOrEqual(AvatarPresenter.LevelInfoWidthForTests, 240f);
        }
    }
}
