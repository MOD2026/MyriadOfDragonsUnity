using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-83: VIEW REWARDS on the Frontier Rankings board opens the rewards popup (rules from Guild_Competition_Rewards_v1); it is no longer an empty handler. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class RankingRewardsTests
    {
        private GameObject _host;

        [TearDown] public void TearDown() { if (_host != null) Object.DestroyImmediate(_host); }

        private Transform Kit(int tab = 0)
        {
            _host = new GameObject("RankingsHost", typeof(RectTransform));
            FrontierRankingsBoardKit.Build(_host.transform, tab);
            return _host.transform.Find("RankingsKit");
        }

        [Test]
        public void ViewRewards_HasAHandler_AndOpensThePopup()
        {
            Transform kit = Kit();
            Button vr = kit.Find("Btn_ViewRewards").GetComponent<Button>();
            Assert.IsNull(kit.Find(RankingRewardsPopup.Name));
            vr.onClick.Invoke();
            Assert.IsNotNull(kit.Find(RankingRewardsPopup.Name), "the button opens the rewards popup");
        }

        [Test]
        public void ThePopup_ShowsTheLitBoardsRule_AndTheFourRankBandLines()
        {
            Transform kit = Kit(2);
            kit.Find("Btn_ViewRewards").GetComponent<Button>().onClick.Invoke();
            Transform popup = kit.Find(RankingRewardsPopup.Name);
            Assert.AreEqual(RankingRewardsPopup.BoardRule(2), popup.Find("BoardRule").GetComponent<Text>().text);
            for (int i = 0; i < 4; i++) Assert.IsFalse(string.IsNullOrEmpty(popup.Find("Band_" + i).GetComponent<Text>().text), "band line " + i);
            Assert.IsNotNull(popup.Find("Btn_Close"));
        }

        [Test]
        public void EachBoardHasItsRule_AndTheFirstFourDiffer()
        {
            var rules = Enumerable.Range(0, 5).Select(RankingRewardsPopup.BoardRule).ToArray();
            foreach (string r in rules) Assert.IsFalse(string.IsNullOrEmpty(r));
            Assert.AreEqual(4, rules.Take(4).Distinct().Count());
        }

        [Test]
        public void CloseAndTheDim_BothDismiss()
        {
            Transform kit = Kit();
            Button vr = kit.Find("Btn_ViewRewards").GetComponent<Button>();
            vr.onClick.Invoke();
            kit.Find(RankingRewardsPopup.Name + "/Btn_Close").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(kit.Find(RankingRewardsPopup.Name));
            vr.onClick.Invoke();
            kit.Find(RankingRewardsPopup.Name + "/Dim").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(kit.Find(RankingRewardsPopup.Name));
        }

        [Test]
        public void ThePopup_BodyDoesNotCloseOnItsOwnTaps()
        {
            Transform kit = Kit();
            kit.Find("Btn_ViewRewards").GetComponent<Button>().onClick.Invoke();
            Transform popup = kit.Find(RankingRewardsPopup.Name);
            Assert.IsNull(popup.GetComponent<Button>(), "no click on the root");
            Assert.IsTrue(popup.Find("Plate").GetComponent<Image>().raycastTarget);
        }
    }
}
