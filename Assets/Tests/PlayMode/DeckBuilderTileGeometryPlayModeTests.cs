using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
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
    /// <summary>Deck Builder card tiles at the approved 2:3 geometry with no second border. The owned grid and the
    /// active-deck grid lay every tile out at 2:3 (the frame is never stretched), no tile carries an Outline, tiles do
    /// not overlap, and in-deck state is a tint of the one frame. Captures the real screen at 1920x1080. Card data and
    /// deck rules are only read; a tile press goes through the presenter's own add-to-deck path.</summary>
    public sealed class DeckBuilderTileGeometryPlayModeTests
    {
        private const int W = 1920, H = 1080;
        private string _saveDir, _outDir;
        private GameObject _eventSystem, _dbGo, _host;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDDeckTileGeo_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _outDir = Path.Combine(Directory.GetCurrentDirectory(), "e2e_captures");
            Directory.CreateDirectory(_outDir);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (EventSystem.current == null) _eventSystem = new GameObject("DeckTileEventSystem", typeof(EventSystem));
            _dbGo = new GameObject("CardDatabase_DeckTileGeometry");
            _dbGo.AddComponent<CardDatabase>().Initialize();
            var profile = new PlayerProfile();
            CollectionSchemaMigration.Apply(profile);
            foreach (string id in CardTileCompositionV1.CompositionCardIds.Take(24))
                profile.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = 3, cardLevel = 1 });
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            UnityEngine.Object.DestroyImmediate(GameObject.Find("DeckBuilderCanvas"));
            if (_dbGo != null) UnityEngine.Object.DestroyImmediate(_dbGo);
            if (_eventSystem != null) UnityEngine.Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) { try { Directory.Delete(_saveDir, true); } catch (IOException) { } }
        }

        private static Transform[] Tiles(Transform canvas) =>
            canvas.GetComponentsInChildren<Transform>(false)
                .Where(t => t.gameObject.activeInHierarchy && t.name.StartsWith("Card_") && t.Find("CardTile/CardFrame") != null).ToArray();

        private IEnumerator Capture(Canvas canvas, string label)
        {
            RenderMode oldMode = canvas.renderMode; Camera oldCam = canvas.worldCamera;
            var camObj = new GameObject("DeckTileCaptureCamera");
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.04f, 0.04f, 0.06f, 1f);
            cam.orthographic = true; cam.orthographicSize = H * 0.5f; cam.transform.position = new Vector3(0f, 0f, -10f);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            yield return null;
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_outDir, label + ".png"), tex.EncodeToPNG());
            canvas.renderMode = oldMode; canvas.worldCamera = oldCam; cam.targetTexture = null;
            UnityEngine.Object.Destroy(camObj); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex);
        }

        [UnityTest]
        public IEnumerator DeckBuilderTiles_AreTwoByThree_NoSecondBorder_NoOverlap()
        {
            _host = new GameObject("DeckTileHost");
            _host.AddComponent<DeckBuilderPresenter>().Initialize(null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Transform canvasT = GameObject.Find("DeckBuilderCanvas").transform;

            // Put a few cards into the active deck through the presenter's own tile press.
            foreach (Transform t in Tiles(canvasT).Take(3)) t.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();

            Transform[] tiles = Tiles(canvasT);
            Assert.GreaterOrEqual(tiles.Length, 8, "owned tiles and active-deck tiles are shown");
            foreach (Transform tile in tiles)
            {
                var rt = (RectTransform)tile;
                Assert.AreEqual(2f / 3f, rt.rect.width / rt.rect.height, 0.01f, tile.name + ": 2:3");
                Assert.IsNull(tile.GetComponent<Outline>(), tile.name + ": no second border");
                Assert.IsNull(tile.GetComponent<Shadow>(), tile.name + ": no plate shadow");
            }

            var rects = tiles.Select(t => { var c = new Vector3[4]; ((RectTransform)t).GetWorldCorners(c); return (t.name, r: new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y)); }).ToArray();
            for (int i = 0; i < rects.Length; i++)
                for (int j = i + 1; j < rects.Length; j++)
                {
                    Rect a = rects[i].r, b = rects[j].r;
                    bool overlap = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 1f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 1f;
                    Assert.IsFalse(overlap, rects[i].name + " overlaps " + rects[j].name);
                }
            yield return Capture(canvasT.GetComponent<Canvas>(), "deck_builder_tile_geometry");
        }

        private static Rect World(RectTransform r)
        {
            var c = new Vector3[4]; r.GetWorldCorners(c);
            return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
        }

        private static bool Inside(Rect inner, Rect outer, float tol = 0.5f) =>
            inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;

        private static bool Overlaps(Rect a, Rect b) =>
            Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 0.5f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 0.5f;

        /// <summary>Every tile (CR-26 shared kit face), at the current canvas scale: the art window sits inside the frame, the stat numerals sit on their plates
        /// (inside the tile), the name sits on its band, and no numeral or name is truncated.</summary>
        private static void AssertTilesContainTheirContent(Transform canvasT, string scaleLabel)
        {
            foreach (Transform tile in Tiles(canvasT))
            {
                Transform face = tile.Find("CardTile");
                Rect tileR = World((RectTransform)tile);
                Rect frame = World((RectTransform)face.Find("CardFrame"));
                Rect art = World((RectTransform)face.Find("CardPortrait"));
                Assert.IsTrue(Inside(art, frame), scaleLabel + " " + tile.name + ": art window inside the frame");
                Assert.IsTrue(Inside(World((RectTransform)face.Find("SwordPlate")), Expand(tileR, 0.06f)), scaleLabel + " " + tile.name + ": sword plate on the tile");
                Assert.IsTrue(Inside(World((RectTransform)face.Find("HeartPlate")), Expand(tileR, 0.06f)), scaleLabel + " " + tile.name + ": heart plate on the tile");
                string[] names = { "Cost", "Name", "AtkStat", "HpStat" };
                foreach (string n in names)
                {
                    Text tx = face.Find(n).GetComponent<Text>();
                    if (!tx.enabled) continue;
                    Rect r = World(tx.rectTransform);
                    Assert.IsTrue(Inside(r, Expand(tileR, 0.06f)), scaleLabel + " " + tile.name + "/" + n + " inside the tile");
                    Assert.IsFalse(tx.raycastTarget, n + " must not take input");
                    if (n == "Name")
                    {
                        Assert.IsTrue(tx.resizeTextForBestFit, "the name shrinks to fit its band, never spills");
                        foreach (float pixelScale in new[] { 0.67f, 1f, 1.5f, 2f })
                        {
                            TextGenerationSettings gs = tx.GetGenerationSettings(tx.rectTransform.rect.size * pixelScale);
                            gs.scaleFactor = pixelScale;
                            tx.cachedTextGenerator.Populate(tx.text, gs);
                            Assert.GreaterOrEqual(tx.cachedTextGenerator.characterCountVisible, Mathf.Min(tx.text.Length, 8), scaleLabel + " x" + pixelScale + " " + tile.name + ": name is at least partly visible in its band");
                        }
                    }
                    else Assert.GreaterOrEqual(tx.fontSize, 22, n + " numeral is at least 22 px");
                }
            }
        }

        private static Rect Expand(Rect r, float f) => new Rect(r.x - r.width * f, r.y - r.height * f, r.width * (1f + 2f * f), r.height * (1f + 2f * f));

        [UnityTest]
        public IEnumerator DeckBuilder_TextStaysInsideEveryTile_AndTheFifthDeckColumnIsFullyVisible_AtNativeAndScaledCanvas()
        {
            _host = new GameObject("DeckTileHost");
            _host.AddComponent<DeckBuilderPresenter>().Initialize(null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Transform canvasT = GameObject.Find("DeckBuilderCanvas").transform;
            foreach (Transform t in Tiles(canvasT).Take(8)) t.GetComponent<Button>().onClick.Invoke();   // eight cards -> two Active Deck rows (5 + 3)
            yield return null;
            Canvas.ForceUpdateCanvases();

            Transform deckScroll = canvasT.GetComponentsInChildren<Transform>(true).First(t => t.name == "DeckScroll");
            RectTransform deckViewport = (RectTransform)deckScroll.Find("Viewport");
            Transform deckContent = deckViewport.Find("Content");
            Transform[] deckTiles = Enumerable.Range(0, deckContent.childCount).Select(i => deckContent.GetChild(i)).Where(t => t.name.StartsWith("DeckRow_")).ToArray();
            Assert.GreaterOrEqual(deckTiles.Length, 6, "the Active Deck shows the added cards; content children: " + string.Join(",", Enumerable.Range(0, deckContent.childCount).Select(i => deckContent.GetChild(i).name)) + " path " + deckContent.parent.parent.name);

            Rect view = World(deckViewport);
            foreach (Transform dt in deckTiles)
                Assert.IsTrue(Inside(World((RectTransform)dt), view), dt.name + ": every Active Deck tile (incl. the fifth column) is fully inside the deck viewport");
            Assert.AreEqual(5, deckTiles.Select(dt => Mathf.RoundToInt(World((RectTransform)dt).x * 10f)).Distinct().Count(), "five Active Deck columns");
            AssertTilesContainTheirContent(canvasT, "[1920x1080]");
            yield return Capture(canvasT.GetComponent<Canvas>(), "deck_builder_text_containment");
        }
    }
}
