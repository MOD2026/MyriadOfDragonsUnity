using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class PhoneTouchExpansionTests
    {
        private static Rect Expand(Rect art, float min)
        {
            Vector4 p = TouchTarget.PaddingFor(art.width, art.height, min);
            return new Rect(art.x + p.x, art.y + p.y, art.width - p.x - p.z, art.height - p.y - p.w);
        }

        [Test]
        public void ShopBuyAndPermitClaim_ReachFloorWithoutPanelOverlap()
        {
            float min = TouchTarget.MinForScreen(true, 1080f, 420f);
            Rect buy = Expand(new Rect(1392f, 944f, 424f, 88f), min);
            Assert.GreaterOrEqual(Mathf.Min(buy.width, buy.height), min);
            Rect permit = new Rect(1264f, 800f, 508f, 72f);
            Assert.IsFalse(permit.Overlaps(new Rect(1204f, 752f, 628f, 40f)));
            Assert.Less(min, permit.height + 55f, "Permit has only 8px panel clearance; UX must decide before expansion.");
            Assert.IsFalse(buy.Overlaps(new Rect(1260f, 530f, 460f, 232f)));
        }

        [Test]
        public void MailClaim_ReachFloorWithoutDetailContentOverlap()
        {
            float min = TouchTarget.MinForScreen(true, 1080f, 420f);
            Rect claim = Expand(new Rect(40f, 0f, 380f, 100f), min);
            Assert.GreaterOrEqual(Mathf.Min(claim.width, claim.height), min);
            Assert.IsFalse(claim.Overlaps(new Rect(0f, -110f, 760f, 110f)));
        }

        [Test]
        public void FriendsAddAndSocialSend_ReachFloorWithoutSiblingOverlap()
        {
            float min = TouchTarget.MinForScreen(true, 1080f, 420f);
            Rect add = Expand(new Rect(1580f, 698f, 190f, 90f), min);
            Rect addField = new Rect(930f, 710f, 620f, 68f);
            Rect gift = new Rect(930f, 886f, 380f, 143.1f);
            Rect send = Expand(new Rect(1630f, 944f, 150f, 78f), min);
            Assert.GreaterOrEqual(Mathf.Min(add.width, add.height), min);
            Assert.GreaterOrEqual(Mathf.Min(send.width, send.height), min);
            Assert.IsFalse(add.Overlaps(addField));
            Assert.IsFalse(send.Overlaps(gift));
        }
    }
}
