using System;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Permit Week-Key shell wired to <see cref="IPermitWeekKeyGateway"/> (server path).
    /// Does not touch <c>CollectionAscensionPermits</c> / local ManualTrustedWeekKey stopgap.
    /// </summary>
    public class PermitWeekKeyPresenter : MonoBehaviour
    {
        public const string CanvasName = "PermitWeekKeyCanvas";

        /// <summary>Default activity id used by CloudCode PermitWeekKey server tests.</summary>
        public const string DefaultActivityId = "ascensionPermit.weekly";

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private Text _detailsText;
        private Image _permitStateIcon;
        private IPermitWeekKeyGateway _gateway;
        private CancellationTokenSource _cts;
        private string _activityId = DefaultActivityId;
        private bool _busy;
        private Button _claimButton;

        // Bumped on every build/teardown. An async status/claim that was started for an earlier screen
        // must not write into (or release the busy flag of) a later one.
        private int _generation;

        public GameObject CanvasObjectForTests => _canvasObj;
        public bool ClaimInteractableForTests => _claimButton != null && _claimButton.interactable;
        public bool ClaimDimmedForTests => _claimButton != null && PresentationControlState.IsDimmed(_claimButton.gameObject);
        public bool BusyForTests => _busy;
        public bool HoldsScreenReferencesForTests =>
            _canvasObj != null || _claimButton != null || _statusText != null || _detailsText != null || _permitStateIcon != null;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public string ActivityIdForTests => _activityId;

        public void Initialize(Action onBack, IPermitWeekKeyGateway gateway = null, string activityId = null)
        {
            _onBack = onBack;
            _gateway = gateway ?? (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new MyriadOfDragons.Empire.DemoPermitWeekKeyGateway()
#if MOD_DEMO_DATA
                : new MyriadOfDragons.Empire.DemoPermitWeekKeyGateway()
#else
                : new UnityCloudCodePermitWeekKeyGateway()
#endif
            );
            _activityId = string.IsNullOrWhiteSpace(activityId) ? DefaultActivityId : activityId.Trim();
            BuildUI();
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj != null ? _canvasObj.transform : null, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource, 104f); // below the title (MS-25)
#endif
            ScreenInputGuard.Apply(_canvasObj);
        }

        public Task<PermitStatusResult> RefreshStatusForTests() => RefreshStatusAsync();

        public Task<PermitClaimResult> ClaimWeeklyForTests() => ClaimWeeklyAsync();

        private void BuildUI()
        {
            TeardownUI();
            _cts = new CancellationTokenSource();
            _busy = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            CinzelScreenSkin.Attach(_canvasObj); // MS-24: Cinzel face, 22 px floor
            canvas.sortingOrder = 13;

            Color shellFallback = new Color(0.08f, 0.10f, 0.12f, 1f);
            GameObject backing = new GameObject("BackgroundBacking", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(backing.GetComponent<RectTransform>());
            Image backingImg = backing.GetComponent<Image>();
            backingImg.color = new Color(shellFallback.r, shellFallback.g, shellFallback.b, 1f);
            backingImg.raycastTarget = false;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            PermitWeekKeyUiLibrary.ApplyFullscreenShell(bg.GetComponent<Image>(), shellFallback);
            RuntimeBackdropLibrary.TryInsertBehind(_canvasObj.transform, bg.transform, "PermitWeekKey", "PermitWeekKey");

            BuildHeader();
            BuildBody();
            _ = RefreshStatusAsync();
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("PermitWeekKeyHeader", typeof(RectTransform));
            topBar.transform.SetParent(_canvasObj.transform, false);
            SetNorm(topBar.GetComponent<RectTransform>(), 0f, 0.90f, 1f, 1f);

            UiBackButton.Create(topBar.transform, () =>
            {
                TeardownUI();
                _onBack?.Invoke();
            });

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", StringTable.T("permitweekkeypresenter.expedition_permit", "EXPEDITION PERMIT"),
                UITextRole.Display, TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.82f), true,
                new Vector2(720f, 48f));
            title.fontSize = 28;
            SetNorm(title.rectTransform, 0.22f, 0.15f, 0.78f, 0.9f);

            _statusText = UISharedFoundation.CreateText(topBar.transform, "StatusLine", "Ready.",
                UITextRole.Caption, TextAnchor.MiddleRight, new Color(0.85f, 0.75f, 0.5f), true,
                new Vector2(420f, 40f));
            SetNorm(_statusText.rectTransform, 0.72f, 0.1f, 0.98f, 0.9f);
        }

        private void BuildBody()
        {
            GameObject panel = new GameObject("PermitPanel", typeof(RectTransform));
            panel.transform.SetParent(_canvasObj.transform, false);
            SetNorm(panel.GetComponent<RectTransform>(), 0.12f, 0.18f, 0.88f, 0.86f);

            // The backend activityId is no longer surfaced to the player (board card
            // VS-UI-PERMIT-COPY-001). _activityId itself is unchanged and still drives every
            // gateway call; only its on-screen Text is gone.

            GameObject stateGo = new GameObject("PermitStateIcon", typeof(RectTransform), typeof(Image));
            stateGo.transform.SetParent(panel.transform, false);
            _permitStateIcon = stateGo.GetComponent<Image>();
            _permitStateIcon.sprite = PermitWeekKeyUiLibrary.LoadPermitState(PermitWeekKeyUiLibrary.PermitState.Unavailable);
            _permitStateIcon.preserveAspect = true;
            _permitStateIcon.raycastTarget = false;
            _permitStateIcon.color = Color.white;
            SetNorm(_permitStateIcon.rectTransform, 0.80f, 0.72f, 0.95f, 0.95f);

            // MS-25: the explanation sits in a framed panel, not floating over the door art.
            GameObject detailsPanel = new GameObject("DetailsPanel", typeof(RectTransform), typeof(Image));
            detailsPanel.transform.SetParent(panel.transform, false);
            SetNorm(detailsPanel.GetComponent<RectTransform>(), 0.04f, 0.29f, 0.96f, 0.83f);
            DeckShellKit.SkinPanel(detailsPanel.GetComponent<Image>(), "C_DescriptionPanel_FrameRing");

            _detailsText = UISharedFoundation.CreateText(panel.transform, "Details",
                ApprovedDetailsCopy,
                UITextRole.Body, TextAnchor.UpperLeft, new Color(0.9f, 0.88f, 0.75f), true, new Vector2(900f, 220f));
            SetNorm(_detailsText.rectTransform, 0.08f, 0.33f, 0.92f, 0.79f);

            CreateActionButton(panel.transform, "Btn_RefreshStatus", StringTable.T("permitweekkeypresenter.refresh_status", "REFRESH STATUS"), 0.05f, 0.06f, 0.48f, 0.24f,
                () => _ = RefreshStatusAsync());
            _claimButton = CreateActionButton(panel.transform, "Btn_ClaimWeekly", StringTable.T("permitweekkeypresenter.claim_weekly", "CLAIM WEEKLY"), 0.52f, 0.06f, 0.95f, 0.24f,
                () => _ = ClaimWeeklyAsync(), primary: true);
        }

        private Button CreateActionButton(Transform parent, string name, string label,
            float left, float bottom, float right, float top, UnityEngine.Events.UnityAction onClick,
            bool primary = false)
        {
            GameObject btn = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btn.transform.SetParent(parent, false);
            Image img = btn.GetComponent<Image>();
            if (primary) HomeV3UiLibrary.ApplyPrimaryActionButton(btn.GetComponent<Button>(), img);
            else HomeV3UiLibrary.ApplyNeutralActionButton(btn.GetComponent<Button>(), img, new Color(0.2f, 0.36f, 0.28f));
            btn.GetComponent<Button>().onClick.AddListener(onClick);
            SetNorm(btn.GetComponent<RectTransform>(), left, bottom, right, top);
            UISharedFoundation.CreateText(btn.transform, "Text", label, UITextRole.Body,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(280f, 40f));
            return btn.GetComponent<Button>();
        }

        /// <summary>Once this week's permit is claimed the CLAIM control has nothing left to do: gate and
        /// dim it (the label and status copy are unchanged). Any other state leaves it live.</summary>
        private void SetClaimedState(bool claimed) => PresentationControlState.Apply(_claimButton, !claimed);

        /// <summary>The approved player-facing description. Details always shows this; raw fields, ids and
        /// error codes are never printed to the player.</summary>
        public static string ApprovedDetailsCopy => StringTable.T("permitweekkeypresenter.used_once_per_week_to_evolve_or_fuse", "Used once per week to evolve or fuse cards, limiting throughput without purchase.");

        private async Task<PermitStatusResult> RefreshStatusAsync()
        {
            if (!BeginBusy(StringTable.T("permitweekkeypresenter.loading_permit_status", "Loading permit status…")))
                return new PermitStatusResult { errorCode = StringTable.T("permitweekkeypresenter.busy", "BUSY") };
            int generation = _generation;
            try
            {
                PermitStatusResult result = await _gateway.GetStatusAsync(_activityId, Token).ConfigureAwait(true);
                if (generation != _generation) return result; // the screen was rebuilt/closed meanwhile
                if (result == null)
                {
                    SetPermitStateIcon(PermitWeekKeyUiLibrary.PermitState.Unavailable);
                    SetStatus(StringTable.T("permitweekkeypresenter.status_error", "Status error."));
                    return new PermitStatusResult { errorCode = "NULL_RESPONSE" };
                }

                if (!string.IsNullOrEmpty(result.errorCode))
                {
                    SetPermitStateIcon(PermitWeekKeyUiLibrary.PermitState.Unavailable);
                    SetStatus(StringTable.T("permitweekkeypresenter.status_error", "Status error."));
                    SetDetails(ApprovedDetailsCopy);
                }
                else
                {
                    SetPermitStateIcon(result.claimedThisWeek
                        ? PermitWeekKeyUiLibrary.PermitState.Claimed
                        : PermitWeekKeyUiLibrary.PermitState.Available);
                    SetClaimedState(result.claimedThisWeek);
                    SetStatus(
                        $"Balance {result.balance}/{result.hoardCap} · week {result.currentWeekKey} · " +
                        (result.claimedThisWeek ? "claimed" : "unclaimed"));
                    SetDetails(ApprovedDetailsCopy);
                }

                return result;
            }
            catch (Exception ex)
            {
                if (generation == _generation) SetStatus(StringTable.T("permitweekkeypresenter.status_failed", "Status failed."));
                return new PermitStatusResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                if (generation == _generation) EndBusy();
            }
        }

        private async Task<PermitClaimResult> ClaimWeeklyAsync()
        {
            if (!BeginBusy(StringTable.T("permitweekkeypresenter.claiming_weekly_permit", "Claiming weekly permit…")))
                return new PermitClaimResult { errorCode = StringTable.T("permitweekkeypresenter.busy", "BUSY") };
            int generation = _generation;
            try
            {
                PermitClaimResult result = await _gateway.ClaimWeeklyAsync(_activityId, Token).ConfigureAwait(true);
                if (generation != _generation) return result; // the screen was rebuilt/closed meanwhile
                if (result == null)
                {
                    SetStatus(StringTable.T("permitweekkeypresenter.claim_failed", "Claim failed."));
                    return new PermitClaimResult { errorCode = "NULL_RESPONSE" };
                }

                if (!string.IsNullOrEmpty(result.errorCode) && !result.success)
                {
                    SetStatus(StringTable.T("permitweekkeypresenter.claim_error", "Claim error."));
                }
                else if (result.alreadyClaimed)
                {
                    SetPermitStateIcon(PermitWeekKeyUiLibrary.PermitState.Claimed);
                    SetClaimedState(true);
                    SetStatus($"Already claimed {result.weekKey}. Balance {result.balance}");
                }
                else if (result.success)
                {
                    // MS-52 (D94): the server claim is the source of truth; credit the local balance Evolution spends from it, once per server week key.
                    MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
                    if (MyriadOfDragons.Save.CollectionAscensionPermits.CreditFromServerClaim(profile, result.granted, result.weekKey) > 0)
                        MyriadOfDragons.Data.SaveManager.Save();
                    SetPermitStateIcon(PermitWeekKeyUiLibrary.PermitState.Claimed);
                    SetClaimedState(true);
                    SetStatus($"Granted {result.granted}. Balance {result.balance} ({result.weekKey})");
                }
                else
                {
                    SetStatus(StringTable.T("permitweekkeypresenter.claim_failed", "Claim failed."));
                }

                SetDetails(ApprovedDetailsCopy);
                return result;
            }
            catch (Exception ex)
            {
                if (generation == _generation) SetStatus(StringTable.T("permitweekkeypresenter.claim_failed", "Claim failed."));
                return new PermitClaimResult { errorCode = "CLIENT_EXCEPTION" };
            }
            finally
            {
                if (generation == _generation) EndBusy();
            }
        }

        private bool BeginBusy(string message)
        {
            if (_busy) return false;
            _busy = true;
            SetStatus(message);
            return true;
        }

        private void EndBusy() => _busy = false;

        private CancellationToken Token =>
            _cts != null ? _cts.Token : CancellationToken.None;

        private void SetPermitStateIcon(PermitWeekKeyUiLibrary.PermitState state)
        {
            if (_permitStateIcon == null) return;
            Sprite sprite = PermitWeekKeyUiLibrary.LoadPermitState(state);
            if (sprite != null) _permitStateIcon.sprite = sprite;
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
        }

        private void SetDetails(string message)
        {
            if (_detailsText != null)
                _detailsText.text = message ?? string.Empty;
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void TeardownUI()
        {
            _generation++;
            _claimButton = null;
            _statusText = null;
            _detailsText = null;
            _permitStateIcon = null;
            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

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
