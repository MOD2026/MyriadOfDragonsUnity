using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class Wh256ArtBindingTests
    {
        [Test]
        public void CampaignNodes_UseExistingStateArt()
        {
            Assert.IsNotNull(CampaignMapUiLibrary.LoadNodeSprite(CampaignStageNodeVisualState.Cleared));
            Assert.IsNotNull(CampaignMapUiLibrary.LoadNodeSprite(CampaignStageNodeVisualState.Playable));
            Assert.IsNotNull(CampaignMapUiLibrary.LoadNodeSprite(CampaignStageNodeVisualState.Locked));
        }

        [Test]
        public void DeckStatus_UsesAnExistingReadablePlate()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Toast_Plate"));
        }

        [Test]
        public void Story_UsesTheSharedBodyFontAndPortraitNameArt()
        {
            Assert.IsNotNull(BodyFont.Regular());
            Assert.IsNotNull(Resources.Load<Sprite>("UI/Story3DV1/pieces/Plate_Name_Tab"));
        }
    }
}
