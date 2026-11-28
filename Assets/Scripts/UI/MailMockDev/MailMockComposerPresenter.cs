#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI.MailMockDev
{
    /// <summary>
    /// CC12-MS-MAIL-MOCK-CONTRACT-PROTOTYPE-216 / CC12-MS-UI-GAP-CLOSURE-218 part C.
    ///
    /// DEV/MOCK ONLY UI prototype for a Mail composer/Send surface the real, approved Mail
    /// contract deliberately does not have (player-to-player mail is explicitly out of scope -
    /// see MailContracts.cs). Compiled out of every production/release player build (the #if
    /// above) - this type does not exist outside the Editor or a Development Build, so Send can
    /// never run in a shipped build regardless of how this screen is reached.
    ///
    /// Not wired into any real navigation route - no Home/Social-drawer entry point references
    /// this class. Reached only via OpenStandaloneForInspection (an Editor menu item) or by a
    /// caller a future dev task explicitly adds. Removing this whole MailMockDev folder has zero
    /// effect on the real inbox flow (MailInboxPresenter.cs, SocialBoardShell's real Mail tab).
    ///
    /// Reuses the existing Mail/Social art authority (SocialBoardShell) rather than inventing a
    /// new visual language, and follows the same one-Back-owner-per-screen / modal-local-Close
    /// convention as every other real screen in this codebase: this screen's own header Back is
    /// the only Back owner; the composer overlay it opens has its own, separate Close control that
    /// only dismisses that overlay, never calling the screen's Back.
    /// </summary>
    public sealed class MailMockComposerPresenter : MonoBehaviour
    {
        public const string CanvasName = "MailMockComposerCanvas";
        private const string MockBadgeText = "MOCK / DEV ONLY - not connected to the real Mail backend";

        private GameObject _canvasObj;
        private GameObject _composerOverlayObj;
        private Action _onBack;
        private MailMockService _service;
        private Text _statusText;
        private Text _detailBody;
        private string _selectedMessageId;

        public GameObject CanvasObjectForTests => _canvasObj;
        public GameObject ComposerOverlayForTests => _composerOverlayObj;
        public MailMockService ServiceForTests => _service;

        public void Initialize(Action onBack)
        {
            _onBack = onBack;
            _service = new MailMockService();
            BuildUI();
        }

#if UNITY_EDITOR
        /// <summary>Editor-only inspection entry point - never compiled into a Development Build
        /// player, only into the Editor itself. Spawns a throwaway host GameObject so this can be
        /// opened without any production screen referencing it.</summary>
        [UnityEditor.MenuItem("Myriad/Dev Mocks/Open Mail Composer Mock")]
        private static void OpenStandaloneForInspection()
        {
            var host = new GameObject("MailMockComposerHost");
            var presenter = host.AddComponent<MailMockComposerPresenter>();
            presenter.Initialize(() => UnityEngine.Object.DestroyImmediate(host));
        }
#endif

        private void BuildUI()
        {
            TeardownUI();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 12;

            SocialBoardShell.AddShell(_canvasObj.transform);

            GameObject builtCanvas = _canvasObj;
            Transform header = SocialBoardShell.BuildHeader(_canvasObj.transform, "MailMockHeader", "MAIL (MOCK)",
                MockBadgeText, () =>
                {
                    if (_canvasObj == null || _canvasObj != builtCanvas) return;
                    TeardownUI();
                    _onBack?.Invoke();
                });
            // Player-well copy already carries the mock badge; the dedicated red banner below
            // keeps the label unmissable even if that text is clipped on a narrow viewport.
            Text badge = SocialBoardShell.MakeText(_canvasObj.transform, "MockBadge", MockBadgeText, 20,
                TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f), true);
            badge.raycastTarget = false;
            RectTransform badgeRect = badge.rectTransform;
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(0.5f, 1f);
            badgeRect.offsetMin = new Vector2(0f, 0f);
            badgeRect.offsetMax = new Vector2(0f, 0f);
            badgeRect.anchoredPosition = new Vector2(0f, -128f);
            badgeRect.sizeDelta = new Vector2(0f, 32f);

            BuildMessageList();
            BuildDetail();
            BuildComposeEntry(header);
            Render();
        }

        private readonly System.Collections.Generic.List<Text> _rowSubjects = new System.Collections.Generic.List<Text>();
        private readonly System.Collections.Generic.List<Button> _rowButtons = new System.Collections.Generic.List<Button>();

        private void BuildMessageList()
        {
            GameObject list = new GameObject("MessageList", typeof(RectTransform));
            list.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(list.GetComponent<RectTransform>(), SocialBoardShell.ListRows);
            _rowSubjects.Clear();
            _rowButtons.Clear();
            for (int i = 0; i < 6; i++)
            {
                int row = i;
                GameObject well = new GameObject($"MockMailRow_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                well.transform.SetParent(list.transform, false);
                Image img = well.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f); // hit target only: the shell paints the list column
                Button btn = well.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectRow(row));
                btn.interactable = false;
                Vector4 box = SocialBoardShell.Row(i);
                SocialBoardShell.PlaceIn(well.GetComponent<RectTransform>(), box, SocialBoardShell.ListRows);

                Text subjectText = SocialBoardShell.MakeText(well.transform, "Subject", string.Empty, 24,
                    TextAnchor.MiddleLeft, SocialBoardShell.Ivory, false);
                SocialBoardShell.PlaceIn(subjectText.rectTransform, new Vector4(box.x + 24f, box.y, box.z - 48f, box.w), box);
                _rowSubjects.Add(subjectText);
                _rowButtons.Add(btn);
            }
        }

        private void BuildDetail()
        {
            GameObject detail = new GameObject("MessageDetail", typeof(RectTransform));
            detail.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(detail.GetComponent<RectTransform>(), SocialBoardShell.DetailBody);

            _detailBody = SocialBoardShell.MakeText(detail.transform, "Body", string.Empty, 24, TextAnchor.UpperLeft,
                SocialBoardShell.Ivory, true);
            _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            UISharedFoundation.StretchFull(_detailBody.rectTransform);

            _statusText = SocialBoardShell.MakeText(_canvasObj.transform, "Status", string.Empty, 20,
                TextAnchor.MiddleLeft, SocialBoardShell.Muted, false);
            SocialBoardShell.Place(_statusText.rectTransform, SocialBoardShell.DetailStatus);
        }

        private void BuildComposeEntry(Transform header)
        {
            GameObject composeBtnObj = new GameObject("Btn_MockCompose", typeof(RectTransform), typeof(Image), typeof(Button));
            composeBtnObj.transform.SetParent(_canvasObj.transform, false);
            Image composeImg = composeBtnObj.GetComponent<Image>();
            composeImg.color = new Color(0.22f, 0.3f, 0.22f, 1f);
            Button composeBtn = composeBtnObj.GetComponent<Button>();
            composeBtn.targetGraphic = composeImg;
            composeBtn.transition = Selectable.Transition.None;
            composeBtn.onClick.AddListener(OpenComposer);
            RectTransform composeRect = composeBtnObj.GetComponent<RectTransform>();
            composeRect.anchorMin = new Vector2(0f, 0f);
            composeRect.anchorMax = new Vector2(0f, 0f);
            composeRect.pivot = new Vector2(0f, 0f);
            composeRect.anchoredPosition = new Vector2(344f, 24f);
            composeRect.sizeDelta = new Vector2(260f, 72f);
            Text composeLabel = SocialBoardShell.MakeText(composeBtnObj.transform, "Label", "COMPOSE (MOCK)", 22,
                TextAnchor.MiddleCenter, Color.white, true);
            UISharedFoundation.StretchFull(composeLabel.rectTransform);
        }

        private void SelectRow(int row)
        {
            var inbox = _service.GetInbox();
            if (row < 0 || row >= inbox.Count) return;
            MailMockMessageDto message = inbox[row];
            _selectedMessageId = message.messageId;
            _service.MarkRead(message.messageId);
            RenderDetail(message);
            RenderRows();
        }

        private void RenderDetail(MailMockMessageDto message)
        {
            if (_detailBody == null) return;
            string attachment = string.IsNullOrEmpty(message.attachmentPreview)
                ? string.Empty
                : "\n\n[" + message.attachmentPreview + "]";
            _detailBody.text = "From: " + message.senderDisplayName + "\n" + message.subject + "\n\n" + message.body + attachment;
        }

        private void RenderRows()
        {
            var inbox = _service.GetInbox();
            for (int i = 0; i < _rowSubjects.Count; i++)
            {
                if (i >= inbox.Count)
                {
                    _rowSubjects[i].text = string.Empty;
                    _rowButtons[i].interactable = false;
                    continue;
                }

                MailMockMessageDto m = inbox[i];
                _rowSubjects[i].text = (m.read ? string.Empty : "* ") + m.senderDisplayName + " - " + m.subject;
                _rowButtons[i].interactable = true;
            }
        }

        private void Render()
        {
            RenderRows();
            if (_statusText != null) _statusText.text = MockBadgeText;
            if (_detailBody != null && string.IsNullOrEmpty(_selectedMessageId))
                _detailBody.text = "Select a mock message, or tap COMPOSE (MOCK) to try the mock Send flow.";
        }

        /// <summary>Modal-local overlay: its own Close control only dismisses this overlay, never
        /// the screen's Back (BuildUI's header Back remains the screen's one Back owner). Dim layer
        /// is the one intentional input blocker beneath it, same convention as PackOpenOverlayPresenter.</summary>
        private void OpenComposer()
        {
            CloseComposer();

            _composerOverlayObj = new GameObject("MailMockComposerOverlay", typeof(RectTransform), typeof(Image));
            _composerOverlayObj.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(_composerOverlayObj.GetComponent<RectTransform>());
            Image dim = _composerOverlayObj.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);
            dim.raycastTarget = true;

            GameObject panel = new GameObject("ComposerPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_composerOverlayObj.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(820f, 620f);
            panelRect.anchoredPosition = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.1f, 0.11f, 0.15f, 0.98f);

            Text title = SocialBoardShell.MakeText(panel.transform, "Title", "MOCK COMPOSE - not sent to any real player", 24,
                TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f), true);
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -24f);
            titleRect.sizeDelta = new Vector2(-48f, 40f);

            InputField toField = BuildField(panel.transform, "To (mock)", new Vector2(0f, -88f));
            InputField subjectField = BuildField(panel.transform, "Subject", new Vector2(0f, -176f));
            InputField bodyField = BuildField(panel.transform, "Body", new Vector2(0f, -264f), tall: true);

            Text sendStatus = SocialBoardShell.MakeText(panel.transform, "SendStatus", string.Empty, 20,
                TextAnchor.MiddleCenter, SocialBoardShell.Muted, false);
            RectTransform sendStatusRect = sendStatus.rectTransform;
            sendStatusRect.anchorMin = new Vector2(0f, 0f);
            sendStatusRect.anchorMax = new Vector2(1f, 0f);
            sendStatusRect.pivot = new Vector2(0.5f, 0f);
            sendStatusRect.anchoredPosition = new Vector2(0f, 88f);
            sendStatusRect.sizeDelta = new Vector2(-48f, 32f);

            GameObject sendBtnObj = new GameObject("Btn_MockSend", typeof(RectTransform), typeof(Image), typeof(Button));
            sendBtnObj.transform.SetParent(panel.transform, false);
            Image sendImg = sendBtnObj.GetComponent<Image>();
            sendImg.color = new Color(0.2f, 0.42f, 0.28f, 1f);
            Button sendBtn = sendBtnObj.GetComponent<Button>();
            sendBtn.targetGraphic = sendImg;
            sendBtn.transition = Selectable.Transition.None;
            sendBtn.onClick.AddListener(() =>
            {
                MailMockSendResult result = _service.Send(toField.text, subjectField.text, bodyField.text);
                sendStatus.text = result.statusMessage;
                sendStatus.color = result.success ? new Color(0.6f, 0.85f, 0.6f) : new Color(0.9f, 0.5f, 0.45f);
            });
            RectTransform sendRect = sendBtnObj.GetComponent<RectTransform>();
            sendRect.anchorMin = new Vector2(0.5f, 0f);
            sendRect.anchorMax = new Vector2(0.5f, 0f);
            sendRect.pivot = new Vector2(0.5f, 0f);
            sendRect.anchoredPosition = new Vector2(-110f, 24f);
            sendRect.sizeDelta = new Vector2(200f, 64f);
            Text sendLabel = SocialBoardShell.MakeText(sendBtnObj.transform, "Label", "SEND (MOCK)", 22,
                TextAnchor.MiddleCenter, Color.white, true);
            UISharedFoundation.StretchFull(sendLabel.rectTransform);

            // Modal-local Close - dismisses only this overlay, never the screen's own Back.
            GameObject closeBtnObj = new GameObject("Btn_MockComposerClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(panel.transform, false);
            Image closeImg = closeBtnObj.GetComponent<Image>();
            closeImg.color = new Color(0.3f, 0.2f, 0.2f, 1f);
            Button closeBtn = closeBtnObj.GetComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(CloseComposer);
            RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(110f, 24f);
            closeRect.sizeDelta = new Vector2(200f, 64f);
            Text closeLabel = SocialBoardShell.MakeText(closeBtnObj.transform, "Label", "CLOSE", 22,
                TextAnchor.MiddleCenter, Color.white, true);
            UISharedFoundation.StretchFull(closeLabel.rectTransform);
        }

        private InputField BuildField(Transform parent, string label, Vector2 offset, bool tall = false)
        {
            GameObject fieldObj = new GameObject("Field_" + label, typeof(RectTransform), typeof(Image), typeof(InputField));
            fieldObj.transform.SetParent(parent, false);
            RectTransform fieldRect = fieldObj.GetComponent<RectTransform>();
            fieldRect.anchorMin = new Vector2(0.5f, 1f);
            fieldRect.anchorMax = new Vector2(0.5f, 1f);
            fieldRect.pivot = new Vector2(0.5f, 1f);
            fieldRect.anchoredPosition = offset;
            fieldRect.sizeDelta = new Vector2(720f, tall ? 110f : 48f);
            fieldObj.GetComponent<Image>().color = new Color(0.16f, 0.17f, 0.22f, 1f);

            Text placeholder = SocialBoardShell.MakeText(fieldObj.transform, "Placeholder", label, 20,
                TextAnchor.UpperLeft, SocialBoardShell.Muted, false);
            UISharedFoundation.StretchFull(placeholder.rectTransform);

            Text textComp = SocialBoardShell.MakeText(fieldObj.transform, "Text", string.Empty, 20,
                TextAnchor.UpperLeft, SocialBoardShell.Ivory, false);
            textComp.raycastTarget = false;
            UISharedFoundation.StretchFull(textComp.rectTransform);

            InputField field = fieldObj.GetComponent<InputField>();
            field.textComponent = textComp;
            field.placeholder = placeholder;
            field.lineType = tall ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
            return field;
        }

        private void CloseComposer()
        {
            if (_composerOverlayObj == null) return;
            if (Application.isPlaying) Destroy(_composerOverlayObj);
            else DestroyImmediate(_composerOverlayObj);
            _composerOverlayObj = null;
        }

        public void TeardownUI()
        {
            CloseComposer();
            if (_canvasObj == null) return;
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
#endif
