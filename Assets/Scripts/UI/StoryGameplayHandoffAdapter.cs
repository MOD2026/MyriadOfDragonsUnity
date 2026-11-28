using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// AE-owned bridge for the Story seat's completion callback. It accepts one story completion
    /// or Skip signal, then delegates to the existing tutorial entry contract. It owns no Story,
    /// Battle, Save, reward, or navigation state and deliberately does not subscribe to anything.
    /// </summary>
    public sealed class StoryGameplayHandoffAdapter : MonoBehaviour
    {
        private Action _onEnterCampaignStage1_1;
        private Action<bool> _launchOverrideForTests;
        private PresentationTransitionRunner _handoffTransition;
        private bool _completionAccepted;
        private bool _gameplayLaunched;
        private bool _handoffInProgress;
        private bool _tornDown;
        private CanvasGroup _inputSurface;

        /// <summary>Single consumer seam for Story completion. It never performs navigation.</summary>
        public event Action StoryCompleted;

        public bool CompletionAcceptedForTests => _completionAccepted;
        public bool GameplayLaunchedForTests => _gameplayLaunched;
        public bool HandoffInProgressForTests => _handoffInProgress;
        public bool TornDownForTests => _tornDown;

        /// <summary>Resolves the existing gameplay entry flag. A true result deliberately means
        /// "use GameBootstrap's canonical Chapter 1 VideoPlayer and logo end-card path"; this
        /// adapter never selects a second asset or creates a parallel cinematic.</summary>
        public static bool ShouldRequestCanonicalOpeningCinematic(bool isPlaying)
        {
            return MotionPolicy.ShouldPlayDecorativeMotion(isPlaying);
        }

        /// <summary>MS calls this once when the existing Story presenter completes. MS-CC11-004:
        /// <paramref name="onEnterCampaignStage1_1"/> is the real, existing Campaign Stage 1-1
        /// entry (the caller's own OpenStoryCampaign-equivalent) - this adapter never opens
        /// Campaign or launches Battle itself, it only ever forwards to whatever entry the caller
        /// supplies here, exactly once. A null value here is a caller configuration error, not a
        /// silent fallback to GameBootstrap's offline scripted tutorial battle - see LaunchGameplay.</summary>
        public void Initialize(Action onEnterCampaignStage1_1 = null)
        {
            // Reinitialization replaces the Story run; never resurrect its outgoing surface or
            // raycast blocker while the next run is being prepared.
            if (_handoffTransition != null) _handoffTransition.CancelAndHide();
            _onEnterCampaignStage1_1 = onEnterCampaignStage1_1;
            _handoffTransition = null;
            _launchOverrideForTests = null;
            _completionAccepted = false;
            _gameplayLaunched = false;
            _tornDown = false;
            _inputSurface = null;
        }

        /// <summary>Test seam for asserting the real reduced-motion choice without constructing a
        /// second gameplay entry path.</summary>
        public void InitializeForTests(Action<bool> launchGameplay)
        {
            Initialize();
            _launchOverrideForTests = launchGameplay;
        }

        /// <summary>Test seam for the same transition-owned completion ordering used at runtime.
        /// The transition remains caller-owned and is never replaced with a second overlay.</summary>
        public void InitializeForTests(Action<bool> launchGameplay, PresentationTransitionRunner transition)
        {
            InitializeForTests(launchGameplay);
            _handoffTransition = transition;
        }

        /// <summary>Initializes a Story surface with the optional existing transition runner.
        /// MS can pass its already-built Story transition without changing the Story presenter.
        /// </summary>
        public void Initialize(PresentationTransitionRunner transition, Action onEnterCampaignStage1_1 = null)
        {
            Initialize(onEnterCampaignStage1_1);
            _handoffTransition = transition;
            _inputSurface = transition != null ? transition.GetComponent<CanvasGroup>() : null;
        }

        /// <summary>Optional explicit Story input surface for callers that own the CanvasGroup.</summary>
        public void Initialize(CanvasGroup inputSurface, Action onEnterStory = null)
        {
            Initialize(onEnterStory);
            _inputSurface = inputSurface;
        }

        /// <summary>Accepts the real Story completion signal. Repeated callbacks are ignored.</summary>
        public void AcceptStoryCompletion()
        {
            if (_tornDown || _completionAccepted || _gameplayLaunched) return;
            _completionAccepted = true;
            _handoffInProgress = _handoffTransition != null;
            if (_handoffTransition != null)
            {
                _handoffTransition.AnimateOutAndComplete(() =>
                {
                    // AnimateOut keeps the outgoing surface modal until completion; release it
                    // before gameplay takes ownership so the old Story canvas cannot block input.
                    _handoffTransition.CancelAndHide();
                    ReleaseInputSurface();
                    LaunchGameplay();
                    NotifyStoryCompleted();
                });
            }
            else
            {
                ReleaseInputSurface();
                LaunchGameplay();
                NotifyStoryCompleted();
            }
        }

        /// <summary>MS may route the Story Skip control here; Skip uses the same gameplay handoff
        /// as natural completion and never launches a second path.</summary>
        public void Skip()
        {
            AcceptStoryCompletion();
        }

        /// <summary>Reduced Motion uses the same completion gate without a second route.</summary>
        public void CompleteForReducedMotion() => AcceptStoryCompletion();

        /// <summary>Missing video falls back through the same completion gate.</summary>
        public void CompleteForMissingVideo() => AcceptStoryCompletion();

        /// <summary>Clears the pending signal for a replay before gameplay has launched. Once the
        /// handoff has launched, replay is rejected so a stale Story callback cannot start a
        /// duplicate tutorial battle.</summary>
        public bool PrepareReplay()
        {
            if (_tornDown || _gameplayLaunched) return false;
            _completionAccepted = false;
            return true;
        }

        /// <summary>Stops accepting late Story signals. Re-initialize this component for a new
        /// Story run; teardown never attempts to cancel or mutate the already-launched gameplay.
        /// </summary>
        public void Teardown()
        {
            _tornDown = true;
            if (_handoffTransition != null) _handoffTransition.CancelAndHide();
            ReleaseInputSurface();
            _completionAccepted = false;
            _gameplayLaunched = false;
            _handoffInProgress = false;
            _onEnterCampaignStage1_1 = null;
            _launchOverrideForTests = null;
            _handoffTransition = null;
            _inputSurface = null;
        }

        private void NotifyStoryCompleted()
        {
            if (_tornDown) return;
            ReleaseInputSurface();
            StoryCompleted?.Invoke();
        }

        private void ReleaseInputSurface()
        {
            if (_inputSurface == null) return;
            _inputSurface.interactable = false;
            _inputSurface.blocksRaycasts = false;
        }

        /// <summary>MS-CC11-004: forwards to the real Campaign Stage 1-1 entry the caller supplied
        /// at Initialize - never to GameBootstrap.StartApprovedTutorialBattle (the offline scripted
        /// tutorial battle). Because that method is no longer called from here, and this is - per
        /// this class's own header comment - the ONLY production caller of it that ever ran with
        /// showOpeningCinematic:true, GameBootstrap's Gameplay Opening/Optional Bridge cinematics
        /// (BeginOpeningCinematic) have no remaining trigger left in this handoff and cannot replay
        /// after Story has already presented the equivalent beats.</summary>
        private void LaunchGameplay()
        {
            // Keep this handoff aligned with every other presentation runner: EditMode and
            // Reduced Motion both enter the already-built gameplay state immediately, while normal
            // Play Mode may request the existing opening cinematic. Retained only for the test
            // override below (which still asserts this real, existing choice) and for any future
            // caller that legitimately needs it - the production Campaign entry path does not.
            bool showOpeningCinematic = ShouldRequestCanonicalOpeningCinematic(Application.isPlaying);
            if (_launchOverrideForTests != null)
            {
                _gameplayLaunched = true;
                _handoffInProgress = false;
                _launchOverrideForTests(showOpeningCinematic);
                return;
            }

            if (_onEnterCampaignStage1_1 == null)
            {
                Debug.LogWarning("StoryGameplayHandoffAdapter received completion without a Campaign Stage 1-1 entry.");
                _completionAccepted = false;
                return;
            }

            _gameplayLaunched = true;
            _handoffInProgress = false;
            _onEnterCampaignStage1_1();
        }

        private void OnDestroy()
        {
            Teardown();
        }
    }
}
