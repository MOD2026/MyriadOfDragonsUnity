using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Visible presentation defects found by rendering the real screens (not by reading code):
    ///  - Memory Expedition: a second grey atmosphere layer (with a hard horizon seam) stacked on the finished
    ///    backdrop, a black square behind every tile face, a grid that ran onto the frame's bottom border, and
    ///    the wallet scrim on the wrong side of the header.
    ///  - Command Circuit: trial rows squeezed so their text sat on the frame borders; cleared rows only differed
    ///    by a dimmed button.
    ///  - Guild Hall: a blank portrait well, and content floated across the shell's well borders.
    /// Geometry is measured as a fraction of the canvas so it does not depend on the editor's Game view size.
    /// </summary>
    public class WhMetagameVisualDefectTests
    {
        private static readonly DateTime Now = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc);
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDWhVisual_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private T Host<T>() where T : Component
        {
            var go = new GameObject(typeof(T).Name + "Host");
            _spawned.Add(go);
            return go.AddComponent<T>();
        }

        private static int CanvasCount(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == name);

        /// <summary>rt's rect as a fraction of the canvas root (x right, y UP), independent of screen size.</summary>
        private static Rect Frac(RectTransform rt, RectTransform canvasRoot)
        {
            var c = new Vector3[4];
            var r = new Vector3[4];
            rt.GetWorldCorners(c);
            canvasRoot.GetWorldCorners(r);
            float w = r[2].x - r[0].x, h = r[2].y - r[0].y;
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            return Rect.MinMaxRect((x0 - r[0].x) / w, (y0 - r[0].y) / h, (x1 - r[0].x) / w, (y1 - r[0].y) / h);
        }

        private static RectTransform Root(GameObject canvas) => canvas.GetComponent<RectTransform>();

        // ================================================================ Memory Expedition

        private MemoryExpeditionPresenter OpenMemory()
        {
            var p = Host<MemoryExpeditionPresenter>();
            p.SetUtcNowForTests(Now);
            p.Initialize(null);
            Canvas.ForceUpdateCanvases();
            return p;
        }

        [Test]
        public void Memory_HasOneBackdropBehindTheFrame_AndNoStackedAtmosphereLayer()
        {
            Transform canvas = OpenMemory().CanvasObjectForTests.transform;
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.BackdropLayerName), "one finished backdrop");
            Assert.AreEqual(0, canvas.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName),
                "the grey studio-gradient atmosphere (hard horizon seam) is not stacked on the finished art");
            Image backdrop = canvas.Find(RuntimeBackdropLibrary.BackdropLayerName).GetComponent<Image>();
            Assert.AreSame(Resources.Load<Sprite>(RuntimeBackdropLibrary.MasterPath("MemoryExpedition", "MemoryExpedition")), backdrop.sprite);
            Assert.IsFalse(backdrop.raycastTarget);
            Assert.Less(backdrop.transform.GetSiblingIndex(), canvas.Find("Background").GetSiblingIndex(), "behind the frame");
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget);
        }

        [Test]
        public void Memory_Grid_StaysInsideTheFramesWindow_AndClearOfClaimHudAndBack()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            RectTransform root = Root(p.CanvasObjectForTests);
            // Frame window measured from the shell art (1920x1080, y-down): x 290..1865, y 130..915.
            Rect window = Rect.MinMaxRect(290f / 1920f, 1f - 915f / 1080f, 1865f / 1920f, 1f - 130f / 1080f);
            Rect hud = Frac(p.CanvasObjectForTests.transform.Find("RunHud").GetComponent<RectTransform>(), root);
            Rect claim = Frac(p.CanvasObjectForTests.transform.Find("ClaimBar/Btn_Claim").GetComponent<RectTransform>(), root);
            Rect back = Frac(p.CanvasObjectForTests.transform.Find("MemoryExpeditionHeader/Btn_Back").GetComponent<RectTransform>(), root);

            Assert.Greater(p.TileCountForTests, 0);
            for (int i = 0; i < p.TileCountForTests; i++)
            {
                Rect tile = Frac(p.CanvasObjectForTests.transform.Find("TileGrid/Tile_" + i).GetComponent<RectTransform>(), root);
                Assert.IsTrue(window.Contains(new Vector2(tile.xMin, tile.yMin)) && window.Contains(new Vector2(tile.xMax, tile.yMax)),
                    "Tile_" + i + " inside the frame window: " + tile + " vs " + window);
                Assert.IsFalse(tile.Overlaps(hud), "Tile_" + i + " clear of the round line");
                Assert.IsFalse(tile.Overlaps(claim), "Tile_" + i + " clear of Claim");
                Assert.IsFalse(tile.Overlaps(back), "Tile_" + i + " clear of Back");
            }

            Assert.Less(claim.yMax, window.yMin + 0.02f, "Claim lives in the shell's bottom bar, below the window");
            Assert.Greater(back.yMin, window.yMax - 0.001f, "Back lives in the header, above the window");
        }

        [Test]
        public void Memory_Tiles_HaveNoBlackScrimSquares_AndTheFaceSitsOnTheTile()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            Transform grid = p.CanvasObjectForTests.transform.Find("TileGrid");
            Assert.AreEqual(0, grid.GetComponentsInChildren<Transform>(true).Count(t => t.name == "GradientScrim"),
                "the per-tile gradient scrims rendered as a black square behind every face");
            Assert.AreEqual(p.TileCountForTests, grid.GetComponentsInChildren<Text>(true).Count(t => t.name == "Face"));
            foreach (Image fill in grid.GetComponentsInChildren<Image>(true).Where(i => i.name == "StateFill"))
                Assert.IsFalse(fill.raycastTarget, "state fill never takes the tap");
        }

        [Test]
        public void Memory_TileShowsItsRealState_HiddenSelectedMatched_NotAnIdenticalDarkPlaceholder()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            Assert.AreEqual(MemoryExpeditionPresenter.TileHiddenColor, p.TileColorForTests(0));
            Assert.AreEqual("?", p.TileFaceForTests(0));

            PlayerProfile profile = SaveManager.SaveData;
            MemoryExpeditionState state = profile.ToMemoryExpeditionState();
            int[] layout = MemoryExpedition.LayoutFor(state.Seed, state.CurrentRound);
            int a = 0;
            int b = Array.FindIndex(layout, 1, v => v == layout[0]);
            Assert.GreaterOrEqual(b, 1, "setup: a matching pair exists");

            p.TapTileForTests(a);
            Assert.AreEqual(MemoryExpeditionPresenter.TileSelectedColor, p.TileColorForTests(a), "picked tile is visibly picked");
            Assert.AreEqual(layout[a].ToString(), p.TileFaceForTests(a));

            p.TapTileForTests(b);
            Assert.AreEqual(MemoryExpeditionPresenter.TileMatchedColor, p.TileColorForTests(a), "matched pair is visibly matched");
            Assert.AreEqual(MemoryExpeditionPresenter.TileMatchedColor, p.TileColorForTests(b));
            int other = Enumerable.Range(0, layout.Length).First(i => i != a && i != b);
            Assert.AreEqual(MemoryExpeditionPresenter.TileHiddenColor, p.TileColorForTests(other), "an untouched tile is still face-down");
            Assert.AreEqual("?", p.TileFaceForTests(other));
        }

        [Test]
        public void Memory_WalletScrim_SitsUnderTheWallet_NotOnTheOppositeSideOfTheHeader()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            RectTransform root = Root(p.CanvasObjectForTests);
            Transform header = p.CanvasObjectForTests.transform.Find("MemoryExpeditionHeader");
            // 42e3942e removed the universal wallet line from secondary screens (final wallet rule), so Memory has no
            // WalletLine; its wallet-sized scrims (520 px wide, anchored to where the wallet was) would now darken the header
            // with nothing under them and must be gone too.
            Assert.IsNull(header.Find("WalletLine"), "Memory Expedition is a secondary screen: no wallet strip");
            Transform scrimLayer = header.Find("ScrimLayer");
            Transform[] scrims = scrimLayer == null ? new Transform[0] : scrimLayer.Cast<Transform>().Where(t => t.name == "GradientScrim").ToArray();
            foreach (Transform s in scrims)
            {
                Rect r = Frac(s.GetComponent<RectTransform>(), root);
                Assert.Greater(Mathf.Abs(r.width - 520f / 1920f), 0.02f, "no orphan wallet scrim is left behind with the wallet gone");
            }
        }

        [Test]
        public void Memory_RebuildAndTeardown_LeaveOneCanvas_ThenNone_WithNoStaleTiles()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            p.Initialize(null);
            p.Initialize(null);
            Assert.AreEqual(1, CanvasCount(MemoryExpeditionPresenter.CanvasName));
            Assert.AreEqual(1, p.CanvasObjectForTests.transform.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.BackdropLayerName));
            Assert.Greater(p.TileCountForTests, 0);

            p.TeardownUI();
            p.TeardownUI();
            Assert.AreEqual(0, CanvasCount(MemoryExpeditionPresenter.CanvasName));
            Assert.AreEqual(0, p.TileCountForTests);
            Assert.AreEqual(MemoryExpeditionPresenter.TileHiddenColor.a, 0f);
            Assert.AreEqual(Color.clear, p.TileColorForTests(0), "no stale tile image after teardown");
        }

        [Test]
        public void Memory_FailedAndClaimedStates_StillDisableTilesAndClaim()
        {
            MemoryExpeditionPresenter p = OpenMemory();
            PlayerProfile live = SaveManager.SaveData;
            MemoryExpeditionState state = live.ToMemoryExpeditionState();
            state.RunFailed = true;
            state.MistakesRemaining = 0;
            live.ApplyMemoryExpeditionState(state);
            SaveManager.Save();
            SaveSystem.ResetCurrentProfileForTests();
            p.TeardownUI();
            p.Initialize(null);

            Assert.IsTrue(p.RunOverForTests);
            Assert.IsFalse(p.AnyTileInteractableForTests, "failed run: tiles are not tappable");
            Assert.IsTrue(p.TilesDimmedForTests);
            Assert.IsTrue(p.ClaimInteractableForTests, "rounds already cleared stay claimable");
        }

        // ================================================================ Command Circuit

        private SoloCircuitPresenter OpenSolo(PlayerProfile profile)
        {
            var p = Host<SoloCircuitPresenter>();
            p.Initialize(profile, Now, null);
            foreach (RectTransform rt in p.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
            return p;
        }

        [Test]
        public void Solo_Rows_KeepTheirAuthoredHeight_AndEveryTextBandSitsInsideTheFrameInset()
        {
            SoloCircuitPresenter p = OpenSolo(new PlayerProfile());
            Transform list = p.CanvasObjectForTests.transform.Find("TrialList");
            RectTransform root = Root(p.CanvasObjectForTests);
            float canvasH = 1080f;

            // 96e26818: the next uncleared trial is the dominant row (TrialRowHeight); the others are short secondary rows
            // (SecondaryRowHeight). Every row keeps one of those two authored heights, and exactly one row is dominant.
            int dominant = 0;
            foreach (SoloCircuitTrial trial in Enum.GetValues(typeof(SoloCircuitTrial)))
            {
                RectTransform card = list.Find("Trial_" + trial).GetComponent<RectTransform>();
                Rect c = Frac(card, root);
                bool isDominant = Mathf.Abs(c.height - SoloCircuitPresenter.TrialRowHeight / canvasH) <= 0.004f;
                if (isDominant) dominant++;
                float expected = isDominant ? SoloCircuitPresenter.TrialRowHeight : SoloCircuitPresenter.SecondaryRowHeight;
                Assert.AreEqual(expected / canvasH, c.height, 0.004f, trial + " keeps its authored height (dominant or secondary)");
                foreach (Text t in card.GetComponentsInChildren<Text>(true).Where(x => x.name != "Text"))
                {
                    Rect tr = Frac(t.rectTransform, root);
                    Assert.GreaterOrEqual(tr.yMin, c.yMin + 0.14f * c.height - 0.001f, trial + "/" + t.name + " clear of the bottom border");
                    Assert.LessOrEqual(tr.yMax, c.yMax - 0.14f * c.height + 0.001f, trial + "/" + t.name + " clear of the top border");
                }
            }

            Assert.AreEqual(1, dominant, "exactly one trial (the next uncleared one) is the dominant row");
            RectTransform cycle = list.Find("CycleRow").GetComponent<RectTransform>();
            Assert.AreEqual(SoloCircuitPresenter.CycleRowHeight / canvasH, Frac(cycle, root).height, 0.004f);
            Rect listRect = Frac(list.GetComponent<RectTransform>(), root);
            Assert.GreaterOrEqual(Frac(cycle, root).yMin, listRect.yMin - 0.001f, "the cycle summary row is inside the list, not pushed off it");
        }

        [Test]
        public void Solo_ClearedTrial_IsAVisiblyDifferentKindOfCard_PlayableOnesAreNot()
        {
            var profile = new PlayerProfile();
            SoloCollectionCircuit.RecordClear(profile.soloCircuitProgress, SoloCircuitTrial.Collection, Now);
            SoloCircuitPresenter p = OpenSolo(profile);

            Assert.IsTrue(p.ClearedAccentForTests(SoloCircuitTrial.Collection));
            Assert.IsFalse(p.ClearedAccentForTests(SoloCircuitTrial.Formation));
            Assert.IsFalse(p.ClearedAccentForTests(SoloCircuitTrial.TacticalBrief));

            Transform list = p.CanvasObjectForTests.transform.Find("TrialList");
            Assert.IsFalse(list.Find("Trial_Collection/ClearedAccent").GetComponent<Image>().raycastTarget, "accent is decor");
            Assert.AreEqual(SoloCircuitPresenter.ClearedLabelColor, list.Find("Trial_Collection/Btn_Play").GetComponentInChildren<Text>().color);
            Assert.IsNull(list.Find("Trial_Formation/Btn_Play"), "DEAD-17: no PLAY button on the Formation trial");
            Assert.IsFalse(p.PlayInteractableForTests(SoloCircuitTrial.Collection));
        }

        [Test]
        public void Solo_PlayAndBack_StillWork_AndRebuildLeavesOneCanvas()
        {
            int back = 0;
            var p = Host<SoloCircuitPresenter>();
            p.Initialize(new PlayerProfile(), Now, () => back++);
            p.PressTrialForTests(SoloCircuitTrial.Formation); // designed no-op with the rule shown
            p.Initialize(new PlayerProfile(), Now, () => back++);
            Assert.AreEqual(1, CanvasCount(SoloCircuitPresenter.CanvasName));
            Assert.IsTrue(p.PlayInteractableForTests(SoloCircuitTrial.Formation));
            p.PressBackForTests();
            Assert.AreEqual(1, back);
            Assert.AreEqual(0, CanvasCount(SoloCircuitPresenter.CanvasName));
        }

        // ================================================================ Guild Hall

        private GuildHallEntryPresenter OpenHall(Action onBack = null)
        {
            var p = Host<GuildHallEntryPresenter>();
            p.Initialize(onBack);
            Canvas.ForceUpdateCanvases();
            return p;
        }

        private static Rect WellFrac(Rect px) =>
            Rect.MinMaxRect(px.xMin / 1920f, 1f - px.yMax / 1080f, px.xMax / 1920f, 1f - px.yMin / 1080f);

        private static bool Inside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.002f && inner.xMax <= outer.xMax + 0.002f
            && inner.yMin >= outer.yMin - 0.002f && inner.yMax <= outer.yMax + 0.002f;

        [Test]
        public void GuildHall_PortraitWell_SaysTheTruth_InsteadOfBeingBlank()
        {
            GuildHallEntryPresenter p = OpenHall();
            Assert.IsNotNull(p.PortraitStatusForTests, "the portrait well carries a state");
            Assert.AreEqual(GuildHallEntryOpenValues.PlayerStatus, p.PortraitStatusForTests.text, "existing approved status copy, nothing invented");
            Assert.IsFalse(p.PortraitStatusForTests.raycastTarget, "decorative status text takes no taps");
            RectTransform root = Root(p.CanvasObjectForTests);
            Assert.IsTrue(Inside(WellFrac(new Rect(48f, 32f, 1824f, 1016f)), Frac(p.PortraitStatusForTests.rectTransform, root)), "the status line sits inside the safe area");
        }

        [Test]
        public void GuildHall_ContentSitsInsideItsWells_AndNothingOverlapsTheExpeditionButton()
        {
            GuildHallEntryPresenter p = OpenHall();
            Transform panel = p.CanvasObjectForTests.transform.Find("EntryPanel");
            RectTransform root = Root(p.CanvasObjectForTests);

            // af4bf5f6 ("Guild Hall one line + one action") replaced the BuildingName / Availability / FlatStatus text lines:
            // the screen is now ONE status line in the portrait well, the MANAGEMENT button in the flat well and the
            // EXPEDITION button in the emerald action well. Each sits inside its own well and nothing overlaps.
            Assert.IsNull(panel.Find("BuildingName"), "the old title line is gone (af4bf5f6)");
            Rect safe = WellFrac(new Rect(48f, 32f, 1824f, 1016f));
            Rect status = Frac(panel.Find("PortraitStatus").GetComponent<RectTransform>(), root);
            Rect management = Frac(panel.Find("Tile_Management").GetComponent<RectTransform>(), root);
            Rect action = Frac(panel.Find("Btn_EntryAction").GetComponent<RectTransform>(), root);

            // Guild Landing (kit 2026-10-11): the name/status slot is in the header, OFFICES (Management) is the right-hand side button
            // and EXPEDITION a compact button bottom-left; each sits inside the safe area and nothing overlaps.
            Assert.IsTrue(Inside(safe, status), "the one status line is inside the safe area");
            Assert.IsTrue(Inside(safe, management), "OFFICES (Management) inside the safe area");
            Assert.IsTrue(Inside(safe, action), "EXPEDITION inside the safe area");
            Assert.IsFalse(status.Overlaps(action) || status.Overlaps(management), "no text under a button");
            Assert.IsFalse(management.Overlaps(action), "the two actions do not overlap");
        }

        [Test]
        public void GuildHall_ExpeditionAndBackCallbacks_AreUnchanged_AndTeardownClearsThePortraitState()
        {
            int back = 0;
            GuildHallEntryPresenter p = OpenHall(() => back++);
            Button entry = p.CanvasObjectForTests.transform.Find("EntryPanel/Btn_EntryAction").GetComponent<Button>();
            Assert.IsTrue(entry.interactable, "live/disabled behavior unchanged");
            p.CanvasObjectForTests.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, back);
            Assert.AreEqual(0, CanvasCount(GuildHallEntryPresenter.CanvasName));
            Assert.IsNull(p.PortraitStatusForTests, "no stale reference into the torn-down canvas");

            GuildHallEntryPresenter again = OpenHall();
            again.Initialize(null);
            Assert.AreEqual(1, CanvasCount(GuildHallEntryPresenter.CanvasName));
            Assert.AreEqual(1, again.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Count(t => t.name == "PortraitStatus"));
        }

        [Test]
        public void GuildHall_OnlyTheDimmerBlocks_TheNewTextTakesNoTaps()
        {
            GuildHallEntryPresenter p = OpenHall();
            Transform canvas = p.CanvasObjectForTests.transform;
            Assert.IsTrue(canvas.Find("Dimmer").GetComponent<Image>().raycastTarget);
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget);
            Assert.IsNull(p.PortraitStatusForTests.GetComponentInParent<Button>(), "not part of any control");
        }
    }
}
