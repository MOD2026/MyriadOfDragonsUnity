using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Battle Pass dual-track shell (V1 art). Claims and premium unlock refuse while
    /// <see cref="BattlePassOpenValues"/> reward numbers stay OPEN.
    /// </summary>
    public partial class BattlePassPresenter : MonoBehaviour
    {
        public const string CanvasName = "BattlePassCanvas";

        private GameObject _canvasObj;
        private Action _onBackToHome;
        private RetentionTelemetryOutbox _telemetryOutbox;
        private Text _statusText;
        private Text _xpValuesText;

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public RetentionTelemetryOutbox TelemetryOutboxForTests => _telemetryOutbox;

        public void Initialize(Action onBackToHome, RetentionTelemetryOutbox telemetryOutbox = null)
        {
            _onBackToHome = onBackToHome;
            BattlePassSeason.EnsureCurrent(SaveSystem.CurrentProfile ?? SaveManager.SaveData);      // CR-573: a new 28-day season opens with zero XP and no claimed tiers
            _telemetryOutbox = telemetryOutbox ?? new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create());
            BuildUI();
            RefreshBound();
        }

        public BattlePassClaimResult ClaimTierForTests(int tierIndex, bool premiumTrack) => AttemptClaim(tierIndex, premiumTrack);

        /// <summary>Real retention-telemetry trigger point (register: "Retention telemetry
        /// architecture - LOCKED" / dispatch "wire the actual emit calls into real gameplay call
        /// sites") - the single real claim path both the production tier-well button and the
        /// EditMode test entry go through.</summary>
        private BattlePassClaimResult AttemptClaim(int tierIndex, bool premiumTrack)
        {
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            BattlePassClaimResult result = BattlePassOpenValues.TryClaimTier(profile, tierIndex, premiumTrack);
            if (result.Status == BattlePassClaimStatus.Applied)
            {
                SaveSystem.Save(profile);
                // Rebuild both tracks from the persisted profile so claimed/next tier cells
                // change immediately in the review build instead of waiting for a reopen.
                BuildUI();
                RefreshBound();
            }
            SetStatus(result.Message);

            if (_telemetryOutbox != null && result.Status == BattlePassClaimStatus.Applied)
            {
                string playerId = RetentionTelemetryPlayerId.CurrentOrEmpty();
                _telemetryOutbox.Enqueue(RetentionTelemetryEvents.ModeRewardClaimed(
                    playerId, "battle_pass", $"tier_{tierIndex}_{(premiumTrack ? "premium" : "free")}", "claimed"));
                _ = _telemetryOutbox.FlushAsync(System.Threading.CancellationToken.None);
            }
            return result;
        }

        public BattlePassClaimResult UnlockPremiumForTests()
        {
            BattlePassClaimResult result = BattlePassOpenValues.TryUnlockPremium();
            SetStatus(result.Message);
            return result;
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            CinzelScreenSkin.Attach(_canvasObj); // MS-24: Cinzel face, 22 px floor
            canvas.sortingOrder = 12;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            Image bgImg = bg.GetComponent<Image>();
            bgImg.raycastTarget = false;
            // MS-25: the dual-track comp bakes sample state ("[N]", "[runtime]", a title, an XP line); covering it with plates missed whenever the art moved.
            // The screen is now drawn clean on the approved dark stone tile, with every slot filled from the real tier tables.
            bgImg.color = new Color(0.08f, 0.09f, 0.11f);

            // ONE implementation: the BattlePass3DV1 kit (BattlePassPresenter.Kit3D.cs). The base 2D layout and the earlier PassKit layout are gone, so no second track table, Back or title can sit under it.
            if (Kit3DReady) BuildKit3D(bgImg);
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddGlowToButtons(_canvasObj.transform, "Btn_ClaimNext");
            UiMotionKit.AddPopIn(_canvasObj);
            // The full-page background must absorb taps; otherwise they fall through to Home.
            bgImg.raycastTarget = true;
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, true); GuildKit.MoveDemoTagTopRight(_canvasObj.transform); // top-right margin above the safe area: clear of the title and the season plaque
#endif
        }

        private static float SeasonXpFraction()
        {
            PlayerProfile profile = SaveSystem.CurrentProfile ?? SaveManager.SaveData;
            int xp = profile?.passSeasonXp ?? 0;
            if (BattlePassOpenValues.SeasonXpPerTier is int perTier && perTier > 0)
                return xp >= perTier * BattlePassOpenValues.ShellTierWellCount ? 1f : Mathf.Clamp01((xp % perTier) / (float)perTier);      // CR-573: the bar fills within the current tier
            return 0f;
        }

        private void RefreshBound()
        {
            if (_xpValuesText != null)
                _xpValuesText.text = MetagameShellProfileBinding.PassTierProgressLine();
            ApplyKit3DXpFill();
        }

        /// <summary>The status line: real builds keep the fail-closed copy; the DEMO variant shows no "not live yet" line (D7).</summary>
        private static string PlayerStatusLine()
        {
#if MOD_DEMO_DATA
            return string.Empty;
#else
            return BattlePassOpenValues.PlayerStatus;
#endif
        }

        /// <summary>Pushes a claim result message into the StatusLine. Maps the OpenValues
        /// diagnostic to its short player-facing form: BattlePassClaimResult.Message carries the
        /// full ~350-char StatusNote when values aren't locked, which overflows this band. Every
        /// other status message is already short and passes through unchanged.</summary>
        private void SetStatus(string message)
        {
            if (_statusText == null) return;
            _statusText.text = message == BattlePassOpenValues.StatusNote
                ? PlayerStatusLine()
                : (message ?? string.Empty);
        }

        public void TeardownUI()
        {
            if (_canvasObj == null) return;
            // Deferred Destroy in Play Mode: hide first so the outgoing canvas (and its raycasts) is never
            // live beside its replacement.
            if (Application.isPlaying)
            {
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
