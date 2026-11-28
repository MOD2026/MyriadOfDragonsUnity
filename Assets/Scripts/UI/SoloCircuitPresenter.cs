using System;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Solo Collection Circuit - the player-reachable screen for the three daily trials.
    ///
    /// POPUP over Empire - NOT a fullscreen swap. This was originally built fullscreen and is
    /// corrected here, before anything wired an entry point to it, on real evidence rather than
    /// preference:
    ///   - ST's locked framing (2026-08-26) puts the Circuit under "the Empire's War Room".
    ///   - The War Room entry already exists at EmpirePresenter.cs:596 and opens
    ///     TacticalPuzzlePresenter "as an overlay, leaving the Empire canvas underneath".
    ///   - CR reverted the identical fullscreen assumption on Guild Hall in 7185a4c, twice-burned.
    /// So the Circuit follows the same convention as EmpireBuildingDetail / GuildHallEntry /
    /// TacticalPuzzle: EmpireCanvas stays alive and findable below this screen.
    ///
    /// The practical consequence: this screen MUST NOT call CleanupStaleMetagameCanvases. Doing so
    /// destroys EmpireCanvas out from under a popup, which is exactly the bug CR spent a cycle
    /// reverting.
    ///
    /// RESOLVED 2026-08-26: "SoloCircuitCanvas" is now in
    /// CampaignMapPresenter.CleanupStaleMetagameCanvases' master list (CC-authorized one-time
    /// exception, same pattern as TacticalPuzzleCanvas) - any other screen can now clean up a
    /// stale Circuit canvas, matching every other popup in this family.
    ///
    /// All real logic lives in SoloCollectionCircuit / SoloCircuitDailySeed /
    /// SoloCircuitCollectionRule as plain testable classes. This MonoBehaviour supplies timing and
    /// pixels only, per CLAUDE.md non-negotiable #6.
    /// </summary>
    public class SoloCircuitPresenter : MonoBehaviour
    {
        public const string CanvasName = "SoloCircuitCanvas";
        
        /// <summary>Owner-approved landscape backdrop from the Revamp V2 SoloCircuitV1 art package.
        /// Wired through CreateFullscreenBackground so a missing load falls back to a solid opaque colour.</summary>
        public const string BackdropResourcePath = "UI/SoloCircuitV1/solo_circuit_backdrop_landscape_v1";

        private GameObject _canvasObj;
        private CanvasGroup _rootCanvasGroup;
        private Action _onBack;
        private Action _onCampaign;
        private PlayerProfile _profile;
        private DateTime _nowUtc;

        public GameObject CanvasObjectForTests => _canvasObj;

        /// <summary>
        /// nowUtc is injected rather than read from DateTime.UtcNow so an EditMode test can drive a
        /// day boundary, a completed cycle, or a clock rollback without touching the machine clock -
        /// the same reason every entry point in SoloCollectionCircuit takes it.
        /// </summary>
        /// <summary>onStartBattle (UX76): what a trial's START launches - a real battle against an AI deck (HomePagePresenter.StartCommandCircuitBattle).
        /// When null the presenter looks up the HomePagePresenter in the scene; with neither, START does nothing. It never opens the War Room puzzle.</summary>
        public void Initialize(PlayerProfile profile, DateTime nowUtc, Action onBack, Action onCampaign = null, Func<SoloCircuitTrial, bool> onStartBattle = null)
        {
            _profile = profile;
            _nowUtc = nowUtc;
            _onBack = onBack;
            _onCampaign = onCampaign;
            _onStartBattle = onStartBattle;
            BuildUI();
        }

        private Func<SoloCircuitTrial, bool> _onStartBattle;

        public void PressBackForTests() => Close();

        /// <summary>EditMode cannot click a real Button - drives the same handler a tap would.</summary>
        public void PressTrialForTests(SoloCircuitTrial trial) => AttemptTrial(trial);

        public string TrialStatusForTests(SoloCircuitTrial trial) => DescribeTrial(trial);

        public CommandCircuitTrialDefinition TrialDefinitionForTests(SoloCircuitTrial trial) =>
            CommandCircuitTrials.For(trial);

        public bool PlayInteractableForTests(SoloCircuitTrial trial) =>
            _playButtons.TryGetValue(trial, out Button b) && b != null && b.interactable;

        public bool PlayDimmedForTests(SoloCircuitTrial trial) =>
            _playButtons.TryGetValue(trial, out Button b) && b != null && PresentationControlState.IsDimmed(b.gameObject);

        public string PlayLabelForTests(SoloCircuitTrial trial) =>
            _playButtons.TryGetValue(trial, out Button b) && b != null ? b.GetComponentInChildren<Text>()?.text : null;

        private readonly System.Collections.Generic.Dictionary<SoloCircuitTrial, Button> _playButtons =
            new System.Collections.Generic.Dictionary<SoloCircuitTrial, Button>();

        /// <summary>Whether a trial's PLAY tap can do anything in the current state - the same facts
        /// AttemptTrial already acts on. No profile: nothing to check against. Cleared today: nothing
        /// left to do. Tactical Brief with no puzzle available: nothing to open. Formation is played in
        /// battle (its tap is a designed no-op with the rule shown), so it stays as it was.</summary>
        /// <summary>The first trial (Formation, Collection, Tactical Brief) not yet cleared today. Only this trial may have an
        /// active PLAY; cleared trials are done and later ones stay locked until it clears. Null when nothing is left.</summary>
        private SoloCircuitTrial? NextUnclearedTrial()
        {
            if (Progress == null) return null;
            foreach (SoloCircuitTrial t in System.Enum.GetValues(typeof(SoloCircuitTrial)))
                if (!IsCleared(t)) return t;
            return null;
        }

        private bool CanAttempt(SoloCircuitTrial trial)
        {
            if (Progress == null || IsCleared(trial)) return false;
            return !IsLocked(trial);
        }

        /// <summary>UX76: the third trial (Forgotten Sanctum) stays locked until the other two are cleared today.</summary>
        private bool IsLocked(SoloCircuitTrial trial) =>
            trial == SoloCircuitTrial.TacticalBrief && !IsCleared(trial)
            && !(IsCleared(SoloCircuitTrial.Formation) && IsCleared(SoloCircuitTrial.Collection));

        private SoloCircuitProgress Progress =>
            _profile != null ? _profile.soloCircuitProgress : null;

        private void BuildUI()
        {
            TeardownUI();

            // Deliberately NO CleanupStaleMetagameCanvases: this is a popup and EmpireCanvas must
            // survive underneath it. See the class header - calling it here is the exact regression
            // 7185a4c reverted on Guild Hall.

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            GuildKitSkin.Attach(_canvasObj); // WH-22: Cinzel 22px+, kit-framed panels
            _playButtons.Clear();
            _rootCanvasGroup = _canvasObj.AddComponent<CanvasGroup>();
            canvas.sortingOrder = 40;   // popup band, same as GuildHallEntryCanvas

            // Guaranteed-opaque base with backdrop art. EmpireCanvas is genuinely alive underneath,
            // so any gap left by a preserveAspect background would let it both show through AND stay
            // clickable. That was CR's real root cause on Guild Hall (7185a4c). The backdrop must be
            // opaque to prevent this - the solid fallback colour holds that contract if art load fails.
            // The interaction blocker is its own invisible raycast layer, NOT the art: it sits first
            // (behind everything), swallows taps aimed at the live EmpireCanvas underneath, and never
            // sits above this popup's own controls. Decorative art is non-raycast.
            _popupBlocker = CreatePopupBlocker(_canvasObj.transform);

            Image backdrop = UISharedFoundation.CreateFullscreenBackground(
                _canvasObj.transform, null, UIFrozenTokens.ColorBackground);
            // CommandCircuit3DV1 has no backdrop plate; keep the canvas opaque and remove the
            // legacy SoloCircuit/FrontierV2 painted layer from this screen's draw path.
            backdrop.sprite = Resources.Load<Sprite>("UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_Normal_1920x1080")      // CR-503a: the approved FeatureCircuit backdrop
                ?? Resources.Load<Sprite>("UI/FieldOperations/FO_Backdrop_Clean_1920x1080");      // the old plate only if the approved one is missing
            backdrop.type = Image.Type.Simple;
            backdrop.color = backdrop.sprite != null ? Color.white : UIFrozenTokens.ColorBackground;
            backdrop.raycastTarget = false;

            BuildHeader();
            BuildTrialRows();
            VanguardHowTo.Attach(_canvasObj.transform, VanguardMode.CommandCircuit);      // CR-584

            // CC9 metagame transition slice: entry fade / loading-to-content handoff - same
            // pattern and reasoning as EmpirePresenter.BuildUI (see ScreenTransitionPresentation's
            // own doc comment). EditMode-safe: no coroutine runs outside Play Mode, so structural
            // tests reading this popup right after BuildUI() are unaffected.
            if (Application.isPlaying)
            {
                StartCoroutine(ScreenTransitionPresentation.FadeIn(
                    _rootCanvasGroup, ScreenTransitionPresentation.EntryFadeMs, MotionPolicy.ReduceMotion));
            }
        }

        public const string PopupBlockerName = "PopupBlocker";
        private Image _popupBlocker;

        public bool PopupBlockerActiveForTests => _popupBlocker != null && _popupBlocker.raycastTarget;

        /// <summary>Invisible, full-screen, raycast-only. Alpha 0 so it draws nothing.</summary>
        private static Image CreatePopupBlocker(Transform parent)
        {
            GameObject go = new GameObject(PopupBlockerName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull(go.GetComponent<RectTransform>());
            Image image = go.GetComponent<Image>();
            image.sprite = null;
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            go.transform.SetAsFirstSibling();
            return image;
        }

        private void BuildHeader()
        {
            SoloCollectionCircuit.EnsureCurrentDay(Progress, _nowUtc);      // CR-138: opening the screen on a new UTC day issues that day's allotment (a rolled-back clock does nothing); the screen can then show the carryover
            RectTransform header = UISharedFoundation.CreateHeaderShell(
                _canvasObj.transform, "SoloCircuitHeader", 140f, null, UIFrozenTokens.ColorHeader);
            Image headerArt = header.GetComponent<Image>();
            if (headerArt != null)
            {
                headerArt.sprite = Cc("CC_Header_Strip");      // CR-580: the V5 utility piece (9-sliced by its imported borders)
                headerArt.type = headerArt.sprite != null && headerArt.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                headerArt.color = Color.white;
            }

            // EVERY CHILD BELOW IS EXPLICITLY BANDED, and that is the whole fix for this screen.
            //
            // UISharedFoundation.CreateText sets ONLY sizeDelta - it never touches
            // anchorMin/anchorMax/anchoredPosition. So every child defaults to Unity's centre
            // anchor and lands stacked on the parent's centre point. The TextAnchor argument I was
            // passing (UpperLeft/MiddleLeft/...) aligns text INSIDE its own rect; it does not
            // position the rect. I read it as layout and it is not, which is why the BACK button
            // sat on top of the title and every trial's description printed over its own heading.
            Text title = UISharedFoundation.CreateText(
                header, "Title", StringTable.T("solocircuitpresenter.command_circuit", "COMMAND CIRCUIT"), UITextRole.Title, TextAnchor.MiddleCenter,
                UIFrozenTokens.ColorTextPrimary, false, new Vector2(900f, 46f));
            title.fontSize = 44;
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 26; title.resizeTextMaxSize = 44;
            Place(title.rectTransform, 440f, 40f, 1040f, 46f);      // CR-840: the title and the second line both stand inside the strip (the strip's lower border is at about y 122)      // CR-648: title band y 52-98: the glyph tops stand about 60 px from the screen edge (the 40 px top inset plus the crest)      // CR-643: the title box top is y 42, inside the safe area (top inset 40) - CR-633 put it at 38; it ends y 90      // CR-633: its own band (y 38-92) BELOW the crest ornament at the strip top

            // ST's locked framing (2026-08-26). Institutionally attributed to the War Room -
            // deliberately avatar-less, so no new speaker or portrait is needed.
            Text framing = UISharedFoundation.CreateText(
                header, "Framing",
                StringTable.T("solocircuitpresenter.three_trials_a_stronger_tomorrow", "Three trials. A stronger tomorrow."),
                UITextRole.Caption, TextAnchor.MiddleCenter,
                UIFrozenTokens.ColorTextPrimary, false, new Vector2(1500f, 34f));
            framing.fontSize = 24;
            framing.fontStyle = FontStyle.Italic;
            framing.horizontalOverflow = HorizontalWrapMode.Overflow; framing.verticalOverflow = VerticalWrapMode.Overflow;
            framing.raycastTarget = false;
            Place(framing.rectTransform, 440f, 88f, 520f, 24f);      // CR-643: second baseline y 92-118, above the strip's lower border (which crossed it at y 118-128)      // CR-633: second baseline (y 98-126) for subtitle, DAILY TRIALS and the reset timer      // subtitle has its own band, clear of the title and DAILY TRIALS

            // DAILY TRIALS and the reset countdown: one line at the right of the subtitle, inside the strip
            Text daily = UISharedFoundation.CreateText(header, "DailyTrials", StringTable.T("solocircuitpresenter.daily_trials", "DAILY TRIALS"), UITextRole.Caption,
                TextAnchor.MiddleRight, new Color(0.96f, 0.84f, 0.50f, 1f), false, new Vector2(300f, 30f));
            daily.fontSize = 24; daily.fontStyle = FontStyle.Bold;
            Place(daily.rectTransform, 1040f, 88f, 260f, 24f);

            // UX76: the daily reset countdown (to the next UTC day)
            System.TimeSpan untilReset = _nowUtc.Date.AddDays(1) - _nowUtc;
            Text resetLine = UISharedFoundation.CreateText(
                header, "ResetLine", StringTable.F("solocircuitpresenter.resets_in", "Resets in {0}h {1}m", (int)untilReset.TotalHours, untilReset.Minutes.ToString("00")),
                UITextRole.Caption, TextAnchor.MiddleLeft, UIFrozenTokens.ColorTextPrimary, false, new Vector2(300f, 34f));
            resetLine.fontSize = 22;
            resetLine.fontStyle = FontStyle.Bold;
            Place(resetLine.rectTransform, 1320f, 88f, 250f, 24f);

            // the wallet pill: Materials only (the one currency the Circuit pays), the Materials icon and the profile's balance
            Image pill = NewImage(header, "WalletPill", Cc("CC_Plate_Wide_Plain"), 1590f, 26f, 290f, 66f, false);
            pill.type = pill.sprite != null && pill.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            if (pill.type == Image.Type.Sliced) UISharedFoundation.FitSlicedBorderToRect(pill);
            NewImage(pill.transform, "MaterialsIcon", CurrencyIcons.Get(CurrencyKind.Materials, 64f), 30f, 11f, 44f, 44f);
            long materials = _profile != null ? Math.Max(0, _profile.constructionMaterials) : 0;
            Text mt = UISharedFoundation.CreateText(pill.transform, "MaterialsValue", materials.ToString("N0"), UITextRole.Caption, TextAnchor.MiddleCenter, UIFrozenTokens.ColorTextPrimary, false, new Vector2(170f, 44f));
            mt.fontSize = 30; mt.fontStyle = FontStyle.Bold; mt.raycastTarget = false;
            Place(mt.rectTransform, 84f, 11f, 170f, 44f);

            // The one shared Back (160x96 at 48,32); the title/framing bands start right of x=208.
            UiBackButton.Create(header, Close);
        }

        /// <summary>
        /// Anchors a child to an explicit normalised band of its parent.
        ///
        /// Named `SetNorm` to match the convention every other presenter already uses (23 files
        /// carry an identical private helper). I originally wrote this as `SetNorm()` - a third name
        /// for a thing that already had one, which is how a codebase ends up with three spellings
        /// of the same idea.
        ///
        /// It exists at all because CreateText/CreateButton size their rects but never place them:
        /// without this call every child of a panel sits on the same centre point and silently
        /// overlaps. That is not a quirk of those helpers - it is the established contract, and
        /// every other presenter honours it. I simply omitted the step.
        /// </summary>
        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // UX76 layout, 1920x1080 canvas pixels, top-left origin. Children of a card are placed in pixels INSIDE the card (never as fractions of the canvas).
        // CR-580: the three CC_Arch_Card_* pieces are drawn at their NATIVE size (418 x 754), never stretched.
        private const float CardW = 418f;
        private const float CardH = 754f;
        private const float CardGap = 72f;
        private const float CardTop = 120f;
        private static Sprite Cc(string piece) => Resources.Load<Sprite>("UI/UtilityPieces4DV1/CommandCircuit/" + piece);

        private static Sprite _archMask;
        /// <summary>A generated arch (rectangle with a half-circle top) used as the stencil mask of the trial picture, so it fills the card's arched window and nothing spills over the gold arch.</summary>
        private static Sprite ArchMask()
        {
            if (_archMask != null) return _archMask;
            const int w = 130, h = 134;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            float r = w * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float top = h - y;      // distance from the top edge (texture y grows upward, the arch is on the top)
                    float a = 1f;
                    if (top < r) { float dx = x + 0.5f - r, dy = r - top; float d = Mathf.Sqrt(dx * dx + dy * dy); a = Mathf.Clamp01(r - d + 0.5f); }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            _archMask = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _archMask.hideFlags = HideFlags.HideAndDontSave;
            return _archMask;
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, bool preserveAspect = true)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            if (sprite == null) image.color = Color.clear;
            Place(image.rectTransform, x, y, w, h);
            return image;
        }

        private static Sprite _discSprite;
        /// <summary>A plain anti-aliased disc, used to dim a progress node that is not cleared yet.</summary>
        private static Sprite DiscSprite()
        {
            if (_discSprite != null) return _discSprite;
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int py = 0; py < n; py++)
                for (int px = 0; px < n; px++)
                {
                    float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, Mathf.Clamp01(n * 0.5f - d)));
                }
            tex.Apply();
            _discSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _discSprite.hideFlags = HideFlags.HideAndDontSave;
            return _discSprite;
        }

        private void BuildTrialRows()
        {
            GameObject body = new GameObject("TrialList", typeof(RectTransform));
            body.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(body.GetComponent<RectTransform>());

            // Three tall arched cards side by side. Names, descriptions and the lock rule are the owner-approved UX76 copy.
            float startX = (1920f - (3f * CardW + 2f * CardGap)) * 0.5f;
            BuildTrialRow(body.transform, SoloCircuitTrial.Formation, startX,
                StringTable.T("solocircuitpresenter.broken_causeway", "Broken Causeway"),
                StringTable.T("solocircuitpresenter.face_the_relentless_advance", "Face the relentless advance and hold the line."));
            BuildTrialRow(body.transform, SoloCircuitTrial.Collection, startX + CardW + CardGap,
                StringTable.T("solocircuitpresenter.silent_gardens", "Silent Gardens"),
                StringTable.T("solocircuitpresenter.endure_the_waking_wilds", "Endure the waking wilds and restore the balance."));
            BuildTrialRow(body.transform, SoloCircuitTrial.TacticalBrief, startX + 2f * (CardW + CardGap),
                StringTable.T("solocircuitpresenter.forgotten_sanctum", "Forgotten Sanctum"),
                StringTable.T("solocircuitpresenter.prove_your_mastery_to_unlock", "Prove your mastery to unlock this trial."));

            GameObject footer = new GameObject("CircuitFooter", typeof(RectTransform));
            footer.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(footer.GetComponent<RectTransform>());
            BuildProgressTrack(footer.transform);
        }

        public const float PortraitCardHeight = 560f;
        public const float TrialRowHeight = 260f;      // the next uncleared trial: the dominant row
        public const float SecondaryRowHeight = 96f;   // locked / cleared trials: short, visually secondary
        public const float CycleRowHeight = 84f;       // compact footer

        /// <summary>Cleared trials read as done at a glance: the card itself is tinted emerald and the label
        /// is bright, not just a dimmed disabled button on an otherwise identical card.</summary>
        public static readonly Color ClearedCardColor = new Color(0.16f, 0.36f, 0.26f, 1f);
        public static readonly Color ClearedLabelColor = new Color(0.70f, 0.92f, 0.74f, 1f);

        private static void FixHeight(RectTransform card, float height)
        {
            LayoutElement element = card.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            element.flexibleHeight = 0f;
        }

        private void BuildTrialRow(Transform parent, SoloCircuitTrial trial, float x, string label, string flavour)
        {
            bool cleared = IsCleared(trial);
            bool locked = IsLocked(trial);
            bool available = !cleared && !locked;

            GameObject cardObj = new GameObject("Trial_" + trial, typeof(RectTransform));
            cardObj.transform.SetParent(parent, false);
            RectTransform card = cardObj.GetComponent<RectTransform>();
            Place(card, x, CardTop, CardW, CardH);

            // the card piece is the base (blue = available, green = cleared, grey = locked); the trial picture sits ABOVE it inside the arched window (masked to an arch), the gold arch is the card's own
            string cardPiece = cleared ? "CC_Arch_Card_Green" : locked ? "CC_Arch_Card_Grey" : "CC_Arch_Card_Blue";
            NewImage(card, "Frame", Cc(cardPiece), 0f, 0f, CardW, CardH, false);

            const float winX = 52f, winY = 72f, winW = 252f, winH = 260f;
            GameObject window = new GameObject("ArtWindow", typeof(RectTransform), typeof(Image), typeof(Mask));
            window.transform.SetParent(card, false);
            Place(window.GetComponent<RectTransform>(), winX, winY, winW, winH);
            Image maskImg = window.GetComponent<Image>(); maskImg.sprite = ArchMask(); maskImg.type = Image.Type.Simple; maskImg.raycastTarget = false;
            window.GetComponent<Mask>().showMaskGraphic = false;
            string artName = trial == SoloCircuitTrial.Formation ? "FO_Tile_CommandCircuit_Picture"
                : trial == SoloCircuitTrial.Collection ? "FO_Tile_EmpireExpedition_Picture" : "FO_Tile_WarRoom_Picture";
            Sprite artSprite = Resources.Load<Sprite>("UI/FieldOperations/" + artName);
            float artW = winW, artH = winH;
            if (artSprite != null && artSprite.rect.height > 0f)
            {
                float scale = Mathf.Max(winW / artSprite.rect.width, winH / artSprite.rect.height);
                artW = artSprite.rect.width * scale; artH = artSprite.rect.height * scale;
            }
            Image art = NewImage(window.transform, "TrialArt", artSprite, (winW - artW) * 0.5f, (winH - artH) * 0.5f, artW, artH, false);
            if (artSprite != null) art.color = locked ? new Color(0.36f, 0.38f, 0.46f, 1f) : cleared ? new Color(0.78f, 0.82f, 0.78f, 1f) : Color.white;

            // the name on the card's name plate, the description in its text box (pixel boxes inside the card, measured on the piece)
            Text title = UISharedFoundation.CreateText(
                card, "Label", label, UITextRole.Title, TextAnchor.MiddleCenter,
                locked ? new Color(0.72f, 0.7f, 0.66f, 1f) : UIFrozenTokens.ColorTextPrimary, false, new Vector2(264f, 52f));
            title.fontStyle = FontStyle.Bold;
            title.horizontalOverflow = HorizontalWrapMode.Overflow; title.verticalOverflow = VerticalWrapMode.Overflow;
            LocaleFit.FitLine(title, 28, 206f, true, true);      // CR-928: bold width factor, kept off the 22 px skin lift, two lines at 18 when needed (the name plate is 58 px tall)
            title.resizeTextForBestFit = false;      // CR-840 (P840): sized to the plate window between its end ornaments (a one-line Overflow text never shrinks by best-fit: the long names touched the card frame)
            title.raycastTarget = false;
            Place(title.rectTransform, 74f, 343f, 206f, 58f);

            Text status = UISharedFoundation.CreateText(
                card, "Status", cleared ? DescribeTrial(trial) : flavour, UITextRole.Body, TextAnchor.MiddleCenter,
                locked ? new Color(0.72f, 0.7f, 0.66f, 1f) : UIFrozenTokens.ColorTextPrimary, false, new Vector2(320f, 96f));
            status.fontStyle = FontStyle.Bold;
            status.horizontalOverflow = HorizontalWrapMode.Wrap; status.verticalOverflow = VerticalWrapMode.Truncate;
            status.resizeTextForBestFit = true; status.resizeTextMinSize = 16; status.resizeTextMaxSize = 22;
            status.raycastTarget = false;
            Place(status.rectTransform, 52f, 428f, 314f, 96f);

            // difficulty: the card's five small circles, lit 1 / 2 / 3 by the trial's place in the circuit (the third trial is the hardest)
            int lit = trial == SoloCircuitTrial.Formation ? 1 : trial == SoloCircuitTrial.Collection ? 2 : 3;
            float[] dotX = { 135f, 172f, 208f, 245f, 281f };
            for (int d = 0; d < lit; d++)
            {
                Image dot = NewImage(card, "DifficultyDot_" + d, DiscSprite(), dotX[d] - 11f, 556f - 11f, 22f, 22f, false);
                dot.color = locked ? new Color(0.62f, 0.66f, 0.74f, 0.9f) : new Color(0.35f, 0.82f, 1f, 0.95f);
            }

            // the two reward chips: Gold (it has no paid value on this screen: an em dash) and Materials (800 a trial, paid when the trial is claimed)
            BuildChip(card, "GoldChip", 40f, CurrencyKind.Gold, StringTable.T("solocircuitpresenter.chip_gold", "Gold"), "\u2014");
            BuildChip(card, "MaterialsChip", 213f, CurrencyKind.Materials, StringTable.T("solocircuitpresenter.chip_materials", "Materials"), SoloCollectionCircuit.MaterialsPerTrialClear.ToString("N0"));

            BuildPlayButton(card, trial, cleared, locked, available);

            // a cleared trial: a marker object for the cleared state (the card piece itself turns green); decor only, never takes a tap
            if (cleared) NewImage(card, "ClearedAccent", null, 183f, 8f, 52f, 52f);
        }

        /// <summary>One reward chip on the card's chip boxes (165 x 60 at y 580): the currency icon, its name and the amount.</summary>
        private static void BuildChip(RectTransform card, string name, float x, CurrencyKind kind, string caption, string value)
        {
            GameObject chip = new GameObject(name, typeof(RectTransform));
            chip.transform.SetParent(card, false);
            Place((RectTransform)chip.transform, x, 580f, 165f, 60f);
            NewImage(chip.transform, "Icon", CurrencyIcons.Get(kind, 64f), 8f, 10f, 40f, 40f);
            Text cap = UISharedFoundation.CreateText(chip.transform, "Caption", caption, UITextRole.Caption, TextAnchor.MiddleLeft, UIFrozenTokens.ColorTextPrimary, false, new Vector2(110f, 24f));
            cap.fontSize = 18; cap.fontStyle = FontStyle.Bold; cap.raycastTarget = false; cap.horizontalOverflow = HorizontalWrapMode.Overflow;      // CR-752: 18 px (was 16): the Gold / Materials chip captions cap.verticalOverflow = VerticalWrapMode.Overflow;
            Place(cap.rectTransform, 54f, 6f, 106f, 24f);
            Text val = UISharedFoundation.CreateText(chip.transform, "Value", value, UITextRole.Caption, TextAnchor.MiddleLeft, new Color(0.98f, 0.90f, 0.62f, 1f), false, new Vector2(110f, 26f));
            val.fontSize = 22; val.fontStyle = FontStyle.Bold; val.raycastTarget = false; val.horizontalOverflow = HorizontalWrapMode.Overflow; val.verticalOverflow = VerticalWrapMode.Overflow;
            Place(val.rectTransform, 54f, 30f, 106f, 26f);
        }

        private void BuildPlayButton(RectTransform card, SoloCircuitTrial trial, bool cleared, bool locked, bool available)
        {
            // CR-569: a cleared trial shows its Materials receipt: CLAIM while it is unsettled, CLAIMED afterwards (CLEARED only when the receipt cannot be settled, e.g. the daily ceiling)
            bool claimable = cleared && SoloCollectionCircuit.CanClaimTrial(Progress, trial);
            bool claimed = cleared && SoloCollectionCircuit.IsTrialClaimedToday(Progress, trial);
            if (claimable) available = true;
            string caption = claimable ? StringTable.T("solocircuitpresenter.claim", "CLAIM")
                : claimed ? StringTable.T("solocircuitpresenter.claimed", "CLAIMED")
                : cleared ? StringTable.T("solocircuitpresenter.cleared", "CLEARED")
                : locked ? StringTable.T("solocircuitpresenter.locked", "LOCKED")
                : StringTable.T("solocircuitpresenter.start", "START");
            Button play = UISharedFoundation.CreateButton(
                card, "Btn_Play", caption, new Vector2(295f, 85f),
                UIFrozenTokens.ColorHeader,
                () => { if (claimable) ClaimTrial(trial); else if (CanAttempt(trial)) AttemptTrial(trial); }, null, true);
            Place(play.GetComponent<RectTransform>(), 62f, 650f, 295f, 85f);      // the card's own bottom plate (blue = START, green = CLAIM / CLAIMED, grey = LOCKED) is the button art
            Text playText = play.GetComponentInChildren<Text>();
            if (playText != null)
            {
                playText.fontSize = 28;
                playText.fontStyle = FontStyle.Bold;
                playText.color = locked ? new Color(0.80f, 0.78f, 0.72f, 1f) : claimed ? new Color(0.84f, 0.92f, 0.86f, 1f) : Color.white;
                UISharedFoundation.ApplyTextShadow(playText);
                playText.alignment = TextAnchor.MiddleCenter;
                playText.horizontalOverflow = HorizontalWrapMode.Overflow;
                playText.verticalOverflow = VerticalWrapMode.Truncate;
                playText.resizeTextForBestFit = true; playText.resizeTextMinSize = 16; playText.resizeTextMaxSize = 30;
                UISharedFoundation.StretchFull(playText.rectTransform);
            }
            Image playImage = play.GetComponent<Image>();
            if (playImage != null) { playImage.sprite = null; playImage.color = new Color(1f, 1f, 1f, 0f); }      // invisible: it only takes the tap
            _playButtons[trial] = play;
            PresentationControlState.Apply(play, available);
            if (!available)
            {
                // Cleared (claimed) and locked trials are states, not actions: nothing here takes a tap.
                foreach (Graphic g in play.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            }
        }

        /// <summary>CR-569: CLAIM on a cleared trial: settles its single Materials receipt (once per trial per UTC day), credits the Materials to the profile, saves, and redraws the card as CLAIMED.</summary>
        private void ClaimTrial(SoloCircuitTrial trial)
        {
            if (Progress == null || _profile == null) return;
            SoloCircuitReceiptResult r = SoloCollectionCircuit.ClaimTrialMaterials(Progress, trial, _nowUtc);
            if (!r.Settled) return;
            _profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(_profile, r.MaterialsGranted);      // CR-1772
            MyriadOfDragons.Data.SaveManager.Save();
            BuildUI();
        }

        /// <summary>Exposed for tests: drives the same handler a CLAIM tap would.</summary>
        public void ClaimTrialForTests(SoloCircuitTrial trial) => ClaimTrial(trial);

        public bool ClearedAccentForTests(SoloCircuitTrial trial)
        {
            if (_canvasObj == null) return false;
            Transform card = _canvasObj.transform.Find("TrialList/Trial_" + trial);
            return card != null && card.Find("ClearedAccent") != null;
        }

        private void BuildProgressTrack(Transform parent)
        {
            // CR-580: the track under the cards: a CC_Ladder_Rail between the three CC_Node_* pieces (Active = the trial to play or claim, Done = cleared, Empty = locked), one node under each card
            float startX = (1920f - (3f * CardW + 2f * CardGap)) * 0.5f;
            float nodeY = CardTop + CardH + 4f;
            SoloCircuitTrial[] order = { SoloCircuitTrial.Formation, SoloCircuitTrial.Collection, SoloCircuitTrial.TacticalBrief };
            float[] cx = { startX + CardW * 0.5f, startX + CardW * 1.5f + CardGap, startX + CardW * 2.5f + 2f * CardGap };
            for (int r = 0; r < 2; r++)
            {
                Image rail = NewImage(parent, "TrackRail_" + r, Cc("CC_Ladder_Rail"), cx[r] - 36f, nodeY + 59f - 43f, cx[r + 1] - cx[r] + 72f, 86f, false);
                rail.type = rail.sprite != null && rail.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            }
            for (int i = 0; i < 3; i++)
            {
                bool cleared = IsCleared(order[i]);
                string piece = cleared ? "CC_Node_Done" : IsLocked(order[i]) ? "CC_Node_Empty" : "CC_Node_Active";
                NewImage(parent, "TrackNode_" + order[i], Cc(piece), cx[i] - 59.5f, nodeY, 119f, 119f, false);
            }

            int days = Progress != null ? Progress.circuitDaysInCycle : 0;
            const float plateW = 760f, plateH = 70f;
            Image plate = NewImage(parent, "CyclePlate", Cc("CC_Plate_Wide_Plain"), (1920f - plateW) * 0.5f, 1004f, plateW, plateH, false);
            plate.type = plate.sprite != null && plate.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            if (plate.type == Image.Type.Sliced) UISharedFoundation.FitSlicedBorderToRect(plate);
            Text cycle = UISharedFoundation.CreateText(parent, "CycleText",
                StringTable.F("solocircuitpresenter.7_day_cycle_short", "7-DAY CYCLE  {0} / {1}  -  a missed day resets it.", days, SoloCollectionCircuit.CircuitsRequiredForCycleBonus),
                UITextRole.Caption, TextAnchor.MiddleCenter, UIFrozenTokens.ColorTextPrimary, false, new Vector2(plateW - 120f, 40f));
            cycle.fontSize = 24; cycle.fontStyle = FontStyle.Bold; cycle.raycastTarget = false;
            cycle.horizontalOverflow = HorizontalWrapMode.Wrap; cycle.verticalOverflow = VerticalWrapMode.Truncate; cycle.resizeTextForBestFit = true; cycle.resizeTextMinSize = 16; cycle.resizeTextMaxSize = 24;
            Place(cycle.rectTransform, (1920f - plateW) * 0.5f + 60f, 1004f + (plateH - 40f) * 0.5f, plateW - 120f, 40f);
        }

        private void BuildCycleRow(Transform parent)
        {
            SoloCircuitProgress progress = Progress;
            int days = progress != null ? progress.circuitDaysInCycle : 0;

            RectTransform card = UISharedFoundation.CreateCardPrimitive(
                parent, "CycleRow", new Vector2(1400f, CycleRowHeight), UIFrozenTokens.ColorHeader);
            FixHeight(card, CycleRowHeight);

            // Says explicitly that a missed day ends the streak. The rule is unforgiving and a
            // player who is not told will read a reset as a bug - the same reason the mid-week gap
            // was worth surfacing in the first place.
            // ST's locked clean/partial lines, chosen from real state rather than hardcoded.
            string text =
                StringTable.F("solocircuitpresenter.7_day_cycle", "7-DAY CYCLE   {0} / {1}   -   a missed day resets it.", days, SoloCollectionCircuit.CircuitsRequiredForCycleBonus);

            Text cycleText = UISharedFoundation.CreateText(
                card, "CycleText", text, UITextRole.Body, TextAnchor.MiddleCenter,
                UIFrozenTokens.ColorTextPrimary, false, new Vector2(1340f, 100f));
            cycleText.fontSize = 24;
            cycleText.fontStyle = FontStyle.Bold;
            cycleText.horizontalOverflow = HorizontalWrapMode.Overflow; cycleText.verticalOverflow = VerticalWrapMode.Overflow; cycleText.resizeTextForBestFit = true; cycleText.resizeTextMinSize = 18; cycleText.resizeTextMaxSize = 24;
            SetNorm(cycleText.rectTransform, 0.03f, 0.08f, 0.97f, 0.92f);      // CR-156: inside its plate (its 1340x100 box was wider than the row)

            // Chrome to match the trial cards. Added after the text is placed, for the same
            // border-fit reason - and added at all because the capture showed this row sitting
            // frameless directly beneath three framed ones, which read as an unfinished panel
            // rather than a deliberate summary line. My own change created that inconsistency.
            Image cycleImage = card.GetComponent<Image>();
            if (cycleImage != null)
            {
                UISharedFoundation.ApplyFramedPanel(
                    cycleImage, null, UIFrozenTokens.ColorHeader, UIFrozenTokens.ColorHeader);
            }

            // CC9 metagame transition slice: lower action-band reveal. CycleRow is the last,
            // lowest-positioned row in the trial list's vertical layout - it fades in shortly
            // after the screen's own entry fade starts, rather than appearing simultaneously with
            // the three trial rows above it. The CanvasGroup is always added (harmless at its
            // default alpha of 1); only actually starting the coroutine is Play-Mode-gated.
            CanvasGroup cycleGroup = card.gameObject.AddComponent<CanvasGroup>();
            if (Application.isPlaying)
            {
                StartCoroutine(ScreenTransitionPresentation.DelayedFadeIn(
                    cycleGroup, ScreenTransitionPresentation.ActionBandRevealDelayMs,
                    ScreenTransitionPresentation.ActionBandRevealMs, MotionPolicy.ReduceMotion));
            }
        }

        private bool IsCleared(SoloCircuitTrial trial) =>
            SoloCollectionCircuit.IsTrialClearedToday(Progress, trial);

        private string DescribeTrial(SoloCircuitTrial trial)
        {
            if (Progress == null) return StringTable.T("solocircuitpresenter.circuit_syncing", "The circuit is syncing. Open it again in a moment.");

            string dayKey = SoloCollectionCircuit.UtcDayKey(_nowUtc);
            if (IsCleared(trial)) return StringTable.F("solocircuitpresenter.next_trial_in", "Done. Next trial in {0}", SoloCircuitPuzzleTrials.FormatTimer(SoloCircuitPuzzleTrials.UntilNextDay(_nowUtc)));      // CR-367
            if (Progress != null) return TrialObjective(trial);

            switch (trial)
            {
                case SoloCircuitTrial.Formation:
                    return SoloCircuitDailySeed.FormationRestrictionFor(dayKey);
                case SoloCircuitTrial.Collection:
                    // Same roster the completion check uses - a screen showing a different rule
                    // than the one being scored is worse than showing no rule at all.
                    return SoloCircuitCollectionRule.BandFor(dayKey, OwnedCardIds(), RarityOf).Describe();
                case SoloCircuitTrial.TacticalBrief:
                    string briefId = SoloCircuitDailySeed.TacticalBriefFor(dayKey, PuzzleIds());
                    TacticalPuzzleDefinition brief = null;
                    foreach (TacticalPuzzleDefinition candidate in TacticalPuzzleLibrary.AvailablePuzzles())
                        if (candidate != null && candidate.PuzzleId == briefId) { brief = candidate; break; }
                    return string.IsNullOrEmpty(briefId)
                        ? StringTable.T("solocircuitpresenter.complete_today_s_tactical_puzzle", "Complete today's tactical puzzle.")
                        : StringTable.F("solocircuitpresenter.today_s_brief", "Today's brief: {0}", (brief != null && !string.IsNullOrEmpty(brief.DisplayName) ? brief.DisplayName : briefId));
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// UX76: a trial's START launches a REAL BATTLE against an AI deck (the ordinary solo battle entry, see HomePagePresenter.StartCommandCircuitBattle).
        /// It never opens the War Room puzzle. Never grants on the tap itself: the trial clears when that battle is WON (SoloCollectionCircuit.RecordClear).
        /// </summary>
        private void AttemptTrial(SoloCircuitTrial trial)
        {
            if (Progress == null || !CanAttempt(trial)) return;
            if (CommandCircuitTrials.For(trial) == null) return;
            Func<SoloCircuitTrial, bool> start = _onStartBattle;
            if (start == null)
            {
                HomePagePresenter home = FindAnyObjectByType<HomePagePresenter>(FindObjectsInactive.Include);
                if (home != null) start = home.StartCommandCircuitBattle;
            }
            if (start == null) return;
            start(trial);
        }

        /// <summary>The objective line of a trial's puzzle for today, from the puzzle data.</summary>
        public string TrialObjectiveForTests(SoloCircuitTrial trial) => TrialObjective(trial);
        private string TrialObjective(SoloCircuitTrial trial)
        {
            string id = SoloCircuitPuzzleTrials.PuzzleIdFor(SoloCollectionCircuit.UtcDayKey(_nowUtc), trial, PuzzleIds());
            foreach (TacticalPuzzleDefinition d in TacticalPuzzleLibrary.AvailablePuzzles())
                if (d != null && d.PuzzleId == id) return !string.IsNullOrEmpty(d.Brief) ? d.Brief : !string.IsNullOrEmpty(d.DisplayName) ? d.DisplayName : id;
            return StringTable.T("solocircuitpresenter.complete_today_s_tactical_puzzle", "Complete today's tactical puzzle.");
        }

        private System.Collections.Generic.List<string> PuzzleIds()
        {
            var ids = new System.Collections.Generic.List<string>();
            foreach (TacticalPuzzleDefinition d in TacticalPuzzleLibrary.AvailablePuzzles())
                if (d != null && !string.IsNullOrEmpty(d.PuzzleId)) ids.Add(d.PuzzleId);
            return ids;
        }

        /// <summary>Owned card ids, covering BOTH storage paths - the V1 cardProgression list and
        /// the legacy flat cardCollection. A player mid-migration must not silently fail a trial
        /// because their roster lives in the older field.</summary>
        private System.Collections.Generic.IEnumerable<string> OwnedCardIds()
        {
            var ids = new System.Collections.Generic.List<string>();
            if (_profile == null) return ids;

            if (_profile.cardProgression != null)
                foreach (CardProgressionRecord rec in _profile.cardProgression)
                    if (rec != null && rec.copyCount >= 1 && !string.IsNullOrEmpty(rec.cardId))
                        ids.Add(rec.cardId);

            if (_profile.cardCollection != null)
                foreach (string id in _profile.cardCollection)
                    if (!string.IsNullOrEmpty(id)) ids.Add(id);

            return ids;
        }

        private int RarityOf(string cardId)
        {
            CardDatabase db = CardDatabase.Instance;
            Card card = db != null ? db.GetCard(cardId) : null;
            return card != null ? card.Rarity : 0;
        }

        private void Close()
        {
            // The blocker lives only while the popup is open: release it the moment Close starts, so
            // the fade-out (Play Mode) never leaves a tap-eating layer over the screen underneath.
            if (_popupBlocker != null) _popupBlocker.raycastTarget = false;

            // CC9 back-navigation transition: same pattern as EmpirePresenter.HandleBackToHome -
            // a short exit fade before the real teardown+callback in Play Mode; EditMode (or no
            // root group) keeps the exact prior synchronous behavior.
            if (!Application.isPlaying || _rootCanvasGroup == null)
            {
                TeardownUI();
                _onBack?.Invoke();
                return;
            }

            CanvasGroup group = _rootCanvasGroup;
            StartCoroutine(ScreenTransitionPresentation.FadeOutThenInvoke(
                group, ScreenTransitionPresentation.BackNavExitMs, MotionPolicy.ReduceMotion,
                () =>
                {
                    TeardownUI();
                    _onBack?.Invoke();
                }));
        }

        private void TeardownUI()
        {
            _rootCanvasGroup = null;
            _popupBlocker = null;
            _playButtons.Clear();
            if (_canvasObj == null) return;
            DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
