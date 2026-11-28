using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// BLDFN: one click-through test per Empire building. Each test opens the real Home, then the real Empire, then the building's sheet through <see cref="EmpirePresenter.OpenBuildingDetailForTests"/>, taps the function button at its CENTRE through the
    /// GraphicRaycasters and ExecuteEvents (the way a finger does), and asserts the screen or the state that results. UPGRADE is tapped the same way and the Gold / Materials, the timer, the speed-up, the completion and the Castle interlock are asserted.
    /// </summary>
    public class BuildingFunctionClickTests
    {
        private const int AW = 1257, AH = 707;

        private sealed class Rig : IDisposable
        {
            public MockProofCapture Mp; public RenderTexture Rt; public Camera Cam; public List<Canvas> Canvases = new List<Canvas>(); public List<GraphicRaycaster> Raycasters = new List<GraphicRaycaster>();
            public GameObject HomeGo; public HomePagePresenter Home; public EmpirePresenter Empire;
            public PlayerProfile Profile => SaveManager.SaveData;

            public Rig(Action<PlayerProfile> tweak = null)
            {
                Mp = new MockProofCapture(); Mp.SetUp();
                BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(MockProofCapture).GetMethod("OwnerFlags", nonPublic).Invoke(Mp, new object[] { null });
                typeof(MockProofCapture).GetMethod("OwnerProfile", nonPublic).Invoke(Mp, new object[] { true });
                if (tweak != null) tweak(Profile);
                HomeGo = new GameObject("BldfnHome");
                Home = HomeGo.AddComponent<HomePagePresenter>(); Home.BuildHomePageUIForTests();
                Home.OpenEmpireForTests();
                Empire = Home.GetComponent<EmpirePresenter>();
                Assert.IsNotNull(Empire, "the Empire opens from Home");
                Prepare();
            }

            public void OpenSheet(EmpireBuildingKind kind) { Empire.OpenBuildingDetailForTests(kind); Prepare(); }

            public void Prepare()
            {
                if (Rt == null) Rt = new RenderTexture(AW, AH, 24);
                Canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c != null && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace && c.gameObject.activeInHierarchy).ToList();
                foreach (Canvas cv in Canvases)
                {
                    if (cv.renderMode == RenderMode.ScreenSpaceCamera && cv.worldCamera != null) { if (cv.worldCamera.targetTexture == null) cv.worldCamera.targetTexture = Rt; continue; }
                    if (Cam == null) { Cam = new GameObject("AuditCamera").AddComponent<Camera>(); Cam.orthographic = true; Cam.clearFlags = CameraClearFlags.SolidColor; Cam.targetTexture = Rt; }
                    cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = Cam; cv.planeDistance = 1f;
                    foreach (CanvasGroup g in cv.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
                    cv.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                }
                Canvas.ForceUpdateCanvases();
                foreach (Camera rc in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (rc != null && rc.enabled && rc.targetTexture != null) rc.Render();
                Raycasters = new List<GraphicRaycaster>();
                foreach (Canvas cv in Canvases) if (cv != null) Raycasters.AddRange(cv.GetComponentsInChildren<GraphicRaycaster>(true));
            }

            public IEnumerable<Button> Buttons()
            {
                Prepare();
                foreach (Canvas cv in Canvases) foreach (Button b in cv.GetComponentsInChildren<Button>(false)) if (b != null && b.isActiveAndEnabled) yield return b;
            }

            public Button Find(string name) { foreach (Button b in Buttons()) if (b.name == name) return b; return null; }
            public bool HasButton(string name) => Find(name) != null;
            public bool AnyFunctionButton() { foreach (Button b in Buttons()) if (b.name.StartsWith("Btn_Fn_") || b.name == "Btn_QuarryClaim" || b.name == "Btn_Research" || b.name == "Btn_EmbassyHelp") return true; return false; }

            public Text TextNamed(string name) { foreach (Canvas cv in Canvases) foreach (Text t in cv.GetComponentsInChildren<Text>(false)) if (t.name == name) return t; return null; }
            public string AllText() { var sb = new System.Text.StringBuilder(); foreach (Canvas cv in Canvases) foreach (Text t in cv.GetComponentsInChildren<Text>(false)) sb.AppendLine(t.text); return sb.ToString(); }

            private Camera CamOf(Component c) { Canvas cv = c.GetComponentInParent<Canvas>().rootCanvas; return cv.worldCamera != null ? cv.worldCamera : Cam; }
            public Vector2 Centre(Button b) { RectTransform rt = (RectTransform)b.transform; return CamOf(b).WorldToScreenPoint(rt.TransformPoint(rt.rect.center)); }

            public List<RaycastResult> HitsAt(Vector2 sp)
            {
                var ped = new PointerEventData(null) { position = sp };
                var hits = new List<RaycastResult>();
                foreach (GraphicRaycaster gr in Raycasters) { if (gr == null) continue; var part = new List<RaycastResult>(); gr.Raycast(ped, part); hits.AddRange(part); }
                hits.Sort((a, c) => a.sortingLayer != c.sortingLayer ? c.sortingLayer.CompareTo(a.sortingLayer) : a.sortingOrder != c.sortingOrder ? c.sortingOrder.CompareTo(a.sortingOrder) : c.depth.CompareTo(a.depth));
                return hits;
            }

            private static string PathOf(Transform t) { string p = t.name; for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p; return p; }

            /// <summary>The real tap: the first raycast hit at the button centre must be the button or its child, then pointer down, up and click run through ExecuteEvents.</summary>
            public void Tap(string name)
            {
                Button b = Find(name);
                Assert.IsNotNull(b, "no active button named " + name);
                Tap(b, name);
            }

            public void Tap(Button b, string what)
            {
                Vector2 sp = Centre(b);
                List<RaycastResult> hits = HitsAt(sp);
                if (hits.Count == 0) Assert.Fail(what + ": nothing at the centre " + sp + " (the tap does nothing)");
                GameObject top = hits[0].gameObject;
                if (!(top.transform == b.transform || top.transform.IsChildOf(b.transform))) Assert.Fail(what + ": the centre hits " + PathOf(top.transform) + ", not the button");
                Assert.IsTrue(b.IsInteractable(), what + ": the button is not interactable");
                var ped = new PointerEventData(EventSystem.current) { position = sp, button = PointerEventData.InputButton.Left, pointerCurrentRaycast = hits[0], pointerPressRaycast = hits[0] };
                ped.pointerPress = top; ped.rawPointerPress = top; ped.pointerEnter = top; ped.clickCount = 1;
                GameObject down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(top); if (down != null) ExecuteEvents.Execute(down, ped, ExecuteEvents.pointerDownHandler);
                GameObject up = ExecuteEvents.GetEventHandler<IPointerUpHandler>(top); if (up != null) ExecuteEvents.Execute(up, ped, ExecuteEvents.pointerUpHandler);
                GameObject click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
                Assert.IsNotNull(click, what + ": nothing under the pointer handles a click");
                ExecuteEvents.Execute(click, ped, ExecuteEvents.pointerClickHandler);
                Prepare();
            }

            public void Dispose()
            {
                try
                {
                    EmpireConstructionTimer.ClearTestClock();
                    ReleaseFlags.SetBetaUnlockAllForTests(null);
                    foreach (Camera c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && (c.name == "OwnerCamera" || c.name == "AuditCamera")) { c.targetTexture = null; UnityEngine.Object.DestroyImmediate(c.gameObject); }
                    foreach (Canvas cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (cv != null && cv.transform.parent == null) UnityEngine.Object.DestroyImmediate(cv.gameObject);
                    if (Rt != null) { Rt.Release(); UnityEngine.Object.DestroyImmediate(Rt); }
                    if (HomeGo != null) UnityEngine.Object.DestroyImmediate(HomeGo);
                    MethodInfo reset = typeof(MockProofCapture).GetMethod("OwnerFlagsReset", BindingFlags.NonPublic | BindingFlags.Static);
                    if (reset != null) reset.Invoke(null, null);
                    Mp.TearDown();
                }
                catch (Exception) { }
            }
        }

        private static void Rich(PlayerProfile p)
        {
            p.gold = 5_000_000; p.constructionMaterials = 5_000_000; p.gems = 5_000;
            EmpireConstructionSlots.Store(p, new List<EmpireConstructionState>());
        }

        // ---------------------------------------------------------------- the function buttons

        [Test]
        public void Castle_Avatar_OpensTheAvatarScreen()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Castle);
                r.Tap("Btn_Fn_Avatar");
                Assert.IsNotNull(r.Home.GetComponent<AvatarPresenter>(), "AVATAR opens the Avatar screen");
                Assert.IsNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName), "the sheet closes");
            }
        }

        [Test]
        public void Barracks_Deck_OpensTheDeckBuilder()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Barracks);
                r.Tap("Btn_Fn_Deck");
                Assert.IsNotNull(GameObject.Find("DeckBuilderCanvas"), "DECK opens the Deck Builder");
                Assert.IsNull(r.Home.GetComponent<AvatarPresenter>());
            }
        }

        [Test]
        public void Gate_Campaign_OpensTheCampaignMap()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Gate);
                r.Tap("Btn_Fn_Campaign");
                Assert.IsTrue(r.Home.GetComponent<CampaignChapterHubPresenter>() != null || GameObject.Find("CampaignMapCanvas") != null || GameObject.Find("StoryCanvas") != null, "CAMPAIGN opens the Campaign screen (chapter hub or map)");
                Assert.IsNull(r.Home.GetComponent<AvatarPresenter>(), "and not the Avatar screen");
            }
        }

        [Test]
        public void Academy_Research_OpensTheResearchScreen()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Academy);
                r.Tap("Btn_Research");
                var research = UnityEngine.Object.FindFirstObjectByType<EmpireResearchPresenter>();
                Assert.IsNotNull(research, "RESEARCH opens the Academy research screen");
                Assert.IsNotNull(r.TextNamed("Name"), "the screen lists research nodes");
            }
        }

        [Test]
        public void TrainingGrounds_Train_OpensTheTrainingGroundsScreen_NotTheAvatar_AndBothTabsWork()
        {
            string cardId = null;
            using (var r = new Rig(p =>
            {
                Rich(p); p.avatarLevel = 10;
                EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.TrainingGrounds, 3);
                p.collectionWallet ??= new CollectionMaterialWallet(); p.collectionWallet.xpTrainingDay = string.Empty;
                CardProgressionRecord rec = p.cardProgression.OrderBy(x => x.cardId).First(); cardId = rec.cardId; rec.cardLevel = 99; rec.trainingXp = 0;      // level 99 sorts first and cannot level up from one session
                foreach (string key in new[] { "AVATAR_TRAIN", "AVATAR_TRAIN_CUT", "AVATAR_TRAIN_LASTDAY" }) { var it = p.research.items.Find(i => i.itemId == key); if (it != null) it.completedRank = 0; }
            }))
            {
                PlayerProfile p = r.Profile;
                r.OpenSheet(EmpireBuildingKind.TrainingGrounds);
                r.Tap("Btn_Fn_Train");
                TrainingGroundsPresenter tg = UnityEngine.Object.FindFirstObjectByType<TrainingGroundsPresenter>();
                Assert.IsNotNull(tg, "TRAIN opens the Training Grounds screen");
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<AvatarPresenter>(), "TRAIN does not open the Avatar screen");
                StringAssert.Contains("Training Grounds Lv 3", tg.HeaderTextForTests, "the header says what the building does and its level");

                // AVATAR TRAINING: START begins the timer, the status line counts it
                Assert.IsFalse(tg.CardsTabShown);
                Assert.IsFalse(AvatarTraining.IsTraining(p));
                r.Tap(TrainingGroundsPresenter.AvatarButtonName);
                Assert.IsTrue(AvatarTraining.IsTraining(p), "START begins the Avatar timer");
                StringAssert.Contains("left", tg.AvatarStatusTextForTests, "the remaining time is shown");

                // CARD TRAINING: pick a card, pay Gold, gain XP by the Cards screen's own rule plus the building bonus
                r.Tap(TrainingGroundsPresenter.CardsTabName);
                Assert.IsTrue(tg.CardsTabShown);
                r.Tap(TrainingGroundsPresenter.CardRowPrefix + cardId);
                Assert.AreEqual(cardId, tg.SelectedCardId);
                CardSkillView view = CardProgressionService.GetView(cardId);
                int bonus = BuildingEffects.TrainingBonus(p);
                Assert.Greater(bonus, 0, "a level 3 Training Grounds gives a bonus");
                Assert.AreEqual(CardXpSourceRules.TrainingXp + bonus, view.TrainingXp, "the screen shows the same XP the rule grants");
                int goldBefore = p.gold;
                r.Tap(TrainingGroundsPresenter.CardButtonName);
                CardProgressionRecord after = p.cardProgression.First(x => x.cardId == cardId);
                Assert.AreEqual(goldBefore - view.TrainingGold, p.gold, "TRAIN pays the Gold");
                Assert.AreEqual(view.TrainingXp, after.trainingXp, "the card gains the shown XP");
                StringAssert.Contains("TRAINED", tg.CardResultTextForTests);
                r.Tap(TrainingGroundsPresenter.CardButtonName);
                StringAssert.Contains("Already trained", tg.CardResultTextForTests, "a second session the same day names its reason");
                Assert.AreEqual(goldBefore - view.TrainingGold, p.gold, "and charges nothing");
            }
        }

        [Test]
        public void TrainingGrounds_AvatarTab_CollectRaisesTheLevel()
        {
            using (var r = new Rig(p =>
            {
                Rich(p); p.avatarLevel = 10;
                foreach (string key in new[] { "AVATAR_TRAIN", "AVATAR_TRAIN_CUT", "AVATAR_TRAIN_LASTDAY" }) { var it = p.research.items.Find(i => i.itemId == key); if (it != null) it.completedRank = 0; }
            }))
            {
                PlayerProfile p = r.Profile;
                Assert.IsTrue(AvatarTraining.Start(p, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 2_000L * 3_600_000L), "a timer that started long ago");
                r.OpenSheet(EmpireBuildingKind.TrainingGrounds);
                r.Tap("Btn_Fn_Train");
                Assert.IsTrue(AvatarTraining.IsReady(p, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                r.Tap(TrainingGroundsPresenter.AvatarButtonName);
                Assert.AreEqual(11, p.avatarLevel, "COLLECT raises the Avatar level");
                Assert.IsFalse(AvatarTraining.IsTraining(p));
            }
        }

        [Test]
        public void Quarry_Claim_PaysTheShownMaterials_ThenIsClaimedToday()
        {
            int expected = 0;
            using (var r = new Rig(p =>
            {
                Rich(p);
                EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Quarry, 3); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Storage, 3);
                p.constructionMaterials = 10;
                p.collectionWallet ??= new CollectionMaterialWallet(); p.collectionWallet.quarryClaimDay = string.Empty;
                expected = BuildingEffects.Granted(p, BuildingEffects.QuarryMaterialsPerDay(3)) - 10;
            }))
            {
                PlayerProfile p = r.Profile;
                Assert.Greater(expected, 0, "the Quarry has Materials to pay");
                r.OpenSheet(EmpireBuildingKind.Quarry);
                Text label = r.TextNamed("Btn_QuarryClaim_Label");
                Assert.IsNotNull(label, "the CLAIM label");
                StringAssert.Contains(expected.ToString(), label.text, "the button shows the amount it pays");
                r.Tap("Btn_QuarryClaim");
                Assert.AreEqual(10 + expected, p.constructionMaterials, "the Materials balance went up by the shown amount");
                r.Prepare();
                Button after = r.Find("Btn_QuarryClaim");
                Assert.IsNotNull(after);
                Assert.IsFalse(after.interactable, "the button is spent");
                Assert.AreEqual("CLAIMED TODAY", r.TextNamed("Btn_QuarryClaim_Label").text);
            }
        }

        [Test]
        public void Storage_HasNoFunctionButton_AndShowsCapacityAndStock()
        {
            using (var r = new Rig(p => { Rich(p); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Storage, 3); p.constructionMaterials = 1234; }))
            {
                r.OpenSheet(EmpireBuildingKind.Storage);
                Assert.IsFalse(r.AnyFunctionButton(), "Storage has no function button");
                int cap = BuildingEffects.StorageMaterialsCap(3);
                string all = r.AllText();
                StringAssert.Contains(EmpireBuildingEffectLogic.Num(cap), all, "the capacity is shown, formatted the way the panel formats it");
                StringAssert.Contains(EmpireBuildingEffectLogic.Num(1234) + " of " + EmpireBuildingEffectLogic.Num(cap), all, "the stored amount over the capacity is shown");
            }
        }

        [Test]
        public void Embassy_Help_OpensEmbassyHelp()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Embassy);
                r.Tap("Btn_EmbassyHelp");
                Assert.IsNotNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName).GetComponent<GuildHallEntryPresenter>(), "HELP opens the Embassy Help screen");
                StringAssert.Contains("EMBASSY HELP", r.AllText().ToUpperInvariant());
            }
        }

        [Test]
        public void TreeOfKnowledge_Evolve_OpensCardsOnTheEvolveFilter()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.TreeOfKnowledge);
                r.Tap("Btn_Fn_Evolve");
                CollectionPresenter cards = r.Home.GetComponent<CollectionPresenter>();
                Assert.IsNotNull(cards, "EVOLVE opens the Cards screen");
                Assert.AreEqual(CollectionPresenter.StateFilter.CanEvolve, cards.StateFilterForTests, "on the evolve filter");
            }
        }

        [Test]
        public void Prison_Skills_OpensCardsOnTheSkillPanel()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.Prison);
                r.Tap("Btn_Fn_Skills");
                CollectionPresenter cards = r.Home.GetComponent<CollectionPresenter>();
                Assert.IsNotNull(cards, "SKILLS opens the Cards screen");
                Assert.IsFalse(string.IsNullOrEmpty(cards.SelectedCardIdForTests), "a card is selected so its skill panel is shown");
                Transform panel = cards.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CardSkillPanel");
                Assert.IsNotNull(panel, "the skill panel exists");
                Assert.IsTrue(panel.gameObject.activeInHierarchy, "and is shown");
            }
        }

        [Test]
        public void GuildHall_Guild_OpensTheGuildHall()
        {
            using (var r = new Rig(Rich))
            {
                r.OpenSheet(EmpireBuildingKind.GuildHall);
                r.Tap("Btn_Fn_Guild");
                Assert.IsTrue(GameObject.Find(GuildHallEntryPresenter.CanvasName) != null || GameObject.Find("Cc10FrontierCanvas") != null, "GUILD opens the Guild Hall");
            }
        }

        // ---------------------------------------------------------------- UPGRADE on every building

        private static readonly EmpireBuildingKind[] Upgradable =
        {
            EmpireBuildingKind.Castle, EmpireBuildingKind.Barracks, EmpireBuildingKind.Gate, EmpireBuildingKind.Academy, EmpireBuildingKind.Storage,
            EmpireBuildingKind.TrainingGrounds, EmpireBuildingKind.Quarry, EmpireBuildingKind.Embassy, EmpireBuildingKind.TreeOfKnowledge, EmpireBuildingKind.Prison,
        };

        [Test]
        public void Upgrade_Spends_StartsATimer_SpeedUpShortensIt_AndCompletionRaisesTheLevel([ValueSource(nameof(Upgradable))] EmpireBuildingKind kind)
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;      // EditMode only: the construction FX calls Destroy, which Play Mode allows
            using (var r = new Rig(p => { Rich(p); if (kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Gate) EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Castle, 30); if (kind != EmpireBuildingKind.Castle && kind != EmpireBuildingKind.Barracks && kind != EmpireBuildingKind.Gate) EmpireBuildingLevels.SetLevel(p, kind, 2); }))
            {
                PlayerProfile p = r.Profile; EmpireBuildingId id = EmpireBuildingIdMap.IdOf(kind);
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(p, kind);
                Assert.IsTrue(quote.Startable, kind + ": the upgrade can start (block " + quote.Block + ")");
                int gold = p.gold, materials = p.constructionMaterials;
                r.OpenSheet(kind);
                r.Tap("Btn_Upgrade");
                Assert.AreEqual(gold - quote.GoldCost, p.gold, kind + ": the quoted Gold is spent");
                Assert.AreEqual(materials - quote.MaterialsCost, p.constructionMaterials, kind + ": the quoted Materials are spent");
                EmpireConstructionState slot = EmpireConstructionSlots.ForBuilding(p, id);
                Assert.IsNotNull(slot, kind + ": a construction timer exists");
                Assert.AreEqual(EmpireConstructionStatus.Building, slot.status);
                long now = EmpireConstructionTimer.UtcNowMs;
                Assert.That(slot.endsAtUtcMs - now, Is.InRange(quote.DurationSeconds * 1000L - 5_000L, quote.DurationSeconds * 1000L + 5_000L), kind + ": the timer is the quoted duration");

                r.OpenSheet(kind);
                StringAssert.Contains("left", r.AllText(), kind + ": the sheet shows the time remaining");

                long endsBefore = slot.endsAtUtcMs;
                SupplyBuyStatus bought = ShopSupplyOffers.TryBuy(p, ShopSupplyOffers.Find("builder_speedup"), DateTime.UtcNow.Ticks);
                Assert.AreEqual(SupplyBuyStatus.Bought, bought, kind + ": the builder speed-up can be bought");
                Assert.Less(slot.endsAtUtcMs, endsBefore, kind + ": the speed-up shortens the timer");

                EmpireConstructionTimer.UtcNowMsOverrideForTests = slot.endsAtUtcMs + 1_000L;
                EmpireConstructionService.AdvanceIfDue(p);
                if (GameObject.Find(EmpireBuildingDetailPresenter.CanvasName) != null) UnityEngine.Object.DestroyImmediate(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
                r.OpenSheet(kind);
                r.Tap("Btn_Claim");
                Assert.AreEqual(quote.TargetLevel, EmpireBuildingLevels.LevelOf(p, kind), kind + ": the level is raised when the timer completes");
            }
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void Upgrade_RespectsTheCastleInterlock_AndSpendsNothingWhenBlocked()
        {
            using (var r = new Rig(p => { Rich(p); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Quarry, 4); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Castle, 2); }))
            {
                ReleaseFlags.SetBetaUnlockAllForTests(false);
                PlayerProfile p = r.Profile;
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(p, EmpireBuildingKind.Quarry);
                Assert.AreEqual(EmpireUpgradeBlock.CastlePrerequisite, quote.Block, "a Quarry above the Castle needs the Castle first");
                int gold = p.gold, materials = p.constructionMaterials;
                r.OpenSheet(EmpireBuildingKind.Quarry);
                r.Tap("Btn_Upgrade");
                Assert.AreEqual(gold, p.gold, "nothing spent");
                Assert.AreEqual(materials, p.constructionMaterials);
                Assert.IsNull(EmpireConstructionSlots.ForBuilding(p, EmpireBuildingId.Quarry), "no timer started");
                StringAssert.Contains("Castle", r.AllText(), "the reason names the Castle");
            }
        }
    }

    /// <summary>BLDFN: the Training Grounds captures (both tabs) at the owner's two window sizes.</summary>
    public partial class MockProofCapture
    {
        private GameObject BldfnTrainingGrounds(bool cards)
        {
            PlayerProfile p = SaveManager.SaveData;
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.TrainingGrounds, 3);
            GameObject host = Host("OwnerTrainingGrounds");
            Canvas cv = UISharedFoundation.CreateScreenCanvas("OwnerTrainingGroundsCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false);
            TrainingGroundsPresenter tg = TrainingGroundsPresenter.Open(cv.transform, () => { });
            if (cards) tg.ShowTab(true);
            return cv.gameObject;
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_TrainingGrounds(int w, int h) => OwnerRun("training_grounds", w, h, true, () => BldfnTrainingGrounds(false));

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_TrainingGroundsCards(int w, int h) => OwnerRun("training_grounds_cards", w, h, true, () => BldfnTrainingGrounds(true));
    }
}
