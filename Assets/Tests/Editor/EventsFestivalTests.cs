using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-69 item 2: the festival Events screen without boxes; every part is a control. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class EventsFestivalTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDEvents_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            ReviewBuild.SetOverrideForTests(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private EventsPresenter Open(System.Action onPass = null)
        {
            var go = new GameObject("EventsHost");
            _spawned.Add(go);
            var p = go.AddComponent<EventsPresenter>();
            p.Initialize(() => { }, (out string name, out string countdown) => { name = "Moonlit Festival"; countdown = "Ends in 2d 4h"; return true; }, onPass ?? (() => { }));
            return p;
        }

        private static Transform Layer(EventsPresenter p) => p.CanvasObjectForTests.transform.Find("EventsReviewLayer");

        [Test]
        public void TheRewardStates_FollowTheOrder_ClaimedThenOneClaimThenLocked()
        {
            var taken = new[] { true, true, false, false, false, false };
            Assert.AreEqual(EventsPresenter.RewardState.Claimed, EventsPresenter.StateOf(taken, 1));
            Assert.AreEqual(EventsPresenter.RewardState.Claim, EventsPresenter.StateOf(taken, 2));
            Assert.AreEqual(EventsPresenter.RewardState.Locked, EventsPresenter.StateOf(taken, 3));
            Assert.AreEqual(EventsPresenter.RewardState.Claim, EventsPresenter.StateOf(new bool[6], 0), "the first reward is claimable when nothing is taken");
        }

        [Test]
        public void ThereAreNoBoxes_AroundTheRewards_ThePassOrTheLeaderboard()
        {
            EventsPresenter p = Open();
            Transform layer = Layer(p);
            Assert.IsNotNull(layer);
            foreach (Transform t in layer.GetComponentsInChildren<Transform>(true))
            {
                StringAssert.DoesNotContain("RewardTile_", t.name, "no reward tile frame");
                StringAssert.DoesNotContain("PassCard", t.name);
                StringAssert.DoesNotContain("PassBack", t.name);
                StringAssert.DoesNotContain("LeaderBack", t.name);
                Assert.AreNotEqual("Leaderboard", t.name, "no leaderboard frame");
                StringAssert.DoesNotContain("LbRow_", t.name.Replace("Btn_LbRow_", string.Empty), "no row plates");
            }
        }

        [Test]
        public void SixRewards_EachAPortraitIconWithAStatePill()
        {
            EventsPresenter p = Open();
            Transform layer = Layer(p);
            for (int i = 0; i < 6; i++)
            {
                Assert.IsNotNull(layer.Find("RewardArt_" + i), "icon " + i);
                Assert.IsTrue(layer.Find("RewardPill_" + i) != null || layer.Find("Btn_RewardClaim_" + i) != null, "pill " + i);
            }
            Assert.IsNotNull(layer.Find("Btn_RewardClaim_2"), "the third reward is claimable");
            Assert.IsNull(layer.Find("Btn_RewardClaim_3"), "the fourth is locked");
        }

        [Test]
        public void Claim_ClaimsIt_AndOpensTheNext()
        {
            EventsPresenter p = Open();
            Layer(p).Find("Btn_RewardClaim_2").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(EventsPresenter.RewardState.Claimed, p.RewardStateForTests(2));
            Assert.AreEqual(EventsPresenter.RewardState.Claim, p.RewardStateForTests(3));
            Assert.IsNotNull(Layer(p).Find("Btn_RewardClaim_3"), "the next reward now has a CLAIM");
            Assert.IsFalse(p.ClaimRewardForTests(5), "a locked reward cannot be claimed");
        }

        [Test]
        public void Open_OpensThePassPopup()
        {
            int opened = 0;
            EventsPresenter p = Open(() => opened++);
            Layer(p).Find("Btn_BattlePass").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, opened);
        }

        [Test]
        public void ALeaderboardRow_OpensTheProfilePopup_WithRankNameAndScore_AndItCloses()
        {
            EventsPresenter p = Open();
            Layer(p).Find("Btn_LbRow_1").GetComponent<Button>().onClick.Invoke();
            GameObject popup = p.ProfilePopupForTests;
            Assert.IsNotNull(popup);
            Assert.AreEqual("Kaelthar", popup.transform.Find("PlayerName").GetComponent<Text>().text);
            StringAssert.Contains("2", popup.transform.Find("Rank").GetComponent<Text>().text);
            StringAssert.Contains("301", popup.transform.Find("Score").GetComponent<Text>().text);
            popup.transform.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(p.CanvasObjectForTests.transform.Find(PlayerProfilePopup.Name));
        }

        [Test]
        public void TheLeaderboard_IsAPlainList_ThreeRows_RankNameScore()
        {
            EventsPresenter p = Open();
            Transform layer = Layer(p);
            for (int i = 0; i < 3; i++)
            {
                Transform row = layer.Find("Btn_LbRow_" + i);
                Assert.IsNotNull(row, "row " + i);
                Assert.IsNotNull(row.Find("Name")); Assert.IsNotNull(row.Find("Score"));
                Assert.IsTrue(row.Find("Medal") != null || row.Find("Rank") != null, "rank " + i);
                Assert.IsNull(row.GetComponent<Image>().sprite, "no row plate art");
            }
        }
    }
}
