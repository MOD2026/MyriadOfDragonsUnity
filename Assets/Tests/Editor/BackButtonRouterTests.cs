using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-398: the Android Back rules (BackButtonRouter) for every screen state, the canvas classification and the double-handling guard. Plain logic: no Update, no key reads.</summary>
    public class BackButtonRouterTests
    {
        [Test]
        public void Startup_DoesNothing_AndNeverArmsTheQuitConfirm()
        {
            var r = new BackButtonRouter();
            Assert.AreEqual(BackAction.None, r.Decide(BackScreenKind.Startup, 0f));
            Assert.IsFalse(r.QuitConfirmShowing);
        }

        [Test]
        public void Home_FirstBackShowsTheConfirm_ASecondBackWithinTwoSecondsQuits()
        {
            var r = new BackButtonRouter();
            Assert.AreEqual(BackAction.ShowQuitConfirm, r.Decide(BackScreenKind.Home, 10f));
            Assert.IsTrue(r.QuitConfirmShowing);
            Assert.AreEqual(BackAction.QuitNow, r.Decide(BackScreenKind.Home, 10f + BackButtonRouter.QuitWindowSeconds * 0.5f));
            Assert.IsFalse(r.QuitConfirmShowing, "quitting closes the confirm");
        }

        [Test]
        public void Home_ASecondBackAfterTheWindow_OnlyDismissesTheConfirm_ThenTheNextBackAsksAgain()
        {
            var r = new BackButtonRouter();
            r.Decide(BackScreenKind.Home, 0f);
            Assert.AreEqual(BackAction.HideQuitConfirm, r.Decide(BackScreenKind.Home, BackButtonRouter.QuitWindowSeconds + 1f));
            Assert.AreEqual(BackAction.ShowQuitConfirm, r.Decide(BackScreenKind.Home, 20f));
        }

        [Test]
        public void TheYesButtonQuits_AndTheNoButtonDismisses()
        {
            var r = new BackButtonRouter();
            r.Decide(BackScreenKind.Home, 0f);
            Assert.AreEqual(BackAction.QuitNow, r.YesPressed());
            Assert.IsFalse(r.QuitConfirmShowing);
            r.Decide(BackScreenKind.Home, 5f);
            Assert.AreEqual(BackAction.HideQuitConfirm, r.NoPressed());
            Assert.IsFalse(r.QuitConfirmShowing);
        }

        [Test]
        public void LeafAndPopup_CloseTheirOwnScreen_NeverTheConfirm()
        {
            var r = new BackButtonRouter();
            Assert.AreEqual(BackAction.CloseTopmost, r.Decide(BackScreenKind.Leaf, 0f));
            Assert.AreEqual(BackAction.CloseTopmost, r.Decide(BackScreenKind.Popup, 0.1f));
            Assert.IsFalse(r.QuitConfirmShowing);
        }

        [Test]
        public void OpeningALeafWhileTheConfirmIsUp_DismissesTheConfirmFirst()
        {
            var r = new BackButtonRouter();
            r.Decide(BackScreenKind.Home, 0f);
            Assert.AreEqual(BackAction.HideQuitConfirm, r.Decide(BackScreenKind.Leaf, 1f));
            Assert.AreEqual(BackAction.CloseTopmost, r.Decide(BackScreenKind.Leaf, 1.1f));
        }

        [Test]
        public void Battle_IsLeftToTheBattlesOwnLeaveConfirm()
        {
            var r = new BackButtonRouter();
            Assert.AreEqual(BackAction.None, r.Decide(BackScreenKind.Battle, 0f), "GameBootstrap.HandleBackKey owns Leave battle and its forfeit rules");
        }

        [Test]
        public void Classify_PicksTheKindFromWhatIsOnScreen()
        {
            Assert.AreEqual(BackScreenKind.Battle, BackButtonRouter.Classify(true, "ShopCanvas", false, true));
            Assert.AreEqual(BackScreenKind.Startup, BackButtonRouter.Classify(false, "StartupSoftLandingCanvas", true, true));
            Assert.AreEqual(BackScreenKind.Home, BackButtonRouter.Classify(false, "EmpireCanvas", false, true), "the Empire is Home, even though it carries a Back control");
            Assert.AreEqual(BackScreenKind.Home, BackButtonRouter.Classify(false, null, false, false));
            Assert.AreEqual(BackScreenKind.Leaf, BackButtonRouter.Classify(false, "ShopCanvas", false, true));
            Assert.AreEqual(BackScreenKind.Popup, BackButtonRouter.Classify(false, "SettingsPopupCanvas", false, true));
            Assert.AreEqual(BackScreenKind.Home, BackButtonRouter.Classify(false, "SomeOverlayCanvas", false, false), "an overlay with no Back control does not capture the key");
        }

        [Test]
        public void ScreensThatReadEscapeThemselves_AreNeverActedOnTwice()
        {
            Assert.IsTrue(BackButtonRouter.SelfHandlesEscape("ChatSocialCanvas"), "ChatSocialPresenter.Update already reads Escape");
            Assert.IsFalse(BackButtonRouter.SelfHandlesEscape("ShopCanvas"));
            Assert.IsFalse(BackButtonRouter.SelfHandlesEscape(null));
        }

        [Test]
        public void APopupWithNoBackControl_SwallowsTheKey_ItNeverActsOnTheScreenUnderneathOrArmsTheQuitConfirm()
        {
            Assert.AreEqual(BackScreenKind.Popup, BackButtonRouter.Classify(false, "ShopCanvas", false, true, modalWithoutControl: true));
            Assert.AreEqual(BackScreenKind.Popup, BackButtonRouter.Classify(false, "EmpireCanvas", false, true, modalWithoutControl: true), "even over Home");
            var r = new BackButtonRouter();
            Assert.AreEqual(BackAction.CloseTopmost, r.Decide(BackScreenKind.Popup, 0f), "a no-op close: the driver finds no control to click");
            Assert.IsFalse(r.QuitConfirmShowing);
        }

        [Test]
        public void ACanvasWithNoControl_IsFlaggedAsAModalOnlyWhenItIsAPopup_AndAbovetheBackControl()
        {
            Canvas leaf = UISharedFoundation.CreateScreenCanvas("GuardLeafCanvas", new Vector2(1920f, 1080f)); leaf.sortingOrder = 31000;
            Canvas popup = UISharedFoundation.CreateScreenCanvas("GuardPopupCanvas", new Vector2(1920f, 1080f)); popup.sortingOrder = 31500;
            try
            {
                UiBackButton.Create(leaf.transform, () => { });
                BackButtonDriver.FindTopmostBackControl(out string name, out bool modal);
                Assert.IsTrue(modal, "a popup canvas with no control sits above the leaf's Back");
                Assert.AreEqual("GuardLeafCanvas", name);
                popup.sortingOrder = 30000;
                BackButtonDriver.FindTopmostBackControl(out _, out bool modalBelow);
                Assert.IsFalse(modalBelow, "below the Back control's canvas it is not a modal over it");
            }
            finally { Object.DestroyImmediate(leaf.gameObject); Object.DestroyImmediate(popup.gameObject); }
        }

        [Test]
        public void BackControlNames_IncludeTheSharedBackButton()
        {
            Assert.IsTrue(BackButtonRouter.IsBackButtonName(UiBackButton.DefaultName));
            Assert.IsTrue(BackButtonRouter.IsBackButtonName("Btn_Close"));
            Assert.IsFalse(BackButtonRouter.IsBackButtonName("Btn_Play"));
            Assert.IsFalse(BackButtonRouter.IsBackButtonName(null));
        }

        [Test]
        public void TheSignature_ChangesWhenACanvasOpensOrCloses_ButNotWhenNothingMoves()
        {
            int a = BackButtonRouter.Signature(new List<int> { 1, 2, 3 }, false);
            Assert.AreEqual(a, BackButtonRouter.Signature(new List<int> { 1, 2, 3 }, false));
            Assert.AreNotEqual(a, BackButtonRouter.Signature(new List<int> { 1, 2 }, false), "a canvas closed: someone handled the press");
            Assert.AreNotEqual(a, BackButtonRouter.Signature(new List<int> { 1, 2, 3, 4 }, false));
            Assert.AreNotEqual(a, BackButtonRouter.Signature(new List<int> { 1, 2, 3 }, true), "the battle appearing counts too");
        }

        [Test]
        public void TheSharedBackButton_IsFoundAsTheTopmostControl_AndItsClickRuns()
        {
            var host = new GameObject("BackRouterHost");
            try
            {
                Canvas low = UISharedFoundation.CreateScreenCanvas("LowLeafCanvas", new Vector2(1920f, 1080f)); low.sortingOrder = 31990;
                Canvas high = UISharedFoundation.CreateScreenCanvas("HighLeafCanvas", new Vector2(1920f, 1080f)); high.sortingOrder = 32000;
                int lowClicks = 0, highClicks = 0;
                UiBackButton.Create(low.transform, () => lowClicks++);
                UiBackButton.Create(high.transform, () => highClicks++);

                Button found = BackButtonDriver.FindTopmostBackControl(out string canvasName);

                Assert.IsNotNull(found);
                Assert.AreEqual("HighLeafCanvas", canvasName, "the highest sorting order wins");
                found.onClick.Invoke();
                Assert.AreEqual(1, highClicks); Assert.AreEqual(0, lowClicks);
                Object.DestroyImmediate(low.gameObject); Object.DestroyImmediate(high.gameObject);
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
