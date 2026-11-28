using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CHAT — Revamp V2 presentation, built to the approved Social reference
    /// (<c>tools/seat_reports/UI-CHAT-SOCIAL-MOBILE-REVAMP.md</c>), wired to the live
    /// <see cref="IChatSocialGateway"/> Chat CloudCode module.
    ///
    /// What V2 changes, and why each one was a real defect rather than a polish item:
    ///
    ///   * THREAD HIERARCHY. V1 rendered the whole channel as one <see cref="Text"/> blob, so
    ///     every message had the same weight and nothing separated one speaker from the next.
    ///     V2 builds one real row per message inside a scrollable thread: alias + timestamp on a
    ///     quiet meta line, the message body beneath it, own messages aligned right against a
    ///     different panel tone. Bubble width is capped (72% of the stream column) so a long
    ///     message wraps into a column instead of a full-width band.
    ///   * DRAWER CHROME. Chat is a tab inside Home's global Social drawer, whose canvas sorts at
    ///     20 over a FULL-SCREEN raycasting dimmer. V1's canvas sorted at 12, so every control on
    ///     this screen sat under that dimmer and could not be tapped at all. V2 detects the host
    ///     drawer and sorts above it, then reserves the drawer's own chrome bands (the 100px
    ///     CHAT/MAIL/FRIENDS tab bar at the top, the CLOSE target bottom-right) so the two never
    ///     paint over each other. Home's drawer implementation is NOT touched — the adaptation is
    ///     entirely on this side of the boundary.
    ///   * NO FULL-SCREEN BLOCKERS OF OUR OWN. Every decorative image this screen builds is
    ///     raycastTarget=false; the only raycast surfaces are real controls and the thread
    ///     viewport that a scroll drag needs.
    ///   * ALIAS-ONLY IDENTITY. <c>senderAccountId</c> is a raw backend account id: rendering it
    ///     is an explicit capture-gate failure, and there is still no public display-name
    ///     contract. Rows show "You" for messages this session posted and a neutral generated
    ///     marker otherwise — never the id, never a fabricated player name.
    ///   * TRUTHFUL STATES. Loading / empty / error / read-only / DM-unavailable each render a
    ///     real state region, instead of leaving a blank panel or a bare sentence floating in an
    ///     empty column. Read-only and unavailable channels have NO composer at all rather than a
    ///     disabled one.
    ///   * RENDER-NOTHING OVER INVENTED COPY (CC6-CHAT-RENDER-NOTHING-CLOSURE-009). Only two
    ///     action/result strings are approved - RETRY SAFELY and "Message was not sent." - plus the
    ///     approved read-only and DM-unavailable states. Every capability, reconnect/recovery,
    ///     message-length and input-placeholder string is SOURCE-BLOCKED and renders NOTHING, and
    ///     a region whose only content was such a string is COLLAPSED rather than left as an empty
    ///     frame. That is why there is no context column and no rail note here any more.
    /// </summary>
    public class ChatSocialPresenter : MonoBehaviour
    {
        public const string CanvasName = "ChatSocialCanvas";

        /// <summary>Home's Social drawer root. Looked up by name, never edited from here — the
        /// drawer is Home's implementation and this screen only adapts around it.</summary>
        public const string HostDrawerObjectName = "SocialDrawer";

        private const int HistoryLimit = 20;

        // --- Layout, in 1920x1080 top-left pixel space (approved reference §"Layout and touch
        // geometry": 38px safe margins, 108px header, 16/63/20 columns on 19px gutters, 86px
        // composer, channel rows 84-94, Send >= 64x160).
        private const float SafeMargin = 40f;
        private const float HeaderHeight = 88f;
        private const float Gutter = 19f;
        private const float RailWidth = 290f;
        // Stream spans the old stream + gutter + context column (1162 + 19 + 349): the context
        // column is collapsed while its only copy is RENDER-NOTHING - see BuildContextColumn's
        // deletion note below. ContextWidth is kept as the documented reclaim amount so restoring
        // the column is a one-line change, not a re-derivation.
        private const float StreamWidth = 940f;      // R4: the kit frame's message well (SocialKit ListRows), it was the old 1076 px list column    // list column rows (370,210,660,704)
        private const float ContextWidth = 350f;   // context panel (1530,132,350,778)
        private const float ComposerHeight = 90f;   // composer (350,926,1160,90), SEND inside it
        private const float ChannelBarHeight = 56f;
        private const float MaxChannelRowHeight = 94f;
        private const float SendWidth = 192f;       // SEND (1656,876,192,56)
        private const float BubbleWidthFraction = 1.0f;      // P2650: the bubbles run the width of the panel
        private const float DesignWidth = 1920f;
        private const float DesignHeight = 1080f;

        /// <summary>Height of the host drawer's own tab bar (CHAT / MAIL / FRIENDS). Reserved, not
        /// drawn — the drawer owns those tabs and this screen must not paint over them.</summary>
        private const float HostTabBarHeight = 0f; // the shared tab rail now sits inside the shell at (72,144,1776,72); no top band is reserved

        // The host drawer's CLOSE target (Home builds it at 1780,970 - 1896,1080), padded by 12px.
        // Chat paints NOTHING inside this band while hosted: raycastTarget=false already let the
        // tap through to the drawer's own raycaster, but an opaque shell drawn over it at a higher
        // sortingOrder still hid the control, which reads to a player as a dead Close button.
        // The drawer no longer has a CLOSE control (each screen's Back is the single exit), so nothing is reserved.
        private const float HostCloseLeft = 1920f;
        private const float HostCloseTop = 1080f;

        /// <summary>Bottom the context column stops at while hosted, one gutter above CLOSE.</summary>
        private const float HostCloseReserve = DesignHeight - SafeMargin - (HostCloseTop - Gutter);

        // Player-facing copy. Locked to the approved reference's "Exact state copy" table.
        // Deliberately carries no error code, field name, account id or endpoint name: the capture
        // gate fails a screen that shows a developer diagnostic to a player. The real codes still
        // reach the console through Debug.LogWarning below.
        // chat.input.placeholder — RENDER-NOTHING (CC6-CHAT-RENDER-NOTHING-CLOSURE-009,
        // CC6-ST-CHAT-CURRENT-COPY-CLOSURE-008 "SOURCE-BLOCKED"). "Type a message…" implies both
        // posting permission and message-length support, neither of which any contract confirms.
        // Empty, not a substitute hint: ST has no approved replacement string.
        private static string ComposerHint => StringTable.T("chatsocialpresenter.type_a_message_996", "Type a message"); // MS-31: a small visible prompt in the input (the field was invisible and untappable)
        private static string SendLabel => StringTable.T("chatsocialpresenter.send", "SEND");
        private static string LoadingTitle => StringTable.T("chatsocialpresenter.loading_messages", "Loading messages…");
        private static string LoadingBody => StringTable.T("chatsocialpresenter.fetching_the_most_recent_messages_fo", "Fetching the most recent messages for this channel.");
        private static string EmptyTitle => StringTable.T("sandbox.chat.empty", "No messages yet.");
        private static string ErrorTitle => StringTable.T("chatsocialpresenter.messages_could_not_be_loaded", "Messages could not be loaded.");
        // chat.reconnect — RENDER-NOTHING. The former body ("reachable again as soon as the
        // connection recovers") is a recovery promise, and no recovery authority exists. The error
        // title plus a real RETRY SAFELY control is the whole truthful state.
        private const string ErrorBody = null;
        private static string RetryLabel => StringTable.T("chatsocialpresenter.retry_safely", "RETRY SAFELY");
        // chat.unavailable — APPROVED, CC6-COPY-AUTHORITY-SNAPSHOT-010. The ONLY string permitted
        // in a disabled composer. It states no cause, no permission, no delivery or persistence
        // promise: "why" would be an ACL claim, and ACL is UNSUPPORTED in production.
        private static string ChatUnavailableLabel => StringTable.T("chatsocialpresenter.chat_unavailable", "Reconnect to see chat");
        // chat.dm_unavailable — the ONE approved DM string (CC6-ST-CHAT-CURRENT-COPY-CLOSURE-008).
        // The former title was presenter-local title-case, and the former body enumerated
        // conversation lists / requests / privacy / unread / delivery — every one of those a
        // capability claim under chat.channel.capability RENDER-NOTHING. Title only, no body.
        private static string DmTitle => StringTable.T("chatsocialpresenter.no_conversations_yet", "No conversations yet.");
        private static string SendFailedStatus => StringTable.T("chatsocialpresenter.message_was_not_sent", "Message was not sent.");
        private static string SendEmptyStatus => StringTable.T("chatsocialpresenter.type_a_message_first", "Type a message first.");
        private static string HistoryUnavailableStatus => StringTable.T("chatsocialpresenter.couldn_t_load_messages", "Couldn't load messages.");
        private static string UnavailableStatus => StringTable.T("chatsocialpresenter.direct_messages_aren_t_available_yet", "Direct messages open later.");
        private static string ReadOnlyStatus => StringTable.T("chatsocialpresenter.this_channel_is_read_only", "This channel is read-only.");

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private Text _channelBarText;
        private RectTransform _threadViewport;
        private RectTransform _threadContent;
        private GameObject _threadScrollObj;
        private RectTransform _stateRegion;
        private GameObject _composerRoot;
        private GameObject _composerUnavailableRoot;
        private InputField _composerInput;
        private Button _sendButton;
        private Text _sendLabel;
        private IChatSocialGateway _gateway;
        private CancellationTokenSource _cts;
        private string _selectedChannelId = string.Empty;
        private string _selectedChannelLabel = string.Empty;
        private int _messageRowCount;
        private bool _hostedInDrawer;

        /// <summary>Message ids this session posted. The only honest own/other signal available:
        /// there is no public identity contract, and comparing raw account ids would mean holding
        /// (and eventually rendering) exactly the id the capture gate forbids.</summary>
        private readonly HashSet<string> _ownMessageIds = new HashSet<string>();

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public string SelectedChannelIdForTests => _selectedChannelId;
        public InputField ComposerInputForTests => _composerInput;

        /// <summary>Focuses the composer so the player can type at once (and the soft keyboard appears on a touch device). Done one frame after the drawer opened, when
        /// the EventSystem can take the selection. A read-only / unavailable channel keeps its composer inactive.</summary>
        public void FocusComposerNextFrame()
        {
            if (!Application.isPlaying) return;
            StartCoroutine(FocusComposerRoutine());
        }

        private System.Collections.IEnumerator FocusComposerRoutine()
        {
            yield return null;
            if (_composerInput == null || !_composerInput.gameObject.activeInHierarchy || !_composerInput.interactable || _composerInput.readOnly) yield break;
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) es.SetSelectedGameObject(_composerInput.gameObject);
            _composerInput.ActivateInputField();
        }

        /// <summary>Number of real per-message rows currently in the thread.</summary>
        public int MessageRowCountForTests => _messageRowCount;

        /// <summary>Title of the state region currently shown, or null when the thread is showing
        /// real messages instead of a state.</summary>
        public string StreamStateTitleForTests =>
            _stateRegion != null && _stateRegion.gameObject.activeSelf
                ? _stateRegion.Find("EmptyState_Title")?.GetComponent<Text>()?.text
                : null;

        /// <summary>True only when a WRITABLE composer is offered. Under AD-009 the controls stay
        /// present on locked channels, so presence alone no longer answers this - interactability
        /// does. Every pre-existing gate that asserts this is false on Broadcast/System/DM keeps
        /// its original meaning: no writing is offered there.</summary>
        public bool ComposerVisibleForTests =>
            _composerRoot != null && _composerRoot.activeSelf &&
            _composerInput != null && _composerInput.gameObject.activeSelf &&
            _composerInput.interactable;

        /// <summary>The approved chat.unavailable label, or null when it is not being shown.</summary>
        public string ComposerUnavailableLabelForTests =>
            _composerUnavailableRoot != null && _composerUnavailableRoot.activeSelf
                ? _composerUnavailableRoot.transform.Find("Label")?.GetComponent<Text>()?.text
                : null;

        public bool HostedInSocialDrawerForTests => _hostedInDrawer;

        /// <summary>Text SEND posts. Reads/writes the real composer InputField directly.</summary>
        public string ComposedText
        {
            get => _composerInput != null ? _composerInput.text : string.Empty;
            set { if (_composerInput != null) _composerInput.text = value ?? string.Empty; }
        }

        /// <summary>The channel label the screen opens on (e.g. "Global" or "Guild"), or null for the default first channel.
        /// Set by <see cref="Initialize"/> before the UI is built; an unknown label falls back to the first channel.</summary>
        private string _initialChannelLabel;

        /// <param name="initialChannel">Optional channel label to open on (matched case-insensitively against
        /// <see cref="ChatSocialOpenValues.ChannelLabels"/>); null keeps the existing default. Home's compact chat bar passes the
        /// tab the player tapped (GLOBAL / GUILD).</param>
        public void Initialize(Action onBack, IChatSocialGateway gateway = null, string initialChannel = null)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) { onBack?.Invoke(); return; }
            _onBack = onBack;
        _gateway = gateway ?? (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
            ? (IChatSocialGateway)new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway()
            : new UnityCloudCodeChatSocialGateway());
            _initialChannelLabel = initialChannel;
            BuildUI();
            _ = RefreshUnreadDotsAsync();
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) BuildReviewLayer();      // CR-214 (4): the UX81 chat on demo channels and messages
        }

        // ---- CR-214 (4): UX81_ChatDrawer: channel rows (left), the message stream with portraits and a report popover (centre), the composer (bottom)
        private GameObject _reviewLayer;
        public void SelectReviewChannelForTests(int index) { _reviewChannel = Mathf.Clamp(index, 0, 5); _reviewLimit = ReviewPageSize; BuildReviewLayer(); }
        /// <summary>The ids of the six rail channels in the review layout, in order (World, Guild, Party, System, Trade, Recruitment): their messages come from the gateway like every other channel.</summary>
        private static readonly string[] ReviewChannelIds = { "global", "guild", "party", "system", "trading", "recruitment" };
        private static readonly string[] ReviewChannelNames = { "World", "Guild", "Party", "System", "Trade", "Recruitment" };
        private static readonly string[] ReviewFigures = { "elfangel", "dragon_helm_warrior", "druid", "barbarian", "castle_lady", "elven_high_lord", "conquistador" };
        private int _reviewChannel;

        private void BuildReviewLayer()
        {
            if (_canvasObj == null) return;
            if (_reviewLayer != null) { if (Application.isPlaying) Destroy(_reviewLayer); else DestroyImmediate(_reviewLayer); }
            for (int i = 0; i < _canvasObj.transform.childCount; i++)
            {
                Transform t = _canvasObj.transform.GetChild(i);
                if (t.name == "Btn_Back" || t.name == "Background" || t.name == "SocialKitLayer" || t.name.StartsWith("Header") || t.name == "ChatHeader"
                    || t.name == MyriadOfDragons.Metagame.DemoData.DemoDataTag.TagName) continue;
                t.gameObject.SetActive(false);
            }
            _reviewLayer = new GameObject("ChatReviewLayer", typeof(RectTransform));
            _reviewLayer.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)_reviewLayer.transform);
            Transform r = _reviewLayer.transform;
            UiBackButton.Create(r, BackFromChat, "Btn_Back");      // MT-74: the review layout hides the header and its Back, so the layer carries its own
            Image bdImg = _canvasObj.transform.Find("Background") != null ? _canvasObj.transform.Find("Background").GetComponent<Image>() : null;
            Sprite partial = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/Backdrop_Chat_1920x1080");      // MT-30: the Chat scene backdrop
            if (bdImg == null) { var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(_canvasObj.transform, false); bg.transform.SetAsFirstSibling(); UISharedFoundation.StretchFull((RectTransform)bg.transform); bdImg = bg.GetComponent<Image>(); bdImg.raycastTarget = false; }
            if (partial != null) { bdImg.sprite = partial; bdImg.preserveAspect = false; bdImg.color = Color.white; }
            Color ivory = SocialBoardShell.Ivory, gold = Guild3D.Gold;
            Image pan = Guild3D.Piece(r, "ChatPanel", "MailChat3DV1", "Row_Channel_Dark", 130f, 140f, 1660f, 900f); pan.sprite = null; pan.color = new Color(0.03f, 0.04f, 0.07f, 0.9f);
            string[] chName = { "World", "Guild", "Party", "System", "Trade", "Recruitment" };
            string[] chSub = { StringTable.T("chatsocialpresenter.global_adventurers", "Global adventurers"), StringTable.T("chatsocialpresenter.knights_of_avalor", "Knights of Avalor"), StringTable.T("chatsocialpresenter.your_current_party", "Your current party"), StringTable.T("chatsocialpresenter.game_notifications", "Game notifications"), StringTable.T("chatsocialpresenter.buy_sell_and_barter", "Buy, sell, and barter"), StringTable.T("chatsocialpresenter.find_allies_for_adventures", "Find allies for adventures") };
            string[] chMed = { "Medallion_Channel_World", "Medallion_Channel_Guild", "Medallion_Channel_Battle", "Medallion_Channel_Announce", "Medallion_Channel_Trade", "Medallion_Channel_Banner" };
            for (int i = 0; i < chName.Length; i++)
            {
                int idx = i;
                Button row = Guild3D.PieceButton(r, "ChannelRow_" + i, "MailChat3DV1", "Row_Channel_Dark", 150f, 160f + i * 138f, 460f, 128f, () => { _reviewChannel = idx; _reviewLimit = ReviewPageSize; BuildReviewLayer(); });
                row.GetComponent<Image>().sprite = null; row.GetComponent<Image>().color = i == _reviewChannel ? new Color(0.24f, 0.19f, 0.09f, 0.98f) : new Color(0.07f, 0.08f, 0.13f, 0.94f);      // CR-221: dark rows, no blue bars
                Image mi = new GameObject("Medallion", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); mi.transform.SetParent(row.transform, false);
                mi.sprite = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/" + chMed[i]); mi.preserveAspect = true; mi.raycastTarget = false;
                Guild3D.PlaceTopLeft(mi.rectTransform, 14f, 14f, 100f, 100f);
                Guild3D.Label(row.transform, "Name", chName[i], 132f, 22f, 250f, 40f, 24, i == _reviewChannel ? gold : ivory, true, TextAnchor.MiddleLeft);
                Guild3D.Label(row.transform, "Sub", chSub[i], 132f, 68f, 310f, 34f, 20, new Color(0.84f, 0.82f, 0.74f), false, TextAnchor.MiddleLeft);
            }
            Guild3D.Label(r, "ChannelTitle", chName[_reviewChannel], 640f, 160f, 360f, 52f, 36, gold, true, TextAnchor.MiddleLeft);
            BuildLanguageChips(r);      // MT-82: the language chips switch the channel filter
            Guild3D.Label(r, "ChannelSub", chSub[_reviewChannel], 640f, 212f, 600f, 34f, 22, new Color(0.7f, 0.68f, 0.62f), false, TextAnchor.MiddleLeft);
            var region = new GameObject("ReviewMessages", typeof(RectTransform));
            region.transform.SetParent(r, false);
            Guild3D.PlaceTopLeft((RectTransform)region.transform, 700f, ReviewRegionTop, ReviewRegionWidth, ReviewRegionHeight);
            region.AddComponent<RectMask2D>();      // rows are clipped inside the ornate frame
            _reviewRegion = (RectTransform)region.transform; _reviewKeep = ReviewKeep.Newest;
            _ = FillReviewMessages(_reviewRegion, ReviewChannelIds[_reviewChannel]);
            Image bar = Guild3D.Piece(r, "Composer", "MailChat3DV1", "Bar_Input_Dark", 640f, 950f, 960f, 960f * 111f / 1236f);
            // MT-82: a real composer on the bar (an InputField) and a SEND that posts to the channel on show, through the same send path as the main thread; the status line sits under it
            float barW = 960f, barH = 960f * 111f / 1236f;
            int limit = ChatSocialOpenValues.MaxMessageLength ?? 500;
            InputField input = UISharedFoundation.CreateInputField(r, "ReviewComposerInput", StringTable.T("chatsocialpresenter.type_a_message", "Type a message..."), ivory, new Vector2(680f, barH - 16f), characterLimit: limit);
            input.shouldHideMobileInput = false; input.shouldActivateOnSelect = true;
            Guild3D.PlaceTopLeft(input.GetComponent<RectTransform>(), 656f, 950f + 8f, 764f, barH - 16f);      // the unused left slot is removed; the composer now starts at the bar's left content edge
            Image inputImg = input.GetComponent<Image>();
            inputImg.color = new Color(0f, 0f, 0f, 0.004f); inputImg.raycastTarget = true;
            CanvasRenderer inputCr = inputImg.GetComponent<CanvasRenderer>(); if (inputCr != null) inputCr.cullTransparentMesh = false;
            if (input.placeholder is Text ph) { ph.fontSize = 24; ph.fontStyle = FontStyle.Italic; ph.color = new Color(0.93f, 0.90f, 0.80f, 0.6f); }
            // CR-776 (P776): the sender portrait (x 664 to 718, CR-651) covered the first letters of "TYPE A MESSAGE": the placeholder and the typed text start 64 px further right
            if (input.placeholder != null) { var phr = input.placeholder.rectTransform; phr.offsetMin = new Vector2(phr.offsetMin.x + 64f, phr.offsetMin.y); }
            if (input.textComponent != null) { var tcr = input.textComponent.rectTransform; tcr.offsetMin = new Vector2(tcr.offsetMin.x + 64f, tcr.offsetMin.y); }
            _composerInput = input;
            Text counter = Guild3D.Label(r, "Counter", "0 / " + limit, 1450f, 1040f, 130f, 30f, 22, new Color(0.88f, 0.84f, 0.74f), false, TextAnchor.MiddleRight);
            input.onValueChanged.AddListener(v => { if (counter != null) counter.text = v.Length + " / " + limit; });
            BuildComposerSlots(r, input);
            Button send = Guild3D.PieceButton(r, "Btn_Send", "MailChat3DV1", "Button_Send_Normal", 1630f, 944f, 150f, 78f, () => _ = SendFromReviewLayerAsync());
            TouchTarget.Expand(send);
            Guild3D.Label(r, "ReviewStatus", _reviewStatus ?? string.Empty, 640f, 1040f, 780f, 30f, 22, Guild3D.Gold, false, TextAnchor.MiddleLeft);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource);
            GuildKit.MoveDemoTagTopRight(_canvasObj.transform);
#endif
        }

        private string _reviewStatus;

        // The ornate frame's eagle ornament ends near y 385 and its inner panel ends near y 915: messages live in this box only.
        private const float ReviewRegionTop = 392f, ReviewRegionWidth = 980f, ReviewRegionHeight = 532f;
        private const float ReviewRowGap = 4f, ReviewRowMin = 66f, ReviewLineHeight = 28f, ReviewCharsPerLine = 46f;
        private const float ReviewTextWidth = 760f;      // the message text column; the translate and report buttons sit to its right
        private const int ReviewPageSize = 20;

        private static float ReviewWeightedLength(string text)
        {
            float n = 0f;
            if (string.IsNullOrEmpty(text)) return n;
            foreach (char c in text) n += c >= 0x2E80 ? 1.8f : 1f;      // CJK glyphs are about twice as wide as Latin ones
            return n;
        }

        private static int ReviewLinesFor(string text) => Mathf.Max(1, Mathf.CeilToInt(ReviewWeightedLength(text) / ReviewCharsPerLine));

        /// <summary>Row height for a message: name line on top, then one line per ~46 characters of wrapped text. Pure arithmetic, so it can be tested.</summary>
        public static float ReviewRowHeightFor(string text) => ReviewRowHeightFor(text, null);

        /// <summary>Same, plus the translation block (translated text and the Show original line) when one is shown under the message.</summary>
        public static float ReviewRowHeightFor(string text, string translated)
        {
            float h = 34f + ReviewLinesFor(text) * ReviewLineHeight + 4f;
            if (!string.IsNullOrEmpty(translated)) h += 6f + ReviewLinesFor(translated) * ReviewLineHeight + 34f;
            return Mathf.Max(ReviewRowMin, h);
        }

        private async Task SendFromReviewLayerAsync()
        {
            if (_composerInput == null) return;
            _selectedChannelId = ReviewChannelIds[_reviewChannel];
            _selectedChannelLabel = ReviewChannelNames[_reviewChannel];
            string draft = _composerInput.text;
            await SendComposedAsync();
            _reviewStatus = _statusText != null ? _statusText.text : string.Empty;
            if (_canvasObj == null) return;
            BuildReviewLayer();
            if (_composerInput != null && !string.IsNullOrEmpty(draft) && !string.IsNullOrEmpty(_reviewStatus) && _reviewStatus != "Sent.") _composerInput.text = draft;      // a failed send keeps the draft
        }

        /// <summary>MT-82: ALL plus one chip per offered language, right of the channel title. A chip sets the filter and redraws the channel; the chosen chip is lit.</summary>
        private const float SafeRight = 1856f;

        private void BuildLanguageChips(Transform r)
        {
            var codes = new List<string> { string.Empty };
            foreach (string[] c in StringTable.Choices) codes.Add(c[0]);
            const float gap = 4f, x0 = 1020f, y = 162f, h = 56f;      // CR-621: 56 px touch height
            float w = Mathf.Clamp((SafeRight - x0 - gap * (codes.Count - 1)) / codes.Count, 44f, 72f);      // R4 audit 5: the whole chip row ends inside the safe area (x <= 1856)
            for (int i = 0; i < codes.Count; i++)
            {
                string code = codes[i];
                bool on = string.Equals(ChatLanguageFilter.Code, code, System.StringComparison.Ordinal);
                Button chip = Guild3D.PieceButton(r, "Btn_ChatLang_" + (i == 0 ? "all" : code), "MailChat3DV1", "Row_Channel_Dark", x0 + i * (w + gap), y, w, h, () => { ChatLanguageFilter.Code = code; BuildReviewLayer(); });
                Image chipImg = chip.GetComponent<Image>();      // P2541: the approved MailChat3DV1 Tab_Selected / Tab_Normal plates instead of flat tinted rectangles
                Sprite tabSprite = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/" + (on ? "Tab_Selected" : "Tab_Normal"));
                if (tabSprite != null) { chipImg.sprite = tabSprite; chipImg.type = tabSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; chipImg.color = Color.white; }
                else { chipImg.sprite = null; chipImg.color = on ? new Color(0.30f, 0.22f, 0.06f, 0.95f) : new Color(1f, 1f, 1f, 0.08f); }
                string label = i == 0 ? StringTable.T("chatsocialpresenter.lang_all", "ALL") : ChatLanguageFilter.ShortLabel(code);
                Text chipText = Guild3D.Label(chip.transform, "Text", label, 0f, 0f, w, h, 22, on ? Guild3D.Gold : SocialBoardShell.Ivory, true); chipText.resizeTextForBestFit = true; chipText.resizeTextMinSize = 16; chipText.resizeTextMaxSize = 22; chipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        // ---- Chat history, day separators, load earlier, per-message translation (review / closed-test layout) ----
        private enum ReviewKeep { Newest, ShiftByGrowth, SameOffset }
        private int _reviewLimit = ReviewPageSize;
        private RectTransform _reviewRegion;
        private List<ChatMessageDto> _reviewMessages = new List<ChatMessageDto>();      // visible messages of the open channel, oldest first
        private bool _reviewHasMore, _reviewLoading;
        private ReviewKeep _reviewKeep = ReviewKeep.Newest;
        private float _reviewKeepTotal, _reviewKeepY;
        private readonly Dictionary<string, string> _reviewTranslations = new Dictionary<string, string>();      // "id|language" -> translated text
        private readonly HashSet<string> _reviewShownTranslations = new HashSet<string>();
        private int _reviewBuiltFrame;

        private static string TranslationKey(ChatMessageDto m) => (m != null ? m.id : string.Empty) + "|" + ChatTranslation.TargetLanguage();

        /// <summary>The number of messages the open channel currently loads (grows by one page per Load earlier).</summary>
        public int ReviewLoadedLimitForTests => _reviewLimit;
        public bool ReviewHasEarlierForTests => _reviewHasMore;
        public void LoadEarlierForTests() { LoadEarlierReview(); }

        /// <summary>Day label of a message time: Today, Yesterday, else "Sat 8 Nov" (UTC, like the time stamps).</summary>
        public static string DayLabelFor(long sentUtcMs, long nowUtcMs)
        {
            if (sentUtcMs <= 0L) return string.Empty;
            System.DateTime d = System.DateTimeOffset.FromUnixTimeMilliseconds(sentUtcMs).UtcDateTime.Date;
            System.DateTime today = System.DateTimeOffset.FromUnixTimeMilliseconds(nowUtcMs).UtcDateTime.Date;
            if (d == today) return StringTable.T("chatsocialpresenter.day_today", "Today");
            if (d == today.AddDays(-1)) return StringTable.T("chatsocialpresenter.day_yesterday", "Yesterday");
            return d.ToString("ddd d MMM", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string DayKeyOf(ChatMessageDto m) => m != null && m.sentUtcMs > 0L ? System.DateTimeOffset.FromUnixTimeMilliseconds(m.sentUtcMs).UtcDateTime.ToString("yyyyMMdd") : string.Empty;

        /// <summary>Fills the review layer's message area from the gateway: the recent messages (scrollable), oldest first, blocked players left out, with day separators, a Load earlier row when older messages exist, and a translate and report button per message; an empty channel and a failed read each show the shared empty state.</summary>
        private async Task FillReviewMessages(RectTransform region, string channelId)
        {
            FetchChatHistoryGatewayResult res = null;
            _reviewLoading = true;
            // one extra message is asked for: it only tells whether older ones exist
            try { res = await _gateway.FetchChannelHistoryAsync(channelId, _reviewLimit + 1, Token).ConfigureAwait(true); } catch (System.Exception) { }
            _reviewLoading = false;
            if (region == null) return;
            if (res == null || !res.success || res.messages == null)
            {
                UIEmptyState.Build(region, EmptyStateKind.Actionable, ErrorTitle, ErrorBody, null, RetryLabel, () => BuildReviewLayer());
                return;
            }
            List<ChatMessageDto> all = res.messages.Where(message => message != null && !string.IsNullOrWhiteSpace(message.text)).ToList();      // the gateway answers newest first
            _reviewHasMore = all.Count > _reviewLimit;
            if (_reviewHasMore) all = all.Take(_reviewLimit).ToList();
            var visible = ChatLanguageFilter.Apply(MyriadOfDragons.Social.BlockedPlayers.Visible(all, m => m != null ? m.senderAccountId : null), ChatLanguageFilter.Code);
            visible.Reverse();      // a thread reads oldest first
            _reviewMessages = visible;
            if (visible.Count == 0 && !_reviewHasMore)
            {
                UIEmptyState.Build(region, EmptyStateKind.Waiting, EmptyTitle, $"Messages sent in {ReviewChannelNames[_reviewChannel]} appear here.", null, null, null);
                return;
            }
            RenderReviewRows(region);
        }

        private void LoadEarlierReview()
        {
            if (_reviewLoading || !_reviewHasMore || _reviewRegion == null) return;
            Transform content = _reviewRegion.Find("MessageContent");
            _reviewKeep = ReviewKeep.ShiftByGrowth;
            _reviewKeepTotal = content != null ? ((RectTransform)content).rect.height : 0f;
            _reviewKeepY = content != null ? ((RectTransform)content).anchoredPosition.y : 0f;
            _reviewLimit += ReviewPageSize;
            _ = FillReviewMessages(_reviewRegion, ReviewChannelIds[_reviewChannel]);
        }

        private void RerenderReviewKeepingPlace()
        {
            if (_reviewRegion == null) return;
            Transform content = _reviewRegion.Find("MessageContent");
            _reviewKeep = ReviewKeep.SameOffset;
            _reviewKeepY = content != null ? ((RectTransform)content).anchoredPosition.y : 0f;
            RenderReviewRows(_reviewRegion);
        }

        private void SetReviewStatusText(string text)
        {
            _reviewStatus = text;
            Transform t = _reviewLayer != null ? _reviewLayer.transform.Find("ReviewStatus") : null;
            Text label = t != null ? t.GetComponent<Text>() : null;
            if (label != null) label.text = text ?? string.Empty;
        }

        private async Task ToggleReviewTranslationAsync(ChatMessageDto m)
        {
            if (m == null) return;
            string key = TranslationKey(m);
            if (_reviewShownTranslations.Contains(key)) { _reviewShownTranslations.Remove(key); RerenderReviewKeepingPlace(); return; }      // Show original (and the translate button) hide the translation again
            if (!_reviewTranslations.ContainsKey(key))
            {
                string result = null;
                try { result = await ChatTranslation.TranslateAsync(m.text); } catch (System.Exception) { }
                if (_canvasObj == null || _reviewRegion == null) return;
                if (string.IsNullOrEmpty(result)) { SetReviewStatusText(StringTable.T("chatsocialpresenter.translation_unavailable", "Translation is not available right now.")); return; }
                _reviewTranslations[key] = result;
            }
            _reviewShownTranslations.Add(key);
            RerenderReviewKeepingPlace();
        }

        /// <summary>Draws the loaded messages into a fresh scrolling MessageContent under <paramref name="region"/> (the previous one is removed).</summary>
        private void RenderReviewRows(RectTransform region)
        {
            Transform old = region.Find("MessageContent");
            if (old != null) { old.name = "MessageContent_old"; old.gameObject.SetActive(false); if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }
            Color ivory = SocialBoardShell.Ivory;
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // items: an optional Load earlier row, then (day separator, message) in reading order
            var items = new List<ReviewItem>();
            if (_reviewHasMore) items.Add(new ReviewItem { kind = 0, h = 60f });
            string lastDay = null;
            foreach (ChatMessageDto m in _reviewMessages)
            {
                string day = DayKeyOf(m);
                if (!string.IsNullOrEmpty(day) && day != lastDay) { items.Add(new ReviewItem { kind = 1, text = DayLabelFor(m.sentUtcMs, now), h = 40f }); lastDay = day; }
                string tr = null;
                if (!_ownMessageIds.Contains(m.id) && _reviewShownTranslations.Contains(TranslationKey(m))) _reviewTranslations.TryGetValue(TranslationKey(m), out tr);
                items.Add(new ReviewItem { kind = 2, msg = m, text = m.text, translated = tr, h = ReviewRowHeightFor(m.text, tr) });
            }
            float total = 0f;
            for (int k = 0; k < items.Count; k++) total += items[k].h + (k > 0 ? ReviewRowGap : 0f);

            Image regionHit = region.GetComponent<Image>() != null ? region.GetComponent<Image>() : region.gameObject.AddComponent<Image>();
            regionHit.color = new Color(0f, 0f, 0f, 0.004f); regionHit.raycastTarget = true;
            CanvasRenderer regionCr = regionHit.GetComponent<CanvasRenderer>(); if (regionCr != null) regionCr.cullTransparentMesh = false;
            var contentGo = new GameObject("MessageContent", typeof(RectTransform));
            contentGo.transform.SetParent(region, false);
            RectTransform content = (RectTransform)contentGo.transform;
            Guild3D.PlaceTopLeft(content, 0f, 0f, ReviewRegionWidth, Mathf.Max(total, ReviewRegionHeight));
            ScrollRect sr = region.GetComponent<ScrollRect>();
            if (sr == null)
            {
                sr = region.gameObject.AddComponent<ScrollRect>();
                sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.inertia = false; sr.scrollSensitivity = 30f;
                // scrolling to the very top loads the previous page (the Load earlier row does the same on a tap)
                sr.onValueChanged.AddListener(v => { if (_reviewHasMore && !_reviewLoading && v.y >= 0.995f && Time.frameCount - _reviewBuiltFrame > 3 && sr.content != null && sr.content.rect.height > ReviewRegionHeight + 1f) LoadEarlierReview(); });
            }
            sr.viewport = region; sr.content = content;
            float maxY = Mathf.Max(0f, total - ReviewRegionHeight);
            float y;
            switch (_reviewKeep)
            {
                case ReviewKeep.ShiftByGrowth: y = _reviewKeepY + (total - _reviewKeepTotal); break;
                case ReviewKeep.SameOffset: y = _reviewKeepY; break;
                default: y = maxY; break;      // open on the newest messages
            }
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, maxY));
            _reviewKeep = ReviewKeep.SameOffset;
            _reviewBuiltFrame = Time.frameCount;

            Transform parent = content;
            float rowY = 0f;
            int msgIndex = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ReviewItem it = items[i];
                float rowH = it.h;
                if (it.kind == 0)
                {
                    Button more = Guild3D.PieceButton(parent, "Btn_LoadEarlier", "MailChat3DV1", "Row_Message_Dark", (ReviewRegionWidth - 320f) * 0.5f, rowY + 2f, 320f, 56f, () => LoadEarlierReview());
                    more.GetComponent<Image>().sprite = null; more.GetComponent<Image>().color = new Color(0.30f, 0.22f, 0.06f, 0.9f);
                    Guild3D.Label(more.transform, "Text", StringTable.T("chatsocialpresenter.load_earlier", "LOAD EARLIER"), 0f, 0f, 320f, 56f, 22, Guild3D.Gold, true);
                }
                else if (it.kind == 1)
                {
                    Color line = new Color(0.72f, 0.62f, 0.38f, 0.45f);
                    float mid = ReviewRegionWidth * 0.5f;
                    float[] segFrom = { 20f, mid + 130f }, segTo = { mid - 130f, ReviewRegionWidth - 20f };
                    for (int sg = 0; sg < 2; sg++)
                    {
                        Image rule = new GameObject("DayRule", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); rule.transform.SetParent(parent, false);
                        rule.color = line; rule.raycastTarget = false;
                        Guild3D.PlaceTopLeft(rule.rectTransform, segFrom[sg], rowY + rowH * 0.5f, segTo[sg] - segFrom[sg], 2f);
                    }
                    Guild3D.Label(parent, "DaySeparator", it.text, mid - 120f, rowY, 240f, rowH, 22, new Color(0.88f, 0.78f, 0.50f), true);
                }
                else
                {
                    ChatMessageDto m = it.msg;
                    bool own = _ownMessageIds.Contains(m.id);
                    string alias = own ? "You" : AliasOf(m);
                    // One row: portrait left, name + time on the first line, the message wrapped below it (then the translation, when shown), buttons at the right edge. All boxes are pixels inside the row.
                    Image row = Guild3D.Piece(parent, "MessageRow_" + msgIndex, "MailChat3DV1", "Row_Message_Dark", 0f, rowY, ReviewRegionWidth, rowH);
                    msgIndex++;
                    row.sprite = null; row.color = new Color(1f, 1f, 1f, 0.05f);
                    Image pi = new GameObject("Portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); pi.transform.SetParent(row.transform, false);
                    int hash = 0; foreach (char c in m.senderAccountId ?? string.Empty) hash = unchecked(hash * 31 + c);
                    pi.sprite = Resources.Load<Sprite>("UI/Standees/Figures3D/" + ReviewFigures[(hash & 0x7FFFFFFF) % ReviewFigures.Length]); pi.preserveAspect = true; pi.raycastTarget = false;
                    Guild3D.PlaceTopLeft(pi.rectTransform, 6f, 4f, 62f, 58f);
                    Guild3D.Label(row.transform, "Name", alias, 80f, 2f, 420f, 32f, 22, new Color(0.55f, 0.75f, 1f), true, TextAnchor.MiddleLeft);
                    Guild3D.Label(row.transform, "Time", TimestampFor(m), 700f, 2f, 140f, 32f, 20, new Color(0.78f, 0.76f, 0.70f), false, TextAnchor.MiddleRight);
                    float origH = ReviewLinesFor(m.text) * ReviewLineHeight + 4f;
                    Guild3D.Label(row.transform, "Text", m.text, 80f, 34f, ReviewTextWidth, origH, 24, ivory, false, TextAnchor.UpperLeft);
                    if (!own)
                    {
                        ChatMessageDto msg = m; string who = alias;
                        bool shown = !string.IsNullOrEmpty(it.translated);
                        if (ChatTranslation.Available)
                        {
                            Button tb = Guild3D.PieceButton(row.transform, "Btn_Translate", "MailChat3DV1", "Row_Message_Dark", 848f, 6f, 56f, 56f, () => _ = ToggleReviewTranslationAsync(msg));
                            tb.GetComponent<Image>().sprite = null; tb.GetComponent<Image>().color = shown ? new Color(0.30f, 0.22f, 0.06f, 0.9f) : new Color(1f, 1f, 1f, 0.004f);
                            MyriadOfDragons.UI.MicroIcons.AddTo(tb.transform, "Icon", MyriadOfDragons.UI.MicroIcon.Translate, 32f, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f));
                        }
                        Button rb = Guild3D.PieceButton(row.transform, "Btn_Report", "MailChat3DV1", "Row_Message_Dark", 912f, 6f, 56f, 56f, () => ReportBlockModal.Show(gameObject, who, msg.text, TimestampFor(msg), msg.senderAccountId));
                        rb.GetComponent<Image>().sprite = null; rb.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);
                        MyriadOfDragons.UI.MicroIcons.AddTo(rb.transform, "Icon", MyriadOfDragons.UI.MicroIcon.Report, 32f, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f));
                        if (shown)
                        {
                            float ty = 34f + origH + 6f;
                            Guild3D.Label(row.transform, "Translation", it.translated, 80f, ty, ReviewTextWidth, ReviewLinesFor(it.translated) * ReviewLineHeight, 24, new Color(0.96f, 0.86f, 0.56f), false, TextAnchor.UpperLeft);
                            float ly = ty + ReviewLinesFor(it.translated) * ReviewLineHeight + 2f;
                            Button orig = Guild3D.PieceButton(row.transform, "Btn_ShowOriginal", "MailChat3DV1", "Row_Message_Dark", 80f, ly, 220f, 30f, () => _ = ToggleReviewTranslationAsync(msg));
                            orig.GetComponent<Image>().sprite = null; orig.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
                            Guild3D.Label(orig.transform, "Text", StringTable.T("chatsocialpresenter.show_original", "Show original"), 0f, 0f, 220f, 30f, 22, Guild3D.Gold, true);
                            string tag = StringTable.T("chatsocialpresenter.machine_translation", "Machine translation");
                            Guild3D.Label(row.transform, "TranslationTag", tag, 312f, ly, 520f, 30f, 22, new Color(0.78f, 0.76f, 0.70f), false, TextAnchor.MiddleLeft);
                        }
                    }
                }
                rowY += rowH + ReviewRowGap;
            }
        }

        private sealed class ReviewItem { public int kind; public ChatMessageDto msg; public string text, translated; public float h; }      // kind 0 = Load earlier, 1 = day separator, 2 = message

        private static string[] QuickPhrases => new[] {
            StringTable.T("chatsocialpresenter.quick_good_luck", "Good luck!"),
            StringTable.T("chatsocialpresenter.quick_thanks", "Thank you!"),
            StringTable.T("chatsocialpresenter.quick_well_played", "Well played!") };
        private int _quickPhraseIndex;

        /// <summary>The composer bar bakes three empty square frames. Each gets an opaque plate in the bar's tone so none shows empty: the left one stays a plain cover (nothing to put there),
        /// the right two are real controls - QUICK appends the next stock phrase to the draft, CLEAR empties it.</summary>
        private void BuildComposerSlots(Transform r, InputField input)
        {
            Color plate = new Color(0.04f, 0.055f, 0.10f, 1f), edge = new Color(0.72f, 0.58f, 0.28f, 0.8f);
            const float actionW = 90f, actionH = 70f, actionGap = 24f;      // CR-481: QUICK / CLEAR breathe (24 px apart); the pair still ends at the same x
            const float actionX = 1408f;
            Button quick = Guild3D.PieceButton(r, "Btn_ComposerQuick", "MailChat3DV1", "Bar_Input_Dark", actionX, 958f, actionW, actionH, () =>
            {
                if (input == null) return;
                string[] phrases = QuickPhrases; string phrase = phrases[_quickPhraseIndex++ % phrases.Length];
                string cur = input.text ?? string.Empty;
                input.text = cur.Length == 0 ? phrase : cur + (cur.EndsWith(" ") ? string.Empty : " ") + phrase;
            });
            quick.GetComponent<Image>().sprite = null; quick.GetComponent<Image>().color = plate; AddSlotEdge(quick.gameObject, edge);
            Text quickText = Guild3D.Label(quick.transform, "Text", StringTable.T("chatsocialpresenter.quick", "QUICK"), 0f, 0f, actionW, actionH, 18, Guild3D.Gold, true);
            quickText.resizeTextForBestFit = true; quickText.resizeTextMinSize = 18; quickText.resizeTextMaxSize = 22; quickText.horizontalOverflow = HorizontalWrapMode.Wrap; quickText.verticalOverflow = VerticalWrapMode.Truncate;
            float clearX = actionX + actionW + actionGap;
            Button clear = Guild3D.PieceButton(r, "Btn_ComposerClear", "MailChat3DV1", "Bar_Input_Dark", clearX, 958f, actionW, actionH, () => { if (input != null) input.text = string.Empty; });
            clear.GetComponent<Image>().sprite = null; clear.GetComponent<Image>().color = plate; AddSlotEdge(clear.gameObject, edge);
            Text clearText = Guild3D.Label(clear.transform, "Text", StringTable.T("chatsocialpresenter.clear", "CLEAR"), 0f, 0f, actionW, actionH, 18, Guild3D.Gold, true);
            clearText.resizeTextForBestFit = true; clearText.resizeTextMinSize = 18; clearText.resizeTextMaxSize = 22; clearText.horizontalOverflow = HorizontalWrapMode.Wrap; clearText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static void AddSlotEdge(GameObject go, Color c)
        {
            Outline o = go.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(2f, -2f);
        }

        // ---- MS-55 (D101): per-channel unread dots from a session-only last-seen marker (ChatUnreadTracker). Each OTHER channel's newest message is read once when the drawer opens.
        private async Task RefreshUnreadDotsAsync()
        {
            string[] channels = ChatSocialOpenValues.ChannelLabels;
            for (int i = 0; i < channels.Length; i++)
            {
                if (IsUnavailableChannel(channels[i])) continue;
                string id = ChannelIdFor(channels[i]);
                if (id == _selectedChannelId) continue;
                try
                {
                    FetchChatHistoryGatewayResult r = await _gateway.FetchChannelHistoryAsync(id, 1, Token).ConfigureAwait(true);
                    if (_canvasObj == null) return; // torn down meanwhile
                    long newest = 0;
                    if (r != null && r.success && r.messages != null)
                        foreach (ChatMessageDto m in r.messages) if (m != null && m.sentUtcMs > newest) newest = m.sentUtcMs;
                    ChatUnreadTracker.Observe(id, newest);
                }
                catch (System.Exception) { /* an unreadable channel simply shows no dot */ }
            }
            ApplyUnreadDots();
        }

        private void ApplyUnreadDots()
        {
            if (_canvasObj == null) return;
            Transform rail = _canvasObj.transform.Find("ChannelRail");
            if (rail == null) return;
            string[] channels = ChatSocialOpenValues.ChannelLabels;
            for (int i = 0; i < rail.childCount && i < channels.Length; i++)
            {
                Transform dot = rail.GetChild(i).Find("UnreadDot");
                if (dot != null) dot.gameObject.SetActive(ChatUnreadTracker.HasUnread(ChannelIdFor(channels[i])));
            }
        }

        private int InitialChannelIndex()
        {
            string[] labels = ChatSocialOpenValues.ChannelLabels;
            if (!string.IsNullOrEmpty(_initialChannelLabel))
                for (int i = 0; i < labels.Length; i++)
                    if (string.Equals(labels[i], _initialChannelLabel, System.StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        public ChatSocialActionResult SendMessageForTests()
        {
            var r = ChatSocialOpenValues.TrySendMessage();
            SetStatus(r.Message);
            return r;
        }

        public Task<PostChatMessageGatewayResult> SendComposedForTests() => SendComposedAsync();

        public Task<FetchChatHistoryGatewayResult> RefreshHistoryForTests() => RefreshHistoryAsync();

        public void SelectChannelForTests(int index) => SelectChannel(index);

        // ------------------------------------------------------------------ build

        private void BuildUI()
        {
            TeardownUI();
            _cts = new CancellationTokenSource();

            // Kills any stranded metagame canvas, including a previous ChatSocialCanvas, so a re-open can never stack two of this screen.
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            _hostedInDrawer = DetectHostDrawer();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(DesignWidth, DesignHeight));
            _canvasObj = canvas.gameObject;
            CinzelScreenSkin.Attach(_canvasObj); // MS-24: Cinzel face, 22 px floor
            // Above the host drawer (sortingOrder 20) when hosted: its dimmer is a full-screen raycast target.
            canvas.sortingOrder = _hostedInDrawer ? 22 : 12;

            // Neutral dark parent, then the ONE shared Social board shell, then runtime content on its wells.
            GameObject backing = new GameObject("BackgroundBacking", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(backing.GetComponent<RectTransform>());
            Image backingImg = backing.GetComponent<Image>();
            backingImg.color = new Color(0.04f, 0.05f, 0.07f, 1f);
            backingImg.raycastTarget = false;
            SocialBoardShell.AddShell(_canvasObj.transform, SocialScreen.Chat);

            BuildHeader();
            BuildChannelRail();
            BuildStreamColumn();
            BuildContextColumn();
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddPopIn(_canvasObj);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource);
#endif

            if (ChatSocialOpenValues.ChannelLabels.Length > 0)
            {
                SelectChannel(InitialChannelIndex());
            }
        }

        private static readonly Color Bronze = new Color(0.86f, 0.74f, 0.48f, 1f);
        private static readonly Color Ivory = SocialBoardShell.Ivory;

        private Text MakeText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color, bool bold) =>
            SocialBoardShell.MakeText(parent, name, content, size, anchor, color, bold);

        /// <summary>True when this screen is running as a tab inside Home's Social drawer. Read
        /// only — the drawer object is never modified from here.</summary>
        private static bool DetectHostDrawer()
        {
            GameObject drawer = GameObject.Find(HostDrawerObjectName);
            return drawer != null && drawer.GetComponent<Canvas>() != null;
        }

        /// <summary>MT-74: Back from Chat, from its Back button and from Esc / Android back.</summary>
        private void BackFromChat()
        {
            if (_canvasObj == null) return;
            TeardownUI();
            _onBack?.Invoke();
        }

        private void Update()
        {
            if (_canvasObj != null && _canvasObj.activeInHierarchy && !_hostedInDrawer && Input.GetKeyDown(KeyCode.Escape)) BackFromChat();
        }

        private void BuildHeader()
        {
            GameObject builtCanvas = _canvasObj;
            Transform host = SocialBoardShell.BuildHeader(_canvasObj.transform, "ChatSocialHeader", StringTable.T("chatsocialpresenter.chat", "CHAT"),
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
            if (title != null) SocialBoardShell.PlaceIn((RectTransform)title, new Vector4(292f, 12f, 300f, 64f), SocialBoardShell.Header);

            SocialKit.QuietHeader(host); // the drawer's CHAT / MAIL / FRIENDS header replaces the screen title (owner rule D34)
            { Transform selfLine = host.Find("SelfIdentity"); if (selfLine != null) { Text st = selfLine.GetComponent<Text>(); if (st != null) { st.font = HomeArtBoundLayout.CinzelRegular(); UISharedFoundation.ApplyTextShadow(st); } } }      // P2650: serif like Mail
            _statusText = MakeText(host, "StatusLine", ChatSocialOpenValues.PlayerStatus, 22, TextAnchor.MiddleRight, Color.white, true);
            SocialBoardShell.PlaceIn(_statusText.rectTransform, SocialBoardShell.PlayerWell, SocialBoardShell.Header);
            _statusText.gameObject.SetActive(false); // status stays readable via StatusTextForTests; nothing extra is drawn
        }

        // The seven channels are picked in the right detail column (the left rail belongs to Chat / Mail / Friends).
        private const float ChannelRowPitch = 103f, ChannelRowHeight = 100f;

        private static string ChannelIconPiece(string channel)
        {
            switch (channel)
            {
                case "Guild": return "Chat_ChannelIcon_Guild";
                case "Global": return "Chat_ChannelIcon_Global";
                case "Trading": return "Chat_ChannelIcon_Trading";
                case "Event": return "Chat_ChannelIcon_Event";
                case "Broadcast": return "Chat_ChannelIcon_Broadcast";
                case "System": return "Chat_ChannelIcon_System";
                default: return null;
            }
        }

        private static void AddChannelIcon(Transform row, string channel, Vector4 rowBox)
        {
            string piece = ChannelIconPiece(channel);
            Image icon;
            if (!string.IsNullOrEmpty(piece))
            {
                icon = SocialKit.AddIn(row, "ChannelIcon", piece,
                    new Vector4(rowBox.x + 18f, rowBox.y + 17f, 66f, 66f), rowBox);
            }
            else
            {
                GameObject go = new GameObject("ChannelIcon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(row, false);
                icon = go.GetComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("UI/MailChat3DV1/pieces/Medallion_Channel_Banner");
                icon.color = icon.sprite != null ? Color.white : Color.clear;
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                SocialBoardShell.PlaceIn(icon.rectTransform,
                    new Vector4(rowBox.x + 18f, rowBox.y + 17f, 66f, 66f), rowBox);
            }
            icon.preserveAspect = true;
        }

        private void BuildChannelRail()
        {
            GameObject rail = new GameObject("ChannelRail", typeof(RectTransform));
            rail.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(rail.GetComponent<RectTransform>(), SocialBoardShell.DetailBody);
            Vector4 railBox = SocialBoardShell.DetailBody;

            string[] channels = ChatSocialOpenValues.ChannelLabels;
            for (int i = 0; i < channels.Length; i++)
            {
                int idx = i;
                GameObject row = new GameObject($"Channel_{channels[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                row.transform.SetParent(rail.transform, false);
                Image img = row.GetComponent<Image>();
                img.color = new Color(0.35f, 0.75f, 0.85f, 0f);   // selection tint (alpha 0 idle); the row is the hit target
                Button btn = row.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectChannel(idx));
                Vector4 rowBox = new Vector4(railBox.x, railBox.y + i * ChannelRowPitch, railBox.z, ChannelRowHeight);
                SocialBoardShell.PlaceIn(row.GetComponent<RectTransform>(), rowBox, railBox);

                // Approved channel glyphs make the rail scannable without repeating the same mail emblem.
                SocialKit.EnsureRowPlate(row.transform, "Chat_ChannelRow_Normal_Empty", "Chat_ChannelRow_Selected_Empty", false, false);
                SocialKit.AddIn(row.transform, "KitArrow", "Chat_ChannelRow_Arrow", new Vector4(rowBox.x + 397f, rowBox.y + (rowBox.w - 34f) * 0.5f, 28f, 34f), rowBox);
                AddChannelIcon(row.transform, channels[i], rowBox);

                GameObject rule = new GameObject("Rule", typeof(RectTransform), typeof(Image));
                rule.transform.SetParent(row.transform, false);
                RectTransform rr = rule.GetComponent<RectTransform>();
                rr.anchorMin = new Vector2(0.03f, 0f); rr.anchorMax = new Vector2(0.97f, 0f);
                rr.offsetMin = Vector2.zero; rr.offsetMax = new Vector2(0f, 2f);
                Image ri = rule.GetComponent<Image>();
                ri.color = new Color(0.72f, 0.62f, 0.38f, 0f); // the kit plate carries the row edge
                ri.raycastTarget = false;

                Image unreadDot = SocialKit.AddIn(row.transform, "UnreadDot", "Mail_UnreadDot", new Vector4(rowBox.x + 328f, rowBox.y + 10f, 22f, 22f), rowBox);      // P2659: left of the chevron
                unreadDot.gameObject.SetActive(false);
                Text label = MakeText(row.transform, "Label", channels[i], 26, TextAnchor.MiddleLeft, Ivory, true);
                label.font = HomeArtBoundLayout.CinzelBold();
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = 26; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                SocialBoardShell.PlaceIn(label.rectTransform, new Vector4(rowBox.x + 98f, rowBox.y + 10f, 252f, 42f), rowBox);

                // Capability sub-line instead of an unread badge (an unread count is a backend claim this screen cannot make).
                Text sub = MakeText(row.transform, "State", ChannelStateLabel(channels[i]), 20, TextAnchor.MiddleLeft, new Color(0.75f, 0.73f, 0.66f), false);
                sub.font = HomeArtBoundLayout.CinzelRegular();      // P2659: serif like the rest of the row
                sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 18; sub.resizeTextMaxSize = 20; sub.horizontalOverflow = HorizontalWrapMode.Wrap; sub.verticalOverflow = VerticalWrapMode.Truncate;
                SocialBoardShell.PlaceIn(sub.rectTransform, new Vector4(rowBox.x + 98f, rowBox.y + 54f, 286f, 34f), rowBox);

                // Selection is carried by a marker glyph as well as the tint, because colour alone is not an accessible state signal.
                Text marker = MakeText(row.transform, "SelectionMarker", string.Empty, 22, TextAnchor.MiddleCenter, UIFrozenTokens.ColorAccentCyan, true);
                marker.enabled = false; // the kit's selected plate carries the state; the text value stays for the state read-back
                SocialBoardShell.PlaceIn(marker.rectTransform, new Vector4(rowBox.x + 354f, rowBox.y, 40f, rowBox.w), rowBox);
            }
        }

        private void BuildStreamColumn()
        {
            // Detail header well: the open channel's name (and disposition). Not a second message bar.
            GameObject bar = new GameObject("ChannelBar", typeof(RectTransform));
            bar.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(bar.GetComponent<RectTransform>(), SocialBoardShell.DetailHeader);
            _channelBarText = MakeText(bar.transform, "Label", string.Empty, 34, TextAnchor.MiddleCenter, Ivory, true);
            UISharedFoundation.StretchFull(_channelBarText.rectTransform);

            GameObject scrollObj = new GameObject("MessageStream", typeof(RectTransform), typeof(Image), typeof(ChatStreamScrollRect));
            scrollObj.transform.SetParent(_canvasObj.transform, false);
            _threadScrollObj = scrollObj;
            SocialBoardShell.Place(scrollObj.GetComponent<RectTransform>(), SocialBoardShell.ListRows);      // R4: inside the kit frame (it was the review layout's box, which stood above the frame and under the wing crest)
            Image scrollBg = scrollObj.GetComponent<Image>();
            // The visible surface is the shell's own list column; this Image is only the scroll drag hit-target.
            scrollBg.color = new Color(0f, 0f, 0f, 0f);
            scrollBg.raycastTarget = true;

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            Image viewportImg = viewportObj.GetComponent<Image>();
            viewportImg.color = new Color(1f, 1f, 1f, 0.02f);
            viewportObj.GetComponent<Mask>().showMaskGraphic = false;
            _threadViewport = viewportObj.GetComponent<RectTransform>();
            _threadViewport.anchorMin = Vector2.zero;
            _threadViewport.anchorMax = Vector2.one;
            _threadViewport.offsetMin = new Vector2(12f, 8f);
            _threadViewport.offsetMax = new Vector2(-12f, -8f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _threadContent = contentObj.GetComponent<RectTransform>();
            _threadContent.anchorMin = new Vector2(0f, 1f);
            _threadContent.anchorMax = new Vector2(1f, 1f);
            _threadContent.pivot = new Vector2(0.5f, 1f);
            _threadContent.anchoredPosition = Vector2.zero;
            _threadContent.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentObj.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childAlignment = TextAnchor.UpperLeft;

            ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObj.GetComponent<ScrollRect>();
            scroll.viewport = _threadViewport;
            scroll.content = _threadContent;
            // Presentation-scroll contract for the chat stream (vertical only): hard clamp with no elastic
            // overshoot and no inertia. The 12 reference-pixel (1920-wide) drag threshold is arbitrated locally by
            // ChatStreamScrollRect - this presenter never touches EventSystem.pixelDragThreshold.
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.elasticity = 0f;
            scroll.decelerationRate = 0f;
            scroll.scrollSensitivity = 30f;

            // Loading/empty/error/DM render here, centred over the list column, compact.
            GameObject stateObj = new GameObject("StreamState", typeof(RectTransform));
            stateObj.transform.SetParent(_canvasObj.transform, false);
            _stateRegion = stateObj.GetComponent<RectTransform>();
            Vector4 lr = SocialBoardShell.ListRows;
            SocialBoardShell.Place(_stateRegion, new Vector4(lr.x + 20f, lr.y + (lr.w - 520f) * 0.5f, lr.z - 40f, 520f));
            stateObj.SetActive(false);

            BuildComposer();
        }

        private void BuildComposer()
        {
            GameObject root = new GameObject("Composer", typeof(RectTransform));
            root.transform.SetParent(_canvasObj.transform, false);
            _composerRoot = root;
            Vector4 cw = SocialBoardShell.Composer;      // R4: the kit input bar's own box (the bar used to stay empty under a composer drawn inside the frame)
            SocialBoardShell.Place(root.GetComponent<RectTransform>(), cw);

            const float sendW = 228f;
            Vector4 inputBox = new Vector4(cw.x + 58f, cw.y + 10f, cw.z - sendW - 82f, cw.w - 20f);
            _composerInput = UISharedFoundation.CreateInputField(root.transform, "ComposerInput",
                ComposerHint, Ivory, new Vector2(inputBox.z, inputBox.w),
                characterLimit: ChatSocialOpenValues.MaxMessageLength ?? 0);
            // MS-27: the composer must take typing on touch devices too: keep the native soft keyboard (never hide the mobile input) and never read-only here.
            _composerInput.shouldHideMobileInput = false;
            _composerInput.keyboardType = TouchScreenKeyboardType.Default;
            _composerInput.shouldActivateOnSelect = true;
            SocialBoardShell.PlaceIn(_composerInput.GetComponent<RectTransform>(), inputBox, cw);
            Image inputImg = _composerInput.GetComponent<Image>();
            if (inputImg != null)
            {
                // MS-31 ROOT CAUSE: this Image was fully transparent (alpha 0). uGUI's GraphicRaycaster skips a Graphic whose CanvasRenderer is culled (cullTransparentMesh
                // is on by default and culls an alpha-0 mesh), so the InputField could never be tapped or clicked and the player could not place the caret to type.
                // Near-zero alpha with culling off keeps it invisible (the kit input bar is the surface) but hit-testable.
                inputImg.color = new Color(0f, 0f, 0f, 0.004f);
                inputImg.raycastTarget = true;
                CanvasRenderer cr = inputImg.GetComponent<CanvasRenderer>();
                if (cr != null) cr.cullTransparentMesh = false;
            }
            if (_composerInput.placeholder is Text ph) { ph.fontSize = 22; ph.fontStyle = FontStyle.Italic; ph.color = new Color(0.93f, 0.90f, 0.80f, 0.6f); }

            GameObject send = new GameObject("Btn_ComposerSend", typeof(RectTransform), typeof(Image), typeof(Button));
            send.transform.SetParent(root.transform, false);
            Image sendImg = send.GetComponent<Image>();
            _sendButton = send.GetComponent<Button>();
            HomeV3UiLibrary.ApplyNeutralActionButton(_sendButton, sendImg, new Color(0.2f, 0.35f, 0.4f));
            Sprite kitSend = SocialKit.Get("Chat_SendButton_Empty");
            if (kitSend != null) { sendImg.sprite = kitSend; sendImg.type = Image.Type.Simple; sendImg.color = Color.white; }
            _sendButton.onClick.AddListener(() => _ = SendComposedAsync());
            SocialBoardShell.PlaceIn(send.GetComponent<RectTransform>(), new Vector4(cw.x + cw.z - sendW, cw.y, sendW, cw.w), cw);
            _sendLabel = MakeText(send.transform, "Text", SendLabel, 24, TextAnchor.MiddleCenter, Color.white, true);
            UISharedFoundation.StretchFull(_sendLabel.rectTransform);
            if (SocialKit.Get("Chat_SendButton_Empty") != null) { _sendLabel.rectTransform.anchorMin = new Vector2(0.10f, 0.15f); _sendLabel.rectTransform.anchorMax = new Vector2(0.40f, 0.85f);      /* P2626: the label stays left of the arrow baked into the button */ _sendLabel.rectTransform.offsetMin = _sendLabel.rectTransform.offsetMax = Vector2.zero; _sendLabel.fontSize = 22; } // WH-76.3: the 3D send plate has its arrow at the right; the label keeps clear of it
            // A disabled SEND must read as disabled (the controller drives the state visual).
            send.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;

            // Disabled-composer face: only the approved label over the input area (no panel of its own).
            GameObject unavailable = new GameObject("Composer_Unavailable", typeof(RectTransform));
            unavailable.transform.SetParent(root.transform, false);
            _composerUnavailableRoot = unavailable;
            SocialBoardShell.PlaceIn(unavailable.GetComponent<RectTransform>(), inputBox, cw);
            Text unavailableText = MakeText(unavailable.transform, "Label", ChatUnavailableLabel, 24, TextAnchor.MiddleCenter, new Color(0.78f, 0.76f, 0.68f), true);
            UISharedFoundation.StretchFull(unavailableText.rectTransform);
            unavailable.SetActive(false);
        }

        private Text _contextTitle, _contextState, _contextCount, _contextSelf;

        /// <summary>Detail status well: only facts this screen really holds - the open channel's disposition, its message count and the
        /// player's own alias. No capability copy.</summary>
        private void BuildContextColumn()
        {
            GameObject ctx = new GameObject("ContextPanel", typeof(RectTransform));
            ctx.transform.SetParent(_canvasObj.transform, false);
            SocialBoardShell.Place(ctx.GetComponent<RectTransform>(), SocialBoardShell.DetailStatus);
            Vector4 box = SocialBoardShell.DetailStatus;
            ctx.SetActive(false); // the approved Chat layout has no context column; the open channel's name and state sit in the channel bar

            _contextTitle = MakeText(ctx.transform, "ContextTitle", string.Empty, 28, TextAnchor.MiddleLeft, Ivory, true);
            SocialBoardShell.PlaceIn(_contextTitle.rectTransform, new Vector4(box.x + 30f, box.y + 24f, box.z - 60f, 44f), box);
            _contextState = MakeText(ctx.transform, "ContextState", string.Empty, 22, TextAnchor.MiddleLeft, new Color(0.9f, 0.86f, 0.7f), true);
            SocialBoardShell.PlaceIn(_contextState.rectTransform, new Vector4(box.x + 30f, box.y + 72f, box.z - 60f, 36f), box);
            _contextCount = MakeText(ctx.transform, "ContextCount", string.Empty, 22, TextAnchor.MiddleLeft, SocialBoardShell.Muted, false);
            SocialBoardShell.PlaceIn(_contextCount.rectTransform, new Vector4(box.x + 30f, box.y + 110f, box.z - 60f, 36f), box);
            _contextSelf = MakeText(ctx.transform, "ContextSelf", MetagameShellProfileBinding.SelfIdentityLine(), 22, TextAnchor.MiddleLeft, SocialBoardShell.Muted, false);
            SocialBoardShell.PlaceIn(_contextSelf.rectTransform, new Vector4(box.x + 30f, box.y + 144f, box.z - 60f, 36f), box);
        }

        private void RefreshContext()
        {
            if (_contextTitle == null) return;
            _contextTitle.text = _selectedChannelLabel;
            _contextState.text = ChannelStateLabel(_selectedChannelLabel);
            _contextCount.text = _messageRowCount > 0 ? $"{_messageRowCount} messages" : string.Empty;
        }

        // ------------------------------------------------------------------ channel state

        public static string ChannelIdFor(string channelLabel) => channelLabel.ToLowerInvariant().Replace(" ", "-");

        /// <summary>Broadcast and System are read-only by the shell contract - see
        /// <see cref="ChatSocialOpenValues.StatusNote"/>, "Broadcast/System remain read-only".
        /// Matched against <see cref="ChatSocialOpenValues.ChannelLabels"/>, the only approved
        /// channel list, so this never becomes a second source of channel truth.</summary>
        private static bool IsReadOnlyChannel(string channelLabel) =>
            channelLabel == "Broadcast" || channelLabel == "System";

        /// <summary>DM has no live route. It is presented as unavailable rather than posted to.
        /// This is presentation only - no DM behaviour is implemented here.</summary>
        private static bool IsUnavailableChannel(string channelLabel) => channelLabel == "DM";

        /// <summary>Read-only and unavailable are the two ACL-confirmed dispositions and keep
        /// their approved labels. The former third value, "Open", asserted that posting IS
        /// permitted on every other channel - a capability claim with no ACL contract behind it,
        /// and the same claim chat.input.placeholder is blocked for. It renders nothing.</summary>
        private static string ChannelStateLabel(string channelLabel) =>
            IsUnavailableChannel(channelLabel) ? StringTable.T("chatsocialpresenter.no_direct_messages_yet", "No direct messages yet.")
            : IsReadOnlyChannel(channelLabel) ? StringTable.T("chatsocialpresenter.read_only", "Read-only")
            : string.Empty;

        private void SelectChannel(int index)
        {
            string[] channels = ChatSocialOpenValues.ChannelLabels;
            if (index < 0 || index >= channels.Length) return;

            _selectedChannelLabel = channels[index];
            _selectedChannelId = ChannelIdFor(_selectedChannelLabel);

            ApplyChannelSelectionVisuals(index);
            ApplyComposerAvailability(_selectedChannelLabel);
            RefreshContext();

            if (_channelBarText != null)
            {
                string disposition = ChannelStateLabel(_selectedChannelLabel);
                _channelBarText.text = string.IsNullOrEmpty(disposition)
                    ? _selectedChannelLabel
                    : $"{_selectedChannelLabel}  ·  {disposition}";
            }

            if (IsUnavailableChannel(_selectedChannelLabel))
            {
                // Truthful unavailable state: no history call is made for a route that does not
                // exist, so the player never sees a load that cannot resolve.
                ClearThread();
                ShowState(EmptyStateKind.Locked, DmTitle, null, null, null, null,
                    ChatSocialUiLibrary.DirectMessagesChromeResourcePath);
                SetStatus(UnavailableStatus);
                return;
            }

            // Demo gateway history is an already-completed in-memory task. Finish it here so
            // the review capture paints the complete seeded thread, rather than its loading
            // frame. Store builds retain the non-blocking live request path.
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)
                RefreshHistoryAsync().GetAwaiter().GetResult();
            else
                _ = RefreshHistoryAsync();
        }

        private void ApplyChannelSelectionVisuals(int selectedIndex)
        {
            if (_canvasObj == null) return;
            Transform rail = _canvasObj.transform.Find("ChannelRail");
            if (rail == null) return;

            string[] channels = ChatSocialOpenValues.ChannelLabels;
            for (int i = 0; i < rail.childCount && i < channels.Length; i++)
            {
                Transform row = rail.GetChild(i);
                bool selected = i == selectedIndex;
                Image img = row.GetComponent<Image>();
                if (img != null)
                {
                    Color c = img.color;
                    c.a = 0f; // the kit's selected row plate (below) and the marker glyph carry the state
                    img.color = c;
                }
                SocialKit.EnsureRowPlate(row, "Chat_ChannelRow_Normal_Empty", "Chat_ChannelRow_Selected_Empty", selected, false);
                Text marker = row.Find("SelectionMarker")?.GetComponent<Text>();
                if (marker != null) marker.text = selected ? "\u25B6" : string.Empty;
                Text label = row.Find("Label")?.GetComponent<Text>();
                if (label != null) label.color = selected ? Color.white : Ivory;
            }
        }

        /// <summary>Read-only and unavailable channels get NO composer at all — the reference is
        /// explicit that Broadcast/System have no composer, and a disabled control is the same
        /// dead end wearing a control's clothes. The control is never merely covered: a scrim over
        /// a live button passes the layout gate and still lets a tap through.</summary>
        private void ApplyComposerAvailability(string channelLabel)
        {
            bool locked = IsUnavailableChannel(channelLabel) || IsReadOnlyChannel(channelLabel);

            if (_composerInput != null && locked) _composerInput.text = string.Empty;

            // AD-009: when sending is not allowed the composer and SEND stay PRESENT but DISABLED,
            // with the state labelled "Chat unavailable" - they are not removed. The input is put
            // in readOnly as well as non-interactable so a platform soft-keyboard cannot open on it,
            // and its own text is cleared so the label is the only thing that reads out of that
            // region. InteractionStateController (attached to SEND at build) is what makes the
            // disabled state visible rather than colour-only.
            if (_composerRoot != null) _composerRoot.SetActive(true);
            if (_composerInput != null)
            {
                _composerInput.gameObject.SetActive(true);
                _composerInput.interactable = !locked;
                _composerInput.readOnly = locked;
                if (_composerInput.placeholder != null) _composerInput.placeholder.gameObject.SetActive(!locked);
            }
            if (_sendButton != null)
            {
                _sendButton.gameObject.SetActive(true);
                _sendButton.interactable = !locked;
            }
            if (_composerUnavailableRoot != null) _composerUnavailableRoot.SetActive(locked);
            if (_sendLabel != null) _sendLabel.text = SendLabel;
        }

        // ------------------------------------------------------------------ thread rendering

        private void ClearThread()
        {
            _messageRowCount = 0;
            RefreshContext();
            if (_threadContent == null) return;
            for (int i = _threadContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = _threadContent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
        }

        private void ShowState(EmptyStateKind kind, string title, string explanation, string statusLine,
            string actionLabel, Action onAction, string illustrationPath = null)
        {
            if (_stateRegion == null) return;
            for (int i = _stateRegion.childCount - 1; i >= 0; i--)
            {
                GameObject child = _stateRegion.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }

            _stateRegion.gameObject.SetActive(true);
            if (_threadScrollObj != null) _threadScrollObj.SetActive(false);
            UIEmptyState.Build(_stateRegion, kind, title, explanation, statusLine, actionLabel, onAction, illustrationPath);
            // Compact copy: the shared empty-state title is display-sized; here it is one modest line.
            // The state's illustration/copy is decorative: only RETRY (a Button) may take taps.
            foreach (Graphic g in _stateRegion.GetComponentsInChildren<Graphic>(true))
                if (g.GetComponentInParent<Selectable>(true) == null) g.raycastTarget = false;
            // RETRY SAFELY wears the approved primary action skin (same as the Home primary CTA), not a flat slab.
            Transform retry = _stateRegion.Find("EmptyState_Action");
            if (retry != null)
            {
                Button retryButton = retry.GetComponent<Button>();
                Image retryImage = retry.GetComponent<Image>();
                if (retryButton != null && retryImage != null) HomeV3UiLibrary.ApplyPrimaryActionButton(retryButton, retryImage);
            }
            foreach (Text t in _stateRegion.GetComponentsInChildren<Text>(true))
            {
                if (t.name == "EmptyState_Title") { t.resizeTextForBestFit = false; t.fontSize = 30; }
                // The retry label must fit inside its own button (the shared state sizes the label for a wider region).
                if (t.transform.parent != null && t.transform.parent.name == "EmptyState_Action")
                {
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 22;
                    t.resizeTextMaxSize = 24;
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.verticalOverflow = VerticalWrapMode.Truncate;
                }
            }
        }

        private void HideState()
        {
            if (_stateRegion != null) _stateRegion.gameObject.SetActive(false);
            if (_threadScrollObj != null) _threadScrollObj.SetActive(true);
        }

        /// <summary>Alias-only sender label. <c>senderAccountId</c> is a raw backend account id and
        /// rendering it is an explicit capture-gate failure, while there is still no approved
        /// public identity contract to substitute. Own messages (posted this session) read "You";
        /// everyone else gets a neutral generated marker derived from the id, which is stable
        /// within a channel without ever showing the id itself.</summary>
        private string AliasFor(ChatMessageDto message)
        {
            if (message != null && !string.IsNullOrEmpty(message.id) && _ownMessageIds.Contains(message.id))
                return "You";
            return AliasOf(message);
        }

        /// <summary>The name shown for a message: the gateway's display name when it supplies one, else the neutral id-free marker.</summary>
        public static string AliasOf(ChatMessageDto message)
            => message != null && !string.IsNullOrEmpty(message.senderAlias) ? message.senderAlias : AliasForSender(message != null ? message.senderAccountId : null);

        /// <summary>The neutral, id-free marker for a sender (shared with Home's compact chat bar).</summary>
        public static string AliasForSender(string senderAccountId)
        {
            if (string.IsNullOrEmpty(senderAccountId))
                return StringTable.T("chatsocialpresenter.unknown_rider", "Unknown rider");

            unchecked
            {
                int hash = 17;
                foreach (char c in senderAccountId) hash = hash * 31 + c;
                return StringTable.F("chatsocialpresenter.rider", "Rider {0}", ((hash & 0xFFF).ToString("X3")));
            }
        }

        private static string TimestampFor(ChatMessageDto message)
        {
            if (message == null || message.sentUtcMs <= 0L) return string.Empty;
            return System.DateTimeOffset.FromUnixTimeMilliseconds(message.sentUtcMs).UtcDateTime.ToString("HH:mm");
        }

        /// <summary>One real row per message: a quiet alias/timestamp meta line above the message
        /// body, own messages aligned right against a different panel tone. Row height is measured
        /// from the wrapped body so a long message grows its own row instead of spilling past it.</summary>
        private void BuildMessageRow(ChatMessageDto message, int index)
        {
            if (_threadContent == null) return;

            bool own = message != null && !string.IsNullOrEmpty(message.id) && _ownMessageIds.Contains(message.id);
            float contentWidth = StreamWidth - 24f - 12f;
            float bubbleWidth = Mathf.Floor((contentWidth - 64f) * BubbleWidthFraction);
            float innerWidth = bubbleWidth - 32f;

            GameObject rowObj = new GameObject($"MessageRow_{index}", typeof(RectTransform),
                typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowObj.transform.SetParent(_threadContent, false);
            HorizontalLayoutGroup rowLayout = rowObj.GetComponent<HorizontalLayoutGroup>();
            rowLayout.childControlHeight = true;
            rowLayout.childControlWidth = true;
            rowLayout.childForceExpandHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childAlignment = own ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            // MS-55: an initial-badge avatar (first letter on a disc coloured from the alias), left of the bubble (right of it for your own messages).
            GameObject avatarSlot = new GameObject("AvatarSlot", typeof(RectTransform), typeof(LayoutElement));
            avatarSlot.transform.SetParent(rowObj.transform, false);
            LayoutElement avatarLayout = avatarSlot.GetComponent<LayoutElement>();
            avatarLayout.preferredWidth = 64f; avatarLayout.minWidth = 64f; avatarLayout.flexibleWidth = 0f;
            MyriadOfDragons.UI.InitialBadge.Create(avatarSlot.transform, own ? "You" : AliasFor(message), 52f, new Vector2(4f, -4f));

            GameObject bubble = new GameObject("Bubble", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            bubble.transform.SetParent(rowObj.transform, false);
            if (own) avatarSlot.transform.SetAsLastSibling();
            Image bubbleImg = bubble.GetComponent<Image>();
            UISharedFoundation.ApplyFramedPanel(bubbleImg, null,
                own ? UIFrozenTokens.ColorSecondary : UIFrozenTokens.ColorPanel,
                own ? UIFrozenTokens.ColorPanel : UIFrozenTokens.ColorHeader,
                kind: UISharedFoundation.FramedPanelKind.ListRow);
            bubbleImg.raycastTarget = false;
            // P2626: the kit row piece carries baked ghost circles and boxes when stretched; the bubble stays the flat framed panel
            LayoutElement bubbleLayout = bubble.GetComponent<LayoutElement>();
            bubbleLayout.preferredWidth = bubbleWidth;
            bubbleLayout.flexibleWidth = 0f;

            string alias = AliasFor(message);
            string stamp = TimestampFor(message);
            Text meta = UISharedFoundation.CreateText(bubble.transform, "Meta",
                string.IsNullOrEmpty(stamp) ? alias : $"{alias}  ·  {stamp}",
                UITextRole.Caption, own ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                own ? UIFrozenTokens.ColorAccentCyan : new Color(0.74f, 0.72f, 0.64f), false,
                new Vector2(innerWidth, 24f));
            meta.fontSize = 18;
            meta.fontStyle = FontStyle.Bold;
            meta.font = BodyFont.SemiBold();
            meta.verticalOverflow = VerticalWrapMode.Truncate;
            meta.raycastTarget = false;

            Text body = UISharedFoundation.CreateText(bubble.transform, "Body",
                message?.text ?? string.Empty, UITextRole.Body,
                own ? TextAnchor.UpperRight : TextAnchor.UpperLeft,
                UIFrozenTokens.ColorTextPrimary, false, new Vector2(innerWidth, 28f));
            body.fontSize = 22;
            body.font = BodyFont.Regular();
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.raycastTarget = false;

            // Measure the wrapped body at its real width, then size the bubble to it: a row that
            // is not tall enough for its own text is exactly the geometry regression the standing
            // UI gate exists to catch.
            body.rectTransform.sizeDelta = new Vector2(innerWidth, 28f);
            float bodyHeight = Mathf.Max(28f, body.preferredHeight);
            body.rectTransform.sizeDelta = new Vector2(innerWidth, bodyHeight + 8f);      // R4: a little slack so a scaled window never truncates the whole line away

            // Report/translate are 40 px action circles at the top-right. Reserve their strip so
            // the alias/timestamp never runs underneath those hit targets.
            float metaWidth = message != null && !own ? innerWidth - 100f : innerWidth;
            SetPxIn(meta.rectTransform, 16f, 12f, metaWidth, 24f);
            SetPxIn(body.rectTransform, 16f, 40f, metaWidth, bodyHeight + 8f);

            float bubbleHeight = bodyHeight + 52f;
            bubbleLayout.preferredHeight = bubbleHeight;
            bubbleLayout.minHeight = bubbleHeight;
            LayoutElement rowElement = rowObj.GetComponent<LayoutElement>();
            rowElement.preferredHeight = bubbleHeight;
            rowElement.minHeight = bubbleHeight;

            // MS-53: small icons at the bubble's top-right, KIT_MICRO_ICONS_V1 at 32 px beside the meta line. REPORT opens the report / block modal (fail-closed until BE-09);
            // TRANSLATE exists only in a DEMO build (a simulated translation, clearly labelled DEMO); a real build has none until the BE-02 service exists (D65).
            if (message != null && !own)
            {
                AddMessageIconButton(bubble.transform, "Btn_Report", MyriadOfDragons.UI.MicroIcon.Report, -12f, () => ReportBlockModal.Show(gameObject, AliasFor(message), message.text, TimestampFor(message), message != null ? message.senderAccountId : null));
                if (ChatTranslation.Available)      // order 3: the translation is asked for in the Chat language chosen in Settings (else the game language)
                {
                    string original = message.text; Text shown = body; bool translated = false;
                    AddMessageIconButton(bubble.transform, "Btn_Translate", MyriadOfDragons.UI.MicroIcon.Translate, -58f, async () =>
                    {
                        if (shown == null) return;
                        if (translated) { shown.text = original; translated = false; ResizeMessageBubble(shown, innerWidth, bubbleLayout, rowElement); return; }      // a second tap shows the original again
                        string result = null;
                        try { result = await ChatTranslation.TranslateAsync(original); } catch (System.Exception) { }
                        if (shown == null) return;
                        // P2666: the translation (or "No translation available") stands UNDER the message; the original stays; a second tap hides it
                        string label = StringTable.T("chatsocialpresenter.machine_translation", "Machine translation");
                        shown.text = original + "\n" + label + ":\n" + (string.IsNullOrEmpty(result) ? StringTable.T("chatsocialpresenter.no_translation", "No translation available") : result);
                        translated = true;
                        ResizeMessageBubble(shown, innerWidth, bubbleLayout, rowElement);
                    });
                }
            }

            _messageRowCount++;
        }

        /// <summary>Translation can be longer than the source. Re-measure the wrapped body and
        /// grow its bubble/row so the existing message-stream ScrollRect, rather than clipping,
        /// owns the overflow.</summary>
        private void ResizeMessageBubble(Text body, float innerWidth, LayoutElement bubbleLayout, LayoutElement rowLayout)
        {
            if (body == null || bubbleLayout == null || rowLayout == null) return;
            body.rectTransform.sizeDelta = new Vector2(innerWidth, 28f);
            float bodyHeight = Mathf.Max(28f, body.preferredHeight) + 14f;      // P2666: slack so a scaled window never cuts the last (translation) line
            body.rectTransform.sizeDelta = new Vector2(innerWidth, bodyHeight);
            float bubbleHeight = bodyHeight + 52f;
            bubbleLayout.preferredHeight = bubbleHeight;
            bubbleLayout.minHeight = bubbleHeight;
            rowLayout.preferredHeight = bubbleHeight;
            rowLayout.minHeight = bubbleHeight;
            if (_threadContent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_threadContent);
                if (rowLayout.transform.GetSiblingIndex() == _threadContent.childCount - 1) ScrollThreadToBottom();      // P2673: the newest row grew (translation): keep it whole in the window
            }
        }

        /// <summary>P2673: the newest message sits at the bottom of the window, fully visible.</summary>
        private void ScrollThreadToBottom()
        {
            if (_threadContent == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_threadContent);
            float viewH = _threadViewport != null ? _threadViewport.rect.height : 0f;
            _threadContent.anchoredPosition = new Vector2(_threadContent.anchoredPosition.x, Mathf.Max(0f, _threadContent.rect.height - viewH));
        }

        public RectTransform ThreadViewportForTests => _threadViewport;
        public RectTransform ThreadContentForTests => _threadContent;
        public float ThreadScrollSlackForTests => _threadContent == null || _threadViewport == null ? 0f : (_threadContent.rect.height - _threadViewport.rect.height) - _threadContent.anchoredPosition.y;

        private static void AddMessageIconButton(Transform bubble, string name, MyriadOfDragons.UI.MicroIcon icon, float rightOffset, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(bubble, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(1f, 1f);
            r.sizeDelta = new Vector2(40f, 40f); r.anchoredPosition = new Vector2(rightOffset, -6f);
            Image hit = go.GetComponent<Image>(); hit.color = new Color(1f, 1f, 1f, 0.004f);
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button b = go.GetComponent<Button>(); b.targetGraphic = hit; b.transition = Selectable.Transition.None; b.onClick.AddListener(onClick);
            MyriadOfDragons.UI.MicroIcons.AddTo(go.transform, "Icon", icon, 32f, Vector2.zero, new Vector2(0.5f, 0.5f));
        }

        private void RenderThread(List<ChatMessageDto> messages)
        {
            ClearThread();
            HideState();
            // Oldest first, newest at the bottom - the order a thread is actually read in. The
            // gateway returns newest-first.
            List<ChatMessageDto> ordered = ChatLanguageFilter.Apply(MyriadOfDragons.Social.BlockedPlayers.Visible(messages.AsEnumerable().Reverse(), m => m != null ? m.senderAccountId : null), ChatLanguageFilter.Code);      // MT-24: blocked players' messages are hidden; MT-82: and the other languages when a language chip is on
            for (int i = 0; i < ordered.Count; i++) BuildMessageRow(ordered[i], i);
            RefreshContext();

            if (_threadContent != null)
            {
                // Newest message in view, which is where a reader expects a thread to open.
                ScrollThreadToBottom();
            }
        }

        // ------------------------------------------------------------------ gateway

        private async Task<FetchChatHistoryGatewayResult> RefreshHistoryAsync()
        {
            if (string.IsNullOrEmpty(_selectedChannelId))
                return new FetchChatHistoryGatewayResult { errorCode = "INVALID_REQUEST" };

            string requestedChannelId = _selectedChannelId;
            ClearThread();
            ShowState(EmptyStateKind.Waiting, LoadingTitle, LoadingBody, null, null, null);

            try
            {
                FetchChatHistoryGatewayResult result =
                    await _gateway.FetchChannelHistoryAsync(requestedChannelId, HistoryLimit, Token).ConfigureAwait(true);

                // The screen may have been torn down (drawer closed, tab switched) or moved to a
                // different channel while this was in flight. Writing into a destroyed hierarchy,
                // or painting a stale channel's messages over the current one, are both real
                // teardown bugs - drop the response instead.
                if (IsStale(requestedChannelId))
                    return result ?? new FetchChatHistoryGatewayResult { errorCode = StringTable.T("chatsocialpresenter.cancelled", "CANCELLED") };

                if (result == null)
                {
                    Debug.LogWarning($"[ChatSocial] History returned no response for channel '{requestedChannelId}'.");
                    ShowHistoryError();
                    return new FetchChatHistoryGatewayResult { errorCode = "NULL_RESPONSE" };
                }

                if (!result.success)
                {
                    Debug.LogWarning($"[ChatSocial] History failed for channel '{requestedChannelId}': errorCode={result.errorCode ?? "unknown"}.");
                    ShowHistoryError();
                    return result;
                }

                List<ChatMessageDto> messages = (result.messages ?? new List<ChatMessageDto>()).Where(m => m != null && !string.IsNullOrWhiteSpace(m.text)).ToList(); // MS-46: a message with no text is not a row (no empty boxes)
                if (messages.Count == 0)
                {
                    ClearThread();
                    // Waiting, not Actionable: nothing is wrong and nothing is owed. The status
                    // line carries the player's own alias so an empty channel still says who is
                    // about to speak in it.
                    ShowState(EmptyStateKind.Waiting, EmptyTitle,
                        $"Messages sent in {_selectedChannelLabel} appear here.",
                        MetagameShellProfileBinding.SelfIdentityLine(), null, null);
                    SetStatus(EmptyTitle);
                }
                else
                {
                    RenderThread(messages);
                    long newestSeen = 0;
                    foreach (ChatMessageDto m in messages) if (m != null && m.sentUtcMs > newestSeen) newestSeen = m.sentUtcMs;
                    ChatUnreadTracker.MarkSeen(requestedChannelId, newestSeen); // the channel is open: everything in it counts as seen
                    ApplyUnreadDots();
                    SetStatus($"{messages.Count} messages.");
                }

                return result;
            }
            catch (System.Exception ex)
            {
                if (IsStale(requestedChannelId))
                    return new FetchChatHistoryGatewayResult { errorCode = StringTable.T("chatsocialpresenter.cancelled", "CANCELLED") };
                Debug.LogWarning($"[ChatSocial] History threw for channel '{requestedChannelId}': {ex.Message}");
                ShowHistoryError();
                return new FetchChatHistoryGatewayResult { errorCode = "CLIENT_EXCEPTION" };
            }
        }

        private void ShowHistoryError()
        {
            ClearThread();
            // Actionable, and the retry is real: the reference allows RETRY SAFELY only as a
            // genuine re-request of the same channel.
            ShowState(EmptyStateKind.Actionable, ErrorTitle, ErrorBody, null,
                RetryLabel, () => _ = RefreshHistoryAsync());
            SetStatus(HistoryUnavailableStatus);
        }

        /// <summary>True when a response should be dropped: the screen was torn down, the request
        /// was cancelled, or the player moved to a different channel while it was in flight.</summary>
        private bool IsStale(string requestedChannelId) =>
            _canvasObj == null || _cts == null || _cts.IsCancellationRequested ||
            !string.Equals(requestedChannelId, _selectedChannelId, System.StringComparison.Ordinal);

        private async Task<PostChatMessageGatewayResult> SendComposedAsync()
        {
            if (IsUnavailableChannel(_selectedChannelLabel))
            {
                // Presentation guard only: an unsupported route is never called, so the player
                // cannot be shown a failure that a working feature would not produce.
                SetStatus(UnavailableStatus);
                return new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            if (IsReadOnlyChannel(_selectedChannelLabel))
            {
                SetStatus(ReadOnlyStatus);
                return new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            if (string.IsNullOrEmpty(_selectedChannelId) || string.IsNullOrWhiteSpace(ComposedText))
            {
                SetStatus(SendEmptyStatus);
                return new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            // MT-45: the community rules are accepted once per account before the first post; until then chat is read-only. The message stays in the box.
            if (!MyriadOfDragons.Social.CommunityRulesGate.CanPost)
            {
                SetStatus(CommunityRulesModal.ReadOnlyCopy);
                if (GameObject.Find(CommunityRulesModal.CanvasName) == null) CommunityRulesModal.Show(gameObject, () => SetStatus(string.Empty), () => SetStatus(CommunityRulesModal.ReadOnlyCopy));
                return new PostChatMessageGatewayResult { errorCode = "RULES_NOT_ACCEPTED" };
            }

            // Authoritative length enforcement, contractVersion 1 - a BACKSTOP, not the primary
            // gate, and measured as such: InputField.characterLimit truncates on the text setter
            // too, not only on typing, so ComposedText can never exceed the limit while a limit is
            // bound. (A test asserting this branch refuses an over-length post failed because the
            // assignment had already been truncated - the branch is genuinely unreachable today.)
            // It is kept for the case the limit is NOT bound - a future contract that publishes
            // null, or a control swap whose truncation behaves differently - where posting an
            // over-length message would otherwise reach the server and come back as the same
            // generic INVALID_REQUEST an empty message returns. The limit is READ from the
            // authority; there is no literal here. No numeric copy is shown: chat.message.length
            // is RENDER-NOTHING until localized text is approved.
            int? maxLength = ChatSocialOpenValues.MaxMessageLength;
            if (maxLength.HasValue && ComposedText.Length > maxLength.Value)
            {
                Debug.LogWarning($"[ChatSocial] Refused an over-length post on channel " +
                    $"'{_selectedChannelId}': {ComposedText.Length} > {maxLength.Value}.");
                SetStatus(SendFailedStatus);
                return new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            string requestedChannelId = _selectedChannelId;
            try
            {
                PostChatMessageGatewayResult result =
                    await _gateway.PostMessageAsync(requestedChannelId, ComposedText, Token).ConfigureAwait(true);

                if (IsStale(requestedChannelId))
                    return result ?? new PostChatMessageGatewayResult { errorCode = StringTable.T("chatsocialpresenter.cancelled", "CANCELLED") };

                if (result != null && result.success)
                {
                    if (!string.IsNullOrEmpty(result.messageId)) _ownMessageIds.Add(result.messageId);
                    SetStatus("Sent.");
                    ComposedText = string.Empty;
                    await RefreshHistoryAsync().ConfigureAwait(true);
                }
                else
                {
                    Debug.LogWarning($"[ChatSocial] Send failed on channel '{requestedChannelId}': errorCode={result?.errorCode ?? "unknown"}.");
                    // Draft deliberately NOT cleared: the reference requires the draft to survive
                    // a failed send.
                    SetStatus(SendFailedStatus);
                }

                return result;
            }
            catch (System.Exception ex)
            {
                if (IsStale(requestedChannelId))
                    return new PostChatMessageGatewayResult { errorCode = StringTable.T("chatsocialpresenter.cancelled", "CANCELLED") };
                Debug.LogWarning($"[ChatSocial] Send threw on channel '{requestedChannelId}': {ex.Message}");
                SetStatus(SendFailedStatus);
                return new PostChatMessageGatewayResult { errorCode = "CLIENT_EXCEPTION" };
            }
        }

        private CancellationToken Token => _cts != null ? _cts.Token : CancellationToken.None;

        private void SetStatus(string message)
        {
            if (_statusText == null) return;
            // The OpenValues diagnostic is mapped to its short player-facing form: the
            // ActionResult Message carries the full StatusNote when values are not locked,
            // which overflows this band.
            _statusText.text = message == ChatSocialOpenValues.StatusNote
                ? ChatSocialOpenValues.PlayerStatus
                : (message ?? string.Empty);
        }

        // ------------------------------------------------------------------ geometry helpers

        /// <summary>Places a rect in 1920x1080 top-left pixel space against the canvas.</summary>
        private static void SetPx(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left, -top);
        }

        /// <summary>Same, but relative to the parent's own top-left corner.</summary>
        private static void SetPxIn(RectTransform rect, float left, float top, float width, float height)
            => SetPx(rect, left, top, width, height);

        public void TeardownUI()
        {
            if (_cts != null)
            {
                // Cancel BEFORE destroying the hierarchy: an in-flight history/send continuation
                // that resumes after teardown must find a cancelled token and drop, not write
                // into destroyed Text components.
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

            _statusText = null;
            _channelBarText = null;
            _contextTitle = _contextState = _contextCount = _contextSelf = null;
            _threadViewport = null;
            _threadContent = null;
            _threadScrollObj = null;
            _stateRegion = null;
            _composerRoot = null;
            _composerUnavailableRoot = null;
            _composerInput = null;
            _sendButton = null;
            _sendLabel = null;
            _messageRowCount = 0;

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

    /// <summary>The chat message stream's ScrollRect. Pointer arbitration is local: the stream only starts scrolling
    /// once the pointer has moved 12 reference pixels (1920-wide reference, scaled to the real screen) from where it
    /// was pressed; movement below that is ignored so a tap or a small wobble never scrolls. It never touches
    /// EventSystem.pixelDragThreshold, so no other screen or control is affected. (The event system's own threshold
    /// still decides when a drag begins at all, so this can only make the stream less sensitive, never more.)</summary>
    internal sealed class ChatStreamScrollRect : ScrollRect
    {
        private const float ReferencePx = 12f, ReferenceWidth = 1920f;

        private PointerEventData _pending;
        private bool _armed;

        private static float ThresholdPx() =>
            Mathf.Max(1f, ReferencePx * Mathf.Max(1f, Screen.width) / ReferenceWidth);

        public override void OnBeginDrag(PointerEventData eventData)
        {
            _pending = eventData;
            _armed = false;
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (!_armed)
            {
                if ((eventData.position - eventData.pressPosition).magnitude < ThresholdPx()) return;
                _armed = true;
                base.OnBeginDrag(_pending ?? eventData);
            }
            base.OnDrag(eventData);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (_armed) base.OnEndDrag(eventData);
            _armed = false;
            _pending = null;
        }
    }
}
