using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-24: guidance text stays in its band, empty spell orbs, readable reinforcement controls, the real Result rewards, a smooth Avatar portal mask.</summary>
    public class BattleCr24Tests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDCr24_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>();
            b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            GameObject canvasGo = GameObject.Find("Canvas");
            canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return b;
        }

        private static Rect Px(RectTransform r)
        {
            var canvas = (RectTransform)GameObject.Find("Canvas").transform;
            var c = new Vector3[4]; var cc = new Vector3[4];
            r.GetWorldCorners(c); canvas.GetWorldCorners(cc);
            float w = cc[2].x - cc[0].x, h = cc[2].y - cc[0].y;
            return Rect.MinMaxRect((c.Min(v => v.x) - cc[0].x) / w * 1920f, (1f - (c.Max(v => v.y) - cc[0].y) / h) * 1080f,
                (c.Max(v => v.x) - cc[0].x) / w * 1920f, (1f - (c.Min(v => v.y) - cc[0].y) / h) * 1080f);
        }

        // ---------------------------------------------------------------- (1) guidance text

        [Test]
        public void Shorten_KeepsAShortLineAsIs_AndCutsALongOneAtAClauseOrWord_NeverWiderThanTheBand()
        {
            System.Func<string, float> measure = s => s.Length * 12.3f; // 22 px bold, about 12.3 px per character
            string shortLine = "Tap a hand card, then a lane slot.";
            Assert.AreEqual(shortLine, GuidanceTextFit.Shorten(shortLine, measure, GuidanceTextFit.BandWidth));

            string[] longest =
            {
                "Combat is automatic - your cards attack on their own each clash. Cast a spell below if one is ready; that choice is still yours.",
                "You can add more cards from hand if you can afford them - Front gives +1 Attack, Middle gives +1 Health, Back has no bonus but is safest. Tap Start Battle when ready.",
                "Live guidance: cards resolve automatically; when a spell is ready, tap it to arm targeting.",
                "Spells spend Energy to change the battle. Tap Firestorm, then the highlighted enemy lane.",
                "Thisisonegiganticwordwithoutanyspacesthatkeepsgoingandgoingandgoingandgoingandgoingandgoingandgoing",
            };
            foreach (string text in longest)
            {
                string fitted = GuidanceTextFit.Shorten(text, measure, GuidanceTextFit.BandWidth);
                Assert.LessOrEqual(measure(fitted), GuidanceTextFit.BandWidth + 0.01f, "fits the band: " + fitted);
                Assert.IsNotEmpty(fitted);
            }
        }

        [Test]
        public void TheGuidanceCaption_IsOneLineInTheReadyBar_ShortenedNotOverflowing()
        {
            GameBootstrap b = Spawn("Cr24_Caption");
            b.SetBattleCanvasVisible(true); b.RefreshAllForTests();      // CR-522: the placing-phase layout (the ready bar) is applied by the first refresh
            RectTransform band = b.TutorialGuidanceCaptionRectForTests;
            Assert.IsNotNull(band);
            Text caption = band.GetComponentInChildren<Text>(true);
            // CR-522: since CR-483 the placing-phase caption is ONE line in the ready bar above the board (BattleHudPlacing.ReadyBarRect), clear of the tray, the legend and AUTO FORMATION. It does not wrap: GuidanceLineFit shortens a too-wide line, so it can never be drawn past the edge; it stays in best-fit between 18 and 26 px inside its band
            Assert.IsNotNull(caption.GetComponent<GuidanceLineFit>(), "a too-wide line is shortened, never drawn past the edge");
            Assert.IsTrue(caption.resizeTextForBestFit); Assert.GreaterOrEqual(caption.resizeTextMinSize, 18);
            Rect r = Px(band);
            Assert.GreaterOrEqual(r.xMin, 48f - 1f); Assert.LessOrEqual(r.xMax, 1872f + 1f);
            Rect ready = BattleHudPlacing.ReadyBarRect;
            Assert.GreaterOrEqual(r.width, ready.width - 1f, "the caption band is at least the ready bar wide (880 px at build, the 800 px ready bar once the placing layout moves it)"); Assert.GreaterOrEqual(r.height, caption.resizeTextMinSize + 8f, "the band holds one line at the minimum size");
            Assert.IsFalse(r.Overlaps(BattleArenaV3Layout.TrayCell(0))); Assert.IsFalse(r.Overlaps(BattleHudPlacing.AutoFormationRect));
        }

        // ---------------------------------------------------------------- (2) spell orbs

        [Test]
        public void TheSpellColumn_ShowsAllSixSlots_EmptyOnesDrawnWithTheKitRing_FilledOnesAsOrbs()
        {
            GameBootstrap b = Spawn("Cr24_Orbs");
            b.RefreshAllForTests();
            int filled = b.Battle.Spellbook.Count;
            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount - filled, b.EmptyOrbSlotsShownForTests, "every unequipped slot is drawn as an empty orb");
            int activeButtons = Enumerable.Range(0, b.SpellRailSlotCountForTests).Count(i => b.SpellRailRowActiveForTests(i));
            Assert.AreEqual(filled, activeButtons, "the equipped spells keep their orb buttons");
            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, activeButtons + b.EmptyOrbSlotsShownForTests, "every slot is either an orb or an empty ring");
            Transform rail = GameObject.Find("Canvas").transform.GetComponentsInChildren<Transform>(true).First(t => t.name == "SpellRail");
            foreach (Transform t in rail.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("EmptyOrbSlot_") && t.gameObject.activeSelf))
                foreach (Graphic g in t.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, "an empty slot takes no taps");
        }

        // ---------------------------------------------------------------- (3) reinforcement

        [Test]
        public void TheReinforcementCounters_AreLabelledPlates_At22px_AndThePlusOrbIsNotTintedDark()
        {
            GameBootstrap b = Spawn("Cr24_Reinforce");
            b.RefreshAllForTests();
            foreach (int tick in BattleController.ReinforcementTicks)
            {
                Image pip = b.ReinforcementPipForTests(tick);
                Text label = pip.GetComponentInChildren<Text>(true);
                Assert.AreEqual("CLASH " + tick, label.text);
                Assert.GreaterOrEqual(label.fontSize, 22);
                Assert.IsFalse(pip.raycastTarget);
                Assert.Greater(pip.color.a, 0.5f, "readable, not a faint dark disc");
            }
            Image orb = b.ReinforcementRailForTests.Find("ReinforcementOrb").GetComponent<Image>();
            if (orb.sprite != null && orb.sprite.name.Contains("ReinforcePlus"))
                Assert.AreEqual(Color.white, orb.color, "the approved + plate keeps its own art while the window is closed");
        }

        // ---------------------------------------------------------------- (5) result rewards

        private static CampaignStageData Stage() => new CampaignStageData("1-1", "t", "e", "p", "d", 150, 12, true, null, 40);

        [Test]
        public void RewardTiles_MirrorWhatAFirstClearReallyGrants_AndNothingElse()
        {
            CampaignStageData stage = Stage();
            BattleResultRewards win = BattleResultRewards.Compute(true, false, stage, alreadyClaimed: false, finalePermitStage: true);
            Assert.AreEqual(BattleRewardKind.FirstClear, win.Kind);
            Assert.AreEqual(stage.goldReward, win.Gold); Assert.AreEqual(stage.materialsReward, win.Materials);
            Assert.AreEqual(stage.gemReward, win.Gems); Assert.AreEqual(1, win.Permits);
            StringAssert.Contains(stage.goldReward.ToString("N0"), win.Tile(0).value);
            StringAssert.Contains(stage.gemReward.ToString("N0"), win.Tile(2).value);
            StringAssert.Contains("Permit", win.Tile(2).value);

            Assert.AreEqual(BattleRewardKind.Replay, BattleResultRewards.Compute(true, false, stage, true, false).Kind, "a replay grants nothing again");
            Assert.AreEqual("0", BattleResultRewards.Compute(true, false, stage, true, false).Tile(0).value);
            Assert.AreEqual(BattleRewardKind.None, BattleResultRewards.Compute(false, false, stage, false, false).Kind, "a defeat grants nothing");
            Assert.AreEqual(BattleRewardKind.None, BattleResultRewards.Compute(true, true, stage, false, false).Kind, "the tutorial grants nothing");
            Assert.AreEqual(BattleRewardKind.None, BattleResultRewards.Compute(true, false, null, false, false).Kind, "a practice match has no stage reward");
        }

        [Test]
        public void TheResultOverlay_HasThreeRewardTiles_At22pxOrMore_InsideTheSafeArea_AndNoTextBelow22px()
        {
            GameBootstrap b = Spawn("Cr24_Result");
            RectTransform tiles = b.ResultRewardTilesForTests;
            Assert.IsNotNull(tiles);
            Assert.AreEqual(3, Enumerable.Range(0, 3).Count(i => tiles.Find("RewardTile_" + i) != null));
            Rect r = Px(tiles);
            Assert.GreaterOrEqual(r.xMin, 48f - 1f); Assert.LessOrEqual(r.xMax, 1872f + 1f); Assert.LessOrEqual(r.yMax, 1048f + 1f);
            foreach (Text t in tiles.GetComponentsInChildren<Text>(true))
                Assert.GreaterOrEqual(t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize, 22, t.name);
            Text result = GameObject.Find("Canvas").transform.GetComponentsInChildren<Transform>(true).First(t => t.name == "ResultPanel").GetComponentInChildren<Text>(true);
            Assert.GreaterOrEqual(result.resizeTextMinSize, 22, "the result text never shrinks below 22 px");
        }

        // ---------------------------------------------------------------- (4) avatar mask

        private static Texture2D ReadableCopy(Texture src)
        {
            RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), prev = RenderTexture.active;
            Graphics.Blit(src, rt); RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true); t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            return t;
        }

        [Test]
        public void ThePortalMask_IsAHighResolutionAntiAliasedCircle_WithASmoothRim()
        {
            Sprite circle = AvatarPresenter.PortalCircleSprite();
            Assert.GreaterOrEqual(circle.texture.width, 1024);
            Assert.AreEqual(FilterMode.Bilinear, circle.texture.filterMode);
            int n = circle.texture.width;
            // 99ba7757b: the generated mask frees its CPU copy (Apply(false, true)), so the pixels are read back through the GPU
            Texture2D readable = ReadableCopy(circle.texture);
            bool hasPartialEdge = false;
            for (int x = 0; x < n / 2; x++)
            {
                float a = readable.GetPixel(x, n / 2).a;
                if (a > 0.05f && a < 0.95f) { hasPartialEdge = true; break; }
            }
            Assert.IsTrue(hasPartialEdge, "the edge is anti-aliased (partial alpha), not a hard step");
            Assert.AreEqual(1f, readable.GetPixel(n / 2, n / 2).a, 0.01f);
            Object.DestroyImmediate(readable);

            Sprite ring = AvatarPresenter.PortalEdgeRingSprite();
            Assert.GreaterOrEqual(ring.texture.width, 1024);
            Texture2D ringReadable = ReadableCopy(ring.texture);
            Assert.AreEqual(0f, ringReadable.GetPixel(n / 2, n / 2).a, 0.01f, "the ring is hollow");
            Object.DestroyImmediate(ringReadable);
        }
    }
}
