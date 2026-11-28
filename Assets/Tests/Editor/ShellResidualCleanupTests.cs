using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Residual shell-duplicate fixes: Daily Login copy/reward clearance, Battle Pass per-tier XP, Mail claim mask.</summary>
    public class ShellResidualCleanupTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDResid_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void DailyLogin_InProgressQuestCopy_HasNoStateSuffix_AndDay4RewardClearsBanner()
        {
            _host = new GameObject("H");
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Transform c = p.CanvasObjectForTests.transform;
            for (int i = 0; i < 3; i++)
            {
                string t = FindDeep(c, $"QuestRow_{i}").Find("QuestCopy").GetComponent<Text>().text;
                StringAssert.DoesNotContain("IN PROGRESS", t);
            }
            RectTransform status = (RectTransform)(FindDeep(c, "StreakStatus") ?? FindDeep(c, "StreakStatusBar")); // the kit build's bar is a full-panel container; the banner is its status line
            RectTransform reward = (RectTransform)FindDeep(c, "RewardAmount");
            Canvas.ForceUpdateCanvases();
            var s = new Vector3[4]; var r = new Vector3[4];
            status.GetWorldCorners(s); reward.GetWorldCorners(r);
            // Measured layout: the streak banner sits ABOVE the day badges, so the reward under a badge can never reach it.
            var banner = Rect.MinMaxRect(s[0].x, s[0].y, s[2].x, s[2].y);
            var rewardRect = Rect.MinMaxRect(r[0].x, r[0].y, r[2].x, r[2].y);
            Assert.IsFalse(banner.Overlaps(rewardRect), "Day 4 reward must not collide with the streak banner");
        }

        [Test]
        public void BattlePass_PerTierSeasonXpLabels_AreNotDrawn_OnlyTheSingleXpValuesOwnsIt()
        {
            _host = new GameObject("H");
            var bp = _host.AddComponent<BattlePassPresenter>();
            bp.Initialize(null);
            Transform c = bp.CanvasObjectForTests.transform;
            Assert.IsTrue(c.Find("SeasonXpRow/XpValues").GetComponent<Text>().enabled);
            foreach (Text t in c.GetComponentsInChildren<Text>(true))
                if (t.name == "RewardAmount" && t.enabled) Assert.IsFalse(t.text.ToUpperInvariant().Contains("XP"), "per-tier duplicate Season XP label"); // the 3D tier wells show the tier's gold, never XP
            foreach (Text t in c.GetComponentsInChildren<Text>(true))
                if (t.enabled) Assert.IsFalse(t.text.Contains("[") || t.text.Contains("runtime"), t.name + ": " + t.text);
        }

        /// <summary>Social board v2: Mail draws no claim mask (the shell paints no baked action button to hide). Since 8d446fc4 (MS-CC11-053) the
        /// placeholder CLAIM control is removed entirely - attachments and rewards are deliberately absent until a server claim endpoint exists - so the
        /// truthful state is NO claim control at all. Back is present and its callback runs exactly once.</summary>
        [Test]
        public void Mail_HasNoClaimControl_BackPresent_AndBackCallbackIntact()
        {
            _host = new GameObject("H");
            var m = _host.AddComponent<MailInboxPresenter>();
            int backCalls = 0;
            m.Initialize(() => backCalls++);
            Transform c = m.CanvasObjectForTests.transform;

            Assert.IsNull(FindDeep(c, "ShellMask_Claim"), "the v2 board has no baked claim plate, so no mask layer");
            Assert.IsNull(FindDeep(c, "Btn_ClaimAttachment"), "no claim control exists (removed by 8d446fc4; no server claim endpoint)");

            Transform back = FindDeep(c, "Btn_Back");
            Assert.IsNotNull(back);
            Assert.IsTrue(back.GetComponent<Button>().interactable);
            back.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backCalls, "Back keeps its callback, exactly once");
        }

        private static Transform FindDeep(Transform t, string n)
        {
            foreach (Transform x in t.GetComponentsInChildren<Transform>(true)) if (x.name == n) return x;
            return null;
        }
    }
}
