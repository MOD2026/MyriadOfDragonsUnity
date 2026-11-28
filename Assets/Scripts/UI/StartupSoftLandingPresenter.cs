using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// VS-UI-SOFT-LANDING-STARTUP-001. The first thing GameBootstrapLoader.Bootstrap() puts on screen
/// - before Home, not instead of it. A single procedural card: a status line that reads the real
/// local save-file signal (SaveSystem.Exists, read-only - never touched before this decides what
/// to say) to tell a first-run device from a returning one, and one Continue button that always
/// routes into the existing, completely unmodified Home flow.
///
/// Deliberately does NOT build Sign In / Create Account / Try Again. UnityAuthenticationSocialService
/// exposes a real BootstrapIdentityAsync gateway, but nothing anywhere binds it to a screen today -
/// wiring a live Unity Cloud network call into the game's very first frame is a materially bigger,
/// riskier change (latency, retry/error UI, offline handling) than this slice's "smallest safe
/// startup flow" scope covers, and gating existing users' path to Home behind an unproven network
/// call would risk this task's own "existing users still reach Home" requirement. Left for its own
/// dispatch once that gateway has a first real caller to design around.
///
/// Does NOT build a separate avatar-selection screen either - none exists anywhere in the project
/// (verified: no AvatarSelect/CreateAvatar presenter, no name/portrait/faction picker). Home's own
/// existing HomeFeed already carries the real first-run state (a "WELCOME ... Start Tutorial" card,
/// driven by the player's tutorial step) - that IS the existing equivalent, and it is reached
/// automatically once Continue lands the player on Home. Nothing here invents a name, portrait,
/// faction, reward, or lore line beyond that.
/// </summary>
public class StartupSoftLandingPresenter : MonoBehaviour
{
    public const string CanvasName = "StartupSoftLandingCanvas";
    /// <summary>CR-140: above every Home canvas (20..30), the Battle canvas (90) and the Empire canvas.</summary>
    public const int LandingSortingOrder = 400;
    /// <summary>CR-140: true while the landing canvas exists. The Empire home boot does not open (and keeps the old Home hidden) while it is up.</summary>
    public static bool IsUp { get; private set; }
    /// <summary>QA 2026-11-08: true (the default) = the startup page is the dragon-seal splash art with CONTINUE + the terms block only; false = the earlier castle key-art landing with the title and the welcome line (kept for the layout tests that pin it).</summary>
    public static bool SealPage = true;
    public static string DisclaimerCopy => StringTable.T("startupsoftlandingpresenter.by_continuing_you_agree_to_the_terms", "By continuing you agree to the Terms of Service and Privacy Policy.");
    public static string DisclaimerAcknowledgedCopy => StringTable.T("startupsoftlandingpresenter.terms_of_service_and_privacy_policy", "Terms of Service and Privacy Policy accepted.");

    private Text _disclaimerText;

    /// <summary>MS-45 N-24: a one-shot notice (the Log Out result) shown on the next Startup screen, then cleared.</summary>
    public static string NoticeForNextShow;

    private GameObject _canvasObj;
    private bool _isFirstRun;
    private LoadingSigilOverlay _loadingOverlay;

    public static class BootDiagnostics
    {
        public static string LastStage = "startup";
        public static float StageTime;
        public static void Stage(string name)
        {
            LastStage = name; StageTime = Time.unscaledTime;
            Debug.Log("[BOOT] stage=" + name + " t=" + Time.unscaledTime.ToString("0.00") + " frame=" + Time.frameCount);
        }
    }

    private static void Breadcrumb(string name) => MyriadOfDragons.Diagnostics.RuntimeBreadcrumb.Mark(name);

    /// <summary>Exposed for tests: read-only access to the canvas Initialize() builds.</summary>
    public GameObject CanvasObjectForTests => _canvasObj;

    /// <summary>Exposed for tests: the loading sigil OnContinuePressed shows while Home is being constructed.</summary>
    public LoadingSigilOverlay LoadingOverlayForTests => _loadingOverlay;

    public Text DisclaimerTextForTests => _disclaimerText;

    /// <summary>Exposed for tests: the first-run/returning read Initialize() made.</summary>
    public bool IsFirstRunForTests => _isFirstRun;

    void Awake() => Initialize();

    /// <summary>Exposed for tests: same entry point Awake() uses, callable without a real
    /// RuntimeInitializeOnLoad boot.</summary>
    public void Initialize()
    {
        Breadcrumb("StartupSoftLandingPresenter.Initialize");
        BootDiagnostics.Stage("startup");
        // Read-only, and read BEFORE anything else in this method (or SaveManager.Load(), which
        // Home's own Start() calls) can lazily create the profile file - SaveSystem.CurrentProfile
        // auto-creates on first touch, so this is the one signal that must run first to still mean
        // anything.
        _isFirstRun = !SaveSystem.Exists;
#if !MOD_DEMO_DATA
        // COMPLIANCE-1: the privacy-choices screen comes BEFORE the Landing until a choice is saved (real player build only: never the review build, never DEMO, never EditMode).
        if (Application.isPlaying && MyriadOfDragons.UI.StartupFlowRules.ShowConsentPrompt(MyriadOfDragons.Metagame.ReviewBuild.IsOn, MyriadOfDragons.UI.DemoBuild.WindowsDemo, MyriadOfDragons.Account.ConsentGate.NeedsPromptNow))      // CR-796: the sandbox flag no longer skips the privacy choices (the Android closed test must show them)
        {
            MyriadOfDragons.UI.ConsentPresenter.Show(gameObject, BuildStartupUI);
            return;
        }
#endif
        BuildStartupUI();
    }

    public static readonly Color SubtitleIvory = new Color(0.949f, 0.898f, 0.788f, 1f);   // #F2E5C9
    public static readonly Color TextOutlineColor = new Color(0.035f, 0.047f, 0.071f, 0.85f);   // #090C12 @ ~85%
    public const float TextOutlinePx = 2f;

    /// <summary>MS-30: Cinzel (HomeArtBoundLayout.CinzelBold, with its serif fallback) and ONE clean soft shadow - the old 2 px outline plus a second shadow blurred the
    /// glyphs on Arial. Text is 22 px or more; art-free and non-raycast.</summary>
    public static void ApplyStartupTextMaterial(Text text)
    {
        if (text == null) return;
        text.raycastTarget = false;
        text.font = HomeArtBoundLayout.CinzelBold();
        text.fontStyle = FontStyle.Bold;
        if (text.fontSize < 22) text.fontSize = 22;
        foreach (Outline o in text.GetComponents<Outline>()) UnityEngine.Object.DestroyImmediate(o); // Outline derives from Shadow: remove it, keep a single clean shadow
        Shadow shadow = UISharedFoundation.PlainShadow(text.gameObject);
        shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(2f, -2f);
        shadow.useGraphicAlpha = true;
    }

    private void BuildStartupUI()
    {
        TeardownUI();
        MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.SessionStart);      // MT-36 funnel: the Landing is up

        Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920f, 1080f));
        _canvasObj = canvas.gameObject;
        // CR-140: the landing is the topmost, fully opaque screen. Nothing of the Home / Empire chrome may draw or take input until Continue: it sits above every Home canvas (20..30) and an opaque blocker
        // under the backdrop absorbs every tap even if the backdrop art is missing.
        canvas.overrideSorting = true; canvas.sortingOrder = LandingSortingOrder;
        IsUp = true;
        var blocker = new GameObject("LandingOpaqueBlocker", typeof(RectTransform), typeof(Image));
        blocker.transform.SetParent(_canvasObj.transform, false);
        var br = (RectTransform)blocker.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
        Image bi = blocker.GetComponent<Image>(); bi.color = new Color(0.02f, 0.025f, 0.04f, 1f); bi.raycastTarget = true;
        CinzelScreenSkin.Attach(_canvasObj); // MS-30: Cinzel, 22 px floor (Continue label included)

        // Startup's own APPROVED_PRODUCTION asset (docs/REVAMP_V2_APPROVAL_REGISTRY.md's
        // `01_home_first_login.png` row, sha256 7DFCA63D...F5C5A3, Zihan owner decision
        // 2026-09-02), packaged by WH at this path (a4a15e21) - verified byte-for-byte via
        // certutil against the registry hash before wiring this. Replaces an earlier home_v2
        // substitution that bound a DIFFERENT approved asset (Home's own 02_home.png) under
        // Startup's name - not an exact-path match, corrected here now the real asset exists on
        // this branch. Non-raycastable, same VS-REVAMPV2-009 rule as Empire/Home: decoration
        // spanning the whole canvas must never intercept the Continue tap.
        // The superseded approved art (startup_first_login_v1) bakes its own "START TUTORIAL / CONTINUE" shell
        // action. It is never loaded here - not even as a fallback - so it can never sit under the runtime
        // Continue as a second entry action: if the finished backdrop is unavailable the screen falls back to a
        // flat fill with the single runtime Continue.
        Image backing = UISharedFoundation.CreateFullscreenBackground(
            _canvasObj.transform, "UI/Splash/Launch_Splash_1920x1080", new Color(0.06f, 0.07f, 0.10f, 1f));
        // QA 2026-11-08 (owner, real-build screenshot 69): the owner prefers the page that shows BEFORE this landing, the dragon seal on the storm sky (Launch_Splash). SealPage keeps that art as THE
        // startup page (no castle key art, no title block, no "Welcome back" line): the seal, ONE CONTINUE pill and the terms block, nothing else.
        if (!SealPage) RuntimeBackdropLibrary.TryBindOpaqueBackground(backing, "StartupSoftLanding", "Startup",
            overlayName: "Startup_Contrast_Overlay_v2_RGBA_1920x1080",
            overlayReducedMotionName: "Startup_Contrast_Overlay_v2_ReducedMotion_Static_RGBA_1920x1080");
        backing.raycastTarget = false;
        backing.gameObject.AddComponent<BackdropDrift>();      // CR-353: slow 0.75 percent parallax drift (static under Reduced Motion)
        MotionKitScene.AddAmbient(_canvasObj.transform, MotionKit.Ambient.Embers, 36);

        if (!SealPage)
        {
        // CR-362 (Clean v2): a key-art login, no panel. The backdrop is the art; the logo sits over the lower-left on a soft dark gradient; ONE gold-edged pill; small shadowed lines under it.
        Color gold = new Color(1f, 0.84f, 0.42f, 1f);
        Image grad = new GameObject("LogoGradient", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        grad.transform.SetParent(_canvasObj.transform, false); grad.sprite = CornerGradient(); grad.preserveAspect = false; grad.raycastTarget = false; grad.color = new Color(0f, 0f, 0f, 0.72f);
        SetPx(grad.rectTransform, 0f, 380f, 1300f, 700f);
        Text title = UISharedFoundation.CreateText(_canvasObj.transform, "Title", StringTable.T("startupsoftlandingpresenter.myriad_of_dragons", "MYRIAD OF DRAGONS").Replace(" OF ", " OF\n"),
            UITextRole.Display, TextAnchor.LowerLeft, gold, true, new Vector2(1000f, 280f));
        title.fontSize = 120; title.fontStyle = FontStyle.Bold; title.lineSpacing = 0.9f;
        title.resizeTextForBestFit = true; title.resizeTextMinSize = 72; title.resizeTextMaxSize = 120;
        title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Overflow;
        SetPx(title.rectTransform, 72f, 480f, 1000f, 284f);      // CR-518: 40 px higher: room for the welcome plate between the title and CONTINUE
        ApplyStartupTextMaterial(title);      // (removes outlines, keeps one shadow, sets the Cinzel font)
        title.fontSize = 120; title.resizeTextMaxSize = 120;
        var tOutline = title.gameObject.AddComponent<Outline>(); tOutline.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.95f); tOutline.effectDistance = new Vector2(3f, -3f);
        foreach (Shadow sh in title.GetComponents<Shadow>()) if (!(sh is Outline)) { sh.effectColor = new Color(0f, 0f, 0f, 0.8f); sh.effectDistance = new Vector2(6f, -8f); }
        // the state line (first run / returning): one small shadowed line under the logo
        string subtitle = _isFirstRun
            ? StringTable.T("startupsoftlandingpresenter.welcome_tap_continue_to_enter_your_e", "Welcome. Tap Continue to enter your Empire.")
            : StringTable.T("startupsoftlandingpresenter.welcome_back_tap_continue_to_return", "Welcome back. Tap Continue to return to your Empire.");
        AddTextPlate("SubtitlePlate", SubtitlePlatePx);      // CR-518: the welcome line stands on a solid dark plate, not on the busy key art
        Text subtitleText = UISharedFoundation.CreateText(_canvasObj.transform, "Subtitle", subtitle,
            UITextRole.Body, TextAnchor.MiddleLeft, SubtitleIvory, true, new Vector2(1000f, 48f));
        subtitleText.fontSize = 28;
        subtitleText.horizontalOverflow = HorizontalWrapMode.Wrap; subtitleText.verticalOverflow = VerticalWrapMode.Truncate;
        subtitleText.resizeTextForBestFit = true; subtitleText.resizeTextMinSize = 24; subtitleText.resizeTextMaxSize = 28;
        SetPx(subtitleText.rectTransform, SubtitlePx.x, SubtitlePx.y, SubtitlePx.width, SubtitlePx.height);
        subtitleText.color = SubtitleIvory;
        ApplyStartupTextMaterial(subtitleText);
        }

        if (SealPage) BuildConsentPanel();      // CR-581: the page before the landing is a consent page: a centred panel, Accept / Decline at the screen centre
        else BuildLoginAndConsent(84f, 1100f, 944f);

        if (!string.IsNullOrEmpty(NoticeForNextShow))
        {
            // CR-269: the notice strip is the maintenance-notice banner, its text in the banner's open centre (top centre now, no panel to sit under)
            const float NW = 560f, NH = NW * 265f / 745f;
            var nbGo = new GameObject("NoticeBanner", typeof(RectTransform), typeof(Image)); nbGo.transform.SetParent(_canvasObj.transform, false);
            Image nb = nbGo.GetComponent<Image>(); nb.sprite = Resources.Load<Sprite>("UI/EventsV3_3DV1/pieces/Banner_Notice_Maintenance"); nb.preserveAspect = false; nb.raycastTarget = false;
            SetPx(nb.rectTransform, 680f, 32f, NW, NH);
            Text notice = UISharedFoundation.CreateText(_canvasObj.transform, "SignOutNotice", NoticeForNextShow, UITextRole.Body, TextAnchor.MiddleCenter,
                SubtitleIvory, true, new Vector2(1000f, 60f));
            notice.fontSize = 24;
            notice.raycastTarget = false;
            notice.horizontalOverflow = HorizontalWrapMode.Wrap; notice.resizeTextForBestFit = true; notice.resizeTextMinSize = 22; notice.resizeTextMaxSize = 24;
            SetPx(notice.rectTransform, 680f + NW * 0.32f, 32f + NH * 0.2f, NW * 0.56f, NH * 0.6f);
            ApplyStartupTextMaterial(notice);
            NoticeForNextShow = null;
        }

        if (!SealPage)
        {
        // ONE gold-edged pill (360 x 84) with a glow pulse behind it
        const float BtnW = 360f, BtnH = 84f;
        float bx = 84f, by = 848f;
        Image glow = new GameObject("ContinueGlow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        glow.transform.SetParent(_canvasObj.transform, false); glow.sprite = CombatFx.Glow(); glow.raycastTarget = false; glow.color = new Color(1f, 0.82f, 0.35f, 0.5f);
        SetPx(glow.rectTransform, bx - 40f, by - 34f, BtnW + 80f, BtnH + 68f);
        glow.gameObject.AddComponent<GlowPulse>().target = glow;
        GameObject continueBtn = new GameObject("Btn_Continue", typeof(RectTransform), typeof(Image), typeof(Button));
        continueBtn.transform.SetParent(_canvasObj.transform, false);
        Image continueImg = continueBtn.GetComponent<Image>();
        continueImg.sprite = LoginSprite("Button_Primary_Normal"); continueImg.preserveAspect = false; continueImg.raycastTarget = true;
        Button continueButton = continueBtn.GetComponent<Button>();
        continueButton.targetGraphic = continueImg;
        continueButton.transition = Selectable.Transition.SpriteSwap;
        continueButton.spriteState = new SpriteState { pressedSprite = LoginSprite("Button_Primary_Pressed"), disabledSprite = LoginSprite("Button_Primary_Disabled"), highlightedSprite = LoginSprite("Button_Primary_Normal"), selectedSprite = LoginSprite("Button_Primary_Normal") };
        SetPx(continueBtn.GetComponent<RectTransform>(), bx, by, BtnW, BtnH);
        continueButton.onClick.AddListener(OnContinuePressed);

        PlateField bl = PlateTextField.Load("Button_Primary_Normal", "label", LoginFields);
        Text continueLabel = UISharedFoundation.CreateText(_canvasObj.transform, "Text", StringTable.T("startupsoftlandingpresenter.continue", "CONTINUE"),
            UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(220f, 40f));
        // CR-353: the button reads just CONTINUE; the review marker lives only in the REVIEW BUILD tag
        continueLabel.fontSize = 32; continueLabel.fontStyle = FontStyle.Bold;
        continueLabel.resizeTextForBestFit = true; continueLabel.resizeTextMinSize = 20; continueLabel.resizeTextMaxSize = 32; continueLabel.horizontalOverflow = HorizontalWrapMode.Overflow; continueLabel.verticalOverflow = VerticalWrapMode.Overflow;
        continueLabel.raycastTarget = false;
        ApplyStartupTextMaterial(continueLabel);
        SetPx(continueLabel.rectTransform, bx + bl.x0 * BtnW, by + bl.y0 * BtnH, (bl.x1 - bl.x0) * BtnW, (bl.y1 - bl.y0) * BtnH);

        // the guest-progress notice: one small shadowed line under the terms
        Text guestNote = UISharedFoundation.CreateText(_canvasObj.transform, "GuestProgressNote", StringTable.T("closedtest.no_backup_short", "Saves on this device only. No cloud backup; reinstalling or clearing data erases it."),
            UITextRole.Caption, TextAnchor.MiddleLeft, SubtitleIvory, true, new Vector2(1000f, 36f));
        guestNote.fontSize = 24;
        guestNote.raycastTarget = false;
        guestNote.horizontalOverflow = HorizontalWrapMode.Wrap; guestNote.verticalOverflow = VerticalWrapMode.Truncate;
        Rect gnPx = SealPage ? SealGuestNotePx : GuestNotePx;
        SetPx(guestNote.rectTransform, gnPx.x, gnPx.y, gnPx.width, gnPx.height);
        ApplyStartupTextMaterial(guestNote);
        var gsh = guestNote.gameObject.AddComponent<Shadow>(); gsh.effectColor = new Color(0f, 0f, 0f, 0.9f); gsh.effectDistance = new Vector2(2f, -2f);

        }

        if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)
        {
            // CR-173: a small persistent tag, top-left of the panel's own corner area (no provider buttons, email field, age screen or disabled sign-in buttons exist on this landing)
            Text tag = UISharedFoundation.CreateText(_canvasObj.transform, "ReviewBuildTag", MyriadOfDragons.Metagame.ReviewBuild.Tag, UITextRole.Caption, TextAnchor.MiddleLeft, SubtitleIvory, true, new Vector2(300f, 30f));
            tag.fontSize = 22; tag.raycastTarget = false;
            SetPx(tag.rectTransform, 40f, 36f, 320f, 28f);      // CR-518: top-left corner: it sat on the last line of the terms block
            ApplyStartupTextMaterial(tag);
        }

        CanvasGroup group = _canvasObj.GetComponent<CanvasGroup>();
        if (group == null) group = _canvasObj.AddComponent<CanvasGroup>();
        group.interactable = true;
        group.blocksRaycasts = true;
        PresentationRevealRunner runner = _canvasObj.AddComponent<PresentationRevealRunner>();
        runner.Initialize(group, _canvasObj.GetComponent<RectTransform>());
    }

    // ---- CR-581: the consent page. A centred panel (the approved Login kit's Frame_Panel) with a short Terms of Service + Privacy text and two buttons, ACCEPT and DECLINE, at the screen centre.
    // Accept stores the acceptance exactly as Continue did (StartupConsent.Set) and goes on. Decline shows "You need to accept to play." with BACK (to the consent) and QUIT (Application.Quit).
    public const string ConsentContentName = "ConsentContent";
    private const float PanelX = 580f, PanelY = 148f, PanelW = 760f, PanelH = 783f;      // Frame_Panel 861 x 886 at the same ratio, centred on the 1920 x 1080 canvas
    private const float InnerX = 705f, InnerW = 510f;                                      // the panel's open marble window (about 16.5 to 84 percent across)
    private const float ButtonW = 250f, ButtonH = 60f, ButtonGap = 20f;      // CR-589: the button row sits directly under the text (its y is passed in)
    private GameObject _consentContent;

    private void BuildConsentPanel()
    {
        _consentChecked = StartupConsent.Given;
        Image frame = LoginImage(_canvasObj.transform, "ConsentPanel", "Frame_Panel", PanelX, PanelY, PanelW, PanelH);
        frame.preserveAspect = false;
        BuildConsentLogo();
        ShowConsent();
    }

    private static Sprite _logoSprite;

    /// <summary>CR-589: the Myriad of Dragons logo at top centre above the panel (about 156 px high, native aspect): the approved logo card (Chapter1LogoEndCard) cropped to the artwork, its dark edges feathered into the page.</summary>
    private void BuildConsentLogo()
    {
        if (_logoSprite == null)
        {
            Sprite card = Resources.Load<Sprite>("Cinematics/Chapter1/Opening/Chapter1LogoEndCard_Transparent");
            if (card == null || card.texture == null) return;
            _logoSprite = card;
        }
        const float h = 150f; // P2617: the crest horns reach the top edge (the logo overlapped them in the capture), so the logo stands in the top-left corner, clear of the crest and the frame.
        float w = h * _logoSprite.rect.width / _logoSprite.rect.height;
        var go = new GameObject("GameLogo", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_canvasObj.transform, false);
        Image img = go.GetComponent<Image>(); img.sprite = _logoSprite; img.preserveAspect = true; img.raycastTarget = false;
        SetPx(img.rectTransform, 56f, 36f, w, h);
        // The logo is a transparent cut-out: no dark feather plate behind or over it (it was the owner's "shaded box" and cut the M).
    }

    private void ClearConsentContent()
    {
        if (_consentContent != null) DestroyImmediate(_consentContent);
        _consentContent = new GameObject(ConsentContentName, typeof(RectTransform));
        _consentContent.transform.SetParent(_canvasObj.transform, false);
        var rt = (RectTransform)_consentContent.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private Text ConsentText(string name, string text, float y, float h, int size, int minSize, Color color, bool neverTruncate = false)
    {
        Text t = UISharedFoundation.CreateText(_consentContent.transform, name, text, UITextRole.Body, TextAnchor.MiddleCenter, color, true, new Vector2(InnerW, h));
        t.fontSize = size;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = neverTruncate ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;      // CR-589: the terms and the note are never cut: best-fit down to the floor, then they run on past the box
        t.resizeTextForBestFit = true; t.resizeTextMinSize = minSize; t.resizeTextMaxSize = size;
        t.raycastTarget = false;
        SetPx(t.rectTransform, InnerX, y, InnerW, h);
        ApplyStartupTextMaterial(t);
        t.fontSize = size; t.resizeTextMaxSize = size;
        return t;
    }

    private Button ConsentButton(string name, string label, string piece, float x, float y, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_consentContent.transform, false);
        Image img = go.GetComponent<Image>();
        img.sprite = LoginSprite(piece); img.preserveAspect = false; img.raycastTarget = true;
        Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
        b.onClick.AddListener(onClick);
        SetPx(go.GetComponent<RectTransform>(), x, y, ButtonW, ButtonH);
        Text t = UISharedFoundation.CreateText(go.transform, "Text", label, UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(ButtonW, ButtonH));
        t.fontSize = 30; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 30;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        UISharedFoundation.StretchFull(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(24f, 6f); t.rectTransform.offsetMax = new Vector2(-24f, -10f);
        ApplyStartupTextMaterial(t);
        t.fontSize = 30; t.resizeTextMaxSize = 30;
        return b;
    }

    private void ShowConsent()
    {
        ClearConsentContent();
        float row0 = 960f - ButtonW - ButtonGap * 0.5f, row1 = 960f + ButtonGap * 0.5f;
        Color gold = new Color(1f, 0.84f, 0.42f, 1f);
        Text title = ConsentText("Title", StringTable.T("startupsoftlandingpresenter.consent_title", "TERMS & PRIVACY"), 306f, 52f, 36, 24, gold);
        title.fontStyle = FontStyle.Bold;
        _disclaimerText = ConsentText("Disclaimer", StringTable.T("startupsoftlandingpresenter.consent_body",
            "By playing Myriad of Dragons you agree to the Terms of Service and the Privacy Policy. We collect only the data needed to run, secure and improve the game."), 366f, 232f, 26, 18, SubtitleIvory, true);      // CR-589: 232 tall: the whole text fits; best-fit to the 18 floor, wrap on, never truncated
        const float by = 610f;      // the buttons directly under the text box
        ConsentButton("Btn_Continue", StringTable.T("startupsoftlandingpresenter.accept", "ACCEPT"), "Button_Primary_Normal", row0, by, OnAcceptPressed);      // the name stays Btn_Continue: the one action that goes on
        ConsentButton("Btn_Decline", StringTable.T("startupsoftlandingpresenter.decline", "DECLINE"), "Button_Primary_Disabled", row1, by, OnDeclinePressed);
        ConsentText("GuestProgressNote", StringTable.T("startupsoftlandingpresenter.progress_is_saved_on_this_device_onl", "Progress stays on this device."), by + ButtonH + 14f, 76f, 24, 18, SubtitleIvory, true);
    }

    private void ShowDeclined()
    {
        ClearConsentContent();
        float row0 = 960f - ButtonW - ButtonGap * 0.5f, row1 = 960f + ButtonGap * 0.5f;
        Text title = ConsentText("Title", StringTable.T("startupsoftlandingpresenter.declined_title", "CONSENT NEEDED"), 306f, 52f, 36, 24, new Color(1f, 0.84f, 0.42f, 1f));
        title.fontStyle = FontStyle.Bold;
        _disclaimerText = ConsentText("Disclaimer", StringTable.T("startupsoftlandingpresenter.declined_body", "You need to accept to play."), 366f, 120f, 30, 18, SubtitleIvory, true);
        ConsentButton("Btn_Back", StringTable.T("startupsoftlandingpresenter.back", "BACK"), "Button_Primary_Normal", row0, 500f, ShowConsent);
        ConsentButton("Btn_Quit", StringTable.T("startupsoftlandingpresenter.quit", "QUIT"), "Button_Primary_Disabled", row1, 500f, QuitGame);
    }

    private void OnAcceptPressed() => OnContinuePressed();      // stores the acceptance (StartupConsent.Set(true)) and goes on, as Continue did
    private void OnDeclinePressed() => ShowDeclined();

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>CR-616 (C1): "[ROUNDC] C1 ok|FAIL accept=(x,y) decline=(x,y)": the two buttons on one row, mirrored about the screen centre x = 960.</summary>
    public string ConsentProbe()
    {
        Transform a = _consentContent != null ? _consentContent.transform.Find("Btn_Continue") : null, d = _consentContent != null ? _consentContent.transform.Find("Btn_Decline") : null;
        if (a == null || d == null) return "[ROUNDC] C1 FAIL no consent buttons";
        Vector3[] ca = new Vector3[4], cd = new Vector3[4]; ((RectTransform)a).GetWorldCorners(ca); ((RectTransform)d).GetWorldCorners(cd);
        Canvas c = _canvasObj != null ? _canvasObj.GetComponent<Canvas>() : null; float k = c != null && c.pixelRect.width > 0f ? 1920f / c.pixelRect.width : 1f;
        float ax = (ca[0].x + ca[2].x) * 0.5f * k, dx = (cd[0].x + cd[2].x) * 0.5f * k, ay = (ca[0].y + ca[2].y) * 0.5f * k, dy = (cd[0].y + cd[2].y) * 0.5f * k;
        bool ok = Mathf.Abs((ax + dx) * 0.5f - 960f) < 4f && Mathf.Abs(ay - dy) < 2f && ax < 960f && dx > 960f;
        return "[ROUNDC] C1 " + (ok ? "ok" : "FAIL") + " accept=(" + ax.ToString("0") + "," + ay.ToString("0") + ") decline=(" + dx.ToString("0") + "," + dy.ToString("0") + ")";
    }

    /// <summary>Exposed for tests: the consent page's Decline / Back / Quit without a simulated click.</summary>
    public void PressDeclineForTests() => OnDeclinePressed();
    public void PressBackFromDeclineForTests() => ShowConsent();

    /// <summary>The terms/privacy line. Owner decision 2026-10-06: the Facebook and Google "coming soon" entries are gone - one Continue plays as a
    /// guest. No provider button, no provider status line and no new copy.</summary>
    private void BuildLoginAndConsent(float cx, float cw, float y)
    {
        // Terms/Privacy is a persisted acknowledgement, not a gate: the first Continue records it (PlayerPrefs), and every later launch just states that it was accepted.
        // CR-168: the line sits beside a Checkbox_Off / Checkbox_On piece (visual: on once accepted, tappable to show it; Continue is never blocked by it).
        _consentChecked = StartupConsent.Given;
        AddTextPlate("TermsPlate", SealPage ? SealTermsPlatePx : TermsPlatePx);      // CR-518: the terms line and the guest note share one solid plate
        const float Box = 40f;
        GameObject cbGo = new GameObject("Checkbox", typeof(RectTransform), typeof(Image), typeof(Button));
        cbGo.transform.SetParent(_canvasObj.transform, false);
        _checkboxImg = cbGo.GetComponent<Image>(); _checkboxImg.preserveAspect = true; _checkboxImg.raycastTarget = true;
        Button cb = cbGo.GetComponent<Button>(); cb.targetGraphic = _checkboxImg; cb.transition = Selectable.Transition.None;
        cb.onClick.AddListener(() => { _consentChecked = !_consentChecked; _checkboxImg.sprite = LoginSprite(_consentChecked ? "Checkbox_On" : "Checkbox_Off"); });
        _checkboxImg.sprite = LoginSprite(_consentChecked ? "Checkbox_On" : "Checkbox_Off");
        SetPx(cbGo.GetComponent<RectTransform>(), cx, y, Box, Box);      // CR-171: level with the first line of the terms
        _disclaimerText = UISharedFoundation.CreateText(_canvasObj.transform, "Disclaimer",
            StartupConsent.Given ? DisclaimerAcknowledgedCopy : DisclaimerCopy,
            UITextRole.Body, TextAnchor.MiddleLeft, SubtitleIvory, true, new Vector2(1000f, 40f));
        _disclaimerText.fontSize = 26;
        _disclaimerText.horizontalOverflow = HorizontalWrapMode.Wrap; _disclaimerText.verticalOverflow = VerticalWrapMode.Truncate;
        _disclaimerText.resizeTextForBestFit = true; _disclaimerText.resizeTextMinSize = 24; _disclaimerText.resizeTextMaxSize = 26;
        if (SealPage) SetPx(_disclaimerText.rectTransform, cx + Box + 12f, y - 6f, cw - Box - 12f, 62f);      // the seal page: the terms line wraps to two lines on a plate that stays clear of the seal's lower point
        else SetPx(_disclaimerText.rectTransform, cx + Box + 12f, y - 2f, cw - Box - 12f, 46f);
        var dsh = _disclaimerText.gameObject.AddComponent<Shadow>(); dsh.effectColor = new Color(0f, 0f, 0f, 0.9f); dsh.effectDistance = new Vector2(2f, -2f);
        ApplyStartupTextMaterial(_disclaimerText);
        _disclaimerText.alignment = TextAnchor.MiddleLeft;
    }

    private static Sprite _cornerGrad;
    /// <summary>CR-362: a soft dark gradient: darkest at the lower-left corner, clear toward the upper-right (no box edge).</summary>
    private static Sprite CornerGradient()
    {
        if (_cornerGrad != null) return _cornerGrad;
        var tex = new Texture2D(64, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 32; y++) for (int x = 0; x < 64; x++)
        {
            float dx = x / 63f, dy = 1f - y / 31f;      // texture y 0 is the bottom: dy = 0 at the top edge, 1 at the bottom
            float d = Mathf.Sqrt(dx * dx * 0.8f + (1f - dy) * (1f - dy) * 1.2f);
            float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply(); return _cornerGrad = Sprite.Create(tex, new Rect(0, 0, 64, 32), new Vector2(0.5f, 0.5f), 100f);
    }

    private const string LoginRoot = "UI/LoginOnboarding3DV1/pieces/", LoginFields = "UI/plate_text_fields_loginonboarding3dv1";
    private bool _consentChecked;
    private Image _checkboxImg;
    private static Sprite LoginSprite(string piece) => EmpireSpriteLoader.Load(LoginRoot + piece);

    private static Image LoginImage(Transform parent, string name, string piece, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = LoginSprite(piece); img.preserveAspect = false; img.raycastTarget = false; img.enabled = img.sprite != null;
        SetPx(img.rectTransform, x, y, w, h);
        return img;
    }

    /// <summary>Exposed for tests: exercises exactly what Btn_Continue's onClick does, without
    /// needing a simulated UI click.</summary>
    public void PressContinueForTests() => OnContinuePressed();

    private void OnContinuePressed()
    {
        Breadcrumb("StartupSoftLandingPresenter.OnContinuePressed");
        StartupConsent.Set(true);   // continuing is the acknowledgement of the Terms/Privacy line above; never a gate
        BootDiagnostics.Stage("consentAccepted");
        // LOGIN-3 (owner 2026-10-13: no standalone age screen; MT-3): a guest is never asked for a birth date. The Welcome screen appears only when at least one provider is
        // configured AND integrated, and never in the review build (single Continue). The date of birth is asked inside Create Account, when a provider is first chosen.
        if (Application.isPlaying)
        {
            var offered = MyriadOfDragons.UI.LoginProviderConfig.Offered();
            if (MyriadOfDragons.UI.LoginFlow.ShouldShowWelcome(offered, MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.UI.DemoBuild.WindowsDemo,      // CR-781 / CR-796: only the Windows demo (the DEMO define) skips the login Welcome; the Android closed-test build keeps it
 MyriadOfDragons.UI.AccountLinkPrompt.IsAlreadyLinked(), MyriadOfDragons.UI.LoginFlow.AccountsAllowed, MyriadOfDragons.UI.LoginFlow.GuestChosen))
            {
                TeardownUI();
                MyriadOfDragons.UI.LoginFlowController.Begin(gameObject, offered, new MyriadOfDragons.Account.UnityAccountAuthClient(), MyriadOfDragons.UI.LoginProviderConfig.TokenSource, () => MyriadOfDragons.UI.CloudSaveFlow.AfterSignIn(gameObject, ContinueToHome));      // a signed-in player with progress in the cloud is offered LOAD MY PROGRESS first
                return;
            }
            // MT-21: an already-linked player whose cloud holds progress this device lacks sees the Returning Player screen (LOAD MY PROGRESS); otherwise this goes straight on
            if (!MyriadOfDragons.Metagame.ReviewBuild.IsOn && !MyriadOfDragons.UI.DemoBuild.WindowsDemo && MyriadOfDragons.UI.AccountLinkPrompt.IsAlreadyLinked())
            {
                TeardownUI();
                string playerName = MyriadOfDragons.Data.SaveManager.SaveData != null ? MyriadOfDragons.Data.SaveManager.SaveData.playerName : string.Empty;
                MyriadOfDragons.UI.CloudSaveFlow.ReturningAtLaunch(gameObject, playerName, ContinueToHome, () =>
                    MyriadOfDragons.UI.LoginFlowController.Begin(gameObject, MyriadOfDragons.UI.LoginProviderConfig.Offered(), new MyriadOfDragons.Account.UnityAccountAuthClient(), MyriadOfDragons.UI.LoginProviderConfig.TokenSource,
                        () => MyriadOfDragons.UI.CloudSaveFlow.AfterSignIn(gameObject, ContinueToHome)));
                return;
            }
        }
        ContinueToHome();
    }

    private void ContinueToHome()
    {
        Breadcrumb("StartupSoftLandingPresenter.ContinueToHome");
        BootDiagnostics.Stage("homeInit");
        MyriadOfDragons.Purchasing.PaidPurchaseRecovery.RecoverAtLaunch();      // MT-23: a purchase paid before a crash is finished now
        // First-run and returning both route here. Home keeps its own first-run state (the WELCOME / Start Tutorial
        // card); a first-run player is additionally sent straight into that same tutorial (see below). Same
        // construction GameBootstrapLoader.Bootstrap() used to perform directly.
        TeardownUI();

        // The Startup-to-Home hop is the one existing loading seam: the sigil covers it. It is NOT a timed splash - it is shown
        // only until Home (and, for a fresh player, the tutorial hand-off) has actually been constructed, so it never delays
        // the automatic tutorial start by any fixed interval.
        _loadingOverlay = LoadingSigilOverlay.Show(transform);
        if (Application.isPlaying) StartCoroutine(FinishTransitionNextFrame());   // one frame so the sigil is on screen before the build hitches
        else FinishTransitionToHome();                                          // EditMode cannot run coroutines
    }

    private System.Collections.IEnumerator FinishTransitionNextFrame()
    {
        Breadcrumb("StartupSoftLandingPresenter.FinishTransitionNextFrame");
        yield return null;
        FinishTransitionToHome();
    }

    private void FinishTransitionToHome()
    {
        Breadcrumb("StartupSoftLandingPresenter.FinishTransitionToHome");
        BootDiagnostics.Stage("empireBuildStart");
        HomePagePresenter home = gameObject.AddComponent<HomePagePresenter>();
        // Fresh player (onboarding incomplete): Continue goes straight to the tutorial Story. Returning player: Home.
        home.RequestTutorialAutoStartIfOnboardingIncomplete();
        if (_loadingOverlay != null)
        {
            _loadingOverlay.Hide();
            _loadingOverlay = null;
        }
        // DestroyImmediate, not Destroy: this runs from Initialize()'s call chain (Awake() at real
        // boot, or a direct test call), and Destroy() logs an EditMode error / is deferred rather
        // than applied, same rule Initialize()-reachable code follows project-wide.
        DestroyImmediate(this);
    }

    public void ForceOpenHomeForBoot()
    {
        if (!StartupConsent.Given || !IsUp) return;
        Debug.Log("[BOOT] stall recovery: forcing the normal Continue-to-Home path");
        ContinueToHome();
    }

    private void TeardownUI()
    {
        if (_canvasObj != null) DestroyImmediate(_canvasObj);
        _canvasObj = null;
        IsUp = false;
    }

    // CreateScreenCanvas builds a standalone, root-level GameObject (not parented under this
    // component's host) - destroying the host alone leaves it orphaned in the scene, exactly the
    // real leak Background_BindsTheExactApprovedStartupAsset (the first test here that builds and
    // inspects without ever pressing Continue) surfaced against a later test's GameObject.Find.
    // Matches the established pattern (e.g. EmpirePresenter.OnDestroy) project-wide.
    private void OnDestroy() => TeardownUI();

    /// <summary>UIUX geometry handoff s.2 rect (x, y, w, h) on the 1920x1080 canvas, top-left origin.</summary>
    // CR-518: the landing's text blocks on 1920x1080 (top-left origin): the welcome line and the terms block each stand on a plate that holds every line of it
    public static readonly Rect SubtitlePx = new Rect(84f, 776f, 1100f, 40f), SubtitlePlatePx = new Rect(60f, 766f, 1150f, 60f);
    public static readonly Rect GuestNotePx = new Rect(136f, 990f, 1000f, 34f), TermsPlatePx = new Rect(60f, 938f, 1150f, 98f);

    /// <summary>The seal page's terms block (top-left origin): left of the seal's lower point (the seal spans about x 530-1390, its point sits near x 960), inside the 1048 px bottom safe edge.</summary>
    public static readonly Rect SealTermsPlatePx = new Rect(60f, 936f, 820f, 112f), SealGuestNotePx = new Rect(136f, 1004f, 720f, 34f);

    private void AddTextPlate(string name, Rect px)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_canvasObj.transform, false);
        Image img = go.GetComponent<Image>();
        Color fill = new Color(0.03f, 0.035f, 0.05f, 0.86f);
        img.sprite = UISharedFoundation.CreateRoundedPanelSprite(fill, fill, 6);
        img.type = Image.Type.Simple; img.color = Color.white; img.raycastTarget = false;
        SetPx(img.rectTransform, px.x, px.y, px.width, px.height);
    }

    private static void SetPx(RectTransform rect, float x, float y, float w, float h) =>
        SetNorm(rect, x / 1920f, 1f - (y + h) / 1080f, (x + w) / 1920f, 1f - y / 1080f);

    private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
