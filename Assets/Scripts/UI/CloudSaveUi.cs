using System;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using MyriadOfDragons.Data;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Wording for the cloud save screens. Pure.</summary>
    public static class CloudSaveCopy
    {
        /// <summary>Keeps a button label on one line (the plate is wide, the label is not allowed to wrap).</summary>
        public static UnityEngine.UI.Button OneLine(UnityEngine.UI.Button b)
        {
            UnityEngine.UI.Text t = b != null ? b.GetComponentInChildren<UnityEngine.UI.Text>() : null;
            if (t != null) { t.resizeTextForBestFit = false; t.fontSize = 24; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; }
            return b;
        }

        public static string NotSyncedCopy => StringTable.T("cloudsaveui.cloud_save_not_synced_yet", "Cloud save: not synced yet");
        public static string SyncNowLabel => StringTable.T("cloudsaveui.sync_now", "SYNC NOW");
        public static string OfflineCopy => StringTable.T("cloudsaveui.no_connection_your_progress_is_kept", "No connection. Your progress is kept on this device and will sync later.");
        public static string UnavailableCopy => StringTable.T("cloudsaveui.cloud_save_is_not_available_right_no", "We couldn't reach the cloud right now. Check your connection and try again.");
        public static string TooLargeCopy => StringTable.T("cloudsaveui.your_save_is_too_large_to_sync", "Your save is too large to sync.");
        public static string SyncedCopy => StringTable.T("cloudsaveui.your_progress_is_saved_to_the_cloud", "Your progress is saved to the cloud.");

        /// <summary>"Cloud save: Last synced 3 min ago".</summary>
        public static string LastSynced(DateTime? lastUtc, DateTime nowUtc)
        {
            if (!lastUtc.HasValue) return NotSyncedCopy;
            return StringTable.F("cloudsaveui.cloud_save_last_synced", "Cloud save: Last synced {0}", Ago(lastUtc.Value, nowUtc));
        }

        public static string Ago(DateTime thenUtc, DateTime nowUtc)
        {
            double m = (nowUtc - thenUtc).TotalMinutes;
            if (m < 1) return StringTable.T("cloudsaveui.just_now", "just now");
            if (m < 60) return StringTable.F("cloudsaveui.min_ago", "{0} min ago", (int)m);
            if (m < 60 * 24) return StringTable.F("cloudsaveui.h_ago", "{0} h ago", (int)(m / 60));
            return StringTable.F("cloudsaveui.d_ago", "{0} d ago", (int)(m / (60 * 24)));
        }

        /// <summary>"Level 6, Chapter 2, 950 gold".</summary>
        public static string Line(SaveSummary s)
            => s == null ? string.Empty : StringTable.F("cloudsaveui.level", "Level {0}, {1}, {2} gold", s.level, s.chapter, s.gold.ToString("N0"));

        public static string LastPlayed(SaveSummary s, DateTime nowUtc)
            => s == null || s.lastPlayedUtcTicks <= 0 ? StringTable.T("cloudsaveui.last_played_unknown", "Last played: unknown") : StringTable.F("cloudsaveui.last_played", "Last played {0}", Ago(new DateTime(s.lastPlayedUtcTicks, DateTimeKind.Utc), nowUtc));

        public static string OutcomeCopy(SyncOutcome o)
        {
            switch (o)
            {
                case SyncOutcome.Uploaded: case SyncOutcome.InSync: case SyncOutcome.Downloaded: return SyncedCopy;
                case SyncOutcome.Offline: return OfflineCopy;
                case SyncOutcome.TooLarge: return TooLargeCopy;
                case SyncOutcome.Unavailable: return UnavailableCopy;
                case SyncOutcome.Conflict: return "This device and the cloud both changed. Choose which to keep.";
                default: return string.Empty;
            }
        }
    }

    /// <summary>Composition root for cloud save: one service per local save slot, the review build on a fake cloud (nothing leaves the device), a real build on Unity Cloud Save when the package is built in
    /// (MOD_CLOUD_SAVE) and otherwise a disabled gateway (nothing syncs, nothing breaks).</summary>
    public static class CloudSaveServices
    {
        private static CloudSaveService _service;
        private static string _slot;
        private static FakeCloudSave _reviewCloud;

        public static CloudSaveService Service
        {
            get
            {
                string slot = SaveManager.ActiveAccountSlotKey;
                if (_service == null || slot != _slot)
                {
                    _slot = slot;
                    _service = new CloudSaveService(new LocalCloudSaveFiles(), Gateway(), new FileCloudSyncStore(slot));
                    _service.Applied += OnApplied;
                }
                return _service;
            }
        }

        private static ICloudSaveGateway Gateway()
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return _reviewCloud ?? (_reviewCloud = new FakeCloudSave());
#if MOD_CLOUD_SAVE
            return new UnityCloudSaveGateway();
#else
            return new DisabledCloudSave();
#endif
        }

        /// <summary>Cloud save only runs for a signed-in account in a real build (the guest has no cloud identity), and always in the review build.</summary>
        public static bool Available => MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Account) && (MyriadOfDragons.Metagame.ReviewBuild.IsOn || AccountLinkPrompt.IsAlreadyLinked());      // CR-427: no Cloud save row, no SYNC NOW, no sync, while the Account module is off

        public static void ForTests(CloudSaveService service) { _service = service; _slot = SaveManager.ActiveAccountSlotKey; }

        /// <summary>Raised after a cloud download replaced the local profile (in place: the live PlayerProfile object is the same one, now holding the downloaded progress). AccountSaveSlots.ActiveProfileChanged is
        /// not usable for this: it is internal to a frozen file, only fires on a slot switch, and nothing subscribes to it.</summary>
        public static event Action ProfileReplaced;

        /// <summary>The screens that draw the profile and the method that redraws them (called by name, so a renamed method just stops refreshing; nothing else breaks).</summary>
        public static readonly string[][] LiveScreenRefresh =
        {
            new[] { "HomePagePresenter", "RefreshTopHUD" },
            new[] { "ShopPresenter", "RefreshShopV2Wallet" },
            new[] { "ShopPresenter", "RefreshResourceDisplay" },
            new[] { "MetagameWalletStrip", "Refresh" },
        };

        private static void OnApplied()
        {
            ProfileReplaced?.Invoke();
            RefreshLiveScreens();
            _ = MyriadOfDragons.Purchasing.WalletRefresh.RefreshAsync();      // paid Gems are server-held: re-read them for the new profile
        }

        /// <summary>Redraws every live screen that shows profile values.</summary>
        public static void RefreshLiveScreens()
        {
            if (!Application.isPlaying) return;
            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (mb == null) continue;
                string type = mb.GetType().Name;
                foreach (string[] e in LiveScreenRefresh)
                    if (e[0] == type) mb.SendMessage(e[1], SendMessageOptions.DontRequireReceiver);
            }
        }

        /// <summary>Starts the background sync clock once (the timer and app-pause hook).</summary>
        public static void EnsureRunner()
        {
            if (!Application.isPlaying || CloudSaveRunner.Instance != null) return;
            var go = new GameObject("CloudSaveRunner"); UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<CloudSaveRunner>();
        }
    }

    /// <summary>Only supplies time: a sync tick every 30 s (the service throttles uploads to once per 2 minutes) and a forced sync when the app is paused. All rules live in <see cref="CloudSaveService"/>.</summary>
    public sealed class CloudSaveRunner : MonoBehaviour
    {
        public static CloudSaveRunner Instance;
        private float _next = 30f;
        private bool _conflictShown;

        private void Awake() { Instance = this; }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 30f;
            Run(SyncReason.Tick);
        }

        private void OnApplicationPause(bool paused) { if (paused) Run(SyncReason.Pause); }

        /// <summary>CR-398: the reconnect check after the app returns from the background (the service throttles it like any tick).</summary>
        public void SyncOnResume() { Run(SyncReason.Tick); }

        private async void Run(SyncReason reason)
        {
            if (!CloudSaveServices.Available) return;
            try
            {
                CloudSaveService svc = CloudSaveServices.Service;
                SyncOutcome o = await svc.SyncAsync(reason);
                if (o == SyncOutcome.Conflict && !_conflictShown && reason != SyncReason.Pause)
                {
                    _conflictShown = true;
                    CloudSaveConflictPresenter.Show(gameObject, svc, () => _conflictShown = false);
                }
            }
            catch (Exception) { }
        }
    }

    /// <summary>"Cloud save" status and SYNC NOW, opened from the Settings account card.</summary>
    public sealed class CloudSavePresenter : StepModalBase
    {
        public const string CanvasName = "CloudSaveCanvas";
        public static string TitleCopy => StringTable.T("cloudsaveui.cloud_save", "CLOUD SAVE");
        private CloudSaveService _svc;
        private Action _onClosed;
        private UnityEngine.UI.Text _status, _result;
        private string _screens;
        private float _nextWatch;
        private float _closeAt;

        protected override bool DismissOnDim => true;
        protected override void OnDismissed() { Action done = _onClosed; _onClosed = null; done?.Invoke(); }

        /// <summary>The root canvases that are up besides this dialog's own: when this set changes a screen was opened or closed, and the dialog is dismissed (MT-74).</summary>
        private string Screens()
        {
            var sb = new System.Text.StringBuilder();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.isActiveAndEnabled && c.gameObject != CanvasObj) sb.Append(c.name).Append('|');
            return sb.ToString();
        }

        private void LateUpdate()
        {
            if (CanvasObj == null) return;
            if (_closeAt > 0f && Time.unscaledTime >= _closeAt) { Dismiss(); return; }
            if (Time.unscaledTime < _nextWatch) return;
            _nextWatch = Time.unscaledTime + 0.25f;
            string now = Screens();
            if (_screens == null) _screens = now;
            else if (now != _screens) Dismiss();      // any navigation dismisses it
        }

        public static CloudSavePresenter Show(GameObject host, CloudSaveService svc, Action onClosed)
        {
            var p = host.AddComponent<CloudSavePresenter>();
            p._svc = svc; p._onClosed = onClosed;
            p.Begin(CanvasName, LoginModalBase.SceneBridgeNight);
            p.Build();
            p._screens = p.Screens();
            return p;
        }

        private void Build()
        {
            Reset();
            float y = Title(TitleCopy);
            _status = Login3D.Label(Root, "Status", CloudSaveCopy.LastSynced(_svc.LastSyncedUtc, DateTime.UtcNow), Usable.x, y + 10f, Usable.width, 50f, 26, Login3D.Ivory, false);
            _result = Login3D.Label(Root, "Result", _svc.Dirty ? StringTable.T("cloudsaveui.changes_on_this_device_are_waiting_t", "Changes on this device are waiting to sync.") : string.Empty, Usable.x, y + 66f, Usable.width, 90f, 22, Login3D.Dim, false);
            Primary("Btn_SyncNow", CloudSaveCopy.SyncNowLabel, y + 170f, 380f, SyncNow);
            TextAction("Btn_Close", StringTable.T("cloudsaveui.close", "CLOSE"), Usable.x + Usable.width * 0.5f, y + 270f, 260f, () => { Action done = _onClosed; Close(); done?.Invoke(); });
        }

        private async void SyncNow()
        {
            _result.text = StringTable.T("cloudsaveui.syncing", "Syncing...");
            SyncOutcome o = await _svc.SyncAsync(SyncReason.Manual);
            if (this == null || _status == null) return;
            _status.text = CloudSaveCopy.LastSynced(_svc.LastSyncedUtc, DateTime.UtcNow);
            _result.text = CloudSaveCopy.OutcomeCopy(o);
            if (o == SyncOutcome.InSync || o == SyncOutcome.Uploaded || o == SyncOutcome.Downloaded) _closeAt = Time.unscaledTime + 1.5f;      // MT-74: the dialog goes when its work is done
            if (o == SyncOutcome.Conflict) { Action done = _onClosed; Close(); CloudSaveConflictPresenter.Show(gameObject, _svc, done); }
        }
    }

    /// <summary>Both sides moved since they last agreed: this device and the cloud side by side (level, chapter, gold, last played), and the player picks one. Nothing changes until they do.</summary>
    public sealed class CloudSaveConflictPresenter : StepModalBase
    {
        public const string CanvasName = "CloudSaveConflictCanvas";
        public static string TitleCopy => StringTable.T("cloudsaveui.choose_your_progress", "CHOOSE YOUR PROGRESS");
        public static string HintCopy => StringTable.T("cloudsaveui.the_one_you_choose_replaces_the_othe", "The one you choose replaces the other.");
        private CloudSaveService _svc;
        private Action _onDone;

        public static CloudSaveConflictPresenter Show(GameObject host, CloudSaveService svc, Action onDone)
        {
            var p = host.AddComponent<CloudSaveConflictPresenter>();
            p._svc = svc; p._onDone = onDone;
            p.Begin(CanvasName, LoginModalBase.SceneCastleMoon);
            p.Build();
            return p;
        }

        private void Build()
        {
            SyncConflict c = _svc.GetConflict();
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Hint", HintCopy, Usable.x, y, Usable.width, 34f, 20, Login3D.Dim, false);
            const float cw = 600f, ch = cw * 203f / 611f;
            float cx = Usable.x + (Usable.width - cw) * 0.5f;
            Side("Device", cx, y + 38f, cw, StringTable.T("cloudsaveui.this_device", "THIS DEVICE"), c != null ? c.ThisDevice : null);
            Side("Cloud", cx, y + 38f + ch + 4f, cw, StringTable.T("cloudsaveui.cloud", "CLOUD"), c != null ? c.Cloud : null);
            float by = y + 38f + 2f * ch + 14f;
            const float bw = 300f;
            CloudSaveCopy.OneLine(Primary("Btn_UseDevice", StringTable.T("cloudsaveui.use_this_device", "USE THIS DEVICE"), by, bw, () => Choose(ConflictChoice.UseThisDevice), true, Usable.x + Usable.width * 0.5f - bw - 10f));
            CloudSaveCopy.OneLine(Primary("Btn_UseCloud", StringTable.T("cloudsaveui.use_cloud", "USE CLOUD"), by, bw, () => Choose(ConflictChoice.UseCloud), true, Usable.x + Usable.width * 0.5f + 10f));
        }

        private void Side(string id, float x, float y, float w, string title, SaveSummary s)
        {
            Rect card = ComplianceKit.Card(Root, "Card_" + id, x, y, w);
            Rect xw = ComplianceKit.Window(card, "text_window");
            float row = xw.height * 0.30f, top = xw.y - 3f;      // three lines kept inside the inner rule
            DateTime now = DateTime.UtcNow;
            Login3D.Label(Root, "Title_" + id, title, xw.x + 4f, top, xw.width - 8f, row, 20, Login3D.Gold, true, TextAnchor.MiddleLeft);
            Login3D.Label(Root, "Line_" + id, CloudSaveCopy.Line(s), xw.x + 4f, top + row, xw.width - 8f, row, 18, Login3D.Ivory, false, TextAnchor.MiddleLeft);
            Login3D.Label(Root, "Played_" + id, CloudSaveCopy.LastPlayed(s, now), xw.x + 4f, top + 2f * row, xw.width - 8f, row, 16, Login3D.Dim, false, TextAnchor.MiddleLeft);
        }

        private async void Choose(ConflictChoice choice)
        {
            await _svc.ResolveAsync(choice);
            Action done = _onDone;
            Close();
            done?.Invoke();
        }
    }

    /// <summary>On a new device after sign-in, when the cloud already holds progress: LOAD MY PROGRESS (a copy of anything on this device is kept first) or keep this device.</summary>
    public sealed class CloudSaveRestorePresenter : StepModalBase
    {
        public const string CanvasName = "CloudSaveRestoreCanvas";
        public static string TitleCopy => StringTable.T("cloudsaveui.welcome_back", "WELCOME BACK");
        public static string LoadLabel => StringTable.T("cloudsaveui.load_my_progress", "LOAD MY PROGRESS");
        public static string KeepLabel => StringTable.T("cloudsaveui.keep_this_device", "KEEP THIS DEVICE");
        private CloudSaveService _svc;
        private RestoreOffer _offer;
        private Action _onDone;

        public static CloudSaveRestorePresenter Show(GameObject host, CloudSaveService svc, RestoreOffer offer, Action onDone)
        {
            var p = host.AddComponent<CloudSaveRestorePresenter>();
            p._svc = svc; p._offer = offer; p._onDone = onDone;
            p.Begin(CanvasName, LoginModalBase.SceneHeroSunrise);
            p.Build();
            return p;
        }

        private void Build()
        {
            Reset();
            float y = Title(TitleCopy, StringTable.T("cloudsaveui.progress_found_in_the_cloud", "PROGRESS FOUND IN THE CLOUD"));
            const float cw = 600f;
            float cx = Usable.x + (Usable.width - cw) * 0.5f;
            Rect card = ComplianceKit.Card(Root, "Card_Cloud", cx, y + 6f, cw);
            Rect xw = ComplianceKit.Window(card, "text_window");
            float row = xw.height * 0.30f, top = xw.y - 3f;      // three lines kept inside the inner rule
            Login3D.Label(Root, "Title_Cloud", StringTable.T("cloudsaveui.cloud", "CLOUD"), xw.x + 4f, top, xw.width - 8f, row, 20, Login3D.Gold, true, TextAnchor.MiddleLeft);
            Login3D.Label(Root, "Line_Cloud", CloudSaveCopy.Line(_offer.Cloud), xw.x + 4f, top + row, xw.width - 8f, row, 18, Login3D.Ivory, false, TextAnchor.MiddleLeft);
            Login3D.Label(Root, "Played_Cloud", CloudSaveCopy.LastPlayed(_offer.Cloud, DateTime.UtcNow), xw.x + 4f, top + 2f * row, xw.width - 8f, row, 16, Login3D.Dim, false, TextAnchor.MiddleLeft);
            float cy = y + 6f + cw * 203f / 611f + 14f;
            if (!_offer.ThisDeviceIsPristine)
                Login3D.Label(Root, "Replaces", StringTable.T("cloudsaveui.this_device_has_progress_too", "This device has progress too (") + CloudSaveCopy.Line(_offer.ThisDevice) + StringTable.T("cloudsaveui.a_copy_is_kept_if_you_load_the_cloud", "). A copy is kept if you load the cloud."), Usable.x, cy, Usable.width, 70f, 20, Login3D.Dim, false);
            float by = cy + 78f;
            CloudSaveCopy.OneLine(Primary("Btn_Load", LoadLabel, by, 420f, Load));
            TextAction("Btn_Keep", KeepLabel, Usable.x + Usable.width * 0.5f, by + 100f, 360f, () => Finish());
        }

        private async void Load()
        {
            await _svc.LoadCloudAsync();
            Finish();
        }

        private void Finish()
        {
            Action done = _onDone;
            Close();
            done?.Invoke();
        }
    }

    /// <summary>The sign-in hook: after an account sign-in, offers LOAD MY PROGRESS when the cloud holds a save, then continues. Never blocks: any failure just continues.</summary>
    public static class CloudSaveFlow
    {
        public static async void AfterSignIn(GameObject host, Action next)
        {
            if (!Application.isPlaying || !CloudSaveServices.Available || MyriadOfDragons.Metagame.ReviewBuild.IsOn) { next?.Invoke(); return; }
            RestoreOffer offer = null;
            try { offer = await CloudSaveServices.Service.CheckRestoreAsync(); } catch (Exception) { }
            if (host == null) return;
            CloudSaveServices.EnsureRunner();
            if (offer == null || offer.SameAsDevice) { next?.Invoke(); return; }      // nothing in the cloud, or it is what this device already has
            CloudSaveRestorePresenter.Show(host, CloudSaveServices.Service, offer, next);
        }

        public const int LaunchCheckTimeoutMs = 4000;

        /// <summary>The Returning Player screen for an already-linked player at launch. It appears ONLY when the cloud holds progress this device does not have (so a normal launch never gains a tap): CONTINUE AS keeps
        /// this device, LOAD MY PROGRESS replaces it with the cloud copy (a copy is kept first), SWITCH ACCOUNT opens the Welcome flow. No answer within a few seconds, offline or nothing to load: it just continues.</summary>
        public static async void ReturningAtLaunch(GameObject host, string displayName, Action next, Action onSwitch)
        {
            if (!Application.isPlaying || !CloudSaveServices.Available || MyriadOfDragons.Metagame.ReviewBuild.IsOn) { next?.Invoke(); return; }
            RestoreOffer offer = null;
            try
            {
                CloudSaveService svc = CloudSaveServices.Service;
                Task<RestoreOffer> check = svc.CheckRestoreAsync();
                Task first = await Task.WhenAny(check, Task.Delay(LaunchCheckTimeoutMs));
                if (first == check) offer = check.Result;
            }
            catch (Exception) { }
            if (host == null) return;
            CloudSaveServices.EnsureRunner();
            if (offer == null || offer.SameAsDevice) { next?.Invoke(); return; }
            LoginReturningPresenter.Show(host, displayName, next, onSwitch, async () =>
            {
                try { await CloudSaveServices.Service.LoadCloudAsync(); } catch (Exception) { }
                next?.Invoke();
            });
        }
    }
}
