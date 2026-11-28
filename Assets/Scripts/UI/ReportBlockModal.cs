using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-54 (UX85_ReportBlockModal, D100): the report / block modal opened from a chat message. The five reasons are the ones on the approved painting; the block toggle
    /// names the sender. SUBMIT STAYS FAIL-CLOSED: no report or block service is deployed (BE-10 designs the contract), so REPORT never claims anything was sent. DEMO build:
    /// labelled DEMO, no real effect. Real build: "not available yet" plus the support contact when one is configured (SettingsLinks "SUPPORT").</summary>
    public sealed class ReportBlockModal : MonoBehaviour
    {
        public static string DemoCopy => StringTable.T("reportblockmodal.your_report_was_received", "Your report was received.");
        public static string UnavailableCopy => StringTable.T("reportblockmodal.we_couldn_t_send_your_report_right_n", "We couldn't send your report right now. Please try again later.");
        public static string BlockToggleCopy => StringTable.T("reportblockmodal.block_this_account", "Block this account");
        public static string BlockedCopy => StringTable.T("reportblockmodal.player_blocked", "Player blocked");
        public static string NothingBlockedCopy => StringTable.T("reportblockmodal.we_couldn_t_block_this_player_right", "We couldn't block this player right now. Please try again later.");
        public static string DemoNothingBlockedCopy => StringTable.T("reportblockmodal.player_blocked", "Player blocked");
        public static readonly string[] Reasons = { "Harassment or bullying", "Hate speech", "Spam", "Inappropriate content", "Other" };

        private GameObject _canvasObj;
        private int _reason = -1;
        private bool _block;
        private readonly List<Image> _radios = new List<Image>();
        private Image _toggleFill;
        private Button _report;
        private Text _status;
        private string _alias;
        private string _targetAccountId;
        private MyriadOfDragons.Social.ISocialSafetyGateway _blockGateway;

        public int SelectedReasonForTests => _reason;
        public void SelectReasonForTests(int index) => Select(index);

        public static ReportBlockModal Show(GameObject host, string senderAlias, string messageText = null, string timeLabel = null,
            string targetAccountId = null, MyriadOfDragons.Social.ISocialSafetyGateway blockGateway = null)
        {
            var m = host.AddComponent<ReportBlockModal>();
            m._alias = string.IsNullOrEmpty(senderAlias) ? StringTable.T("reportblockmodal.this_player", "this player") : senderAlias;
            m._targetAccountId = targetAccountId;
            m._blockGateway = blockGateway;
            m.Build(messageText, timeLabel);
            return m;
        }

        private void Build(string messageText, string timeLabel)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("ReportBlockCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 170;
            CinzelScreenSkin.Attach(_canvasObj);
            Image dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.78f);

            // CR-211 (9) / UX85_ReportBlockModal on the LoginOnboarding3DV1 kit
            Transform r = _canvasObj.transform;
            const float fx = 440f, fy = 40f, fw = 1040f, fh = 1000f;
            Login3D.Frame(r, "ReportPanel", fx, fy, fw, fh);
            Rect c = Login3D.Usable(fx, fy, fw, fh);
            Login3D.Label(r, "Title", StringTable.T("reportblockmodal.report_block", "REPORT & BLOCK"), c.x, c.y, c.width, 46f, 32, Login3D.Gold, true);
            Login3D.Rule(r, "TitleRule", c.x + c.width * 0.3f, c.y + 48f, c.width * 0.4f);
            MicroIcons.AddTo(_canvasObj.transform, "ReportIcon", MicroIcon.Report, 44f, new Vector2(c.xMax - 40f, -(c.y + 2f)), new Vector2(0f, 1f));

            // the reported message: sender, text, time (real data from the message)
            Login3D.Label(r, "Alias", _alias, c.x + 8f, c.y + 56f, c.width - 16f, 32f, 24, Login3D.Ivory, true, TextAnchor.MiddleLeft);
            Text msg = Login3D.Label(r, "Message", messageText ?? string.Empty, c.x + 8f, c.y + 88f, c.width - 16f, 48f, 22, Login3D.Ivory, false, TextAnchor.UpperLeft);
            msg.verticalOverflow = VerticalWrapMode.Truncate;
            if (!string.IsNullOrEmpty(timeLabel)) Login3D.Label(r, "Time", timeLabel, c.x + 8f, c.y + 136f, c.width - 16f, 26f, 22, Login3D.Dim, false, TextAnchor.MiddleLeft);

            Login3D.Label(r, "ReasonHeading", StringTable.T("reportblockmodal.report_reason", "Report reason"), c.x + 8f, c.y + 162f, c.width - 16f, 28f, 22, Login3D.Gold, true, TextAnchor.MiddleLeft);
            for (int i = 0; i < Reasons.Length; i++)
            {
                int index = i;
                float y = c.y + 192f + i * 36f;
                Button rb = Guild3D.PieceButton(r, "Reason_" + i, Login3D.Kit, "Checkbox_Off", c.x + 8f, y, c.width - 16f, 34f, () => Select(index)); UiHitArea keeper = UiHitArea.Ensure(rb).GetComponent<UiHitArea>(); if (keeper != null) { keeper.Min = 36f; keeper.Apply(); }      // BTNFIX: the reason rows are 36 px apart; the default 88 px hit area made each row overlap the next one, so a tap on the centre of reason 1 chose reason 2
                Image box = rb.GetComponent<Image>();
                box.sprite = null; box.color = new Color(1f, 1f, 1f, 0.004f); box.type = Image.Type.Simple;
                Image mark = Guild3D.Piece(rb.transform, "Radio", Login3D.Kit, "Checkbox_Off", 0f, 0f, 34f, 34f);
                _radios.Add(mark);
                Login3D.Label(rb.transform, "Text", Reasons[i], 46f, 0f, c.width - 68f, 34f, 22, Login3D.Ivory, false, TextAnchor.MiddleLeft);
            }

            // block toggle, named for the sender
            float by = c.y + 192f + Reasons.Length * 36f + 4f;
            Login3D.Label(r, "BlockLabel", BlockToggleCopy, c.x + 8f, by, c.width - 140f, 28f, 22, Login3D.Ivory, false, TextAnchor.MiddleLeft);
            Button tb = Guild3D.PieceButton(r, "BlockToggle", "Settings3DV1", "Toggle_Off", c.xMax - 104f, by + 4f, 90f, 43f, () => { _block = !_block; RefreshToggle(); if (_block) AttemptBlock(); });
            UiHitArea.Ensure(tb);
            _toggleFill = tb.GetComponent<Image>();
            RefreshToggle();

            _status = Login3D.Label(r, "Status", string.Empty, c.x, by + 56f, c.width, 26f, 22, Login3D.Red, false);
            Login3D.Primary(r, "Btn_Cancel", StringTable.T("reportblockmodal.cancel", "CANCEL"), c.x + 8f, c.y + 474f, 236f, Close);
            _report = Login3D.Primary(r, "Btn_Report", StringTable.T("reportblockmodal.report", "REPORT"), c.xMax - 244f, c.y + 474f, 236f, Submit, false);
            _report.GetComponent<Image>().color = new Color(1f, 0.55f, 0.5f, 1f);
        }

        private void Select(int index)
        {
            _reason = index;
            for (int i = 0; i < _radios.Count; i++) _radios[i].sprite = Guild3D.Get(Login3D.Kit, i == index ? "Checkbox_On" : "Checkbox_Off");
            Login3D.SetEnabled(_report, true);
        }

        /// <summary>The Block toggle calls the existing block gateway when this modal was given one and the account id; otherwise it says plainly that nothing was
        /// blocked and switches back off (it never claims a block that did not happen).</summary>
        private async void AttemptBlock()
        {
            if (_status == null) return;
            MyriadOfDragons.Social.ISocialSafetyGateway g = Gateway(out string id);
            if (g == null || string.IsNullOrEmpty(id)) { _status.text = NothingBlockedCopy; _block = false; RefreshToggle(); return; }
            try
            {
                await g.BlockAccountAsync(id, System.Threading.CancellationToken.None);
                if (_status != null) _status.text = BlockedCopy;
            }
            catch (System.Exception)
            {
                if (_status == null) return;
                _status.text = NothingBlockedCopy; _block = false; RefreshToggle();
            }
        }

        /// <summary>The gateway for this modal: the one passed in, else the review build's in-memory gateway (it blocks and reports without a network), else the real SocialSafety gateway.</summary>
        private MyriadOfDragons.Social.ISocialSafetyGateway Gateway(out string targetId)
        {
            targetId = _targetAccountId;
            if (_blockGateway != null) return _blockGateway;
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) { _blockGateway = MyriadOfDragons.Social.SafetyServices.Social(); if (string.IsNullOrEmpty(targetId)) targetId = _alias; return _blockGateway; }
            return MyriadOfDragons.Social.SafetyServices.Social();      // MT-24: the Realm service's Safety endpoints (ISafetyGateway)
        }

        private void RefreshToggle()
        {
            if (_toggleFill == null) return;
            _toggleFill.sprite = Guild3D.Get("Settings3DV1", _block ? "Toggle_On" : "Toggle_Off"); _toggleFill.color = Color.white;
        }

        /// <summary>Fail closed: nothing is sent. The status line says so (DEMO labelled), and a real build offers the support contact.</summary>
        public static string SentCopy => StringTable.T("reportblockmodal.report_sent", "Report sent");

        /// <summary>CR-252: REPORT calls the SocialSafety gateway's SubmitReport. The demo build confirms "Report sent" locally (no network); a real build confirms only when the gateway accepts, and otherwise stays fail-closed.</summary>
        private async void Submit()
        {
            if (_reason < 0 || _status == null) return;
            MyriadOfDragons.Social.ISocialSafetyGateway g = Gateway(out string id);
            if (g == null || string.IsNullOrEmpty(id)) { _status.text = UnavailableCopy; return; }
            try
            {
                await g.SubmitReportAsync(id, Reasons[_reason], null, System.Threading.CancellationToken.None);
                if (_status != null) _status.text = SentCopy;
            }
            catch (System.Exception) { if (_status != null) _status.text = UnavailableCopy; }
        }

        private void Close()
        {
            if (_canvasObj != null) { _canvasObj.SetActive(false); if (Application.isPlaying) Destroy(_canvasObj); else DestroyImmediate(_canvasObj); _canvasObj = null; }
            Destroy(this);
        }
    }
}
