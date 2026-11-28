using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Home cleanup, real EventSystem raycasts: the four pillars and the Shop action are the only content
    /// controls, each owns its own centre point, nothing legacy (tile row, chat panel, HOME/SHOP bars) exists, and a real
    /// click on a pillar reaches its own destination.</summary>
    public sealed class HomeCleanupPlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _eventSystem;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHomeClean_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private IEnumerator OpenHome()
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("HomeCleanES", typeof(EventSystem));
            // A returning player: the Campaign pillar opens Campaign directly instead of first playing the first-run tutorial Story.
            SaveManager.Load();
            SaveManager.SaveData.totalMatches = 1;
            _host = new GameObject("HomeCleanHost");
            _host.AddComponent<HomePagePresenter>().BuildHomePageUIForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static Transform Home() => GameObject.Find("HomePageCanvas").transform;

        private static GameObject TopHit(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            return hits.Count == 0 ? null : hits[0].gameObject;
        }

        private static Vector2 Centre(Transform t) => RectTransformUtility.WorldToScreenPoint(null, t.position);

        [UnityTest]
        public IEnumerator OneHomeRoot_OnlyTheCurrentControlsExist_NoLegacyLayers()
        {
            yield return OpenHome();
            Assert.AreEqual(1, Object.FindObjectsOfType<Canvas>().Count(c => c.name == "HomePageCanvas"), "one Home root");

            var buttons = Home().GetComponentsInChildren<Button>(true).Select(b => b.name).ToArray();
            foreach (string n in HomePrimaryLayout.PillarNames) CollectionAssert.Contains(buttons, n);
            foreach (string n in HomePrimaryLayout.SecondaryNames) CollectionAssert.Contains(buttons, n);
            foreach (Transform t in Home().GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("HomeTile_") || t.name.StartsWith("HomeChatBox") || t.name == "Btn_Home",
                    "retired legacy control/layer present: " + t.name);
            Assert.AreEqual(1, Home().GetComponentsInChildren<Transform>(true).Count(t => t.name == HomePrimaryLayout.Container));
        }

        [UnityTest]
        public IEnumerator EveryPillarAndShop_OwnsItsCentre_AndNoDecorationTakesInput()
        {
            yield return OpenHome();
            foreach (string name in HomePrimaryLayout.PillarNames.Concat(HomePrimaryLayout.SecondaryNames))
            {
                Transform t = Home().GetComponentsInChildren<Transform>(true).First(x => x.name == name);
                GameObject hit = TopHit(Centre(t));
                Assert.NotNull(hit, name + " has a raycast owner at its centre.");
                Assert.AreEqual(name, hit.GetComponentInParent<Button>()?.name, "Centre of " + name + " belongs to " + name);
            }
            foreach (string stripName in new[] { "HomeArtStrip_0", "HomeArtStrip_1", "HomeArtStrip_2" })
                foreach (Graphic g in Home().Find(stripName).GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, "decorative art is non-raycast: " + stripName);
            Assert.IsFalse(Home().Find("Background").GetComponent<Image>().raycastTarget);
        }

        [UnityTest]
        public IEnumerator RealClick_OnCampaignPillar_OpensTheCampaign_WithOneOwner()
        {
            yield return OpenHome();
            Transform pillar = Home().GetComponentsInChildren<Transform>(true).First(x => x.name == HomePrimaryLayout.PillarNames[0]);
            GameObject hit = TopHit(Centre(pillar));
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = Centre(pillar) }, ExecuteEvents.pointerClickHandler);
            yield return null;
            Assert.IsNotNull(GameObject.Find("CampaignMapCanvas"), "The Campaign/Story pillar opens Campaign.");
            Assert.AreEqual(1, Object.FindObjectsOfType<Canvas>().Count(c => c.name == "CampaignMapCanvas"), "one owner per destination");
        }

        private static IEnumerator RealClick(string buttonName)
        {
            Transform t = Home().GetComponentsInChildren<Transform>(true).First(x => x.name == buttonName);
            Vector2 c = Centre(t);
            GameObject hit = TopHit(c);
            Assert.AreEqual(buttonName, hit.GetComponentInParent<Button>()?.name, buttonName + " owns its centre.");
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = c }, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealClick_OnCollection_OpensTheCollectionScreen()
        {
            yield return OpenHome();
            yield return RealClick(HomePrimaryLayout.CollectionButton);
            Assert.IsNotNull(GameObject.Find("CollectionCanvas"), "Home keeps a real route to Collection.");
        }

        [UnityTest]
        public IEnumerator RealClick_OnSocial_OpensTheExistingChatFriendsDrawer()
        {
            yield return OpenHome();
            yield return RealClick(HomePrimaryLayout.SocialButton);
            Assert.IsNotNull(GameObject.Find(ChatSocialPresenter.CanvasName), "Home keeps a real route to Chat/Friends.");
        }
    }
}
