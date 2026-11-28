using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC11-GUI-BIND-001 F3: Guild Hall entry copy / action-button parity / exit ownership and the Management empty state.</summary>
    public class GuildHallCleanArtTests
    {
        private static readonly Rect Safe = new Rect(48f, 32f, 1824f, 1016f);
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        private sealed class PendingGateway : ICc10FrontierGateway
        {
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase =>
                new TaskCompletionSource<T>().Task;
        }

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDGuildCleanArt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        // Pixel rect (top-left origin, 1920x1080) of a full-canvas-anchored rect with zero offsets (entry screen convention).
        private static Rect NormPx(RectTransform r) => new Rect(
            r.anchorMin.x * 1920f, (1f - r.anchorMax.y) * 1080f,
            (r.anchorMax.x - r.anchorMin.x) * 1920f, (r.anchorMax.y - r.anchorMin.y) * 1080f);

        // Pixel rect of a top-left-anchored, top-left-pivot rect (Management convention), relative to its parent's top-left.
        private static Rect TopLeftPx(RectTransform r) => new Rect(r.anchoredPosition.x, -r.anchoredPosition.y, r.sizeDelta.x, r.sizeDelta.y);

        private static bool Inside(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMax <= outer.yMax + 0.01f;

        private GuildHallEntryPresenter OpenEntry(System.Action onBack = null)
        {
            var go = new GameObject("GuildEntryHost"); _spawned.Add(go);
            var p = go.AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack);
            return p;
        }

        [Test]
        public void Entry_StatusCopy_IsTruthful_NoGoldClaim_AndReadableInsideSafeArea()
        {
            StringAssert.DoesNotContain("Gold", GuildHallEntryOpenValues.PlayerStatus);
            GuildHallEntryPresenter p = OpenEntry();
            Assert.AreEqual("Guild features open later.", p.PortraitStatusForTests.text);
            foreach (Text t in p.CanvasObjectForTests.GetComponentsInChildren<Text>(true))
                StringAssert.DoesNotContain("Gold", t.text);
            Rect r = NormPx(p.PortraitStatusForTests.rectTransform);
            Assert.IsTrue(Inside(r, Safe), r.ToString());
            Assert.Greater(p.PortraitStatusForTests.fontSize, 0);
            Assert.IsFalse(p.PortraitStatusForTests.raycastTarget);
        }

        [Test]
        public void Entry_ManagementAndExpedition_MeetMinimumHit_InsideSafeArea_AndDecorationNeverRaycasts()
        {
            GuildHallEntryPresenter p = OpenEntry();
            Transform panel = p.CanvasObjectForTests.transform.Find("EntryPanel");
            var m = (RectTransform)panel.Find("Tile_Management");
            var e = (RectTransform)panel.Find("Btn_EntryAction");
            Rect mr = NormPx(m), er = NormPx(e);
            Assert.GreaterOrEqual(mr.width, 56f); Assert.GreaterOrEqual(mr.height, 56f);
            Assert.GreaterOrEqual(er.width, 56f); Assert.GreaterOrEqual(er.height, 56f);
            Assert.IsTrue(Inside(mr, Safe) && Inside(er, Safe));
            Assert.AreEqual("GUILD EXPEDITION", e.Find("Text").GetComponent<Text>().text);
            Assert.GreaterOrEqual(e.Find("Text").GetComponent<Text>().fontSize, 22);
            Assert.IsNotNull(m.GetComponent<Button>()); Assert.IsNotNull(e.GetComponent<Button>());
            foreach (RectTransform root in new[] { m, e })
                foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
                    if (g.gameObject != root.gameObject)
                        Assert.IsFalse(g.raycastTarget, g.name + " is decoration and must not raycast");
        }

        [Test]
        public void Entry_ExactlyOneRuntimeExitOwner_Back_AndBakedXNeverRaycasts()
        {
            bool backed = false;
            GuildHallEntryPresenter p = OpenEntry(() => backed = true);
            Transform canvas = p.CanvasObjectForTests.transform;
            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            var expected = new System.Collections.Generic.List<string>
            {
                "Btn_Back", "Btn_EntryAction", "Btn_Nav_Home", "Tile_Management", "Tile_Research", "Tile_GuildStore", "Tile_Rankings",
                "Btn_Offices", // WH-64: the OFFICES kit button (a real route to Guild Management > Offices)
            };
#if MOD_DEMO_DATA
            // DEAD-13/14/15: Donations, Embassy Help and the info "i" exist only in the demo build (tagged DEMO DATA). No "+" anywhere (DUP-12).
            expected.AddRange(new[] { "Btn_OfficeInfo", "Tile_Donations", "Tile_EmbassyHelp" });
#endif
            CollectionAssert.AreEquivalent(expected, buttons.Select(b => b.name).ToArray(),
                "Guild Landing: the Back, the MANAGEMENT/Research/Store/Rankings tiles, GUILD EXPEDITION and the nav Home; chat/Quests/Events/Mail/More exist only when a Home host is present.");
            Image shell = canvas.Find("Background").GetComponent<Image>();
            Assert.IsFalse(shell.raycastTarget, "The shell art (with its baked X) must not capture taps.");
            canvas.Find("GuildHallHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(backed);
        }

        [Test]
        public void Entry_ExpeditionAndManagement_RealHandlersFire()
        {
            GuildHallEntryPresenter p = OpenEntry();
            GameObject host = p.gameObject;
            p.CanvasObjectForTests.transform.Find("EntryPanel/Btn_EntryAction").GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(host.GetComponent<GuildExpeditionPresenter>(), "EXPEDITION must still open Guild Expedition.");
            Object.DestroyImmediate(host.GetComponent<GuildExpeditionPresenter>());

            GuildHallEntryPresenter p2 = OpenEntry();
            p2.CanvasObjectForTests.transform.Find("EntryPanel/Tile_Management").GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(p2.gameObject.GetComponent<GuildHallManagementPresenter>(), "MANAGEMENT must still open Guild Management.");
        }

        [Test]
        public void Management_NoGuild_TextIsCentredInsideTheFrame_AndNavButtonsRemain()
        {
            var go = new GameObject("MgmtHost"); _spawned.Add(go);
            var m = go.AddComponent<GuildHallManagementPresenter>();
            bool backed = false;
            m.Initialize(() => backed = true, new Cc10FrontierClient(new PendingGateway()));
            Assert.AreEqual("Loading...", m.StatusTextForTests, "A read that has not answered is Loading - never claimed as 'No guild'.");

            RectTransform root = m.RootForTests;
            // WH-64: the load state is ONE kit row (Body/StatusPlate, GuildMembers3DV1 Row_Member) with the message in a field of it
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f); // the screen is laid out for the 1920x1080 reference
            Canvas.ForceUpdateCanvases();
            RectTransform plate = (RectTransform)root.Find("Body/StatusPlate");
            Assert.IsNotNull(plate, "the status plate (a kit row)");
            Text status = plate.Find("Status").GetComponent<Text>();
            Assert.AreEqual("Loading...", status.text);
            var corners = new Vector3[4];
            plate.GetWorldCorners(corners);
            Vector3 bl = root.InverseTransformPoint(corners[0]), tr = root.InverseTransformPoint(corners[2]);
            Rect rr = root.rect;
            Rect frame = new Rect(bl.x - rr.xMin, rr.yMax - tr.y, tr.x - bl.x, tr.y - bl.y);
            Assert.IsTrue(frame.xMin >= 48f - 0.5f && frame.yMin >= 32f - 0.5f && frame.xMax <= rr.width - 48f + 0.5f && frame.yMax <= rr.height - 32f + 0.5f,
                "the status plate is inside the safe area: " + frame);
            var sc = new Vector3[4];
            status.rectTransform.GetWorldCorners(sc);
            Assert.IsTrue(plate.rect.Contains(plate.InverseTransformPoint(sc[0])) && plate.rect.Contains(plate.InverseTransformPoint(sc[2]) - new Vector3(0.01f, 0.01f, 0f)), "the message sits inside its plate");
            Assert.GreaterOrEqual(status.resizeTextMinSize, 18, "best-fit text, 18 px minimum");

            foreach (string n in new[] { "Btn_Back" })
            {
                Transform t = root.Find(n);
                Assert.IsNotNull(t, n);
                Assert.IsNotNull(t.GetComponent<Button>(), n);
                Rect r = TopLeftPx((RectTransform)t);
                Assert.GreaterOrEqual(r.width, 56f, n); Assert.GreaterOrEqual(r.height, 56f, n);
                Assert.IsTrue(Inside(r, Safe), n + " " + r);
            }
            foreach (string gone in new[] { "Btn_Rankings", "Btn_Territory", "Btn_WorldMap", "Btn_Home" }) Assert.IsNull(root.Find(gone), gone + " (N2)");
            root.Find("Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(backed);
        }
    }
}
