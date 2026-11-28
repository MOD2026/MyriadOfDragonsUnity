using System;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>CR-158 / CR-159: the Cards, Deck and Spell Library screens against their mock-ups: the defects found by measuring (card detail cut off, shine on every grid tile, status and message overlaps, empty pills, flat plates) and one kit per screen.</summary>
    public class CardsSpellsMockLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCardsMock_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            var p = SaveSystem.CurrentProfile; p.gold = 50_000; p.gems = 5_000; p.stamina = 100; p.maxStamina = 100;
            var host = new GameObject("CardDbHost"); _spawned.Add(host); host.AddComponent<CardDatabase>().Initialize();
            p.cardCollection = CardDatabase.Instance.AllCards.Take(24).Select(c => c.Id).ToList(); p.collectionSchemaVersion = 0;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject g in _spawned) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private T Host<T>(string name) where T : Component { var g = new GameObject(name); _spawned.Add(g); return g.AddComponent<T>(); }
        /// <summary>The rect in the 1920x1080 canvas frame, top-left origin (so it does not depend on the editor's game view size).</summary>
        private static Rect RectOf(RectTransform r)
        {
            var c = new Vector3[4]; r.GetWorldCorners(c);
            var root = (RectTransform)r.GetComponentInParent<Canvas>().rootCanvas.transform; Rect cr = root.rect;
            Vector2 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            float x0 = (a.x - cr.xMin) / cr.width * 1920f, x1 = (b.x - cr.xMin) / cr.width * 1920f, y0 = (cr.yMax - b.y) / cr.height * 1080f, y1 = (cr.yMax - a.y) / cr.height * 1080f;
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }
        private static Transform Find(Transform root, string name) { foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
        private static void Settle(GameObject canvas) { canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f); Canvas.ForceUpdateCanvases(); }

        // ------------------------------------------------------------------ CR-158
        [Test]
        public void TheCardDetail_NameAndArchetype_OwnDisjointRects_InsideTheNameBanner_AndClearOfTheFrame()
        {
            var c = Host<CollectionPresenter>("Cards"); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            GameObject canvas = c.CanvasObjectForTests; Settle(canvas);
            Transform frame = Find(canvas.transform, "CardDetailFrame"), band = Find(canvas.transform, "NameBand");
            Text name = Find(canvas.transform, "T_title_desc").GetComponent<Text>(), desc = Find(canvas.transform, "T_desc").GetComponent<Text>();      // the name stands on its banner in the middle column (it sat on the frame's ornament)
            Rect f = RectOf((RectTransform)frame), b = RectOf((RectTransform)band), n = RectOf(name.rectTransform), d = RectOf(desc.rectTransform);
            Assert.IsFalse(n.Overlaps(d), "the name and the archetype line are separate rects");
            Assert.IsTrue(b.Contains(n.min) && b.Contains(new Vector2(n.xMax - 0.5f, n.yMax - 0.5f)), "the name is inside its banner");
            Assert.IsTrue(b.Contains(d.min) && b.Contains(new Vector2(d.xMax - 0.5f, d.yMax - 0.5f)), "and so is the archetype line");
            Assert.IsFalse(b.Overlaps(f), "the banner is in the middle column, clear of the card frame and its ornament");
            Assert.GreaterOrEqual(d.yMin, n.yMax - 1f, "the archetype line is under the name");
            Assert.GreaterOrEqual(n.height, 28f, "a one-line 22-28 px name fits");
            Assert.GreaterOrEqual(d.height, 18f * 1.2f, "and a one-line 18 px archetype line");
            Assert.IsTrue(desc.resizeTextForBestFit && desc.resizeTextMinSize >= 18, "the archetype line shrinks to 18 px, never below");
            Assert.AreEqual(TextAnchor.MiddleCenter, desc.alignment); Assert.AreEqual(TextAnchor.MiddleCenter, name.alignment);
        }

        [Test]
        public void TheCardDetail_ShowsTheCardsNameAndSkill_InTheirOwnTexts()
        {
            var c = Host<CollectionPresenter>("Cards"); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Settle(c.CanvasObjectForTests);
            string name = Find(c.CanvasObjectForTests.transform, "T_title_desc").GetComponent<Text>().text, desc = Find(c.CanvasObjectForTests.transform, "T_desc").GetComponent<Text>().text;
            Assert.IsFalse(string.IsNullOrEmpty(name)); Assert.IsFalse(name.Contains("\n"), "the name is one line");
            Assert.IsFalse(string.IsNullOrEmpty(desc));
            Text skill = Find(c.CanvasObjectForTests.transform, "SkillRow1").GetComponentInChildren<Text>();
            Assert.IsFalse(string.IsNullOrEmpty(skill.text), "the first skill row carries the card's skill");
        }

        [Test]
        public void TheBigCard_DrawsItsArtBeneathTheFrame_AndTheFigureIsClippedToTheFramesWindow()
        {
            var c = Host<CollectionPresenter>("Cards"); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Settle(c.CanvasObjectForTests);
            Transform frame = Find(c.CanvasObjectForTests.transform, "CardDetailFrame"), window = Find(c.CanvasObjectForTests.transform, "ArtWindow"), figure = Find(c.CanvasObjectForTests.transform, "FigureRender");
            Assert.IsNotNull(window.GetComponent<RectMask2D>(), "the art and the 3D figure are clipped to the frame's inner window");
            Assert.IsTrue(figure.IsChildOf(window), "the shared viewer's render lives inside the clipped window");
            Assert.IsNotNull(figure.GetComponent<FigureViewer3D>(), "the shared FigureViewer3D draws it");
            Assert.Less(window.GetSiblingIndex(), frame.GetSiblingIndex(), "the window draws first, the frame's ornament over it");
            Rect w = RectOf((RectTransform)window), f = RectOf((RectTransform)frame);
            Assert.IsTrue(f.Contains(w.min) && f.Contains(new Vector2(w.xMax - 0.5f, w.yMax - 0.5f)), "the window is inside the frame");
        }

        [Test]
        public void NoGridTile_CarriesAShineDriver_AndEverySweepStartsHidden()
        {
            var c = Host<CollectionPresenter>("Cards"); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            AssertNoGridShine(c.CanvasObjectForTests);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var d = Host<DeckBuilderPresenter>("Deck"); d.Initialize(onBackToHome: () => { });
            AssertNoGridShine(GameObject.Find("DeckBuilderCanvas"));
            Assert.IsFalse(ScreenMotion.IsShineWorthy("Card_warrior")); Assert.IsFalse(ScreenMotion.IsShineWorthy("Pack_3")); Assert.IsTrue(ScreenMotion.IsShineWorthy("CardTile_x"));
        }

        private static void AssertNoGridShine(GameObject canvas)
        {
            Assert.IsNotNull(canvas);
            foreach (ShineSweepDriver s in canvas.GetComponentsInChildren<ShineSweepDriver>(true))
            {
                Assert.IsFalse(s.name.StartsWith("Card_"), "a grid tile named Card_<id> got a shine driver");
                Image band = s.transform.Find("ShineSweep").GetComponent<Image>();
                Assert.IsFalse(band.enabled, s.name + ": the band is hidden until its first sweep (it showed as a white diagonal in a still frame)");
            }
        }

        [Test]
        public void TheDeck_StatusLine_RuleAndButtons_DoNotOverlap_AndTheButtonsAreCards3DPieces()
        {
            var d = Host<DeckBuilderPresenter>("Deck"); d.Initialize(onBackToHome: () => { });
            GameObject canvas = GameObject.Find("DeckBuilderCanvas"); Settle(canvas);
            Rect status = RectOf(Find(canvas.transform, "DeckStatus").GetComponent<RectTransform>()), rule = RectOf(Find(canvas.transform, "RecommendedRule").GetComponent<RectTransform>());
            Rect auto = RectOf(Find(canvas.transform, "Btn_Recommended").GetComponent<RectTransform>()), confirm = RectOf(Find(canvas.transform, "Btn_Confirm").GetComponent<RectTransform>());
            Assert.IsFalse(status.Overlaps(rule), "status vs rule"); Assert.IsFalse(rule.Overlaps(auto), "rule vs AUTO-FILL (rule " + rule + ", auto " + auto + ")"); Assert.IsFalse(rule.Overlaps(confirm), "rule vs CONFIRM");
            Assert.GreaterOrEqual(rule.height, 2f * 18f * 1.2f, "two lines at the 18 px floor");
            Assert.AreEqual("Evolution_Button_Silver", Find(canvas.transform, "Btn_Recommended").GetComponent<Image>().sprite.name);
            Assert.AreEqual("Evolution_Button_Gold", Find(canvas.transform, "Btn_Confirm").GetComponent<Image>().sprite.name);
        }

        [Test]
        public void TheEmptyDeckMessage_SitsInTheFooterRow_NotOverTheSlots()
        {
            var d = Host<DeckBuilderPresenter>("Deck"); d.Initialize(onBackToHome: () => { });
            GameObject canvas = GameObject.Find("DeckBuilderCanvas"); Settle(canvas);
            Text msg = Find(canvas.transform, "EmptyDeckState").GetComponent<Text>();
            Rect m = RectOf(msg.rectTransform), panel = RectOf((RectTransform)Find(canvas.transform, "DeckPanel"));
            Assert.IsTrue(panel.Contains(m.min) && panel.Contains(new Vector2(m.xMax - 0.5f, m.yMax - 0.5f)), "the message is inside the ACTIVE DECK panel (message " + m + ", panel " + panel + ")");
            Assert.GreaterOrEqual(m.height, 18f * 1.2f, "room for a line at the 18 px floor");
            foreach (RectTransform frame in canvas.GetComponentsInChildren<RectTransform>(true))
                if (frame.name.StartsWith("SlotFrame_")) Assert.IsFalse(m.Overlaps(RectOf(frame)), "the empty-deck message covers " + frame.name);
        }

        // ------------------------------------------------------------------ CR-159
        private GameObject OpenSpells()
        {
            var s = Host<SpellLoadoutPickerPresenter>("Spells"); s.Initialize(onBack: () => { });
            GameObject canvas = GameObject.Find(SpellLoadoutPickerPresenter.CanvasName); Settle(canvas); return canvas;
        }

        [Test]
        public void TheSearchAndSortPills_HaveTheirLabelsInsideTheirPlate_TallEnoughForALine()
        {
            GameObject canvas = OpenSpells();
            foreach (string pill in new[] { "Pill_Search", "Pill_Sort" })
            {
                Transform p = Find(canvas.transform, pill);
                Transform label = p.Find("T_text") ?? p.Find("Text");
                Assert.IsNotNull(label, pill + ": the current kit label child exists");
                Text t = label.GetComponent<Text>();
                Rect pr = RectOf((RectTransform)p), tr = RectOf(t.rectTransform);
                Assert.IsTrue(pr.Contains(tr.min) && pr.Contains(new Vector2(tr.xMax - 0.5f, tr.yMax - 0.5f)), pill + ": the label is inside its plate");
                Assert.GreaterOrEqual(tr.height, 28f, pill + ": a 22 px Cinzel line needs about 29 px, the measured field gave 24");
                Assert.IsFalse(string.IsNullOrEmpty(t.text));
            }
        }

        [Test]
        public void ConfirmLoadout_IsASpellLibrary3DPiece_OnOneLine_InsideItsPlate()
        {
            GameObject canvas = OpenSpells();
            Transform btn = Find(canvas.transform, "Btn_ConfirmLoadout");
            Assert.AreEqual("Button_Equip", btn.GetComponent<Image>().sprite.name, "the kit's blue button, not the old flat SL_ConfirmLoadout plate");
            Text label = btn.Find("Text").GetComponent<Text>();
            Rect b = RectOf((RectTransform)btn), l = RectOf(label.rectTransform);
            Assert.IsTrue(b.Contains(l.min) && b.Contains(new Vector2(l.xMax - 0.5f, l.yMax - 0.5f)));
            Assert.GreaterOrEqual(label.resizeTextMinSize, 18);
            Assert.AreEqual("CONFIRM LOADOUT", label.text);
        }

        [Test]
        public void TheSpellScreen_DrawsNoPieceFromTheOldSlKit_AndTheLayoutAuditIsClean()
        {
            GameObject canvas = OpenSpells();
            foreach (Image im in canvas.GetComponentsInChildren<Image>(false))
                if (im.enabled && im.gameObject.activeInHierarchy && im.sprite != null) Assert.IsFalse(im.sprite.name.StartsWith("SL_"), im.name + " draws the old kit's " + im.sprite.name);
            LayoutAudit.Report r = LayoutAudit.Scan(canvas.transform);
            Assert.AreEqual(0, r.TextOverlaps, "overlapping texts");
        }

        // ---- owner QA 2026-11-08: Cards skill plates, Formation HUD and tile anchoring, Deck compare

        [Test]
        public void TheCardsSkillLines_SitOnDarkPlates_AtTwentyTwoPixels_AndNeverTruncate()
        {
            var c = Host<CollectionPresenter>("Cards"); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Settle(c.CanvasObjectForTests);
            foreach (string row in new[] { "SkillRow1", "SkillRow2" })
            {
                Transform r = Find(c.CanvasObjectForTests.transform, row);
                Image plate = r.Find("SkillTextPlate").GetComponent<Image>();
                Assert.GreaterOrEqual(plate.color.a, 0.8f - 0.001f, row + ": a dark plate under the text");
                Assert.Less(plate.color.r + plate.color.g + plate.color.b, 0.6f, row + ": the plate is dark");
                Text t = r.GetComponentsInChildren<Text>(true).First(x => x.transform.parent == r);
                Assert.AreEqual(CollectionPresenter.SkillTextSize, t.resizeTextMaxSize, row + ": 22 px is the largest size");
                Assert.AreNotEqual(VerticalWrapMode.Truncate, t.verticalOverflow, row + ": never clipped");
                Assert.Less(plate.transform.GetSiblingIndex(), t.transform.GetSiblingIndex(), row + ": the plate is under its text");
            }
        }

        [Test]
        public void TheDeckTab_ShowsTheCompareStatsInline_AndSwitchingDeckSlotsRedrawsThem()
        {
            var d = Host<DeckBuilderPresenter>("Deck"); d.Initialize(onBackToHome: () => { });
            GameObject canvas = GameObject.Find("DeckBuilderCanvas"); Settle(canvas);
            Transform cmp = Find(canvas.transform, "DeckCompare");
            Assert.IsNotNull(cmp, "the compare panel is part of the Deck tab, not a popup");
            Assert.IsNull(Find(canvas.transform, "DeckInfoPopup"), "no popup opened");
            d.SetAndConfirmDeckForTests(CardDatabase.Instance.AllCards.Take(10).Select(c => c.Id));
            Settle(canvas);
            Assert.IsNotNull(Find(cmp, "CompareTotals_0"), "DECK 1 shows its end-formation totals");
            Assert.IsNull(Find(cmp, "CompareTotals_1"), "DECK 2 is empty until it is built");
            DeckInfoStats.Result one = d.StatsForSlot(0);
            Assert.AreEqual(10, one.Count);
            Assert.AreEqual(one.Lanes.Values.Sum(l => l.Attack) + one.Synergies.Sum(s => s.AttackBonus), one.TotalAttack, "total ATK = lanes + synergy");
            d.SelectDeckSlotForTests(1); Settle(canvas);
            Assert.AreEqual(1, d.DeckSlotForTests);
            Assert.AreEqual(10, d.StatsForSlot(0).Count, "DECK 1 keeps its cards while DECK 2 is edited");
            Assert.AreEqual(0, d.StatsForSlot(1).Count);
            d.SelectDeckSlotForTests(0);
            Assert.AreEqual(0, d.DeckSlotForTests);
        }

        [Test]
        public void TheFormationTab_ShowsTheAvatarAsAHudStrip_PlaquesInsideTheMargin_AndTileAnchoringStaysOnTheRing()
        {
            var d = Host<DeckBuilderPresenter>("Deck"); d.Initialize(onBackToHome: () => { });
            GameObject canvas = GameObject.Find("DeckBuilderCanvas");
            d.SetAndConfirmDeckForTests(CardDatabase.Instance.AllCards.Take(10).Select(c => c.Id));
            d.ShowFormationTab(); Settle(canvas);
            Transform hudPlate = Find(canvas.transform, "AvatarHudPlate");
            Assert.IsNotNull(hudPlate, "the Avatar is a HUD frame on the Formation tab");
            Rect hud = RectOf((RectTransform)hudPlate);
            Assert.GreaterOrEqual(hud.xMin, 24f - 0.5f, "inside the 24 px margin");
            foreach (Lane lane in FormationPreview.Lanes)
            {
                Rect plaque = RectOf((RectTransform)Find(canvas.transform, "Plaque_" + lane));
                Assert.GreaterOrEqual(plaque.xMin, 24f - 0.5f, lane + " plaque is inside x >= 24");
            }
            Assert.AreEqual(1.15f * 100f, DeckBuilderPresenter.FormationTileMaxWidth(100f), 0.001f, "a placed card is at most 1.15 x the ring pitch");
            float tileH = 146f;
            Assert.Greater(DeckBuilderPresenter.FormationTileCenterY(300f, tileH, 1f, true), 300f - tileH, "a card stands on its ring: its centre is above the ring centre by less than its height");
            Assert.GreaterOrEqual(DeckBuilderPresenter.FormationTileCenterY(0f, tileH, 1f, true) - tileH * 0.5f, 100f - 0.01f, "and never rides up under the header");
        }
    }
}
