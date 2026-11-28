using System.Collections;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>Presentation pass: a screen being faded in is not an input owner until it is fully in;
    /// Reduced Motion skips straight to the final owned state; an exit releases input at once.</summary>
    public class ScreenEntryInputGateTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private CanvasGroup NewGroup()
        {
            var go = new GameObject("Gate", typeof(CanvasGroup));
            _spawned.Add(go);
            return go.GetComponent<CanvasGroup>();
        }

        [Test]
        public void ReducedMotion_GoesStraightToTheFinalOwnedState_OnTheSameFrame()
        {
            CanvasGroup g = NewGroup();
            g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;

            IEnumerator e = ScreenTransitionPresentation.FadeInGated(g, ScreenTransitionPresentation.EntryFadeMs, reduceMotion: true);
            bool more = e.MoveNext();

            Assert.IsFalse(more, "No intermediate frame under Reduced Motion.");
            Assert.AreEqual(1f, g.alpha);
            Assert.IsTrue(g.blocksRaycasts);
            Assert.IsTrue(g.interactable);
        }

        [Test]
        public void NormalMotion_StartsAsANonOwner_UntilTheFadeFinishes()
        {
            CanvasGroup g = NewGroup();
            g.blocksRaycasts = true; g.interactable = true;

            IEnumerator e = ScreenTransitionPresentation.FadeInGated(g, ScreenTransitionPresentation.EntryFadeMs, reduceMotion: false);
            Assert.IsTrue(e.MoveNext(), "The fade is in progress.");

            Assert.IsFalse(g.blocksRaycasts, "A half-faded screen must not receive taps or let them fall through.");
            Assert.IsFalse(g.interactable);
        }

        [Test]
        public void ReleaseInput_DisablesTheOutgoingScreenImmediately()
        {
            CanvasGroup g = NewGroup();
            g.blocksRaycasts = true; g.interactable = true;
            ScreenTransitionPresentation.ReleaseInput(g);
            Assert.IsFalse(g.blocksRaycasts);
            Assert.IsFalse(g.interactable);
        }

        [Test]
        public void NullGroup_IsHarmless()
        {
            Assert.IsFalse(ScreenTransitionPresentation.FadeInGated(null, 180, false).MoveNext());
            Assert.DoesNotThrow(() => ScreenTransitionPresentation.ReleaseInput(null));
        }

        [Test]
        public void Campaign_RootCarriesTheGate_AndEditModeStaysInteractive()
        {
            var host = new GameObject("CampaignGateHost");
            _spawned.Add(host);
            host.AddComponent<CampaignMapPresenter>().Initialize(onBackToHome: null, onLaunchBattle: null);

            CanvasGroup g = GameObject.Find("CampaignMapCanvas").GetComponent<CanvasGroup>();
            Assert.IsNotNull(g, "Campaign's root carries the entry gate.");
            // CR-375: Campaign's entry fade is alpha only (its transition driver starts the screen hidden and fades it in); input is never gated, so a node or Back tap works the moment it is visible.
            Assert.IsTrue(g.blocksRaycasts, "Campaign never gates raycasts during its entry fade.");
            Assert.IsTrue(g.interactable);
        }

        [Test]
        public void Empire_RootCarriesTheGate_AndEditModeStaysInteractive()
        {
            var host = new GameObject("EmpireGateHost");
            _spawned.Add(host);
            var empire = host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            CanvasGroup g = empire.CanvasObjectForTests.GetComponent<CanvasGroup>();
            Assert.IsNotNull(g);
            Assert.AreEqual(1f, g.alpha);
            Assert.IsTrue(g.blocksRaycasts);
        }
    }
}
