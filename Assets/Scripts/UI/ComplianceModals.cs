using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>A login-kit modal with several steps: each step clears the canvas and builds the shell again (same scene), so a step is just a method.</summary>
    public abstract class StepModalBase : LoginModalBase
    {
        private string _canvasName, _scene;

        protected void Begin(string canvasName, string scene) { _canvasName = canvasName; _scene = scene; Reset(); }

        protected void Reset()
        {
            if (CanvasObj != null) { CanvasObj.SetActive(false); if (Application.isPlaying) Destroy(CanvasObj); else DestroyImmediate(CanvasObj); CanvasObj = null; }
            BuildShell(_canvasName, _scene);
        }

        protected Button Primary(string name, string label, float y, float width, UnityEngine.Events.UnityAction onClick, bool enabled = true, float? x = null)
            => Login3D.Primary(Root, name, label, x ?? Usable.x + (Usable.width - width) * 0.5f, y, width, onClick, enabled);
    }

    /// <summary>COMPLIANCE-1: the first-run consent screen. Neutral wording, two switches (Analytics, Crash reports), ACCEPT, DECLINE and MANAGE. In every region both switches start OFF and nothing is collected
    /// until a choice is saved; DECLINE carries the same weight as ACCEPT. The choice is stored by <see cref="ConsentStore"/> (consent.json), not in the save profile.</summary>
    public sealed class ConsentPresenter : StepModalBase
    {
        public const string CanvasName = "ConsentCanvas";
        public static string TitleCopy => StringTable.T("compliancemodals.your_privacy_choices", "YOUR PRIVACY CHOICES");
        public static string BodyCopy => StringTable.T("compliancemodals.analytics_tell_us_how_the_game_is_pl", "To run the game we keep your account ID, progress, purchases and chat messages. If you allow it, analytics record how the game is used, and crash logs record your device model and system version when the game fails. You can download your data or delete your account in Settings.") + " " + StringTable.T("startupsoftlandingpresenter.progress_is_saved_on_this_device_onl", "Progress stays on this device.");
        public static string AnalyticsLabel => StringTable.T("compliancemodals.analytics_how_the_game_is_used", "Analytics: how the game is used");
        public static string CrashLabel => StringTable.T("compliancemodals.crash_reports_when_the_game_fails", "Crash reports: when the game fails");
        private Action _onDone;
        private bool _analytics, _crash;
        private string _region;

        public static ConsentPresenter Show(GameObject host, Action onDone, bool openManage = false, string regionOverride = null)
        {
            var p = host.AddComponent<ConsentPresenter>();
            p._onDone = onDone; p._region = regionOverride ?? ConsentRegions.DeviceRegion();
            ConsentChoices saved = ConsentStore.Load();
            p._analytics = saved != null ? saved.analytics : ConsentGate.DefaultOn(p._region);
            p._crash = saved != null ? saved.crash : ConsentGate.DefaultOn(p._region);
            p.Begin(CanvasName, LoginModalBase.SceneCastleMoon);
            if (openManage) p.Manage(); else p.Main();
            return p;
        }

        private void Main()
        {
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Body", BodyCopy, Usable.x + 36f, y + 22f, Usable.width - 72f, 214f, 22, Login3D.Ivory, false);      // MT-46: says what is kept and where to download or delete it
            float by = y + 250f;
            const float bw = 300f;
            Primary("Btn_Accept", StringTable.T("compliancemodals.accept", "ACCEPT"), by, bw, () => Save(true, true), true, Usable.x + Usable.width * 0.5f - bw - 10f);
            Primary("Btn_Decline", StringTable.T("compliancemodals.decline", "DECLINE"), by, bw, () => Save(false, false), true, Usable.x + Usable.width * 0.5f + 10f);
            TextAction("Btn_Manage", StringTable.T("compliancemodals.manage", "MANAGE"), Usable.x + Usable.width * 0.5f - 155f, by + 78f, 280f, Manage);
            TextAction("Btn_Privacy", StringTable.T("compliancemodals.privacy_policy", "PRIVACY POLICY"), Usable.x + Usable.width * 0.5f + 155f, by + 78f, 280f, () => MyriadOfDragons.Metagame.ExternalLink.Open(SettingsLinks.PrivacyUrl()));      // MT-43: the real policy, from PrivacyUrls
            if (PrivacyUrls.IsMalaysia(_region) && PrivacyUrls.PrivacyMs != SettingsLinks.PrivacyUrl()) TextAction("Btn_PrivacyMs", PrivacyUrls.MalayLabel, Usable.x + Usable.width * 0.5f, by + 200f, 360f, () => MyriadOfDragons.Metagame.ExternalLink.Open(PrivacyUrls.PrivacyMs));      // MT-46: the Bahasa Malaysia policy next to the English one; CR-514: only when it is a different address (one page holds both languages)
        }

        private void Manage()
        {
            Reset();
            float y = Title(TitleCopy);
            // GUI-176: Card_Consent_Frame around each option (title and text in its measured windows) and a switch on the card whose knob slides
            const float cw = 480f;
            float cx = Usable.x + (Usable.width - cw) * 0.5f;
            OptionCard("Analytics", cx, y - 4f, cw, StringTable.T("compliancemodals.analytics", "ANALYTICS"), StringTable.T("compliancemodals.how_the_game_is_used", "How the game is used."), _analytics, on => _analytics = on);
            OptionCard("Crash", cx, y + cw * 203f / 611f + 4f, cw, StringTable.T("compliancemodals.crash_reports", "CRASH REPORTS"), StringTable.T("compliancemodals.when_the_game_fails", "Device model and system version when the game fails."), _crash, on => _crash = on);
            float by = y + 2f * (cw * 203f / 611f) + 16f;
            Primary("Btn_Save", StringTable.T("compliancemodals.save_choices", "SAVE CHOICES"), by, 300f, () => Save(_analytics, _crash), true, Usable.x + Usable.width * 0.5f - 310f);
            TextAction("Btn_Back", StringTable.T("compliancemodals.back", "BACK"), Usable.x + Usable.width * 0.5f + 150f, by + 14f, 200f, Main);
        }

        private void OptionCard(string id, float x, float y, float w, string title, string text, bool on, Action<bool> changed)
        {
            Rect card = ComplianceKit.Card(Root, "Card_" + id, x, y, w);
            Rect tw = ComplianceKit.Window(card, "title_window"), xw = ComplianceKit.Window(card, "text_window");
            const float sw = 96f;
            float rowH = xw.height * 0.46f;      // title row and text row both inside the inner panel (the title window sits on the frame's inner rule)
            Login3D.Label(Root, "Title_" + id, title, xw.x + 4f, xw.y, xw.width - sw - 14f, rowH, 22, Login3D.Gold, true, TextAnchor.MiddleLeft);
            Login3D.Label(Root, "Text_" + id, text, xw.x + 4f, xw.y + rowH, xw.width - 8f, xw.height - rowH, 22, Login3D.Ivory, false, TextAnchor.UpperLeft);
            ConsentSwitch.Create(Root, "Switch_" + id, xw.xMax - sw - 4f, xw.y + (rowH - sw * 85f / 177f) * 0.5f, sw, on, changed);
        }

        private void Save(bool analytics, bool crash)
        {
            ConsentStore.Save(analytics, crash);
            MyriadOfDragons.Diagnostics.ReleaseDiagnosticsBootstrap.Apply();
            Action done = _onDone;
            Close();
            done?.Invoke();
        }
    }

    /// <summary>COMPLIANCE-2: account deletion end to end (UX85 on the login kit): Explain, Re-authenticate (linked accounts), type DELETE, Result, and a Pending view for a request the server already holds. Every
    /// non-success answer shows ONE neutral line and changes nothing. The grace-period and Cancel state exist but are OFF until AccountCompliancePolicy allows them (the BE has no cancel call).</summary>
    public sealed class AccountDeletionPresenter : StepModalBase
    {
        public const string CanvasName = "AccountDeletionCanvas";
        public static string TitleCopy => StringTable.T("compliancemodals.delete_account", "DELETE ACCOUNT");
        public static string Phrase => StringTable.T("compliancemodals.delete", "DELETE");
        public const string PrefRequestId = "myriad.deletion_request_id";
        public const string PrefGraceEndMs = "myriad.deletion_grace_end_ms";      // the end of the grace period (UTC ms), kept so the date can be shown
        private const string DeleteIntent = "delete-account";
        public static string CancelledCopy => StringTable.T("compliancemodals.your_deletion_request_was_cancelled", "Your deletion request was cancelled.");

        /// <summary>"You can cancel until 2026-11-18." The date is the server's (its time plus the grace days); when the server sent no time the device clock at the request stands in.</summary>
        public static string GraceDateCopy(long graceEndUtcMs)
            => graceEndUtcMs <= 0 ? string.Empty : StringTable.F("compliancemodals.you_can_cancel_until", "You can cancel until {0}.", DateTimeOffset.FromUnixTimeMilliseconds(graceEndUtcMs).UtcDateTime.ToString("yyyy-MM-dd"));

        /// <summary>The end of the grace period: the server's graceEndsUtcMs when it gave one, else the server's time (or the device clock) plus the grace days as a stand-in.</summary>
        public static long GraceEndMs(AccountServerResult answer, long deviceNowMs)
        {
            if (answer != null && answer.graceEndsUtcMs > 0) return answer.graceEndsUtcMs;
            long start = answer != null && answer.serverUtcMs > 0 ? answer.serverUtcMs : deviceNowMs;
            return start + AccountCompliancePolicy.GraceDays * 86400000L;
        }

        private static long StoredGraceEndMs() { return long.TryParse(PlayerPrefs.GetString(PrefGraceEndMs, string.Empty), out long v) ? v : 0L; }
        public static string PendingCopy => StringTable.T("compliancemodals.your_deletion_request_is_being_proce", "Your deletion request is being processed.");
        public static string RequestedCopy => StringTable.T("compliancemodals.deletion_request_received", "Deletion request received.");

        private IAccountServerGateway _gateway;
        private IProviderTokenSource _tokens;
        private List<AccountProvider> _linked;
        private Action _onClose;
        private InputField _typed;
        private Button _confirm;
        private Text _status;
        private bool _busy;

        public static AccountDeletionPresenter Show(GameObject host, IAccountServerGateway gateway, IProviderTokenSource tokens, List<AccountProvider> linked, Action onClose, bool checkPending = true)
        {
            var p = host.AddComponent<AccountDeletionPresenter>();
            p._gateway = gateway; p._tokens = tokens; p._linked = linked ?? new List<AccountProvider>(); p._onClose = onClose;
            p.Begin(CanvasName, LoginModalBase.SceneBridgeNight);
            if (checkPending && PlayerPrefs.HasKey(PrefRequestId)) p.CheckPending(); else p.Explain();
            return p;
        }

        public void ShowStepForTests(int step)
        {
            if (step == 1) Explain(); else if (step == 2) Reauth(); else if (step == 3) Confirm(); else if (step == 4) Result(true, null); else if (step == 5) Result(false, AccountServerCopy.Neutral); else Pending();
        }

        private float Dots(int step)
        {
            float y = Title(TitleCopy);
            ComplianceKit.StepDots(Root, step, Usable.x + Usable.width * 0.5f, y - 6f, 200f);
            return y + 34f;
        }

        private void Explain()
        {
            Reset();
            float y = Dots(1);
            Login3D.Label(Root, "Covers", string.Join("\n", DeleteAccountFlow.DeletedData), Usable.x + 6f, y, Usable.width - 12f, 150f, 22, Login3D.Ivory, false, TextAnchor.UpperLeft);
            Login3D.Label(Root, "Retained", DeleteAccountFlow.RetainedCopy, Usable.x, y + 154f, Usable.width, 56f, 22, Login3D.Dim, false);
            if (AccountCompliancePolicy.GraceActive)
                Login3D.Label(Root, "Grace", StringTable.F("compliancemodals.you_have", "You have {0} days to cancel before this becomes permanent.", AccountCompliancePolicy.GraceDays), Usable.x, y + 212f, Usable.width, 56f, 22, Login3D.Gold, false);
            Primary("Btn_Continue", StringTable.T("compliancemodals.continue", "CONTINUE"), y + 270f, 420f, () => { if (_linked.Count > 0) Reauth(); else Confirm(); });
            TextAction("Btn_Cancel", StringTable.T("compliancemodals.cancel", "CANCEL"), Usable.x + Usable.width * 0.5f, y + 390f, 200f, CloseAndNotify);
        }

        private void Reauth()
        {
            Reset();
            float y = Dots(2);
            AccountProvider p = _linked.Count > 0 ? _linked[0] : AccountProvider.Google;
            Login3D.Label(Root, "Why", StringTable.F("compliancemodals.confirm_it_is_you_before_we_continue", "Confirm it is you before we continue. Sign in again with {0}.", LoginFlow.PlainNameFor(p)), Usable.x, y + 10f, Usable.width, 100f, 24, Login3D.Ivory, false);
            _status = Login3D.Label(Root, "Status", string.Empty, Usable.x, y + 150f, Usable.width, 60f, 22, Login3D.Red, false);
            Primary("Btn_Reauth", StringTable.F("compliancemodals.confirm_with", "CONFIRM WITH {0}", LoginFlow.PlainNameFor(p).ToUpperInvariant()), y + 220f, 500f, () => DoReauth(p));
            TextAction("Btn_Cancel", StringTable.T("compliancemodals.cancel", "CANCEL"), Usable.x + Usable.width * 0.5f, y + 340f, 200f, CloseAndNotify);
        }

        private async void DoReauth(AccountProvider provider)
        {
            if (_busy) return; _busy = true;
            ProviderToken t;
            try { t = await _tokens.GetTokenAsync(provider); } catch (Exception) { t = ProviderToken.NotConfigured(); }
            _busy = false;
            if (this == null) return;
            if (t.cancelled) return;
            if (t.notConfigured || string.IsNullOrEmpty(t.value)) { if (_status != null) _status.text = AccountServerCopy.Neutral; return; }
            Confirm();
        }

        private void Confirm()
        {
            Reset();
            float y = Dots(3);
            Login3D.Label(Root, "Type", StringTable.F("compliancemodals.type", "Type {0} to confirm. This cannot be undone.", Phrase), Usable.x, y + 6f, Usable.width, 80f, 24, Login3D.Ivory, false);
            _typed = Login3D.Field(Root, "TypedField", Phrase, Usable.x + 80f, y + 100f, Usable.width - 160f, 12);
            _typed.onValueChanged.AddListener(_ => Login3D.SetEnabled(_confirm, IsPhrase(_typed.text)));
            _status = Login3D.Label(Root, "Status", string.Empty, Usable.x, y + 200f, Usable.width, 60f, 22, Login3D.Red, false);
            _confirm = Primary("Btn_Delete", StringTable.T("compliancemodals.delete_my_account", "DELETE MY ACCOUNT"), y + 270f, 520f, DoDelete, false);
            TextAction("Btn_Cancel", StringTable.T("compliancemodals.cancel", "CANCEL"), Usable.x + Usable.width * 0.5f, y + 392f, 200f, CloseAndNotify);
        }

        public static bool IsPhrase(string typed) => string.Equals((typed ?? string.Empty).Trim(), Phrase, StringComparison.Ordinal);

        private async void DoDelete()
        {
            if (_busy || !IsPhrase(_typed != null ? _typed.text : null)) return; _busy = true;
            string id = MyriadOfDragons.Realm.RealmRequestIds.Intent(DeleteIntent);      // a retry after a failure carries the same id
            AccountServerResult r;
            try { r = await _gateway.RequestDeletionAsync(id, 0); } catch (Exception) { r = AccountServerResult.Offline(); }
            _busy = false;
            if (this == null) return;
            if (AccountServerCopy.IsAccepted(r))
            {
                MyriadOfDragons.Realm.RealmRequestIds.Done(DeleteIntent);
                PlayerPrefs.SetString(PrefRequestId, string.IsNullOrEmpty(r.requestId) ? id : r.requestId);
                AccountServerResult status = null;
                try { status = await _gateway.GetDeletionStatusAsync(string.IsNullOrEmpty(r.requestId) ? id : r.requestId); } catch (Exception) { }      // the server's grace date
                PlayerPrefs.SetString(PrefGraceEndMs, GraceEndMs(status != null && status.graceEndsUtcMs > 0 ? status : r, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).ToString());
                PlayerPrefs.Save();
                if (this == null) return;
                Result(true, null);
            }
            else Result(false, AccountServerCopy.Neutral);
        }

        private async void CheckPending()
        {
            AccountServerResult r;
            try { r = await _gateway.GetDeletionStatusAsync(PlayerPrefs.GetString(PrefRequestId, string.Empty)); } catch (Exception) { r = AccountServerResult.Offline(); }
            if (this == null) return;
            if (AccountServerCopy.IsPending(r))
            {
                if (r.graceEndsUtcMs > 0) { PlayerPrefs.SetString(PrefGraceEndMs, r.graceEndsUtcMs.ToString()); PlayerPrefs.Save(); }      // the server's date replaces any earlier estimate
                Pending();
            }
            else Explain();
        }

        private void Pending(string error = null)
        {
            Reset();
            float y = Dots(4);
            if (!string.IsNullOrEmpty(error)) Login3D.Label(Root, "CancelFailed", error, Usable.x, y + 372f, Usable.width, 40f, 22, Login3D.Red, false);
            Login3D.Label(Root, "Pending", PendingCopy, Usable.x, y + 20f, Usable.width, 100f, 28, Login3D.Ivory, false);
            if (AccountCompliancePolicy.GraceActive)
            {
                Login3D.Label(Root, "GraceDate", GraceDateCopy(StoredGraceEndMs()), Usable.x, y + 120f, Usable.width, 40f, 22, Login3D.Dim, false);
                Primary("Btn_CancelDeletion", StringTable.T("compliancemodals.cancel_deletion", "CANCEL DELETION"), y + 170f, 460f, CancelDeletion);
            }
            Primary("Btn_Ok", StringTable.T("compliancemodals.ok", "OK"), y + 290f, 300f, CloseAndNotify);
        }

        /// <summary>CANCEL DELETION: asks the server to cancel (accepted only while the request is pending, inside the grace period). Only the server's yes clears the local request; any other answer shows the one neutral line and changes nothing.</summary>
        private async void CancelDeletion()
        {
            if (_busy) return; _busy = true;
            AccountServerResult r;
            var gw = _gateway as IAccountDeletionGateway;
            try { r = gw != null ? await gw.CancelDeletionAsync(PlayerPrefs.GetString(PrefRequestId, string.Empty)) : AccountServerResult.Offline(); } catch (Exception) { r = AccountServerResult.Offline(); }
            _busy = false;
            if (this == null) return;
            if (AccountServerCopy.IsAccepted(r) && string.Equals(r.state, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                PlayerPrefs.DeleteKey(PrefRequestId); PlayerPrefs.DeleteKey(PrefGraceEndMs); PlayerPrefs.Save();
                Reset();
                float y = Dots(4);
                Login3D.Label(Root, "Cancelled", CancelledCopy, Usable.x, y + 20f, Usable.width, 100f, 28, Login3D.Ivory, false);
                Primary("Btn_Ok", StringTable.T("compliancemodals.ok", "OK"), y + 290f, 300f, CloseAndNotify);
            }
            else Pending(AccountServerCopy.Neutral);      // stays on the pending view: TRY AGAIN there would re-request the deletion
        }

        private void Result(bool ok, string message)
        {
            Reset();
            float y = Dots(4);
            Login3D.Label(Root, "Result", ok ? RequestedCopy : message, Usable.x, y + 20f, Usable.width, 110f, 28, ok ? Login3D.Ivory : Login3D.Red, false);
            if (ok) Login3D.Label(Root, "Next", PendingCopy, Usable.x, y + 140f, Usable.width, 64f, 22, Login3D.Dim, false);
            if (ok && AccountCompliancePolicy.GraceActive) Login3D.Label(Root, "GraceDate", GraceDateCopy(StoredGraceEndMs()), Usable.x, y + 210f, Usable.width, 40f, 22, Login3D.Dim, false);
            Primary("Btn_Ok", StringTable.T("compliancemodals.ok", "OK"), y + 290f, 300f, CloseAndNotify);
            if (!ok) TextAction("Btn_Retry", StringTable.T("compliancemodals.try_again", "TRY AGAIN"), Usable.x + Usable.width * 0.5f, y + 400f, 260f, Confirm);
        }

        private void CloseAndNotify() { Action c = _onClose; Close(); c?.Invoke(); }
    }

    /// <summary>COMPLIANCE-3: "Download my data". Request, then Received (with the request id), and Ready only if the server says so (the BE contract has no status or download call yet).</summary>
    public sealed class DataExportPresenter : StepModalBase
    {
        public const string CanvasName = "DataExportCanvas";
        public static string TitleCopy => StringTable.T("compliancemodals.download_my_data", "DOWNLOAD MY DATA");
        public static string BodyCopy => StringTable.T("compliancemodals.ask_for_a_copy_of_the_data_we_hold_a", "Ask for a copy of the data we hold about your account. We will tell you when it is ready.");
        public static string ReceivedCopy => StringTable.T("compliancemodals.request_received", "Request received.");
        public static string ReadyCopy => StringTable.T("compliancemodals.your_data_is_ready", "Your data is ready.");

        private IAccountServerGateway _gateway;
        private Action _onClose;
        private bool _busy;

        public static DataExportPresenter Show(GameObject host, IAccountServerGateway gateway, Action onClose)
        {
            var p = host.AddComponent<DataExportPresenter>();
            p._gateway = gateway; p._onClose = onClose;
            p.Begin(CanvasName, LoginModalBase.SceneHeroCloak);
            p.Request();
            return p;
        }

        public void ShowStepForTests(int step) { if (step == 1) Request(); else if (step == 2) Done(false, "EX-1234", null); else if (step == 3) Done(true, "EX-1234", null); else Done(false, null, AccountServerCopy.Neutral); }

        private void Request()
        {
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Body", BodyCopy, Usable.x, y + 10f, Usable.width, 130f, 24, Login3D.Ivory, false);
            Primary("Btn_Request", StringTable.T("compliancemodals.request_my_data", "REQUEST MY DATA"), y + 200f, 480f, DoRequest);
            TextAction("Btn_Close", StringTable.T("compliancemodals.close", "CLOSE"), Usable.x + Usable.width * 0.5f, y + 330f, 200f, CloseAndNotify);
        }

        private async void DoRequest()
        {
            if (_busy) return; _busy = true;
            AccountServerResult r;
            string requestId = MyriadOfDragons.Realm.RealmRequestIds.Intent("account-export");      // the same id until the export is ready, so a retry asks about the same job
            try { r = await _gateway.RequestExportAsync(requestId); } catch (Exception) { r = AccountServerResult.Offline(); }
            _busy = false;
            if (this == null) return;
            if (AccountServerCopy.IsAccepted(r))
            {
                bool ready = AccountServerCopy.IsExportReady(r);
                if (ready) MyriadOfDragons.Realm.RealmRequestIds.Done("account-export");
                else if (AccountServerCopy.IsPending(r)) { Done(false, r.exportRequestId, null, null, true); return; }
                string saved = ready && !string.IsNullOrEmpty(r.exportJson) ? DataExportFiles.Save(r.exportJson, r.exportRequestId ?? r.requestId) : null;
                _json = saved != null ? r.exportJson : null;
                Done(ready, r.exportRequestId, null, saved);
            }
            else Done(false, null, string.Equals(r?.errorCode, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? OfflineRetryState.Line : AccountServerCopy.Neutral);      // offline: the neutral retry line, then TRY AGAIN
        }

        private string _json;

        public static string PendingCopy => StringTable.T("compliancemodals.export_pending", "Your data export is being prepared. This can take a few minutes.");
        public static string CheckAgainCopy => StringTable.T("compliancemodals.check_again", "CHECK AGAIN");

        private void Done(bool ready, string requestId, string failure, string savedPath = null, bool pending = false)
        {
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Result", failure ?? (pending ? PendingCopy : ready ? ReadyCopy : ReceivedCopy), Usable.x, y + 20f, Usable.width, 90f, 28, failure != null ? Login3D.Red : Login3D.Ivory, false);
            if (failure == null && !string.IsNullOrEmpty(requestId)) Login3D.Label(Root, "Reference", StringTable.F("compliancemodals.reference", "Reference: {0}", requestId), Usable.x, y + 120f, Usable.width, 40f, 22, Login3D.Dim, false);
            if (savedPath != null)
            {
                Login3D.Label(Root, "Saved", StringTable.F("compliancemodals.saved_as", "Saved as {0}", System.IO.Path.GetFileName(savedPath)), Usable.x, y + 165f, Usable.width, 40f, 22, Login3D.Dim, false);
                TextAction("Btn_Copy", StringTable.T("compliancemodals.copy_to_share", "COPY TO SHARE"), Usable.x + Usable.width * 0.5f, y + 230f, 360f, () => { if (_json != null) GUIUtility.systemCopyBuffer = _json; });
            }
            Primary("Btn_Ok", StringTable.T("compliancemodals.ok", "OK"), y + 290f, 300f, CloseAndNotify);
            if (failure != null) TextAction("Btn_Retry", StringTable.T("compliancemodals.try_again", "TRY AGAIN"), Usable.x + Usable.width * 0.5f, y + 400f, 260f, Request);
            else if (pending) TextAction("Btn_Retry", CheckAgainCopy, Usable.x + Usable.width * 0.5f, y + 400f, 260f, DoRequest);      // the job may still be running: ask again about the same request
        }

        private void CloseAndNotify() { Action c = _onClose; Close(); c?.Invoke(); }
    }

    /// <summary>COMPLIANCE-4: Legal and About. Rows come from settings_links.json; an empty or non-http(s) link is NOT drawn (never a dead button). Always present: Privacy choices (opens the consent Manage view) and
    /// Download my data. About lists the product, version, build and the region used for consent.</summary>
    public sealed class LegalAboutPresenter : StepModalBase
    {
        public const string CanvasName = "LegalAboutCanvas";
        public static string TitleCopy => StringTable.T("compliancemodals.legal_and_about", "LEGAL AND ABOUT");

        public static string AboutLine() => Application.productName + "  " + Application.version;
        public static string BuildLine() => StringTable.F("compliancemodals.build", "Build {0}", (string.IsNullOrEmpty(Application.buildGUID) ? "local" : Application.buildGUID.Substring(0, Math.Min(8, Application.buildGUID.Length))));

        public static LegalAboutPresenter Show(GameObject host, Action onClose)
        {
            var p = host.AddComponent<LegalAboutPresenter>();
            p.Begin(CanvasName, LoginModalBase.SceneHeroSunrise);
            p.Build(host, onClose);
            return p;
        }

        private void Build(GameObject host, Action onClose)
        {
            float y = Title(TitleCopy) - 20f;
            foreach (SettingsLinks.Link l in SettingsLinks.Available())
            {
                string url = l.Url;
                TextAction("Btn_" + l.Label.Replace(" ", ""), l.Label, Usable.x + Usable.width * 0.5f, y, 460f, () => MyriadOfDragons.Metagame.ExternalLink.Open(url));
                y += 46f;
            }
            TextAction("Btn_PrivacyChoices", StringTable.T("compliancemodals.privacy_choices", "PRIVACY CHOICES"), Usable.x + Usable.width * 0.5f, y, 460f, () => { Close(); ConsentPresenter.Show(host, onClose, true); });
            y += 46f;
            TextAction("Btn_DownloadData", StringTable.T("compliancemodals.download_my_data", "DOWNLOAD MY DATA"), Usable.x + Usable.width * 0.5f, y, 460f, () => { Close(); DataExportPresenter.Show(host, MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled ? new MyriadOfDragons.Account.FakeAccountDeletionGateway() : new UnityAccountServerGateway(), onClose); });
            y += 56f;
            GameObject viewport = new GameObject("AboutCreditsViewport", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            viewport.transform.SetParent(Root, false);
            RectTransform vr = (RectTransform)viewport.transform;
            vr.anchorMin = vr.anchorMax = new Vector2(0.5f, 1f); vr.pivot = new Vector2(0.5f, 1f);
            vr.anchoredPosition = new Vector2(0f, -y); vr.sizeDelta = new Vector2(Usable.width, 360f);
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.12f); viewport.GetComponent<Mask>().showMaskGraphic = false;
            GameObject content = new GameObject("Content", typeof(RectTransform)); content.transform.SetParent(viewport.transform, false);
            RectTransform cr = (RectTransform)content.transform; cr.anchorMin = new Vector2(0f, 1f); cr.anchorMax = new Vector2(1f, 1f); cr.pivot = new Vector2(0.5f, 1f); cr.sizeDelta = new Vector2(0f, 560f);
            ScrollRect scroll = viewport.GetComponent<ScrollRect>(); scroll.viewport = vr; scroll.content = cr; scroll.vertical = true; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            Text about = Login3D.Label(content.transform, "AboutCredits", AboutCreditsCopy.Build(Application.productName, Application.version, LoadThirdPartyNotices()), 18f, 12f, Usable.width - 36f, 536f, 22, Login3D.Dim, false);
            about.alignment = TextAnchor.UpperLeft; about.horizontalOverflow = HorizontalWrapMode.Wrap; about.verticalOverflow = VerticalWrapMode.Overflow;
            TextAction("Btn_Close", StringTable.T("compliancemodals.close", "CLOSE"), Usable.x + Usable.width * 0.5f, y + 382f, 200f, () => { Close(); onClose?.Invoke(); });
        }

        private static string LoadThirdPartyNotices()
        {
            TextAsset asset = Resources.Load<TextAsset>("Config/third_party_notices");
            return asset != null ? asset.text : StringTable.T("about.third_party_default", "Unity engine and open-licence font notices are included with this build. Character animations from Adobe Mixamo, used under the Adobe Mixamo terms.");
        }
    }
}
