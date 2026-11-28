using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Pack Open runtime presentation: an opening phase (the pack/chest wobbles then bursts and
    /// fades), then a sequential card/item reveal ending in the final state. Skip and reduced motion
    /// jump straight to that final state. EditMode tests call <see cref="RevealNextForTests"/> (snap)
    /// and <see cref="EvaluateChest"/> (the pure opening timeline).
    /// Soft #3 (agent clarity): progress callbacks + tap-to-advance so multi-card packs are not a dead wait.
    /// </summary>
    public sealed class PackOpenRevealRunner : MonoBehaviour
    {
        public const float StaggerSeconds = 0.5f;      // R4-5: beat between cards
        public const float RevealDurationSeconds = 0.5f;      // R4-5: each card lands in 500 ms
        /// <summary>R4-5: the HIGH PULL banner fades in over 350 ms and holds 900 ms before the next card starts.</summary>
        public const float BannerFadeSeconds = 0.35f, BannerHoldSeconds = 0.9f;
        public const float FirstTilePunchSeconds = 0.18f;
        /// <summary>Presentation timing only (no economy meaning): the pack/chest wobble + burst.</summary>
        public const float ChestOpenSeconds = 0.9f;      // R4-5: chest opens in 900 ms
        /// <summary>Anticipation: the closed chest gathers itself (a small crouch) before it opens.</summary>
        public const float ChestAnticipationEnd = 0.25f;
        private const float ChestWobbleEnd = 0.6f;
        private const float AnticipationCrouchScale = 0.94f;
        /// <summary>Beat between the burst fading out and the first card landing, so the reveal reads
        /// as a consequence of the burst rather than overlapping it. Presentation timing only.</summary>
        public const float RevealSettleSeconds = 0.12f;

        /// <summary>The presentation beats, in order. Done covers idle, skipped, reduced-motion and finished.</summary>
        public enum PresentationPhase { Anticipation, Opening, Burst, Settle, Reveal, Done }

        public enum PremiumRevealEnding { Standard, SixStar, SevenStar }

        /// <summary>WH-227: premium reveal timing/ending is pure data so the runtime and the
        /// capture harness use the same 6-star/7-star distinction. Reduced Motion consumes the
        /// same profile but skips directly to its static ending.</summary>
        public static float RevealDurationForRarity(int rarity, bool reducedMotion) =>
            reducedMotion ? 0f : rarity >= 7 ? 3.0f : rarity == 6 ? 2.0f : ChestOpenSeconds;

        public static PremiumRevealEnding EndingForRarity(int rarity) =>
            rarity >= 7 ? PremiumRevealEnding.SevenStar : rarity == 6 ? PremiumRevealEnding.SixStar : PremiumRevealEnding.Standard;

        public static float FlipAtForRarity(int rarity) => rarity >= 7 ? 2.2f : rarity == 6 ? 1.2f : 0.6f;

        /// <summary>Pure phase for a chest-timeline time (Settle/Reveal/Done follow the timeline).</summary>
        public static PresentationPhase PhaseAt(float seconds)
        {
            if (seconds < ChestAnticipationEnd) return PresentationPhase.Anticipation;
            if (seconds < ChestWobbleEnd) return PresentationPhase.Opening;
            return seconds < ChestOpenSeconds ? PresentationPhase.Burst : PresentationPhase.Settle;
        }

        /// <summary>The packaged chest frames (UI/PackOpen/*): closed -> opening -> burst, plus the
        /// static reduced-motion marker. Any may be null; a missing frame simply keeps the last one.</summary>
        public struct ChestSprites
        {
            public Sprite Closed;
            public Sprite Opening;
            public Sprite Burst;
            public Sprite Static;
        }

        public enum ChestFrame { Closed, Opening, Burst }

        /// <summary>Pure frame selection for the opening timeline: brief closed hold, wobble on the
        /// opening frame, then the burst frame while it scales up and fades.</summary>
        public static ChestFrame ChestFrameAt(float seconds)
        {
            if (seconds < ChestAnticipationEnd) return ChestFrame.Closed;
            return seconds < ChestWobbleEnd ? ChestFrame.Opening : ChestFrame.Burst;
        }

        public struct RevealTile
        {
            public CanvasGroup Group;
            public RectTransform Rect;
        }

        private RevealTile[] _tiles;
        private int _revealedCount;
        private Coroutine _routine;
        private Action _onAllRevealed;
        private Action<int, int> _onRevealProgress;
        private bool _skipWaitRequested;
        private bool _skipAnimationRequested;
        private bool _completed;
        private bool _openingPhase;
        private float _openingElapsed;
        private int _revealRarity;
        private bool _premiumAudioPlayed;
        private bool _premiumFxStarted;
        private bool _premiumEndingFxStarted;
        private RectTransform _chestRect;
        private CanvasGroup _chestGroup;
        private Image _chestImage;
        private ChestSprites _chestSprites;
        private ChestFrame _chestFrame = ChestFrame.Closed;

        private PresentationPhase _phase = PresentationPhase.Done;
        public PresentationPhase CurrentPhaseForTests => _phase;
        public ChestFrame CurrentChestFrameForTests => _chestFrame;
        public Sprite CurrentChestSpriteForTests => _chestImage != null ? _chestImage.sprite : null;

        public int RevealedCountForTests => _revealedCount;
        public int TotalTilesForTests => _tiles?.Length ?? 0;
        public bool IsCompleteForTests => _completed;
        public bool IsOpeningForTests => _openingPhase;
        public bool ChestVisibleForTests => _chestGroup != null && _chestGroup.alpha > 0.001f;

        /// <summary>Pure chest/pack-opening timeline (deterministic, testable without Play Mode):
        /// a rotational wobble with a growing scale, then a burst - scale up and fade to nothing.</summary>
        public static void EvaluateChest(float seconds, out float scale, out float rotationZ, out float alpha)
        {
            float t = Mathf.Clamp(seconds, 0f, ChestOpenSeconds);
            if (t < ChestAnticipationEnd)
            {
                // Anticipation: still, crouching slightly (starts at rest, scale 1).
                float a = t / ChestAnticipationEnd;
                rotationZ = 0f;
                scale = Mathf.Lerp(1f, AnticipationCrouchScale, a);
                alpha = 1f;
                return;
            }

            if (t <= ChestWobbleEnd)
            {
                float p = (t - ChestAnticipationEnd) / (ChestWobbleEnd - ChestAnticipationEnd);
                rotationZ = Mathf.Sin(p * Mathf.PI * 6f) * 6f * p;
                scale = Mathf.Lerp(AnticipationCrouchScale, 1.12f, p);
                alpha = 1f;
                return;
            }

            float b = (t - ChestWobbleEnd) / (ChestOpenSeconds - ChestWobbleEnd);
            rotationZ = 0f;
            scale = Mathf.Lerp(1.12f, 1.5f, b);
            alpha = 1f - b;
        }

        public void Initialize(RevealTile[] tiles, Action onAllRevealed, Action<int, int> onRevealProgress = null,
            RectTransform chestRect = null, CanvasGroup chestGroup = null,
            Image chestImage = null, ChestSprites chestSprites = default, int revealRarity = 0)
        {
            _chestImage = chestImage;
            _chestSprites = chestSprites;
            _revealRarity = revealRarity;
            _premiumAudioPlayed = false;
            _premiumFxStarted = false;
            _premiumEndingFxStarted = false;
            _openingElapsed = 0f;
            _chestFrame = ChestFrame.Closed;
            _tiles = tiles ?? Array.Empty<RevealTile>();
            _onAllRevealed = onAllRevealed;
            _onRevealProgress = onRevealProgress;
            _chestRect = chestRect;
            _chestGroup = chestGroup;
            _completed = false;
            _openingPhase = false;
            _phase = PresentationPhase.Done;
            _skipWaitRequested = false;
            _skipAnimationRequested = false;

            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            // Reduced motion: the final reveal state immediately - no chest, no stagger, no coroutine.
            if (MotionPolicy.ReduceMotion)
            {
                if (_revealRarity >= 6) AudioService.PlayReveal(_revealRarity);
                Skip();
                // Static marker: the packaged reduced-motion frame settles behind the revealed cards
                // (one immediate state, no travel/flash/delay). Non-raycast decoration.
                if (this != null && _chestImage != null && _chestSprites.Static != null)
                {
                    _chestImage.sprite = _chestSprites.Static;
                    SetChest(1f, 1f, 0f);
                }

                return;
            }

            bool playOpening = Application.isPlaying && _chestRect != null && _chestGroup != null && _tiles.Length > 0;
            if (playOpening)
            {
                _revealedCount = 0;
                for (int i = 0; i < _tiles.Length; i++) SetTileSnap(i, false);
                ApplyChestFrame(ChestFrame.Closed);
                SetChest(1f, 1f, 0f);
                _openingPhase = true;
                _phase = PresentationPhase.Anticipation;
                NotifyProgress();
                _routine = StartCoroutine(OpeningThenReveal());
                return;
            }

            HideChest();
            _revealedCount = _tiles.Length > 0 ? 1 : 0;
            for (int i = 0; i < _tiles.Length; i++)
                SetTileSnap(i, i < _revealedCount);

            NotifyProgress();

            if (_revealedCount >= _tiles.Length)
            {
                if (Application.isPlaying && _tiles.Length == 1)
                    _routine = StartCoroutine(FirstTilePunchThenComplete());
                else
                    Complete();
                return;
            }

            if (Application.isPlaying)
                _routine = StartCoroutine(PunchThenReveal());
        }

        /// <summary>Play Mode: skip current stagger wait / finish the in-flight flip so multi-packs are not a dead wait.</summary>
        public void RequestRevealNext()
        {
            if (this == null || _tiles == null || _revealedCount >= _tiles.Length) return;
            if (_openingPhase)
            {
                if (_openingElapsed >= 0.5f) Skip();
                return;
            }
            _skipWaitRequested = true;
            _skipAnimationRequested = true;
        }

        /// <summary>Skip: end the opening and every remaining reveal now and land on the final state
        /// (all cards visible, completion raised exactly once). Also the reduced-motion path.</summary>
        public void Skip()
        {
            // 'this == null' is Unity's destroyed-object check: OnDestroy is not delivered for edit-mode
            // DestroyImmediate, so a late Skip must not run into a torn-down overlay.
            if (this == null || _tiles == null) return;
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            _openingPhase = false;
            _phase = PresentationPhase.Done;
            HideChest();
            for (int i = 0; i < _tiles.Length; i++) SetTileSnap(i, true);
            _revealedCount = _tiles.Length;
            NotifyProgress();
            Complete();
        }

        public bool RevealNextForTests()
        {
            if (this == null || _tiles == null || _revealedCount >= _tiles.Length)
                return false;

            _revealedCount++;
            SetTileSnap(_revealedCount - 1, true);
            NotifyProgress();

            if (_revealedCount >= _tiles.Length)
                Complete();

            return true;
        }

        public int CountVisibleTilesForTests(float alphaThreshold = 0.5f)
        {
            if (_tiles == null) return 0;

            int count = 0;
            foreach (RevealTile tile in _tiles)
            {
                if (tile.Group != null && tile.Group.alpha >= alphaThreshold)
                    count++;
            }

            return count;
        }

        private void OnDestroy()
        {
            // Safe teardown: nothing may fire into a destroyed overlay.
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            _onAllRevealed = null;
            _onRevealProgress = null;
            _tiles = null;
            _chestRect = null;
            _chestGroup = null;
            _chestImage = null;
        }

        private void Complete()
        {
            if (this == null || _completed) return;
            _completed = true;
            _onAllRevealed?.Invoke();
        }

        private void NotifyProgress()
        {
            _onRevealProgress?.Invoke(_revealedCount, _tiles?.Length ?? 0);
        }

        private void SetChest(float scale, float alpha, float rotationZ)
        {
            if (_chestRect == null || _chestGroup == null) return;
            _chestRect.localScale = new Vector3(scale, scale, 1f);
            _chestRect.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
            _chestGroup.alpha = alpha;
            _chestGroup.interactable = false;
            _chestGroup.blocksRaycasts = false;
        }

        private void ApplyChestFrame(ChestFrame frame)
        {
            _chestFrame = frame;
            if (_chestImage == null) return;
            Sprite sprite = frame == ChestFrame.Closed ? _chestSprites.Closed
                : frame == ChestFrame.Opening ? _chestSprites.Opening
                : _chestSprites.Burst;
            if (sprite != null) _chestImage.sprite = sprite;
        }

        private void HideChest()
        {
            SetChest(1f, 0f, 0f);
        }

        private IEnumerator OpeningThenReveal()
        {
            AudioService.PlayUi("Packs4_ChestOpen");      // CR-321
            float elapsed = 0f;
            float duration = RevealDurationForRarity(_revealRarity, false);
            float flipAt = FlipAtForRarity(_revealRarity);
            bool premium = _revealRarity == 6 || _revealRarity >= 7;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _openingElapsed = elapsed;
                float scale, rot, alpha;
                if (!premium)
                {
                    EvaluateChest(elapsed, out scale, out rot, out alpha);
                    ApplyChestFrame(ChestFrameAt(elapsed));
                    _phase = PhaseAt(elapsed);
                }
                else
                {
                    float p = Mathf.Clamp01(elapsed / duration);
                    float glow = _revealRarity >= 7 ? Mathf.Clamp01((elapsed - 0.35f) / 1.65f) : Mathf.Clamp01(elapsed / 1.2f);
                    float pulse = 1f + Mathf.Sin(p * Mathf.PI) * (_revealRarity >= 7 ? 0.08f : 0.04f);
                    scale = pulse;
                    rot = _revealRarity >= 7 ? Mathf.Sin(elapsed * 2.5f) * 1.5f : Mathf.Sin(elapsed * 4f) * 2f;
                    alpha = 1f;
                    if (_chestImage != null) _chestImage.color = _revealRarity >= 7
                        ? Color.Lerp(new Color(0.45f, 0.55f, 0.72f), Color.white, glow)
                        : Color.Lerp(new Color(0.72f, 0.48f, 0.18f), new Color(1f, 0.92f, 0.62f), glow);
                    ApplyChestFrame(elapsed < flipAt ? ChestFrame.Closed : ChestFrame.Burst);
                    _phase = elapsed < flipAt ? PresentationPhase.Opening : PresentationPhase.Burst;
                    if (!_premiumFxStarted)
                    {
                        _premiumFxStarted = true;
                        if (_revealRarity >= 7)
                        {
                            // Existing RewardFx shaft sheets form the ray fan behind the back.
                            RewardFxPlayer.Play(transform, new Vector2(960f, 540f), new[]
                            {
                                new RewardFxLayer(RewardFxPlan.ShaftGold, new Vector2(110f, 360f), new Vector2(-120f, -40f), 0f),
                                new RewardFxLayer(RewardFxPlan.ShaftGold, new Vector2(110f, 360f), new Vector2(0f, -70f), 0.12f),
                                new RewardFxLayer(RewardFxPlan.ShaftGold, new Vector2(110f, 360f), new Vector2(120f, -40f), 0.24f),
                            });
                        }
                    }
                    if (_revealRarity == 6 && elapsed >= 0.9f && !_premiumEndingFxStarted)
                    {
                        _premiumEndingFxStarted = true;
                        // One diagonal sweep from the existing gold ring sheet; static under
                        // Reduced Motion because this branch never runs there.
                        RewardFxPlayer.Play(transform, new Vector2(960f, 540f), new[]
                        {
                            new RewardFxLayer(RewardFxPlan.RingGold, new Vector2(420f, 120f), new Vector2(-150f, -80f), 0f),
                        });
                    }
                    if (_revealRarity >= 7 && elapsed >= flipAt && !_premiumEndingFxStarted)
                    {
                        _premiumEndingFxStarted = true;
                        var glints = new RewardFxLayer[12];
                        for (int i = 0; i < glints.Length; i++)
                            glints[i] = new RewardFxLayer(RewardFxPlan.BurstGem, new Vector2(54f, 54f), new Vector2((i % 6 - 2.5f) * 54f, -100f + (i / 6) * 70f), i * 0.035f);
                        RewardFxPlayer.Play(transform, new Vector2(960f, 540f), glints);
                    }
                }
                SetChest(scale, alpha, rot);
                yield return null;
            }

            if (premium && !_premiumAudioPlayed)
            {
                AudioService.PlayReveal(_revealRarity);
                _premiumAudioPlayed = true;
            }

            HideChest();
            _phase = PresentationPhase.Settle;
            float settled = 0f;
            while (settled < RevealSettleSeconds)
            {
                settled += Time.deltaTime;
                yield return null;
            }

            _openingPhase = false;
            _phase = PresentationPhase.Reveal;
            _revealedCount = 1;
            SetTileSnap(0, true);
            NotifyProgress();
            yield return PunchTile(0);

            if (_revealedCount < _tiles.Length)
            {
                float held = 0f;      // R4-5: banner fade + hold before the second card
                _skipWaitRequested = false;
                while (held < BannerFadeSeconds + BannerHoldSeconds && !_skipWaitRequested) { held += Time.deltaTime; yield return null; }
                yield return RevealRoutine();
            }
            else
            {
                _phase = PresentationPhase.Done;
                Complete();
                _routine = null;
            }
        }

        private IEnumerator FirstTilePunchThenComplete()
        {
            yield return PunchTile(0);
            Complete();
            _routine = null;
        }

        private IEnumerator PunchThenReveal()
        {
            yield return PunchTile(0);
            yield return RevealRoutine();
        }

        private IEnumerator RevealRoutine()
        {
            while (_revealedCount < _tiles.Length)
            {
                float waited = 0f;
                _skipWaitRequested = false;
                while (waited < StaggerSeconds && !_skipWaitRequested)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }

                _skipWaitRequested = false;
                int index = _revealedCount;
                _revealedCount++;
                NotifyProgress();
                yield return AnimateTileIn(index);
            }

            _phase = PresentationPhase.Done;
            Complete();
            _routine = null;
        }

        private IEnumerator AnimateTileIn(int index)
        {
            RevealTile tile = _tiles[index];
            if (tile.Group == null || tile.Rect == null)
            {
                SetTileSnap(index, true);
                yield break;
            }

            _skipAnimationRequested = false;
            float elapsed = 0f;
            while (elapsed < RevealDurationSeconds && !_skipAnimationRequested)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / RevealDurationSeconds);
                float eased = 1f - (1f - t) * (1f - t);
                SetTileAnimated(tile, eased);
                yield return null;
            }

            SetTileSnap(index, true);
            _skipAnimationRequested = false;
        }

        private IEnumerator PunchTile(int index)
        {
            if (_tiles == null || index < 0 || index >= _tiles.Length) yield break;
            RevealTile tile = _tiles[index];
            if (tile.Rect == null) yield break;

            float elapsed = 0f;
            while (elapsed < FirstTilePunchSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / FirstTilePunchSeconds);
                // Up then settle — alpha untouched so EditMode visibility contract stays stable.
                float scale = t < 0.5f
                    ? Mathf.Lerp(1f, 1.08f, t * 2f)
                    : Mathf.Lerp(1.08f, 1f, (t - 0.5f) * 2f);
                tile.Rect.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }

            tile.Rect.localScale = Vector3.one;
        }

        private static void SetTileAnimated(RevealTile tile, float eased)
        {
            tile.Group.alpha = eased;
            tile.Group.interactable = eased > 0.5f;
            tile.Group.blocksRaycasts = eased > 0.5f;
            float scaleX = Mathf.Lerp(0.06f, 1f, eased);
            float scaleY = Mathf.Lerp(0.9f, 1f, eased);
            tile.Rect.localScale = new Vector3(scaleX, scaleY, 1f);
        }

        private void SetTileSnap(int index, bool visible)
        {
            if (_tiles == null || index < 0 || index >= _tiles.Length) return;

            RevealTile tile = _tiles[index];
            if (tile.Group == null || tile.Rect == null) return;

            if (visible)
            {
                tile.Group.alpha = 1f;
                tile.Group.interactable = true;
                tile.Group.blocksRaycasts = true;
                tile.Rect.localScale = Vector3.one;
            }
            else
            {
                tile.Group.alpha = 0f;
                tile.Group.interactable = false;
                tile.Group.blocksRaycasts = false;
                tile.Rect.localScale = new Vector3(0.06f, 0.9f, 1f);
            }
        }
    }
}
