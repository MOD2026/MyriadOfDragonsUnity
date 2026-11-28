using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Empire Building Detail binds the owner-approved shell (building_detail_v2), which already draws the header,
    /// close X, description/benefit/milestone/requirement/duration wells, the UPGRADE and VIEW REQUIREMENTS buttons and
    /// the footer - with bracketed placeholders baked in. The runtime must therefore add no second title, Back, Upgrade,
    /// requirements or footer label, print no developer copy or bracketed placeholder, and keep the building render inside
    /// the shell's left artwork well. Measured as fractions of the popup panel so it does not depend on Game view size.
    /// </summary>
    public class EmpireBuildingDetailShellBindingTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDBuildingShell_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("BuildingShellHost");
            EmpireBuildingDetailPresenter.ForceGenericShellForTests = true; // these tests describe the generic shell; the approved shell has its own tests
        }

        [TearDown]
        public void TearDown()
        {
            EmpireBuildingDetailPresenter.ForceGenericShellForTests = false;
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private EmpireBuildingDetailPresenter Open(EmpireBuildingKind kind, Action onClose = null, Action<EmpireBuildingKind> onUpgrade = null)
        {
            var p = _host.GetComponent<EmpireBuildingDetailPresenter>() ?? _host.AddComponent<EmpireBuildingDetailPresenter>();
            p.Initialize(kind, onClose, onUpgrade);
            Canvas.ForceUpdateCanvases();
            return p;
        }

        private static IEnumerable<EmpireBuildingKind> AllKinds() => Enum.GetValues(typeof(EmpireBuildingKind)).Cast<EmpireBuildingKind>();

        private static Transform Panel(EmpireBuildingDetailPresenter p) => p.CanvasObjectForTests.transform.Find("DetailPanel");

        /// <summary>rt as a fraction of the shell panel (x right, y UP).</summary>
        private static Rect Frac(RectTransform rt, RectTransform panel)
        {
            var c = new Vector3[4];
            var r = new Vector3[4];
            rt.GetWorldCorners(c);
            panel.GetWorldCorners(r);
            float w = r[2].x - r[0].x, h = r[2].y - r[0].y;
            return Rect.MinMaxRect((c.Min(v => v.x) - r[0].x) / w, (c.Min(v => v.y) - r[0].y) / h,
                (c.Max(v => v.x) - r[0].x) / w, (c.Max(v => v.y) - r[0].y) / h);
        }

        private static Rect ArtFrac(Rect art) => EmpireBuildingDetailPresenter.ArtToSurface(art);

        private static string[] AllText(EmpireBuildingDetailPresenter p) =>
            p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();

        // ------------------------------------------------------------------ duplicate controls / labels

        [Test]
        public void ThereIsExactlyOneBack_OneUpgrade_OneRequirementsControl_AndNoneCarriesADuplicateLabel()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                Button[] buttons = p.CanvasObjectForTests.GetComponentsInChildren<Button>(true);
                Assert.AreEqual(1, buttons.Count(b => b.name == "Btn_Return"), kind + ": one Back/close control");
                Assert.AreEqual(0, buttons.Count(b => b.name == "Btn_Close"), kind + ": no second X");
                Assert.AreEqual(1, buttons.Count(b => b.name == "Btn_Upgrade"), kind + ": one Upgrade control");
                Assert.AreEqual(1, buttons.Count(b => b.name == "Btn_ViewRequirements"), kind + ": one requirements control");
                Assert.AreEqual(3, buttons.Count(b => !IsFunctionButton(b.name)), kind + ": nothing else is tappable except the building's one function button");
                Assert.LessOrEqual(buttons.Count(b => IsFunctionButton(b.name)), 1, kind + ": at most one function button (P2602)");
                foreach (Button b in buttons)
                    Assert.AreEqual(0, b.GetComponentsInChildren<Text>(true).Length, kind + "/" + b.name + ": the shell's own art is the label - no runtime label on top");
            }
        }

        [Test]
        public void NoRuntimeLayerRepeatsWhatTheShellBakes_TitleBackUpgradeRequirementsOrFooter()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                string[] texts = AllText(Open(kind));
                foreach (string baked in new[] { "BUILDING DETAIL", "RETURN TO EMPIRE", "X", "UPGRADE", "VIEW REQUIREMENTS >", "VIEW REQUIREMENTS", "EMPIRE BUILDING", "VARIANT ONLY" })
                    CollectionAssert.DoesNotContain(texts, baked, kind + ": runtime must not print '" + baked + "' over the shell that already draws it");
            }
        }

        [Test]
        public void TheFooterLineIsPrintedOnce_NotAsFramingAndAgainAsStatus()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                string footer = p.FooterTextForTests.text;
                Assert.IsFalse(string.IsNullOrEmpty(footer), kind.ToString());
                Assert.AreEqual(1, AllText(p).Count(t => t == footer), kind + ": one footer line");
                Assert.AreEqual(footer, p.StatusTextForTests, "the status IS the footer");
                Assert.AreEqual(EmpireBuildingDetailCopy.FormatVariantFraming(kind), footer, "existing approved framing copy, unchanged");
            }
        }

        // ------------------------------------------------------------------ developer copy / placeholders

        [Test]
        public void NoDeveloperCopy_NoBracketedPlaceholder_ForAnyBuilding()
        {
            string[] developerFragments =
                { "[", "]", "[runtime]", "(v1)", "v1 ", "v2 ", "frozen save", "not persisted", "Phase-1", "not locked", "locked Empire pacing",
                  "register", "OPEN", "Goes Here", "docs/" };
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                foreach (string text in AllText(Open(kind)))
                    foreach (string dev in developerFragments)
                        StringAssert.DoesNotContain(dev, text, kind + ": developer/placeholder text reached the player: \"" + text + "\"");
            }
        }

        [Test]
        public void ButtonPresses_NeverPutDeveloperMessagesOnScreen()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                string before = p.StatusTextForTests;
                EmpireBuildingDetailUpgradeResult result = p.PressUpgradeForTests();
                Assert.IsNotNull(result);
                if (result.Status == EmpireBuildingDetailUpgradeStatus.StartedV1)
                {
                    // A started V1 upgrade returns the player to Empire (queue/timer live there): the popup is gone.
                    Assert.IsNull(p.CanvasObjectForTests, kind + ": a started upgrade closes the popup instead of trapping the player");
                    continue;
                }

                // D51: a blocked press now shows the real reason (insufficient Gold/Materials, Castle level) - player copy, never developer copy.
                StringAssert.DoesNotContain("[", p.StatusTextForTests ?? string.Empty, kind + ": no bracketed placeholder");
                StringAssert.DoesNotContain("unavailable right now", p.StatusTextForTests ?? string.Empty, kind + ": the dead Materials branch is gone");
                foreach (string text in AllText(p))
                {
                    StringAssert.DoesNotContain("frozen save", text);
                    StringAssert.DoesNotContain("construction queue", text);
                }
            }
        }

        [Test]
        public void PlayerCopy_DropsAnyBracketedValue_AndDurationKeepsOnlyTheValue()
        {
            Assert.AreEqual(string.Empty, EmpireBuildingDetailPresenter.PlayerCopy("[runtime] — v2 next-tier numeric payoff not locked"));
            Assert.AreEqual(string.Empty, EmpireBuildingDetailPresenter.PlayerCopy("LEVEL [runtime] (v2 level field not on save)"));
            Assert.AreEqual(string.Empty, EmpireBuildingDetailPresenter.PlayerCopy(null));
            Assert.AreEqual("Cap 20 · Start HP 200", EmpireBuildingDetailPresenter.PlayerCopy("  Cap 20 · Start HP 200 "));
            Assert.AreEqual("30m", EmpireBuildingDetailPresenter.DurationValue("30m — Build duration uses the locked Empire pacing curve (30min–14d by target band)."));
            Assert.AreEqual("Next-tier payoff is on the Empire row before Gold commit.",
                EmpireBuildingDetailPresenter.PlayerCopy("Next-tier payoff is on the Empire row before Gold commit (v1)."), "version tags are stripped");
            Assert.AreEqual("MAX", EmpireBuildingDetailPresenter.DurationValue("MAX — no further build timer"));
        }

        [Test]
        public void RealDataStillReachesThePlayer_NameLevelBenefitCostAndDuration()
        {
            EmpireBuildingDetailPresenter castle = Open(EmpireBuildingKind.Castle);
            Transform panel = Panel(castle);
            Assert.AreEqual("CASTLE", panel.Find("BuildingName").GetComponent<Text>().text);
            StringAssert.StartsWith("LEVEL", panel.Find("BuildingLevel").GetComponent<Text>().text);
            StringAssert.Contains("Gold", panel.Find("UpgradeCost").GetComponent<Text>().text);
            StringAssert.Contains("Cap", panel.Find("CurrentBenefit").GetComponent<Text>().text);
            Assert.IsFalse(string.IsNullOrEmpty(panel.Find("Duration").GetComponent<Text>().text));
        }

        // ------------------------------------------------------------------ the model stays in its well

        [Test]
        public void ThePopupIsOneDetailSurface_NoModelWell_NoWellMasks_AtTheHandoffRect()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                Transform panel = Panel(p);
                Assert.IsNull(panel.Find("BuildingArt"), kind + ": the building artwork lives in the Empire screen's well, not the popup");
                Assert.IsNull(panel.Find("ShellMask_WellTop"), kind + ": no model-well mask");
                Assert.IsNull(panel.Find("ShellMask_WellSide"), kind + ": no model-well mask");

                RectTransform r = (RectTransform)panel;
                Rect sr = EmpireBuildingDetailPresenter.SurfacePx;
                Assert.AreEqual(sr.xMin / 1920f, r.anchorMin.x, 0.001f, kind.ToString());
                Assert.AreEqual(1f - sr.yMax / 1080f, r.anchorMin.y, 0.001f, kind.ToString());
                Assert.AreEqual(sr.xMax / 1920f, r.anchorMax.x, 0.001f, kind.ToString());
                Assert.AreEqual(1f - sr.yMin / 1080f, r.anchorMax.y, 0.001f, kind.ToString());
            }
        }

        [Test]
        public void UpgradeControl_IsShownOnlyWhereTheUpgradeIsWired()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                bool wired = EmpireBuildingRoster.Get(kind).HasUpgradeLadder;
                Assert.AreEqual(wired, p.UpgradeButtonActiveForTests, kind + ": D51 - the Upgrade control is active for every building with an upgrade ladder (all but Guild Hall).");
            }
        }

        // ------------------------------------------------------------------ raycast ownership

        private static bool IsFunctionButton(string n) => n.StartsWith("Btn_Fn_") || n == "Btn_QuarryClaim" || n == "Btn_Research" || n == "Btn_EmbassyHelp";

        [Test]
        public void OnlyTheThreeHitRegionsAndTheDimmerTakeRaycasts_MasksAndTextAreArt()
        {
            foreach (EmpireBuildingKind kind in AllKinds())
            {
                EmpireBuildingDetailPresenter p = Open(kind);
                Transform canvas = p.CanvasObjectForTests.transform;
                string[] raycasters = canvas.GetComponentsInChildren<Graphic>(true)
                    .Where(g => g.raycastTarget && !IsFunctionButton(g.name)).Select(g => g.name).OrderBy(n => n).ToArray();      // P2602: the building's function button (AVATAR, DECK, ...) is a fourth, separate control
                string[] expected = new[] { "Dimmer", "Btn_Return", "Btn_ViewRequirements", "Btn_Upgrade" }.OrderBy(n => n).ToArray();
                CollectionAssert.AreEqual(expected, raycasters, kind + ": only the popup dimmer and the three hit regions receive taps");
                Assert.IsFalse(Panel(p).GetComponent<Image>().raycastTarget, "the shell art itself takes no taps");
            }
        }

        [Test]
        public void MaskAndHitRegionOrder_TextAboveMasks_HitRegionsLast()
        {
            EmpireBuildingDetailPresenter p = Open(EmpireBuildingKind.Storage);
            Transform panel = Panel(p);
            int lastMask = panel.Cast<Transform>().Where(t => t.name.StartsWith("ShellMask_")).Max(t => t.GetSiblingIndex());
            foreach (string text in new[] { "BuildingName", "CurrentBenefit", "UpgradeCost", "Duration", "VariantFraming" })
                Assert.Greater(panel.Find(text).GetSiblingIndex(), lastMask, text + " is drawn above every mask");
            int firstHit = new[] { "Btn_Return", "Btn_ViewRequirements", "Btn_Upgrade" }.Min(n => panel.Find(n).GetSiblingIndex());
            Assert.Greater(firstHit, panel.Find("VariantFraming").GetSiblingIndex());
        }

        // ------------------------------------------------------------------ callbacks + lifecycle

        [Test]
        public void CloseFiresOnce_UpgradeCallbackStillFiresForV1Buildings_RequirementsShowsTheApprovedLine()
        {
            int closed = 0;
            var upgraded = new List<EmpireBuildingKind>();
            MyriadOfDragons.Data.SaveManager.SaveData.gold = 1000000;
            MyriadOfDragons.Data.SaveManager.SaveData.constructionMaterials = 1000000; // the press is quote-checked first (D51)
            EmpireBuildingDetailPresenter p = Open(EmpireBuildingKind.Castle, () => closed++, k => upgraded.Add(k));

            Panel(p).Find("Btn_ViewRequirements").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(EmpireCastleInterlock.PlayerStatus, p.StatusTextForTests);

            // Upgrade fires the callback, then closes the popup and returns to Empire (fires close exactly once).
            Panel(p).Find("Btn_Upgrade").GetComponent<Button>().onClick.Invoke();
            CollectionAssert.AreEqual(new[] { EmpireBuildingKind.Castle }, upgraded);
            Assert.AreEqual(1, closed);
            Assert.IsNull(p.CanvasObjectForTests, "a started upgrade tears the popup down");

            // A second close on an already-closed popup is a safe no-op.
            p.TeardownUI();
            Assert.AreEqual(1, closed);

            // The X still closes an open popup exactly once.
            EmpireBuildingDetailPresenter q = Open(EmpireBuildingKind.Castle, () => closed++, k => upgraded.Add(k));
            Panel(q).Find("Btn_Return").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(2, closed);
            Assert.IsNull(q.CanvasObjectForTests, "closing tears the popup down");
        }

        [Test]
        public void TappingTheDimmerOutsideThePanelDismisses_ButTappingThePanelDoesNot()
        {
            int closed = 0;
            EmpireBuildingDetailPresenter p = Open(EmpireBuildingKind.Castle, () => closed++, null);
            Transform dimmer = p.CanvasObjectForTests.transform.Find("Dimmer");
            var panelRect = (RectTransform)Panel(p);

            var inside = new UnityEngine.EventSystems.PointerEventData(null)
                { position = RectTransformUtility.WorldToScreenPoint(null, panelRect.position) };
            UnityEngine.EventSystems.ExecuteEvents.Execute(dimmer.gameObject, inside, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(0, closed, "a tap on the panel itself must not dismiss");
            Assert.IsNotNull(p.CanvasObjectForTests);

            var outside = new UnityEngine.EventSystems.PointerEventData(null)
                { position = new Vector2(2f, 2f) };
            UnityEngine.EventSystems.ExecuteEvents.Execute(dimmer.gameObject, outside, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(1, closed, "a tap on the dimmed area outside the panel dismisses");
            Assert.IsNull(p.CanvasObjectForTests);
        }

        [Test]
        public void UpgradeAvailability_IsUnchanged_AndAnInertBakedButtonIsCoveredForNonUpgradeBuildings()
        {
            EmpireBuildingDetailPresenter guild = Open(EmpireBuildingKind.GuildHall);
            Assert.IsFalse(guild.UpgradeButtonActiveForTests);
            Assert.AreEqual(EmpireBuildingDetailUpgradeStatus.NonUpgradeBuilding, guild.PressUpgradeForTests().Status);
            Assert.IsNotNull(Panel(guild).Find("ShellMask_Upgrade"), "no inert UPGRADE button is left on screen");

            EmpireBuildingDetailPresenter castle = Open(EmpireBuildingKind.Castle);
            Assert.IsTrue(castle.UpgradeButtonActiveForTests);
            Assert.IsNull(Panel(castle).Find("ShellMask_Upgrade"));
        }

        [Test]
        public void ReopenAndTeardown_LeaveOnePopup_ThenNone_WithNoStaleReferences()
        {
            EmpireBuildingDetailPresenter p = Open(EmpireBuildingKind.Storage);
            Open(EmpireBuildingKind.Quarry);
            Open(EmpireBuildingKind.Academy);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == EmpireBuildingDetailPresenter.CanvasName));
            Assert.AreEqual(EmpireBuildingKind.Academy, p.KindForTests);

            p.TeardownUI();
            p.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == EmpireBuildingDetailPresenter.CanvasName));
            Assert.IsNull(p.StatusTextForTests);
            Assert.IsNull(p.FooterTextForTests);
            Assert.IsFalse(p.UpgradeButtonActiveForTests);
        }
    }
}
