using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-110: the pure timeline of the claim moment (2 s): the reward card rises 0-0.5 s, the RewardFx burst starts at 0.45 s, the wallet count-up runs 0.9-1.7 s, the overlay fades 1.7-2.0 s. Plain functions of time.</summary>
    public static class EmpireClaimTimeline
    {
        public const float Total = 2f, RiseEnd = 0.5f, BurstAt = 0.45f, CountStart = 0.9f, CountEnd = 1.7f, FadeStart = 1.7f, RisePx = 140f;

        public static float Rise(float t) { float u = Mathf.Clamp01(t / RiseEnd); return 1f - (1f - u) * (1f - u) * (1f - u); }           // ease-out cubic 0..1
        public static float CardOffsetY(float t) => (1f - Rise(t)) * -RisePx;                                                              // starts below, rises into place
        public static float CardAlpha(float t) => Mathf.Clamp01(t / 0.25f);
        public static float CountFraction(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CountStart) / (CountEnd - CountStart)));
        public static float OverlayAlpha(float t) => 1f - Mathf.Clamp01((t - FadeStart) / (Total - FadeStart));
        public static bool Done(float t) => t >= Total;

        /// <summary>The gold pill's displayed value while counting: from the wallet before the claim to the wallet after it.</summary>
        public static int GoldShown(int before, int granted, float t) => before + Mathf.RoundToInt(granted * CountFraction(t));
    }

    /// <summary>
    /// CR-110: the CLAIM MOMENT. When today's Daily Login reward is unclaimed AND claimable in this build, the claim is made and shown before the Empire becomes interactive: the reward card rises, a RewardFx burst plays,
    /// the gold counts up into the wallet pill (2 s, tap to skip). Reduced Motion: a static claimed card (no rise, no burst, no count; tap or 2 s to continue). In a real build the claim is gated off (release gate D3: no device-clock
    /// credit), so nothing is claimed and nothing is shown.
    /// </summary>
    public sealed class EmpireClaimMoment : MonoBehaviour
    {
        private EmpireHomeChrome _chrome;
        private RectTransform _card;
        private CanvasGroup _group, _cardGroup;
        private DailyLoginQuestClaimResult _result;
        private int _goldBefore;
        private float _t; private bool _done, _burstStarted;
        private System.Action _onDone;

        public static bool IsClaimable(PlayerProfile profile) =>
            DailyLoginQuestsOpenValues.LoginClaimAvailable && profile != null && !DailyLoginQuestsService.IsLoginClaimedToday(profile, MyriadOfDragons.Season.ServerClock.UtcNow);

        /// <summary>Makes the claim and starts the overlay under <paramref name="canvas"/>; false (and nothing shown) when there is nothing to claim or the claim was refused.</summary>
        public static bool TryStart(Transform canvas, Font font, EmpireHomeChrome chrome, System.Action onDone)
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (!IsClaimable(profile)) return false;
            int before = profile.gold;
            DailyLoginQuestClaimResult r = DailyLoginQuestsOpenValues.TryClaimLogin(0);
            if (r == null || r.Status != DailyLoginQuestClaimStatus.Applied) return false;
            var go = new GameObject("ClaimMoment", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.7f);                    // dims the scene and blocks every tap until the moment is over
            var m = go.AddComponent<EmpireClaimMoment>();
            m._chrome = chrome; m._result = r; m._goldBefore = before; m._onDone = onDone; m._group = go.GetComponent<CanvasGroup>();
            m.BuildCard(font);
            m.Apply();
            return true;
        }

        private void BuildCard(Font font)
        {
            var go = new GameObject("RewardCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(transform, false);
            _card = (RectTransform)go.transform; _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f); _card.sizeDelta = new Vector2(560f, 340f);
            _cardGroup = go.GetComponent<CanvasGroup>();
            Image bg = go.GetComponent<Image>(); HomeArtBoundLayout.ApplyBronzeFrame(bg); bg.raycastTarget = false;
            MakeText(go.transform, font, "DAILY LOGIN", 34, new Vector2(0f, 120f), new Color(0.95f, 0.8f, 0.4f));
            MakeText(go.transform, font, "Day " + (_result.SlotIndex + 1), 26, new Vector2(0f, 78f), new Color(0.95f, 0.9f, 0.79f));
            float y = 24f;
            Row(go.transform, font, "UI/EmpireStatesKit/ES_HUD_Gold_CoinIcon", "+" + _result.GoldGranted, ref y, _result.GoldGranted > 0);
            Row(go.transform, font, "UI/EmpireStatesKit/ES_HUD_Materials_IngotIcon", "+" + _result.MaterialsGranted, ref y, _result.MaterialsGranted > 0);
            Row(go.transform, font, "UI/ShopKit/Shop_Icon_Stamina", "+" + _result.StaminaGranted, ref y, _result.StaminaGranted > 0);
            MakeText(go.transform, font, "Tap to continue", 22, new Vector2(0f, -146f), new Color(0.8f, 0.78f, 0.7f));
        }

        private static void MakeText(Transform parent, Font font, string text, int size, Vector2 pos, Color c)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(500f, size + 14f); r.anchoredPosition = pos;
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.text = text; t.color = c; t.raycastTarget = false;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void Row(Transform parent, Font font, string iconPath, string text, ref float y, bool show)
        {
            if (!show) return;
            var io = new GameObject("Icon", typeof(RectTransform), typeof(Image)); io.transform.SetParent(parent, false);
            var ir = (RectTransform)io.transform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 0.5f); ir.sizeDelta = new Vector2(44f, 44f); ir.anchoredPosition = new Vector2(-90f, y);
            Image ii = io.GetComponent<Image>(); ii.sprite = iconPath.StartsWith("UI/EmpireStatesKit/") ? EmpireBasePlates3D.LoadAny(iconPath) : Resources.Load<Sprite>(iconPath); ii.preserveAspect = true; ii.raycastTarget = false; ii.enabled = ii.sprite != null;
            MakeText(parent, font, text, 32, new Vector2(30f, y), new Color(0.95f, 0.9f, 0.79f));
            y -= 52f;
        }

        private void Update()
        {
            MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark("EmpireHomeBoot.Update");
            if (_done) return;
            bool reduced = MotionPolicy.ReduceMotion;
            _t += Time.unscaledDeltaTime;
            if (Input.GetMouseButtonDown(0) || Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) { Finish(); return; }     // tap to skip
            if (EmpireClaimTimeline.Done(_t)) { Finish(); return; }
            if (!reduced && !_burstStarted && _t >= EmpireClaimTimeline.BurstAt) { _burstStarted = true; PlayBurst(); }
            Apply();
        }

        private void Apply()
        {
            bool reduced = MotionPolicy.ReduceMotion;
            float t = reduced ? 1f : _t;                                       // Reduced Motion: the finished card, static
            _group.alpha = reduced ? 1f : EmpireClaimTimeline.OverlayAlpha(_t);
            _cardGroup.alpha = reduced ? 1f : EmpireClaimTimeline.CardAlpha(t);
            _card.anchoredPosition = new Vector2(0f, reduced ? 0f : EmpireClaimTimeline.CardOffsetY(t));
            if (_chrome != null)
            {
                float time = reduced ? EmpireClaimTimeline.CountEnd : _t;
                _chrome.GoldOverride = EmpireClaimTimeline.GoldShown(_goldBefore, _result.GoldGranted, time);
                _chrome.Refresh(SaveManager.SaveData);
            }
        }

        private void PlayBurst()
        {
            Sprite[] frames = SpriteStrip.Load("UI/RewardFx/FX_Burst_Coin_256x256_8f");
            if (frames == null || frames.Length == 0) return;
            var go = new GameObject("ClaimBurst", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(520f, 520f); r.anchoredPosition = new Vector2(0f, 20f);
            Image im = go.GetComponent<Image>(); im.sprite = frames[0]; im.raycastTarget = false;
            StartCoroutine(CombatFx.PlayStrip(go, im, frames, 12f));
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            if (_chrome != null) { _chrome.GoldOverride = null; _chrome.Refresh(SaveManager.SaveData); }
            _onDone?.Invoke();
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// CR-110: boots the game into the Empire as the Home screen. Sits beside HomePagePresenter. Every Home route hides the Home canvas and re-shows it on Back; when the Home canvas is shown and the Empire is not, this
    /// opens the Empire (the Home canvas is kept invisible, so the player never sees the old Home). Only when <see cref="EmpireHomeFlag.Active"/>; a missing asset leaves the old Home in place.
    /// </summary>
    /// <summary>
    /// CR-115: the "empire" feature-entry policy. The Empire is the Home, so every Back to Home re-opens it and used to emit another "empire" FeatureEntry. The policy: a manual entry (Gate-blocked Campaign launch, Avatar route, a test)
    /// always emits; the automatic re-open that <see cref="EmpireHomeBoot"/> performs emits ONCE per session (the first entry) and never again. HomePagePresenter.EmitFeatureEntry (Metagame seat) consults
    /// <see cref="ShouldEmit"/>; <see cref="AutoOpenInProgress"/> is true only for the duration of the synchronous auto-open call.
    /// </summary>
    public static class EmpireEntryPolicy
    {
        public static bool AutoOpenInProgress;
        private static bool _autoEmitted;

        public static bool ShouldEmit(string mode)
        {
            if (mode != "empire" || !AutoOpenInProgress) return true;          // not the Home auto-open: unchanged
            if (_autoEmitted) return false;                                      // every later return to Home: already counted this session
            _autoEmitted = true; return true;                                    // the first Home entry
        }

        public static void ResetForTests() { _autoEmitted = false; AutoOpenInProgress = false; }
    }

    /// <summary>CR-118: what the boot logs this frame. Every CHANGE of reason is logged; while the reason is a "waiting" one a heartbeat line follows every 5 s, so a stuck wait is visible in the log. A waiting reason never ends the evaluation.</summary>
    public static class EmpireHomeLogPolicy
    {
        public enum Kind { None, Change, Heartbeat }
        public const float HeartbeatSeconds = 5f;

        public static Kind Next(string reason, string lastReason, bool waiting, float now, float lastLogged)
        {
            if (reason != lastReason) return Kind.Change;
            if (waiting && now - lastLogged >= HeartbeatSeconds) return Kind.Heartbeat;
            return Kind.None;
        }
    }

    /// <summary>CR-140: the pure rules of "Home = Empire" (testable without Update()).</summary>
    public static class EmpireHomePolicy
    {
        /// <summary>The old Home stays invisible while the takeover is on (opening, waiting, or the Empire open) and the 3-failure rule has not fired. A hard "no" (flag off, asset missing, 3 failures) leaves it as it is.</summary>
        public static bool OldHomeMustBeHidden(EmpireHomeTakeover.Decision d, int failedOpens) => failedOpens < EmpireHomeTakeover.MaxFailedOpens && (d.Takeover || d.Waiting);

        /// <summary>Every Empire the player can reach is the Home Empire when the takeover is on (the boot's open, the Home tile "Empire", a Back from Avatar / Campaign): never a second, classic screen with its own Back and pills.</summary>
        public static bool IsHomeMode(bool openAsHome, bool homeActive, bool forceClassicForTests) => openAsHome || (homeActive && !forceClassicForTests);
    }

    public sealed class EmpireHomeBoot : MonoBehaviour
    {
        private HomePagePresenter _home;
        private EmpirePresenter _empire;
        private string _lastReason;
        private int _failedOpens; private float _openedAt = -1f; private bool _everBuilt;
        private float _lastHeartbeat; private float _nextFind;
        private bool _stallRecoveryIssued;

        private void Awake()
        {
            StartCoroutine(BootHeartbeat());
        }

        private System.Collections.IEnumerator BootHeartbeat()
        {
            int previousFrame = Time.frameCount;
            while (!_everBuilt)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (_everBuilt) yield break;
                int currentFrame = Time.frameCount;
                string frameState = currentFrame == previousFrame ? "frozen" : "advancing";
                Debug.Log("[BOOT] alive frame=" + Time.frameCount + " t=" + Time.unscaledTime.ToString("0.00"));
                if (!_stallRecoveryIssued && StartupConsent.Given && Time.unscaledTime - StartupSoftLandingPresenter.BootDiagnostics.StageTime >= 15f)
                {
                    _stallRecoveryIssued = true;
                    Debug.LogWarning("[BOOT] STALL last=" + StartupSoftLandingPresenter.BootDiagnostics.LastStage + " frames=" + frameState);
                    StartupSoftLandingPresenter landing = FindAnyObjectByType<StartupSoftLandingPresenter>();
                    if (landing != null) landing.ForceOpenHomeForBoot();
                }
                previousFrame = currentFrame;
            }
        }

        private void Update()
        {
            if (StartupSoftLandingPresenter.IsUp) return;                    // CR-140: nothing opens, nothing is touched, until the player taps CONTINUE
            // CR-118: the Home presenter does NOT live on this GameObject. The build's start scene (Assets/Scenes/HomePagePresenter.unity) carries its own "HomePagePresenter" object, and Home adds the
            // EmpirePresenter to THAT object. Looking at this object only (GetComponent) never found either, so the decision stayed "no HomePagePresenter yet" for ever (one log line, no change).
            if (Time.unscaledTime >= _nextFind) { _nextFind = Time.unscaledTime + 0.25f; HomePagePresenter owner = HomePagePresenter.Primary; if (owner != null) _home = owner; }      // CR-598: the owner of the Home logic, not just any instance
            Transform canvas = _home != null ? _home.transform.Find("HomePageCanvas") : null;
            _empire = _home != null ? _home.GetComponent<EmpirePresenter>() : null;
            bool built = _empire != null && _empire.IsBuilt;
            if (!built) foreach (EmpirePresenter other in FindObjectsByType<EmpirePresenter>(FindObjectsSortMode.None)) if (other != null && other.IsBuilt) { built = true; break; }      // CR-598: an Empire built on another object counts
            if (built && !_everBuilt) { _everBuilt = true; StartupSoftLandingPresenter.BootDiagnostics.Stage("empireBuildEnd"); StartupSoftLandingPresenter.BootDiagnostics.Stage("homeVisible"); Debug.Log("[EmpireHome] empire canvas is up"); }
            // an open that never produced an Empire canvas within a second counts as a failure (the old Home is shown again below)
            if (_openedAt >= 0f && Time.unscaledTime - _openedAt > 1f) { if (!built) { _failedOpens++; Debug.LogWarning("[EmpireHome] open requested but no Empire canvas appeared (failed opens=" + _failedOpens + ")"); } _openedAt = -1f; }

            EmpireHomeInputs inputs = EmpireHomeFlag.Gather(_home, canvas != null, canvas != null && canvas.gameObject.activeSelf, built, _failedOpens);
            EmpireHomeTakeover.Decision d = EmpireHomeTakeover.Decide(inputs);
            EmpireHomeLogPolicy.Kind log = EmpireHomeLogPolicy.Next(d.Reason, _lastReason, d.Waiting, Time.unscaledTime, _lastHeartbeat);
            if (log == EmpireHomeLogPolicy.Kind.Change)
            {
                _lastReason = d.Reason; _lastHeartbeat = Time.unscaledTime;
                Debug.Log("[EmpireHome] takeover=" + (d.Takeover ? "yes" : "no") + " reason=" + d.Reason + (d.Waiting ? " (waiting)" : string.Empty) + " | " + inputs);
            }
            else if (log == EmpireHomeLogPolicy.Kind.Heartbeat)
            {
                _lastHeartbeat = Time.unscaledTime;
                Debug.Log("[EmpireHome] still waiting: " + d.Reason);
            }
            // CR-140: the old Home (4 tiles + chat) is never visible while the takeover is on, on EVERY frame (a Back from any screen re-activates its canvas): only the 3-failure rule restores it.
            if (canvas != null && EmpireHomePolicy.OldHomeMustBeHidden(d, _failedOpens))
            {
                CanvasGroup hide = canvas.GetComponent<CanvasGroup>();
                if (hide == null) hide = canvas.gameObject.AddComponent<CanvasGroup>();
                if (hide.alpha != 0f || hide.blocksRaycasts) { hide.alpha = 0f; hide.blocksRaycasts = false; hide.interactable = false; }
            }
            if (!d.Takeover)
            {
                if (!d.Waiting && canvas != null) { CanvasGroup old = canvas.GetComponent<CanvasGroup>(); if (old != null && old.alpha < 1f) { old.alpha = 1f; old.blocksRaycasts = true; old.interactable = true; } }   // a failed takeover must never leave a blank screen
                return;
            }
            CanvasGroup cg = canvas.GetComponent<CanvasGroup>();
            if (cg == null) cg = canvas.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;                  // the old Home never draws behind the Empire; its hit buttons stay invokable
            EmpirePresenter.OpenAsHome = true;
            _openedAt = Time.unscaledTime;
            EmpireEntryPolicy.AutoOpenInProgress = true;
            try { _home.OpenEmpireForTests(); } finally { EmpireEntryPolicy.AutoOpenInProgress = false; }
        }
    }
}
