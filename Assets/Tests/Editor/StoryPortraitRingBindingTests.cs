using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class StoryPortraitRingBindingTests
    {
        [Test]
        public void StoryPortraitRing_UsesTheApprovedMaskSprite()
        {
            Sprite expected = Resources.Load<Sprite>("UI/Story3DV1/pieces/Ring_Portrait");
            Assert.IsNotNull(expected, "Setup: Story3DV1 Ring_Portrait must exist.");
            Assert.AreSame(expected, MyriadOfDragons.Story.StoryOverlayPresenter.PortraitRingSpriteForTests,
                "Story portrait crop must be bound to Ring_Portrait.");
        }
    }
}
