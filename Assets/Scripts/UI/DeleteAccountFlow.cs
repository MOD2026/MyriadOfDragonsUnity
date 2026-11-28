using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-54 (UX85_DeleteAccountFlow, D90, D100): the four-step Delete Account flow, one step at a time: 1 ACCOUNT DELETION (warning), 2 CONFIRM DELETION (type the phrase and
    /// tick the box), 3 DELETION REQUESTED, 4 DELETION IN PROGRESS. Nothing is requested unless a server exists: the endpoint (BE-09) is not deployed, so a REAL build stops at step 2
    /// with "not available yet" and the support contact, and never shows steps 3 or 4 (it must not claim a request or progress). A DEMO build runs all four, labelled DEMO, with no
    /// real effect. Wording is functional and awaits ST-17; the doc's open decisions (retained records, timing, sign-in during deletion) are not asserted.</summary>
    public sealed class DeleteAccountFlow : MonoBehaviour
    {
        public static string ConfirmPhrase => StringTable.T("deleteaccountflow.delete_my_account", "DELETE MY ACCOUNT");
        public static string UnavailableCopy => StringTable.T("deleteaccountflow.we_couldn_t_process_this_right_now_p", "We couldn't process this right now. Please try again later.");
        // ST-17 (docs/UI_COPY_D100, with the CC12 corrections): the data lines are SOURCED from docs/ACCOUNT_DELETION_AND_DATA; the purchases line and the sign-in lines are dropped.
        public static readonly string[] DeletedData =
        {
            StringTable.T("deleteaccountflow.profile_and_progression_records", "Profile and progression records"),
            StringTable.T("deleteaccountflow.settings_and_gameplay_state", "Settings and gameplay state"),
            StringTable.T("deleteaccountflow.cloud_save_records_and_feature_recor", "Cloud Save records and feature records"),
            StringTable.T("deleteaccountflow.chat_friends_mail_and_frontier_recor", "Chat, Friends, Mail, and Frontier records"),
        };
        public static string RetainedCopy => StringTable.T("deleteaccountflow.payment_security_moderation_or_legal", "Payment, security, moderation, or legal records may remain.");
        public static string RequestedCopy => StringTable.T("deleteaccountflow.deletion_request_received", "Deletion request received.");
        public static string InProgressCopy => StringTable.T("deleteaccountflow.deletion_is_in_progress", "Deletion is in progress.");
        public static string ReviewReceivedCopy => StringTable.T("deleteaccountflow.your_deletion_request_was_received_y", "Your deletion request was received. Player rows are purged after the 30-day grace period. You can cancel during that period.");
        public static string GracePolicyCopy => StringTable.T("deleteaccountflow.account_data_is_kept_while_the_accou", "Account data is kept while the account exists. After the 30-day grace period, player rows are purged.");

        private GameObject _canvasObj;
        private GameObject _card;
        private InputField _input;
                private System.Action _onClose;
        private Button _request;
        private Text _status;

        public int StepForTests { get; private set; }

        // MT-47: request, status with the grace end date, cancel: all through IAccountDeletionGateway (AccountDeletionRequest / Status / Cancel)
        public static MyriadOfDragons.Account.IAccountDeletionGateway GatewayOverride;
        private static MyriadOfDragons.Account.FakeAccountDeletionGateway _review;
        private static MyriadOfDragons.Account.IAccountDeletionGateway Gw => GatewayOverride ?? (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled ? (_review ?? (_review = new MyriadOfDragons.Account.FakeAccountDeletionGateway())) : new MyriadOfDragons.Account.UnityAccountServerGateway());
        private string _requestId;
        private long _graceEndMs;
        private bool _busy;
        private Text _graceText, _stateText;
        public string GraceLineForTests => _graceText != null ? _graceText.text : null;
        public string StatusLineForTests => _status != null ? _status.text : null;
        public static string CancelDeletionCopy => StringTable.T("deleteaccountflow.cancel_deletion", "CANCEL DELETION");
        private string GraceLine() => MyriadOfDragons.UI.AccountDeletionPresenter.GraceDateCopy(_graceEndMs);

        public static DeleteAccountFlow Show(GameObject host, System.Action onClose)
        {
            var f = host.AddComponent<DeleteAccountFlow>();
            f._onClose = onClose;
            f.Build();
            return f;
        }

        /// <summary>True when the typed phrase is exactly the confirmation phrase.</summary>
        public static bool CanRequest(string typed) => typed == ConfirmPhrase;

        private void Build()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("DeleteAccountCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 180;
            CinzelScreenSkin.Attach(_canvasObj);
            Image bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.rectTransform);
            bg.color = new Color(0.04f, 0.04f, 0.06f, 0.97f);
            T(_canvasObj.transform, "Heading", StringTable.T("deleteaccountflow.settings", "SETTINGS"), new Vector4(560f, 40f, 800f, 70f), 44, true, TextAnchor.MiddleCenter).gameObject.SetActive(false);      // CR-211 (9): the frame crest sits there
            T(_canvasObj.transform, "SubHeading", StringTable.T("deleteaccountflow.delete_account", "DELETE ACCOUNT"), new Vector4(560f, 112f, 800f, 50f), 30, true, TextAnchor.MiddleCenter).gameObject.SetActive(false);
            ShowStep(1);
        }

        private bool _ack;

        /// <summary>CR-211 (9): UX85 on the LoginOnboarding3DV1 kit, one step at a time: 1 ACCOUNT DELETION (what goes, the warning), 2 CONFIRM DELETION (phrase and the ticked box), 3 DELETION REQUESTED,
        /// 4 DELETION IN PROGRESS (3 and 4 only in a DEMO build, as before).</summary>
        private void ShowStep(int step)
        {
            StepForTests = step; _ack = false;
            if (_card != null) { if (Application.isPlaying) Destroy(_card); else DestroyImmediate(_card); }
            _card = new GameObject("StepCard", typeof(RectTransform));
            _card.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)_card.transform);
            Transform r = _card.transform;
            // CR-295: the four GUI-5 Delete_Step cards (LoginOnboarding3DV1): the title in the title band, the copy on the parchment body well, the step dots in the bottom band, the actions under the card
            string[] titles = { StringTable.T("deleteaccountflow.account_deletion", "ACCOUNT DELETION"), StringTable.T("deleteaccountflow.confirm_deletion", "CONFIRM DELETION"), StringTable.T("deleteaccountflow.request_received", "REQUEST RECEIVED"), StringTable.T("deleteaccountflow.in_progress", "DELETION IN PROGRESS") };
            string piece = "Delete_Step" + Mathf.Clamp(step, 1, 4) + "_Card";
            Sprite cardSprite = Guild3D.Get("LoginOnboarding3DV1", piece);
            float fh = 860f, fw = cardSprite != null ? fh * cardSprite.rect.width / cardSprite.rect.height : 540f, fx = (1920f - fw) * 0.5f, fy = 60f;      // R4: 860 px tall (was 700): a bigger parchment so the copy and the two buttons fit at 16+ px
            Guild3D.Piece(r, "CardPanel", "LoginOnboarding3DV1", piece, fx, fy, fw, fh);
            const string Fl = "UI/plate_text_fields_loginonboarding3dv1";
            PlateField tb = PlateTextField.Load(piece, "title_band", Fl), bw = PlateTextField.Load(piece, "body_well", Fl), bb = PlateTextField.Load(piece, "bottom_band", Fl);
            Rect T(PlateField f) => new Rect(fx + f.x0 * fw, fy + f.y0 * fh, (f.x1 - f.x0) * fw, (f.y1 - f.y0) * fh);
            Rect title = T(tb), body = T(bw), band = T(bb);
            Color ink = new Color(0.17f, 0.10f, 0.05f), warn = new Color(0.62f, 0.10f, 0.08f);
            Text tt = Login3D.Label(r, "StepTitle", titles[step - 1], title.x, title.y, title.width, title.height, 28, Login3D.Gold, true); tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 20; tt.resizeTextMaxSize = 28;
            ComplianceKit.StepDots(r, step, band.center.x, band.y + 2f, Mathf.Min(band.width, 200f));
            _status = null; _request = null; _input = null;
            float by = band.yMax + 18f;      // actions remain inside the card's lower action band
            Text Body(string name, string text, float y, float h, int size, Color col, bool bold = false, TextAnchor an = TextAnchor.UpperCenter) { Text x = Login3D.Label(r, name, text, body.x + 6f, body.y + y, body.width - 12f, h, size, col, bold, an); x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Overflow; return x; }

            switch (step)
            {
                case 1:
                    {      // R4: shorter copy at 16-20 px (the long list shrank to 10 px) and the two actions INSIDE the card, at the foot of the parchment
                        string all = StringTable.T("deleteaccountflow.this_will_permanently_delete_your_ac", "This will permanently delete your account and all associated data.") + "\n\n" + string.Join(", ", DeletedData) + ".\n\n" + RetainedCopy;
                        Text blk = Body("Copy", all, 4f, body.height * 0.56f, 16, ink); blk.verticalOverflow = VerticalWrapMode.Truncate; blk.resizeTextForBestFit = false; blk.fontSize = 16;
                        Text warnT = Body("Warning", StringTable.T("deleteaccountflow.this_action_cannot_be_undone", "This action cannot be undone."), body.height * 0.55f, body.height * 0.08f, 20, warn, true); warnT.resizeTextForBestFit = false; warnT.fontSize = 17;
                        float bw1 = Mathf.Min(300f, body.width - 40f), bx1 = body.center.x - bw1 * 0.5f;
                        Login3D.Primary(r, "Btn_CONTINUE", StringTable.T("deleteaccountflow.continue", "CONTINUE"), bx1, body.yMax - 136f, bw1, () => ShowStep(2));
                        Login3D.Primary(r, "Btn_Cancel", StringTable.T("deleteaccountflow.cancel", "CANCEL"), bx1, body.yMax - 70f, bw1, Close);
                    }
                    break;
                case 2:
                    Body("Intro", StringTable.T("deleteaccountflow.to_confirm_type_the_phrase_below_exa", "To confirm, type the phrase below exactly as shown."), 4f, 60f, 20, ink);
                    Body("Phrase", ConfirmPhrase, 98f, 44f, 28, warn, true);
                    _input = Login3D.Field(r, "PhraseField", StringTable.T("deleteaccountflow.type_the_phrase_here", "Type the phrase here"), body.x + 20f, body.y + 160f, body.width - 40f, ConfirmPhrase.Length);
                    _input.onValueChanged.AddListener(_ => RefreshRequest());
                    _status = Body("Status", string.Empty, 300f, 60f, 22, warn);
                    Login3D.Checkbox(r, "Ack", StringTable.T("deleteaccountflow.i_understand_this_action_is_permanen", "I understand this action is permanent and cannot be undone."), fx - 80f, by - 4f, fw + 160f, false, on => { _ack = on; RefreshRequest(); });
                    _request = Login3D.Primary(r, "Btn_CONTINUE", StringTable.T("deleteaccountflow.request_deletion", "REQUEST DELETION"), 1920f * 0.5f - 370f, by + 52f, 360f, SubmitRequest, false); foreach (Text rl in _request.GetComponentsInChildren<Text>(true)) { rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 18; rl.resizeTextMaxSize = 24; rl.horizontalOverflow = HorizontalWrapMode.Overflow; rl.verticalOverflow = VerticalWrapMode.Truncate; }
                    Login3D.Primary(r, "Btn_Cancel", StringTable.T("deleteaccountflow.cancel", "CANCEL"), 1920f * 0.5f + 10f, by + 52f, 360f, Close);
                    break;
                case 3:
                    Body("Requested", ReviewReceivedCopy + "\n\n" + GracePolicyCopy, 4f, 132f, 22, ink).resizeTextForBestFit = true;
                    _graceText = Body("Grace", GraceLine(), 144f, 40f, 22, ink);
                    // Grace occupies body.y+150..192; keep the action at body.y+248 (56px below its end).
                    Login3D.Primary(r, "Btn_CONTINUE", StringTable.T("deleteaccountflow.continue", "CONTINUE"), 1920f * 0.5f - 160f, body.y + 248f, 320f, () => ShowStep(4));
                    break;
                default:
                    Body("InProgress", InProgressCopy + "\n\n" + GracePolicyCopy, 4f, 132f, 22, ink).resizeTextForBestFit = true;
                    _graceText = Body("Grace", GraceLine(), 144f, 40f, 22, ink);
                    if (string.IsNullOrEmpty(_graceText.text)) _graceText.gameObject.SetActive(false);
                    _status = Body("Status", string.Empty, 198f, 48f, 20, warn);
                    // Keep both status actions below the grace-date band; never let CANCEL share its row.
                    Login3D.Primary(r, "Btn_CancelDeletion", CancelDeletionCopy, 1920f * 0.5f - 200f, body.y + 248f, 400f, CancelDeletion);
                    _ = RefreshStatus();
                    Login3D.Primary(r, "Btn_CONTINUE", StringTable.T("deleteaccountflow.back_to_settings", "BACK TO SETTINGS"), 1920f * 0.5f - 200f, body.y + 344f, 400f, Close);
                    break;
            }
        }

        /// <summary>EditMode seam: jump to a step (the capture shows all four).</summary>
        public void ShowStepForTests(int step) => ShowStep(step);

        private void RefreshRequest() { if (_request != null) Login3D.SetEnabled(_request, _ack && CanRequest(_input != null ? _input.text : string.Empty)); }

        private async void SubmitRequest()
        {
            if (!_ack || _busy || !CanRequest(_input != null ? _input.text : string.Empty)) return;
            _busy = true;
            if (_status != null) _status.text = string.Empty;
            string id = MyriadOfDragons.Realm.RealmRequestIds.Intent("delete-account");      // the same id on a retry, so the server replays
            MyriadOfDragons.Account.AccountServerResult r;
            try { r = await Gw.RequestDeletionAsync(id, 0); } catch (System.Exception) { r = MyriadOfDragons.Account.AccountServerResult.Offline(); }
            _busy = false;
            if (this == null || _canvasObj == null) return;
            if (MyriadOfDragons.Account.AccountServerCopy.IsAccepted(r))
            {
                MyriadOfDragons.Realm.RealmRequestIds.Done("delete-account");
                _requestId = string.IsNullOrEmpty(r.requestId) ? id : r.requestId;
                _graceEndMs = MyriadOfDragons.UI.AccountDeletionPresenter.GraceEndMs(r, System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                ShowStep(3);
            }
            else if (_status != null) _status.text = string.Equals(r != null ? r.errorCode : null, "OFFLINE", System.StringComparison.OrdinalIgnoreCase) ? OfflineRetryState.Line : MyriadOfDragons.Account.AccountServerCopy.Neutral;
        }

        /// <summary>Step 4: asks the server for the request's state and shows its grace end date (the server's, never the device clock's).</summary>
        private async System.Threading.Tasks.Task RefreshStatus()
        {
            MyriadOfDragons.Account.AccountServerResult s;
            try { s = await Gw.GetDeletionStatusAsync(_requestId); } catch (System.Exception) { s = MyriadOfDragons.Account.AccountServerResult.Offline(); }
            if (this == null || _canvasObj == null || _graceText == null) return;
            if (MyriadOfDragons.Account.AccountServerCopy.IsAccepted(s) && s.graceEndsUtcMs > 0) { _graceEndMs = s.graceEndsUtcMs; _graceText.text = GraceLine(); _graceText.gameObject.SetActive(true); }
            if (_status != null && s != null && string.Equals(s.state, "Cancelled", System.StringComparison.OrdinalIgnoreCase)) _status.text = MyriadOfDragons.UI.AccountDeletionPresenter.CancelledCopy;
        }

        /// <summary>Cancel inside the grace period: AccountDeletionCancel. A refusal or an offline answer shows one neutral line and changes nothing.</summary>
        private async void CancelDeletion()
        {
            if (_busy) return;
            _busy = true;
            MyriadOfDragons.Account.AccountServerResult r;
            try { r = await Gw.CancelDeletionAsync(_requestId); } catch (System.Exception) { r = MyriadOfDragons.Account.AccountServerResult.Offline(); }
            _busy = false;
            if (this == null || _canvasObj == null || _status == null) return;
            if (MyriadOfDragons.Account.AccountServerCopy.IsAccepted(r) && string.Equals(r.state, "Cancelled", System.StringComparison.OrdinalIgnoreCase)) _status.text = MyriadOfDragons.UI.AccountDeletionPresenter.CancelledCopy;
            else _status.text = string.Equals(r != null ? r.errorCode : null, "OFFLINE", System.StringComparison.OrdinalIgnoreCase) ? OfflineRetryState.Line : MyriadOfDragons.Account.AccountServerCopy.Neutral;
        }

        /// <summary>EditMode seams: type the phrase, tick the box and request; go on to step 4; cancel.</summary>
        public void RequestForTests() { _ack = true; if (_input != null) _input.text = ConfirmPhrase; SubmitRequest(); }
        public void ContinueForTests() => ShowStep(4);
        public void CancelDeletionForTests() => CancelDeletion();

        private InputField Field(Transform parent, Vector4 box)
        {
            GameObject go = new GameObject("PhraseField", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>(); img.color = new Color(0.04f, 0.05f, 0.08f, 0.95f);
            Text t = T(go.transform, "Text", string.Empty, Vector4.zero, 28, false, TextAnchor.MiddleCenter);
            UISharedFoundation.StretchFull(t.rectTransform);
            InputField f = go.GetComponent<InputField>(); f.textComponent = t; f.targetGraphic = img; f.characterLimit = ConfirmPhrase.Length;
            return f;
        }

        private static Text T(Transform parent, string name, string text, Vector4 box, int size, bool bold, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            if (box.z > 0f) DeckShellKit.Place((RectTransform)go.transform, box);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : BodyFont.Regular();
            t.text = text; t.fontSize = Mathf.Max(22, size); t.alignment = anchor;
            t.color = new Color(0.93f, 0.9f, 0.8f); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.raycastTarget = false;
            return t;
        }

        private static Button Btn(Transform parent, string label, Vector4 box, UnityEngine.Events.UnityAction onClick, bool danger)
        {
            GameObject b = new GameObject("Btn_" + label.Replace(" ", ""), typeof(RectTransform), typeof(Image), typeof(Button));
            b.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)b.transform, box);
            Image bi = b.GetComponent<Image>();
            DeckShellKit.SkinButton(bi, "Collection_UpgradeButton_Empty", false);
            if (bi.sprite == null) bi.color = danger ? new Color(0.62f, 0.12f, 0.14f, 0.95f) : new Color(0.2f, 0.2f, 0.24f, 0.95f);
            Button btn = b.GetComponent<Button>(); btn.targetGraphic = bi; btn.onClick.AddListener(onClick);
            Text t = T(b.transform, "Text", label, Vector4.zero, 26, true, TextAnchor.MiddleCenter);
            UISharedFoundation.StretchFull(t.rectTransform);
            t.color = new Color(0.12f, 0.08f, 0.02f);
            return btn;
        }

        private void Close()
        {
            System.Action done = _onClose;
            if (_canvasObj != null) { _canvasObj.SetActive(false); if (Application.isPlaying) Destroy(_canvasObj); else DestroyImmediate(_canvasObj); _canvasObj = null; }
            Destroy(this);
            done?.Invoke();
        }
    }
}
