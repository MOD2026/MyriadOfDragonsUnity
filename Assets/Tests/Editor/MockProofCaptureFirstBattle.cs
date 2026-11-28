using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2663: the first campaign battle (stage 1-1, a fresh profile) at the owner's window (1257 x 707) and at 1920: the formation screen, then a card tap and a lane tap through the real handlers, each captured. Owner_ captures only.</summary>
    public partial class MockProofCapture
    {
        private GameBootstrap FirstBattle(int w, int h)
        {
            var b = SpawnBattle(10, 1);
            b.ApplyBattleLayoutProfileForTests(w, h);      // the compact profile of the owner's window
            var stage = CampaignMapPresenter.GetStageForTests("1-1");
            if (stage != null) b.SetPendingCampaignStageForNextMatch(stage);
            return b;
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_FirstBattleFormation(int w, int h) => OwnerRun("firstbattle_formation", w, h, false, () => { var b = FirstBattle(w, h); return GameObject.Find("Canvas"); });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_FirstBattleCardTapped(int w, int h) => OwnerRun("firstbattle_cardtap", w, h, false, () =>
        {
            var b = FirstBattle(w, h);
            Card card = b.Battle.PlayerState.Hand.FirstOrDefault(c => c.ResourceCost <= b.Battle.PlayerState.Resource);
            Assert.IsNotNull(card, "a playable card is in the hand");
            b.HandCardPressedForTests(card);
            return GameObject.Find("Canvas");
        });

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_FirstBattleLaneTapped(int w, int h) => OwnerRun("firstbattle_lanetap", w, h, false, () =>
        {
            var b = FirstBattle(w, h);
            Card card = b.Battle.PlayerState.Hand.FirstOrDefault(c => c.ResourceCost <= b.Battle.PlayerState.Resource);
            Assert.IsNotNull(card, "a playable card is in the hand");
            int before = b.Battle.PlayerState.Hand.Count;
            b.HandCardPressedForTests(card);
            b.LanePressedForTests(Lane.Front);
            UnityEngine.Debug.Log("[P2663] hand " + before + " -> " + b.Battle.PlayerState.Hand.Count + " resource=" + b.Battle.PlayerState.Resource);
            return GameObject.Find("Canvas");
        });
    }
}
