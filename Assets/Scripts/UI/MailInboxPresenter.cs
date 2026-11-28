using System;
using System.Collections.Generic;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-CC11-053: real Mail inbox, wired to the approved beta Mail client (BE c2e7831b,
    /// WH-CC11-042 / MailClient.cs). MAIL V1 art shell (SocialBoardShell) is unchanged - only the
    /// row/detail data and the row/Back actions are now real. Per the approved scope, deliberately
    /// absent: attachments, rewards, player-to-player mail, threads, delete/restore, reporting -
    /// the old placeholder CLAIM control is removed entirely, not merely left refusing.</summary>
    public class MailInboxPresenter : MonoBehaviour
    {
        public const string CanvasName = "MailInboxCanvas";

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private Text _detailBody;
        private Text _detailSubject, _detailMeta;   // MS-46: the open message's header (subject, kind and date)
        private ScrollRect _detailScroll;
        private bool _autoSelected;                  // MS-46: the first message opens by itself, once
        private readonly List<Text> _rowSubjects = new List<Text>();
        private readonly List<Text> _rowSenders = new List<Text>();
        private readonly List<Text> _rowDates = new List<Text>();
        private readonly List<Button> _rowButtons = new List<Button>();

        private MailClient _client;
        private Button _claimButton;      // MT-24: shown only while the open message has an unclaimed attachment
        private MailDetailDto _openMessage;
        private string _selectedMessageId;
        private string _pendingDetailMessageId;

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public string DetailBodyTextForTests => _detailBody != null ? _detailBody.text : null;
        public MailClient ClientForTests => _client;

        public void Initialize(Action onBack) => Initialize(onBack, null);

        /// <summary>Test seam: a caller may supply its own MailClient (a fake gateway) instead of
        /// the real deployed one. Production always passes null here, which builds the real,
        /// deployed client - the exact same real entry point every other real-tap test in this
        /// project already exercises.</summary>
        public void Initialize(Action onBack, MailClient clientOrNull)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) { onBack?.Invoke(); return; }
            _onBack = onBack;
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                _client = clientOrNull ?? new MailClient(new DemoMailGateway());
#if MOD_DEMO_DATA
            else
            _client = clientOrNull ?? new MailClient(new DemoMailGateway());
#else
            else _client = clientOrNull ?? new MailClient(new UnityCloudCodeMailGateway());
#endif
            // Subscribed AFTER BuildUI(), not before: BuildUI()'s own TeardownUI()-first guard
            // unsubscribes Render from whatever _client was already set - subscribing beforehand
            // would be immediately undone by that same call, silently losing every future refresh
            // notification (found via a real PlayMode test: Render() was only ever invoked once,
            // at construction, never again after a real FetchMailInbox actually completed).
            BuildUI();
            _client.Changed += Render;
            _ = _client.RefreshInboxAsync();
        }

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            CinzelScreenSkin.Attach(_canvasObj); // MS-27: Cinzel rows, 22 px floor
            canvas.sortingOrder = 12;

            SocialBoardShell.ListRows = new Vector4(344f, 196f, 760f, 700f); SocialBoardShell.DetailBody = new Vector4(1128f, 254f, 720f, 480f);
            Image mailBackdrop = SocialBoardShell.AddShell(_canvasObj.transform, SocialScreen.Mail);      // CR-214 (4): the partial social backdrop and its props
            Sprite library = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/Backdrop_Chat_1920x1080");      // the library scene (as Chat): the partial backdrop's flat dark rectangle (x 180-1740, y 90-930) hid it
            if (mailBackdrop != null && library != null) { mailBackdrop.sprite = library; mailBackdrop.preserveAspect = false; mailBackdrop.color = Color.white; }
            MailInboxUiLibrary.ApplyLayout();
            MailInboxUiLibrary.BuildLayer(_canvasObj.transform);

            BuildHeader();
            BuildMessageList();
            BuildDetail();
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddGlowToButtons(_canvasObj.transform, "Btn_MailClaim");
            UiMotionKit.AddPopIn(_canvasObj);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, _client.IsDemoData);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
            FitToSocialDrawerHost();
            Render();
        }

        /// <summary>Hosted in the Social drawer: the shared Social board stays the one visual layer; the drawer owns the left
        /// Chat / Mail / Friends rail. Only the sorting order changes here.</summary>
        private void FitToSocialDrawerHost()
        {
            GameObject drawer = GameObject.Find("SocialDrawer");
            if (drawer == null || drawer.GetComponent<Canvas>() == null || _canvasObj == null) return;
            _canvasObj.GetComponent<Canvas>().sortingOrder = 22;
        }

        private void BuildHeader()
        {
            GameObject builtCanvas = _canvasObj;
            Transform host = SocialBoardShell.BuildHeader(_canvasObj.transform, "MailInboxHeader", StringTable.T("mailinboxpresenter.mail", "MAIL"),
                MetagameShellProfileBinding.SelfIdentityLine(), () =>
                {
                    // A Back tap on a canvas that was already torn down must not run Back again.
                    if (_canvasObj == null || _canvasObj != builtCanvas) return;
                    TeardownUI();
                    _onBack?.Invoke();
                });
            // The board's baked medallion Back is retired (art covered): the shared Back replaces it, same name and path.
            Transform medallionBack = host.Find("Btn_Back");
            if (medallionBack != null) DestroyImmediate(medallionBack.gameObject);
            UiBackButton.Create(host, () =>
            {
                if (_canvasObj == null || _canvasObj != builtCanvas) return;
                TeardownUI();
                _onBack?.Invoke();
            }, "Btn_Back").GetComponent<RectTransform>().anchoredPosition = Vector2.zero; // host's corner is canvas (48,32)
            // Title clear of the shared Back (x 48-208).
            Transform title = host.Find("Title");
            if (title != null) SocialBoardShell.PlaceIn((RectTransform)title, new Vector4(184f, 12f, 368f, 64f), SocialBoardShell.Header);
            SocialKit.QuietHeader(host); // the drawer's CHAT / MAIL / FRIENDS header (D34) carries the tabs; Mail also keeps its own title (MS-27)
            Transform mailTitle = host.Find("Title");
            if (mailTitle != null)
            {
                Text mt = mailTitle.GetComponent<Text>();
                if (mt != null) { mt.enabled = true; mt.alignment = TextAnchor.MiddleLeft; mt.fontSize = 36; mt.font = HomeArtBoundLayout.CinzelBold(); }
                SocialBoardShell.PlaceIn((RectTransform)mailTitle, new Vector4(268f, 32f, 330f, 48f), SocialBoardShell.Header);      // R4: further right of Back (was 232); CR-213: inside the safe area (y >= 32)
            }
            _statusText = SocialBoardShell.MakeText(host, "StatusLine", string.Empty, 22, TextAnchor.MiddleRight, Color.white, true);
            _statusText.font = HomeArtBoundLayout.CinzelRegular();
            _statusText.horizontalOverflow = HorizontalWrapMode.Overflow;
            SocialBoardShell.PlaceIn(_statusText.rectTransform, new Vector4(1380f, 88f, 492f, 34f), SocialBoardShell.Header);
            Transform selfLine = host.Find("SelfIdentity");
            if (selfLine != null) { Text st = selfLine.GetComponent<Text>(); if (st != null) { st.font = HomeArtBoundLayout.CinzelRegular(); UISharedFoundation.ApplyTextShadow(st); } }
            UISharedFoundation.ApplyTextShadow(_statusText);
        }

        private MailListScroll _mailScroll;
        private float _mailRowPitch, _mailRowHeight;

        private void BuildMessageList()
        {
            // The list object keeps its MessageList/MailRow_N path (tests and the shell depend on it); it clips its rows and scrolls them itself.
            GameObject list = new GameObject("MessageList", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(MailListScroll));
            list.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(list.GetComponent<RectTransform>(), SocialBoardShell.ListRows);
            Image listHit = list.GetComponent<Image>();      // near-invisible drag surface
            listHit.color = new Color(0f, 0f, 0f, 0.004f); listHit.raycastTarget = true;
            CanvasRenderer listCr = list.GetComponent<CanvasRenderer>(); if (listCr != null) listCr.cullTransparentMesh = false;
            list.GetComponent<RectMask2D>().padding = new Vector4(-14f, -8f, -14f, -8f);      // keeps the selected row's glow unclipped
            _mailRowPitch = SocialBoardShell.Row(1).y - SocialBoardShell.Row(0).y;
            _mailRowHeight = SocialBoardShell.Row(0).w;
            _mailScroll = list.GetComponent<MailListScroll>();
            _mailScroll.Pitch = _mailRowPitch; _mailScroll.ViewHeight = SocialBoardShell.ListRows.w;
            _rowSubjects.Clear();
            _rowSenders.Clear();
            _rowDates.Clear();
            _rowButtons.Clear();
            _mailList = list.transform;
            for (int i = 0; i < MailInboxOpenValues.VisibleRowCount; i++) AddMailRow(i);
        }

        private Transform _mailList;

        /// <summary>Scrolls the rows of the mail list inside its clipped rect (wheel and drag). Rows are placed top-left in pixels; this only adds a vertical offset.</summary>
        public sealed class MailListScroll : MonoBehaviour, UnityEngine.EventSystems.IScrollHandler, UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IDragHandler
        {
            public float Pitch = 98f, ViewHeight = 700f;
            public int RowCount;
            private float _offset;

            public void SetRowCount(int count) { RowCount = count; Apply(); }
            private float MaxOffset => Mathf.Max(0f, RowCount * Pitch - ViewHeight);
            public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) { }
            public void OnDrag(UnityEngine.EventSystems.PointerEventData e)
            {
                Canvas c = GetComponentInParent<Canvas>();
                float k = c != null && c.rootCanvas.scaleFactor > 0f ? c.rootCanvas.scaleFactor : 1f;
                _offset += e.delta.y / k; Apply();
            }
            public void OnScroll(UnityEngine.EventSystems.PointerEventData e) { _offset -= e.scrollDelta.y * 30f; Apply(); }
            public void Apply()
            {
                _offset = Mathf.Clamp(_offset, 0f, MaxOffset);
                for (int i = 0; i < transform.childCount; i++)
                {
                    RectTransform rt = transform.GetChild(i) as RectTransform;
                    if (rt != null) rt.anchoredPosition = new Vector2(0f, -(i * Pitch) + _offset);
                }
            }
        }

        private void AddMailRow(int i)
        {
            {
                int row = i;
                GameObject well = new GameObject($"MailRow_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                well.transform.SetParent(_mailList, false);
                Image img = well.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f); // hit target only: the shell paints the list column
                Button btn = well.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectRow(row));
                btn.interactable = false; // no message behind this row yet - Render() enables real ones
                Guild3D.PlaceTopLeft(well.GetComponent<RectTransform>(), 0f, i * _mailRowPitch, SocialBoardShell.ListRows.z, _mailRowHeight);

                MailInboxUiLibrary.EnsureRowPlate(well.transform, false);
                // The approved row has sender/date on its first line and subject on its second. All three values already exist in MailSummaryDto.
                PlateField lf = PlateTextField.Load("Row_Parchment_Normal", "content", "UI/plate_text_fields_mailchat3dv1");
                float split = 0.50f;      // R4: two full-height lines (the content field's halves were 18 px high: best-fit shrank sender / date / subject to 8 px)
                {   // the row art bakes an empty round socket at its right end: a patch of the plate tone covers it (no empty circle)
                    Image socketPatch = new GameObject("SocketPatch", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    socketPatch.transform.SetParent(well.transform, false);
                    RectTransform sp = socketPatch.rectTransform; sp.anchorMin = new Vector2(0.885f, 0.16f); sp.anchorMax = new Vector2(0.99f, 0.84f); sp.offsetMin = sp.offsetMax = Vector2.zero;
                    socketPatch.color = new Color(0.07f, 0.11f, 0.18f, 1f); socketPatch.raycastTarget = false; socketPatch.gameObject.SetActive(false);      // P2659: the dark clipped block at the row end is gone
                }
                Text senderText = Guild3D.FieldIn(well.transform, new PlateField(lf.x0, 0.10f, lf.x1 - 0.34f, split), "Sender", string.Empty, 22, new Color(0.99f, 0.93f, 0.74f, 1f), true, TextAnchor.MiddleLeft);
                // the date keeps 7% of the row clear on the right: its last digit used to be cut by the parchment edge
                Text dateText = Guild3D.FieldIn(well.transform, new PlateField(lf.x1 - 0.36f, 0.10f, lf.x1 - 0.03f, split), "Date", string.Empty, 18, new Color(0.86f, 0.82f, 0.70f, 1f), false, TextAnchor.MiddleRight);
                Text subjectText = Guild3D.FieldIn(well.transform, new PlateField(lf.x0, split, lf.x1 - 0.03f, 0.90f), "Subject", string.Empty, 20, new Color(0.95f, 0.92f, 0.82f, 1f), false, TextAnchor.MiddleLeft);
                senderText.resizeTextForBestFit = false; senderText.fontSize = 22;
                senderText.horizontalOverflow = HorizontalWrapMode.Overflow;
                dateText.horizontalOverflow = HorizontalWrapMode.Wrap;
                dateText.resizeTextForBestFit = false; dateText.fontSize = 16; dateText.verticalOverflow = VerticalWrapMode.Truncate;      // P2593: fixed sizes (best-fit had shrunk sender / date / subject to 8-9 px)
                dateText.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                subjectText.resizeTextForBestFit = false; subjectText.fontSize = 18; subjectText.horizontalOverflow = HorizontalWrapMode.Overflow; subjectText.verticalOverflow = VerticalWrapMode.Overflow;
                subjectText.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;
                _rowSenders.Add(senderText);
                _rowDates.Add(dateText);
                _rowSubjects.Add(subjectText);
                _rowButtons.Add(btn);
            }
        }

        private void BuildDetail()
        {
            GameObject detail = new GameObject("MessageDetail", typeof(RectTransform));
            detail.transform.SetParent(_canvasObj.transform, false);
            Vector4 full = MailInboxUiLibrary.MessageFrameBox;
            SocialBoardShell.Place(detail.GetComponent<RectTransform>(), full);
            {   // P2650: a dark framed plate covers the parchment letter art
                var lp = new GameObject("LetterPlate", typeof(RectTransform), typeof(Image)); lp.transform.SetParent(detail.transform, false);
                SocialBoardShell.PlaceIn((RectTransform)lp.transform, new Vector4(full.x + 6f, full.y + 6f, full.z - 12f, full.w - 12f), full);
                Image lpi = lp.GetComponent<Image>(); lpi.color = new Color(0.03f, 0.05f, 0.09f, 0.97f); lpi.raycastTarget = false;
                // P2661: no flat outline outside the ornate letter frame
                lp.transform.SetAsFirstSibling();
                Image lf0 = SocialKit.AddIn(detail.transform, "LetterFrame", "Chat_MessageArea_FrameRing", full, full, true); if (lf0 != null) { lf0.raycastTarget = false; lf0.transform.SetSiblingIndex(1); }      // P2659: the Chat message-frame kit piece (gold, corner ornaments)
            }

            // CR-214 (UX62): the letter: subject and meta in the panel header band, the body in its measured body field, four attachment slots, CLAIM and DELETE
            Color ink = new Color(0.95f, 0.90f, 0.79f, 1f);      // P2650: ivory on the dark framed plate (the Friends / Chat baseline), not ink on parchment
            Vector4 bw = SocialBoardShell.DetailBody;
            PlateField hf = PlateTextField.Load("Panel_Letter", "content", "UI/plate_text_fields_mailchat3dv1");
            float hx = full.x + hf.x0 * full.z + 40f, hy = full.y + hf.y0 * full.w, hw = (hf.x1 - hf.x0) * full.z - 60f;
            _detailSubject = SocialBoardShell.MakeText(detail.transform, "Subject", string.Empty, 32, TextAnchor.MiddleLeft, new Color(0.86f, 0.72f, 0.38f), true);
            _detailSubject.font = HomeArtBoundLayout.CinzelBold();
            _detailSubject.horizontalOverflow = HorizontalWrapMode.Overflow;
            _detailSubject.verticalOverflow = VerticalWrapMode.Truncate;
            _detailSubject.resizeTextForBestFit = true; _detailSubject.resizeTextMinSize = 20; _detailSubject.resizeTextMaxSize = 32;
            SocialBoardShell.PlaceIn(_detailSubject.rectTransform, new Vector4(hx, hy + 88f, hw, 56f), full);      // P2659: below the frame's wing ornament      // below the parchment's top ornament (it used to cross the title)
            _detailMeta = SocialBoardShell.MakeText(detail.transform, "Meta", string.Empty, 22, TextAnchor.MiddleLeft, new Color(0.86f, 0.72f, 0.38f), false);
            _detailMeta.font = HomeArtBoundLayout.CinzelRegular();
            SocialBoardShell.PlaceIn(_detailMeta.rectTransform, new Vector4(hx, hy + 146f, hw, 30f), full);

            GameObject bodyScroll = new GameObject("BodyScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            bodyScroll.transform.SetParent(detail.transform, false);
            SocialBoardShell.PlaceIn(bodyScroll.GetComponent<RectTransform>(), new Vector4(bw.x + 40f, bw.y + 72f, bw.z - 60f, bw.w - 72f), full);
            Image bodyHit = bodyScroll.GetComponent<Image>();
            bodyHit.color = new Color(1f, 1f, 1f, 0.004f);
            bodyHit.raycastTarget = true;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(bodyScroll.transform, false);
            UISharedFoundation.StretchFull(viewport.GetComponent<RectTransform>());
            Image viewportMask = viewport.GetComponent<Image>();
            viewportMask.color = new Color(1f, 1f, 1f, 0.01f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            _detailBody = SocialBoardShell.MakeText(viewport.transform, "Body", string.Empty, 24, TextAnchor.UpperLeft, ink, false);
            _detailBody.font = HomeArtBoundLayout.CinzelRegular();
            _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailBody.verticalOverflow = VerticalWrapMode.Overflow;
            _detailBody.resizeTextForBestFit = false;
            RectTransform bodyRect = _detailBody.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 1f); bodyRect.anchorMax = new Vector2(1f, 1f); bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.anchoredPosition = Vector2.zero; bodyRect.sizeDelta = new Vector2(0f, 1f);
            ContentSizeFitter bodyFitter = _detailBody.gameObject.AddComponent<ContentSizeFitter>();
            bodyFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _detailScroll = bodyScroll.GetComponent<ScrollRect>();
            _detailScroll.viewport = viewport.GetComponent<RectTransform>();
            _detailScroll.content = bodyRect;
            _detailScroll.horizontal = false; _detailScroll.vertical = true;
            _detailScroll.movementType = ScrollRect.MovementType.Clamped;
            _detailScroll.inertia = false; _detailScroll.scrollSensitivity = 28f;

            // The letter art bakes four attachment slots; with no attachment they are covered by a parchment patch, not left as four dark empty boxes.
            PlateField s1 = PlateTextField.Load("Panel_Letter", "slot_1", "UI/plate_text_fields_mailchat3dv1"), s4 = PlateTextField.Load("Panel_Letter", "slot_4", "UI/plate_text_fields_mailchat3dv1");
            var coverGo = new GameObject("AttachmentCover", typeof(RectTransform), typeof(Image)); coverGo.transform.SetParent(detail.transform, false);
            SocialBoardShell.PlaceIn((RectTransform)coverGo.transform, new Vector4(full.x + s1.x0 * full.z - 2f, full.y + s1.y0 * full.w - 2f, (s4.x1 - s1.x0) * full.z + 4f, (s1.y1 - s1.y0) * full.w + 4f), full);
            Image cover = coverGo.GetComponent<Image>(); cover.color = new Color(0.06f, 0.09f, 0.15f, 0.97f); cover.raycastTarget = false;
            { Vector4 cbox = new Vector4(full.x + s1.x0 * full.z - 2f, full.y + s1.y0 * full.w - 2f, (s4.x1 - s1.x0) * full.z + 4f, (s1.y1 - s1.y0) * full.w + 4f); Image cf = SocialKit.AddIn(coverGo.transform, "AttachmentFrame", "Chat_ChannelList_FrameRing", cbox, cbox, true); if (cf != null) cf.raycastTarget = false; }      // P2661: a kit frame piece on the empty-state box
            _attachmentCover = coverGo;
            Text noAtt = SocialBoardShell.MakeText(coverGo.transform, "Label", StringTable.T("mailinboxpresenter.no_attachments", "No attachments"), 24, TextAnchor.MiddleCenter, new Color(0.95f, 0.90f, 0.79f, 0.9f), false);
            noAtt.font = HomeArtBoundLayout.CinzelRegular();
            UISharedFoundation.StretchFull(noAtt.rectTransform);
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)
            {
                // demo attachments (existing object renders) and the two actions, local only: CLAIM marks them taken, DELETE clears the letter
                string[] att = { "UI/SpellObjects3DV1/oracle_sight", "UI/SpellObjects3DV1/stonewall", "UI/SpellObjects3DV1/mend", "UI/SpellObjects3DV1/war_cry" };
                for (int i = 0; i < 4; i++)
                {
                    PlateField sf = PlateTextField.Load("Panel_Letter", "slot_" + (i + 1), "UI/plate_text_fields_mailchat3dv1");
                    var g = new GameObject("Attachment_" + i, typeof(RectTransform), typeof(Image)); g.transform.SetParent(detail.transform, false);
                    SocialBoardShell.PlaceIn((RectTransform)g.transform, new Vector4(full.x + sf.x0 * full.z + 6f, full.y + sf.y0 * full.w + 6f, (sf.x1 - sf.x0) * full.z - 12f, (sf.y1 - sf.y0) * full.w - 12f), full);
                    Image ai = g.GetComponent<Image>(); ai.sprite = Resources.Load<Sprite>(att[i]); ai.preserveAspect = true; ai.raycastTarget = false;
                    _attachmentIcons.Add(ai);
                }
                float by = full.y + full.w + 10f;
                Button claim = Guild3D.PieceButton(detail.transform, "Btn_MailClaim", "MailChat3DV1", "Button_Send_Normal", 0f, 0f, 10f, 10f, ClaimOpenAttachment);
                _claimButton = claim;
                SocialBoardShell.PlaceIn((RectTransform)claim.transform, new Vector4(full.x + 40f, by, 380f, 100f), full);
                TouchTarget.Expand(claim);
                Guild3D.Field(claim.GetComponent<Image>(), "MailChat3DV1", "Button_Send_Normal", "label", StringTable.T("mailinboxpresenter.claim", "CLAIM"), 30, Guild3D.Ivory, true, TextAnchor.MiddleRight, "Text");
                // CR-567 (locked by BS and CC13): the closed test has no deletion, so there is no DELETE control in any build; the letter is read and closed with Back
            }
            else
            {
                // MT-24: a real build gets the CLAIM action too (no demo slots, no delete): it appears only for a message that carries an attachment
                float by = full.y + full.w + 10f;
                Button claim = Guild3D.PieceButton(detail.transform, "Btn_MailClaim", "MailChat3DV1", "Button_Send_Normal", 0f, 0f, 10f, 10f, ClaimOpenAttachment);
                SocialBoardShell.PlaceIn((RectTransform)claim.transform, new Vector4(full.x + 40f, by, 380f, 100f), full);
                TouchTarget.Expand(claim);
                Guild3D.Field(claim.GetComponent<Image>(), "MailChat3DV1", "Button_Send_Normal", "label", StringTable.T("mailinboxpresenter.claim", "CLAIM"), 30, Guild3D.Ivory, true, TextAnchor.MiddleRight, "Text");
                _claimButton = claim;
            }
            ShowClaimFor(null);
        }

        /// <summary>The CLAIM button is visible only while the open message has an attachment that is not yet claimed.</summary>
        private void ShowClaimFor(MailDetailDto message)
        {
            _openMessage = message;
            if (_claimButton != null) _claimButton.gameObject.SetActive(message != null && !string.IsNullOrEmpty(message.attachmentId) && !message.attachmentClaimed);
            // the item icons belong to a message that carries an attachment: a letter without one no longer shows four pictures nobody can claim
            bool hasAttachment = message != null && !string.IsNullOrEmpty(message.attachmentId);
            if (_attachmentCover != null) _attachmentCover.SetActive(!hasAttachment);
            int shown = hasAttachment ? Mathf.Clamp(message.attachmentCount > 0 ? message.attachmentCount : 1, 1, 4) : 0;
            for (int ii = 0; ii < _attachmentIcons.Count; ii++)
            {
                Image ai = _attachmentIcons[ii];
                if (ai == null) continue;
                ai.gameObject.SetActive(ii < shown);
                ai.color = message != null && message.attachmentClaimed ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
            }
        }

        private readonly List<Image> _attachmentIcons = new List<Image>();
        private GameObject _attachmentCover;

        /// <summary>The corner line for the real inbox: unread count, else the message count, "No mail yet." only for a truly empty inbox.</summary>
        private string InboxSummaryLine()
        {
            int count = _client != null && _client.Inbox != null && _client.Inbox.messages != null ? _client.Inbox.messages.Length : 0;
            return _client != null && _client.UnreadCount > 0 ? StringTable.F("mailinboxpresenter.unread", "{0} unread", _client.UnreadCount)
                : count > 0 ? (count == 1 ? StringTable.F("mailinboxpresenter.message", "{0} message", count) : StringTable.F("mailinboxpresenter.messages", "{0} messages", count))
                : MailInboxOpenValues.PlayerStatus;
        }

        /// <summary>Claims the open message's attachment through the mail client (idempotent by request id). Only the server's answer changes what is shown: a failure says so neutrally and leaves CLAIM available.</summary>
        private async void ClaimOpenAttachment()
        {
            MailDetailDto m = _openMessage;
            if (m == null || string.IsNullOrEmpty(m.attachmentId) || _client == null) return;
            MailClaimOutcome outcome = await _client.ClaimAttachmentAsync(m.messageId, m.attachmentId);
            if (this == null || _canvasObj == null) return;
            if (outcome == MailClaimOutcome.Claimed || outcome == MailClaimOutcome.AlreadyClaimed)
            {
                m.attachmentClaimed = true;
                ShowClaimFor(m);
                if (_detailMeta != null) _detailMeta.text = StringTable.T("mailinboxpresenter.attachments_claimed", "Attachments claimed");
            }
            else SetStatus(outcome == MailClaimOutcome.Offline ? MailCopy.Offline : outcome == MailClaimOutcome.InFlight ? MailCopy.InFlight : MailCopy.Generic);
        }

        /// <summary>Real row tap: fetches the real message body (never a cached/invented one) and,
        /// only for a message not already read, marks it read exactly once. A repeat tap on the
        /// SAME message while its own fetch/mark is still in flight is a no-op (duplicate-read
        /// prevention) - _pendingDetailMessageId guards it; the client's own in-flight guard on
        /// MarkMailReadAsync backs this up server-side too.</summary>
        private async void SelectRow(int row)
        {
            MailSummaryDto[] messages = _client.Inbox != null ? _client.Inbox.messages : null;
            if (messages == null || row < 0 || row >= messages.Length) return;
            MailSummaryDto summary = messages[row];
            if (summary == null || string.IsNullOrEmpty(summary.messageId))
            {
                SetStatus(MailCopy.Generic);
                return;
            }
            if (_pendingDetailMessageId == summary.messageId) return; // already fetching this one
            _pendingDetailMessageId = summary.messageId;
            _selectedMessageId = summary.messageId;
            ApplyRowPlates();
            SetStatus("Loading...");

            FetchMailDetailResult detail = await _client.FetchMailDetailAsync(summary.messageId);
            if (this == null || _canvasObj == null) return; // torn down while awaiting

            if (!detail.success || detail.message == null)
            {
                _pendingDetailMessageId = null;
                if (_detailBody != null) _detailBody.text = MailCopy.ForRejection(detail.errorCode);
                SetStatus(MailCopy.ForRejection(detail.errorCode));
                return;
            }

            if (_detailSubject != null) _detailSubject.text = detail.message.subject;
            if (_detailMeta != null) _detailMeta.text = DetailMetaLine(detail.message);
            if (_detailBody != null) _detailBody.text = detail.message.body;
            if (_detailScroll != null) _detailScroll.verticalNormalizedPosition = 1f;
            ShowClaimFor(detail.message);

            if (!summary.read)
            {
                MailMarkReadOutcome markOutcome = await _client.MarkMailReadAsync(summary.messageId);
                if (this == null || _canvasObj == null) return;
                if (markOutcome.Outcome != MailOutcome.Applied && markOutcome.Outcome != MailOutcome.AlreadyRead)
                    SetStatus(markOutcome.Message);
                else
                    SetStatus(InboxSummaryLine());      // was "No mail yet." with a full inbox on screen
            }
            else
            {
                SetStatus(InboxSummaryLine());
            }

            _pendingDetailMessageId = null;
        }

        /// <summary>Re-renders every real row/status/detail line from the client's own current,
        /// authoritative state - loading (no inbox yet), offline, empty (a real, successful zero-
        /// message inbox), or the real message list with the real unread count. Never invents a
        /// row, a subject, or a count of its own.</summary>
        private void Render()
        {
            if (_canvasObj == null) return;

            if (_client.Connection == Cc10Connection.Offline && _client.Inbox == null)
            {
                SetStatus(MailCopy.Offline);
                SetRowsEmpty(OfflineRetryState.Line);
                ShowRetry(true);
                return;
            }

            if (_client.LastInboxRefresh == MailInboxRefresh.NotAttempted)
            {
                SetStatus("Loading...");
                SetRowsEmpty(string.Empty);
                return;
            }

            if (_client.Inbox == null)
            {
                SetStatus(MailCopy.ConnectionLost);
                SetRowsEmpty(OfflineRetryState.Line);
                ShowRetry(true);
                return;
            }

            ShowRetry(false);
            // The corner line states the real inbox: unread count, else the message count; "No mail yet." only for a truly empty inbox.
            int count = _client.Inbox.messages != null ? _client.Inbox.messages.Length : 0;
            SetStatus(InboxSummaryLine());

            MailSummaryDto[] messages = _client.Inbox.messages ?? System.Array.Empty<MailSummaryDto>();
            if (_mailList != null)
            {
                while (_rowButtons.Count < messages.Length) AddMailRow(_rowButtons.Count);      // more than six messages: the list grows and scrolls
                if (_mailScroll != null) _mailScroll.SetRowCount(Mathf.Max(1, messages.Length));
            }
            for (int i = 0; i < _rowSubjects.Count; i++)
            {
                // A row with no message behind it is not drawn (row 0 stays for the "Empty inbox" line).
                _rowButtons[i].gameObject.SetActive(i < Mathf.Max(1, messages.Length));
                if (i >= messages.Length)
                {
                    _rowSenders[i].text = string.Empty;
                    _rowDates[i].text = string.Empty;
                    _rowSubjects[i].text = i == 0 && messages.Length == 0 ? StringTable.T("sandbox.mail.empty", "No mail yet.") : string.Empty;
                    _rowButtons[i].interactable = false;
                    continue;
                }

                MailSummaryDto m = messages[i];
                if (m == null)
                {
                    _rowSenders[i].text = string.Empty;
                    _rowDates[i].text = string.Empty;
                    _rowSubjects[i].text = string.Empty;
                    _rowButtons[i].interactable = false;
                    continue;
                }
                _rowSenders[i].text = string.IsNullOrEmpty(m.sender) ? m.kind : m.sender;
                _rowDates[i].text = m.createdUtcMs > 0 ? System.DateTimeOffset.FromUnixTimeMilliseconds(m.createdUtcMs).UtcDateTime.ToString("yyyy-MM-dd") : string.Empty;
                _rowSubjects[i].text = m.subject;
                MailInboxUiLibrary.EnsureRowPlate(_rowButtons[i].transform, m.messageId == _selectedMessageId, !m.read && m.messageId != _selectedMessageId);
                MailInboxUiLibrary.SetRowIcon(_rowButtons[i].transform, m.kind);
                _rowButtons[i].interactable = true;
                Transform dot = _rowButtons[i].transform.Find("UnreadDot");
                if (dot != null) dot.gameObject.SetActive(!m.read);
            }

            if (_detailBody != null && string.IsNullOrEmpty(_selectedMessageId))
                _detailBody.text = messages.Length == 0 ? StringTable.T("sandbox.mail.empty", "No mail yet.") : string.Empty;

            // MS-46: the reading pane is never empty while there is mail: the first message opens on its own (once; a real tap keeps control after that).
            if (!_autoSelected && messages.Length > 0 && string.IsNullOrEmpty(_selectedMessageId))
            {
                _autoSelected = true;
                SelectRow(0);
            }
        }

        /// <summary>"System · 2026-10-12": the real kind and the real created time (UTC) of the open message.</summary>
        private static string DetailMetaLine(MailDetailDto m)
        {
            string kind = string.IsNullOrEmpty(m.kind) ? string.Empty : char.ToUpperInvariant(m.kind[0]) + m.kind.Substring(1);
            string date = m.createdUtcMs > 0
                ? System.DateTimeOffset.FromUnixTimeMilliseconds(m.createdUtcMs).UtcDateTime.ToString("yyyy-MM-dd")
                : string.Empty;
            if (string.IsNullOrEmpty(kind) && !string.IsNullOrEmpty(m.sender)) kind = m.sender;      // MT-25: a real message names its sender
            return string.IsNullOrEmpty(kind) ? date : string.IsNullOrEmpty(date) ? kind : kind + "  -  " + date;      // plain hyphen: the Cinzel face has no middle dot
        }

        /// <summary>The kit selected row plate follows the opened message; every other row wears the normal plate.</summary>
        private void ApplyRowPlates()
        {
            MailSummaryDto[] messages = _client != null && _client.Inbox != null ? _client.Inbox.messages : null;
            for (int i = 0; i < _rowButtons.Count; i++)
            {
                bool selected = messages != null && i < messages.Length && !string.IsNullOrEmpty(_selectedMessageId) && messages[i].messageId == _selectedMessageId;
                bool unread = messages != null && i < messages.Length && !messages[i].read && !selected;
                MailInboxUiLibrary.EnsureRowPlate(_rowButtons[i].transform, selected, unread);
                if (messages != null && i < messages.Length) MailInboxUiLibrary.SetRowIcon(_rowButtons[i].transform, messages[i].kind);
            }
        }

        /// <summary>The neutral TRY AGAIN plate, shown only while the inbox cannot be read; it asks the client again and the normal screen returns when the gateway answers.</summary>
        private void ShowRetry(bool show)
        {
            if (_canvasObj == null) return;
            Transform t = _canvasObj.transform.Find("Btn_Retry");
            if (t == null && show) t = OfflineRetryState.AddRetryButton(_canvasObj.transform, 1090f, 250f, 240f, () => { ShowRetry(false); _ = _client.RefreshInboxAsync(); }).transform;
            if (t != null) t.gameObject.SetActive(show);
        }

        private void SetRowsEmpty(string reason)
        {
            for (int i = 0; i < _rowSubjects.Count; i++)
            {
                _rowButtons[i].gameObject.SetActive(i == 0);
                Transform emptyDot = _rowButtons[i].transform.Find("UnreadDot");
                if (emptyDot != null) emptyDot.gameObject.SetActive(false);
                _rowSenders[i].text = string.Empty;
                _rowDates[i].text = string.Empty;
                _rowSubjects[i].text = i == 0 ? reason : string.Empty;
                _rowButtons[i].interactable = false;
            }
            if (_detailBody != null && string.IsNullOrEmpty(_selectedMessageId))
                _detailBody.text = reason;
            if (_detailSubject != null && string.IsNullOrEmpty(_selectedMessageId)) _detailSubject.text = string.Empty;
            if (_detailMeta != null && string.IsNullOrEmpty(_selectedMessageId)) _detailMeta.text = string.Empty;
        }

        private void SetStatus(string message)
        {
            if (_statusText != null) _statusText.text = message ?? string.Empty;
        }

        public void TeardownUI()
        {
            if (_client != null) _client.Changed -= Render;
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
